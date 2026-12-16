using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests;

/// <summary>
/// Trial-coverage tests for the new syllable-driven centonization path
/// (<see cref="CorpusSyllableScanner"/>, <see cref="SyllabicCentonizer"/>,
/// <see cref="InitialNoteHeuristic"/>). The scanner is exercised against a
/// synthetic single-melody corpus whose Volpiano dash pattern produces a
/// known admissible-boundary set; the heuristic is exercised against a
/// hand-built <see cref="ModalIncipitProfile"/> with a single-degree
/// distribution so the pick is forced.
///
/// TRIAL: 2025-12-09 syllabic-centonization-tests
/// These tests pin the current behavior of the trial path. If the scanner
/// rules change (boundary threshold, length-range semantics, attempt budget)
/// the assertions here will need to move with them.
/// </summary>
public class SyllabicCentonizationTests
{
    // Synthetic Volpiano with a deliberate dash pattern.
    //
    //   "1--" (clef, content starts at index 3)
    //   "f"        idx 3   pitch 0   leading dashes = 0  (first pitch, admissible by convention)
    //   "-"        idx 4
    //   "g"        idx 5   pitch 1   leading dashes = 1  (intra-neume)
    //   "--"       idx 6..7
    //   "h"        idx 8   pitch 2   leading dashes = 2  (syllable boundary, admissible)
    //   "-"        idx 9
    //   "j"        idx 10  pitch 3   leading dashes = 1
    //   "---"      idx 11..13
    //   "k"        idx 14  pitch 4   leading dashes = 3  (word boundary, admissible)
    //   "--"       idx 15..16
    //   "l"        idx 17  pitch 5   leading dashes = 2  (admissible)
    //
    // ⇒ admissible boundary positions = {0, 2, 4, 5} plus pitch-count (= 6)
    //   as the implicit melody-end boundary.
    private const string SyntheticRaw = "1--f-g--h-j---k--l";

    private static readonly ImmutableArray<int> SyntheticDegrees =
        ImmutableArray.Create(0, 2, 4, 6, 8, 10);

    private static CantusMelodyCorpusIndex BuildSingleMelodyCorpus(int mode = 1)
    {
        var entry = new CantusMelodyEntry(
            MelodyId: $"trial-syllabic-{Guid.NewGuid():N}",
            Genre: "A",
            Mode: mode,
            Raw: SyntheticRaw,
            RelativeSteps: SyntheticDegrees);
        var corpus = new CantusMelodyCorpus(
            Source: "trial",
            License: "test",
            Melodies: ImmutableArray.Create(entry));
        return new CantusMelodyCorpusIndex(corpus);
    }

    [Fact]
    public void ScanForward_StartsOnSyllableBoundary_AndEndsOnSyllableBoundary()
    {
        var scanner = new CorpusSyllableScanner(BuildSingleMelodyCorpus());
        var rng = new Random(42);

        // Head=4 sits at pitch index 2 (admissible). Length range [2,3] should
        // produce slice [2,4) of length 2 ending at admissible boundary 4.
        var slice = scanner.ScanForward(
            mode: 1,
            knownHeadDegree: 4,
            minLength: 2,
            maxLength: 3,
            joinTolerance: 0,
            rng: rng);

        Assert.Equal(2, slice.PitchStartIndex);
        Assert.Equal(4, slice.PitchEndIndex);
        Assert.Equal(4, slice.HeadDegree);
        Assert.Equal(6, slice.TailDegree);
        // First pitch's leading-dash count is recorded as part of the slice.
        Assert.Equal(2, slice.LeadingDashCounts[0]);
    }

    [Fact]
    public void ScanReverse_EndsOnAdmissibleBoundary_AndStartsOnAdmissibleBoundary()
    {
        var scanner = new CorpusSyllableScanner(BuildSingleMelodyCorpus());
        var rng = new Random(42);

        // Tail=8 sits at pitch index 4. The exclusive end e=5 is admissible
        // (dash count 2). Latest admissible start in [1, 3] is index 2.
        var slice = scanner.ScanReverse(
            mode: 1,
            knownTailDegree: 8,
            minLength: 2,
            maxLength: 4,
            joinTolerance: 0,
            rng: rng);

        Assert.Equal(2, slice.PitchStartIndex);
        Assert.Equal(5, slice.PitchEndIndex);
        Assert.Equal(4, slice.HeadDegree);
        Assert.Equal(8, slice.TailDegree);
    }

    [Fact]
    public void ScanForward_RespectsJoinTolerance()
    {
        var scanner = new CorpusSyllableScanner(BuildSingleMelodyCorpus());
        var rng = new Random(42);

        // Head=5 is no degree in the melody. With tol=0 this would exhaust;
        // with tol=1 it should match degree 4 at index 2.
        var slice = scanner.ScanForward(
            mode: 1,
            knownHeadDegree: 5,
            minLength: 2,
            maxLength: 3,
            joinTolerance: 1,
            rng: rng);

        Assert.Equal(4, slice.HeadDegree);
    }

    [Fact]
    public void ScanForward_ThrowsCentonizationExhaustedException_WhenNoMatch()
    {
        var scanner = new CorpusSyllableScanner(BuildSingleMelodyCorpus());
        var rng = new Random(42);

        // Degree 99 does not appear; tol=0 forces exhaustion.
        var ex = Assert.Throws<CentonizationExhaustedException>(() =>
            scanner.ScanForward(
                mode: 1,
                knownHeadDegree: 99,
                minLength: 2,
                maxLength: 3,
                joinTolerance: 0,
                rng: rng,
                maxAttempts: 8));

        Assert.Equal(1, ex.Mode);
        Assert.Equal(SyllableSearchDirection.Forward, ex.Direction);
        Assert.Equal(99, ex.KnownHeadDegree);
        Assert.Null(ex.KnownTailDegree);
    }

