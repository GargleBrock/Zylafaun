using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Services.Generators.Counterpoint.Figures;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// One treble staff with the notes of a figure (ruling C204, twenty-second amendment): the picture beside a figure's name in
    /// the Style Library, and, with an <see cref="Entry"/>, the staff of the figure window, where a click writes a note, a drag
    /// moves one and the pointer shows where a note would go. The quick notes are beamed by the crotchet, the last note standing
    /// on a crotchet's place, as the figure is sung. The last note has no stem: the composing code gives it its length.
    /// </summary>
    public sealed class FigureStaffControl : FrameworkElement
    {
        private const string Clef = "\uE050", HeadBlack = "\uE0A4", HeadHalf = "\uE0A3", Dot = "\uE1E7";
        private const string QuaverUp = "\uE240", QuaverDown = "\uE241", SemiquaverUp = "\uE242", SemiquaverDown = "\uE243";

        private static readonly Brush HighlightedNote = Frozen(0xFF, 0xE0, 0x4D);
        private static readonly Brush PointerNote = Frozen(0x70, 0x70, 0x70);

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private IReadOnlyList<FigureEntry.Note> _notes = Array.Empty<FigureEntry.Note>();
        private FigureEntry? _entry;
        private int? _playing;
        private Point? _pointer;
        private int? _pressed;
        private bool _pressedWasHighlighted, _moved;

        public FigureStaffControl()
        {
            ClipToBounds = true;
        }

        /// <summary>The distance between two lines of the staff.</summary>
        public double Space { get; set; } = 12;

        /// <summary>Whether a treble clef stands at the left.</summary>
        public bool ShowsClef { get; set; } = true;

        /// <summary>The notes shown; the entry's where there is one.</summary>
        public IReadOnlyList<FigureEntry.Note> Notes
        {
            get => _entry?.Notes ?? _notes;
            set { _notes = value; InvalidateVisual(); }
        }

        /// <summary>The figure being written here. Null: the staff is a picture and takes no click.</summary>
        public FigureEntry? Entry
        {
            get => _entry;
            set
            {
                if (_entry is not null) _entry.Changed -= Entry_Changed;
                _entry = value;
                if (_entry is not null) _entry.Changed += Entry_Changed;
                Cursor = _entry is null ? null : Cursors.Arrow;
                InvalidateVisual();
            }
        }

        private void Entry_Changed(object? sender, EventArgs e) => InvalidateVisual();

        /// <summary>The note that sounds now, while the figure is played.</summary>
        public int? Playing
        {
            get => _playing;
            set { _playing = value; InvalidateVisual(); }
        }

        // ── Where things stand ───────────────────────────────────────────────────

        // The staff stands in the middle of the control's height; places run in half spaces from its bottom line upward.
        private double BottomLine => ActualHeight / 2 + 2 * Space;

        internal double YOf(int place) => BottomLine - place * Space / 2;

        internal int PlaceAt(double y) => (int)Math.Round((BottomLine - y) / (Space / 2), MidpointRounding.AwayFromZero);

        private double FirstNoteX => ShowsClef ? 5.2 * Space : 1.6 * Space;

        private static double RoomAfter(int semiquavers) => semiquavers switch { 1 => 2.5, 2 or 3 => 3.1, 4 or 6 => 3.6, _ => 4.2 };

        /// <summary>The middle of each notehead, left to right; drawn closer together where the staff is too short for them.</summary>
        internal double[] CentersOf(IReadOnlyList<FigureEntry.Note> notes)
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

        /// <summary>The note whose head lies under a point; null over an empty place of the staff.</summary>
        internal int? NoteAt(Point point)
        {
            var centers = CentersOf(Notes);
            int? nearest = null;
            double least = double.MaxValue;
            for (int i = 0; i < centers.Length; i++)
            {
                double across = Math.Abs(point.X - centers[i]), up = Math.Abs(point.Y - YOf(Notes[i].Place));
                if (across > 0.9 * Space || up > 0.75 * Space || across + up >= least) continue;
                nearest = i;
                least = across + up;
            }
            return nearest;
        }

        // ── The mouse ────────────────────────────────────────────────────────────

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (_entry is null) return;
            e.Handled = true;
            Press(e.GetPosition(this));
            if (_pressed is not null) CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_entry is not null) MoveTo(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (_entry is null) return;
            Release();
            if (IsMouseCaptured) ReleaseMouseCapture();
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            if (_pressed is null) return;
            _pressed = null;
            _entry?.EndMove();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            if (_pointer is null) return;
            _pointer = null;
            InvalidateVisual();
        }

        /// <summary>The left button pressed at a point: on a note, it is highlighted and may be dragged; elsewhere a note is written there, and it
        /// may be dragged until the button is released.</summary>
        internal void Press(Point point)
        {
            if (_entry is null) return;
            _moved = false;
            if (NoteAt(point) is { } note)
            {
                _pressedWasHighlighted = _entry.Highlighted == note;
                _pressed = note;
                _entry.Highlight(note);
                return;
            }
            int place = PlaceAt(point.Y);
            if (place is < FigureEntry.LowestPlace or > FigureEntry.HighestPlace) return;
            int at = CentersOf(Notes).Count(c => c < point.X);
            if (!_entry.Write(at, place)) return;
            _pressed = at;
            _pressedWasHighlighted = false;
            _moved = true;   // its release highlights nothing and takes no highlight away
        }

        internal void MoveTo(Point point)
        {
            _pointer = point;
            if (_pressed is { } note && _entry is not null)
            {
                int place = PlaceAt(point.Y);
                if (place != _entry.Notes[note].Place) _moved = true;
                _entry.MoveTo(note, place);
            }
            InvalidateVisual();
        }

        /// <summary>The button released: a highlighted note that was clicked again, and not moved, is highlighted no longer.</summary>
        internal void Release()
        {
            if (_pressed is null) return;
            _pressed = null;
            _entry?.EndMove();
            if (!_moved && _pressedWasHighlighted) _entry?.Highlight(null);
        }

        // ── The drawing ──────────────────────────────────────────────────────────

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, ActualWidth, ActualHeight));
            if (ActualWidth < 4 * Space || ActualHeight < 5 * Space) return;
            double pixels = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            RowStaffGlyphs.DrawStaffLines(dc, 0.5 * Space, ActualWidth - 0.5 * Space, BottomLine, Space);
            if (ShowsClef) RowStaffGlyphs.DrawGlyph(dc, Clef, 1.0 * Space, YOf(2), Space, pixels);
            var notes = Notes;
            double headWidth = RowStaffGlyphs.MeasureGlyphWidth(HeadBlack, Space);
            if (_entry is not null && _pressed is null && _pointer is { } pointer && NoteAt(pointer) is null
                && PlaceAt(pointer.Y) is >= FigureEntry.LowestPlace and <= FigureEntry.HighestPlace and var place && notes.Count < FigureEntry.MostNotesOnTheStaff)
            {
                LedgerLines(dc, pointer.X, place, headWidth);
                RowStaffGlyphs.DrawGlyph(dc, _entry.NextLength >= 8 ? HeadHalf : HeadBlack, pointer.X - headWidth / 2, YOf(place), Space, pixels, PointerNote);
            }
            if (notes.Count == 0) return;

            var centers = CentersOf(notes);
            Brush Color(int i) => i == _playing ? RowStaffGlyphs.HighlightBrush : i == _entry?.Highlighted ? HighlightedNote : RowStaffGlyphs.GlyphBrush;
            for (int i = 0; i < notes.Count; i++)
            {
                LedgerLines(dc, centers[i], notes[i].Place, headWidth);
                bool last = i == notes.Count - 1;
                RowStaffGlyphs.DrawGlyph(dc, !last && notes[i].Semiquavers >= 8 ? HeadHalf : HeadBlack, centers[i] - headWidth / 2, YOf(notes[i].Place), Space, pixels, Color(i));
                if (!last && notes[i].Semiquavers % 3 == 0)
                    RowStaffGlyphs.DrawGlyph(dc, Dot, centers[i] + headWidth / 2 + 0.35 * Space, YOf(notes[i].Place % 2 == 0 ? notes[i].Place + 1 : notes[i].Place), Space, pixels, Color(i));
            }
            foreach (var group in BeamedGroups(notes)) Stems(dc, notes, group, centers, headWidth, pixels, Color);
        }

        /// <summary>The notes before the last in groups that stand under one beam: quavers and shorter ones within one crotchet; any other note alone.</summary>
        internal static List<List<int>> BeamedGroups(IReadOnlyList<FigureEntry.Note> notes)
        {
            var groups = new List<List<int>>();
            int at = FigureEntry.OffsetOf(notes), crotchet = -1;
            for (int i = 0; i < notes.Count - 1; at += notes[i].Semiquavers, i++)
            {
                bool beamed = notes[i].Semiquavers < 4;
                if (beamed && crotchet == at / 4) groups[^1].Add(i);
                else groups.Add(new List<int> { i });
                crotchet = beamed ? at / 4 : -1;
            }
            return groups;
        }

        private void Stems(DrawingContext dc, IReadOnlyList<FigureEntry.Note> notes, List<int> group, double[] centers, double headWidth, double pixels, Func<int, Brush> color)
        {
            bool up = group.Average(i => notes[i].Place) < FigureEntry.MiddlePlace;
            double away = up ? -1 : 1;   // the direction, on screen, from a head to its stem's end
            double StemX(int i) => up ? centers[i] + headWidth / 2 - 0.05 * Space : centers[i] - headWidth / 2 + 0.05 * Space;
            static Pen Line(Brush brush, double width) { var pen = new Pen(brush, width); pen.Freeze(); return pen; }
            double stemWidth = Math.Max(1, 0.12 * Space);
            if (group.Count == 1)
            {
                int i = group[0];
                double end = YOf(notes[i].Place) + away * 3.5 * Space;
                dc.DrawLine(Line(color(i), stemWidth), new Point(StemX(i), YOf(notes[i].Place)), new Point(StemX(i), end));
                if (notes[i].Semiquavers < 4)
                    RowStaffGlyphs.DrawGlyph(dc, notes[i].Semiquavers == 1 ? (up ? SemiquaverUp : SemiquaverDown) : up ? QuaverUp : QuaverDown, StemX(i) - stemWidth / 2, end, Space, pixels, color(i));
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
                dc.DrawLine(Line(color(i), stemWidth), new Point(StemX(i), YOf(notes[i].Place)), new Point(StemX(i), BeamAt(StemX(i), start)));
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

        private void LedgerLines(DrawingContext dc, double center, int place, double headWidth)
        {
            void Line(int at) => dc.DrawLine(RowStaffGlyphs.StaffLinePen, new Point(center - headWidth * 0.85, YOf(at)), new Point(center + headWidth * 0.85, YOf(at)));
            for (int at = -2; at >= place; at -= 2) Line(at);
            for (int at = 10; at <= place; at += 2) Line(at);
        }
    }
}
