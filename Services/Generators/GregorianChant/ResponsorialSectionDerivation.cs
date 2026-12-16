using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Derives responsorial-section tags (<see cref="ZyResponsorialSection"/> span pairs) from the deep
/// structure and places them in the composition's annotation channel (ruling A22, 2026-07-19).
///
/// <para>Source: the chant-unit sheaves projected under <see cref="Composition.RootSheaf"/> by
/// <see cref="ChantDeepStructureProjector"/> (each carries its <see cref="ChantUnitNode"/> as
/// <see cref="DeepStructureNode.SourceNode"/>). Each unit whose <see cref="ChantLevelKind"/>
/// participates in the traditional solo-choir/regular-choir alternation gets one span: an Open tag at
/// its start chronon and a Close tag at its end chronon, both carrying the unit's
/// <see cref="PerformingGroup"/>. Tags are emitted only when the unit sequence contains BOTH groups —
/// with one group there is no back-and-forth to mark.</para>
///
/// <para>Derived tags are regenerated on every projection and never persisted; hand-placed
/// (<see cref="ChronOrigin.Authored"/>) tags are left untouched, matching the derived-root-line rule.</para>
/// </summary>
public static class ResponsorialSectionDerivation
{
    private static int _lastLoggedCount = -1;

    /// <summary>
    /// The traditional alternation table (user's ruling, 2026-07-19). Which side of the responsorial
    /// back-and-forth a chant kind's units belong to: the regular (full) choir sings the
    /// respond/refrain kinds, the solo choir sings the verse kinds, and kinds with no
    /// solo-choir/regular-choir alternation have no side (null → no tags). Tract has no side (its
    /// verses run straight through with no refrain); the Ordinary kinds and Litany alternate WITHIN
    /// one unit, below the unit granularity this derivation reads, so they have no side here.
    /// </summary>
    public static PerformingGroup? SideOf(ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Antiphon => PerformingGroup.Choir,
        ChantLevelKind.Responsory => PerformingGroup.Choir,
        ChantLevelKind.Gradual => PerformingGroup.Choir,
        ChantLevelKind.Alleluia => PerformingGroup.Choir,
        ChantLevelKind.Introit => PerformingGroup.Choir,
        ChantLevelKind.Communion => PerformingGroup.Choir,
        ChantLevelKind.Offertory => PerformingGroup.Choir,
        ChantLevelKind.Sequence => PerformingGroup.Choir,

        ChantLevelKind.PsalmTone => PerformingGroup.SoloistChoir,
        ChantLevelKind.GloriaPatri => PerformingGroup.SoloistChoir,

        _ => null
    };

