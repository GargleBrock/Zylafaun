using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Views.Controls.StyleTimeline;

/// <summary>
/// Pure, deterministic lane assignment for the style timeline's lane stack
/// (user model, 2026-07-07: "when a period comes up, it is given an unused
/// lane"). Greedy interval coloring: spans are processed in start order and
/// each takes the lowest-numbered lane that is free at its start year, using
/// [Start, End) so back-to-back spans may share a lane. Because assignment is
/// global over the whole catalog, a span keeps the same lane no matter where
/// the view is scrolled — lanes never shuffle during a scrub.
/// </summary>
public static class StyleLaneAllocator
{
    public sealed record Placement(StyleSpan Span, int Lane);

    public sealed record Allocation(IReadOnlyList<Placement> Placements, int LaneCount);

    public static Allocation Allocate(IEnumerable<StyleSpan> spans)
    {
        if (spans == null) throw new ArgumentNullException(nameof(spans));

        // Deterministic processing order: start year, then end year (shorter
        // first), then label — so equal inputs always yield equal lanes.
        var ordered = spans
            .OrderBy(s => s.StartYear)
            .ThenBy(s => s.EndYear)
            .ThenBy(s => s.Label, StringComparer.Ordinal)
            .ToList();

        var placements = new List<Placement>(ordered.Count);
        var laneFreeAt = new List<int>(); // year at which each lane becomes free

        foreach (var span in ordered)
        {
            int lane = -1;
            for (int i = 0; i < laneFreeAt.Count; i++)
            {
                if (laneFreeAt[i] <= span.StartYear) { lane = i; break; }
            }
            if (lane < 0)
            {
                lane = laneFreeAt.Count;
                laneFreeAt.Add(0);
            }
            laneFreeAt[lane] = span.EndYear;
            placements.Add(new Placement(span, lane));
        }

        return new Allocation(placements, laneFreeAt.Count);
    }
}
