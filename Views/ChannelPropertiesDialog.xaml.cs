using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// One channel's properties: its number in the channel's colour, its name (editable), the
    /// Monophonic setting, the MIDI message its aftertouch is sent as (D281 tenth and
    /// fourteenth amendments; until one is chosen here, that of the voice's MIDI number,
    /// fifteenth amendment), its Expression (D281 thirteenth amendment), and whether the voice
    /// has a mod wheel lane of its own (D281 fourteenth amendment, his "5a."). Nothing is written
    /// until OK or the green check; Cancel and the red X close without writing (his orders
    /// 2026-10-26 and 2026-10-27).
    /// </summary>
    public partial class ChannelPropertiesDialog : DialogLiteWindow
    {
        private readonly Composition? _composition;
        private readonly ChannelMetadata? _metadata;
        private readonly int _channelIndex;

        // The setting of the voice's MIDI number on this computer, and the setting the window
        // opened with.
        private readonly ChannelAftertouch _numberAftertouch;
        private readonly ChannelAftertouch _openingAftertouch;

        /// <param name="channelIndex">The channel.</param>
        /// <param name="metadata">Its settings, or null where channels have none.</param>
        /// <param name="composition">The piece the channel belongs to.</param>
        /// <param name="instrumentSettings">How the instrument on each MIDI number is played; null: nothing is set.</param>
        public ChannelPropertiesDialog(int channelIndex, ChannelMetadata? metadata, Composition? composition = null,
            MidiInstrumentSettings? instrumentSettings = null)
        {
            InitializeComponent();
            _channelIndex = channelIndex;
            _metadata = metadata;
            _composition = composition;
            instrumentSettings ??= new MidiInstrumentSettings();
            int soundingChannel = composition == null ? -1 : StaffMidiNumbers.SoundingChannelOf(composition, channelIndex);
            _numberAftertouch = instrumentSettings.AftertouchInForce(null, soundingChannel);
            _openingAftertouch = instrumentSettings.AftertouchInForce(metadata, soundingChannel);
            ConfirmRemoval = AskBeforeRemoving;
            Populate();
        }

        private void Populate()
        {
            foreach (var entry in AftertouchMessageEntry.All) AftertouchMessageList.Items.Add(entry);
            HighestModWheelValueSlider.Value = _openingAftertouch.HighestModWheelValue;
            AftertouchMessageList.SelectedItem = AftertouchMessageEntry.Of(_openingAftertouch.Message);
            ShowHighestModWheelValue();
            ExpressionSlider.Value = _metadata?.Expression ?? ChannelMetadata.FullExpression;
            ShowExpression();
            ModWheelLaneCheck.IsChecked = _metadata?.ModWheelCurve != null;
            // A new lane spans the piece's bars, so it needs the composition as well as the channel.
            ModWheelLaneCheck.IsEnabled = _metadata != null && _composition != null;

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

        /// <summary>The setting the window shows, whether or not it has been written.</summary>
        private ChannelAftertouch ShownAftertouch => new(
            (AftertouchMessageList.SelectedItem as AftertouchMessageEntry)?.Message ?? AftertouchMessage.KeyPressure,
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

        /// <summary>The Expression the window shows, whether or not it has been written.</summary>
        private int ShownExpression => (int)System.Math.Round(ExpressionSlider.Value);

        private void ExpressionSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
            => ShowExpression();

        /// <summary>The Expression slider's number beside it.</summary>
        private void ShowExpression()
        {
            // Raised while the window is still being read from its XAML.
            if (ExpressionText == null || ExpressionSlider == null) return;
            ExpressionText.Text = ShownExpression.ToString();
            bool usable = _metadata != null;
            ExpressionSlider.IsEnabled = usable;
            ExpressionText.Opacity = usable ? 1.0 : 0.4;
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

            // Written only when it was changed here. A voice set to what its MIDI number has
            // holds no setting of its own, so it goes on having its number's.
            var aftertouch = ShownAftertouch;
            if (aftertouch != _openingAftertouch)
            {
                var own = aftertouch == _numberAftertouch ? null : aftertouch;
                if (_composition == null || !_composition.SetChannelAftertouch(_channelIndex, own))
                    _metadata.Aftertouch = own;
            }

            int expression = ShownExpression;
            if (_composition == null || !_composition.SetChannelExpression(_channelIndex, expression))
                _metadata.Expression = expression;

            ApplyModWheelLane();
        }

        /// <summary>
        /// Makes the voice's mod wheel lane, flat at <see cref="Composition.NewModWheelLaneValue"/>,
        /// or removes it after asking, since its curve is his work (D281 fourteenth amendment).
        /// </summary>
        private void ApplyModWheelLane()
        {
            if (_metadata == null || _composition == null) return;
            bool wanted = ModWheelLaneCheck.IsChecked == true;
            bool present = _metadata.ModWheelCurve != null;
            if (wanted && !present)
            {
                var curve = _composition.NewModWheelCurve();
                if (!_composition.SetChannelModWheelCurve(_channelIndex, curve))
                    _metadata.ModWheelCurve = curve;
            }
            else if (!wanted && present)
            {
                string voice = string.IsNullOrWhiteSpace(_metadata.Name) ? $"channel {_channelIndex}" : _metadata.Name!;
                if (!ConfirmRemoval($"Remove the mod wheel lane of {voice}, and the curve drawn in it?"))
                    return;
                if (!_composition.SetChannelModWheelCurve(_channelIndex, null))
                    _metadata.ModWheelCurve = null;
            }
        }

        /// <summary>
        /// Asked before a lane and its curve are removed; true removes them. Replaceable so a test
        /// can answer without a box on screen.
        /// </summary>
        internal System.Func<string, bool> ConfirmRemoval { get; set; }

        private bool AskBeforeRemoving(string message) => MessageBoxLite.ShowConfirmOverride(
            message, "Mod wheel lane", this, "Remove", "Keep it", MessageBoxLiteMode.DeletionWarning);

        protected override void Accept()
        {
            Apply();
            base.Accept();
        }

        private void Ok_Click(object sender, RoutedEventArgs e) => Accept();
    }
}
