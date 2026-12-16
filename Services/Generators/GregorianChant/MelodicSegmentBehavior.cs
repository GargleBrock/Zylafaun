using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

public enum MelodicClosurePolicy
{
    ForceFinalis,
    PreserveGeneratedEnding,
    PermitFinalisResolution,
    DeferClosure
}

/// <summary>
/// Per-kind structural anchor used to derive a typical opening or closing
/// scale-degree target from per-kind metadata + <see cref="ModalContract"/>.
///
/// <para>
/// Shared by both <see cref="MelodicSegmentBehavior.PreferredOpeningAnchor"/>
/// and <see cref="MelodicSegmentBehavior.PreferredClosingAnchor"/>. The same
/// resolver (<see cref="MelodicAnchorResolver.Resolve"/>) maps an anchor +
/// modal context to a concrete degree regardless of which side it represents.
/// </para>
///
/// <para>
/// These are <i>typical/default</i> targets derived from per-kind metadata,
/// not declared starts/ends. They are used as soft ranking signals (for
/// example, by the centonization picker), not as hard constraints. A kind
/// whose anchor is <see cref="None"/> contributes no ranking signal at all.
/// </para>
/// </summary>
public enum MelodicAnchor
{
    /// <summary>No structural anchor declared; resolves to <c>null</c>.</summary>
    None,

    /// <summary>The mode's tenor (reciting tone) — <see cref="ModalContract.TenorDegree"/>.</summary>
    Tenor,

    /// <summary>The mode's finalis — degree 0.</summary>
    Finalis,

    /// <summary>
    /// The previous word's tail degree, when one is available. Resolves to the
    /// supplied <c>previousTailDegree</c>; resolves to <c>null</c> when none is
    /// available (e.g. at phrase boundaries).
    /// </summary>
    SameAsPreviousTail,

    /// <summary>
    /// One scale step below the modal tenor — the canonical Flexa landing
    /// (the "flex tone"). Resolves to <c>contract.TenorDegree - 1</c>.
    ///
    /// <para>
    /// Defined as a distinct anchor (rather than reusing <see cref="Tenor"/>)
    /// because Flexa's identity in chant tradition is precisely "one step
    /// below the reciting tone"; mapping it to the tenor would dilute the
    /// only Inflection kind whose closing degree is unambiguously specified.
    /// </para>
    /// </summary>
    TenorMinusOne
}

/// <summary>
/// Resolves a <see cref="MelodicAnchor"/> to a concrete scale degree against
/// a <see cref="ModalContract"/>. Shared by the opening and closing anchor
/// pathways so both halves of stage-6c work agree on what each anchor means.
/// </summary>
public static class MelodicAnchorResolver
{
    /// <summary>
    /// Maps <paramref name="anchor"/> to a scale degree using
    /// <paramref name="contract"/>. Returns <c>null</c> for
    /// <see cref="MelodicAnchor.None"/>, and for
    /// <see cref="MelodicAnchor.SameAsPreviousTail"/> when
    /// <paramref name="previousTailDegree"/> is <c>null</c>.
    /// </summary>
    /// <param name="anchor">The structural anchor to resolve.</param>
    /// <param name="contract">Modal context for tenor/finalis lookup.</param>
    /// <param name="previousTailDegree">
    /// Previously-tracked tail degree (e.g. word i-1's last produced degree).
    /// Used only by <see cref="MelodicAnchor.SameAsPreviousTail"/>.
    /// </param>
    public static int? Resolve(MelodicAnchor anchor, ModalContract contract, int? previousTailDegree)
    {
        return anchor switch
        {
            MelodicAnchor.None => null,
            MelodicAnchor.Tenor => contract.TenorDegree,
            MelodicAnchor.Finalis => contract.FinalisDegree,
            MelodicAnchor.SameAsPreviousTail => previousTailDegree,
            MelodicAnchor.TenorMinusOne => contract.TenorDegree - 1,
            _ => null
        };
    }
}

/// <summary>
/// Lightweight behavior metadata for a specific <see cref="MelodicSegmentKind"/>.
/// Category defaults remain the fallback; per-kind entries only override behavior
/// where the current chant pipeline needs a distinct routing hint.
/// </summary>
public sealed record MelodicSegmentBehavior
{
    public required MelodicSegmentKind Kind { get; init; }

    public required MelodicSegmentCategory Category { get; init; }

    public bool IsSpecialized { get; init; }

    public string AuditNote { get; init; } = string.Empty;

    public required CantusFunctionalKind FunctionalKind { get; init; }

    public MelodicSegmentCategory? StochasticProfileCategory { get; init; }

    public int? StartDegreeOffsetFromFinalis { get; init; }

    public int? TargetDegreeOffsetFromFinalis { get; init; }

    public double? AscentBiasOverride { get; init; }

    public bool RequiresCadence { get; init; }

    public double? FirstAccentWeight { get; init; }

    public double? FinalAccentWeight { get; init; }

    public bool AccentWordOnFirstNote { get; init; }

    public bool FinalCadence { get; init; }

    public bool InternalCadence { get; init; }

    public double CadentialChrononMultiplier { get; init; }

    public required MelodicClosurePolicy ClosurePolicy { get; init; }

    /// <summary>
    /// Typical opening scale-degree anchor for this kind, derived from per-kind
    /// metadata. Resolved against the active <see cref="ModalContract"/> via
    /// <see cref="MelodicAnchorResolver.Resolve"/>.
    ///
    /// <para>
    /// This is a <i>typical</i> opening (a soft ranking signal), not a declared
    /// start. The orchestrator uses it as a forward-lookahead hint when
    /// projecting the previous word — letting the centonization picker prefer
    /// fragments whose closing degree lands near the next word's expected
    /// opening — and never as a hard constraint on the word that owns it.
    /// </para>
    ///
    /// <para>
    /// Defaults to <see cref="MelodicAnchor.None"/>; unmarked kinds contribute
    /// no lookahead signal. Do not confuse with corpus role labels
    /// (<see cref="CantusFunctionalKind"/>), which are positional artifacts and
    /// are not used to infer this value.
    /// </para>
    /// </summary>
    public MelodicAnchor PreferredOpeningAnchor { get; init; } = MelodicAnchor.None;

    /// <summary>
    /// Typical closing scale-degree anchor for this kind, derived from per-kind
    /// metadata. Resolved against the active <see cref="ModalContract"/> via
    /// <see cref="MelodicAnchorResolver.Resolve"/>.
    ///
    /// <para>
    /// Reserved for the end-anchor pass of stage 6c. The forward-lookahead
    /// pass populates only <see cref="PreferredOpeningAnchor"/>; this property
    /// stays at <see cref="MelodicAnchor.None"/> until the end-anchor pass
    /// fills it in. Same "soft signal, not a hard constraint" contract as the
    /// opening anchor.
    /// </para>
    /// </summary>
    public MelodicAnchor PreferredClosingAnchor { get; init; } = MelodicAnchor.None;
}
