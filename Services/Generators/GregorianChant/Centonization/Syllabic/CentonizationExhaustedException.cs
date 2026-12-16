using System;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// Direction of a syllable-level corpus scan.
/// </summary>
public enum SyllableSearchDirection
{
    /// <summary>Head is known; scan forward from the entry point looking for a slice that starts on the known head.</summary>
    Forward,

    /// <summary>Tail is known; scan backward from the entry point looking for a slice that ends on the known tail.</summary>
    Reverse,

    /// <summary>Both ends are known; assemble forward + reverse halves that meet within tolerance.</summary>
    Bisect
}

/// <summary>
/// Raised when the syllable-driven centonizer cannot find a corpus slice
/// satisfying the requested constraints after exhausting its search budget.
///
/// Per the trial design, the surrounding pipeline currently treats this as a
/// hard error (visible flag in logs) rather than silently degrading. A future
/// stochastic-fallback path will catch this and synthesize a slice instead;
/// the carried context fields are intentionally rich so that fallback can
/// re-attempt without reconstructing the request.
/// </summary>
public sealed class CentonizationExhaustedException : Exception
{
    public int Mode { get; }
    public SyllableSearchDirection Direction { get; }
    public int? KnownHeadDegree { get; }
    public int? KnownTailDegree { get; }
    public int MinLength { get; }
    public int MaxLength { get; }
    public int AttemptsTried { get; }

    public CentonizationExhaustedException(
        int mode,
        SyllableSearchDirection direction,
        int? knownHeadDegree,
        int? knownTailDegree,
        int minLength,
        int maxLength,
        int attemptsTried,
        string? extraContext = null)
        : base(BuildMessage(mode, direction, knownHeadDegree, knownTailDegree, minLength, maxLength, attemptsTried, extraContext))
    {
        Mode = mode;
        Direction = direction;
        KnownHeadDegree = knownHeadDegree;
        KnownTailDegree = knownTailDegree;
        MinLength = minLength;
        MaxLength = maxLength;
        AttemptsTried = attemptsTried;
    }

    private static string BuildMessage(
        int mode,
        SyllableSearchDirection direction,
        int? head,
        int? tail,
        int minLen,
        int maxLen,
        int attempts,
        string? extra)
    {
        string headStr = head.HasValue ? head.Value.ToString() : "?";
        string tailStr = tail.HasValue ? tail.Value.ToString() : "?";
        string baseMsg =
            $"Syllabic centonization exhausted: mode={mode} dir={direction} " +
            $"head={headStr} tail={tailStr} length=[{minLen}..{maxLen}] attempts={attempts}.";
        return extra is null ? baseMsg : baseMsg + " " + extra;
    }
}
