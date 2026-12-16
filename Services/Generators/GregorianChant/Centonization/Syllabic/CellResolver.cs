using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Identifies a cadential slot to be realized from the <see cref="FunctionalCellSet"/>
/// catalog. The triple <c>(Mode, Function, TargetRole)</c> is the lookup key the resolver
/// matches against — any sets in the catalog whose corresponding fields agree are
/// considered candidates. The optional <see cref="CellKind"/> filter, when not
/// <see cref="CellKind.Unknown"/>, further constrains candidates; today only
/// <see cref="CellKind.FinalResolutionCell"/> exists in the seed library.
/// </summary>
/// <param name="Mode">Octoechos mode number (1..8).</param>
/// <param name="Function">The cell function being asked for (e.g. <see cref="CellFunction.Mediatio"/>).</param>
/// <param name="TargetRole">The structural pitch the cell must aim at.</param>
/// <param name="Kind">
/// Optional cell-kind filter. <see cref="CellKind.Unknown"/> means "do not filter on kind."
/// </param>
public sealed record CellSlotRequest(
    int Mode,
    CellFunction Function,
    CellTargetRole TargetRole,
    CellKind Kind = CellKind.Unknown);

/// <summary>
/// Result of a successful <see cref="CellResolver.TryResolve(CellSlotRequest, Random, out CellResolution)"/>.
/// Exposes the chosen set and variant alongside the offsets-from-final the caller will
/// splice in. The two weights that drove the random choice are surfaced so callers
/// (and tests) can verify deterministic selection without re-running the picker.
/// </summary>
/// <param name="Set">The <see cref="FunctionalCellSet"/> the variant came from.</param>
/// <param name="Variant">The chosen <see cref="SyllableCell"/> variant.</param>
/// <param name="FinalRelative">
/// The variant's pitch sequence as offsets above the modal final, copied here so callers
/// don't need to re-reach into <paramref name="Variant"/>.
/// </param>
/// <param name="SetWeight">Set-level weight used by the picker.</param>
/// <param name="VariantWeight">Per-variant weight used by the picker.</param>
public sealed record CellResolution(
    FunctionalCellSet Set,
    SyllableCell Variant,
    ImmutableArray<int> FinalRelative,
    double SetWeight,
    double VariantWeight);

/// <summary>
/// Authoritative resolver for cadential micro-realization driven by the
/// <see cref="FunctionalCellSet"/> catalog. Per project policy, when a slot has any
/// cell coverage the cells are the source of truth and other realization pathways are
/// bypassed for that slot. Selection is two-level weighted random:
/// across all sets matching <c>(Mode, Function, TargetRole)</c>, pick one set by its
/// <see cref="FunctionalCellSet.Weight"/>; then within that set, pick one variant by
/// its <see cref="SyllableCell.Weight"/>. Determinism is supplied by the caller's
/// <see cref="Random"/> instance.
/// </summary>
/// <remarks>
/// The resolver does not distinguish system <c>M*</c> sets from future user <c>X*</c>
/// sets; both participate in the union by their own weights. Zero-weighted sets and
/// variants are excluded from selection. Negative weights are an authoring error and
/// throw on construction.
/// </remarks>
public sealed class CellResolver
{
    private readonly ImmutableArray<FunctionalCellSet> _catalog;

    /// <summary>
    /// Build a resolver over the given catalog. The catalog is a snapshot — callers
    /// rebuild the resolver if they reload user sets at runtime.
    /// </summary>
    /// <param name="catalog">
    /// All cell sets the resolver may pick from. Typically the union of
    /// <see cref="BuiltInFunctionalCellSets.All"/> and any persisted user sets.
    /// </param>
    public CellResolver(IEnumerable<FunctionalCellSet> catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);

