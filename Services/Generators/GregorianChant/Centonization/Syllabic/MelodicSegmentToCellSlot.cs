using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Policy mapping from a structural <see cref="MelodicSegmentKind"/> (the "word kind")
/// to the cadential <see cref="CellSlotRequest"/> that should drive its realization.
/// </summary>
/// <remarks>
/// Only kinds with an authored cadential intent map to a slot; every other kind
/// returns <c>null</c> so the caller continues with the existing centonize / corpus /
/// stochastic pathway.
///
/// Per project policy, cells are the source of truth for the slots they cover. The
/// mapping is intentionally narrow: not every "terminal-looking" kind is an
/// invocation of the cell layer — only those whose musical intent is explicitly a
/// cadential cell are routed here.
///
/// Mapping (approved):
///   <see cref="MelodicSegmentKind.Mediatio"/>  → (Mediatio,   Tenor)      — covered today.
///   <see cref="MelodicSegmentKind.Preparatio"/> → (Preparatio, Tenor)     — uncovered; planner will return a structured Missing.
///   <see cref="MelodicSegmentKind.Termination"/>,
///   <see cref="MelodicSegmentKind.FinalisLandingClosure"/>,
///   <see cref="MelodicSegmentKind.EmphaticFinalisLandingClosure"/>
///                                              → (PhraseFinal, ModeFinal) — covered today.
///   All other kinds                            → null.
/// </remarks>
public static class MelodicSegmentToCellSlot
{
    /// <summary>
    /// Map a segment kind plus its octoechos mode to a cell slot request. Returns
    /// <c>null</c> when the kind is not a cell-bearing cadential gesture.
    /// </summary>
    /// <param name="kind">The structural segment kind.</param>
    /// <param name="mode">The octoechos mode number (1..8).</param>
    public static CellSlotRequest? TryMap(MelodicSegmentKind kind, int mode)
    {
        return kind switch
        {
            MelodicSegmentKind.Mediatio
                => new CellSlotRequest(mode, CellFunction.Mediatio,   CellTargetRole.Tenor),

            MelodicSegmentKind.Preparatio
                => new CellSlotRequest(mode, CellFunction.Preparatio, CellTargetRole.Tenor),

            MelodicSegmentKind.Termination
            or MelodicSegmentKind.FinalisLandingClosure
            or MelodicSegmentKind.EmphaticFinalisLandingClosure
                => new CellSlotRequest(mode, CellFunction.PhraseFinal, CellTargetRole.ModeFinal),

            _ => null,
        };
    }

    /// <summary>
    /// Role-aware overload (ISS-040, 2026-06-10, asset "Analysis 03": "the
    /// mediation cadences are a mess"): for kinds that opted INTO the cell
    /// layer, the promoted <see cref="CadentialEventRole"/> outranks the raw
    /// kind. A cell-bearing word that won the phrase's Mediatio promotion IS
    /// the mediation regardless of which kind it started as — a promoted
    /// Preparatio previously requested the (Preparatio, Tenor) slot, which has
    /// NO catalog coverage, so the phrase's principal medial articulation fell
    /// through to a free stochastic walk with no closure contract at all.
    /// Routing the role to the covered (Mediatio, Tenor) slot gives the
    /// promoted word the authored mediation formula (e.g. mode 1: A–G–A onto
    /// the tenor). Non-promoted cell-bearing words keep the kind mapping.
    ///
    /// <para>Kinds that map to null keep mapping to null even when promoted:
    /// a promoted Flexa is the phrase's principal medial articulation, but its
    /// realization contract is the flex (close on tenor−1 via its kind-level
    /// <c>PreferredClosingAnchor</c>), NOT the full mediation formula — handing
    /// it the Mediatio cell would erase the flexa's identity and stomp the
    /// finer kind/per-call anchor chain the picker already honors.</para>
    /// </summary>
    /// <param name="kind">The structural segment kind.</param>
    /// <param name="mode">The octoechos mode number (1..8).</param>
    /// <param name="role">The word's cadential role after the promotion pass.</param>
    public static CellSlotRequest? TryMap(MelodicSegmentKind kind, int mode, CadentialEventRole role)
    {
        var byKind = TryMap(kind, mode);
        if (byKind is null)
            return null;

        if (role == CadentialEventRole.Mediatio)
            return new CellSlotRequest(mode, CellFunction.Mediatio, CellTargetRole.Tenor);

        return byKind;
    }
}
