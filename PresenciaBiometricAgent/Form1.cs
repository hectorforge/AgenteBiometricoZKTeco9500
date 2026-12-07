using System.IO;
using System.Runtime.InteropServices;
using libzkfpcsharp;
using PresenciaBiometricAgent.api;
using PresenciaBiometricAgent.utils;

namespace PresenciaBiometricAgent
{
    public partial class Form1 : Form
    {
        private const int MESSAGE_CAPTURED_OK = 0x0400 + 6;
        private const int REGISTER_FINGER_COUNT = 3;
        private const int TEMPLATE_CAPACITY = 2048;

        [DllImport("user32.dll", EntryPoint = "SendMessageA")]
        private static extern int SendMessage(IntPtr hwnd, int wMsg, IntPtr wParam, IntPtr lParam);

        private IntPtr _devHandle = IntPtr.Zero;
        private IntPtr _dbHandle = IntPtr.Zero;
        private IntPtr _formHandle = IntPtr.Zero;

        private Thread? _captureThread;
        private volatile bool _isCapturing;
        private volatile bool _isRegistering;
        private volatile bool _isSending;
        private volatile bool _sdkInitialized;

        private byte[]? _fpBuffer;
        private int _fpWidth;
        private int _fpHeight;

        private readonly byte[][] _regTmps = new byte[REGISTER_FINGER_COUNT][];
        private readonly byte[] _capTmp = new byte[TEMPLATE_CAPACITY];
        private int _cbCapTmp = TEMPLATE_CAPACITY;
        private readonly byte[] _regTmp = new byte[TEMPLATE_CAPACITY];
        private int _cbRegTmp;
        private int _registerCount;

        private readonly object _stateLock = new();
        private byte[]? _lastImage;
        private byte[]? _lastTemplate;

        public Form1()
        {
            InitializeComponent();
            for (int i = 0; i < REGISTER_FINGER_COUNT; i++)
            {
                _regTmps[i] = new byte[TEMPLATE_CAPACITY];
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            _formHandle = Handle;
            LoadLogo();
            LogInfo("Aplicación iniciada. Conecte el lector ZK9500 para comenzar.");
            UpdateUiState();
        }

        private void LoadLogo()
        {
            try
            {
                string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images", "epis_logo.jpeg");
                if (File.Exists(logoPath))
                {
                    picLogo.Image?.Dispose();
                    picLogo.Image = Image.FromFile(logoPath);
                }
                else
                {
                    LogWarn($"Logo no encontrado en: {logoPath}");
                }
            }
            catch (Exception ex)
            {
                LogWarn($"No se pudo cargar el logo: {ex.Message}");
            }
        }

        // ==================== Eventos UI ====================

        private void btnInitReader_Click(object sender, EventArgs e)
        {
            try
            {
                ConnectReader();
            }
            catch (Exception ex)
            {
                LogError("Error al conectar el lector.", ex);
                SetReaderStatus(false, "Lector: Error");
                SetCaptureState("Error al conectar el lector", Color.FromArgb(239, 68, 68));
            }
        }

        private void btnCloseReader_Click(object sender, EventArgs e)
        {
            try
            {
                DisconnectReader();
                LogInfo("Lector desconectado por el usuario.");
            }
            catch (Exception ex)
            {
                LogError("Error al desconectar el lector.", ex);
            }
        }

        private void btnSaveBmp_Click(object sender, EventArgs e)
        {
            try
            {
                byte[]? image;
                lock (_stateLock) image = _lastImage?.ToArray();

                if (image == null || _fpWidth <= 0 || _fpHeight <= 0)
                {
                    LogWarn("No hay huella capturada para guardar.");
                    return;
                }

                using var sfd = new SaveFileDialog
                {
                    Filter = "Bitmap (*.bmp)|*.bmp",
                    FileName = $"huella_{DateTime.Now:yyyyMMdd_HHmmss}.bmp",
                    Title = "Guardar imagen de huella"
                };

                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                BitmapFormat.WriteBitmap(image, _fpWidth, _fpHeight, sfd.FileName);
                LogInfo($"Imagen BMP guardada en: {sfd.FileName}");
            }
            catch (Exception ex)
            {
                LogError("No se pudo guardar la imagen BMP.", ex);
            }
        }

        private async void btnCheckBackend_Click(object sender, EventArgs e)
        {
            string baseUrl = txtApiUrl.Text.Trim();
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                LogWarn("Ingrese la URL del backend antes de probar.");
                SetBackendStatus(false, "Backend: URL vacía");
                return;
            }

            btnCheckBackend.Enabled = false;
            SetBackendStatus(null, "Backend: Verificando...");
            try
            {
                using var client = new BackendClient(baseUrl);
                var (ok, msg) = await client.CheckHealthAsync();
                SetBackendStatus(ok, ok ? "Backend: Disponible" : "Backend: No disponible");
                if (ok) LogInfo(msg); else LogWarn(msg);
            }
            catch (Exception ex)
            {
                SetBackendStatus(false, "Backend: Error");
                LogError("Error verificando backend.", ex);
            }
            finally
            {
                btnCheckBackend.Enabled = true;
            }
        }

