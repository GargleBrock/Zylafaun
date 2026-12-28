using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Services.Meters;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs
{
    public partial class SharedSettingsDialog : DialogLiteWindow
    {
        private readonly SharedSettingsStore _store;
        private readonly SharedSettings _settings;
        private readonly MeterRegistry? _meterRegistry;
        private readonly MeterMapStore? _meterMapStore;
        private readonly Action<double>? _beatLineOpacityPreview;
        private readonly double _originalBeatLineOpacityPercent;
        private bool _suppressBeatLinePreview;

        public SharedSettingsDialog()
            : this(new SharedSettingsStore(), null)
        {
        }

        public SharedSettingsDialog(SharedSettingsStore store, Action<double>? beatLineOpacityPreview)
        {
            InitializeComponent();
            _store = store;
            _settings = _store.Load();
            _beatLineOpacityPreview = beatLineOpacityPreview;
            _originalBeatLineOpacityPercent = _settings.BeatLineOpacityPercent;

            _meterRegistry = MeterRegistry.Instance;
            _meterMapStore = new MeterMapStore();

            LoadToUi();
            Closed += SharedSettingsDialog_Closed;
        }

        public SharedSettings Settings => _settings;

        private void LoadToUi()
        {
            DefaultTempoTextBox.Text = _settings.DefaultCompositionTempo.ToString();

            var fps = _settings.PlaybackFramesPerSecond;
            var index = fps switch { 24 => 0, 100 => 2, _ => 1 };
            PlaybackFpsCombo.SelectedIndex = index;

            // D501: the unit a tempo is shown in.
            bool milliseconds = TempoUnitSetting.Read(_settings) == TempoUnit.MillisecondsPerCrotchet;
            TempoUnitBpmRadio.IsChecked = !milliseconds;
            TempoUnitMillisecondsRadio.IsChecked = milliseconds;

            // D568: how often bar numbers appear, and whether the piano roll follows.
            BarNumberIntervalList.Items.Clear();
            foreach (BarNumberInterval choice in Enum.GetValues<BarNumberInterval>())
                BarNumberIntervalList.Items.Add(new ComboBoxItem { Content = BarNumbering.Words(choice), Tag = choice });
            var interval = BarNumbering.Read(_settings);
            BarNumberIntervalList.SelectedIndex = Array.IndexOf(Enum.GetValues<BarNumberInterval>(), interval);
            BarNumbersInPianoRollCheck.IsChecked = _settings.BarNumbersInPianoRoll;

            // D552 sixth amendment: whether an alto voice opens in the alto clef.
            AltoVoiceInAltoClefCheck.IsChecked = _settings.AltoVoiceInAltoClef;
            HighlightClickedTreeNodeCheck.IsChecked = _settings.HighlightClickedTreeNode;   // D515 fifth amendment

            MonophonicMovePromptCheck.IsChecked = _settings.MonophonicMoveAlwaysPrompt;
            KeepEmptyBarsAfterLastNoteCheck.IsChecked = _settings.KeepEmptyBarsAfterLastNoteOnSave;
            NotifyOnUserEventChangeCheck.IsChecked = _settings.ConfirmBeforeSystemModifiesUserEvents;
            AskWhenLastChordBreaksStyleRuleCheck.IsChecked = _settings.AskWhenLastChordBreaksStyleRule;
            OfferChordalBlockAtPhraseOpeningsCheck.IsChecked = _settings.OfferChordalBlockAtPhraseOpenings;
            CaptureFullNoteAnnotationsCheck.IsChecked = _settings.CaptureFullNoteAnnotations;
            UseDuctusPipelineCheck.IsChecked = _settings.UseDuctusPipeline;
            DuctusThirdLeapFrequencySlider.Value = Math.Clamp(_settings.DuctusThirdLeapFrequencyPercent, 0.0, 100.0);
            DuctusFourthLeapFrequencySlider.Value = Math.Clamp(_settings.DuctusFourthLeapFrequencyPercent, 0.0, 100.0);
            DuctusPostLeapOppositeStepsTextBox.Text = Math.Clamp(_settings.DuctusPostLeapOppositeStepsRequired, 0, 8).ToString();
            UpdateDuctusLeapFrequencyText();

            SketchMinSectionWidthTextBox.Text =
                ((int)Math.Round(Math.Clamp(_settings.SketchMinSectionWidthPx, 20.0, 300.0))).ToString();

            _suppressBeatLinePreview = true;
            BeatLineOpacitySlider.Value = Math.Clamp(_settings.BeatLineOpacityPercent, 0.0, 100.0);
            BeatLineOpacityValueText.Text = $"{Math.Round(BeatLineOpacitySlider.Value):0}%";
            _suppressBeatLinePreview = false;

            AccentLineOpacitySlider.Value = Math.Clamp(_settings.AccentLevelLineOpacityPercent, 0.0, 100.0);
            AccentLineOpacityValueText.Text = $"{Math.Round(AccentLineOpacitySlider.Value):0}%";

            BCBoundaryLineBrightnessSlider.Value = Math.Clamp(_settings.BCBoundaryLineBrightnessPercent, 0.0, 100.0);
            EFBoundaryLineBrightnessSlider.Value = Math.Clamp(_settings.EFBoundaryLineBrightnessPercent, 0.0, 100.0);
            BoundaryLineDimmingSlider.Value = Math.Clamp(_settings.BoundaryLineShortLaneDimmingPercent, 0.0, 100.0);
            UpdateBoundaryLineValueTexts();
        }

        private bool SaveFromUi(out string error)
        {
            error = string.Empty;

            if (!int.TryParse(DefaultTempoTextBox.Text, out var tempo) || tempo < 1 || tempo > 999)
            {
                error = "Default tempo must be an integer 1-999.";
                return false;
            }
            _settings.DefaultCompositionTempo = tempo;

            var fps = PlaybackFpsCombo.SelectedIndex switch { 0 => 24, 2 => 100, _ => 30 };
            _settings.PlaybackFramesPerSecond = fps;

            // D501: kept by name, and mirrored into the runtime value so the next tempo
            // reading uses it without a restart.
            var tempoUnit = TempoUnitMillisecondsRadio.IsChecked == true
                ? TempoUnit.MillisecondsPerCrotchet
                : TempoUnit.BeatsPerMinute;
            _settings.TempoUnit = tempoUnit.ToString();
            TempoUnitSetting.Current = tempoUnit;

            // D568: kept by name; put in force on OK (below, once the file is written).
            if (BarNumberIntervalList.SelectedItem is ComboBoxItem { Tag: BarNumberInterval pickedInterval })
                _settings.BarNumberInterval = pickedInterval;
            _settings.BarNumbersInPianoRoll = BarNumbersInPianoRollCheck.IsChecked == true;
            _settings.AltoVoiceInAltoClef = AltoVoiceInAltoClefCheck.IsChecked == true;   // D552 sixth amendment
            _settings.HighlightClickedTreeNode = HighlightClickedTreeNodeCheck.IsChecked == true;   // D515 fifth amendment

            _settings.MonophonicMoveAlwaysPrompt = MonophonicMovePromptCheck.IsChecked == true;
            _settings.KeepEmptyBarsAfterLastNoteOnSave = KeepEmptyBarsAfterLastNoteCheck.IsChecked == true;
            _settings.ConfirmBeforeSystemModifiesUserEvents = NotifyOnUserEventChangeCheck.IsChecked == true;
            _settings.AskWhenLastChordBreaksStyleRule = AskWhenLastChordBreaksStyleRuleCheck.IsChecked == true;
            _settings.OfferChordalBlockAtPhraseOpenings = OfferChordalBlockAtPhraseOpeningsCheck.IsChecked == true;
            _settings.CaptureFullNoteAnnotations = CaptureFullNoteAnnotationsCheck.IsChecked == true;
            _settings.UseDuctusPipeline = UseDuctusPipelineCheck.IsChecked == true;
            _settings.DuctusThirdLeapFrequencyPercent = Math.Clamp(DuctusThirdLeapFrequencySlider.Value, 0.0, 100.0);
            _settings.DuctusFourthLeapFrequencyPercent = Math.Clamp(DuctusFourthLeapFrequencySlider.Value, 0.0, 100.0);
            if (!int.TryParse(DuctusPostLeapOppositeStepsTextBox.Text, out var postLeapSteps) || postLeapSteps < 0 || postLeapSteps > 8)
            {
                error = "Post-leap opposite steps must be an integer 0-8.";
                return false;
            }
            _settings.DuctusPostLeapOppositeStepsRequired = postLeapSteps;
            if (!int.TryParse(SketchMinSectionWidthTextBox.Text, out var sketchMinWidth) || sketchMinWidth < 20 || sketchMinWidth > 300)
            {
                error = "Minimum section width must be an integer 20-300.";
                return false;
            }
            _settings.SketchMinSectionWidthPx = sketchMinWidth;
            // Mirror the persisted flag into the runtime switch so generation
            // immediately reflects the new setting without restarting the app.
            DuctusPipelineSwitch.Active = _settings.UseDuctusPipeline;
            _settings.BeatLineOpacityPercent = Math.Clamp(BeatLineOpacitySlider.Value, 0.0, 100.0);
            _settings.AccentLevelLineOpacityPercent = Math.Clamp(AccentLineOpacitySlider.Value, 0.0, 100.0);

            _settings.BCBoundaryLineBrightnessPercent = Math.Clamp(BCBoundaryLineBrightnessSlider.Value, 0.0, 100.0);
            _settings.EFBoundaryLineBrightnessPercent = Math.Clamp(EFBoundaryLineBrightnessSlider.Value, 0.0, 100.0);
            _settings.BoundaryLineShortLaneDimmingPercent = Math.Clamp(BoundaryLineDimmingSlider.Value, 0.0, 100.0);
            // Mirror into the statics the lanes draw from, so the new values reach
            // the next lane render without restarting the app.
            Views.Controls.NoteChannelLane.BCBoundaryLineBrightnessPercent = _settings.BCBoundaryLineBrightnessPercent;
            Views.Controls.NoteChannelLane.EFBoundaryLineBrightnessPercent = _settings.EFBoundaryLineBrightnessPercent;
            Views.Controls.NoteChannelLane.BoundaryLineShortLaneDimmingPercent = _settings.BoundaryLineShortLaneDimmingPercent;

            return true;
        }

        private void BeatLineOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (BeatLineOpacityValueText != null)
                BeatLineOpacityValueText.Text = $"{Math.Round(e.NewValue):0}%";

            if (_suppressBeatLinePreview)
                return;

            _beatLineOpacityPreview?.Invoke(Math.Clamp(e.NewValue, 0.0, 100.0));
        }

        private void AccentLineOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (AccentLineOpacityValueText != null)
                AccentLineOpacityValueText.Text = $"{Math.Round(e.NewValue):0}%";
        }

        private void BoundaryLineSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
            => UpdateBoundaryLineValueTexts();

        private void UpdateBoundaryLineValueTexts()
        {
            if (BCBoundaryLineBrightnessValueText != null && BCBoundaryLineBrightnessSlider != null)
                BCBoundaryLineBrightnessValueText.Text = $"{Math.Round(BCBoundaryLineBrightnessSlider.Value):0}%";

            if (EFBoundaryLineBrightnessValueText != null && EFBoundaryLineBrightnessSlider != null)
                EFBoundaryLineBrightnessValueText.Text = $"{Math.Round(EFBoundaryLineBrightnessSlider.Value):0}%";

            if (BoundaryLineDimmingValueText != null && BoundaryLineDimmingSlider != null)
                BoundaryLineDimmingValueText.Text = $"{Math.Round(BoundaryLineDimmingSlider.Value):0}%";
        }

        private void DuctusLeapFrequencySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
            => UpdateDuctusLeapFrequencyText();

        private void UpdateDuctusLeapFrequencyText()
        {
            if (DuctusThirdLeapFrequencyValueText != null && DuctusThirdLeapFrequencySlider != null)
                DuctusThirdLeapFrequencyValueText.Text = $"{Math.Round(DuctusThirdLeapFrequencySlider.Value):0}%";

            if (DuctusFourthLeapFrequencyValueText != null && DuctusFourthLeapFrequencySlider != null)
                DuctusFourthLeapFrequencyValueText.Text = $"{Math.Round(DuctusFourthLeapFrequencySlider.Value):0}%";
        }

        private void ClearMeters_Click(object sender, RoutedEventArgs e)
        {
            if (_meterRegistry is null || _meterMapStore is null)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show(
                    owner: this,
                    messageBoxText: "This action is unavailable in the designer.",
                    caption: "Settings",
                    button: MessageBoxButton.OK,
                    icon: MessageBoxImage.Information);
                return;
            }

            var result = Zylafaun.Views.Dialogs.HouseMessageBox.Show(
                owner: this,
                messageBoxText: "This will permanently delete all System Meters saved on this machine.\n\nContinue?",
                caption: "Delete System Meters",
                button: MessageBoxButton.YesNo,
                icon: MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            _meterRegistry.ClearAllMeters();
            _meterMapStore.ClearAllMaps();

            StatusText.Text = "System Meters deleted.";
        }

        private void RestoreSuppressedNotices_Click(object sender, RoutedEventArgs e)
        {
            int count = InfoDialogSuppression.RestoreAll();

            // Also clear this dialog's in-memory copy so an OK save doesn't write the
            // just-cleared suppression list back to disk.
            _settings.SuppressedInfoDialogs?.Clear();

            StatusText.Text = count > 0
                ? $"Reactivated {count} suppressed notice(s)."
                : "No suppressed notices to reactivate.";
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (!SaveFromUi(out var error))
            {
                StatusText.Text = error;
                return;
            }

            try
            {
                _store.Save(_settings);
                // D568: the open Notation and piano roll draw their bar numbers again.
                BarNumbering.Set(BarNumbering.Read(_settings), _settings.BarNumbersInPianoRoll);
                // D552 sixth amendment: the open Notation chooses its voices' clefs again.
                AltoClefChoice.Set(_settings.AltoVoiceInAltoClef);
                // D515 fifth amendment: the open Notation draws or removes the tint.
                HighlightClickedTreeNode.Set(_settings.HighlightClickedTreeNode);
                DialogResult = true;
            }
            catch (Exception ex)
            {
                StatusText.Text = ex.Message;
            }
        }

        protected override void Accept()
        {
            OkButton_Click(this, new RoutedEventArgs());
        }

        protected override void Cancel()
        {
            _beatLineOpacityPreview?.Invoke(_originalBeatLineOpacityPercent);
            base.Cancel();
        }

        private void SharedSettingsDialog_Closed(object? sender, EventArgs e)
        {
            if (DialogResult != true)
                _beatLineOpacityPreview?.Invoke(_originalBeatLineOpacityPercent);
        }

        /// <summary>The chrome "?" opens this dialog's help page.</summary>
        protected override void OnHelpRequested() =>
            Zylafaun.Views.Help.HelpService.Show("shared-settings", this);
    }
}
