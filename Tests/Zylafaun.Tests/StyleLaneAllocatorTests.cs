using System.Linq;
using Xunit;
using Zylafaun.Views.Controls.StyleTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The style timeline's lane stack (ISS-100 idiom drawer): pure greedy
/// interval coloring — a span entering the history takes the lowest unused
/// lane, [Start, End) so back-to-back spans share one, deterministic so lanes
/// never shuffle between runs or while scrubbing.
/// </summary>
public class StyleLaneAllocatorTests
{
    private static StyleSpan Span(int start, int end, string label = "s", string lane = "t") =>
        new(start, end, label, lane, ProvenanceClass.Modern);

    [Fact]
    public void Overlapping_spans_get_distinct_lanes()
    {
        var allocation = StyleLaneAllocator.Allocate(new[]
        {
            Span(100, 200, "a"),
            Span(150, 250, "b"),
            Span(180, 220, "c"),
        });

        Assert.Equal(3, allocation.LaneCount);
        Assert.Equal(3, allocation.Placements.Select(p => p.Lane).Distinct().Count());
    }

    [Fact]
    public void BackToBack_spans_share_a_lane()
    {
        // [100,200) then [200,300): no overlap under the half-open convention.
        var allocation = StyleLaneAllocator.Allocate(new[]
        {
            Span(100, 200, "a"),
            Span(200, 300, "b"),
        });

        Assert.Equal(1, allocation.LaneCount);
        Assert.All(allocation.Placements, p => Assert.Equal(0, p.Lane));
    }

    [Fact]
    public void Freed_lane_is_reused_lowest_first()
    {
        var allocation = StyleLaneAllocator.Allocate(new[]
        {
            Span(100, 300, "long"),
            Span(100, 150, "short"),
            Span(200, 250, "after-short"), // short's lane has freed; long's has not
        });

        var byLabel = allocation.Placements.ToDictionary(p => p.Span.Label, p => p.Lane);
        Assert.Equal(2, allocation.LaneCount);
        Assert.Equal(byLabel["short"], byLabel["after-short"]);
        Assert.NotEqual(byLabel["long"], byLabel["after-short"]);
    }

    [Fact]
    public void Allocation_is_deterministic_regardless_of_input_order()
    {
        var spans = new[]
        {
            Span(1450, 1560, "umbrella"),
            Span(1450, 1485, "gen1"),
            Span(1480, 1521, "gen2"),
            Span(1520, 1560, "gen3"),
        };

        var forward = StyleLaneAllocator.Allocate(spans);
        var reversed = StyleLaneAllocator.Allocate(spans.Reverse().ToArray());

        Assert.Equal(
            forward.Placements.Select(p => (p.Span.Label, p.Lane)),
            reversed.Placements.Select(p => (p.Span.Label, p.Lane)));
    }

    [Fact]
    public void Catalog_has_no_same_lane_overlap()
    {
        var allocation = StyleLaneAllocator.Allocate(DiatonicModalityStyleCatalog.All);

        var byLane = allocation.Placements.GroupBy(p => p.Lane);
        foreach (var lane in byLane)
        {
            var ordered = lane.OrderBy(p => p.Span.StartYear).ToList();
            for (int i = 1; i < ordered.Count; i++)
            {
                Assert.True(ordered[i].Span.StartYear >= ordered[i - 1].Span.EndYear,
                    $"Lane {lane.Key}: '{ordered[i - 1].Span.Label}' overlaps '{ordered[i].Span.Label}'.");
            }
        }
    }

    [Fact]
    public void Catalog_spans_are_well_formed()
    {
        Assert.NotEmpty(DiatonicModalityStyleCatalog.All);
        Assert.All(DiatonicModalityStyleCatalog.All, s =>
        {
            Assert.True(s.StartYear < s.EndYear, $"'{s.Label}' has a hollow span.");
            Assert.InRange(s.StartYear, 700, 1750);
            Assert.InRange(s.EndYear, 700, 1750);
            Assert.False(string.IsNullOrWhiteSpace(s.Label));
        });
    }

    [Fact]
    public void Reticle_year_finds_concurrent_styles()
    {
        // 1560 sits inside Classical vocal polyphony + the three late national
        // schools at once — the one-to-many mapping the lane stack exists for.
        var at1560 = DiatonicModalityStyleCatalog.All.Where(s => s.Contains(1560)).ToList();
        Assert.True(at1560.Count >= 3,
            $"Expected concurrent styles at 1560, found: {string.Join(", ", at1560.Select(s => s.Label))}");
    }
}
