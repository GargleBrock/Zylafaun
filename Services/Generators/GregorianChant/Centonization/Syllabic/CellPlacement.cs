using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Outcome tag for a <see cref="CellPlacement"/>. <see cref="Resolved"/> means the
/// catalog had cell coverage for the slot; <see cref="Missing"/> means it did not
/// and a downstream stage will materialize a diagnostic <c>ZyAMArtifact</c>.
/// </summary>
public enum CellPlacementOutcome
{
    Resolved = 0,
    Missing  = 1,
}

/// <summary>
/// A placement decision for one cadential slot, produced by
/// <see cref="CellPlacementPlanner"/> and consumed by the splice stage. Carries
/// either the resolved cell pitches plus the join-pitch the upstream phrase must
/// land adjacent to (Convention A — abutting handoff) or a diagnostic reason for
/// later annotation.
/// </summary>
/// <remarks>
/// <para><b>Convention A — abutting handoff.</b> The cell IS the end of the phrase.
/// The upstream pre-cadential material ends immediately before the cell; every pitch
/// authored in the cell is emitted as a fresh sounding event. There is no shared or
/// overlapped note at the seam — authored note count equals played note count.
/// <see cref="JoinFinalRelative"/> is the cell's first authored pitch (in
/// offsets-from-final) and represents a <i>soft adjacency target</i> the upstream
/// phrase should land near (typically by step or an approved leap). It is not a
/// hard pinning rule; a future stage will define the adjacency tolerance.</para>
///
/// <para><b>Missing semantics.</b> When <see cref="Outcome"/> is
/// <see cref="CellPlacementOutcome.Missing"/>, <see cref="Cell"/> is <c>null</c>,
/// <see cref="FinalRelativePitches"/> is empty, and <see cref="JoinFinalRelative"/>
/// is <c>null</c>. <see cref="MissingReason"/> is a short, grep-able human-readable
/// string suitable for a diagnostic <c>ZyAMArtifact.Label</c>.</para>
/// </summary>
/// <param name="Request">The slot request that produced this placement.</param>
/// <param name="Outcome">Whether the slot resolved or fell through to missing.</param>
/// <param name="Cell">
/// On <see cref="CellPlacementOutcome.Resolved"/>, the chosen variant; otherwise <c>null</c>.
/// </param>
/// <param name="FinalRelativePitches">
/// On <see cref="CellPlacementOutcome.Resolved"/>, the variant's pitches as
/// offsets-from-final, in performance order; otherwise empty.
/// </param>
/// <param name="JoinFinalRelative">
/// On <see cref="CellPlacementOutcome.Resolved"/>, equals
/// <c>FinalRelativePitches[0]</c> — the soft adjacency target for the upstream
/// phrase under Convention A. <c>null</c> on missing.
/// </param>
/// <param name="MissingReason">
/// On <see cref="CellPlacementOutcome.Missing"/>, a short human-readable reason;
/// <c>null</c> on resolved.
/// </param>
/// <param name="SetVariants">
/// On <see cref="CellPlacementOutcome.Resolved"/>, the other authored variants in the
/// chosen variant's set (including the chosen one), so the splice stage can prefer a
/// join-compatible sibling when the chosen variant's opening would form a forbidden
/// leap (e.g. a tritone) against the approach's landing. Empty on missing or when the
/// set is single-variant.
/// </param>
/// <param name="FinalRelativeRepercussions">
/// On <see cref="CellPlacementOutcome.Resolved"/>, the chosen cell's per-note repercussion
/// (strophic) counts paralleling <see cref="FinalRelativePitches"/>, or empty when the cell
/// authors none. The splice reads it side-by-side with the pitches to build the word's
/// repercussion array. When the splice swaps in a join-compatible sibling it must take that
/// sibling's <see cref="SyllableCell.RepercussionCounts"/> instead (kept aligned with the
/// pitches actually used). Empty on missing.
/// </param>
public sealed record CellPlacement(
    CellSlotRequest Request,
    CellPlacementOutcome Outcome,
    SyllableCell? Cell,
    ImmutableArray<int> FinalRelativePitches,
    int? JoinFinalRelative,
    string? MissingReason,
    ImmutableArray<SyllableCell> SetVariants = default,
    ImmutableArray<int> FinalRelativeRepercussions = default)
{
    /// <summary>
    /// Build a <see cref="CellPlacementOutcome.Resolved"/> placement. The cell's first
    /// authored pitch is captured as the soft adjacency target per Convention A.
    /// <paramref name="setVariants"/> are the chosen set's variants, retained so the
    /// splice can pick a join-compatible sibling when the chosen opening would be a
    /// forbidden leap from the approach landing.
    /// </summary>
    public static CellPlacement FromResolved(
        CellSlotRequest request,
        SyllableCell cell,
        ImmutableArray<SyllableCell> setVariants = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(cell);
        if (cell.FinalRelative.IsDefaultOrEmpty)
            throw new ArgumentException(
                "Cannot build a Resolved CellPlacement from a cell whose FinalRelative is empty.",
                nameof(cell));

        return new CellPlacement(
            Request: request,
            Outcome: CellPlacementOutcome.Resolved,
            Cell: cell,
            FinalRelativePitches: cell.FinalRelative,
            JoinFinalRelative: cell.FinalRelative[0],
            MissingReason: null,
            SetVariants: setVariants.IsDefault ? ImmutableArray<SyllableCell>.Empty : setVariants,
            FinalRelativeRepercussions: cell.RepercussionCounts.IsDefault
                ? ImmutableArray<int>.Empty
                : cell.RepercussionCounts);
    }

    /// <summary>
    /// Build a <see cref="CellPlacementOutcome.Missing"/> placement carrying a
    /// human-readable reason for downstream artifact emission.
    /// </summary>
    public static CellPlacement FromMissing(CellSlotRequest request, string reason)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return new CellPlacement(
            Request: request,
            Outcome: CellPlacementOutcome.Missing,
            Cell: null,
            FinalRelativePitches: ImmutableArray<int>.Empty,
            JoinFinalRelative: null,
            MissingReason: reason);
    }
}
