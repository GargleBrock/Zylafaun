using System;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>
/// Per-unit tenor ornamentation knobs, set ambiently for the duration of a chant
/// unit's generation (mirroring how <see cref="TriadOutlineParameters"/> and the
/// walk-dials are scoped). Two orthogonal axes, one per tenor contract:
///
/// <list type="bullet">
///   <item><b><see cref="PitchDensity"/></b> [0,1] — tenor-pitch-ornamentation.md.
///         The fraction of reciting-tone plateau notes turned into modally-licit
///         neighbour figures. 0 = plain reciting tone, 1 = densely decorated.
///         Read by the tenor decoration grammar.</item>
///   <item><b><see cref="RhythmStrength"/></b> [0,1] — tenor-rhythm-contract.md.
///         How much of the active rhythm regime's differentiation the recitation
///         core carries. 0 = flat/even core, 1 = the regime's full articulation.
///         Read by the rhythm allocators. Scales duration only, never pitch.</item>
/// </list>
///
/// <para>Plain statics (not thread-local) to match the sibling contour/triad
/// parameters; generation is single-threaded and <see cref="BeginScope"/>
/// save/restores them per unit. Defaults are behavior-preserving: no pitch
/// decoration, full rhythmic differentiation.</para>
/// </summary>
public static class TenorOrnamentationParameters
{
    private static double _pitchDensity;       // default 0.0 — plain tenor
    private static double _rhythmStrength = 1.0; // default 1.0 — full regime differentiation

    /// <summary>Tenor pitch-ornamentation density for the unit currently generating, [0,1].</summary>
    public static double PitchDensity
    {
        get => _pitchDensity;
        set => _pitchDensity = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>Tenor rhythm-ornamentation strength for the unit currently generating, [0,1].</summary>
    public static double RhythmStrength
    {
        get => _rhythmStrength;
        set => _rhythmStrength = Math.Clamp(value, 0.0, 1.0);
    }

    /// <summary>
    /// Sets the active per-unit tenor ornamentation values and returns a disposable that
    /// restores the prior values on dispose. Wrap a unit's generation in
    /// <c>using (TenorOrnamentationParameters.BeginScope(pitch, rhythm)) { ... }</c>.
    /// </summary>
    public static IDisposable BeginScope(double pitchDensity, double rhythmStrength)
        => new Scope(pitchDensity, rhythmStrength);

    private sealed class Scope : IDisposable
    {
        private readonly double _savedPitch;
        private readonly double _savedRhythm;
        private bool _disposed;

        public Scope(double pitchDensity, double rhythmStrength)
        {
            _savedPitch = _pitchDensity;
            _savedRhythm = _rhythmStrength;
            PitchDensity = pitchDensity;
            RhythmStrength = rhythmStrength;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _pitchDensity = _savedPitch;
            _rhythmStrength = _savedRhythm;
        }
    }
}