    /// <summary>
    /// Clears the previous derived responsorial tags and re-derives them from the current deep
    /// structure. Returns the number of sections tagged (0 when the sequence has no back-and-forth).
    /// The annotation channel is created only when there is something to place.
    /// </summary>
    public static int Regenerate(Composition composition)
    {
        ArgumentNullException.ThrowIfNull(composition);

        ClearDerivedTags(composition);

        // Chant-unit sheaves sit directly under the root, so a unit's absolute start is its Offset.
        var unitSheaves = composition.RootSheaf.Children
            .Where(c => c.SourceNode is ChantUnitNode)
            .OrderBy(c => c.Offset)
            .ToList();

        // A unit's explicit performing-group override (set by the assemblage template, e.g. a
        // Responsory-kind Verse slot sung by the solo choir) wins over the kind table.
        var sided = unitSheaves
            .Select(s =>
            {
                var unit = (ChantUnitNode)s.SourceNode!;
                return (Sheaf: s, Side: unit.PerformingGroupOverride ?? SideOf(unit.ChantLevelKind));
            })
            .Where(t => t.Side != null)
            .Select(t => (t.Sheaf, Side: t.Side!.Value))
            .ToList();

        bool bothGroupsPresent =
            sided.Any(t => t.Side == PerformingGroup.Choir) &&
            sided.Any(t => t.Side == PerformingGroup.SoloistChoir);

        int placedSections = 0;
        if (bothGroupsPresent)
        {
            composition.EnsureAnnotationChannel();

            foreach (var (sheaf, side) in sided)
            {
                ulong start = sheaf.Offset;
                ulong end = sheaf.Offset + sheaf.Length;
                string spanId = Guid.NewGuid().ToString();

                var open = new ZyResponsorialSection
                {
                    Group = side,
                    SourceUnitLabel = sheaf.Name,
                    Boundary = SpanBoundary.Open,
                    SpanId = spanId
                };
                var close = new ZyResponsorialSection
                {
                    Group = side,
                    SourceUnitLabel = sheaf.Name,
                    Boundary = SpanBoundary.Close,
                    SpanId = spanId
                };

                bool ok = composition.PlaceAnnotation(start, open) != null;
                ok &= composition.PlaceAnnotation(end, close) != null;
                if (ok) placedSections++;
            }
        }

        if (placedSections != _lastLoggedCount)
        {
            _lastLoggedCount = placedSections;
            int solo = sided.Count(t => t.Side == PerformingGroup.SoloistChoir);
            int regular = sided.Count(t => t.Side == PerformingGroup.Choir);
            TraceLogger.LogInspectorEvent("Annotation",
                placedSections > 0
                    ? $"Responsorial tags derived: {placedSections} sections ({regular} choir, {solo} soloist choir)"
                    : "Responsorial tags cleared: unit sequence has no choir/soloist-choir alternation");
        }

        return placedSections;
    }

    /// <summary>
    /// Computes the responsorial sections of a merged melody ASSET as plain span data
    /// (<see cref="ResponsorialSectionSpan"/>): one span per suite unit on a performing side —
    /// the unit's explicit override first, then the A22 kind table — using the unit's realized
    /// content span on the merged absolute timeline. The A22 emission rule applies: sections are
    /// returned only when BOTH groups are present; otherwise the result is empty. Also empty when
    /// the two lists disagree in length (the caller pairs units to emissions positionally and must
    /// not guess when they do not line up).
    /// </summary>
    public static System.Collections.Immutable.ImmutableArray<ResponsorialSectionSpan> ComputeAssetSections(
        IReadOnlyList<ChantUnitNode> units,
        IReadOnlyList<(ulong Start, ulong End)> unitSpans)
    {
        if (units.Count != unitSpans.Count)
            return System.Collections.Immutable.ImmutableArray<ResponsorialSectionSpan>.Empty;

        var spans = new List<ResponsorialSectionSpan>();
        bool hasRegular = false, hasSolo = false;
        for (int i = 0; i < units.Count; i++)
        {
            var side = units[i].PerformingGroupOverride ?? SideOf(units[i].ChantLevelKind);
            if (side == null) continue;
            if (unitSpans[i].End <= unitSpans[i].Start) continue;

            hasRegular |= side == PerformingGroup.Choir;
            hasSolo |= side == PerformingGroup.SoloistChoir;
            spans.Add(new ResponsorialSectionSpan(
                unitSpans[i].Start,
                unitSpans[i].End - unitSpans[i].Start,
                side.Value,
                units[i].Label));
        }

        return hasRegular && hasSolo
            ? [.. spans]
            : System.Collections.Immutable.ImmutableArray<ResponsorialSectionSpan>.Empty;
    }

    /// <summary>
    /// Removes every DERIVED <see cref="ZyResponsorialSection"/> from the annotation channel's bars.
    /// Authored (hand-placed) tags stay.
    /// </summary>
    private static void ClearDerivedTags(Composition composition)
    {
        var channel = composition.GetAnnotationChannel();
        if (channel == null) return;

        foreach (var measure in composition.Measures)
        {
            var bar = measure.GetChannelBar(channel.ChannelIndex);
            if (bar == null) continue;

            var stale = bar.Events
                .OfType<ZyResponsorialSection>()
                .Where(t => t.Origin == ChronOrigin.Derived)
                .ToList();

            foreach (var tag in stale)
                bar.RemoveEvent(tag);
        }
    }
}