        private void btnCaptureAndSend_Click(object sender, EventArgs e)
        {
            if (_devHandle == IntPtr.Zero)
            {
                LogWarn("Conecte el lector antes de capturar.");
                return;
            }

            if (!long.TryParse(txtStudentId.Text.Trim(), out long studentId) || studentId <= 0)
            {
                LogWarn("Ingrese un studentId numérico válido.");
                txtStudentId.Focus();
                return;
            }

            lock (_stateLock)
            {
                _isRegistering = true;
                _registerCount = 0;
                _cbRegTmp = 0;
                Array.Clear(_regTmp, 0, _regTmp.Length);
                for (int i = 0; i < REGISTER_FINGER_COUNT; i++)
                {
                    Array.Clear(_regTmps[i], 0, _regTmps[i].Length);
                }
            }

            txtTemplatePreview.Text = string.Empty;
            SetCaptureState($"Coloque el mismo dedo {REGISTER_FINGER_COUNT} veces", Color.FromArgb(245, 158, 11));
            LogInfo($"Inicio de empadronamiento para studentId={studentId}, dedo={cmbFingerSlot.SelectedItem}. Coloque el dedo {REGISTER_FINGER_COUNT} veces.");
            UpdateUiState();
        }

        private void btnClearForm_Click(object sender, EventArgs e)
        {
            txtStudentId.Clear();
            txtTemplatePreview.Clear();
            cmbFingerSlot.SelectedIndex = 0;
            _isRegistering = false;
            _registerCount = 0;
            _cbRegTmp = 0;
            lock (_stateLock)
            {
                _lastTemplate = null;
            }
            SetCaptureState(_devHandle != IntPtr.Zero ? "Lector listo. Esperando huella" : "Esperando inicialización",
                _devHandle != IntPtr.Zero ? Color.FromArgb(16, 185, 129) : Color.FromArgb(245, 158, 11));
            LogInfo("Formulario limpiado.");
            UpdateUiState();
        }

        private void btnClearLogs_Click(object sender, EventArgs e)
        {
            rtbLogs.Clear();
        }

        private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            try
            {
                DisconnectReader();
            }
            catch
            {
                // Cierre seguro
            }

            if (_sdkInitialized)
            {
                try { zkfp2.Terminate(); } catch { /* ignore */ }
                _sdkInitialized = false;
            }
        }

        // ==================== SDK / Lector ====================

        private void ConnectReader()
        {
            if (_devHandle != IntPtr.Zero)
            {
                LogWarn("El lector ya está conectado.");
                return;
            }

            int ret = zkfp2.Init();
            if (ret != zkfp.ZKFP_ERR_OK)
            {
                throw new InvalidOperationException($"zkfp2.Init falló (ret={ret}). Verifique que el SDK ZKFinger esté instalado y que las DLL nativas estén disponibles.");
            }
            _sdkInitialized = true;

            int deviceCount = zkfp2.GetDeviceCount();
            LogInfo($"SDK inicializado. Dispositivos detectados: {deviceCount}.");
            if (deviceCount < 1)
            {
                zkfp2.Terminate();
                _sdkInitialized = false;
                throw new InvalidOperationException("No se detectó ningún lector ZK9500. Conecte el dispositivo y verifique el driver.");
            }

            _devHandle = zkfp2.OpenDevice(0);
            if (_devHandle == IntPtr.Zero)
            {
                zkfp2.Terminate();
                _sdkInitialized = false;
                throw new InvalidOperationException("OpenDevice falló. No se pudo abrir el lector.");
            }

            _dbHandle = zkfp2.DBInit();
            if (_dbHandle == IntPtr.Zero)
            {
                zkfp2.CloseDevice(_devHandle);
                _devHandle = IntPtr.Zero;
                zkfp2.Terminate();
                _sdkInitialized = false;
                throw new InvalidOperationException("DBInit falló. No se pudo inicializar la base de datos del SDK.");
            }

            ConfigureDeviceParameters();
            StartCaptureThread();

            SetReaderStatus(true, "Lector: Conectado");
            SetCaptureState("Lector listo. Esperando huella", Color.FromArgb(16, 185, 129));
            LogInfo($"Lector abierto correctamente. Resolución {_fpWidth}x{_fpHeight}.");
            UpdateUiState();
        }

