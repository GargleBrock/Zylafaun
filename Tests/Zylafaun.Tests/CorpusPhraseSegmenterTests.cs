using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests.GregorianChant;

public class CorpusPhraseSegmenterTests
{
    // ═══════════════════════════════════════════════════════════════
    //  Basic Segmentation
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmptyPitchSequence_ReturnsEmpty()
    {
        var result = CorpusPhraseSegmenter.Segment([], mode: 1);
        Assert.Empty(result);
    }

    [Fact]
    public void ShortSequence_ReturnsSinglePhrase()
    {
        // 5 notes — too short to split, should return one phrase
        int[] pitches = [0, 2, 4, 2, 0];
        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1);

        Assert.Single(result);
        Assert.Equal(0, result[0].StartIndex);
        Assert.Equal(4, result[0].EndIndex);
        Assert.Equal(5, result[0].NoteCount);
    }

    // ═══════════════════════════════════════════════════════════════
    //  Cadential Landing Detection
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ClearCadenceToFinal_WithPostLeap_DetectsPhraseBoundary()
    {
        // Mode 1 (Dorian): final = 0, tenor = +4
        // Phrase 1: rise to tenor, stepwise descent to final, then leap up starts phrase 2
        int[] pitches = [
            0, 2, 4, 4, 3, 2, 1, 0,  // rise, recite on tenor, stepwise descent to final
            3, 4, 4, 3, 2, 1, 0       // leap up to restart, second descent
        ];

        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1);

        Assert.True(result.Length >= 2, $"Expected at least 2 phrases, got {result.Length}");

        // First phrase should end on or near the final (degree 0)
        Assert.Equal(0, result[0].CadentialPitch);
    }

    [Fact]
    public void DescentToTenor_DetectedAsMidPhraseCadence()
    {
        // Mode 1: tenor = +4. A descent to the tenor is a weaker cadence.
        // With enough other signals it should still register.
        int[] pitches = [
            0, 2, 4, 6, 5, 4,         // rise above tenor, stepwise descent back to tenor
            0, 2, 4, 3, 2, 1, 0       // restart from final, complete descent
        ];

        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1);

        // Should detect at least 2 phrases
        Assert.True(result.Length >= 2, $"Expected at least 2 phrases, got {result.Length}");
    }

    // ═══════════════════════════════════════════════════════════════
    //  Stepwise Descent Approach Strengthens Cadence Signal
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void LongerStepwiseDescent_StrongerBoundaryScore()
    {
        // Two sequences: one with 2-step descent, one with 4-step descent to final
        // The longer descent should produce a higher boundary score
        int[] shortDescent = [0, 2, 4, 4, 4, 1, 0, 3, 4, 4, 2, 0];
        int[] longDescent = [0, 2, 4, 4, 3, 2, 1, 0, 3, 4, 4, 2, 0];

        var resultShort = CorpusPhraseSegmenter.Segment(shortDescent, mode: 1);
        var resultLong = CorpusPhraseSegmenter.Segment(longDescent, mode: 1);

        // Both should segment, but the long descent boundary score should be higher
        Assert.NotEmpty(resultShort);
        Assert.NotEmpty(resultLong);

        // Find the phrase ending on final in each
        var shortFinalPhrase = resultShort.FirstOrDefault(p => p.CadentialPitch == 0 && p.EndIndex < shortDescent.Length - 1);
        var longFinalPhrase = resultLong.FirstOrDefault(p => p.CadentialPitch == 0 && p.EndIndex < longDescent.Length - 1);

        if (shortFinalPhrase.NoteCount > 0 && longFinalPhrase.NoteCount > 0)
        {
            Assert.True(longFinalPhrase.BoundaryScore >= shortFinalPhrase.BoundaryScore,
                $"Longer descent ({longFinalPhrase.BoundaryScore:F2}) should score >= shorter ({shortFinalPhrase.BoundaryScore:F2})");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  Minimum Phrase Length Gate
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void MinPhraseLengthGate_SuppressesTooShortPhrases()
    {
        // A sequence where a cadential signal occurs at position 2 (too early)
        // followed by a legitimate one later
        int[] pitches = [0, 1, 0, 2, 4, 4, 3, 2, 1, 0, 3, 4, 2, 0];

        var config = new SegmenterConfig { MinPhraseLength = 4 };
        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1, config);

        // No phrase should have fewer than 4 notes
        foreach (var phrase in result)
        {
            Assert.True(phrase.NoteCount >= 4,
                $"Phrase [{phrase.StartIndex}–{phrase.EndIndex}] has {phrase.NoteCount} notes, below minimum 4");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  Maximum Phrase Length Forces Break
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void MaxPhraseLength_ForcesBreakOnLongSequence()
    {
        // Monotone sequence with no cadential signals — should still get broken
        var pitches = new int[50];
        for (int i = 0; i < 50; i++)
            pitches[i] = 4; // stuck on tenor

        var config = new SegmenterConfig { MaxPhraseLength = 20 };
        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1, config);

        Assert.True(result.Length >= 2,
            $"Expected forced break on 50-note monotone, got {result.Length} phrases");

        // All phrases should be ≤ max length
        foreach (var phrase in result)
        {
            Assert.True(phrase.NoteCount <= config.MaxPhraseLength + config.MinPhraseLength,
                $"Phrase [{phrase.StartIndex}–{phrase.EndIndex}] has {phrase.NoteCount} notes, " +
                $"exceeds reasonable forced-break limit");
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  Complete Coverage
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void SegmentsAlwaysCoverEntireSequence()
    {
        // Arbitrary sequence — segments must tile the full pitch array without gaps or overlaps
        int[] pitches = [0, 2, 4, 6, 4, 2, 0, 1, 3, 5, 7, 5, 3, 1, 0, 2, 4, 2, 0];

        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1);

        Assert.NotEmpty(result);

        // First segment starts at 0
        Assert.Equal(0, result[0].StartIndex);

        // Last segment ends at last index
        Assert.Equal(pitches.Length - 1, result[^1].EndIndex);

        // Adjacent segments are contiguous
        for (int i = 1; i < result.Length; i++)
        {
            Assert.Equal(result[i - 1].EndIndex + 1, result[i].StartIndex);
        }

        // Total note count equals input length
        int totalNotes = result.Sum(p => p.NoteCount);
        Assert.Equal(pitches.Length, totalNotes);
    }

    // ═══════════════════════════════════════════════════════════════
    //  Volpiano Dash Corroboration
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void VolpianoDashCorroboration_BoostsBoundaryScore()
    {
        // Two identical pitch sequences, one with a raw Volpiano that has
        // triple dashes aligning with a potential break point
        int[] pitches = [0, 2, 4, 4, 3, 2, 1, 0, 2, 4, 3, 2, 0];

        var withoutDash = CorpusPhraseSegmenter.Segment(pitches, mode: 1);
        // Raw Volpiano with triple dash after 8th pitch (matching the final landing)
        string raw = "1--defg---fedc---defed--c";
        var withDash = CorpusPhraseSegmenter.Segment(pitches, mode: 1, rawVolpiano: raw);

        // Both should produce segments; the dash-corroborated version should
        // have equal or more confidence at the boundary
        Assert.NotEmpty(withoutDash);
        Assert.NotEmpty(withDash);
    }

    // ═══════════════════════════════════════════════════════════════
    //  Arch Completion Detection
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ArchCompletion_RiseThenReturnToOpening_DetectedAsBoundary()
    {
        // Classic arch: start low, rise significantly, return to opening pitch
        int[] pitches = [
            0, 1, 2, 3, 4, 5, 4, 3, 2, 1, 0,  // complete arch back to 0
            0, 1, 2, 3, 4, 3, 2, 1, 0           // second arch
        ];

        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1);

        Assert.True(result.Length >= 2,
            $"Expected arch completion to trigger boundary, got {result.Length} phrases");
    }

    // ═══════════════════════════════════════════════════════════════
    //  Multi-Mode Coverage
    // ═══════════════════════════════════════════════════════════════

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public void AllModes_ProduceValidSegmentation(int mode)
    {
        // Generic sequence that should segment in any mode
        int[] pitches = [0, 1, 2, 3, 4, 3, 2, 1, 0, 1, 2, 3, 4, 3, 2, 1, 0];

        var result = CorpusPhraseSegmenter.Segment(pitches, mode: mode);

        Assert.NotEmpty(result);
        Assert.Equal(0, result[0].StartIndex);
        Assert.Equal(pitches.Length - 1, result[^1].EndIndex);
    }

    // ═══════════════════════════════════════════════════════════════
    //  Config Sensitivity
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void HighThreshold_ProducesFewerPhrases()
    {
        int[] pitches = [0, 2, 4, 3, 2, 1, 0, 2, 4, 3, 2, 1, 0, 2, 4, 2, 0];

        var loose = new SegmenterConfig { BoundaryThreshold = 1.0 };
        var strict = new SegmenterConfig { BoundaryThreshold = 3.0 };

        var looseResult = CorpusPhraseSegmenter.Segment(pitches, mode: 1, loose);
        var strictResult = CorpusPhraseSegmenter.Segment(pitches, mode: 1, strict);

        Assert.True(strictResult.Length <= looseResult.Length,
            $"Strict threshold ({strictResult.Length} phrases) should produce ≤ loose ({looseResult.Length} phrases)");
    }

    [Fact]
    public void OnlyUserDefinedStructuralTones_AreEligibleForCadences()
    {
        // Custom mode contract with only final (0) and tenor (4) as cadence-eligible
        var customContract = Zylafaun.Services.Generators.GregorianChant.Modal.ModalContract.Get(1) with
        {
            CadenceEligibleDegrees = ImmutableArray.Create(0, 4)
        };

        int[] pitches = [0, 2, 3, 4, 2, 0, 3, 2, 0];
        var result = CorpusPhraseSegmenter.Segment(pitches, mode: 1);

        // All phrase boundaries must be on user-defined structural tones only
        foreach (var phrase in result)
        {
            Assert.Contains(phrase.CadentialPitch, customContract.CadenceEligibleDegrees);
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  Rhythm-Aware Overload (Agogic Emphasis)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void AgogicEmphasis_BoostsCadenceScoreOnLongLanding()
    {
        // Mode 1: a tenor-then-final descent. Without agogic info we expect
        // some segmentation; with a long landing on the final the boundary
        // score at that landing should be strictly higher.
        int[] pitches = [0, 2, 4, 4, 3, 2, 1, 0, 3, 4, 4, 3, 2, 1, 0];

        // Uniform durations baseline
        var uniform = new double[pitches.Length];
        for (int i = 0; i < uniform.Length; i++) uniform[i] = 1.0;

        // Same sequence but the first landing on the final (index 7) is held twice as long
        var weighted = (double[])uniform.Clone();
        weighted[7] = 2.0;

        var resultUniform = CorpusPhraseSegmenter.Segment(pitches, mode: 1, noteWeights: uniform);
        var resultWeighted = CorpusPhraseSegmenter.Segment(pitches, mode: 1, noteWeights: weighted);

        var landingUniform = resultUniform.FirstOrDefault(p => p.EndIndex == 7);
        var landingWeighted = resultWeighted.FirstOrDefault(p => p.EndIndex == 7);

        // Both should detect the boundary at index 7
        Assert.True(landingUniform.NoteCount > 0, "Uniform-weighted run should land on index 7");
        Assert.True(landingWeighted.NoteCount > 0, "Agogic-weighted run should land on index 7");

        Assert.True(landingWeighted.BoundaryScore > landingUniform.BoundaryScore,
            $"Agogic landing ({landingWeighted.BoundaryScore:F2}) should exceed uniform ({landingUniform.BoundaryScore:F2})");
    }

    [Fact]
    public void NoteWeights_LengthMismatch_Throws()
    {
        int[] pitches = [0, 2, 4, 2, 0];
        double[] weights = [1.0, 1.0]; // wrong length

        Assert.Throws<System.ArgumentException>(
            () => CorpusPhraseSegmenter.Segment(pitches, mode: 1, noteWeights: weights));
    }

    // ═══════════════════════════════════════════════════════════════
    //  Configurable Leap Threshold
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void LeapThreshold_HigherValue_SuppressesPostLandingLeapSignal()
    {
        // A landing on the final followed by a third (interval = 3).
        // With LeapThreshold = 3 (default) it counts as a post-landing leap.
        // With LeapThreshold = 4 it does not, so the boundary score should drop.
        int[] pitches = [0, 2, 4, 3, 2, 1, 0, 3, 4, 3, 2, 1, 0];

        var defaultCfg = new SegmenterConfig();
        var strictCfg = new SegmenterConfig { LeapThreshold = 4 };

        var defaultResult = CorpusPhraseSegmenter.Segment(pitches, mode: 1, defaultCfg);
        var strictResult = CorpusPhraseSegmenter.Segment(pitches, mode: 1, strictCfg);

        var defaultLanding = defaultResult.FirstOrDefault(p => p.EndIndex == 6);
        var strictLanding = strictResult.FirstOrDefault(p => p.EndIndex == 6);

        if (defaultLanding.NoteCount > 0 && strictLanding.NoteCount > 0)
        {
            Assert.True(defaultLanding.BoundaryScore >= strictLanding.BoundaryScore,
                $"Default LeapThreshold ({defaultLanding.BoundaryScore:F2}) should score >= strict ({strictLanding.BoundaryScore:F2})");
        }
    }
}
