using System;
using System.Collections.Generic;
using AtBoundsLookup = AlphaTab.Rendering.Utils.BoundsLookup;

namespace Zylafaun.Services.Notation
{
    /// <summary>Where the playback cursor stands on an engraved layout: the shaded bar's
    /// rectangle and the X of the moving line, in page pixels (the engine host's own
    /// coordinate space).</summary>
    public readonly struct CursorPlacement
    {
        public CursorPlacement(int barIndex, double barX, double barY, double barW, double barH, double lineX)
        {
            BarIndex = barIndex; BarX = barX; BarY = barY; BarW = barW; BarH = barH; LineX = lineX;
        }
        public int BarIndex { get; }
        public double BarX { get; }
        public double BarY { get; }
        public double BarW { get; }
        public double BarH { get; }
        public double LineX { get; }
    }

    /// <summary>
    /// The playback cursor's arithmetic over the engine's bounds tables, for the engine host
    /// (D395): the stock control's cursor machinery went with the stock control, so the
    /// Notation tab places its own shade and line. A position in chronons (from the first
    /// rendered measure) is taken to its bar through the build map's bar anchors
    /// (<see cref="NotationBuildMap.TryLocateChronon"/>), then to an X inside the bar by
    /// interpolating between the onsets of the bar's beats — read from every staff of the
    /// bar, so the line moves beat by beat whichever voice carries the subdivision — and
    /// from the last beat to the bar's right edge. Kept free of any window so it is
    /// testable without UI (D78).
    /// </summary>
    public static class NotationCursorGeometry
    {
        /// <summary>
        /// The cursor placement for a chronon position, or false when the layout has no
        /// bounds for its bar yet (not laid out, or the bar is off the rendered page).
        /// </summary>
        public static bool TryPlace(AtBoundsLookup? bounds, NotationBuildMap? map, double chrononsFromRenderStart,
            out CursorPlacement placement)
        {
            placement = default;
            if (bounds == null || map == null) return false;
            if (!map.TryLocateChronon(chrononsFromRenderStart, out int barIndex, out double tick, out double barTicks))
                return false;

            var mb = bounds.FindMasterBarByIndex(barIndex);
            if (mb == null) return false;
            var vb = mb.VisualBounds;

            double lineX = LineXAt(BeatOnsets(mb), tick, barTicks, vb.X, vb.X + vb.W);
            placement = new CursorPlacement(barIndex, vb.X, vb.Y, vb.W, vb.H, lineX);
            return true;
        }

        /// <summary>
        /// D419 third amendment (his order 2026-11-25: the cursor is moved from the
        /// Notation by its grab): the chronon position (from the first rendered measure)
        /// a point of the engraving stands for, in page pixels. The system is the one whose
        /// height holds the point's Y, else the nearest; the bar is the one of that system
        /// whose width holds its X, else the system's first or last; the tick inside the bar
        /// inverts <see cref="LineXAt"/>, so a point on a line placed by <see cref="TryPlace"/>
        /// gives back that line's position. False when there are no bounds or no bars.
        /// </summary>
        public static bool TryLocatePoint(AtBoundsLookup? bounds, NotationBuildMap? map, double x, double y,
            out double chrononsFromRenderStart)
        {
            chrononsFromRenderStart = 0;
            if (bounds?.StaffSystems == null || map == null) return false;

            AlphaTab.Rendering.Utils.StaffSystemBounds? system = null;
            double bestDistance = double.MaxValue;
            foreach (var s in bounds.StaffSystems)
            {
                if (s?.Bars == null || s.Bars.Count == 0) continue;
                var r = s.VisualBounds;
                double distance = y < r.Y ? r.Y - y : y > r.Y + r.H ? y - (r.Y + r.H) : 0.0;
                if (distance < bestDistance) { bestDistance = distance; system = s; }
            }
            if (system == null) return false;

            AlphaTab.Rendering.Utils.MasterBarBounds? bar = null;
            foreach (var mb in system.Bars)
            {
                if (mb == null) continue;
                bar ??= mb;                                         // before the first bar: the first
                if (x >= mb.VisualBounds.X) bar = mb;               // the last bar starting at or left of the point
            }
            if (bar == null) return false;

            var vb = bar.VisualBounds;
            int barIndex = (int)bar.Index;
            double barTicks = map.BarTickLength(barIndex);
            double tick = TickAtX(BeatOnsets(bar), Math.Clamp(x, vb.X, vb.X + vb.W), barTicks, vb.X, vb.X + vb.W);
            return map.TryChrononAt(barIndex, tick, out chrononsFromRenderStart);
        }

