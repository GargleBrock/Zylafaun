using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Services.Generators.Counterpoint.Figures;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The picture of a figure on one staff, beside its name in the Style Library (ruling C204, twenty-second amendment). The quick
    /// notes are beamed by the crotchet, as the figure stands against the beat when it is sung. The last note has no stem where the
    /// composing code gives it its length. A figure is written in the Figure window, in the Notation.
    /// </summary>
    public sealed class FigureStaffControl : FrameworkElement
    {
        private const string HeadBlack = "\uE0A4", HeadHalf = "\uE0A3", HeadWhole = "\uE0A2", Dot = "\uE1E7";
        private const string QuaverUp = "\uE240", QuaverDown = "\uE241", SemiquaverUp = "\uE242", SemiquaverDown = "\uE243";

        private IReadOnlyList<FigureOnStaff.Note> _notes = Array.Empty<FigureOnStaff.Note>();
        private EnteredFigure? _figure;

        public FigureStaffControl()
        {
            ClipToBounds = true;
        }

        /// <summary>The distance between two lines of the staff.</summary>
        public double Space { get; set; } = 12;

        /// <summary>The figure shown.</summary>
        public EnteredFigure? Figure
        {
            get => _figure;
            set
            {
                _figure = value;
                _notes = value is null ? Array.Empty<FigureOnStaff.Note>() : NotesOf(value);
                InvalidateVisual();
            }
        }

        /// <summary>Whether the figure says how long its last note is.</summary>
        private static bool SaysItsLastLength(EnteredFigure figure) => figure.Placement == FigurePlacement.LastNoteEndsImmediatelyBeforeABeat;

        private static IReadOnlyList<FigureOnStaff.Note> NotesOf(EnteredFigure figure)
            => FigureOnStaff.NotesOf(SaysItsLastLength(figure) ? figure : figure with { LastLength = EnteredFigure.Beat });

        // ── Where things stand ───────────────────────────────────────────────────

        // The staff stands in the middle of the control's height; places run in half spaces from its bottom line upward.
        private double BottomLine => ActualHeight / 2 + 2 * Space;

        internal double YOf(int place) => BottomLine - place * Space / 2;

        private static double RoomAfter(int semiquavers) => semiquavers switch { 1 => 2.5, 2 or 3 => 3.1, 4 or 6 => 3.6, _ => 4.2 };

        private double FirstNoteX => 1.6 * Space;

        /// <summary>The middle of each notehead, left to right; drawn closer together where the staff is too short for them.</summary>
        internal double[] CentersOf(IReadOnlyList<FigureOnStaff.Note> notes)
        {
            var at = new double[notes.Count];
            double x = 0;
            for (int i = 0; i < notes.Count; i++)
            {
                at[i] = x;
                x += RoomAfter(notes[i].Semiquavers) * Space;
            }
            double room = ActualWidth - FirstNoteX - 1.4 * Space;
            double closer = notes.Count > 1 && at[^1] > room && room > 0 ? room / at[^1] : 1;
            return at.Select(a => FirstNoteX + a * closer).ToArray();
        }

        // ── The drawing ──────────────────────────────────────────────────────────

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (ActualWidth < 4 * Space || ActualHeight < 5 * Space) return;
            double pixels = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            RowStaffGlyphs.DrawStaffLines(dc, 0.5 * Space, ActualWidth - 0.5 * Space, BottomLine, Space);
            var notes = _notes;
            double headWidth = RowStaffGlyphs.MeasureGlyphWidth(HeadBlack, Space);
            if (notes.Count == 0 || _figure is null) return;

            var centers = CentersOf(notes);
            var ink = RowStaffGlyphs.GlyphBrush;
            for (int i = 0; i < notes.Count; i++)
            {
                LedgerLines(dc, centers[i], notes[i].Place, headWidth);
                bool last = i == notes.Count - 1 && !SaysItsLastLength(_figure);   // its length is the composing code's
                RowStaffGlyphs.DrawGlyph(dc, !last && notes[i].Semiquavers >= 16 ? HeadWhole : !last && notes[i].Semiquavers >= 8 ? HeadHalf : HeadBlack, centers[i] - headWidth / 2, YOf(notes[i].Place), Space, pixels, ink);
                if (notes[i].TiedOn) Tie(dc, centers[i], centers[i + 1], YOf(notes[i].Place), notes[i].Place < FigureOnStaff.MiddlePlace ? 1 : -1);
                if (!last && notes[i].Semiquavers % 3 == 0)
                    RowStaffGlyphs.DrawGlyph(dc, Dot, centers[i] + headWidth / 2 + 0.35 * Space, YOf(notes[i].Place % 2 == 0 ? notes[i].Place + 1 : notes[i].Place), Space, pixels, ink);
            }
            foreach (var group in BeamedGroups(_figure)) Stems(dc, notes, group, centers, headWidth, pixels, ink);
        }

        /// <summary>The notes with stems in groups that stand under one beam: quavers and shorter ones within one crotchet; any other note alone. The last
        /// note is among them where the figure says its length.</summary>
        internal static List<List<int>> BeamedGroups(EnteredFigure figure)
        {
            var notes = NotesOf(figure);
            var groups = new List<List<int>>();
            int at = figure.Offset, crotchet = -1;
            for (int i = 0; i < notes.Count - (SaysItsLastLength(figure) ? 0 : 1); at += notes[i].Semiquavers, i++)
            {
                bool beamed = notes[i].Semiquavers < 4;
                if (beamed && crotchet == at / 4) groups[^1].Add(i);
                else groups.Add(new List<int> { i });
                crotchet = beamed ? at / 4 : -1;
            }
            return groups;
        }

        private void Stems(DrawingContext dc, IReadOnlyList<FigureOnStaff.Note> notes, List<int> group, double[] centers, double headWidth, double pixels, Brush ink)
        {
            if (group.Count == 1 && notes[group[0]].Semiquavers >= 16) return;   // a semibreve has none
            bool up = group.Average(i => notes[i].Place) < FigureOnStaff.MiddlePlace;
            double away = up ? -1 : 1;   // the direction, on screen, from a head to its stem's end
            double StemX(int i) => up ? centers[i] + headWidth / 2 - 0.05 * Space : centers[i] - headWidth / 2 + 0.05 * Space;
            static Pen Line(Brush brush, double width) { var pen = new Pen(brush, width); pen.Freeze(); return pen; }
            double stemWidth = Math.Max(1, 0.12 * Space);
            if (group.Count == 1)
            {
                int i = group[0];
                double end = YOf(notes[i].Place) + away * 3.5 * Space;
                dc.DrawLine(Line(ink, stemWidth), new Point(StemX(i), YOf(notes[i].Place)), new Point(StemX(i), end));
                if (notes[i].Semiquavers < 4)
                    RowStaffGlyphs.DrawGlyph(dc, notes[i].Semiquavers == 1 ? (up ? SemiquaverUp : SemiquaverDown) : up ? QuaverUp : QuaverDown, StemX(i) - stemWidth / 2, end, Space, pixels, ink);
                return;
            }

            // One beam: it follows the first and the last note, never more than one space, and stands far enough from every head.
            double first = YOf(notes[group[0]].Place), final = YOf(notes[group[^1]].Place);
            double slope = Math.Clamp(final - first, -Space, Space) / (StemX(group[^1]) - StemX(group[0]));
            double BeamAt(double x, double start) => start + slope * (x - StemX(group[0]));
            double shortest = (group.Any(i => notes[i].Semiquavers == 1) ? 3.3 : 2.8) * Space;
            double start = first + away * 3.4 * Space;
            foreach (int i in group)
            {
                double lacking = shortest - away * (BeamAt(StemX(i), start) - YOf(notes[i].Place));
                if (lacking > 0) start += away * lacking;
            }
            foreach (int i in group)
                dc.DrawLine(Line(ink, stemWidth), new Point(StemX(i), YOf(notes[i].Place)), new Point(StemX(i), BeamAt(StemX(i), start)));
            void Beam(double left, double right, double towardHeads)
            {
                double thick = 0.5 * Space, inward = -away;
                double l = BeamAt(left, start) + inward * towardHeads, r = BeamAt(right, start) + inward * towardHeads;
                var shape = new StreamGeometry();
                using (var g = shape.Open())
                {
                    g.BeginFigure(new Point(left, l), true, true);
                    g.PolyLineTo(new[] { new Point(right, r), new Point(right, r + inward * thick), new Point(left, l + inward * thick) }, true, false);
                }
                shape.Freeze();
                dc.DrawGeometry(RowStaffGlyphs.GlyphBrush, null, shape);
            }
            Beam(StemX(group[0]) - stemWidth / 2, StemX(group[^1]) + stemWidth / 2, 0);
            for (int k = 0; k < group.Count; k++)
            {
                if (notes[group[k]].Semiquavers != 1) continue;
                double x = StemX(group[k]);
                bool withNext = k + 1 < group.Count && notes[group[k + 1]].Semiquavers == 1, withBefore = k > 0 && notes[group[k - 1]].Semiquavers == 1;
                if (withNext) Beam(x - stemWidth / 2, StemX(group[k + 1]) + stemWidth / 2, 0.75 * Space);
                else if (!withBefore) { if (k > 0) Beam(x - 1.1 * Space, x + stemWidth / 2, 0.75 * Space); else Beam(x - stemWidth / 2, x + 1.1 * Space, 0.75 * Space); }
            }
        }

        // A tie from one head to the next, on the side away from the stems.
        private void Tie(DrawingContext dc, double from, double to, double y, int side)
        {
            double edge = y + side * 0.7 * Space, left = from + 0.5 * Space, right = to - 0.5 * Space, rise = side * 0.8 * Space;
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(new Point(left, edge), true, true);
                g.BezierTo(new Point(left + 0.5 * Space, edge + rise), new Point(right - 0.5 * Space, edge + rise), new Point(right, edge), true, false);
                g.BezierTo(new Point(right - 0.5 * Space, edge + 0.7 * rise), new Point(left + 0.5 * Space, edge + 0.7 * rise), new Point(left, edge), true, false);
            }
            shape.Freeze();
            dc.DrawGeometry(RowStaffGlyphs.GlyphBrush, null, shape);
        }

        private void LedgerLines(DrawingContext dc, double center, int place, double headWidth)
        {
            void Line(int at) => dc.DrawLine(RowStaffGlyphs.StaffLinePen, new Point(center - headWidth * 0.85, YOf(at)), new Point(center + headWidth * 0.85, YOf(at)));
            for (int at = -2; at >= place; at -= 2) Line(at);
            for (int at = 10; at <= place; at += 2) Line(at);
        }
    }
}
