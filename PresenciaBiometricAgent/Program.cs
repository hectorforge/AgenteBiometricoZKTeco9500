using System;
using System.Threading;
using System.Windows.Forms;

namespace PresenciaBiometricAgent
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += OnThreadException;
            AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

            ApplicationConfiguration.Initialize();
            using var context = new ApplicationContext();
            ShowLogin("http://localhost:8080");
            Application.Run(context);

            void ShowLogin(string baseUrl)
            {
                var login = new LoginDialog(baseUrl, "Enrolamiento de huellas");
                login.SignedIn += (url, session) =>
                {
                    var enrollment = new Form1(url, session);
                    enrollment.SignedOut += () => ShowLogin(url);
                    ShowForm(enrollment);
                };
                ShowForm(login);
            }

            void ShowForm(Form next)
            {
                var previous = context.MainForm;
                context.MainForm = next;
                next.Show();
                previous?.Close();
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            MessageBox.Show(
                $"Se produjo un error inesperado en la interfaz:\n\n{e.Exception.Message}",
                "Error en PresenciaBiometricAgent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            string message = e.ExceptionObject is Exception ex
                ? ex.Message
                : "Error crítico no controlado en segundo plano.";

            MessageBox.Show(
                $"Se produjo un error crítico:\n\n{message}",
                "Error crítico — PresenciaBiometricAgent",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
