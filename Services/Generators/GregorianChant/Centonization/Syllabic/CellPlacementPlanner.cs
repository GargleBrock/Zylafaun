using System.Collections.Generic;
using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Pure planning service that converts <see cref="CellSlotRequest"/>s into
/// <see cref="CellPlacement"/>s by consulting a <see cref="CellResolver"/>. The
/// planner is the seam where the chant pipeline asks "what cell ends this
/// cadence?" before any upstream phrase material is generated, so a later splice
/// stage can land the phrase melodically adjacent to the cell's first pitch
/// (Convention A — abutting handoff).
/// </summary>
/// <remarks>
/// <para>The planner does no I/O and holds no mutable state; it is safe to construct
/// per-call. By default it consults <see cref="CellCatalogProvider.Default"/> so the
/// production pipeline does not need to thread a provider through every call site.
/// Tests construct one with an explicit <see cref="CellResolver"/> for isolation.</para>
///
/// <para>Determinism is the caller's responsibility: identical
/// <c>(resolver, requests, Random seed)</c> tuples produce identical placement
/// sequences, because <see cref="CellResolver.TryResolve"/> is itself deterministic
/// under a seeded <see cref="Random"/>.</para>
/// </remarks>
public sealed class CellPlacementPlanner
{
    private readonly CellResolver _resolver;

    /// <summary>
    /// Build a planner that consults <see cref="CellCatalogProvider.Default"/>'s
    /// current resolver. Production call sites should use this overload.
    /// </summary>
    public CellPlacementPlanner()
        : this(CellCatalogProvider.Default.Current)
    {
    }

    /// <summary>
    /// Build a planner over an explicit resolver. Used by tests and by callers that
    /// already hold a non-default provider.
    /// </summary>
    public CellPlacementPlanner(CellResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        _resolver = resolver;
    }

    /// <summary>
    /// Plan a single cadential slot. Returns a <see cref="CellPlacement"/> whose
    /// <see cref="CellPlacement.Outcome"/> is <see cref="CellPlacementOutcome.Resolved"/>
    /// when the catalog covers the slot, otherwise <see cref="CellPlacementOutcome.Missing"/>
    /// with a short reason a downstream stage can render as a diagnostic
    /// <c>ZyAMArtifact.Label</c>.
    /// </summary>
    /// <param name="request">The slot to plan.</param>
    /// <param name="rng">Random source threaded into the resolver for variant selection.</param>
    public CellPlacement Plan(CellSlotRequest request, Random rng)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rng);

        if (_resolver.TryResolve(request, rng, out var resolution) && resolution is not null)
            return CellPlacement.FromResolved(request, resolution.Variant, resolution.Set.Cells);

        return CellPlacement.FromMissing(request, FormatMissingReason(request));
    }

    /// <summary>
    /// Plan a sequence of cadential slots in input order. The returned array is the
    /// same length as the input enumerable; each element is a <see cref="CellPlacement"/>
    /// for the corresponding request.
    /// </summary>
    /// <remarks>
    /// Order preservation matters: callers typically pass the cadential slots of a
    /// single phrase in performance order (e.g. Mediatio first, PhraseFinal last) and
    /// rely on positional correspondence when wiring the splice stage.
    /// </remarks>
    public ImmutableArray<CellPlacement> PlanAll(IEnumerable<CellSlotRequest> requests, Random rng)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(rng);

        var builder = ImmutableArray.CreateBuilder<CellPlacement>();
        foreach (var req in requests)
        {
            ArgumentNullException.ThrowIfNull(req);
            builder.Add(Plan(req, rng));
        }
        return builder.ToImmutable();
    }

    // Short, grep-able phrasing chosen so it reads cleanly when shown as the
    // Label of a future ZyAMArtifact. Keep the format stable; changing it will
    // affect any inspector text or log filters that match on it.
    private static string FormatMissingReason(CellSlotRequest request)
        => $"No cell coverage for Mode {request.Mode}, {request.Function}\u2192{request.TargetRole}";
}
