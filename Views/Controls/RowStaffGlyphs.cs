using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The staff drawing shared by the Motivic Row Studio tab's two score
    /// staves — <see cref="SeriesQuarterNoteStaffControl"/> (the row) and
    /// <see cref="SpanSequenceStaffControl"/> (its named spans). Both write
    /// the same thing: a treble staff carrying quarter notes, one per order
    /// position, so the drawing lives here once rather than in each control.
    ///
    /// The glyphs come from the shipped Bravura SMuFL font, loaded by file URI
    /// beside the exe exactly as <see cref="SeriesStaffLaneControl"/> loads it
    /// (a pack URI does not resolve in an offscreen render harness). One em is
    /// one staff height, which is four spaces, so a glyph is drawn at font size
    /// 4 * space.
    /// </summary>
    internal static class RowStaffGlyphs
    {
        // Diatonic letter step of each pitch class (C=0 … B=6); the sharped
        // classes sit on their natural's step and carry an accidental.
        private static readonly int[] LetterStepOfPitchClass =
            { 0, 0, 1, 1, 2, 3, 3, 4, 4, 5, 5, 6 };

        private static readonly bool[] IsSharpPitchClass =
            { false, true, false, true, false, false, true, false, true, false, true, false };

        private static readonly FontFamily BravuraFamily =
            new(new Uri(AppContext.BaseDirectory), "./Resources/Fonts/#Bravura");

        internal static readonly Typeface BravuraTypeface =
            new(BravuraFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        // SMuFL code points, built from their numbers rather than written as
        // literal characters: the glyphs sit in the Private Use Area, where a
        // literal is invisible in the source and at the mercy of the file's
        // encoding. G clef, black notehead, sharp, single barline.
        internal static readonly string GlyphClefG = char.ConvertFromUtf32(0xE050);
        internal static readonly string GlyphNoteheadBlack = char.ConvertFromUtf32(0xE0A4);
        internal static readonly string GlyphAccidentalSharp = char.ConvertFromUtf32(0xE262);
        internal static readonly string GlyphBarlineSingle = char.ConvertFromUtf32(0xE030);
        internal static readonly string GlyphBarlineDouble = char.ConvertFromUtf32(0xE031);

        /// <summary>
        /// How much the notation is scaled down inside its black backdrop (his
        /// order 2026-08-04), so the staff and its notes stand clear of the
        /// rectangle's edges instead of running to them. The backdrop keeps its
        /// full size; only what is drawn on it shrinks, about the backdrop's
        /// center, which puts the margin on all four sides. Anything that hit
        /// tests against the drawing must map the pointer through the same
        /// scale — see SeriesQuarterNoteStaffControl's marker hit test.
        ///
        /// 0.925 since his order of 2026-08-08 (D121): "reduce the margin
        /// between all the staves and their black containers to about half of
        /// what it is now." The margin is what the shrink leaves — 0.85 left
        /// 7.5% of the backdrop clear on each side, and 0.925 leaves 3.75%,
        /// which is that halved.
        /// </summary>
        internal const double ContentScale = 0.925;

        // Headroom and footroom, in staff spaces. Raised from 3.5 each to 5.0
        // on 2026-08-04, when the staves were given a black rectangle behind
        // them for contrast: a note's stem runs 3.5 spaces from its notehead
        // and a pitch off the staff adds ledger lines beyond that, so at 3.5
        // the tallest notes reached past the rectangle's edge. Widening the
        // frame makes the staff space smaller for the same control height,
        // which is what shrinks the staff and its notes enough to fit.

        /// <summary>Headroom above the top staff line, in staff spaces.</summary>
        internal const double SpacesAboveTopLine = 5.0;

        /// <summary>Footroom below the bottom staff line, in staff spaces.</summary>
        internal const double SpacesBelowBottomLine = 5.0;

        /// <summary>The whole staff frame's height in staff spaces.</summary>
        internal const double TotalSpaces = SpacesAboveTopLine + 4.0 + SpacesBelowBottomLine;

        internal static readonly Pen StaffLinePen =
            new(new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A)), 1.0);

        internal static readonly Brush GlyphBrush =
            new SolidColorBrush(Color.FromRgb(0xE0, 0xE0, 0xE0));

        /// <summary>The house teal, for a point marker the user has highlighted.</summary>
        internal static readonly Brush HighlightBrush =
            new SolidColorBrush(Color.FromRgb(0x02, 0xD1, 0xD4));

        /// <summary>The house passive outline, for a marker standing unhighlighted.</summary>
        internal static readonly Brush PassiveMarkerBrush =
            new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A));

        /// <summary>
        /// The black rectangle drawn behind a staff for contrast (his order
        /// 2026-08-04). Flat black rather than ZyWndBackground: the point is
        /// the strongest contrast available behind light noteheads.
        /// </summary>
        internal static readonly Brush StaffBackdropBrush =
            new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0x00));

        /// <summary>
        /// The colors that tell one span group from another (his order
        /// 2026-08-04), each chosen to read clearly against the black backdrop
        /// and to be told apart from its neighbors. Twelve of them: a row of
        /// twelve positions cannot hold more than twelve spans that each start
        /// somewhere different, and he called more than this unlikely. Past the
        /// twelfth the list repeats — see <see cref="SpanColor"/>.
        /// </summary>
        private static readonly Brush[] SpanColors =
        {
            new SolidColorBrush(Color.FromRgb(0x4F, 0xC3, 0xF7)),   // light blue
            new SolidColorBrush(Color.FromRgb(0xFF, 0xB7, 0x4D)),   // orange
            new SolidColorBrush(Color.FromRgb(0x81, 0xC7, 0x84)),   // green
            new SolidColorBrush(Color.FromRgb(0xE5, 0x73, 0x73)),   // red
            new SolidColorBrush(Color.FromRgb(0xBA, 0x68, 0xC8)),   // purple
            new SolidColorBrush(Color.FromRgb(0xFF, 0xF1, 0x76)),   // yellow
            new SolidColorBrush(Color.FromRgb(0x4D, 0xD0, 0xE1)),   // cyan
            new SolidColorBrush(Color.FromRgb(0xF0, 0x62, 0x92)),   // pink
            new SolidColorBrush(Color.FromRgb(0x9C, 0xCC, 0x65)),   // lime
            new SolidColorBrush(Color.FromRgb(0x79, 0x86, 0xCB)),   // indigo
            new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x65)),   // deep orange
            new SolidColorBrush(Color.FromRgb(0xA1, 0x88, 0x7F)),   // warm gray
        };

        /// <summary>
        /// The color for the span at <paramref name="index"/> in drawing order.
        /// Beyond the twelfth span the list starts over, so two spans can share
        /// a color — the best that can be done once the differentiable colors
        /// run out, and the case he called very unlikely.
        /// </summary>
        internal static Brush SpanColor(int index)
            => SpanColors[((index % SpanColors.Length) + SpanColors.Length) % SpanColors.Length];

        static RowStaffGlyphs()
        {
            StaffLinePen.Freeze();
            ((Freezable)GlyphBrush).Freeze();
            ((Freezable)HighlightBrush).Freeze();
            ((Freezable)PassiveMarkerBrush).Freeze();
            ((Freezable)StaffBackdropBrush).Freeze();
            foreach (var brush in SpanColors) ((Freezable)brush).Freeze();
        }

        /// <summary>
        /// Staff position of a MIDI pitch in half-space steps above the bottom
        /// line (E4 = 0, F4 = 1, …; C4 = -2, B5 = 11). Any pitch is placed;
        /// those off the staff take ledger lines rather than being dropped.
        /// </summary>
        internal static int StaffPositionOfPitch(int pitch)
        {
            int octave = pitch / 12 - 1;
            int diatonic = octave * 7 + LetterStepOfPitchClass[pitch % 12];
            return diatonic - 30;   // E4's diatonic index is 30
        }

        internal static bool PitchTakesSharp(int pitch) => IsSharpPitchClass[pitch % 12];

        /// <summary>
        /// The pitches shifted by ONE whole-octave amount — every pitch by the
        /// same number of octaves, so the intervals between them are untouched
        /// — chosen so the notes, written on this treble staff, take the
        /// fewest ledger lines above and below in total (his order 2026-08-17:
        /// "When transforming the row, it should always be placed such that it
        /// has the fewest possible ledger lines above and/or below using
        /// Octave Transpositions"). A tie between shifts goes to the smaller
        /// move, so a row already placed as well as it can be comes back
        /// unchanged. Lives here rather than in RowForms because "how many
        /// ledger lines" is a fact of THIS treble-staff drawing, not of the
        /// pitches themselves.
        /// </summary>
        internal static IReadOnlyList<int> OctaveShiftToFewestLedgerLines(IReadOnlyList<int> pitches)
        {
            if (pitches.Count == 0) return pitches;

            int bestShift = 0;
            int bestCount = int.MaxValue;
            for (int shift = -4; shift <= 4; shift++)
            {
                int count = 0;
                foreach (int pitch in pitches)
                {
                    // An octave is 7 diatonic letter steps, so 7 half-space
                    // staff positions. Below the staff the first ledger line is
                    // position -2 (C4) and each further line is 2 positions
                    // down; above, the first is position 10 (A5) and each
                    // further line 2 positions up — the same spacing
                    // DrawQuarterNote draws them at.
                    int pos = StaffPositionOfPitch(pitch) + 7 * shift;
                    if (pos <= -2) count += -pos / 2;
                    else if (pos >= 10) count += (pos - 8) / 2;
                }
                if (count < bestCount
                    || (count == bestCount && Math.Abs(shift) < Math.Abs(bestShift)))
                {
                    bestCount = count;
                    bestShift = shift;
                }
            }
            return bestShift == 0 ? pitches : pitches.Select(p => p + 12 * bestShift).ToArray();
        }

        /// <summary>Draws the five staff lines across the given horizontal run.</summary>
        internal static void DrawStaffLines(DrawingContext dc, double left, double right,
            double bottomLineY, double sp)
        {
            for (int line = 0; line < 5; line++)
            {
                double y = bottomLineY - line * sp;
                dc.DrawLine(StaffLinePen, new Point(left, y), new Point(right, y));
            }
        }

        /// <summary>
        /// Draws ONE quarter note — ledger lines, accidental where the pitch
        /// class takes one, filled notehead and stem — centered on
        /// <paramref name="centerX"/>. The stem runs down from a note on or
        /// above the middle line and up from one below it, which is the
        /// standard direction; it is 3.5 spaces long and joins the notehead at
        /// its left edge going down, its right edge going up.
        /// </summary>
        internal static void DrawQuarterNote(DrawingContext dc, double centerX, int pitch,
            double bottomLineY, double sp, double pixelsPerDip, Brush brush)
        {
            int pos = StaffPositionOfPitch(pitch);
            double y = bottomLineY - pos * (sp / 2.0);

            double headWidth = MeasureGlyphWidth(GlyphNoteheadBlack, sp);
            double headX = centerX - headWidth / 2.0;

            // Ledger lines: every other position outward from the staff, below
            // (position -2 and down) and above (position 10 and up).
            double ledgerHalf = headWidth * 0.85;
            for (int lp = -2; lp >= pos; lp -= 2)
            {
                double ly = bottomLineY - lp * (sp / 2.0);
                dc.DrawLine(StaffLinePen, new Point(centerX - ledgerHalf, ly), new Point(centerX + ledgerHalf, ly));
            }
            for (int lp = 10; lp <= pos; lp += 2)
            {
                double ly = bottomLineY - lp * (sp / 2.0);
                dc.DrawLine(StaffLinePen, new Point(centerX - ledgerHalf, ly), new Point(centerX + ledgerHalf, ly));
            }

            if (PitchTakesSharp(pitch))
            {
                double sharpWidth = MeasureGlyphWidth(GlyphAccidentalSharp, sp);
                DrawGlyph(dc, GlyphAccidentalSharp, headX - sharpWidth - 1, y, sp, pixelsPerDip, brush);
            }

            DrawGlyph(dc, GlyphNoteheadBlack, headX, y, sp, pixelsPerDip, brush);

            // The stem. A hairline pen rather than a glyph: SMuFL leaves the
            // stem to the renderer, and a drawn line stays 1px at every size.
            double stemLength = 3.5 * sp;
            var stemPen = new Pen(brush, 1.2);
            stemPen.Freeze();
            if (pos >= 4)
                dc.DrawLine(stemPen, new Point(headX + 0.6, y), new Point(headX + 0.6, y + stemLength));
            else
                dc.DrawLine(stemPen, new Point(headX + headWidth - 0.6, y), new Point(headX + headWidth - 0.6, y - stemLength));
        }

        internal static void DrawGlyph(DrawingContext dc, string glyph, double x, double baselineY,
            double sp, double pixelsPerDip, Brush? brush = null)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * sp, brush ?? GlyphBrush, pixelsPerDip);
            dc.DrawText(ft, new Point(x, baselineY - ft.Baseline));
        }

        internal static double MeasureGlyphWidth(string glyph, double sp)
        {
            var ft = new FormattedText(glyph, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                BravuraTypeface, 4 * sp, Brushes.Black, 1.0);
            return ft.WidthIncludingTrailingWhitespace;
        }
    }
}
