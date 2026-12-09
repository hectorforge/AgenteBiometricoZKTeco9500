namespace PresenciaBiometricAgent
{
    internal sealed class LoginDialog : Form
    {
        private readonly TextBox _username = new() { Dock = DockStyle.Top, MaxLength = 50 };
        private readonly TextBox _password = new() { Dock = DockStyle.Top, UseSystemPasswordChar = true };

        public string Username => _username.Text.Trim();
        public string Password => _password.Text;

        public LoginDialog()
        {
            Text = "Iniciar sesión en el backend";
            ClientSize = new Size(360, 160);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.Font;

            var fields = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(12)
            };
            fields.Controls.Add(new Label { Text = "Nombre de usuario", AutoSize = true }, 0, 0);
            fields.Controls.Add(_username, 0, 1);
            fields.Controls.Add(new Label { Text = "Contraseña", AutoSize = true }, 0, 2);
            fields.Controls.Add(_password, 0, 3);

            var submit = new Button { Text = "Ingresar", AutoSize = true };
            var cancel = new Button { Text = "Cancelar", AutoSize = true, DialogResult = DialogResult.Cancel };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(submit);
            fields.Controls.Add(buttons, 0, 4);
            Controls.Add(fields);
            AcceptButton = submit;
            CancelButton = cancel;
            ActiveControl = _username;

            submit.Click += (_, _) =>
            {
                if (Username.Length == 0 || Password.Length == 0)
                {
                    MessageBox.Show(this, "Ingrese su nombre de usuario y contraseña.", Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                DialogResult = DialogResult.OK;
            };
        }
    }
}