        // Materialize and validate up front: a negative weight anywhere is an authoring
        // bug, and we'd rather fail loudly at resolver construction than silently skew
        // distributions later. We allow zero (excludes from selection) and we allow
        // sets/variants with no usable mass — those will simply never be picked.
        var snapshot = catalog.Where(s => s is not null).ToImmutableArray();
        for (int i = 0; i < snapshot.Length; i++)
        {
            var set = snapshot[i];
            if (set.Weight < 0.0)
                throw new ArgumentException(
                    $"FunctionalCellSet '{set.Id}' has negative Weight {set.Weight}.",
                    nameof(catalog));
            if (set.Cells.IsDefault) continue;
            for (int j = 0; j < set.Cells.Length; j++)
            {
                var v = set.Cells[j];
                if (v is null) continue;
                if (v.Weight < 0.0)
                    throw new ArgumentException(
                        $"SyllableCell variant {j} of '{set.Id}' has negative Weight {v.Weight}.",
                        nameof(catalog));
            }
        }
        _catalog = snapshot;
    }

    /// <summary>
    /// Attempt to resolve <paramref name="request"/> to a single cell variant. Returns
    /// <c>true</c> with a populated <paramref name="resolution"/> when at least one set
    /// and one variant with positive weight are available; otherwise returns <c>false</c>
    /// and <paramref name="resolution"/> is <c>null</c>. Callers decide whether a
    /// missing slot is an error or a fallback condition.
    /// </summary>
    public bool TryResolve(CellSlotRequest request, Random rng, out CellResolution? resolution)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rng);
        ValidateRequest(request);

        // Candidate sets: structural-key match plus positive set weight plus at least
        // one positively-weighted variant with at least one authored pitch. Empty
        // FinalRelative on a variant is an authoring placeholder (e.g. a half-edited
        // user cell) — treat it as ineligible so the resolver behaves as "no coverage"
        // rather than handing the planner a cell that would crash on use.
        var candidateSets = _catalog
            .Where(s => Matches(s, request))
            .Where(s => s.Weight > 0.0)
            .Where(s => !s.Cells.IsDefaultOrEmpty
                        && s.Cells.Any(IsPlayable))
            .ToList();

        if (candidateSets.Count == 0)
        {
            resolution = null;
            return false;
        }

        var chosenSet = WeightedPick(candidateSets, s => s.Weight, rng);

        // Inside the chosen set the same exclusion rule applies to variants.
        var candidateVariants = chosenSet.Cells
            .Where(IsPlayable)
            .ToList();
        // candidateSets membership already guaranteed at least one positive-weight
        // variant exists, so this list is non-empty.
        var chosenVariant = WeightedPick(candidateVariants, c => c.Weight, rng);

        resolution = new CellResolution(
            Set: chosenSet,
            Variant: chosenVariant,
            FinalRelative: chosenVariant.FinalRelative,
            SetWeight: chosenSet.Weight,
            VariantWeight: chosenVariant.Weight);
        return true;
    }

    /// <summary>
    /// Enumerate every <c>(set, variant)</c> pair that would be eligible for
    /// <paramref name="request"/>, ignoring weights. Useful for tests, inspection, and
    /// authoring tools that want to surface the full coverage of a slot.
    /// </summary>
    public IEnumerable<(FunctionalCellSet Set, SyllableCell Variant)> ResolveAll(CellSlotRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateRequest(request);

        for (int i = 0; i < _catalog.Length; i++)
        {
            var set = _catalog[i];
            if (!Matches(set, request)) continue;
            if (set.Cells.IsDefaultOrEmpty) continue;
            for (int j = 0; j < set.Cells.Length; j++)
            {
                var v = set.Cells[j];
                if (v is null) continue;
                yield return (set, v);
            }
        }
    }

    private static bool Matches(FunctionalCellSet set, CellSlotRequest request)
    {
        if (set.Mode != request.Mode) return false;
        if (set.Function != request.Function) return false;
        if (set.TargetRole != request.TargetRole) return false;
        // Kind == Unknown means "any kind" so that callers don't have to know the
        // current single-kind catalog; once more kinds exist this filter starts
        // mattering and callers should pass a real value.
        if (request.Kind != CellKind.Unknown && set.CellKind != request.Kind) return false;
        return true;
    }

    /// <summary>
    /// A variant is playable when it is non-null, has strictly-positive weight, and
    /// has at least one authored pitch in <see cref="SyllableCell.FinalRelative"/>.
    /// Empty FinalRelative is an authoring placeholder (e.g. a half-edited user
    /// cell saved before pitches were entered) and must be excluded from selection;
    /// otherwise <see cref="CellPlacement.FromResolved"/> would throw downstream.
    /// </summary>
    private static bool IsPlayable(SyllableCell? c) =>
        c is not null && c.Weight > 0.0 && !c.FinalRelative.IsDefaultOrEmpty;

    private static void ValidateRequest(CellSlotRequest request)
    {
        if (request.Mode < 1 || request.Mode > 9)
            throw new ArgumentOutOfRangeException(nameof(request),
                $"Mode must be 1..9, got {request.Mode}.");
        if (request.Function == CellFunction.Unknown)
            throw new ArgumentException(
                "CellSlotRequest.Function must be a real value, not Unknown.",
                nameof(request));
        if (request.TargetRole == CellTargetRole.Unknown)
            throw new ArgumentException(
                "CellSlotRequest.TargetRole must be a real value, not Unknown.",
                nameof(request));
    }

    /// <summary>
    /// Cumulative-weight random pick. Caller guarantees the list is non-empty and
    /// contains at least one item whose weight (per <paramref name="weight"/>) is
    /// strictly positive.
    /// </summary>
    private static T WeightedPick<T>(IReadOnlyList<T> items, Func<T, double> weight, Random rng)
    {
        double total = 0.0;
        for (int i = 0; i < items.Count; i++) total += weight(items[i]);
        // Defensive: callers filter zero/negative out before reaching here, so
        // total > 0 is guaranteed in normal flow. Asserting protects against future
        // refactors that forget the filter.
        if (total <= 0.0)
            throw new InvalidOperationException("WeightedPick called with non-positive total weight.");

        double roll = rng.NextDouble() * total;
        double cumulative = 0.0;
        for (int i = 0; i < items.Count - 1; i++)
        {
            cumulative += weight(items[i]);
            if (roll < cumulative) return items[i];
        }
        // Floating-point safety: if the roll lands at the exact upper edge we fall
        // through to the last item rather than risking an out-of-bounds read.
        return items[items.Count - 1];
    }
}