        private void ConfigureDeviceParameters()
        {
            byte[] paramValue = new byte[4];
            int size = 4;
            int ret = zkfp2.GetParameters(_devHandle, 1, paramValue, ref size);
            if (ret != zkfp.ZKFP_ERR_OK || !zkfp2.ByteArray2Int(paramValue, ref _fpWidth))
                throw new InvalidOperationException($"No se pudo obtener el ancho de imagen (ret={ret}).");

            size = 4;
            paramValue = new byte[4];
            ret = zkfp2.GetParameters(_devHandle, 2, paramValue, ref size);
            if (ret != zkfp.ZKFP_ERR_OK || !zkfp2.ByteArray2Int(paramValue, ref _fpHeight))
                throw new InvalidOperationException($"No se pudo obtener el alto de imagen (ret={ret}).");

            if (_fpWidth <= 0 || _fpHeight <= 0)
                throw new InvalidOperationException($"Dimensiones de imagen inválidas: {_fpWidth}x{_fpHeight}.");

            _fpBuffer = new byte[_fpWidth * _fpHeight];
        }

        private void StartCaptureThread()
        {
            _isCapturing = true;
            _captureThread = new Thread(CaptureLoop)
            {
                IsBackground = true,
                Name = "ZK9500-Capture"
            };
            _captureThread.Start();
        }

        private void CaptureLoop()
        {
            while (_isCapturing)
            {
                try
                {
                    if (_devHandle == IntPtr.Zero || _fpBuffer == null) break;

                    int cbCapTmp = TEMPLATE_CAPACITY;
                    int ret = zkfp2.AcquireFingerprint(_devHandle, _fpBuffer, _capTmp, ref cbCapTmp);
                    if (ret == zkfp.ZKFP_ERR_OK)
                    {
                        byte[] imgCopy = (byte[])_fpBuffer.Clone();
                        byte[] tmpCopy = new byte[cbCapTmp];
                        Array.Copy(_capTmp, tmpCopy, cbCapTmp);

                        lock (_stateLock)
                        {
                            _lastImage = imgCopy;
                            _lastTemplate = tmpCopy;
                            _cbCapTmp = cbCapTmp;
                        }

                        if (_formHandle != IntPtr.Zero && IsHandleCreated)
                        {
                            SendMessage(_formHandle, MESSAGE_CAPTURED_OK, IntPtr.Zero, IntPtr.Zero);
                        }
                    }

                    Thread.Sleep(200);
                }
                catch
                {
                    if (_isCapturing) Thread.Sleep(200);
                }
            }
        }

        protected override void DefWndProc(ref Message m)
        {
            if (m.Msg == MESSAGE_CAPTURED_OK)
            {
                HandleCapturedFingerprint();
                return;
            }

            base.DefWndProc(ref m);
        }

        private void HandleCapturedFingerprint()
        {
            byte[]? image;
            byte[]? template;
            int cbCap;
            bool registering;
            int regCount;

            lock (_stateLock)
            {
                image = _lastImage?.ToArray();
                template = _lastTemplate?.ToArray();
                cbCap = _cbCapTmp;
                registering = _isRegistering;
                regCount = _registerCount;
            }

            if (image == null || template == null) return;

            try
            {
                RenderFingerprint(image);
                lblImageMetrics.Text = $"Resolución: {_fpWidth} x {_fpHeight}  |  Template: {cbCap} bytes";

                if (!registering)
                {
                    // Modo normal: solo mostrar captura
                    if (!_isSending)
                    {
                        SetCaptureState("Huella capturada. Lista para empadronar.", Color.FromArgb(16, 185, 129));
                    }
                    return;
                }

                ProcessEnrollmentCapture(template, cbCap, regCount);
            }
            catch (Exception ex)
            {
                LogError("Error procesando huella capturada.", ex);
            }
        }

