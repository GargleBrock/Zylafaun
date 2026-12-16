using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Navigation;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// Read-only display of the GNU General Public Licence v3 that covers the Zylafaun
    /// application, plus a note about the separately-licenced Cantus Index corpus data.
    /// </summary>
    public partial class LicenceDialog : Window
    {
        public LicenceDialog()
        {
            InitializeComponent();
            Cc0TextBox.Text = LoadLicenceText();
        }

        private static string LoadLicenceText()
        {
            var asm = Assembly.GetExecutingAssembly();
            // Embedded resource name: <RootNamespace>.<path-with-dots>
            // File: LICENSE.txt  →  Zylafaun.LICENSE.txt
            var resourceName = "Zylafaun.LICENSE.txt";
            using var stream = asm.GetManifestResourceStream(resourceName);
            if (stream is null)
                return "(Licence text unavailable — see LICENSE.txt in the source tree.)";
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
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
