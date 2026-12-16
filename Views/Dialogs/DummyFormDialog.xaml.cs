using System.Windows;

namespace Zylafaun.Views.Dialogs
{
    public partial class DummyFormDialog : Window
    {
        public DummyFormDialog()
        {
            InitializeComponent();
        }

        private void Ok_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
