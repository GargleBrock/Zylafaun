using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// One channel's properties: its number in the channel's colour, its name (editable), the
    /// Monophonic setting, and the MIDI message its aftertouch is sent as (D281 tenth
    /// amendment). Nothing is written until OK or the green check; Cancel and the red X close
    /// without writing (his orders 2026-10-26 and 2026-10-27).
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
            AftertouchMessageList.Items.Add(new DropListEntry(AftertouchMessage.KeyPressure, "Key pressure"));
            AftertouchMessageList.Items.Add(new DropListEntry(AftertouchMessage.ModWheel, "Mod wheel"));
            var aftertouch = _metadata?.Aftertouch ?? ChannelAftertouch.Default;
            HighestModWheelValueSlider.Value = aftertouch.HighestModWheelValue;
            AftertouchMessageList.SelectedIndex = aftertouch.Message == AftertouchMessage.ModWheel ? 1 : 0;
            ShowHighestModWheelValue();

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
                AftertouchMessageList.IsEnabled = false;
                UnsupportedBlock.Visibility = Visibility.Visible;
            }
        }

        /// <summary>One message as the Aftertouch message list shows it.</summary>
        private sealed record DropListEntry(AftertouchMessage Message, string Name)
        {
            public override string ToString() => Name;
        }

        /// <summary>The setting the window shows, whether or not it has been written.</summary>
        private ChannelAftertouch ShownAftertouch => new(
            (AftertouchMessageList.SelectedItem as DropListEntry)?.Message ?? AftertouchMessage.KeyPressure,
            (int)System.Math.Round(HighestModWheelValueSlider.Value));

        private void AftertouchMessageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
            => ShowHighestModWheelValue();

        private void HighestModWheelValueSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
            => ShowHighestModWheelValue();

        /// <summary>The slider's number beside it; both are for the mod wheel alone.</summary>
        private void ShowHighestModWheelValue()
        {
            // Raised while the window is still being read from its XAML.
            if (HighestModWheelValueText == null || AftertouchMessageList == null) return;
            var shown = ShownAftertouch;
            HighestModWheelValueText.Text = shown.HighestModWheelValue.ToString();
            bool usable = _metadata != null && shown.Message == AftertouchMessage.ModWheel;
            HighestModWheelValueSlider.IsEnabled = usable;
            HighestModWheelValueText.Opacity = usable ? 1.0 : 0.4;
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

            var aftertouch = ShownAftertouch;
            if (_composition == null || !_composition.SetChannelAftertouch(_channelIndex, aftertouch))
                _metadata.Aftertouch = aftertouch;
        }

        protected override void Accept()
        {
            Apply();
            base.Accept();
        }

        private void Ok_Click(object sender, RoutedEventArgs e) => Accept();
    }
}
