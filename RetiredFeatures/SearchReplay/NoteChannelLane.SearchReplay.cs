using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Views.Controls
{
    // ─────────────────────────────────────────────────────────────────────────
    // Search Replay, stage 3: the overlay that draws the counterpoint search
    // onto the note lane. While a replay is active the final notes dim; the
    // overlay draws (a) the fixed voices (cantus, drone) at full strength —
    // they are the given material the search worked against, (b) the
    // provisionally placed notes of the current replay position in their
    // voices' channel colors, (c) refusal marks at the onset currently being
    // decided, (d) an outline around that onset's column, and (e) the
    // seam-backtracking floor line (the earliest point the search may unwind
    // to, C9-10).
    // ─────────────────────────────────────────────────────────────────────────
    public partial class NoteChannelLane
    {
        private bool _searchReplayActive;
        private SearchReplayModel? _replayModel;
        private IReadOnlyList<int> _replayFixedChannels = Array.Empty<int>();
        private IReadOnlyDictionary<int, int> _replaySlotToChannel = new Dictionary<int, int>();
        private int _replaySeamBacktrackingLimit;
        private int _replayFixedElementCount;

        private const double DimmedFinalNoteOpacity = 0.22;

        /// <summary>True while a Search Replay is being displayed.</summary>
        public bool IsSearchReplayActive => _searchReplayActive;

        /// <summary>
        /// Enter replay display: dim the final notes, draw the fixed voices at
        /// full strength, and show the overlay. <paramref name="freeSlotToChannel"/>
        /// maps each engine free-slot index to the channel its solved voice was
        /// assembled into, so provisional notes take their voice's color.
        /// </summary>
        public void EnterSearchReplay(
            SearchReplayModel model,
            IReadOnlyList<int> fixedChannels,
            IReadOnlyDictionary<int, int> freeSlotToChannel,
            int seamBacktrackingLimit)
        {
            _replayModel = model ?? throw new ArgumentNullException(nameof(model));
            _replayFixedChannels = fixedChannels ?? Array.Empty<int>();
            _replaySlotToChannel = freeSlotToChannel ?? new Dictionary<int, int>();
            _replaySeamBacktrackingLimit = seamBacktrackingLimit;
            _searchReplayActive = true;

            NotesCanvas.Opacity = DimmedFinalNoteOpacity;
            SearchReplayCanvas.Visibility = Visibility.Visible;
            RedrawSearchReplay();
        }

        /// <summary>Leave replay display and restore the ordinary picture.</summary>
        public void ExitSearchReplay()
        {
            _searchReplayActive = false;
            _replayModel = null;
            _replayFixedChannels = Array.Empty<int>();
            _replaySlotToChannel = new Dictionary<int, int>();
            _replayFixedElementCount = 0;
            SearchReplayCanvas.Children.Clear();
            SearchReplayCanvas.Visibility = Visibility.Collapsed;
            NotesCanvas.Opacity = 1.0;
        }

        /// <summary>Redraw the position-dependent overlay parts after the
        /// replay model's position changed (the fixed-voice layer stays).</summary>
        public void UpdateSearchReplayPosition()
        {
            if (!_searchReplayActive || _replayModel is null) return;
            RedrawSearchReplayDynamic();
        }

        /// <summary>
        /// The current step's cell — the column being worked and the row of the
        /// note that appeared or disappeared — in this lane's own coordinates.
        /// The view scrolls to keep this cell in sight (ruling D40). Null when
        /// no replay position exists.
        /// </summary>
        public Rect? SearchReplayCurrentCell()
        {
            if (!_searchReplayActive || _replayModel?.CurrentStepInfo is not { } step) return null;
            double pxPerChronon = GetPixelsPerChronon();
            double rowH = NoteHeight * VerticalScale;
            double rowTop = (VisiblePitchMax - Math.Clamp(step.Pitch, VisiblePitchMin, VisiblePitchMax)) * rowH;
            return new Rect(
                step.StartChronons * pxPerChronon, rowTop,
                Math.Max(1.0, step.LengthChronons * pxPerChronon), rowH);
        }

        /// <summary>Full overlay redraw (entering, or after a scale change).</summary>
        private void RedrawSearchReplay()
        {
            if (!_searchReplayActive || _replayModel is null) return;
            SearchReplayCanvas.Children.Clear();
            DrawReplayFixedVoices();
            _replayFixedElementCount = SearchReplayCanvas.Children.Count;
            RedrawSearchReplayDynamic();
        }

        /// <summary>The fixed voices (cantus firmus, drone), drawn once per
        /// full redraw at full strength on the overlay.</summary>
        private void DrawReplayFixedVoices()
        {
            if (Composition is null || _replayFixedChannels.Count == 0) return;
            double pxPerChronon = GetPixelsPerChronon();
            double rowH = NoteHeight * VerticalScale;
            var fixedSet = new HashSet<int>(_replayFixedChannels);

            foreach (var note in Composition.Measures
                .SelectMany(m => m.GetAllEvents())
                .OfType<ZyNote>()
                .Where(n => fixedSet.Contains(n.Channel) && n.MetricChronons is > 0))
            {
                int midi = note.MidiNoteNum;
                if (midi < VisiblePitchMin || midi > VisiblePitchMax) continue;
                double y = (VisiblePitchMax - midi) * rowH + 1;
                double x = note.AbsoluteStartTime * pxPerChronon;
                double w = Math.Max(1.0, note.MetricChronons!.Value * pxPerChronon);
                var rect = new Rectangle
                {
                    Width = w,
                    Height = Math.Max(2.0, rowH - 2),
                    Fill = GetChannelFill(note.Channel),
                    Stroke = GetChannelStroke(note.Channel),
                    StrokeThickness = 1.0,
                    IsHitTestVisible = false,
                };
                SearchReplayCanvas.Children.Add(rect);
                Canvas.SetLeft(rect, x);
                Canvas.SetTop(rect, y);
            }
        }

        /// <summary>Everything that changes with the replay position:
        /// provisional notes, the current column outline, refusal marks, and
        /// the seam-backtracking floor line.</summary>
        private void RedrawSearchReplayDynamic()
        {
            var model = _replayModel!;
            // Drop the previous position's elements; keep the fixed-voice layer.
            for (int i = SearchReplayCanvas.Children.Count - 1; i >= _replayFixedElementCount; i--)
                SearchReplayCanvas.Children.RemoveAt(i);

            double pxPerChronon = GetPixelsPerChronon();
            double rowH = NoteHeight * VerticalScale;
            double fullHeight = VisiblePitchCount * rowH;

            // (e) The seam floor: the search may not unwind into any phrase
            // before high-water phrase minus the SeamBacktrackingLimit.
            if (model.CurrentHighWaterPhraseIndex is int highWater)
            {
                int floorPhrase = Math.Max(0, highWater - _replaySeamBacktrackingLimit);
                if (floorPhrase > 0 && model.FirstChrononOfPhrase(floorPhrase) is long floorStart)
                {
                    var floorLine = new Line
                    {
                        X1 = floorStart * pxPerChronon,
                        X2 = floorStart * pxPerChronon,
                        Y1 = 0,
                        Y2 = fullHeight,
                        Stroke = ReplayFloorBrush,
                        StrokeThickness = 2.0,
                        StrokeDashArray = new DoubleCollection { 4.0, 3.0 },
                        IsHitTestVisible = false,
                    };
                    SearchReplayCanvas.Children.Add(floorLine);
                }
            }

            // (d) The column being decided, outlined over the full pitch height.
            if (model.CurrentStepInfo is { } step)
            {
                double colX = step.StartChronons * pxPerChronon;
                double colW = Math.Max(1.0, step.LengthChronons * pxPerChronon);
                var outline = new Rectangle
                {
                    Width = colW,
                    Height = fullHeight,
                    Stroke = ReplayColumnBrush,
                    StrokeThickness = 1.0,
                    Fill = null,
                    IsHitTestVisible = false,
                };
                SearchReplayCanvas.Children.Add(outline);
                Canvas.SetLeft(outline, colX);
                Canvas.SetTop(outline, 0);

                // (c) Refusal marks: a short dash at each rejected pitch of the
                // current decision, colored by the refusal's reason class.
                double dashW = Math.Min(10.0, Math.Max(4.0, colW * 0.5));
                double dashX = colX + (colW - dashW) / 2.0;
                foreach (var refusal in model.CurrentRefusalMarks)
                {
                    if (refusal.Pitch < VisiblePitchMin || refusal.Pitch > VisiblePitchMax) continue;
                    double rowTop = (VisiblePitchMax - refusal.Pitch) * rowH;
                    var mark = new Rectangle
                    {
                        Width = dashW,
                        Height = 3.0,
                        Fill = RefusalReasonBrush(refusal.Reason),
                        IsHitTestVisible = false,
                    };
                    SearchReplayCanvas.Children.Add(mark);
                    Canvas.SetLeft(mark, dashX);
                    Canvas.SetTop(mark, rowTop + rowH / 2.0 - 1.5);
                }
            }

            // (b) The provisionally placed notes at this position.
            foreach (var note in model.PlacedNotes)
            {
                if (note.Pitch < VisiblePitchMin || note.Pitch > VisiblePitchMax) continue;
                int channel = _replaySlotToChannel.TryGetValue(note.FreeSlot, out int ch) ? ch : 0;
                double y = (VisiblePitchMax - note.Pitch) * rowH + 1;
                double x = note.StartChronons * pxPerChronon;
                double w = Math.Max(1.0, note.LengthChronons * pxPerChronon);
                var rect = new Rectangle
                {
                    Width = w,
                    Height = Math.Max(2.0, rowH - 2),
                    Fill = GetChannelFill(channel),
                    Stroke = GetChannelStroke(channel),
                    StrokeThickness = 1.0,
                    IsHitTestVisible = false,
                };
                SearchReplayCanvas.Children.Add(rect);
                Canvas.SetLeft(rect, x);
                Canvas.SetTop(rect, y);
            }
        }

        // Overlay colors (MY constructions, flagged in LOOSE_ENDS for his
        // adjustment): floor = dim amber, column outline = faint white, marks
        // by reason class.
        private static readonly SolidColorBrush ReplayFloorBrush = Frozen(Color.FromArgb(0x88, 0xC0, 0x80, 0x00));
        private static readonly SolidColorBrush ReplayColumnBrush = Frozen(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF));
        private static readonly SolidColorBrush RefusalSideBrush = Frozen(Color.FromArgb(0xB0, 0x8A, 0x8A, 0x8A));
        private static readonly SolidColorBrush RefusalPairBrush = Frozen(Color.FromArgb(0xB0, 0xD9, 0x53, 0x4F));
        private static readonly SolidColorBrush RefusalObligationBrush = Frozen(Color.FromArgb(0xB0, 0x9B, 0x59, 0xB6));
        private static readonly SolidColorBrush RefusalSonorityBrush = Frozen(Color.FromArgb(0xB0, 0xE8, 0x9C, 0x2E));

        private static SolidColorBrush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        private static SolidColorBrush RefusalReasonBrush(string reason) => reason switch
        {
            "cantus-side" => RefusalSideBrush,
            "pair-categorical" => RefusalPairBrush,
            "obligation-restricted" or "obligation-conflict" => RefusalObligationBrush,
            _ => RefusalSonorityBrush, // the sonority-* family and the florid melodic-ban
        };
    }
}
