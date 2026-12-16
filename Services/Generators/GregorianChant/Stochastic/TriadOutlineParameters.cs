using System;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>
/// Triad-outline suppression strengths (ISS-061). A "triad outline" arpeggiates the
/// tonic triad (final + third + fifth) — e.g. the mode-1 cadence A-F-E-D — which reads
/// as tonal/harmonic rather than modal. Suppression is graded by structural position
/// (psalmody terms) at the opening (<b>initium</b>), medial cadences (<b>mediatio</b>),
/// and the final cadence (<b>terminatio</b>).
///
/// <para>Strength is a DIRECTIONAL GRADIENT in [0,1]: <b>0</b> = suppress nothing,
/// <b>0.5</b> = descending triad cells only (e.g. the A-F-E-D cadence), <b>1.0</b> = all
/// triad outlines including ascending rises (e.g. the D-F-G-a intonation). Below 0.5 the
/// descending case ramps in; above 0.5 the ascending case ramps in — see
/// <see cref="SuppressionProbability"/>. The mirror shapes A-F-E-D and D-F-G-a are the same
/// notes in opposite directions, and this gradient is exactly what distinguishes them. When
/// suppression fires the authored gate re-walks the word away from the outline; partial
/// probabilities use a single seeded draw, so generation stays reproducible.</para>
///
/// <para>The three <c>Default*</c> values are the inherited baseline the Contour &amp;
/// Shape dialog shows and the fallback when a phrase carries no override. The two
/// <c>Active*</c> strengths are set per phrase by the orchestrator — the cadence strength
/// resolves to <see cref="DefaultMediatio"/> (or its override) for a medial phrase and
/// <see cref="DefaultFinal"/> for the last phrase — and are read by the gate. Plain
/// statics (not thread-local) to match the sibling contour parameters; generation is
/// single-threaded and the scope below save/restores them per phrase.</para>
/// </summary>
public static class TriadOutlineParameters
{
    /// <summary>Edge window the spec pins: "the first four notes of the opening / the last four of the final cadence".</summary>
    public const int WindowSize = 4;

    /// <summary>Default opening (initium) suppression — descending cells only; ascending intonations (D-F-G-a) survive.</summary>
    public const double DefaultBeginning = 0.5;

    /// <summary>Default medial-cadence (mediatio) suppression — least suppressed (descending, sub-certain).</summary>
    public const double DefaultMediatio = 0.30;

    /// <summary>Default final-cadence (terminatio) suppression — descending cells only; always catches A-F-E-D.</summary>
    public const double DefaultFinal = 0.5;

    private static double _activeOpening = DefaultBeginning;
    private static double _activeCadence = DefaultMediatio;

    /// <summary>Effective suppression for the current phrase's opening-head window.</summary>
    public static double ActiveOpeningStrength
    {
        get => _activeOpening;
        set => _activeOpening = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>
    /// Effective suppression for the current phrase's cadence-tail window. The orchestrator
    /// sets this to the mediatio strength for a medial phrase, the final strength for the
    /// last phrase.
    /// </summary>
    public static double ActiveCadenceStrength
    {
        get => _activeCadence;
        set => _activeCadence = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>
    /// Probability that a triad outline is suppressed, given the position
    /// <paramref name="strength"/> gradient and whether the outline <paramref name="descending"/>.
    /// Descending cells ramp in over [0, 0.5] (certain at 0.5); ascending rises ramp in over
    /// [0.5, 1.0] (certain at 1.0). So 0 = none, 0.5 = descending only, 1.0 = all directions.
    /// </summary>
    public static double SuppressionProbability(double strength, bool descending)
    {
        if (strength <= 0.0) return 0.0;
        return descending
            ? Math.Clamp(2.0 * strength, 0.0, 1.0)
            : Math.Clamp(2.0 * strength - 1.0, 0.0, 1.0);
    }

    /// <summary>
    /// Sets the active per-phrase strengths and returns a disposable that restores the
    /// prior values on dispose. Wrap a phrase's generation in
    /// <c>using (TriadOutlineParameters.BeginScope(opening, cadence)) { ... }</c>.
    /// </summary>
    public static IDisposable BeginScope(double openingStrength, double cadenceStrength)
        => new Scope(openingStrength, cadenceStrength);

    private sealed class Scope : IDisposable
    {
        private readonly double _savedOpening;
        private readonly double _savedCadence;
        private bool _disposed;

        public Scope(double openingStrength, double cadenceStrength)
        {
            _savedOpening = _activeOpening;
            _savedCadence = _activeCadence;
            ActiveOpeningStrength = openingStrength;
            ActiveCadenceStrength = cadenceStrength;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _activeOpening = _savedOpening;
            _activeCadence = _savedCadence;
        }
    }
}
