using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Draws ONE rhythm cell as notes — the way the percussion line draws them (ruling D213
    /// point 7), with the same glyphs and the same font, from the one source in
    /// <see cref="RhythmGlyphs"/>.
    ///
    /// <para>It is deliberately small and carries no surrounding apparatus:
    /// no scrolling, no caret, no measure numbers and no
    /// barlines, because a cell is shorter than a measure and has no barline to draw. What
    /// it shows is the cell's event lengths as note values on a short single line — which is
    /// what identifies a cell, its name being only a label.</para>
    ///
    /// <para>A cell carries no accents of its own (D213), so <see cref="Show"/> takes them
    /// as an argument. In the palette they are drawn with no levels at all — every note
    /// white, one flat color (his ruling 2026-08-24) — because there the cell has no
    /// position and so no accents to speak of; on a placed cell they are the levels the
    /// meter gives at the positions that cell has landed on (his order 2026-08-26,
    /// D230 third amendment, restoring what the first amendment over-removed), which is
    /// why the same cell reads differently after it is moved.</para>
    ///
    /// <para>The noteheads are centered on the line — the line passes through the middle
    /// of each head, the way a staff line passes through a head sitting on it — and the
    /// line is exactly 1 device pixel thick (his ruling 2026-08-24; before that the notes
    /// stood on top of a 1.5px line). The head center sits <see cref="HeadCenterInGlyph"/>
    /// below the glyph's layout top, a value measured from the rendered Segoe UI Symbol
    /// glyphs at this font size, not estimated.</para>
    /// </summary>
    public sealed class RhythmCellStrip : Canvas
    {
        /// <summary>Top of the 1px line; its center is LineY + 0.5.</summary>
        private const double LineY = 16.0;
        private const double LeftPad = 6.0;
        private const double RightPad = 8.0;
        private const double GlyphFloor = 6.0;
        private const double SpacingUnit = 16.0;
        private const double MaxSymbolWidth = 64.0;
        private const double NoteFontSize = 24.0;

        /// <summary>
        /// Distance from a note glyph's layout top to the vertical center of its head,
        /// measured by rendering the glyphs offscreen at <see cref="NoteFontSize"/>:
        /// the head band of the half, quarter, eighth and sixteenth spans rows 21–25,
        /// center 23 (the whole note's is 23.5, half a pixel off, accepted).
        /// </summary>
        private const double HeadCenterInGlyph = 23.0;

        /// <summary>Places each glyph so its head center falls on the line's center.</summary>
        private const double NoteGlyphTop = LineY + 0.5 - HeadCenterInGlyph;

        private static readonly Brush LineBrush = RhythmGlyphs.Frozen("#FFBBBBBB");

        public RhythmCellStrip()
        {
            Height = 22.0;
            Background = Brushes.Transparent;
            UseLayoutRounding = true;
        }

        /// <summary>
        /// Draws the cell from its events' notated half (D213 fourth and fifth
        /// amendments): each event's note value, dots, tuplet digit and tie come from
        /// its own <c>Duration</c>, never re-derived from a lattice.
        /// <paramref name="unitDenominator"/> is the placement's unit choice (D213
        /// point 6): the notated values shift by the ratio between it and the cell's
        /// authored unit (pass the authored unit to draw the cell as written).
        /// <paramref name="levels"/> gives one accent level per event; null draws every
        /// event flat white.
        /// </summary>
        public void Show(RhythmCell cell, int unitDenominator, IReadOnlyList<int>? levels = null)
        {
            ArgumentNullException.ThrowIfNull(cell);
            Children.Clear();

            var events = cell.Events;
            if (events.Length == 0) { Width = LeftPad + RightPad; return; }

            // The placement's unit re-values the cell: a cell authored at sixteenths
            // and placed at eighths sounds and reads twice as long, so every notated
            // value moves one step larger. Both units are powers of two, so the shift
            // is an exact scaling of the base note value.
            int placedUnit = Math.Max(1, unitDenominator);
            int authoredUnit = Math.Max(1, cell.AuthoredUnitDenominator);

            ulong minChronons = ulong.MaxValue;
            foreach (var cellEvent in events)
                minChronons = Math.Min(minChronons, Math.Max(1UL, cellEvent.Chronons));

            // With no levels given (the palette) every note is flat white; with levels
            // (a placed cell) each note takes its accent-level color.
            bool flat = levels == null;

            // A tuplet-bearing cell's plate carries no name text (his order
            // 2026-08-26); the strip takes the name row's vertical space instead and
            // draws the tuplet brace there, below the notes.
            Height = cell.HasTuplet ? 36.0 : 22.0;

            double x = LeftPad;
            var glyphLefts = new double[events.Length];

            for (int i = 0; i < events.Length; i++)
            {
                var metric = events[i].Note.WrittenValue;
                int baseNote = metric?.BaseNote ?? 4;
                int dots = metric?.Dots ?? 0;

                int shownBase = Math.Clamp(baseNote * placedUnit / Math.Max(1, authoredUnit), 1, 128);

                double width = Math.Min(
                    MaxSymbolWidth,
                    GlyphFloor + SpacingUnit * Math.Sqrt(events[i].Chronons / (double)minChronons));

                var glyph = new TextBlock
                {
                    Text = RhythmGlyphs.NoteGlyph(shownBase) + RhythmGlyphs.DotMarks(dots),
                    FontFamily = RhythmGlyphs.GlyphFontFamily,
                    FontSize = NoteFontSize,
                    Foreground = flat ? Brushes.White : RhythmGlyphs.BrushForLevel(
                        levels != null && i < levels.Count ? Math.Clamp(levels[i], 1, 8) : 1),
                    IsHitTestVisible = false
                };
                SetLeft(glyph, x + 2);
                SetTop(glyph, NoteGlyphTop);
                Children.Add(glyph);
                glyphLefts[i] = x + 2;

                // A tie to the NEXT event (TieFlags.Right) draws as a small arc from
                // under this head to under the next; the next event carries the
                // matching Left flag and draws nothing of its own.
                if (i > 0 && (events[i - 1].Note.Tie).HasFlag(TieFlags.Right)
                          && (events[i].Note.Tie).HasFlag(TieFlags.Left))
                    AddTieArc(glyphLefts[i - 1] + 4, glyphLefts[i] + 2);

                x += width;
            }

            // The tuplet brace, one per run of consecutive tuplet members, in the
            // band below the notes.
            for (int i = 0; i < events.Length; i++)
            {
                if ((events[i].Note.WrittenValue?.TupletDivisor ?? 1) <= 1) continue;
                int runStart = i;
                while (i + 1 < events.Length
                       && (events[i + 1].Note.WrittenValue?.TupletDivisor ?? 1) > 1)
                    i++;
                AddTupletBrace(
                    events[runStart].Note.WrittenValue?.TupletDivisor ?? 3,
                    glyphLefts[runStart],
                    glyphLefts[i] + 10);
            }

            var line = new Rectangle
            {
                Width = Math.Max(x - LeftPad + RightPad, 12),
                Height = 1.0,
                Fill = LineBrush,
                IsHitTestVisible = false
            };
            // Aliased so the 1px line lands on whole device pixels and stays 1px,
            // instead of antialiasing into a blurred 2px band.
            RenderOptions.SetEdgeMode(line, EdgeMode.Aliased);
            SetLeft(line, 0);
            SetTop(line, LineY);
            Children.Add(line);

            Width = x + RightPad;
        }

        /// <summary>
        /// The tuplet brace: a square bracket below the tuplet group — end ticks
        /// rising toward the notes, the digit ("3" for a triplet) standing in a gap
        /// at the bracket's middle — drawn in the band the plate's name text would
        /// otherwise occupy (his order 2026-08-26).
        /// </summary>
        private void AddTupletBrace(int divisor, double spanLeft, double spanRight)
        {
            const double BraceY = 30.5;      // the bracket's horizontal line
            const double TickTop = 25.5;     // end ticks rise to here, toward the notes
            const double DigitGap = 6.0;     // clear space either side of the digit

            var digit = new TextBlock
            {
                Text = divisor.ToString(),
                FontSize = 10,
                Foreground = LineBrush,
                IsHitTestVisible = false
            };
            digit.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double mid = (spanLeft + spanRight) / 2.0;
            double digitHalf = digit.DesiredSize.Width / 2.0;
            SetLeft(digit, mid - digitHalf);
            SetTop(digit, BraceY - digit.DesiredSize.Height / 2.0);
            Children.Add(digit);

            var geometry = new PathGeometry
            {
                Figures =
                {
                    // Left half: tick up, then the line to the digit's gap.
                    new PathFigure
                    {
                        StartPoint = new Point(spanLeft, TickTop),
                        Segments =
                        {
                            new LineSegment(new Point(spanLeft, BraceY), isStroked: true),
                            new LineSegment(new Point(mid - digitHalf - DigitGap, BraceY), isStroked: true)
                        }
                    },
                    // Right half: line from the gap, then the tick up.
                    new PathFigure
                    {
                        StartPoint = new Point(mid + digitHalf + DigitGap, BraceY),
                        Segments =
                        {
                            new LineSegment(new Point(spanRight, BraceY), isStroked: true),
                            new LineSegment(new Point(spanRight, TickTop), isStroked: true)
                        }
                    }
                }
            };
            var brace = new System.Windows.Shapes.Path
            {
                Data = geometry,
                Stroke = LineBrush,
                StrokeThickness = 1.0,
                IsHitTestVisible = false
            };
            RenderOptions.SetEdgeMode(brace, EdgeMode.Aliased);
            Children.Add(brace);
        }

        /// <summary>
        /// A tie: a shallow arc below the two tied noteheads (the stems point up, so
        /// the tie takes the head side), from just right of the first head to just
        /// left of the second.
        /// </summary>
        private void AddTieArc(double fromX, double toX)
        {
            var figure = new PathFigure
            {
                StartPoint = new Point(fromX + 2, LineY + 4.5),
                Segments =
                {
                    new QuadraticBezierSegment(
                        new Point((fromX + toX) / 2.0 + 2, LineY + 8.5),
                        new Point(toX + 2, LineY + 4.5),
                        isStroked: true)
                }
            };
            var arc = new System.Windows.Shapes.Path
            {
                Data = new PathGeometry { Figures = { figure } },
                Stroke = LineBrush,
                StrokeThickness = 1.0,
                IsHitTestVisible = false
            };
            Children.Add(arc);
        }
    }
}
