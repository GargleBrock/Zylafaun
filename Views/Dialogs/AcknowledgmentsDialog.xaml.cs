using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// Scrollable acknowledgments window — Cantus Index corpus, graphics, and third-party libraries.
    /// </summary>
    public partial class AcknowledgmentsDialog : Window
    {
        public AcknowledgmentsDialog()
        {
            InitializeComponent();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void Hyperlink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = e.Uri.AbsoluteUri,
                    UseShellExecute = true
                });
            }
            catch
            {
                // Ignore navigation failures silently
            }
            e.Handled = true;
        }
    }
}
