using System;
using System.Text.Json.Serialization;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>
/// Per-phrase override of the pitch-contour/shape generation knobs that are
/// otherwise process-global ambient statics
/// (<see cref="ConjunctDominanceParameters"/>, <see cref="RepercussionParameters"/>,
/// <see cref="ObligationBiasParameters"/>).
///
/// <para>Each field is nullable; <c>null</c> means "inherit the global value." A
/// phrase carrying a non-null field overrides only that knob for the duration of
/// its own generation, via <see cref="PhraseContourScope"/>. An empty override
/// (all null) is indistinguishable from no override — generation is byte-identical
/// to the un-overridden line, which is the core safety contract for this feature.</para>
///
/// <para>Stored on <c>PhraseNode</c> and captured into <c>ChantGenerationRecipe</c>
/// so a seeded result reproduces (the dials only reinterpret seeded RNG draws; same
/// seed + same effective dial → identical output).</para>
/// </summary>
public sealed record PhraseContourOverrides
{
    /// <summary>Override for <see cref="ConjunctDominanceParameters.Dial"/> ([0,1]); null = inherit.</summary>
    public double? ConjunctDominanceDial { get; init; }

    /// <summary>Override for <see cref="RepercussionParameters.Dial"/> ([0,1]); null = inherit.</summary>
    public double? RepercussionDial { get; init; }

    /// <summary>Override for <see cref="ObligationBiasParameters.Current"/> (whole record); null = inherit.</summary>
    public ObligationBiasParameters? ObligationBias { get; init; }

    /// <summary>Per-phrase triad-outline suppression strengths (ISS-061); null = inherit globals.</summary>
    public TriadSuppressionOverride? TriadSuppression { get; init; }

    /// <summary>
    /// Sparse per-phrase override of the resolved walker parameter record (D229);
    /// null or empty = inherit the unit's resolved record. Applied by
    /// <see cref="PhraseContourScope"/> onto <see cref="WalkerParameters.Current"/>
    /// for the duration of this phrase's generation. No UI writes this yet.
    /// </summary>
    public WalkerParameterOverrides? Walker { get; init; }

    /// <summary>
    /// Sparse per-phrase override of the word-morphology profile's knobs (D294
    /// eighty-seventh amendment): nearest wins, the phrase over its unit over the suite.
    /// Null or empty = inherit. Not read by generation yet (Phase 3); no screen writes it.
    /// </summary>
    public Structure.Morphology.Profile.WordMorphologySettings? WordMorphology { get; init; }

    /// <summary>True when no knob is overridden — equivalent to no override at all.</summary>
    [JsonIgnore]
    public bool IsEmpty =>
        ConjunctDominanceDial is null
        && RepercussionDial is null
        && ObligationBias is null
        && (TriadSuppression is null || TriadSuppression.IsEmpty)
        && (Walker is null || Walker.IsEmpty)
        && (WordMorphology is null || WordMorphology.IsEmpty);
}

/// <summary>
/// Per-phrase override of the triad-outline suppression strengths (ISS-061), keyed by
/// structural position (psalmody terms). Each field is nullable; null inherits the global
/// default in <see cref="TriadOutlineParameters"/>.
/// </summary>
public sealed record TriadSuppressionOverride
{
    /// <summary>Opening (initium) head suppression in [0,1]; null = inherit <see cref="TriadOutlineParameters.DefaultBeginning"/>.</summary>
    public double? Beginning { get; init; }

    /// <summary>Medial-cadence (mediatio) suppression in [0,1]; null = inherit <see cref="TriadOutlineParameters.DefaultMediatio"/>.</summary>
    public double? Mediatio { get; init; }

    /// <summary>Final-cadence (terminatio) suppression in [0,1]; null = inherit <see cref="TriadOutlineParameters.DefaultFinal"/>.</summary>
    public double? Final { get; init; }

    /// <summary>True when no position is overridden.</summary>
    [JsonIgnore]
    public bool IsEmpty => Beginning is null && Mediatio is null && Final is null;
}

/// <summary>
/// Applies a <see cref="PhraseContourOverrides"/> to the ambient contour statics on
/// construction and restores the prior values on <see cref="Dispose"/>. Wrap a single
/// phrase's generation (pitch walk + word projection) in
/// <c>using (PhraseContourScope.Begin(phrase.ContourOverrides)) { ... }</c>.
///
/// <para>The generation loop is single-threaded, so the save/restore bracket is safe.
/// A null or empty override snapshots and restores identical values — a no-op — so an
/// un-overridden phrase generates exactly as before.</para>
/// </summary>
public sealed class PhraseContourScope : IDisposable
{
    private readonly double _savedConjunctDominance;
    private readonly double _savedRepercussion;
    private readonly ObligationBiasParameters _savedObligationBias;
    private WalkerParameters.WalkerScope? _walkerScope;
    private bool _disposed;

    private PhraseContourScope()
    {
        // Snapshot BEFORE any override is applied.
        _savedConjunctDominance = ConjunctDominanceParameters.Dial;
        _savedRepercussion = RepercussionParameters.Dial;
        _savedObligationBias = ObligationBiasParameters.Current;
    }

    /// <summary>
    /// Snapshots the ambient contour statics, applies each non-null field of
    /// <paramref name="overrides"/>, and returns a disposable that restores the
    /// snapshot. Always returns a live scope (never null) so the caller's
    /// <c>using</c> restores unconditionally.
    /// </summary>
    public static PhraseContourScope Begin(PhraseContourOverrides? overrides)
    {
        var scope = new PhraseContourScope();

        if (overrides is not null && !overrides.IsEmpty)
        {
            if (overrides.ConjunctDominanceDial is double conjunct)
                ConjunctDominanceParameters.Dial = conjunct;
            if (overrides.RepercussionDial is double repercussion)
                RepercussionParameters.Dial = repercussion;
            if (overrides.ObligationBias is { } obligationBias)
                ObligationBiasParameters.Current = obligationBias;
            if (overrides.Walker is { IsEmpty: false } walker)
                scope._walkerScope = WalkerParameters.BeginScope(
                    walker.Apply(WalkerParameters.Current));
        }

        return scope;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _walkerScope?.Dispose();
        ConjunctDominanceParameters.Dial = _savedConjunctDominance;
        RepercussionParameters.Dial = _savedRepercussion;
        ObligationBiasParameters.Current = _savedObligationBias;
    }
}