        private void ProcessEnrollmentCapture(byte[] template, int cbCap, int regCount)
        {
            // Evitar duplicados obvios en DB del SDK si ya existieran
            if (_dbHandle != IntPtr.Zero)
            {
                int fid = 0, score = 0;
                int idRet = zkfp2.DBIdentify(_dbHandle, template, ref fid, ref score);
                if (idRet == zkfp.ZKFP_ERR_OK)
                {
                    LogWarn($"Esta huella ya existe en la DB temporal del lector (fid={fid}, score={score}). Se continúa con el empadronamiento.");
                }
            }

            if (regCount > 0)
            {
                int match = zkfp2.DBMatch(_dbHandle, template, _regTmps[regCount - 1]);
                if (match <= 0)
                {
                    SetCaptureState("El dedo no coincide. Repita la misma huella.", Color.FromArgb(239, 68, 68));
                    LogWarn("Captura rechazada: no coincide con la muestra anterior.");
                    return;
                }
            }

            Array.Copy(template, _regTmps[regCount], cbCap);
            regCount++;
            _registerCount = regCount;

            if (regCount < REGISTER_FINGER_COUNT)
            {
                SetCaptureState($"Captura {regCount}/{REGISTER_FINGER_COUNT}. Coloque el dedo nuevamente.", Color.FromArgb(245, 158, 11));
                LogInfo($"Muestra {regCount}/{REGISTER_FINGER_COUNT} capturada.");
                return;
            }

            // Merge
            _registerCount = 0;
            _isRegistering = false;
            int cbRegTmp = TEMPLATE_CAPACITY;
            int mergeRet = zkfp2.DBMerge(_dbHandle, _regTmps[0], _regTmps[1], _regTmps[2], _regTmp, ref cbRegTmp);
            if (mergeRet != zkfp.ZKFP_ERR_OK)
            {
                SetCaptureState($"Error al combinar muestras (ret={mergeRet})", Color.FromArgb(239, 68, 68));
                LogError($"DBMerge falló con ret={mergeRet}.");
                UpdateUiState();
                return;
            }

            _cbRegTmp = cbRegTmp;
            byte[] merged = new byte[cbRegTmp];
            Array.Copy(_regTmp, merged, cbRegTmp);

            lock (_stateLock) { _lastTemplate = merged; }

            string base64 = Convert.ToBase64String(merged);
            txtTemplatePreview.Text = base64.Length > 400 ? base64[..400] + "..." : base64;
            SetCaptureState("Template generado. Enviando al backend...", Color.FromArgb(59, 130, 246));
            LogInfo($"Template combinado correctamente ({cbRegTmp} bytes).");

            // Enviar al backend async
            _ = SendEnrollmentAsync(merged);
            UpdateUiState();
        }

        private async Task SendEnrollmentAsync(byte[] template)
        {
            if (_isSending) return;
            _isSending = true;
            UpdateUiState();

            try
            {
                string baseUrl = txtApiUrl.Text.Trim();
                if (!long.TryParse(txtStudentId.Text.Trim(), out long studentId) || studentId <= 0)
                {
                    LogWarn("studentId inválido. No se pudo enviar.");
                    SetCaptureState("studentId inválido", Color.FromArgb(239, 68, 68));
                    return;
                }

                int fingerIndex = cmbFingerSlot.SelectedIndex;
                using var client = new BackendClient(baseUrl);
                var (ok, msg) = await client.EnviarTemplateAsync(studentId, fingerIndex, template);

                if (ok)
                {
                    SetBackendStatus(true, "Backend: Disponible");
                    SetCaptureState("Empadronamiento enviado correctamente", Color.FromArgb(16, 185, 129));
                    LogInfo(msg);
                }
                else
                {
                    SetBackendStatus(false, "Backend: Error envío");
                    SetCaptureState("Fallo al enviar al backend", Color.FromArgb(239, 68, 68));
                    LogWarn(msg);
                }
            }
            catch (Exception ex)
            {
                SetBackendStatus(false, "Backend: Error");
                SetCaptureState("Error enviando al backend", Color.FromArgb(239, 68, 68));
                LogError("Excepción enviando template al backend.", ex);
            }
            finally
            {
                _isSending = false;
                UpdateUiState();
            }
        }

