using System;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>
    /// The whole-sonority arm of the acceptance predicate (rulings C9-16/20/25):
    /// a tension oracle over the complete set of sounding pitches at one onset,
    /// its leave-one-out companion for attributing an excess to one tone, and
    /// the stable limit. (C9-16's span-level numeric budget was REMOVED at the
    /// user's order 2026-08-02 — see the C9-16 amendment in RULINGS.md; the
    /// per-phrase tension totals are still accumulated and reported.)
    ///
    /// Deliberately made of plain delegates so the engine never references the
    /// harmonic-analyzer types — the composing layer supplies the real oracle
    /// (SonorityTensionOracle over a DissonanceProfile asset) and tests supply
    /// stubs. Both delegates must be pure and single-threaded (the analyzer's
    /// tables are static).
    /// </summary>
    /// <param name="Tension">Complete sounding-pitch set → total tension.</param>
    /// <param name="TensionWithout">Same set with the element at the given
    /// index removed → total tension (the leave-one-out attribution probe).</param>
    /// <param name="Limit">Ruling C9-25: the limit for a STABLE sonority
    /// (8.2 under the default analyzer). A sonority above it is acceptable only
    /// pending a proper resolution of the tone producing the excess.</param>
    /// <remarks>A per-tone-count ceiling (<c>LimitForCardinality</c>, 2026-08-04)
    /// stood here until 2026-08-06 and was removed at the user's order. It could
    /// never differ from <paramref name="Limit"/>: under the D49 stacked-over-
    /// lowest reading every voicing of a major or minor triad measures its
    /// inversion's value whatever the tone count, spacing or doubling — measured
    /// exhaustively in ISS-134 (ISSUES_RESOLVED.md).</remarks>
    /// <summary>The tension of a complete sounding-pitch set. A span since
    /// 2026-11-06, so the engine's set can live on the stack; an array
    /// converts to it.</summary>
    public delegate double SonorityTension(ReadOnlySpan<int> pitches);

    /// <summary>The same set with the element at <paramref name="dropIndex"/>
    /// removed.</summary>
    public delegate double SonorityTensionWithout(ReadOnlySpan<int> pitches, int dropIndex);

    public sealed record SonorityPolicy(
        SonorityTension Tension,
        SonorityTensionWithout TensionWithout,
        double Limit);
}
