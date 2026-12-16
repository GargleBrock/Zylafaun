using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests.GregorianChant;

public class ModalIncipitProfileAnalyzerTests
{
    // ═══════════════════════════════════════════════════════════════
    //  Pearson Correlation Tests
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void PearsonCorrelation_IdenticalDistributions_ReturnsOne()
    {
        var dist = new Dictionary<int, double> { [0] = 0.5, [4] = 0.3, [2] = 0.2 };

        double r = ModalIncipitProfileAnalyzer.PearsonCorrelation(dist, dist);

        Assert.InRange(r, 0.99, 1.01);
    }

    [Fact]
    public void PearsonCorrelation_DisjointDistributions_ReturnsNegative()
    {
        // One distribution has mass at 0,1; other has mass at 4,5
        var a = new Dictionary<int, double> { [0] = 0.6, [1] = 0.4, [4] = 0.0, [5] = 0.0 };
        var b = new Dictionary<int, double> { [0] = 0.0, [1] = 0.0, [4] = 0.6, [5] = 0.4 };

        double r = ModalIncipitProfileAnalyzer.PearsonCorrelation(a, b);

        Assert.True(r < 0, $"Expected negative correlation, got {r}");
    }

    [Fact]
    public void PearsonCorrelation_EmptyOrSingleKey_ReturnsZero()
    {
        var a = new Dictionary<int, double> { [0] = 1.0 };
        var b = new Dictionary<int, double> { [0] = 1.0 };

        double r = ModalIncipitProfileAnalyzer.PearsonCorrelation(a, b);

        Assert.Equal(0, r);
    }

    // ═══════════════════════════════════════════════════════════════
    //  ScorePartialIncipit Tests
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ScorePartialIncipit_EmptyIncipit_ReturnsZeroCorrelation()
    {
        var profiles = BuildSimpleProfiles();

        var score = ModalIncipitProfileAnalyzer.ScorePartialIncipit(
            Array.Empty<int>(), targetMode: 1, profiles);

        Assert.Equal(0, score.Correlation);
        Assert.False(score.IsLockedIn);
    }

    [Fact]
    public void ScorePartialIncipit_MatchingDegrees_ReturnsPositiveCorrelation()
    {
        var profiles = BuildSimpleProfiles();

        // Mode 1 (Dorian) should favor degrees around 0, 4 (final and dominant)
        int[] incipit = [0, 4, 2, 0, 4, 2, 0];

        var score = ModalIncipitProfileAnalyzer.ScorePartialIncipit(
            incipit, targetMode: 1, profiles);

        Assert.True(score.Correlation > 0, $"Expected positive correlation, got {score.Correlation}");
        Assert.Equal(7, score.WindowSize);
    }

    // ═══════════════════════════════════════════════════════════════
    //  EvaluateCandidateDegree Tests
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EvaluateCandidateDegree_StrongProfileDegree_ReturnsPositiveImprovement()
    {
        var profiles = BuildSimpleProfiles();
        int[] partial = [0]; // started on final

        // Adding degree 4 (dominant of mode 1) should improve correlation
        // vs adding degree 6 (less characteristic)
        double improveDominant = ModalIncipitProfileAnalyzer.EvaluateCandidateDegree(
            partial, candidateDegree: 4, targetMode: 1, profiles);
        double improveOther = ModalIncipitProfileAnalyzer.EvaluateCandidateDegree(
            partial, candidateDegree: 6, targetMode: 1, profiles);

        // Dominant should be at least as good (usually better) than a non-characteristic degree
        Assert.True(improveDominant >= improveOther,
            $"Expected dominant improvement ({improveDominant}) >= other ({improveOther})");
    }

    [Fact]
    public void EvaluateCandidateDegree_NoProfiles_ReturnsZero()
    {
        var emptyProfiles = ImmutableDictionary<int, ModalIncipitProfile>.Empty;
        int[] partial = [0, 2];

        double result = ModalIncipitProfileAnalyzer.EvaluateCandidateDegree(
            partial, candidateDegree: 4, targetMode: 1, emptyProfiles);

        Assert.Equal(0, result);
    }

    // ═══════════════════════════════════════════════════════════════
    //  Focused Analyzer Tests
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void BuildConfusionPriorityModes_ReturnsMostCorrelatedRivalsFirst()
    {
        var profiles = BuildSimpleProfiles();

        var rivals = ModalIncipitProfileAnalyzer.BuildConfusionPriorityModes(profiles, maxCompetitors: 1);

        Assert.Equal(3, rivals[1][0]);
        Assert.Equal(1, rivals[3][0]);
    }

    // ═══════════════════════════════════════════════════════════════
    //  Helper: Build simple synthetic profiles for testing
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Creates minimal synthetic profiles for modes 1 and 3 with distinct
    /// pitch-class distributions, suitable for unit testing.
    /// </summary>
    private static ImmutableDictionary<int, ModalIncipitProfile> BuildSimpleProfiles()
    {
        // Mode 1 (Dorian): emphasizes degrees 0 (D), 4 (A), 2 (F)
        var mode1Profile = new ModalIncipitProfile(
            Mode: 1,
            ReferencePitchProfile: new Dictionary<int, double>
            {
                [0] = 0.30, [1] = 0.05, [2] = 0.15, [3] = 0.08,
                [4] = 0.25, [5] = 0.10, [6] = 0.07
            }.ToImmutableDictionary(),
            ConfidenceCurve: [0.3, 0.5, 0.6, 0.7, 0.8, 0.85, 0.9],
            LockInWindowSize: 5,
            LockInThreshold: 0.8,
            CorpusEntryCount: 100,
            IncipitWindowDegreeDistribution: new Dictionary<int, double>
            {
                [0] = 0.35, [4] = 0.25, [2] = 0.20, [1] = 0.10, [3] = 0.10
            }.ToImmutableDictionary());

        // Mode 3 (Phrygian): emphasizes degrees 0 (E), 5 (C), 3 (A)
        var mode3Profile = new ModalIncipitProfile(
            Mode: 3,
            ReferencePitchProfile: new Dictionary<int, double>
            {
                [0] = 0.25, [1] = 0.05, [2] = 0.08, [3] = 0.20,
                [4] = 0.07, [5] = 0.28, [6] = 0.07
            }.ToImmutableDictionary(),
            ConfidenceCurve: [0.2, 0.4, 0.55, 0.65, 0.75, 0.82, 0.88],
            LockInWindowSize: 6,
            LockInThreshold: 0.8,
            CorpusEntryCount: 80,
            IncipitWindowDegreeDistribution: new Dictionary<int, double>
            {
                [0] = 0.30, [5] = 0.25, [3] = 0.20, [2] = 0.15, [4] = 0.10
            }.ToImmutableDictionary());

        return new Dictionary<int, ModalIncipitProfile>
        {
            [1] = mode1Profile,
            [3] = mode3Profile
        }.ToImmutableDictionary();
    }
}
