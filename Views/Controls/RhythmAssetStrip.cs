using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Draws ONE rhythm asset the way a palette button shows it (D276): the time
    /// signature, the single event line, and only the events that fit inside
    /// <see cref="MaxStripWidth"/> — a long rhythm is cut off there, the button being
    /// an identifier and not a reading copy. The glyphs, the font and the line
    /// metrics are <see cref="RhythmCellStrip"/>'s, so a rhythm button and a cell
    /// button read at the same scale on one palette.
    ///
    /// <para>Each note is drawn in its accent level's color
    /// (<see cref="RhythmGlyphs.BrushForLevel"/>) — a rhythm carries accents of its
    /// own, unlike a cell in the abstract, which is why the cells draw flat white
    /// here and these do not.</para>
    ///
    /// <para>An event whose duration is no single plain or dotted value is written
    /// as TIED pieces (D276 first amendment — "which follows practice": the
    /// Charleston's held second attack is an eighth tied to a half, not a rounded
    /// half). The split lands on the strongest lattice boundary inside the span —
    /// a barline first, then the measure's halves, then quarters, the earliest
    /// winning a tie of strength — and each side splits again the same way until
    /// every piece is a writable value, so the reader sees the strong beats. A
    /// duration no lattice boundary can rescue (a tuplet member) still rounds
    /// down, drawn a step short.</para>
    /// </summary>
    public sealed class RhythmAssetStrip : Canvas
    {
        // The line and glyph metrics are RhythmCellStrip's, kept identical so the
        // two button kinds carry the same note size at the same button height.
        private const double LineY = 16.0;
        private const double LeftPad = 6.0;
        private const double RightPad = 8.0;
        private const double GlyphFloor = 6.0;
        private const double SpacingUnit = 16.0;
        private const double MaxSymbolWidth = 64.0;
        private const double NoteFontSize = 24.0;
        private const double HeadCenterInGlyph = 23.0;
        private const double NoteGlyphTop = LineY + 0.5 - HeadCenterInGlyph;

        /// <summary>
        /// Where the strip stops taking events, in the strip's own (unscaled) units —
        /// the knob that decides how much of a long rhythm "comfortably fits on the
        /// button" (his words, 2026-09-02).
        /// </summary>
        public const double MaxStripWidth = 240.0;

        /// <summary>Gap between the time signature's digits and the first note.</summary>
        private const double SignatureGap = 6.0;

        private const double SignatureFontSize = 13.0;

        private static readonly Brush LineBrush = RhythmGlyphs.Frozen("#FFBBBBBB");

        public RhythmAssetStrip()
        {
            // 36 rather than the cell strip's 22: the signature's lower digit takes
            // the band below the line that a cell never uses. The cell PLATE carries
            // its name text in a band of about the same height, so the two finished
            // plates still scale near-identically into one button height.
            Height = 36.0;
            Background = Brushes.Transparent;
            UseLayoutRounding = true;
        }

        /// <summary>
        /// Draws <paramref name="rhythm"/>: its time signature stacked over the line
        /// at the left, then one note per attack in its accent level's color, spaced
        /// by the time to the next attack, until the next note would pass
        /// <see cref="MaxStripWidth"/> — everything after that is left off.
        /// <para>A rhythm beginning on the upbeat (<see cref="RhythmAsset.UpbeatPositions"/>
        /// &gt; 0, D276 second amendment) opens with the rest that fills its upbeat
        /// span, and its final note carries a tie arc extending right and attaching
        /// to nothing — saying the note continues into the next cycle's opening-rest
        /// slot.</para>
        /// </summary>
        public void Show(RhythmAsset rhythm)
        {
            ArgumentNullException.ThrowIfNull(rhythm);
            Children.Clear();

            double x = LeftPad;
            x += AddTimeSignature(rhythm.Signature, x) + SignatureGap;

            bool upbeat = rhythm.UpbeatPositions > 0 && rhythm.GridPositionChronons > 0;
            if (upbeat)
            {
                // The opening rest, in the same written values a note would take.
                foreach (var piece in DecomposePieces(
                    0, (ulong)rhythm.UpbeatPositions * rhythm.GridPositionChronons,
                    rhythm.MeasureChronons, rhythm.GridPositionChronons))
                {
                    var rest = new TextBlock
                    {
                        Text = RhythmGlyphs.RestGlyph(piece.Denominator)
                               + RhythmGlyphs.DotMarks(piece.Dots),
                        FontFamily = RhythmGlyphs.GlyphFontFamily,
                        FontSize = NoteFontSize,
                        Foreground = Brushes.White,
                        IsHitTestVisible = false
                    };
                    SetLeft(rest, x + 2);
                    SetTop(rest, RestGlyphTop(piece.Denominator));
                    Children.Add(rest);
                    x += GlyphFloor + SpacingUnit;
                }
            }

            var notes = rhythm.EnumerateNotes().ToList();
            if (notes.Count > 0)
            {
                // Spacing follows the time to the NEXT attack (the last attack takes
                // the rest of the strip), so a note followed by rest keeps the width
                // of its whole span, the way the cells space by event length.
                var gaps = new ulong[notes.Count];
                for (int i = 0; i < notes.Count; i++)
                {
                    ulong end = i + 1 < notes.Count ? notes[i + 1].StartChronons : rhythm.TotalChronons;
                    gaps[i] = Math.Max(1UL, end - notes[i].StartChronons);
                }
                ulong minGap = gaps.Min();

                bool cutOff = false;
                double lastGlyphLeft = double.NaN;
                for (int i = 0; i < notes.Count && !cutOff; i++)
                {
                    var pieces = DecomposePieces(
                        notes[i].StartChronons, notes[i].DurationChronons,
                        rhythm.MeasureChronons, rhythm.GridPositionChronons);
                    var brush = RhythmGlyphs.BrushForLevel(Math.Clamp(notes[i].AccentLevel, 1, 8));

                    double previousLeft = double.NaN;
                    for (int p = 0; p < pieces.Count; p++)
                    {
                        double width = Math.Min(
                            MaxSymbolWidth,
                            GlyphFloor + SpacingUnit * Math.Sqrt(
                                (pieces.Count == 1 ? gaps[i] : pieces[p].Chronons) / (double)minGap));
                        if (x + width > MaxStripWidth) { cutOff = true; break; }

                        var glyph = new TextBlock
                        {
                            Text = RhythmGlyphs.NoteGlyph(pieces[p].Denominator)
                                   + RhythmGlyphs.DotMarks(pieces[p].Dots),
                            FontFamily = RhythmGlyphs.GlyphFontFamily,
                            FontSize = NoteFontSize,
                            Foreground = brush,
                            IsHitTestVisible = false
                        };
                        SetLeft(glyph, x + 2);
                        SetTop(glyph, NoteGlyphTop);
                        Children.Add(glyph);

                        // The pieces of one event are one sounding: every piece after
                        // the first joins its predecessor with a tie arc.
                        if (p > 0) AddTieArc(previousLeft + 4, x + 4);
                        previousLeft = x + 2;
                        lastGlyphLeft = x + 2;

                        x += width;
                    }
                }

                // The hanging tie of an upbeat rhythm (D276 second amendment): an
                // arc from the final note extending right, attached to nothing —
                // the note continues into the next cycle's opening-rest slot. Drawn
                // only when the final note actually made it onto the strip.
                if (upbeat && !cutOff && !double.IsNaN(lastGlyphLeft))
                {
                    AddTieArc(lastGlyphLeft + 4, lastGlyphLeft + 18);
                    x += 8;
                }
            }

            var line = new Rectangle
            {
                Width = Math.Max(x - LeftPad + RightPad, 12),
                Height = 1.0,
                Fill = LineBrush,
                IsHitTestVisible = false
            };
            RenderOptions.SetEdgeMode(line, EdgeMode.Aliased);
            SetLeft(line, 0);
            SetTop(line, LineY);
            Children.Add(line);

            Width = x + RightPad;
        }

        /// <summary>
        /// The stacked time signature: numerator above the line, denominator below
        /// it, both centered on one vertical axis, the line itself standing between
        /// them as it does on a one-line staff. Returns the width the pair takes.
        /// </summary>
        private double AddTimeSignature(TimeSignature signature, double left)
        {
            var numerator = SignatureDigits(signature.Numerator.ToString());
            var denominator = SignatureDigits(signature.Denominator.ToString());
            numerator.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            denominator.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

            double width = Math.Max(numerator.DesiredSize.Width, denominator.DesiredSize.Width);
            double axis = left + width / 2.0;

            SetLeft(numerator, axis - numerator.DesiredSize.Width / 2.0);
            SetTop(numerator, LineY - numerator.DesiredSize.Height + 2);
            Children.Add(numerator);

            SetLeft(denominator, axis - denominator.DesiredSize.Width / 2.0);
            SetTop(denominator, LineY - 1);
            Children.Add(denominator);

            return width;
        }

        /// <summary>
        /// Layout top for a rest glyph, per denominator. Rests carry different ink
        /// bands in the Segoe UI Symbol box than notes do (measured by offscreen
        /// render at FontSize 24, not estimated: quarter rest rows 9–25, eighth
        /// 9–17, sixteenth 9–22, half block 11–15, whole block 10–14), so each is
        /// placed by its own convention: the whole rest hangs from the line, the
        /// half rest sits on it, and the rest of them center on it.
        /// </summary>
        private static double RestGlyphTop(int denominator) => denominator switch
        {
            1 => 7.0,       // block's top row (10) on the line's underside (17)
            2 => 1.0,       // block's bottom row (15) on the line's top (16)
            4 => -0.5,      // ink center 17 on the line's center (16.5)
            8 => 3.5,       // ink center 13
            16 => 1.0,      // ink center 15.5
            32 => -0.5,     // ink center 17
            _ => -1.0,      // sixty-fourth, ink center 17.5
        };

        private static TextBlock SignatureDigits(string text) => new()
        {
            Text = text,
            FontSize = SignatureFontSize,
            FontWeight = FontWeights.Bold,
            Foreground = Brushes.White,
            IsHitTestVisible = false
        };

        /// <summary>
        /// The plain and single-dotted note values, longest first, by exact chronon
        /// length — down to the sixty-fourth, the shortest value the Rhythm Studio
        /// writes.
        /// </summary>
        private static readonly (ulong Chronons, int Denominator, int Dots)[] WrittenValues = BuildWrittenValues();

        private static (ulong, int, int)[] BuildWrittenValues()
        {
            ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            var values = new List<(ulong, int, int)>();
            for (int denominator = 1; denominator <= 64; denominator *= 2)
            {
                values.Add((w / (ulong)denominator * 3 / 2, denominator, 1));
                values.Add((w / (ulong)denominator, denominator, 0));
            }
            return values.OrderByDescending(v => v.Item1).ToArray();
        }

        /// <summary>One written piece of an event: its length and its glyph.</summary>
        internal readonly record struct WrittenPiece(ulong Chronons, int Denominator, int Dots);

        /// <summary>
        /// Splits one event's duration into tie-joined written pieces (see the class
        /// remarks). A duration that is itself a plain or dotted value is one piece.
        /// Otherwise the span splits at the strongest lattice boundary strictly
        /// inside it — a barline outranks everything; below that, strength is how
        /// coarse a binary division of the measure the boundary falls on; equal
        /// strength goes to the earliest — and each side splits again the same way.
        /// A span holding no lattice boundary that is no writable value (a tuplet
        /// member) rounds DOWN to the largest value that fits, as before.
        /// Internal so the tests can drive it directly.
        /// </summary>
        internal static List<WrittenPiece> DecomposePieces(
            ulong startChronons, ulong durationChronons, ulong measureChronons, ulong positionChronons)
        {
            var pieces = new List<WrittenPiece>();
            Decompose(startChronons, durationChronons, pieces, depth: 0);
            return pieces;

            void Decompose(ulong start, ulong duration, List<WrittenPiece> into, int depth)
            {
                if (duration == 0) return;

                // A written note never crosses a barline — even a duration that is
                // itself a writable value ties across the bar instead (Son Clave
                // 3-2's third stroke: quarter tied to quarter, never one half).
                if (depth < 8 && measureChronons > 0)
                {
                    ulong barline = (start / measureChronons + 1) * measureChronons;
                    if (barline < start + duration)
                    {
                        Decompose(start, barline - start, into, depth + 1);
                        Decompose(barline, start + duration - barline, into, depth + 1);
                        return;
                    }
                }

                foreach (var (length, denominator, dots) in WrittenValues)
                {
                    if (length == duration)
                    {
                        into.Add(new WrittenPiece(length, denominator, dots));
                        return;
                    }
                }

                ulong boundary = depth < 8 && measureChronons > 0 && positionChronons > 0
                    ? StrongestBoundaryInside(start, duration, measureChronons, positionChronons)
                    : 0;
                if (boundary == 0)
                {
                    // No boundary to split at: round down, the pre-amendment behavior.
                    foreach (var (length, denominator, dots) in WrittenValues)
                    {
                        if (length <= duration)
                        {
                            into.Add(new WrittenPiece(length, denominator, dots));
                            return;
                        }
                    }
                    return;
                }

                Decompose(start, boundary - start, into, depth + 1);
                Decompose(boundary, start + duration - boundary, into, depth + 1);
            }
        }

        /// <summary>
        /// The strongest lattice boundary strictly inside (start, start+duration), or
        /// 0 when the span holds none. A barline is strongest; below it, a boundary's
        /// strength is the coarsest binary division of the measure it falls on (the
        /// half-measure outranks the quarter-measure, and so on); equal strength goes
        /// to the earliest boundary.
        /// </summary>
        private static ulong StrongestBoundaryInside(
            ulong start, ulong duration, ulong measureChronons, ulong positionChronons)
        {
            ulong best = 0;
            int bestStrength = int.MaxValue;

            ulong first = (start / positionChronons + 1) * positionChronons;
            for (ulong t = first; t < start + duration; t += positionChronons)
            {
                int strength;
                if (t % measureChronons == 0) strength = 0;
                else
                {
                    strength = int.MaxValue - 1;
                    ulong unit = measureChronons;
                    for (int k = 1; k <= 8; k++)
                    {
                        unit /= 2;
                        if (unit == 0) break;
                        if (t % unit == 0) { strength = k; break; }
                    }
                }

                if (strength < bestStrength) { bestStrength = strength; best = t; }
            }

            return best;
        }

        /// <summary>
        /// A tie: a shallow arc below the two tied noteheads (the stems point up, so
        /// the tie takes the head side) — the same arc <see cref="RhythmCellStrip"/>
        /// draws for its tied cell events.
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
