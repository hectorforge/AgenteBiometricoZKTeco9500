using PresenciaBiometricAgent.api;

namespace PresenciaBiometricAgent
{
    internal sealed class LoginDialog : Form
    {
        private readonly TextBox _backend = new() { Dock = DockStyle.Top };
        private readonly TextBox _username = new() { Dock = DockStyle.Top, MaxLength = 50 };
        private readonly TextBox _password = new() { Dock = DockStyle.Top, UseSystemPasswordChar = true };
        private readonly Label _status = new() { AutoSize = true, MaximumSize = new Size(360, 0) };
        private readonly Button _submit = new() { Text = "Ingresar", AutoSize = true };

        public event Action<string, BackendSession>? SignedIn;

        public LoginDialog(string baseUrl)
        {
            Text = "Enrolamiento de huellas · Iniciar sesión";
            ClientSize = new Size(395, 255);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoScaleMode = AutoScaleMode.Font;
            _backend.Text = baseUrl;

            var fields = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 8,
                Padding = new Padding(12)
            };
            for (int row = 0; row < fields.RowCount; row++)
                fields.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            fields.Controls.Add(new Label { Text = "URL del backend", AutoSize = true }, 0, 0);
            fields.Controls.Add(_backend, 0, 1);
            fields.Controls.Add(new Label { Text = "Nombre de usuario", AutoSize = true }, 0, 2);
            fields.Controls.Add(_username, 0, 3);
            fields.Controls.Add(new Label { Text = "Contraseña", AutoSize = true }, 0, 4);
            fields.Controls.Add(_password, 0, 5);
            fields.Controls.Add(_status, 0, 6);

            var cancel = new Button { Text = "Salir", AutoSize = true };
            cancel.Click += (_, _) => Close();
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(_submit);
            fields.Controls.Add(buttons, 0, 7);
            Controls.Add(fields);
            AcceptButton = _submit;
            CancelButton = cancel;
            ActiveControl = _username;
            _submit.Click += async (_, _) => await SignInAsync();
        }

        private async Task SignInAsync()
        {
            string username = _username.Text.Trim();
            if (username.Length == 0 || _password.Text.Length == 0)
            {
                ShowError("Ingresa tu nombre de usuario y contraseña.");
                return;
            }

            var baseUrl = _backend.Text.Trim();
            _submit.Enabled = _backend.Enabled = _username.Enabled = _password.Enabled = false;
            _status.ForeColor = SystemColors.ControlText;
            _status.Text = "Validando sesión…";
            try
            {
                using var client = new BackendClient(baseUrl);
                var (session, message) = await client.LoginAsync(username, _password.Text);
                if (IsDisposed) return;

                _password.Clear();
                if (session != null)
                    SignedIn?.Invoke(baseUrl, session);
                else
                {
                    ShowError(message);
                }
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
                    _submit.Enabled = _backend.Enabled = _username.Enabled = _password.Enabled = true;
                    _password.Focus();
                }
            }
        }

        private void ShowError(string message)
        {
            _status.ForeColor = Color.Firebrick;
            _status.Text = message;
        }
    }
}
