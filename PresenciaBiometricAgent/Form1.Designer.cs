using System;
using System.Drawing;
using System.Windows.Forms;

namespace PresenciaBiometricAgent
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        // Barra superior (Estado del SDK / Lector y Backend)
        private Panel pnlTopBar;
        private PictureBox picLogo;
        private Label lblTitle;
        private Label lblSubtitle;
        private Panel pnlReaderBadge;
        private Label lblReaderStatus;
        private Panel pnlBackendBadge;
        private Label lblBackendStatus;
        private Button btnCheckBackend;

        // Contenedor principal (2 columnas)
        private TableLayoutPanel tlpMain;

        // Columna izquierda: Visor Biométrico
        private Panel pnlLeftCard;
        private Label lblLeftHeader;
        private Panel pnlFingerprintFrame;
        private PictureBox picFingerprint;
        private Label lblCaptureState;
        private Label lblImageMetrics;
        private FlowLayoutPanel flpReaderActions;
        private Button btnInitReader;
        private Button btnCloseReader;
        private Button btnSaveBmp;

        // Columna derecha: Empadronamiento y Envío a Backend
        private Panel pnlRightCard;
        private Label lblRightHeader;
        private Label lblApiUrl;
        private TextBox txtApiUrl;
        private Button btnSession;
        private Label lblStudentCode;
        private TextBox txtStudentCode;
        private Label lblFingerSlot;
        private ComboBox cmbFingerSlot;
        private Label lblEnrollmentReview;
        private TextBox txtEnrollmentReview;
        private Button btnStartEnrollment;
        private Button btnSaveEnrollment;
        private Button btnRepeatCapture;
        private Button btnClearForm;

        // Panel inferior: Bitácora / Logs
        private Panel pnlBottomCard;
        private Label lblLogsHeader;
        private Button btnClearLogs;
        private RichTextBox rtbLogs;

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                picLogo?.Image?.Dispose();
                picFingerprint?.Image?.Dispose();
                components?.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            this.components = new System.ComponentModel.Container();

            // Paleta moderna oscura (consistente con tu entorno de desarrollo)
            Color bgApp = Color.FromArgb(15, 23, 42);        // #0F172A
            Color bgCard = Color.FromArgb(30, 41, 59);       // #1E293B
            Color bgInput = Color.FromArgb(15, 23, 42);      // #0F172A
            Color borderColor = Color.FromArgb(51, 65, 85);  // #334155
            Color textPrimary = Color.FromArgb(248, 250, 252);
            Color textMuted = Color.FromArgb(148, 163, 184);
            Color accentBlue = Color.FromArgb(59, 130, 246);
            Color accentGreen = Color.FromArgb(16, 185, 129);
            Color accentAmber = Color.FromArgb(245, 158, 11);
            Color accentSlate = Color.FromArgb(71, 85, 105);

            Font fontTitle = new Font("Segoe UI", 13F, FontStyle.Bold);
            Font fontSubtitle = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            Font fontSection = new Font("Segoe UI", 10F, FontStyle.Bold);
            Font fontLabel = new Font("Segoe UI", 9F, FontStyle.Regular);
            Font fontButton = new Font("Segoe UI", 9F, FontStyle.Bold);
            Font fontMono = new Font("Cascadia Mono", 8.5F, FontStyle.Regular);

            // Top Bar
            this.pnlTopBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = bgCard,
                Padding = new Padding(18, 10, 18, 10)
            };

            this.picLogo = new PictureBox
            {
                Size = new Size(52, 52),
                Location = new Point(12, 8),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                TabStop = false
            };

            this.lblTitle = new Label
            {
                Text = "PresenciaBiometricAgent · ZKTeco ZK9500",
                ForeColor = textPrimary,
                Font = fontTitle,
                AutoSize = true,
                Location = new Point(72, 10)
            };

            this.lblSubtitle = new Label
            {
                Text = "Agente local de captura biométrica y envío a presencia-back",
                ForeColor = textMuted,
                Font = fontSubtitle,
                AutoSize = true,
                Location = new Point(73, 38)
            };

            // Badge Lector
            this.pnlReaderBadge = new Panel
            {
                Size = new Size(175, 32),
                Location = new Point(530, 18),
                BackColor = Color.FromArgb(51, 65, 85)
            };
            this.lblReaderStatus = new Label
            {
                Text = "Lector: Desconectado",
                ForeColor = textMuted,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            this.pnlReaderBadge.Controls.Add(this.lblReaderStatus);

            // Badge Backend
            this.pnlBackendBadge = new Panel
            {
                Size = new Size(175, 32),
                Location = new Point(715, 18),
                BackColor = Color.FromArgb(51, 65, 85)
            };
            this.lblBackendStatus = new Label
            {
                Text = "Backend: Sin verificar",
                ForeColor = textMuted,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            this.pnlBackendBadge.Controls.Add(this.lblBackendStatus);

            this.btnCheckBackend = new Button
            {
                Text = "Probar API",
                Size = new Size(92, 32),
                Location = new Point(900, 18),
                BackColor = accentSlate,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand
            };
            this.btnCheckBackend.FlatAppearance.BorderSize = 0;

            this.pnlTopBar.Controls.Add(this.picLogo);
            this.pnlTopBar.Controls.Add(this.lblTitle);
            this.pnlTopBar.Controls.Add(this.lblSubtitle);
            this.pnlTopBar.Controls.Add(this.pnlReaderBadge);
            this.pnlTopBar.Controls.Add(this.pnlBackendBadge);
            this.pnlTopBar.Controls.Add(this.btnCheckBackend);

            // Panel Inferior (Logs)
            this.pnlBottomCard = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 165,
                BackColor = bgCard,
                Padding = new Padding(14, 10, 14, 10)
            };

            this.lblLogsHeader = new Label
            {
                Text = "Bitácora de actividad y diagnóstico",
                ForeColor = textPrimary,
                Font = fontSection,
                AutoSize = true,
                Location = new Point(14, 10)
            };

            this.btnClearLogs = new Button
            {
                Text = "Limpiar log",
                Size = new Size(88, 26),
                Location = new Point(904, 7),
                BackColor = accentSlate,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            this.btnClearLogs.FlatAppearance.BorderSize = 0;

            this.rtbLogs = new RichTextBox
            {
                Location = new Point(14, 38),
                Size = new Size(978, 114),
                BackColor = bgInput,
                ForeColor = textPrimary,
                Font = fontMono,
                ReadOnly = true,
                BorderStyle = BorderStyle.FixedSingle,
                ScrollBars = RichTextBoxScrollBars.Vertical
            };

            this.pnlBottomCard.Controls.Add(this.lblLogsHeader);
            this.pnlBottomCard.Controls.Add(this.btnClearLogs);
            this.pnlBottomCard.Controls.Add(this.rtbLogs);

            // Layout Principal (2 columnas)
            this.tlpMain = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = bgApp,
                Padding = new Padding(14, 14, 14, 8)
            };
            this.tlpMain.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44F));
            this.tlpMain.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 56F));
            this.tlpMain.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Tarjeta Izquierda: Visor Biométrico
            this.pnlLeftCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = bgCard,
                Margin = new Padding(0, 0, 8, 0),
                Padding = new Padding(14)
            };

            this.lblLeftHeader = new Label
            {
                Text = "Captura Biométrica (ZK9500)",
                ForeColor = textPrimary,
                Font = fontSection,
                AutoSize = true,
                Location = new Point(14, 14)
            };

            this.pnlFingerprintFrame = new Panel
            {
                Location = new Point(112, 46),
                Size = new Size(195, 225),
                BackColor = bgInput,
                BorderStyle = BorderStyle.FixedSingle
            };

            this.picFingerprint = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = bgInput
            };
            this.pnlFingerprintFrame.Controls.Add(this.picFingerprint);

            this.lblCaptureState = new Label
            {
                Text = "Estado: Esperando inicialización",
                ForeColor = accentAmber,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                AutoSize = false,
                Size = new Size(390, 22),
                Location = new Point(14, 280),
                TextAlign = ContentAlignment.MiddleCenter
            };

            this.lblImageMetrics = new Label
            {
                Text = "Resolución: -- x --  |  Calidad: --",
                ForeColor = textMuted,
                Font = fontSubtitle,
                AutoSize = false,
                Size = new Size(390, 18),
                Location = new Point(14, 302),
                TextAlign = ContentAlignment.MiddleCenter
            };

            this.flpReaderActions = new FlowLayoutPanel
            {
                Location = new Point(14, 330),
                Size = new Size(392, 38),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };

            this.btnInitReader = new Button
            {
                Text = "Conectar Lector",
                Size = new Size(124, 32),
                BackColor = accentBlue,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 8, 0)
            };
            this.btnInitReader.FlatAppearance.BorderSize = 0;

            this.btnCloseReader = new Button
            {
                Text = "Desconectar",
                Size = new Size(112, 32),
                BackColor = accentSlate,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand,
                Enabled = false,
                Margin = new Padding(0, 0, 8, 0)
            };
            this.btnCloseReader.FlatAppearance.BorderSize = 0;

            this.btnSaveBmp = new Button
            {
                Text = "Guardar BMP",
                Size = new Size(116, 32),
                BackColor = accentSlate,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand,
                Enabled = false
            };
            this.btnSaveBmp.FlatAppearance.BorderSize = 0;

            this.flpReaderActions.Controls.Add(this.btnInitReader);
            this.flpReaderActions.Controls.Add(this.btnCloseReader);
            this.flpReaderActions.Controls.Add(this.btnSaveBmp);

            this.pnlLeftCard.Controls.Add(this.lblLeftHeader);
            this.pnlLeftCard.Controls.Add(this.pnlFingerprintFrame);
            this.pnlLeftCard.Controls.Add(this.lblCaptureState);
            this.pnlLeftCard.Controls.Add(this.lblImageMetrics);
            this.pnlLeftCard.Controls.Add(this.flpReaderActions);

            // Tarjeta Derecha: Empadronamiento y Backend
            this.pnlRightCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = bgCard,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(14)
            };

            this.lblRightHeader = new Label
            {
                Text = "Empadronamiento biométrico",
                ForeColor = textPrimary,
                Font = fontSection,
                AutoSize = true,
                Location = new Point(14, 14)
            };

            this.lblApiUrl = new Label
            {
                Text = "URL Base del Backend",
                ForeColor = textMuted,
                Font = fontLabel,
                AutoSize = true,
                Location = new Point(14, 48)
            };

            this.txtApiUrl = new TextBox
            {
                Text = "http://localhost:8080",
                Location = new Point(14, 70),
                Size = new Size(358, 26),
                BackColor = bgInput,
                ForeColor = textPrimary,
                Font = fontMono,
                BorderStyle = BorderStyle.FixedSingle
            };

            this.btnSession = new Button
            {
                Text = "Iniciar sesión",
                Location = new Point(384, 67),
                Size = new Size(134, 32),
                BackColor = accentSlate,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand
            };
            this.btnSession.FlatAppearance.BorderSize = 0;

            this.lblStudentCode = new Label
            {
                Text = "Código de estudiante",
                ForeColor = textMuted,
                Font = fontLabel,
                AutoSize = true,
                Location = new Point(14, 108)
            };

            this.txtStudentCode = new TextBox
            {
                PlaceholderText = "Ingrese el código de estudiante",
                Location = new Point(14, 130),
                Size = new Size(302, 26),
                BackColor = bgInput,
                ForeColor = textPrimary,
                Font = fontMono,
                BorderStyle = BorderStyle.FixedSingle
            };

            this.lblFingerSlot = new Label
            {
                Text = "Dedo",
                ForeColor = textMuted,
                Font = fontLabel,
                AutoSize = true,
                Location = new Point(328, 108)
            };

            this.cmbFingerSlot = new ComboBox
            {
                Location = new Point(328, 130),
                Size = new Size(190, 26),
                BackColor = bgInput,
                ForeColor = textPrimary,
                Font = fontLabel,
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            this.lblEnrollmentReview = new Label
            {
                Text = "Datos del empadronamiento",
                ForeColor = textMuted,
                Font = fontLabel,
                AutoSize = true,
                Location = new Point(14, 168)
            };

            this.txtEnrollmentReview = new TextBox
            {
                Location = new Point(14, 190),
                Size = new Size(504, 82),
                BackColor = bgInput,
                ForeColor = textPrimary,
                Font = fontLabel,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BorderStyle = BorderStyle.FixedSingle
            };

            this.btnStartEnrollment = new Button
            {
                Text = "Iniciar empadronamiento",
                Location = new Point(14, 294),
                Size = new Size(208, 40),
                BackColor = accentGreen,
                ForeColor = Color.FromArgb(15, 23, 42),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Enabled = false
            };
            this.btnStartEnrollment.FlatAppearance.BorderSize = 0;

            this.btnSaveEnrollment = new Button
            {
                Text = "Guardar empadronamiento",
                Location = new Point(14, 294),
                Size = new Size(208, 40),
                BackColor = accentGreen,
                ForeColor = Color.FromArgb(15, 23, 42),
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand,
                Visible = false
            };
            this.btnSaveEnrollment.FlatAppearance.BorderSize = 0;

            this.btnRepeatCapture = new Button
            {
                Text = "Repetir captura",
                Location = new Point(230, 294),
                Size = new Size(124, 40),
                BackColor = accentSlate,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand,
                Visible = false
            };
            this.btnRepeatCapture.FlatAppearance.BorderSize = 0;

            this.btnClearForm = new Button
            {
                Text = "Limpiar",
                Location = new Point(362, 294),
                Size = new Size(120, 40),
                BackColor = accentSlate,
                ForeColor = textPrimary,
                FlatStyle = FlatStyle.Flat,
                Font = fontButton,
                Cursor = Cursors.Hand
            };
            this.btnClearForm.FlatAppearance.BorderSize = 0;

            this.pnlRightCard.Controls.Add(this.lblRightHeader);
            this.pnlRightCard.Controls.Add(this.lblApiUrl);
            this.pnlRightCard.Controls.Add(this.txtApiUrl);
            this.pnlRightCard.Controls.Add(this.btnSession);
            this.pnlRightCard.Controls.Add(this.lblStudentCode);
            this.pnlRightCard.Controls.Add(this.txtStudentCode);
            this.pnlRightCard.Controls.Add(this.lblFingerSlot);
            this.pnlRightCard.Controls.Add(this.cmbFingerSlot);
            this.pnlRightCard.Controls.Add(this.lblEnrollmentReview);
            this.pnlRightCard.Controls.Add(this.txtEnrollmentReview);
            this.pnlRightCard.Controls.Add(this.btnStartEnrollment);
            this.pnlRightCard.Controls.Add(this.btnSaveEnrollment);
            this.pnlRightCard.Controls.Add(this.btnRepeatCapture);
            this.pnlRightCard.Controls.Add(this.btnClearForm);

            this.tlpMain.Controls.Add(this.pnlLeftCard, 0, 0);
            this.tlpMain.Controls.Add(this.pnlRightCard, 1, 0);

            // Eventos
            this.btnInitReader.Click += new System.EventHandler(this.btnInitReader_Click);
            this.btnCloseReader.Click += new System.EventHandler(this.btnCloseReader_Click);
            this.btnSaveBmp.Click += new System.EventHandler(this.btnSaveBmp_Click);
            this.btnCheckBackend.Click += new System.EventHandler(this.btnCheckBackend_Click);
            this.btnSession.Click += new System.EventHandler(this.btnSession_Click);
            this.btnStartEnrollment.Click += new System.EventHandler(this.btnStartEnrollment_Click);
            this.btnSaveEnrollment.Click += new System.EventHandler(this.btnSaveEnrollment_Click);
            this.btnRepeatCapture.Click += new System.EventHandler(this.btnRepeatCapture_Click);
            this.btnClearForm.Click += new System.EventHandler(this.btnClearForm_Click);
            this.btnClearLogs.Click += new System.EventHandler(this.btnClearLogs_Click);
            this.Load += new System.EventHandler(this.Form1_Load);
            this.FormClosing += new System.Windows.Forms.FormClosingEventHandler(this.Form1_FormClosing);

            // Configuración del Formulario
            this.AutoScaleMode = AutoScaleMode.Font;
            this.BackColor = bgApp;
            this.ClientSize = new Size(1020, 620);
            this.MinimumSize = new Size(920, 560);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.Text = "PresenciaBiometricAgent — ZKTeco ZK9500";

            this.Controls.Add(this.tlpMain);
            this.Controls.Add(this.pnlBottomCard);
            this.Controls.Add(this.pnlTopBar);
        }

        #endregion
    }
}
