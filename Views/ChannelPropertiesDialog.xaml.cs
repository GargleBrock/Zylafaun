using System.Windows;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// One channel's properties: its number in the channel's colour, its name (editable), and
    /// the Monophonic setting. Nothing is written until OK or the green check; Cancel and the
    /// red X close without writing (his orders 2026-10-26 and 2026-10-27).
    /// </summary>
    public partial class ChannelPropertiesDialog : DialogLiteWindow
    {
        private readonly Composition? _composition;
        private readonly ChannelMetadata? _metadata;
        private readonly int _channelIndex;

        public ChannelPropertiesDialog(int channelIndex, ChannelMetadata? metadata, Composition? composition = null)
        {
            InitializeComponent();
            _channelIndex = channelIndex;
            _metadata = metadata;
            _composition = composition;
            Populate();
        }

        private void Populate()
        {
            ChannelNumberRun.Text = _channelIndex.ToString();
            var numberBrush = new SolidColorBrush(NoteChannelColors.FillColor(_channelIndex));
            numberBrush.Freeze();
            ChannelNumberRun.Foreground = numberBrush;

            if (_metadata != null)
            {
                NameBox.Text = _metadata.Name ?? string.Empty;
                NameBox.IsEnabled = true;
                MonophonicCheck.IsChecked = _metadata.IsMonophonic;
                MonophonicCheck.IsEnabled = true;
                UnsupportedBlock.Visibility = Visibility.Collapsed;
            }
            else
            {
                NameBox.IsEnabled = false;
                MonophonicCheck.IsChecked = true;
                MonophonicCheck.IsEnabled = false;
                UnsupportedBlock.Visibility = Visibility.Visible;
            }
        }

        /// <summary>
        /// Writes what the dialog shows. An emptied name box leaves the name as it was.
        /// </summary>
        private void Apply()
        {
            if (_metadata == null) return;

            string name = NameBox.Text.Trim();
            if (name.Length > 0 && name != _metadata.Name)
            {
                if (_composition == null || !_composition.RenameChannel(_channelIndex, name))
                    _metadata.Name = name;
            }
            _metadata.IsMonophonic = MonophonicCheck.IsChecked == true;
        }

        protected override void Accept()
        {
            Apply();
            base.Accept();
        }

        private void Ok_Click(object sender, RoutedEventArgs e) => Accept();
    }
}
