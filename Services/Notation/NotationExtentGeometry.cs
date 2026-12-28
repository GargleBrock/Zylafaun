using System;
using System.Collections.Generic;
using System.Windows;
using AtBarBounds = AlphaTab.Rendering.Utils.BarBounds;
using AtBoundsLookup = AlphaTab.Rendering.Utils.BoundsLookup;
using AtMasterBarBounds = AlphaTab.Rendering.Utils.MasterBarBounds;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// D515 fifth amendment (2026-12-27): the boxes a stretch of time takes on the engraved
    /// score, one on each line it reaches, over every staff of the line or over one staff. In
    /// page pixels. Kept free of any window so it is testable without UI (D78).
    /// </summary>
    public static class NotationExtentGeometry
    {
        /// <summary>The clear space left of the first thing drawn at a stretch's edge, in pixels.</summary>
        private const double GapBeforeNote = 3;

        /// <summary>The space round one staff's lines and notes, in pixels.</summary>
        private const double GapRoundStaff = 5;

        /// <summary>
        /// The boxes of the stretch [<paramref name="start"/>, <paramref name="end"/>] (chronons
        /// from the first rendered bar) on <paramref name="lanes"/>' lines. With
        /// <paramref name="staff"/> (an index in the score's order) each box is as high as that
        /// staff and its notes in the stretch; without it, as high as the line. An edge standing on
        /// a bar line stands there; one inside a bar, just left of what is drawn at that time, its
        /// accidental included.
        /// </summary>
        public static List<Rect> Boxes(AtBoundsLookup? bounds, NotationBuildMap? map, IReadOnlyList<SpanLane> lanes,
            double start, double end, int? staff)
        {
            var boxes = new List<Rect>();
            if (bounds == null || map == null) return boxes;
            foreach (var (index, from, to) in NotationSpanLanes.Parts(lanes, start, end))
            {
                var lane = lanes[index];
                double left = EdgeX(lane, bounds, map, from, staff);
                double right = EdgeX(lane, bounds, map, to, staff);
                if (right <= left) continue;
                if (HeightOf(lane, bounds, map, from, to, staff) is not { } height) continue;
                boxes.Add(new Rect(left, height.Top, right - left, Math.Max(0, height.Bottom - height.Top)));
            }
            return boxes;
        }

        private static double EdgeX(SpanLane lane, AtBoundsLookup bounds, NotationBuildMap map, double chronon, int? staff)
        {
            double x = NotationSpanLanes.XOf(lane, bounds, map, chronon);
            if (chronon <= lane.StartChronon || chronon >= lane.EndChronon
                || !map.TryLocateChronon(chronon, out int bar, out double tick, out _) || tick <= 0.0
                || bounds.FindMasterBarByIndex(bar) is not { } masterBar)
                return x;
            // Inside a bar the time's place is a notehead's left edge; its accidental stands before it.
            foreach (var staffBar in StavesOf(masterBar, staff))
                foreach (var beat in staffBar.Beats)
                    if (beat?.Beat != null && Math.Abs(beat.Beat.PlaybackStart - tick) < 1.0 && beat.VisualBounds.X > 0)
                        x = Math.Min(x, beat.VisualBounds.X);
            return Math.Clamp(x - GapBeforeNote, Math.Max(lane.Left, masterBar.VisualBounds.X), lane.Right);
        }

        private static (double Top, double Bottom)? HeightOf(SpanLane lane, AtBoundsLookup bounds, NotationBuildMap map,
            double from, double to, int? staff)
        {
            if (staff == null)
            {
                if (bounds.FindMasterBarByIndex(lane.FirstBar)?.StaffSystemBounds is not { } system) return null;
                return (lane.Bottom, system.VisualBounds.Y + system.VisualBounds.H);
            }
            double top = double.MaxValue, bottom = double.MinValue;
            for (int bar = lane.FirstBar; bar <= lane.LastBar; bar++)
            {
                if (bounds.FindMasterBarByIndex(bar) is not { } masterBar) continue;
                foreach (var staffBar in StavesOf(masterBar, staff))
                {
                    var lines = staffBar.VisualBounds;
                    top = Math.Min(top, lines.Y);
                    bottom = Math.Max(bottom, lines.Y + lines.H);
                    foreach (var beat in staffBar.Beats)
                    {
                        if (beat?.Beat == null || beat.Notes == null) continue;
                        if (!map.TryChrononAt(bar, beat.Beat.PlaybackStart, out double at) || at < from - 0.5 || at >= to - 0.5) continue;
                        foreach (var note in beat.Notes)
                        {
                            top = Math.Min(top, note.NoteHeadBounds.Y);
                            bottom = Math.Max(bottom, note.NoteHeadBounds.Y + note.NoteHeadBounds.H);
                        }
                    }
                }
            }
            return bottom < top ? null : (top - GapRoundStaff, bottom + GapRoundStaff);
        }

        private static IEnumerable<AtBarBounds> StavesOf(AtMasterBarBounds masterBar, int? staff)
        {
            if (masterBar.Bars == null) yield break;
            foreach (var staffBar in masterBar.Bars)
                if (staffBar?.Bar != null && staffBar.Beats != null
                    && (staff == null || (int)staffBar.Bar.Staff.Track.Index == staff))
                    yield return staffBar;
        }
    }
}
