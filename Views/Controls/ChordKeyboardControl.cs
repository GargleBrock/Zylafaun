using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A HORIZONTAL piano-roll for entering ONE chord: a strip of semitone lanes laid out
    /// left-to-right by pitch, with a piano-key gutter along the BOTTOM. The leftmost lane is
    /// <see cref="LowestMidiPitch"/> (C2) and pitch rises to the right for
    /// <see cref="PitchRowCount"/> semitones (B5 at the far right). There are no order columns
    /// and no time: a chord is a SET of MIDI pitches. Clicking a lane toggles that pitch in or
    /// out of the chord; a chord member draws as a filled teal bar up its lane. The control
    /// raises <see cref="ChordChanged"/> after every toggle and after <see cref="SetChord"/>;
    /// the owner reads <see cref="ChordPitches"/> (ascending MIDI values) to analyze.
    /// </summary>
    public class ChordKeyboardControl : FrameworkElement
    {
        // C2 (MIDI 36) at the left, four octaves right to B5 (MIDI 83) at the right.
        public const int LowestMidiPitch = 36;
        public const int PitchRowCount = 48;   // the number of semitone lanes

        // Height of the piano-key gutter that runs along the bottom.
        public const double KeyGutterHeight = 44.0;

        private static readonly string[] PitchClassNames =
            { "C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B" };

        private static readonly bool[] IsBlackKey =
            { false, true, false, true, false, false, true, false, true, false, true, false };

        // The chord as a set of MIDI pitches (ascending when read out).
        private readonly SortedSet<int> _chord = new();

        /// <summary>The entered chord as ascending MIDI pitch values.</summary>
        public IReadOnlyList<int> ChordPitches => _chord.ToList();

        /// <summary>Raised after the chord changes (a toggle click or <see cref="SetChord"/>).</summary>
        public event EventHandler? ChordChanged;

        private IReadOnlyDictionary<int, string>? _spelledNoteNames;

        /// <summary>
        /// Key-spelled display names for chord notes, by MIDI pitch — supplied by the owner
        /// so the lane labels carry the same spellings its analysis shows (B♭ in a flat key,
        /// not the sharp-default A#). A pitch with no entry falls back to the sharp-default
        /// name; null clears all supplied spellings.
        /// </summary>
        public IReadOnlyDictionary<int, string>? SpelledNoteNames
        {
            get => _spelledNoteNames;
            set { _spelledNoteNames = value; InvalidateVisual(); }
        }

        /// <summary>
        /// Replaces the whole chord with the given pitches (each range-tested against the
        /// visible span; pitches outside it are kept in the set but simply not drawn).
        /// Raises <see cref="ChordChanged"/> if the set actually changed.
        /// </summary>
        public void SetChord(IEnumerable<int> pitches)
        {
            var next = new SortedSet<int>(pitches ?? Enumerable.Empty<int>());
            if (next.SetEquals(_chord)) return;
            _chord.Clear();
            foreach (int p in next) _chord.Add(p);
            InvalidateVisual();
            ChordChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Empties the chord.</summary>
        public void Clear()
        {
            if (_chord.Count == 0) return;
            _chord.Clear();
            InvalidateVisual();
            ChordChanged?.Invoke(this, EventArgs.Empty);
        }

        // ── Lane-area shading and lines (shared palette with TwoOctavePianoRollControl) ──
        private static readonly Brush WhiteKeyRowBrush = new SolidColorBrush(Color.FromRgb(0x26, 0x26, 0x26));
        private static readonly Brush BlackKeyRowBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1D));
        private static readonly Pen RowLinePen = new Pen(new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30)), 1.0);
        private static readonly Pen OctaveLinePen = new Pen(new SolidColorBrush(Color.FromRgb(0x50, 0x50, 0x50)), 1.0);

        // Key gutter
        private static readonly Brush WhiteKeyBrush = new SolidColorBrush(Color.FromRgb(0xD8, 0xD8, 0xD8));
        private static readonly Brush BlackKeyBrush = new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x14));
        private static readonly Brush GutterLabelBrush = new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30));

        // Chord-member bar: filled teal (the app's highlight), with a border.
        private static readonly Brush ChordFillBrush = new SolidColorBrush(Color.FromRgb(0x1D, 0xB8, 0xC0));
        private static readonly Pen ChordBorderPen = new Pen(new SolidColorBrush(Color.FromRgb(0x0C, 0x6A, 0x70)), 1.0);
        private static readonly Brush ChordLabelBrush = new SolidColorBrush(Color.FromRgb(0x08, 0x1A, 0x1A));

        private static readonly Typeface LabelTypeface = new Typeface("Segoe UI");

        static ChordKeyboardControl()
        {
            foreach (var f in new Freezable[]
            {
                (Freezable)WhiteKeyRowBrush, (Freezable)BlackKeyRowBrush, RowLinePen, OctaveLinePen,
                (Freezable)WhiteKeyBrush, (Freezable)BlackKeyBrush, (Freezable)GutterLabelBrush,
                (Freezable)ChordFillBrush, ChordBorderPen, (Freezable)ChordLabelBrush,
            })
            {
                f.Freeze();
            }
        }

        public ChordKeyboardControl()
        {
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            Focusable = false;
        }

        // Lane 0 is the LEFT lane (lowest pitch); pitch rises to the right.
        private static int LaneIndexOfPitch(int pitch) => pitch - LowestMidiPitch;
        private static int PitchOfLaneIndex(int laneIndex) => LowestMidiPitch + laneIndex;
        private static bool InRange(int pitch) => pitch >= LowestMidiPitch && pitch < LowestMidiPitch + PitchRowCount;

        private static string NoteName(int pitch) => PitchClassNames[pitch % 12] + (pitch / 12 - 1);

        /// <summary>Pitch of the lane under a control-space point; false when outside.</summary>
        private bool TryHitLane(Point p, out int pitch)
        {
            pitch = -1;
            double gridWidth = ActualWidth;
            if (gridWidth <= 0) return false;
            if (p.X < 0 || p.X >= gridWidth) return false;
            if (p.Y < 0 || p.Y >= ActualHeight) return false;
            int laneIndex = Math.Min((int)(p.X / (gridWidth / PitchRowCount)), PitchRowCount - 1);
            pitch = PitchOfLaneIndex(laneIndex);
            return true;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (!TryHitLane(e.GetPosition(this), out int pitch)) return;

            if (!_chord.Remove(pitch))
                _chord.Add(pitch);
            InvalidateVisual();
            ChordChanged?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < PitchRowCount || height < KeyGutterHeight + 8) return;

            double laneAreaHeight = height - KeyGutterHeight;   // lanes on top, gutter at the bottom
            double gutterTop = laneAreaHeight;
            double colWidth = width / PitchRowCount;
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // Lane backgrounds and the key gutter. Lane 0 is the LEFT lane (lowest pitch).
            for (int laneIndex = 0; laneIndex < PitchRowCount; laneIndex++)
            {
                int pitch = PitchOfLaneIndex(laneIndex);
                int pc = pitch % 12;
                double x = laneIndex * colWidth;

                dc.DrawRectangle(IsBlackKey[pc] ? BlackKeyRowBrush : WhiteKeyRowBrush, null,
                    new Rect(x, 0, colWidth, laneAreaHeight));

                dc.DrawRectangle(IsBlackKey[pc] ? BlackKeyBrush : WhiteKeyBrush, null,
                    new Rect(x, gutterTop, colWidth, KeyGutterHeight));

                // Label each C in the gutter with its octave (C2, C3, …), reading upward.
                if (pc == 0)
                {
                    var label = new FormattedText(NoteName(pitch), CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight, LabelTypeface, 9, GutterLabelBrush, pixelsPerDip);
                    DrawVerticalText(dc, label, x + colWidth / 2, gutterTop + KeyGutterHeight / 2);
                }
            }

            // Vertical lane lines; the C-lane boundaries get the stronger octave pen.
            for (int laneIndex = 0; laneIndex <= PitchRowCount; laneIndex++)
            {
                double x = laneIndex * colWidth;
                int pitchRightOfLine = LowestMidiPitch + laneIndex;
                bool octaveBoundary = laneIndex < PitchRowCount && pitchRightOfLine % 12 == 0;
                dc.DrawLine(octaveBoundary ? OctaveLinePen : RowLinePen,
                    new Point(x, 0), new Point(x, laneAreaHeight));
            }

            // Divider between the note lanes and the key gutter.
            dc.DrawLine(OctaveLinePen, new Point(0, gutterTop), new Point(width, gutterTop));

            // The chord: a filled teal bar up each member lane, with its note name.
            foreach (int pitch in _chord)
            {
                if (!InRange(pitch)) continue;
                int laneIndex = LaneIndexOfPitch(pitch);
                double x = laneIndex * colWidth;
                var bar = new Rect(x + 1, 1, Math.Max(2, colWidth - 2), laneAreaHeight - 2);
                dc.DrawRectangle(ChordFillBrush, ChordBorderPen, bar);

                if (colWidth >= 6)
                {
                    string display = _spelledNoteNames != null && _spelledNoteNames.TryGetValue(pitch, out string? spelled)
                        ? spelled : NoteName(pitch);
                    var name = new FormattedText(display, CultureInfo.CurrentUICulture,
                        FlowDirection.LeftToRight, LabelTypeface, 9, ChordLabelBrush, pixelsPerDip);
                    DrawVerticalText(dc, name, x + colWidth / 2, laneAreaHeight / 2);
                }
            }
        }

        /// <summary>Draws text rotated 90° counter-clockwise (reading bottom-to-top), centered on (cx, cy).</summary>
        private static void DrawVerticalText(DrawingContext dc, FormattedText ft, double cx, double cy)
        {
            dc.PushTransform(new RotateTransform(-90, cx, cy));
            dc.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
            dc.Pop();
        }
    }
}