        private void DisconnectReader()
        {
            _isCapturing = false;
            _isRegistering = false;

            if (_captureThread != null && _captureThread.IsAlive)
            {
                if (!_captureThread.Join(1500))
                {
                    try { _captureThread.Interrupt(); } catch { /* ignore */ }
                }
            }
            _captureThread = null;

            if (_dbHandle != IntPtr.Zero)
            {
                try { zkfp2.DBFree(_dbHandle); } catch { /* ignore */ }
                _dbHandle = IntPtr.Zero;
            }

            if (_devHandle != IntPtr.Zero)
            {
                try { zkfp2.CloseDevice(_devHandle); } catch { /* ignore */ }
                _devHandle = IntPtr.Zero;
            }

            if (_sdkInitialized)
            {
                try { zkfp2.Terminate(); } catch { /* ignore */ }
                _sdkInitialized = false;
            }

            _fpBuffer = null;
            _fpWidth = 0;
            _fpHeight = 0;
            _registerCount = 0;
            _cbRegTmp = 0;

            SetReaderStatus(false, "Lector: Desconectado");
            SetCaptureState("Esperando inicialización", Color.FromArgb(245, 158, 11));
            lblImageMetrics.Text = "Resolución: -- x --  |  Calidad: --";
            UpdateUiState();
        }

        // ==================== UI helpers ====================

        private void RenderFingerprint(byte[] image)
        {
            MemoryStream ms = new MemoryStream();
            try
            {
                BitmapFormat.GetBitmap(image, _fpWidth, _fpHeight, ref ms);
                ms.Position = 0;
                using var temp = new Bitmap(ms);
                var bmp = new Bitmap(temp); // clonar para no depender del stream

                var old = picFingerprint.Image;
                picFingerprint.Image = bmp;
                old?.Dispose();
            }
            finally
            {
                ms.Dispose();
            }
        }

        private void SetReaderStatus(bool? ok, string text)
        {
            if (InvokeRequired) { BeginInvoke(() => SetReaderStatus(ok, text)); return; }
            lblReaderStatus.Text = text;
            Color bg = ok == true ? Color.FromArgb(16, 185, 129)
                     : ok == false ? Color.FromArgb(239, 68, 68)
                     : Color.FromArgb(245, 158, 11);
            pnlReaderBadge.BackColor = bg;
            lblReaderStatus.ForeColor = ok == null ? Color.FromArgb(15, 23, 42) : Color.White;
        }

        private void SetBackendStatus(bool? ok, string text)
        {
            if (InvokeRequired) { BeginInvoke(() => SetBackendStatus(ok, text)); return; }
            lblBackendStatus.Text = text;
            Color bg = ok == true ? Color.FromArgb(16, 185, 129)
                     : ok == false ? Color.FromArgb(239, 68, 68)
                     : Color.FromArgb(245, 158, 11);
            pnlBackendBadge.BackColor = bg;
            lblBackendStatus.ForeColor = ok == null ? Color.FromArgb(15, 23, 42) : Color.White;
        }

        private void SetCaptureState(string text, Color color)
        {
            if (InvokeRequired) { BeginInvoke(() => SetCaptureState(text, color)); return; }
            lblCaptureState.Text = "Estado: " + text;
            lblCaptureState.ForeColor = color;
        }

        private void UpdateUiState()
        {
            if (InvokeRequired) { BeginInvoke(UpdateUiState); return; }
            bool connected = _devHandle != IntPtr.Zero;
            btnInitReader.Enabled = !connected;
            btnCloseReader.Enabled = connected;
            btnSaveBmp.Enabled = connected;
            btnCaptureAndSend.Enabled = connected && !_isSending;
            txtStudentId.Enabled = !_isSending;
            cmbFingerSlot.Enabled = !_isSending;
        }

        private void LogInfo(string message) => Log("INFO", message, Color.FromArgb(148, 163, 184));
        private void LogWarn(string message) => Log("WARN", message, Color.FromArgb(245, 158, 11));
        private void LogError(string message, Exception? ex = null)
        {
            string detail = ex == null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}";
            Log("ERROR", detail, Color.FromArgb(239, 68, 68));
        }

        private void Log(string level, string message, Color color)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(() => Log(level, message, color)); } catch { /* ignore */ }
                return;
            }

            string line = $"[{DateTime.Now:HH:mm:ss}] [{level}] {message}{Environment.NewLine}";
            rtbLogs.SelectionStart = rtbLogs.TextLength;
            rtbLogs.SelectionLength = 0;
            rtbLogs.SelectionColor = color;
            rtbLogs.AppendText(line);
            rtbLogs.SelectionColor = rtbLogs.ForeColor;
            rtbLogs.ScrollToCaret();
        }
    }
}