        // Beat onsets across all staves of a bar, as (tick within the bar, x), sorted by tick.
        private static List<(double tick, double x)> BeatOnsets(AlphaTab.Rendering.Utils.MasterBarBounds mb)
        {
            var onsets = new List<(double tick, double x)>();
            if (mb.Bars != null)
            {
                foreach (var staffBar in mb.Bars)
                {
                    if (staffBar?.Beats == null) continue;
                    foreach (var bb in staffBar.Beats)
                    {
                        if (bb?.Beat == null) continue;
                        double x = bb.OnNotesX > 0 ? bb.OnNotesX : bb.VisualBounds.X;
                        onsets.Add((bb.Beat.PlaybackStart, x));
                    }
                }
            }
            onsets.Sort((a, b) => a.tick.CompareTo(b.tick));
            return onsets;
        }

        /// <summary>
        /// The inverse of <see cref="LineXAt"/>: the tick within a bar that an X stands
        /// for, from the same onsets and edges — linear between neighbouring onsets, from the
        /// left edge to the first onset, from the last onset to the right edge (the bar's
        /// end). Onsets at the same tick share their smallest X, as there.
        /// </summary>
        public static double TickAtX(IReadOnlyList<(double tick, double x)> onsets, double x, double barTicks, double leftX, double rightX)
        {
            // The anchors of the line's path through the bar: (left edge, 0) when the first
            // onset is later than the bar's start, the onsets, then (right edge, bar's end).
            var anchors = new List<(double tick, double x)>();
            if (onsets != null)
            {
                foreach (var o in onsets)
                {
                    if (anchors.Count > 0 && Math.Abs(anchors[^1].tick - o.tick) < 0.5)
                    {
                        if (o.x < anchors[^1].x) anchors[^1] = (anchors[^1].tick, o.x);
                    }
                    else anchors.Add(o);
                }
            }
            if (anchors.Count == 0 || anchors[0].tick > 0) anchors.Insert(0, (0, leftX));
            anchors.Add((Math.Max(barTicks, anchors[^1].tick), rightX));

            if (x <= anchors[0].x) return anchors[0].tick;
            for (int i = 0; i < anchors.Count - 1; i++)
            {
                var (t0, x0) = anchors[i];
                var (t1, x1) = anchors[i + 1];
                if (x < x1 || i == anchors.Count - 2)
                {
                    double frac = x1 - x0 <= 0 ? 0.0 : Math.Clamp((x - x0) / (x1 - x0), 0.0, 1.0);
                    return t0 + (t1 - t0) * frac;
                }
            }
            return anchors[^1].tick;
        }

        /// <summary>
        /// X for a tick within a bar given the bar's beat onsets (sorted by tick) and its
        /// left and right edges: linear between the onset at or before the tick and the
        /// next onset, or the right edge after the last onset; the left edge before the
        /// first. Onsets at the same tick (a chord across staves) share one X — the
        /// smallest, so the line never jumps right then left.
        /// </summary>
        public static double LineXAt(IReadOnlyList<(double tick, double x)> onsets, double tick, double barTicks, double leftX, double rightX)
        {
            if (onsets == null || onsets.Count == 0)
            {
                if (barTicks <= 0) return leftX;
                return leftX + (rightX - leftX) * Math.Clamp(tick / barTicks, 0.0, 1.0);
            }
            // Collapse equal ticks to their smallest x.
            var distinct = new List<(double tick, double x)>();
            foreach (var o in onsets)
            {
                if (distinct.Count > 0 && Math.Abs(distinct[^1].tick - o.tick) < 0.5)
                {
                    if (o.x < distinct[^1].x) distinct[^1] = (distinct[^1].tick, o.x);
                }
                else distinct.Add(o);
            }
            if (tick < distinct[0].tick)
            {
                double span0 = distinct[0].tick;
                return span0 <= 0 ? distinct[0].x : leftX + (distinct[0].x - leftX) * Math.Clamp(tick / span0, 0.0, 1.0);
            }
            for (int i = 0; i < distinct.Count; i++)
            {
                bool last = i == distinct.Count - 1;
                double nextTick = last ? barTicks : distinct[i + 1].tick;
                double nextX = last ? rightX : distinct[i + 1].x;
                if (tick < nextTick || last)
                {
                    double span = nextTick - distinct[i].tick;
                    double frac = span <= 0 ? 0.0 : Math.Clamp((tick - distinct[i].tick) / span, 0.0, 1.0);
                    return distinct[i].x + (nextX - distinct[i].x) * frac;
                }
            }
            return rightX;
        }
    }
}
