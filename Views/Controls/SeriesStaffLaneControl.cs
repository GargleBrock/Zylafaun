using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A treble-clef staff lane for the 12-tone Row Studio, laid across the
    /// top of the two-octave piano roll: five staff lines running the control's
    /// full width, a G clef at the left (over the roll's key-gutter region),
    /// and one stemless black notehead per order position of the series — each
    /// drawn at the horizontal center of that position's piano-roll column, so
    /// every notehead stands directly over its note in the roll below.
    ///
    /// Black-key pitches carry a sharp, matching the roll's pitch-name
    /// spellings (C#, D#, …). Ledger lines are drawn where a pitch needs them
    /// (C4 below the staff; A5 and B5 use the ledger line above it). The
    /// column geometry (key-gutter width, column count) is shared with
    /// <see cref="TwoOctavePianoRollControl"/>.
    /// </summary>
    public class SeriesStaffLaneControl : FrameworkElement
    {
        // Diatonic letter step of each pitch class (C=0 … B=6); the sharped
        // classes sit on their natural's step and carry an accidental.
        private static readonly int[] LetterStepOfPitchClass =
            { 0, 0, 1, 1, 2, 3, 3, 4, 4, 5, 5, 6 };

        private static readonly bool[] IsSharpPitchClass =
            { false, true, false, true, false, false, true, false, true, false, true, false };

        // The shipped SMuFL font (a loose file beside the exe): one em = one
        // staff height (4 spaces), glyphs registered on the baseline at their
        // attachment point. File URI, not a pack URI, so it also resolves in
        // offscreen render harnesses (same lesson as VoiceStaffControl).
        private static readonly FontFamily BravuraFamily =
            new(new Uri(AppContext.BaseDirectory), "./Resources/Fonts/#Bravura");
        private static readonly Typeface BravuraTypeface =
            new(BravuraFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        private const string GlyphClefG = "\uE050";
        private const string GlyphNoteheadBlack = "\uE0A4";
        private const string GlyphAccidentalSharp = "\uE262";

        // Vertical frame in staff spaces: headroom above the top line (B5 sits
        // 1.5 spaces above it), the 4-space staff, and footroom below the
        // bottom line (C4 sits 1 space below it).
        private const double SpacesAboveTopLine = 2.5;
        private const double SpacesBelowBottomLine = 2.0;
        private const double TotalSpaces = SpacesAboveTopLine + 4.0 + SpacesBelowBottomLine;

        private static readonly Pen StaffLinePen = new(new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)), 1.0);
        private static readonly Brush GlyphBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0));

        static SeriesStaffLaneControl()
        {
            StaffLinePen.Freeze();
            ((Freezable)GlyphBrush).Freeze();
        }

        public SeriesStaffLaneControl()
        {
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
        }

        public static readonly DependencyProperty SeriesPitchesProperty =
            DependencyProperty.Register(
                nameof(SeriesPitches),
                typeof(IReadOnlyList<int>),
                typeof(SeriesStaffLaneControl),
                new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>
        /// The displayed series as ordered MIDI pitches (index = order
        /// position), the same list the roll shows. Pitches outside C4..B5
        /// are not drawn. Null or empty shows the bare clef and staff.
        /// </summary>
        public IReadOnlyList<int>? SeriesPitches
        {
            get => (IReadOnlyList<int>?)GetValue(SeriesPitchesProperty);
            set => SetValue(SeriesPitchesProperty, value);
        }

        /// <summary>
        /// Staff position of a MIDI pitch in half-space steps above the bottom
        /// line (E4 = 0, F4 = 1, …; C4 = -2, B5 = 11).
        /// </summary>
        private static int StaffPositionOfPitch(int pitch)
        {
            int octave = pitch / 12 - 1;
            int diatonic = octave * 7 + LetterStepOfPitchClass[pitch % 12];
            return diatonic - 30;   // E4's diatonic index is 30
        }

        protected override void OnRender(DrawingContext dc)
        {
            double width = ActualWidth;
            double height = ActualHeight;
            if (width < TwoOctavePianoRollControl.KeyGutterWidth + TwoOctavePianoRollControl.OrderColumnCount
                || height < TotalSpaces)
                return;

            double sp = height / TotalSpaces;
            double bottomLineY = (SpacesAboveTopLine + 4.0) * sp;
            double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

            // The five staff lines, full width.
            for (int line = 0; line < 5; line++)
            {
                double y = bottomLineY - line * sp;
                dc.DrawLine(StaffLinePen, new Point(0, y), new Point(width, y));
            }

            // The G clef, its reference loop on the G4 line (one space above
            // the bottom line), over the roll's key-gutter region.
            DrawGlyph(dc, GlyphClefG, 4, bottomLineY - sp, sp, pixelsPerDip);

            var series = SeriesPitches;
            if (series == null) return;

            double gridLeft = TwoOctavePianoRollControl.KeyGutterWidth;
            double colWidth = (width - gridLeft) / TwoOctavePianoRollControl.OrderColumnCount;

            for (int i = 0; i < series.Count && i < TwoOctavePianoRollControl.OrderColumnCount; i++)
            {
                int pitch = series[i];
                if (pitch < TwoOctavePianoRollControl.LowestMidiPitch
                    || pitch >= TwoOctavePianoRollControl.LowestMidiPitch + TwoOctavePianoRollControl.PitchRowCount)
                    continue;

                int pos = StaffPositionOfPitch(pitch);
                double y = bottomLineY - pos * (sp / 2.0);
                double colCenter = gridLeft + (i + 0.5) * colWidth;

                double headWidth = MeasureGlyphWidth(GlyphNoteheadBlack, sp);
                double headX = colCenter - headWidth / 2.0;

                // Ledger lines the pitch needs: below the staff (C4) and above
                // it (A5's line, which B5 also sits over).
                double ledgerHalf = headWidth * 0.85;
                for (int lp = -2; lp >= pos; lp -= 2)
                {
                    double ly = bottomLineY - lp * (sp / 2.0);
                    dc.DrawLine(StaffLinePen, new Point(colCenter - ledgerHalf, ly), new Point(colCenter + ledgerHalf, ly));
                }
                for (int lp = 10; lp <= pos; lp += 2)
                {
                    double ly = bottomLineY - lp * (sp / 2.0);
                    dc.DrawLine(StaffLinePen, new Point(colCenter - ledgerHalf, ly), new Point(colCenter + ledgerHalf, ly));
                }

                if (IsSharpPitchClass[pitch % 12])
                {
                    double sharpWidth = MeasureGlyphWidth(GlyphAccidentalSharp, sp);
                    DrawGlyph(dc, GlyphAccidentalSharp, headX - sharpWidth - 1, y, sp, pixelsPerDip);
                }

                DrawGlyph(dc, GlyphNoteheadBlack, headX, y, sp, pixelsPerDip);
            }
        }

        private static void DrawGlyph(DrawingContext dc, string glyph, double x, double baselineY,
            double sp, double pixelsPerDip)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * sp, GlyphBrush, pixelsPerDip);
            dc.DrawText(ft, new Point(x, baselineY - ft.Baseline));
        }

        private static double MeasureGlyphWidth(string glyph, double sp)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * sp, Brushes.Black, 1.0);
            return ft.WidthIncludingTrailingWhitespace;
        }
    }
}
