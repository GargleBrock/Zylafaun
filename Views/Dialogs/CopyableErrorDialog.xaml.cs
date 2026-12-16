using System;
using System.Windows;

namespace Zylafaun.Views.Dialogs
{
    public partial class CopyableErrorDialog : Window
    {
        private readonly string _message;

        public CopyableErrorDialog(string title, string message)
        {
            InitializeComponent();

            Title = string.IsNullOrWhiteSpace(title) ? "Error" : title;
            TitleText.Text = Title;

            _message = message ?? string.Empty;
            MessageTextBox.Text = _message;
            MessageTextBox.CaretIndex = 0;
        }

        private void CopyButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(_message);
            }
            catch
            {
                // Clipboard can fail in RDP / locked clipboard scenarios; ignore.
            }
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        public static void Show(Window? owner, string title, string message)
        {
            var dlg = new CopyableErrorDialog(title, message);
            if (owner != null)
                dlg.Owner = owner;
            dlg.ShowDialog();
        }

        public static void Show(Window? owner, string title, Exception exception)
        {
            if (exception == null)
            {
                Show(owner, title, string.Empty);
                return;
            }

            var msg = exception.ToString();
            Show(owner, title, msg);
        }
    }
}
