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
        private bool _isContactingBackend;
        private EnrollmentTarget? _enrollmentTarget;
        private byte[]? _pendingTemplate;
        private long? _comparisonRevision;
        private bool _enrollmentSaved;
        private bool _duplicateDetected;
        private BackendSession? _session;

        private byte[]? _fpBuffer;
        private int _fpWidth;
        private int _fpHeight;

        private readonly byte[][] _regTmps = new byte[REGISTER_FINGER_COUNT][];
        private readonly byte[] _capTmp = new byte[TEMPLATE_CAPACITY];
        private int _cbCapTmp = TEMPLATE_CAPACITY;
        private readonly byte[] _regTmp = new byte[TEMPLATE_CAPACITY];
        private int _registerCount;

        private readonly object _stateLock = new();
        private byte[]? _lastImage;
        private byte[]? _lastTemplate;

        private sealed record FingerOption(string Label, string Code)
        {
            public override string ToString() => Label;
        }

        private sealed record EnrollmentTarget(Guid StudentId, string StudentCode, string StudentName, FingerOption Finger, string OperatorCode);

        internal event Action? SignedOut;

        internal Form1(string baseUrl, BackendSession session)
        {
            InitializeComponent();
            _session = session;
            txtApiUrl.Text = baseUrl;
            txtApiUrl.ReadOnly = true;
            cmbFingerSlot.Items.AddRange([
                new FingerOption("Índice derecho", "RIGHT_INDEX"),
                new FingerOption("Pulgar derecho", "RIGHT_THUMB"),
                new FingerOption("Medio derecho", "RIGHT_MIDDLE"),
                new FingerOption("Índice izquierdo", "LEFT_INDEX"),
                new FingerOption("Pulgar izquierdo", "LEFT_THUMB")
            ]);
            cmbFingerSlot.SelectedIndex = 0;

            for (int i = 0; i < REGISTER_FINGER_COUNT; i++)
            {
                _regTmps[i] = new byte[TEMPLATE_CAPACITY];
            }
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            _formHandle = Handle;
            LoadLogo();
            SetBackendStatus(true, "Sesión iniciada");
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

            _isContactingBackend = true;
            UpdateUiState();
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
                _isContactingBackend = false;
                UpdateUiState();
            }
        }

        private async void btnSession_Click(object sender, EventArgs e)
        {
            if (_session is not { } session) return;

            _session = null;
            ResetCapture();
            _isContactingBackend = true;
            UpdateUiState();
            string? warning = null;
            try
            {
                using var client = new BackendClient(txtApiUrl.Text);
                var (ok, _) = await client.LogoutAsync(session.RefreshToken);
                if (!ok) warning = "La sesión del agente se cerró. El backend no confirmó el cierre.";
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                warning = "La sesión del agente se cerró. No hubo conexión para confirmar el cierre en el backend.";
            }
            if (IsDisposed) return;

            _isContactingBackend = false;
            if (warning != null)
                MessageBox.Show(this, warning, "Cierre de sesión", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            SignedOut?.Invoke();
        }

        private async void btnStartEnrollment_Click(object sender, EventArgs e)
        {
            if (_enrollmentSaved)
            {
                ClearForm();
                return;
            }

            if (_devHandle == IntPtr.Zero)
            {
                LogWarn("Conecte el lector antes de capturar.");
                return;
            }

            var session = _session;
            if (session == null || session.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                LogWarn(session == null ? "Pulse Iniciar sesión para buscar al estudiante y enviar la huella."
                    : "La sesión expiró. Cierre sesión y vuelva a ingresar.");
                btnSession.Focus();
                return;
            }

            string studentCode = txtStudentCode.Text.Trim();
            if (studentCode.Length == 0)
            {
                LogWarn("Ingrese el código de estudiante.");
                txtStudentCode.Focus();
                return;
            }

            _isContactingBackend = true;
            UpdateUiState();
            SetCaptureState("Buscando estudiante...", Color.FromArgb(245, 158, 11));
            try
            {
                using var client = new BackendClient(txtApiUrl.Text.Trim(), session.AccessToken);
                var (student, message) = await client.FindStudentByCodeAsync(studentCode);
                if (IsDisposed) return;

                if (student == null)
                {
                    SetCaptureState("No se pudo identificar al estudiante", Color.FromArgb(239, 68, 68));
                    LogWarn(message);
                    return;
                }

                string studentName = $"{student.FirstNames} {student.LastNames}".Trim();
                var confirm = MessageBox.Show(this, $"¿Empadronar a {studentName} ({studentCode})?",
                    "Confirmar estudiante", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (confirm == DialogResult.Yes)
                    StartCapture(new EnrollmentTarget(student.Id, studentCode, studentName,
                        (FingerOption)cmbFingerSlot.SelectedItem!, session.Username));
                else
                    SetCaptureState("Empadronamiento cancelado", Color.FromArgb(245, 158, 11));
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                SetCaptureState("Error al buscar al estudiante", Color.FromArgb(239, 68, 68));
                LogError("No se pudo consultar el código de estudiante.", ex);
            }
            finally
            {
                _isContactingBackend = false;
                if (!IsDisposed) UpdateUiState();
            }
        }

        private void StartCapture(EnrollmentTarget target)
        {
            ResetCapture();
            _enrollmentTarget = target;
            _isRegistering = true;
            ShowEnrollmentReview(target, $"0 de {REGISTER_FINGER_COUNT} lecturas");
            SetCaptureState("Coloque el dedo para la primera lectura", Color.FromArgb(245, 158, 11));
            LogInfo($"Inicio de empadronamiento para el código {target.StudentCode}, dedo={target.Finger.Label}.");
            UpdateUiState();
        }

        private void ResetCapture()
        {
            _isRegistering = false;
            _registerCount = 0;
            _enrollmentTarget = null;
            _enrollmentSaved = false;
            _duplicateDetected = false;
            _comparisonRevision = null;
            if (_pendingTemplate != null)
            {
                Array.Clear(_pendingTemplate);
                _pendingTemplate = null;
            }
            ClearSampleBuffers();
            txtEnrollmentReview.Clear();
        }

        private void ClearSampleBuffers()
        {
            Array.Clear(_regTmp);
            foreach (byte[] sample in _regTmps)
                Array.Clear(sample);
        }

        private void btnRepeatCapture_Click(object sender, EventArgs e)
        {
            if (_enrollmentTarget is { } target && _pendingTemplate != null && !_isSending
                && !_isContactingBackend && _devHandle != IntPtr.Zero)
            {
                StartCapture(target);
            }
        }

        private void btnClearForm_Click(object sender, EventArgs e)
        {
            if (_isSending || _isContactingBackend) return;

            if (_isRegistering || _pendingTemplate != null)
            {
                ResetCapture();
                SetCaptureState("Captura cancelada", Color.FromArgb(245, 158, 11));
                LogInfo("Se descartaron las lecturas del empadronamiento.");
                UpdateUiState();
                return;
            }

            ClearForm();
        }

        private void ClearForm()
        {
            ResetCapture();
            txtStudentCode.Clear();
            cmbFingerSlot.SelectedIndex = 0;
            SetCaptureState(_devHandle != IntPtr.Zero ? "Lector listo. Esperando huella" : "Esperando inicialización",
                _devHandle != IntPtr.Zero ? Color.FromArgb(16, 185, 129) : Color.FromArgb(245, 158, 11));
            LogInfo("Formulario limpiado.");
            UpdateUiState();
            txtStudentCode.Focus();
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
                ResetCapture();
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
            if (_pendingTemplate != null || _enrollmentSaved || _duplicateDetected) return;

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
                    if (!_isSending && !_isContactingBackend)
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
            if (_enrollmentTarget is not { } target) return;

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
                ShowEnrollmentReview(target, $"{regCount} de {REGISTER_FINGER_COUNT} lecturas");
                LogInfo($"Muestra {regCount}/{REGISTER_FINGER_COUNT} capturada.");
                return;
            }

            // Merge
            _registerCount = 0;
            _isRegistering = false;
            int cbRegTmp = TEMPLATE_CAPACITY;
            int mergeRet = zkfp2.DBMerge(_dbHandle, _regTmps[0], _regTmps[1], _regTmps[2], _regTmp, ref cbRegTmp);
            if (mergeRet != zkfp.ZKFP_ERR_OK || cbRegTmp <= 0 || cbRegTmp > _regTmp.Length)
            {
                ResetCapture();
                SetCaptureState($"Error al combinar muestras (ret={mergeRet})", Color.FromArgb(239, 68, 68));
                LogError($"DBMerge falló con ret={mergeRet}.");
                UpdateUiState();
                return;
            }

            byte[] merged = new byte[cbRegTmp];
            Array.Copy(_regTmp, merged, cbRegTmp);
            _pendingTemplate = merged;
            ClearSampleBuffers();
            _ = CheckForDuplicateAsync();
        }

        private async Task CheckForDuplicateAsync()
        {
            if (_isContactingBackend || _isSending || _dbHandle == IntPtr.Zero
                || _enrollmentTarget is not { } target || _pendingTemplate is not { } template)
                return;

            _comparisonRevision = null;
            if (_session is not { } session || session.ExpiresAt <= DateTimeOffset.UtcNow)
            {
                ShowComparisonError(target, "La sesión expiró. Cierra sesión y vuelve a ingresar.");
                UpdateUiState();
                return;
            }

            _isContactingBackend = true;
            ShowEnrollmentReview(target, "Comparando con las huellas enroladas…");
            SetCaptureState("Verificando si la huella está repetida…", Color.FromArgb(59, 130, 246));
            UpdateUiState();

            BackendClient.TemplateSnapshot? snapshot = null;
            try
            {
                using var client = new BackendClient(txtApiUrl.Text, session.AccessToken);
                var comparison = await client.GetComparisonTemplatesAsync();
                snapshot = comparison.Snapshot;
                if (IsDisposed) return;

                if (snapshot == null)
                {
                    ShowComparisonError(target, comparison.Message);
                    return;
                }

                Guid? match = FindMatchingStudent(target.StudentId, template, snapshot.Templates);
                if (match.HasValue)
                {
                    string message = match.Value == target.StudentId
                        ? "Esta huella ya está registrada para este estudiante."
                        : "Esta huella ya está asociada a otro estudiante. Verifica el código.";
                    ResetCapture();
                    _duplicateDetected = true;
                    ShowEnrollmentReview(target, message);
                    SetCaptureState("Huella repetida. No se guardó.", Color.FromArgb(239, 68, 68));
                    LogWarn(message);
                    return;
                }

                _comparisonRevision = snapshot.Revision;
                ShowEnrollmentReview(target, "Sin coincidencias. Puedes guardar el empadronamiento.");
                SetCaptureState("Huella lista para guardar", Color.FromArgb(16, 185, 129));
                LogInfo("Huella comparada con los enrolamientos vigentes.");
            }
            catch (Exception ex)
            {
                if (!IsDisposed)
                    ShowComparisonError(target, "No se pudo completar la comparación. Vuelve a intentarlo.", ex);
            }
            finally
            {
                if (snapshot != null)
                {
                    foreach (var candidate in snapshot.Templates)
                    {
                        if (candidate?.Template is { } bytes) Array.Clear(bytes);
                    }
                }
                _isContactingBackend = false;
                if (!IsDisposed) UpdateUiState();
            }
        }

        private Guid? FindMatchingStudent(Guid studentId, byte[] template, BackendClient.ComparisonTemplate[] candidates)
        {
            Guid? match = null;
            foreach (var candidate in candidates)
            {
                if (candidate == null || candidate.StudentId == Guid.Empty ||
                    candidate.Template is not { Length: > 0 and <= TEMPLATE_CAPACITY })
                {
                    throw new InvalidOperationException("El backend devolvió una plantilla incompleta.");
                }

                int score = zkfp2.DBMatch(_dbHandle, template, candidate.Template);
                if (score < 0)
                    throw new InvalidOperationException($"El SDK rechazó la comparación (código {score}).");
                if (score == 0) continue;

                if (candidate.StudentId != studentId) return candidate.StudentId;
                match = studentId;
            }
            return match;
        }

        private void ShowComparisonError(EnrollmentTarget target, string message, Exception? error = null)
        {
            SetCaptureState("Comparación pendiente. Guardado bloqueado.", Color.FromArgb(239, 68, 68));
            ShowEnrollmentReview(target, message);
            if (error == null) LogWarn(message);
            else LogError(message, error);
        }

        private async void btnSaveEnrollment_Click(object sender, EventArgs e)
        {
            if (_isSending || _isContactingBackend || _enrollmentTarget is not { } target || _pendingTemplate is not { } template)
                return;

            if (_comparisonRevision is not { } revision)
            {
                await CheckForDuplicateAsync();
                return;
            }

            var session = _session;
            if (session == null || session.ExpiresAt <= DateTimeOffset.UtcNow || session.Username != target.OperatorCode)
            {
                SetCaptureState("Vuelva a iniciar sesión con la cuenta de la captura", Color.FromArgb(245, 158, 11));
                btnSession.Focus();
                return;
            }

            _isSending = true;
            SetCaptureState("Guardando empadronamiento...", Color.FromArgb(59, 130, 246));
            UpdateUiState();

            try
            {
                string baseUrl = txtApiUrl.Text.Trim();
                using var client = new BackendClient(baseUrl, session.AccessToken);
                var (ok, needsComparison, msg) = await client.EnviarTemplateAsync(
                    target.StudentCode, target.OperatorCode, target.Finger.Code, REGISTER_FINGER_COUNT, template, revision);
                if (IsDisposed) return;

                if (ok)
                {
                    Array.Clear(template);
                    _pendingTemplate = null;
                    _enrollmentSaved = true;
                    SetBackendStatus(true, "Backend: Disponible");
                    ShowEnrollmentReview(target, "Empadronamiento guardado");
                    SetCaptureState("Empadronamiento guardado", Color.FromArgb(16, 185, 129));
                    LogInfo(msg);
                }
                else if (needsComparison)
                {
                    _comparisonRevision = null;
                    ShowComparisonError(target, "Se guardó otro enrolamiento. Vuelve a comparar antes de guardar.");
                }
                else
                {
                    SetBackendStatus(false, "Backend: Error envío");
                    SetCaptureState("No se confirmó el guardado", Color.FromArgb(239, 68, 68));
                    LogWarn(msg);
                }
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                _comparisonRevision = null;
                SetBackendStatus(false, "Backend: Error");
                ShowComparisonError(target, "No se confirmó el guardado. Vuelve a comparar antes de reenviar.", ex);
            }
            finally
            {
                _isSending = false;
                if (!IsDisposed) UpdateUiState();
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

        private void ShowEnrollmentReview(EnrollmentTarget target, string status)
        {
            txtEnrollmentReview.Lines = [
                $"{target.StudentName} ({target.StudentCode})",
                $"Dedo: {target.Finger.Label}",
                status
            ];
        }

        private void UpdateUiState()
        {
            if (InvokeRequired) { BeginInvoke(UpdateUiState); return; }
            bool connected = _devHandle != IntPtr.Zero;
            bool pending = _pendingTemplate != null;
            bool busy = _isSending || _isContactingBackend;
            bool formLocked = busy || _isRegistering || pending || _enrollmentSaved;
            btnInitReader.Enabled = !connected;
            btnCloseReader.Enabled = connected && !busy && !_isRegistering && !pending;
            btnSaveBmp.Enabled = connected;
            btnStartEnrollment.Visible = !pending;
            btnStartEnrollment.Enabled = !busy && !_isRegistering && (connected || _enrollmentSaved);
            btnStartEnrollment.Text = _enrollmentSaved ? "Nuevo empadronamiento" : "Iniciar empadronamiento";
            btnSaveEnrollment.Visible = pending;
            btnSaveEnrollment.Enabled = pending && !busy;
            btnSaveEnrollment.Text = _comparisonRevision.HasValue
                ? "Guardar empadronamiento"
                : "Volver a comparar";
            btnRepeatCapture.Visible = pending;
            btnRepeatCapture.Enabled = pending && connected && !busy;
            btnClearForm.Visible = !_enrollmentSaved;
            btnClearForm.Enabled = !busy;
            btnClearForm.Text = _isRegistering || pending ? "Cancelar captura" : "Limpiar";
            txtStudentCode.Enabled = !formLocked;
            cmbFingerSlot.Enabled = !formLocked;
            btnCheckBackend.Enabled = !busy && !_isRegistering;
            btnSession.Enabled = !busy && !_isRegistering;
            btnSession.Text = "Cerrar sesión";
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
