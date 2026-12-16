using System;
using System.Collections.Generic;
using AtBoundsLookup = AlphaTab.Rendering.Utils.BoundsLookup;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// One line of the engraved score's span lane (D566): the band above the line where the
    /// edit span is marked and shown, as in the piano roll's cursor lane. In page pixels (the
    /// engine host's coordinates). Its bottom edge is the line's top, where the cursor line
    /// begins, so the cursor's grab rides in the lane's lower half as the roll's grip does.
    /// </summary>
    public readonly struct SpanLane
    {
        public SpanLane(int firstBar, int lastBar, double left, double right, double top, double bottom,
            double startChronon, double endChronon, IReadOnlyList<double> barLineXs)
        {
            FirstBar = firstBar;
            LastBar = lastBar;
            Left = left;
            Right = right;
            Top = top;
            Bottom = bottom;
            StartChronon = startChronon;
            EndChronon = endChronon;
            BarLineXs = barLineXs;
        }

        /// <summary>The first and last bar of the line (bar indexes of the rendered score).</summary>
        public int FirstBar { get; }
        public int LastBar { get; }
        public double Left { get; }
        public double Right { get; }
        public double Top { get; }
        public double Bottom { get; }
        /// <summary>Where the line's time begins and ends, in chronons from the first rendered bar.</summary>
        public double StartChronon { get; }
        public double EndChronon { get; }
        /// <summary>The x of each bar line inside the lane (the bars after the line's first).</summary>
        public IReadOnlyList<double> BarLineXs { get; }

        public bool Holds(double x, double y) => x >= Left && x <= Right && y >= Top && y <= Bottom;

        /// <summary>
        /// D566 fourth amendment: the top of the measure lane standing on this lane, where the
        /// line's bar numbers are; its bottom edge is this lane's top edge.
        /// </summary>
        public double MeasureLaneTop => Top - NotationSpanLanes.MeasureLaneHeight;

        /// <summary>True when the point is in the measure lane standing on this lane.</summary>
        public bool MeasureLaneHolds(double x, double y) => x >= Left && x <= Right && y >= MeasureLaneTop && y < Top;
    }

    /// <summary>
    /// The Notation's span lane (D566, his words 2026-12-04: "To place spans in the score,
    /// we'll need a demarcated lane similar to the one for the piano roll."): one lane above
    /// every line of the score, the width of the line's bars, <see cref="Height"/> high. A time
    /// is placed in a lane as the cursor line is (<see cref="NotationCursorGeometry"/>), except
    /// that the start of a bar stands on the bar line and the end of the line on its right
    /// edge, where the span's ends read as "from this bar" and "to the end of that one". Kept
    /// free of any window so it is testable without UI (D78).
    /// </summary>
    public static class NotationSpanLanes
    {
        /// <summary>The lane's height, the piano roll's cursor lane's (16).</summary>
        public const double Height = 16;

        /// <summary>
        /// D566 fourth amendment (his order 2026-12-15: "the measure lane needs an outline"): the
        /// height of the measure lane that stands on every span lane and holds the line's bar
        /// numbers (D566 second amendment: above the span lane, not in it), the piano roll's
        /// measure-number lane's (16). Outlined in the span lane's edge; the two lanes share the
        /// line between them.
        /// </summary>
        public const double MeasureLaneHeight = 16;

        /// <summary>
        /// The room above every line the engraving must leave for the span lane, the measure lane
        /// on it and a little clear space over them, in screen pixels at any Size: the span lane
        /// (16), the measure lane (16) and 6 clear above it. Added to alphaTab's padding above a
        /// line (which is scaled by Size, so the settings divide this by the scale).
        /// </summary>
        public const double RoomAboveLine = Height + MeasureLaneHeight + 6;

        /// <summary>
        /// D566 fifth amendment: every bar number stands this many pixels right of its bar line,
        /// which runs up through the measure lane, as the piano roll's numbers stand beside
        /// theirs; a line's first number this far inside the measure lane's left edge.
        /// </summary>
        public const double NumberGapRightOfLine = 3;

        /// <summary>
        /// D566 fifth amendment (his order 2026-12-15: "Darken the background just enough so it
        /// looks different from the background around the measure number lane"): how many levels
        /// (of 255) the measure lane's ground is darker than the page's ground round it.
        /// </summary>
        public const int MeasureLaneShade = 18;

        /// <summary>
        /// The measure lane's ground for one channel of the page's ground: MeasureLaneShade
        /// levels darker; on a ground too dark for that to show (the black ground), as many
        /// levels lighter.
        /// </summary>
        public static byte MeasureLaneShadeOf(byte ground)
            => (byte)(ground >= 3 * MeasureLaneShade ? ground - MeasureLaneShade : ground + MeasureLaneShade);

        /// <summary>
        /// The bar lines' gray in the measure lane, for one channel of the page's ground: 100
        /// levels darker than the lane's ground (lighter on a dark one), so they show on any
        /// ground the Gray slider gives; on the white page the span lane's own gray (#888888 there,
        /// 137 here).
        /// </summary>
        public static byte MeasureLaneBarLineOf(byte ground)
        {
            int lane = MeasureLaneShadeOf(ground);
            return (byte)(lane >= 128 ? lane - 100 : lane + 100);
        }

        /// <summary>
        /// D566 first amendment (his order 2026-12-05: "The margin between the cursor lane and the
        /// staff immediately below it should depend on the position of the highest element
        /// displayed above the top staff line, such as a high note"): the clear space, in screen
        /// pixels at any Size, between the lane's bottom edge and the highest thing drawn above
        /// the line's top staff — or the staff's top line itself when nothing stands above it.
        /// </summary>
        public const double GapBelowLane = 4;

        /// <summary>The bar numbers' size over the lane (D566 first and second amendments), in pixels.</summary>
        public const double NumberFontSize = 10;

        /// <summary>
        /// The lanes of a layout, top to bottom: one for every line holding at least one of the
        /// first <paramref name="realBarCount"/> bars (a page's courtesy bar, D400, is not a
        /// measure and gets no lane of its own). Empty when there are no bounds.
        /// </summary>
        public static List<SpanLane> Of(AtBoundsLookup? bounds, NotationBuildMap? map, int realBarCount)
        {
            var lanes = new List<SpanLane>();
            if (bounds?.StaffSystems == null || map == null) return lanes;
            foreach (var system in bounds.StaffSystems)
            {
                if (system?.Bars == null || system.Bars.Count == 0) continue;
                AlphaTab.Rendering.Utils.MasterBarBounds? first = null, last = null;
                var barLines = new List<double>();
                foreach (var mb in system.Bars)
                {
                    if (mb == null || (int)mb.Index >= realBarCount || (int)mb.Index >= map.BarCount) continue;
                    if (first == null) first = mb;
                    else barLines.Add(mb.VisualBounds.X);
                    last = mb;
                }
                if (first == null || last == null) continue;
                if (!map.TryChrononAt((int)first.Index, 0, out double start)) continue;
                if (!map.TryChrononAt((int)last.Index, map.BarTickLength((int)last.Index), out double end)) continue;
                double bottom = system.VisualBounds.Y;
                lanes.Add(new SpanLane((int)first.Index, (int)last.Index,
                    first.VisualBounds.X, last.VisualBounds.X + last.VisualBounds.W,
                    bottom - Height, bottom, start, end, barLines));
            }
            lanes.Sort((a, b) => a.Top.CompareTo(b.Top));
            return lanes;
        }

        /// <summary>The index of the lane holding the point, or -1.</summary>
        public static int LaneAt(IReadOnlyList<SpanLane> lanes, double x, double y)
        {
            for (int i = 0; i < lanes.Count; i++)
                if (lanes[i].Holds(x, y)) return i;
            return -1;
        }

        /// <summary>The index of the lane whose measure lane holds the point, or -1 (D566 fourth amendment).</summary>
        public static int MeasureLaneAt(IReadOnlyList<SpanLane> lanes, double x, double y)
        {
            for (int i = 0; i < lanes.Count; i++)
                if (lanes[i].MeasureLaneHolds(x, y)) return i;
            return -1;
        }

        /// <summary>
        /// The parts of the span [<paramref name="start"/>, <paramref name="end"/>] (chronons
        /// from the first rendered bar) that fall on each lane: the lane's index and the part's
        /// own start and end, clipped to the lane's time. A lane the span does not reach has no
        /// part; nor does a span of no length.
        /// </summary>
        public static List<(int Lane, double Start, double End)> Parts(IReadOnlyList<SpanLane> lanes, double start, double end)
        {
            var parts = new List<(int, double, double)>();
            if (end <= start) return parts;
            for (int i = 0; i < lanes.Count; i++)
            {
                var lane = lanes[i];
                double s = Math.Max(start, lane.StartChronon), e = Math.Min(end, lane.EndChronon);
                if (e > s) parts.Add((i, s, e));
            }
            return parts;
        }

        /// <summary>
        /// The index of the lane where a single time (one end of a span) is drawn: the lane
        /// whose time holds it; at a line's end, the line it ends rather than the next, so the
        /// end of a span reaching a line's last bar line stands at that line's right edge. -1
        /// when no lane holds it.
        /// </summary>
        public static int LaneOfEnd(IReadOnlyList<SpanLane> lanes, double chronon, bool isEndOfSpan)
        {
            for (int i = 0; i < lanes.Count; i++)
            {
                var lane = lanes[i];
                bool inside = isEndOfSpan
                    ? chronon > lane.StartChronon && chronon <= lane.EndChronon
                    : chronon >= lane.StartChronon && chronon < lane.EndChronon;
                if (inside) return i;
            }
            // A start at the very end of the score: the last lane's right edge.
            if (lanes.Count > 0 && Math.Abs(chronon - lanes[^1].EndChronon) < 0.5) return lanes.Count - 1;
            if (lanes.Count > 0 && isEndOfSpan && Math.Abs(chronon - lanes[0].StartChronon) < 0.5) return 0;
            return -1;
        }

        /// <summary>
        /// The x of a time in a lane: the lane's left edge at or before its start, its right
        /// edge at or after its end, a bar line where a bar begins, and otherwise the cursor
        /// line's place for that time.
        /// </summary>
        public static double XOf(SpanLane lane, AtBoundsLookup? bounds, NotationBuildMap? map, double chronon)
        {
            if (chronon <= lane.StartChronon) return lane.Left;
            if (chronon >= lane.EndChronon) return lane.Right;
            if (map == null || !map.TryLocateChronon(chronon, out int bar, out double tick, out _)) return lane.Left;
            if (bar < lane.FirstBar) return lane.Left;
            if (bar > lane.LastBar) return lane.Right;
            if (tick <= 0.0)
            {
                int i = bar - lane.FirstBar - 1;
                return i < 0 ? lane.Left : i < lane.BarLineXs.Count ? lane.BarLineXs[i] : lane.Right;
            }
            if (!NotationCursorGeometry.TryPlace(bounds, map, chronon, out var place)) return lane.Left;
            return Math.Clamp(place.LineX, lane.Left, lane.Right);
        }

        /// <summary>
        /// The time a point of a lane stands for (chronons from the first rendered bar), read
        /// back as the cursor's grab reads it (<see cref="NotationCursorGeometry.TryLocatePoint"/>)
        /// on the lane's own line. Left of the line's first bar: the line's start; right of its
        /// last: the line's end. False when there are no bounds.
        /// </summary>
        public static bool TryChrononAt(SpanLane lane, AtBoundsLookup? bounds, NotationBuildMap? map, double x,
            out double chronon)
        {
            chronon = lane.StartChronon;
            if (bounds == null || map == null) return false;
            if (x <= lane.Left) return true;
            if (x >= lane.Right) { chronon = lane.EndChronon; return true; }
            // One pixel inside the line's top: the line under the lane.
            if (!NotationCursorGeometry.TryLocatePoint(bounds, map, x, lane.Bottom + 1, out chronon)) return false;
            chronon = Math.Clamp(chronon, lane.StartChronon, lane.EndChronon);
            return true;
        }
    }
}
