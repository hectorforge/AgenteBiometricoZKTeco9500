using System.Drawing.Drawing2D;
using PresenciaBiometricAgent.api;

namespace PresenciaBiometricAgent;

internal sealed class LoginDialog : Form
{
    private static readonly Color Card = Color.FromArgb(27, 37, 55);
    private static readonly Color Input = Color.FromArgb(17, 25, 40);
    private static readonly Color TextColor = Color.FromArgb(235, 242, 250);
    private static readonly Color Muted = Color.FromArgb(172, 188, 207);

    private readonly TextBox _backend = Field("URL del backend");
    private readonly TextBox _username = Field("Nombre de usuario");
    private readonly TextBox _password = Field("Contraseña");
    private readonly Button _submit = ActionButton("Ingresar", Color.FromArgb(37, 99, 235));
    private readonly Button _showPassword = ActionButton(string.Empty, Input);
    private readonly PictureBox _logo = new() { SizeMode = PictureBoxSizeMode.Zoom, Dock = DockStyle.Fill };
    private readonly TableLayoutPanel _diagnostics = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Visible = false };
    private readonly RichTextBox _log = new()
    {
        Dock = DockStyle.Fill, ReadOnly = true, BackColor = Input,
        ForeColor = Color.FromArgb(253, 187, 131), BorderStyle = BorderStyle.None,
        ScrollBars = RichTextBoxScrollBars.Vertical, DetectUrls = false
    };
    private readonly ToolTip _passwordHint = new();

    public event Action<string, BackendSession>? SignedIn;

    public LoginDialog(string baseUrl, string title)
    {
        Text = title + " · Iniciar sesión";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Font;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Input;
        Font = new Font("Segoe UI", 10);

        _backend.Text = baseUrl;
        _username.MaxLength = 50;
        _username.PlaceholderText = "Ingresa tu nombre de usuario";
        _password.PlaceholderText = "Ingresa tu contraseña";
        _password.UseSystemPasswordChar = true;
        _showPassword.AccessibleName = "Mostrar contraseña";
        _passwordHint.SetToolTip(_showPassword, _showPassword.AccessibleName);
        _showPassword.Paint += DrawPasswordIcon;
        _showPassword.Click += (_, _) => TogglePassword();

        var card = new TableLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
            BackColor = Card, Padding = new Padding(30, 0, 30, 24), Margin = new Padding(18)
        };
        card.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 382));
        var accent = new Panel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 14) };
        accent.Paint += (_, e) =>
        {
            if (accent.ClientSize.Width <= 0 || accent.ClientSize.Height <= 0) return;
            using var brush = new LinearGradientBrush(accent.ClientRectangle, Color.RoyalBlue, Color.RoyalBlue,
                LinearGradientMode.Horizontal);
            brush.InterpolationColors = new ColorBlend
            {
                Colors = [Color.RoyalBlue, Color.Gold, Color.RoyalBlue], Positions = [0, .5f, 1]
            };
            e.Graphics.FillRectangle(brush, accent.ClientRectangle);
        };
        AddRow(card, accent, 20);
        string logoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "images", "epis.png");
        if (File.Exists(logoPath))
        {
            using var source = Image.FromFile(logoPath);
            _logo.Image = new Bitmap(source);
        }
        AddRow(card, _logo, 108);
        var heading = Caption(title);
        heading.Font = new Font("Segoe UI", 20, FontStyle.Bold);
        heading.Dock = DockStyle.Fill;
        heading.TextAlign = ContentAlignment.MiddleCenter;
        AddRow(card, heading);
        var subtitle = Caption("Iniciar sesión");
        subtitle.Dock = DockStyle.Fill;
        subtitle.TextAlign = ContentAlignment.MiddleCenter;
        subtitle.ForeColor = Muted;
        subtitle.Margin = new Padding(0, 0, 0, 18);
        AddRow(card, subtitle);
        AddRow(card, Caption("URL del backend"));
        AddRow(card, FieldContainer(_backend), 46);
        AddRow(card, Caption("Nombre de usuario"));
        AddRow(card, FieldContainer(_username), 46);
        AddRow(card, Caption("Contraseña"));
        AddRow(card, FieldContainer(_password, _showPassword), 46);

        var actions = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 16, 0, 0) };
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 66));
        actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        var cancel = ActionButton("Salir", Input);
        cancel.Margin = new Padding(8, 0, 0, 0);
        cancel.Click += (_, _) => Close();
        actions.Controls.Add(_submit, 0, 0);
        actions.Controls.Add(cancel, 1, 0);
        AddRow(card, actions, 58);

        AddRow(_diagnostics, Caption("Bitácora de inicio de sesión"));
        AddRow(_diagnostics, _log, 76);
        AddRow(card, _diagnostics);

        var background = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false };
        background.Controls.Add(card);
        Controls.Add(background);
        AcceptButton = _submit;
        CancelButton = cancel;
        ActiveControl = _username;
        _submit.Click += async (_, _) => await SignInAsync();
    }

    private static TextBox Field(string name) => new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, AccessibleName = name,
        BackColor = Input, ForeColor = TextColor, Margin = new Padding(12, 8, 10, 0)
    };

    private static Control FieldContainer(TextBox input, Button? accessory = null)
    {
        var field = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Input, BorderStyle = BorderStyle.FixedSingle,
            ColumnCount = accessory == null ? 1 : 2, Margin = new Padding(0, 0, 0, 6)
        };
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        field.Controls.Add(input, 0, 0);
        if (accessory != null)
        {
            field.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
            accessory.Margin = new Padding(0);
            field.Controls.Add(accessory, 1, 0);
        }
        return field;
    }

    private static Label Caption(string text) => new()
    {
        Text = text, ForeColor = TextColor, AutoSize = true, Margin = new Padding(0, 5, 0, 5)
    };

    private static Button ActionButton(string text, Color color)
    {
        var button = new Button
        {
            Text = text, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
            ForeColor = TextColor, BackColor = color, Margin = new Padding(0)
        };
        button.FlatAppearance.BorderSize = 0;
        return button;
    }

    private static void AddRow(TableLayoutPanel panel, Control control, int height = 0)
    {
        panel.Controls.Add(control, 0, panel.RowCount++);
        panel.RowStyles.Add(height > 0 ? new RowStyle(SizeType.Absolute, height) : new RowStyle(SizeType.AutoSize));
    }

    private void TogglePassword()
    {
        _password.UseSystemPasswordChar = !_password.UseSystemPasswordChar;
        _showPassword.AccessibleName = _password.UseSystemPasswordChar ? "Mostrar contraseña" : "Ocultar contraseña";
        _passwordHint.SetToolTip(_showPassword, _showPassword.AccessibleName);
        _showPassword.Invalidate();
    }

    private void DrawPasswordIcon(object? sender, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        float x = _showPassword.ClientSize.Width / 2f;
        float y = _showPassword.ClientSize.Height / 2f;
        using var pen = new Pen(_showPassword.Enabled ? Muted : SystemColors.GrayText, 1.6f);
        using var outline = new GraphicsPath();
        outline.AddBezier(x - 10, y, x - 4, y - 8, x + 4, y - 8, x + 10, y);
        outline.AddBezier(x + 10, y, x + 4, y + 8, x - 4, y + 8, x - 10, y);
        e.Graphics.DrawPath(pen, outline);
        e.Graphics.DrawEllipse(pen, x - 3, y - 3, 6, 6);
        if (!_password.UseSystemPasswordChar)
            e.Graphics.DrawLine(pen, x - 9, y + 8, x + 9, y - 8);
    }

    private async Task SignInAsync()
    {
        if (!_submit.Enabled) return;
        string username = _username.Text.Trim();
        if (username.Length == 0 || _password.Text.Length == 0)
        {
            ShowError("Ingresa tu nombre de usuario y contraseña.");
            return;
        }

        string baseUrl = _backend.Text.Trim();
        _submit.Enabled = _backend.Enabled = _username.Enabled = _password.Enabled = _showPassword.Enabled = false;
        _submit.Text = "Validando sesión…";
        if (!_password.UseSystemPasswordChar) TogglePassword();
        try
        {
            using var client = new BackendClient(baseUrl);
            var (session, message) = await client.LoginAsync(username, _password.Text);
            if (IsDisposed) return;
            _password.Clear();
            if (session != null) SignedIn?.Invoke(baseUrl, session);
            else ShowError(message);
        }
        catch (ArgumentException ex)
        {
            if (!IsDisposed) ShowError(ex.Message);
        }
        catch (HttpRequestException)
        {
            if (!IsDisposed) ShowError("No se pudo conectar al backend. Revisa la URL y vuelve a intentar.");
        }
        catch (TaskCanceledException)
        {
            if (!IsDisposed) ShowError("El backend tardó en responder. Vuelve a intentar.");
        }
        finally
        {
            if (!IsDisposed)
            {
                _submit.Enabled = _backend.Enabled = _username.Enabled = _password.Enabled = _showPassword.Enabled = true;
                _submit.Text = "Ingresar";
                _password.Focus();
            }
        }
    }

    internal void ShowError(string message)
    {
        _diagnostics.Visible = true;
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        _log.SelectionStart = _log.TextLength;
        _log.ScrollToCaret();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _logo.Image?.Dispose();
            _passwordHint.Dispose();
        }
        base.Dispose(disposing);
    }
}
