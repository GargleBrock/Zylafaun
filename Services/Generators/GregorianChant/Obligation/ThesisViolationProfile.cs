using System;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// The statistical character of thesis-violation across a chant unit's phrases
/// (ArsisThesis_DimensionalDials.md §10). The arsis/thesis inverse coupling is a
/// <i>tunable preference rule</i>; the thesis may violate it for expressive effect.
/// Violation is an <b>among-phrases distribution</b> — NOT a per-phrase magnitude — so
/// this is authored at the suite (default) and the chant unit (override), never at the
/// phrase or word: a single phrase is one sample, not a population.
///
/// <para>Immutable, value-equal, deterministically serialised. Stored and cascaded
/// (suite → unit); not yet consumed by the generator.</para>
/// </summary>
public sealed record ThesisViolationProfile
{
    /// <summary>
    /// <c>[0,1]</c> — the statistical rate at which a phrase's thesis violates the
    /// inverse coupling, across the unit's phrases. <c>0</c> = never (the thesis always
    /// honours the coupling); <c>1</c> = maximal. Seeded, so the same seed + the same
    /// rate selects the same phrases.
    /// </summary>
    public double Rate { get; init; }

    /// <summary>
    /// The per-dimension sculpt of a violation: how much each of the seven dimensions
    /// participates when the thesis departs (and, read inversely, each dimension's
    /// coupling preference). A violation is sculptable across the abstractions, not
    /// monolithic. Defaults to <see cref="ViolationSculpt.Neutral"/> (no participation).
    /// </summary>
    public ViolationSculpt Sculpt { get; init; } = ViolationSculpt.Neutral;

    /// <summary>
    /// Neutral profile — no violation (<see cref="Rate"/> 0), empty sculpt. The
    /// behaviour-preserving default (nothing violates today).
    /// </summary>
    public static readonly ThesisViolationProfile Neutral = new();

    /// <summary>A copy with the rate and every sculpt weight clamped to range.</summary>
    public ThesisViolationProfile Clamped() => new()
    {
        Rate = Math.Clamp(Rate, 0.0, 1.0),
        Sculpt = Sculpt.Clamped(),
    };

    /// <summary>
    /// Resolves the suite→unit cascade: the unit's override if it has one, else the
    /// suite default. Phrase and word do not participate — this control floors at the
    /// unit because it is an among-phrases statistic.
    /// </summary>
    public static ThesisViolationProfile Resolve(
        ThesisViolationProfile suiteDefault, ThesisViolationProfile? unitOverride)
        => unitOverride ?? suiteDefault;
}
