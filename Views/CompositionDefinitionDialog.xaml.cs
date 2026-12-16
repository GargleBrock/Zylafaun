using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    public partial class CompositionDefinitionDialog : Window, INotifyPropertyChanged
    {
        // ...existing code...

        private string _formText = string.Empty;
        public string FormText
        {
            get => _formText;
            set
            {
                if (_formText == value) return;
                _formText = value;
                OnPropertyChanged();
            }
        }

        // ...existing code...

        private void FormButton_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new DummyFormDialog
            {
                Owner = this
            };
            dlg.ShowDialog();
        }

        // ...existing code...
    }
}