    [Fact]
    public void ScanForward_ThrowsCentonizationExhaustedException_OnEmptyModePool()
    {
        // Mode 2 pool is empty in this corpus.
        var scanner = new CorpusSyllableScanner(BuildSingleMelodyCorpus(mode: 1));
        var rng = new Random(42);

        var ex = Assert.Throws<CentonizationExhaustedException>(() =>
            scanner.ScanForward(
                mode: 2,
                knownHeadDegree: 0,
                minLength: 2,
                maxLength: 3,
                joinTolerance: 0,
                rng: rng));

        Assert.Equal(2, ex.Mode);
        Assert.Equal(0, ex.AttemptsTried);
    }

    [Fact]
    public void SyllabicCentonizer_HeadOnlyRequest_DispatchesForward()
    {
        var centonizer = new SyllabicCentonizer(new CorpusSyllableScanner(BuildSingleMelodyCorpus()));
        var rng = new Random(42);

        var result = centonizer.BuildWord(
            new WordRequest(
                Mode: 1,
                HeadDegree: 4,
                TailDegree: null,
                MinSyllableLength: 2,
                MaxSyllableLength: 3,
                JoinTolerance: 0,
                MaxSyllables: 4),
            rng);

        Assert.Single(result.Syllables);
        Assert.Equal(4, result.Syllables[0].HeadDegree);
    }

    [Fact]
    public void SyllabicCentonizer_TailOnlyRequest_DispatchesReverse()
    {
        var centonizer = new SyllabicCentonizer(new CorpusSyllableScanner(BuildSingleMelodyCorpus()));
        var rng = new Random(42);

        var result = centonizer.BuildWord(
            new WordRequest(
                Mode: 1,
                HeadDegree: null,
                TailDegree: 8,
                MinSyllableLength: 2,
                MaxSyllableLength: 4,
                JoinTolerance: 0,
                MaxSyllables: 4),
            rng);

        Assert.Single(result.Syllables);
        Assert.Equal(8, result.Syllables[0].TailDegree);
    }

    [Fact]
    public void SyllabicCentonizer_RequiresAtLeastOneEnd()
    {
        var centonizer = new SyllabicCentonizer(new CorpusSyllableScanner(BuildSingleMelodyCorpus()));
        Assert.Throws<ArgumentException>(() =>
            centonizer.BuildWord(
                new WordRequest(
                    Mode: 1,
                    HeadDegree: null,
                    TailDegree: null,
                    MinSyllableLength: 2,
                    MaxSyllableLength: 3,
                    JoinTolerance: 0,
                    MaxSyllables: 4),
                new Random(0)));
    }

    [Fact]
    public void InitialNoteHeuristic_PickInitium_RespectsConstraintAndProfile()
    {
        // Intonation entry constraint = SubFinalis = (-2, 0). Profile with
        // mass concentrated entirely on degree 0 must yield 0.
        var profile = new ModalIncipitProfile(
            Mode: 1,
            ReferencePitchProfile: ImmutableDictionary<int, double>.Empty,
            ConfidenceCurve: ImmutableArray<double>.Empty,
            LockInWindowSize: 0,
            LockInThreshold: 0.0,
            CorpusEntryCount: 0,
            IncipitWindowDegreeDistribution:
                new Dictionary<int, double> { { 0, 1.0 } }.ToImmutableDictionary());

        var rng = new Random(1);
        for (int i = 0; i < 16; i++)
        {
            int pick = InitialNoteHeuristic.PickInitium(
                mode: 1,
                phraseType: PhraseTypeKind.Intonation,
                incipitProfile: profile,
                rng: rng);
            Assert.Equal(0, pick);
        }
    }

    [Fact]
    public void InitialNoteHeuristic_FallsBackToUniform_WhenProfileMissesConstraintRange()
    {
        // Profile mass is on degrees outside SubFinalis (-2..0). The composer
        // must fall back to a uniform pick over the constraint range.
        var profile = new ModalIncipitProfile(
            Mode: 1,
            ReferencePitchProfile: ImmutableDictionary<int, double>.Empty,
            ConfidenceCurve: ImmutableArray<double>.Empty,
            LockInWindowSize: 0,
            LockInThreshold: 0.0,
            CorpusEntryCount: 0,
            IncipitWindowDegreeDistribution:
                new Dictionary<int, double> { { 7, 1.0 }, { 9, 1.0 } }.ToImmutableDictionary());

        var rng = new Random(7);
        for (int i = 0; i < 64; i++)
        {
            int pick = InitialNoteHeuristic.PickInitium(
                mode: 1,
                phraseType: PhraseTypeKind.Intonation,
                incipitProfile: profile,
                rng: rng);
            Assert.InRange(pick, -2, 0);
        }
    }

    [Fact]
    public void InitialNoteHeuristic_IsReproducibleUnderSameSeed()
    {
        var profile = new ModalIncipitProfile(
            Mode: 1,
            ReferencePitchProfile: ImmutableDictionary<int, double>.Empty,
            ConfidenceCurve: ImmutableArray<double>.Empty,
            LockInWindowSize: 0,
            LockInThreshold: 0.0,
            CorpusEntryCount: 0,
            IncipitWindowDegreeDistribution: ImmutableDictionary<int, double>.Empty);

        var a = new Random(2025);
        var b = new Random(2025);
        for (int i = 0; i < 32; i++)
        {
            int pa = InitialNoteHeuristic.PickInitium(1, PhraseTypeKind.Intonation, profile, a);
            int pb = InitialNoteHeuristic.PickInitium(1, PhraseTypeKind.Intonation, profile, b);
            Assert.Equal(pa, pb);
        }
    }
}
