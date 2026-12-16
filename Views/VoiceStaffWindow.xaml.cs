using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views
{
    /// <summary>
    /// Audition host for <see cref="Controls.VoiceStaffControl"/>: a DialogLite window showing ONE
    /// voice channel of whatever the piano roll currently shows (composition or asset) as a single
    /// staff line. The Voice list in the lane switches between the surface channels. Display-only
    /// in this first stage; the control is built to gain editing later.
    /// </summary>
    public partial class VoiceStaffWindow : DialogLiteWindow
    {
        /// <summary>One selectable voice: its display name, measure list, channel, metadata clef.</summary>
        private sealed record VoiceChoice(string Display, IReadOnlyList<Measure> Measures, int ChannelIndex, ClefType? MetadataClef)
        {
            public override string ToString() => Display;
        }

        // The voice currently on display, kept so the status line can be rebuilt when the
        // wheel pages to another measure.
        private VoiceChoice? _currentChoice;

        public VoiceStaffWindow()
        {
            InitializeComponent();
            Staff.DisplayedMeasureChanged += (_, _) => UpdateStatus();
        }

        /// <summary>Chrome "?" button: overview of the voice-staff window's function.</summary>
        protected override void OnHelpRequested()
        {
            Help.HelpService.Show("voice-staff", this);
        }

        /// <summary>
        /// Populate the voice list from the piano roll's current content, using the app's standard
        /// mode gate (asset workspace vs composition). Keeps the selected channel across refreshes.
        /// </summary>
        public void LoadFromPianoRoll(PianoRollViewModel? vm)
        {
            var choices = new List<VoiceChoice>();

            if (vm == null)
            {
                SetStatus("Voice Staff — no piano-roll view-model");
            }
            else if (vm.IsAssetMode && vm.InputWorkspace != null)
            {
                // Asset content lives on channel 0.
                choices.Add(new VoiceChoice("Asset (channel 0)", vm.InputWorkspace.Measures.ToList(), 0, null));
            }
            else if (vm.Composition != null)
            {
                var comp = vm.Composition;
                var measures = comp.Measures.ToList();
                foreach (var md in comp.GetSurfaceChannelsByScoreOrder())
                {
                    string name = string.IsNullOrWhiteSpace(md.Name) ? $"Voice {md.ChannelIndex}" : md.Name;
                    choices.Add(new VoiceChoice($"{name} (ch {md.ChannelIndex})", measures, md.ChannelIndex, MetadataClefOf(md)));
                }
            }

            int keepChannel = (VoiceCombo.SelectedItem as VoiceChoice)?.ChannelIndex ?? -1;
            VoiceCombo.ItemsSource = choices;

            if (choices.Count == 0)
            {
                Staff.SetSource(null, 0);
                SetStatus("Voice Staff — nothing loaded to display");
                return;
            }

            int idx = choices.FindIndex(c => c.ChannelIndex == keepChannel);
            VoiceCombo.SelectedIndex = idx >= 0 ? idx : 0;   // triggers the render via SelectionChanged
        }

        /// <summary>Clef stored in channel metadata, when present (either a ClefType value under
        /// "ClefType" or a clef name string under "Clef").</summary>
        private static ClefType? MetadataClefOf(ChannelMetadata md)
        {
            if (md.Parameters.TryGetValue("ClefType", out var v) && v is ClefType ct) return ct;
            if (md.Parameters.TryGetValue("Clef", out var s) && s is string name)
            {
                return name switch
                {
                    "Treble" => ClefType.TrebleG,
                    "Bass" => ClefType.BassF,
                    "Alto" => ClefType.AltoC,
                    "Tenor" => ClefType.TenorC,
                    _ => null
                };
            }
            return null;
        }

        private void VoiceCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            if (VoiceCombo.SelectedItem is not VoiceChoice choice) return;
            try
            {
                _currentChoice = choice;
                Staff.SetSource(choice.Measures, choice.ChannelIndex, choice.MetadataClef);
                UpdateStatus();
                TraceLogger.LogInspectorEvent("VoiceStaff",
                    $"Rendered {choice.Display}: measure {Staff.DisplayedMeasureIndex + 1}/{Staff.MeasureCount}, clef {Staff.ResolvedClef}.");
            }
            catch (Exception ex)
            {
                SetStatus("Voice Staff — render failed (see Inspector log)");
                TraceLogger.LogInspectorEvent("VoiceStaff", "Render failed: " + ex);
            }
        }

        // Title-bar status: which voice, which measure of how many, which clef.
        private void UpdateStatus()
        {
            if (_currentChoice == null) return;
            SetStatus($"Voice Staff — {_currentChoice.Display}: m. {Staff.DisplayedMeasureIndex + 1}/{Staff.MeasureCount}, clef {Staff.ResolvedClef}");
        }

        // Lane Close button — same effect as the chrome corner close.
        private void CloseButton_Click(object sender, System.Windows.RoutedEventArgs e) => Close();

        // The DialogLite chrome header doubles as the status line.
        private void SetStatus(string text) => DialogTitle = text;

        // Corner grip drag → resize the window (borderless DialogLite has no OS resize edges).
        private void ResizeGrip_DragDelta(object sender, System.Windows.Controls.Primitives.DragDeltaEventArgs e)
        {
            Width = Math.Max(MinWidth, Width + e.HorizontalChange);
            Height = Math.Max(MinHeight, Height + e.VerticalChange);
        }
    }
}
