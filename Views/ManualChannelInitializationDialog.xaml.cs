using System.Windows;

namespace Zylafaun.Views
{
    /// <summary>
    /// Interaction logic for ManualChannelInitializationDialog.xaml
    /// Stub dialog for manual channel initialization
    /// </summary>
    public partial class ManualChannelInitializationDialog : Window
    {
        public ManualChannelInitializationDialog()
        {
            InitializeComponent();
        }

        private void OK_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
