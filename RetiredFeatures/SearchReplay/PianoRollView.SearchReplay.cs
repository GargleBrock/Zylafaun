using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using TimeSpan = System.TimeSpan; // Zylafaun.Models also declares a TimeSpan
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views
{
    // ─────────────────────────────────────────────────────────────────────────
    // Search Replay, stage 4: the transport. The strip above the measure-number
    // lane (SearchReplayLane in PianoRollView.xaml, topmost by ruling D41)
    // drives the replay model and the note lane's overlay: play/pause at a
    // chosen speed, single steps in both directions (buttons or the Left/Right
    // arrow keys), a position slider for scrubbing, and a readout line shown in
    // the modeless Search Replay Readout DialogLite. One press of a step button
    // = ONE VISIBLE CHANGE (the ratified grain), and every cursor move SOUNDS
    // all the voices standing at the current onset (D41).
    // ─────────────────────────────────────────────────────────────────────────
    public partial class PianoRollView
    {
        private SearchReplayHandoff? _searchReplay;
        private NoteChannelLane? _searchReplayNoteLane;
        private DispatcherTimer? _searchReplayTimer;
        private bool _searchReplayUiUpdating;
        private bool _searchReplayAttachRetried;
        private Dialogs.SearchReplayReadoutDialog? _searchReplayReadoutDialog;
        // Where the user last dragged the readout window (session memory, so a
        // later replay reopens it in the same place). NaN = never moved.
        private double _searchReplayReadoutLeft = double.NaN;
        private double _searchReplayReadoutTop = double.NaN;

        // The audition notes currently sounding for the replay position, so the
        // next position (or the release timer) can turn exactly those off.
        private readonly List<(int Channel, int Pitch)> _searchReplaySounding = new();
        private DispatcherTimer? _searchReplaySoundOffTimer;
        // MY constructions, flagged in LOOSE_ENDS for his adjustment: how long
        // a stepped-to sonority sounds when no further step cuts it short, and
        // the velocity given to provisional (not-yet-final) notes. Fixed-voice
        // notes sound at their own stored velocities, as in normal playback.
        private static readonly TimeSpan SearchReplayAuditionSpan = TimeSpan.FromMilliseconds(450);
        private const int SearchReplayProvisionalVelocity = 80;

        /// <summary>
        /// Load an audited search for replay. Called by MainWindow right after
        /// the audit's piece landed in the roll; the lane attach is deferred one
        /// dispatcher pass so the ChannelSetHost has rebuilt the note lane for
        /// the freshly loaded composition first.
        /// </summary>
        public void BeginSearchReplay(SearchReplayHandoff handoff)
        {
            if (handoff is null) return;
            EndSearchReplay();
            _searchReplay = handoff;
            _searchReplayAttachRetried = false;
            Dispatcher.BeginInvoke(new Action(AttachSearchReplay), DispatcherPriority.Loaded);
        }

        /// <summary>End the replay and restore the ordinary picture. Safe to
        /// call when no replay is active.</summary>
        public void EndSearchReplay()
        {
            _searchReplayTimer?.Stop();
            _searchReplayTimer = null;
            SilenceSearchReplaySonority();
            _searchReplayNoteLane?.ExitSearchReplay();
            _searchReplayNoteLane = null;
            _searchReplay = null;
            if (_searchReplayReadoutDialog is { } readout)
            {
                _searchReplayReadoutDialog = null;
                try { readout.Close(); } catch { }
            }
            if (SearchReplayLane != null)
                SearchReplayLane.Visibility = Visibility.Collapsed;
        }

        private void AttachSearchReplay()
        {
            var handoff = _searchReplay;
            if (handoff is null) return;

            var lane = FindVisualChildren<NoteChannelLane>(DeepHost).FirstOrDefault();
            if (lane is null)
            {
                // The ChannelSetHost may still be rebuilding its lanes for the
                // freshly loaded composition — try once more after idle.
                if (!_searchReplayAttachRetried)
                {
                    _searchReplayAttachRetried = true;
                    Dispatcher.BeginInvoke(new Action(AttachSearchReplay), DispatcherPriority.ContextIdle);
                    return;
                }
                TraceLogger.LogInspectorEvent("SearchReplay",
                    "No note lane present to attach the replay to — replay not shown.");
                _searchReplay = null;
                return;
            }

            _searchReplayNoteLane = lane;
            lane.EnterSearchReplay(
                handoff.Model, handoff.FixedChannels, handoff.FreeSlotToChannel,
                handoff.SeamBacktrackingLimit);
            handoff.Model.SeekTo(0);
            lane.UpdateSearchReplayPosition();

            SearchReplayLane.Visibility = Visibility.Visible;
            SearchReplayTitle.Text = $"{handoff.AgentName} · seed {handoff.Seed}"
                + (handoff.EventsTruncated ? " · trace truncated at the event cap" : string.Empty)
                + (handoff.RefusalDetailTruncated ? " · refusal detail truncated" : string.Empty);
            _searchReplayUiUpdating = true;
            SearchReplayPositionSlider.Maximum = Math.Max(1, handoff.Model.StepCount);
            SearchReplayPositionSlider.Value = 0;
            _searchReplayUiUpdating = false;
            SearchReplayPlayButton.Content = "Play";
            ShowSearchReplayReadoutDialog();
            UpdateSearchReplayReadout();

            TraceLogger.LogInspectorEvent("SearchReplay",
                $"Replay loaded: {handoff.Model.StepCount} visible steps, "
                + $"{handoff.Model.SearchPhases.Count} search phase(s), "
                + $"SeamBacktrackingLimit {handoff.SeamBacktrackingLimit}.");
        }

        /// <summary>Open the modeless readout DialogLite (ruling D41). It sits
        /// where the user last dragged it this session; the first time, near
        /// the owner window's top-right corner so it does not cover the roll.</summary>
        private void ShowSearchReplayReadoutDialog()
        {
            var owner = Window.GetWindow(this);
            var readout = new Dialogs.SearchReplayReadoutDialog();
            if (owner is not null) readout.Owner = owner;
            readout.WindowStartupLocation = WindowStartupLocation.Manual;
            if (!double.IsNaN(_searchReplayReadoutLeft))
            {
                readout.Left = _searchReplayReadoutLeft;
                readout.Top = _searchReplayReadoutTop;
            }
            else if (owner is not null)
            {
                readout.Left = owner.Left + Math.Max(0, owner.ActualWidth - 520);
                readout.Top = owner.Top + 140;
            }
            readout.LocationChanged += (_, _) =>
            {
                _searchReplayReadoutLeft = readout.Left;
                _searchReplayReadoutTop = readout.Top;
            };
            readout.Closed += (_, _) =>
            {
                if (ReferenceEquals(_searchReplayReadoutDialog, readout))
                    _searchReplayReadoutDialog = null;
            };
            _searchReplayReadoutDialog = readout;
            try { readout.Show(); }
            catch { _searchReplayReadoutDialog = null; }
        }

        private void UpdateSearchReplayReadout()
        {
            var model = _searchReplay?.Model;
            if (model is null) return;

            _searchReplayUiUpdating = true;
            SearchReplayPositionSlider.Value = model.CurrentStep;
            _searchReplayUiUpdating = false;

            string text;
            if (model.CurrentStepInfo is { } step)
            {
                string phase = step.SearchPhaseIndex >= 0 && step.SearchPhaseIndex < model.SearchPhases.Count
                    ? $"search phase {step.SearchPhaseIndex + 1}/{model.SearchPhases.Count}"
                    : "search phase ?";
                text = $"{phase} · {step.VoiceName} · step {model.CurrentStep}/{model.StepCount}"
                    + $" · placements {step.PlacementsSoFar}"
                    + $" · phrase {step.MusicalPhraseIndex + 1} cost {step.PhraseCostAfter:0.0}"
                    // C27 2b: the figure the search decided for this note's
                    // given note; absent for statically-given rhythms.
                    + (step.FigureName is { } fig ? $" · figure {fig}" : "")
                    // D124 Stage B: the note's dissonance-device identity
                    // (suspension 4-3, passing tone, unlicensed dissonance…);
                    // absent for consonant placements.
                    + (step.DeviceName is { } dev ? $" · {dev}" : "");
            }
            else
            {
                text = $"step 0/{model.StepCount}";
            }

            if (model.CurrentStep == model.StepCount && model.Ending is { } ending)
                text += ending.Solved
                    ? " · solved"
                    : $" · DEAD END ({ending.Cause}, {ending.DeadEndVoiceName})";
            _searchReplayReadoutDialog?.SetText(text);
        }

        private void SearchReplayStepOnce(bool forward)
        {
            var model = _searchReplay?.Model;
            if (model is null) return;
            bool moved = forward ? model.StepForward() : model.StepBackward();
            if (moved)
            {
                _searchReplayNoteLane?.UpdateSearchReplayPosition();
                UpdateSearchReplayReadout();
                TrackSearchReplayPoint();
                SoundSearchReplaySonority();
            }
        }

        /// <summary>
        /// Ruling D41: every cursor move sounds ALL the voices standing at the
        /// current onset — the given voices' notes sounding at that time plus
        /// the provisionally placed notes — so the knitting is heard as well as
        /// seen. The previous position's notes are released first; a release
        /// timer ends the sound when no further step cuts it short.
        /// </summary>
        private void SoundSearchReplaySonority()
        {
            SilenceSearchReplaySonority();
            var player = SfPlayer;
            var handoff = _searchReplay;
            var model = handoff?.Model;
            if (player is null || handoff is null || model?.CurrentStepInfo is not { } step) return;

            long t = step.StartChronons;
            // (channel, pitch) → velocity, deduplicated so a shared pitch is
            // never turned on twice and off once.
            var sounding = new Dictionary<(int Channel, int Pitch), int>();

            var composition = VM?.Composition;
            if (composition is not null && handoff.FixedChannels.Count > 0)
            {
                var fixedSet = new HashSet<int>(handoff.FixedChannels);
                foreach (var note in composition.Measures
                    .SelectMany(m => m.GetAllEvents())
                    .OfType<ZyNote>())
                {
                    if (!fixedSet.Contains(note.Channel) || note.MetricChronons is not > 0) continue;
                    long start = unchecked((long)note.AbsoluteStartTime);
                    if (start <= t && t < start + unchecked((long)note.MetricChronons.Value))
                        sounding[(Math.Clamp(note.Channel, 0, 15), note.MidiNoteNum)] =
                            Math.Clamp(note.Velocity, 1, 127);
                }
            }

            foreach (var placed in model.PlacedNotes)
            {
                if (placed.StartChronons <= t && t < placed.StartChronons + placed.LengthChronons)
                {
                    int channel = handoff.FreeSlotToChannel.TryGetValue(placed.FreeSlot, out int ch) ? ch : 0;
                    sounding[(Math.Clamp(channel, 0, 15), placed.Pitch)] = SearchReplayProvisionalVelocity;
                }
            }

            if (sounding.Count == 0) return;
            player.Start();
            foreach (var entry in sounding)
            {
                player.NoteOn(entry.Key.Channel, entry.Key.Pitch, entry.Value);
                _searchReplaySounding.Add((entry.Key.Channel, entry.Key.Pitch));
            }

            _searchReplaySoundOffTimer ??= new DispatcherTimer();
            _searchReplaySoundOffTimer.Tick -= SearchReplaySoundOff_Tick;
            _searchReplaySoundOffTimer.Tick += SearchReplaySoundOff_Tick;
            _searchReplaySoundOffTimer.Interval = SearchReplayAuditionSpan;
            _searchReplaySoundOffTimer.Start();
        }

        private void SearchReplaySoundOff_Tick(object? sender, EventArgs e)
            => SilenceSearchReplaySonority();

        /// <summary>Release the replay audition notes currently sounding.</summary>
        private void SilenceSearchReplaySonority()
        {
            _searchReplaySoundOffTimer?.Stop();
            if (_searchReplaySounding.Count == 0) return;
            var player = SfPlayer;
            foreach (var (channel, pitch) in _searchReplaySounding)
                player?.NoteOff(channel, pitch);
            _searchReplaySounding.Clear();
        }

        /// <summary>
        /// Ruling D40: the view follows the point where the voices are being
        /// knitted. When the current step's cell leaves the central band of the
        /// visible area, the roll scrolls — horizontally to put the column at
        /// about two-fifths of the width, vertically to center the note's row.
        /// </summary>
        private void TrackSearchReplayPoint()
        {
            var lane = _searchReplayNoteLane;
            if (lane is null || TimelineScrollViewer is null || TimelineContentHost is null) return;
            if (lane.SearchReplayCurrentCell() is not Rect cell) return;

            Point p;
            try { p = lane.TransformToVisual(TimelineContentHost).Transform(cell.TopLeft); }
            catch { return; } // the lane is mid-rebuild; the next step tracks

            double vw = TimelineScrollViewer.ViewportWidth;
            double vh = TimelineScrollViewer.ViewportHeight;
            double ho = TimelineScrollViewer.HorizontalOffset;
            double vo = TimelineScrollViewer.VerticalOffset;

            if (vw > 0 && (p.X < ho + vw * 0.15 || p.X + cell.Width > ho + vw * 0.75))
                TimelineScrollViewer.ScrollToHorizontalOffset(Math.Max(0, p.X - vw * 0.4));
            if (vh > 0 && (p.Y < vo + vh * 0.2 || p.Y + cell.Height > vo + vh * 0.8))
                TimelineScrollViewer.ScrollToVerticalOffset(Math.Max(0, p.Y + cell.Height / 2 - vh / 2));
        }

        private void SearchReplayStepForward_Click(object sender, RoutedEventArgs e)
            => SearchReplayStepOnce(forward: true);

        private void SearchReplayStepBack_Click(object sender, RoutedEventArgs e)
            => SearchReplayStepOnce(forward: false);

        private void SearchReplayPlayPause_Click(object sender, RoutedEventArgs e)
        {
            var model = _searchReplay?.Model;
            if (model is null) return;
            if (_searchReplayTimer is { IsEnabled: true })
            {
                _searchReplayTimer.Stop();
                SearchReplayPlayButton.Content = "Play";
                return;
            }

            // A Play press must never be a silent no-op. At the very end of
            // the search — where a step forward has nothing left to apply —
            // play starts over from the beginning.
            if (model.CurrentStep >= model.StepCount && model.StepCount > 0)
            {
                model.SeekTo(0);
                _searchReplayNoteLane?.UpdateSearchReplayPosition();
                UpdateSearchReplayReadout();
            }

            // The first visible change is applied NOW, not one interval from
            // now, so the press answers immediately even at a quarter step
            // per second.
            SearchReplayStepOnce(forward: true);

            _searchReplayTimer ??= new DispatcherTimer(DispatcherPriority.Render);
            _searchReplayTimer.Tick -= SearchReplayTimer_Tick;
            _searchReplayTimer.Tick += SearchReplayTimer_Tick;
            _searchReplayTimer.Interval = SearchReplaySpeedInterval();
            _searchReplayTimer.Start();
            SearchReplayPlayButton.Content = "Pause";
        }

        private void SearchReplayTimer_Tick(object? sender, EventArgs e)
        {
            var model = _searchReplay?.Model;
            if (model is null || !model.StepForward())
            {
                _searchReplayTimer?.Stop();
                if (SearchReplayPlayButton != null) SearchReplayPlayButton.Content = "Play";
                UpdateSearchReplayReadout();
                return;
            }
            _searchReplayNoteLane?.UpdateSearchReplayPosition();
            UpdateSearchReplayReadout();
            TrackSearchReplayPoint();
            SoundSearchReplaySonority();
        }

        private TimeSpan SearchReplaySpeedInterval()
        {
            // Fractional steps per second are the point (D40): 0.25 = one
            // visible change every four seconds.
            double stepsPerSecond = Math.Max(0.25, SearchReplaySpeedSlider?.Value ?? 2.0);
            return TimeSpan.FromMilliseconds(1000.0 / stepsPerSecond);
        }

        private void SearchReplaySpeed_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_searchReplayTimer is not null)
                _searchReplayTimer.Interval = SearchReplaySpeedInterval();
        }

        private void SearchReplayPosition_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_searchReplayUiUpdating) return;
            var model = _searchReplay?.Model;
            if (model is null) return;
            model.SeekTo((int)Math.Round(e.NewValue));
            _searchReplayNoteLane?.UpdateSearchReplayPosition();
            UpdateSearchReplayReadout();
            TrackSearchReplayPoint();
            SoundSearchReplaySonority();
        }

        private void SearchReplayClose_Click(object sender, RoutedEventArgs e)
        {
            EndSearchReplay();
            TraceLogger.LogInspectorEvent("SearchReplay", "Replay closed; ordinary picture restored.");
        }

        private void SearchReplayHelp_Click(object sender, RoutedEventArgs e)
            => Help.HelpService.ShowForElement("search-replay", SearchReplayLane,
                System.Windows.Window.GetWindow(this));
    }
}
