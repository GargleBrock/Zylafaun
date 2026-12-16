using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests;

public class ScoringModelIncipitTests
{
    [Fact]
    public void ScoreCandidate_WhenIncipitAlreadyLockedIn_StopsIncipitSpecificScoring()
    {
        var scorer = new ScoringModel(
            ModePresets.Phrygian,
            LeapPolicy.CreateSoftMode(),
            ScoringWeights.CreateDefault(),
            BuildProfiles());

        var context = new StochasticChantPitchContext
        {
            History = new List<int> { 0 },
            PhraseStartIndex = 0,
            IncipitWindowSize = 7,
            IncipitLockedIn = true
        };

        var scored = scorer.ScoreCandidate(1, context);

        Assert.False(scored.Features.ContainsKey("ModalClarity"));
        Assert.False(scored.Features.ContainsKey("CharacteristicIncipit"));
        Assert.False(scored.Features.ContainsKey("AmbitusIdentity"));
    }

    [Fact]
    public void ScoreCandidate_WhenPastIncipitTimeout_StopsIncipitSpecificScoring()
    {
        var scorer = new ScoringModel(
            ModePresets.Phrygian,
            LeapPolicy.CreateSoftMode(),
            ScoringWeights.CreateDefault(),
            BuildProfiles());

        var context = new StochasticChantPitchContext
        {
            History = new List<int> { 0, 1, 2, 3, 2, 1, 0 },
            PhraseStartIndex = 0,
            IncipitWindowSize = 7,
            IncipitLockedIn = false
        };

        var scored = scorer.ScoreCandidate(1, context);

        Assert.False(scored.Features.ContainsKey("ModalClarity"));
        Assert.False(scored.Features.ContainsKey("CharacteristicIncipit"));
        Assert.False(scored.Features.ContainsKey("AmbitusIdentity"));
    }

    [Fact]
    public void ScoreCandidate_ModeThreeEarlyIncipit_AddsCharacteristicBoostForFinalAndSemitoneAbove()
    {
        var scorer = new ScoringModel(
            ModePresets.Phrygian,
            LeapPolicy.CreateSoftMode(),
            ScoringWeights.CreateDefault(),
            BuildProfiles());

        var context = new StochasticChantPitchContext
        {
            History = new List<int> { 0 },
            PhraseStartIndex = 0,
            IncipitWindowSize = 7,
            IncipitLockedIn = false
        };

        var finalCandidate = scorer.ScoreCandidate(0, context);
        var semitoneCandidate = scorer.ScoreCandidate(1, context);
        var unrelatedCandidate = scorer.ScoreCandidate(6, context);

        Assert.True(finalCandidate.Features.TryGetValue("CharacteristicIncipit", out var finalBoost) && finalBoost > 0);
        Assert.True(semitoneCandidate.Features.TryGetValue("CharacteristicIncipit", out var semitoneBoost) && semitoneBoost > 0);
        Assert.True(!unrelatedCandidate.Features.TryGetValue("CharacteristicIncipit", out var unrelatedBoost) || unrelatedBoost <= 0);
    }

    [Fact]
    public void ScoreCandidate_WhenCandidateSupportsConfusableRival_AddsConfusionPenalty()
    {
        var mode = new ModeProfile
        {
            ModeName = "Test Mode 1",
            ModeNumber = 1,
            IsAuthentic = true,
            Final = 0,
            Dominant = 4,
            AmbitusLow = -2,
            AmbitusHigh = 8,
            IncipitLockInWindowSize = 5,
            ConfusionPriorityModes = new List<int> { 2 },
            FinalApproachPatterns = new List<CadencePattern> { BuiltInCadencePatterns.DirectToFinal }
        };

        var scorer = new ScoringModel(
            mode,
            LeapPolicy.CreateSoftMode(),
            ScoringWeights.CreateDefault(),
            BuildConfusionProfiles());

        var context = new StochasticChantPitchContext
        {
            History = new List<int> { 0 },
            PhraseStartIndex = 0,
            IncipitWindowSize = 5,
            IncipitLockedIn = false
        };

        var ambiguousCandidate = scorer.ScoreCandidate(4, context);
        var separatingCandidate = scorer.ScoreCandidate(0, context);

        Assert.True(ambiguousCandidate.Features.TryGetValue("ConfusionAvoidance", out var ambiguousPenalty));
        Assert.True(separatingCandidate.Features.TryGetValue("ConfusionAvoidance", out var separatingPenalty));
        Assert.True(ambiguousPenalty < separatingPenalty,
            $"Expected ambiguous candidate penalty ({ambiguousPenalty}) to be more negative than separating candidate ({separatingPenalty}).");
    }

    private static ImmutableDictionary<int, ModalIncipitProfile> BuildProfiles()
    {
        return new Dictionary<int, ModalIncipitProfile>
        {
            [3] = new ModalIncipitProfile(
                Mode: 3,
                ReferencePitchProfile: new Dictionary<int, double>
                {
                    [0] = 0.25,
                    [1] = 0.16,
                    [2] = 0.18,
                    [3] = 0.14,
                    [5] = 0.17,
                    [6] = 0.10
                }.ToImmutableDictionary(),
                ConfidenceCurve: [0.3, 0.5, 0.7, 0.82],
                LockInWindowSize: 7,
                LockInThreshold: 0.8,
                CorpusEntryCount: 74,
                IncipitWindowDegreeDistribution: new Dictionary<int, double>
                {
                    [0] = 0.151,
                    [1] = 0.118,
                    [2] = 0.195,
                    [3] = 0.172
                }.ToImmutableDictionary())
        }.ToImmutableDictionary();
    }

    private static ImmutableDictionary<int, ModalIncipitProfile> BuildConfusionProfiles()
    {
        return new Dictionary<int, ModalIncipitProfile>
        {
            [1] = new ModalIncipitProfile(
                Mode: 1,
                ReferencePitchProfile: new Dictionary<int, double>
                {
                    [0] = 0.70,
                    [1] = 0.10,
                    [4] = 0.20
                }.ToImmutableDictionary(),
                ConfidenceCurve: [0.2, 0.4, 0.7],
                LockInWindowSize: 5,
                LockInThreshold: 0.8,
                CorpusEntryCount: 50,
                IncipitWindowDegreeDistribution: new Dictionary<int, double>
                {
                    [0] = 0.60,
                    [4] = 0.20,
                    [1] = 0.20
                }.ToImmutableDictionary()),
            [2] = new ModalIncipitProfile(
                Mode: 2,
                ReferencePitchProfile: new Dictionary<int, double>
                {
                    [0] = 0.20,
                    [1] = 0.10,
                    [4] = 0.70
                }.ToImmutableDictionary(),
                ConfidenceCurve: [0.2, 0.4, 0.7],
                LockInWindowSize: 5,
                LockInThreshold: 0.8,
                CorpusEntryCount: 50,
                IncipitWindowDegreeDistribution: new Dictionary<int, double>
                {
                    [4] = 0.60,
                    [0] = 0.20,
                    [1] = 0.20
                }.ToImmutableDictionary())
        }.ToImmutableDictionary();
    }
}
