using System;
using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Tuning;

namespace Zylafaun.Tests;

/// <summary>
/// The arithmetic that turns a Scala scale plus a keyboard mapping into the 128
/// pitches FluidSynth is handed. Each test states a property the result must have
/// rather than a number copied out of another program, so a wrong answer shows up as
/// a broken musical relationship — a third that is no longer pure, an octave that no
/// longer doubles — and not merely as a differing digit.
/// </summary>
public class ScalaTuningBuilderTests
{
    /// <summary>Tight enough to catch a real error, loose enough to ignore double rounding.</summary>
    private const double CentsTolerance = 1e-7;

    private static ScalaScale QuarterCommaMeantone() => ScalaScale.ParseText("""
        1/4-comma meantone
        12
        76.04900
        193.15686
        310.26471
        386.31371
        503.42157
        579.47057
        696.57843
        772.62742
        889.73529
        1006.84314
        1082.89214
        2/1
        """);

    [Fact]
    public void TwelveEqualDivisions_ReproduceStandardTuningExactly()
    {
        // The anchor of the whole build: a 12-tone equal scale under the default
        // mapping must come out as the tuning the synth already has with no tuning
        // applied — key n at exactly n × 100 cents. Anything else means the mapping
        // arithmetic or the reference anchoring is off.
        var table = ScalaTuningBuilder.Build(ScalaScale.EqualDivisionsOfTheOctave(12));

        Assert.True(table.MatchesWithin(TuningTable.EqualTemperament(), 1e-6));
        for (int key = 0; key < TuningTable.KeyCount; key++)
            Assert.Equal(key * 100.0, table.CentsFor(key), 6);
    }

    [Fact]
    public void Key69Sounds440Hz_AndKey60SoundsMiddleC()
    {
        var table = ScalaTuningBuilder.Build(ScalaScale.EqualDivisionsOfTheOctave(12));

        Assert.Equal(440.0, table.FrequencyHz(69), 9);
        Assert.Equal(261.6255653, table.FrequencyHz(60), 6);
        Assert.Equal(8.1757989, table.FrequencyHz(0), 6);
    }

    [Fact]
    public void QuarterCommaMeantone_HasThePureMajorThirdThatDefinesIt()
    {
        var table = ScalaTuningBuilder.Build(QuarterCommaMeantone());

        // Four fifths up, three octaves down, lands on a pure 5/4 third: that is what
        // tempering the fifth by a quarter comma buys, and it is the one relationship
        // this temperament exists to produce.
        Assert.Equal(1.25, table.FrequencyHz(64) / table.FrequencyHz(60), 6);

        // The fifth is narrow of pure by a quarter of the syntonic comma (~5.377c).
        var fifthCents = table.CentsFor(67) - table.CentsFor(60);
        Assert.Equal(696.578, fifthCents, 3);
        Assert.Equal(701.955 - 5.377, fifthCents, 2);

        // The octave still doubles, and A still sits where the mapping put it.
        Assert.Equal(2.0, table.FrequencyHz(72) / table.FrequencyHz(60), 9);
        Assert.Equal(440.0, table.FrequencyHz(69), 9);
    }

    [Fact]
    public void KeysBelowTheMiddleKey_ContinueThePatternDownward()
    {
        // The division that places a key in its repetition of the pattern has to round
        // toward negative infinity. Rounding toward zero — which is what C# does by
        // default — would give keys under the middle key the wrong slot, and the error
        // would show only below key 60.
        var table = ScalaTuningBuilder.Build(QuarterCommaMeantone());

        for (int key = 12; key <= 108; key++)
        {
            Assert.Equal(2.0, table.FrequencyHz(key) / table.FrequencyHz(key - 12), 9);
            Assert.Equal(1200.0, table.CentsFor(key) - table.CentsFor(key - 12), 6);
        }

        // Two octaves below the middle key the third is still pure.
        Assert.Equal(1.25, table.FrequencyHz(40) / table.FrequencyHz(36), 6);
    }

    [Fact]
    public void APeriodThatIsNotAnOctave_RepeatsAtItsOwnInterval()
    {
        // Bohlen-Pierce: 13 equal steps of 3/1. Nothing may assume 1200 cents.
        var steps = new List<ScalaPitch>();
        for (int i = 1; i < 13; i++)
            steps.Add(ScalaPitch.FromCents(1200.0 * Math.Log2(3.0) * i / 13.0));
        steps.Add(ScalaPitch.FromRatio(3, 1));
        var bohlenPierce = new ScalaScale("13 equal divisions of the tritave", steps);

        var table = ScalaTuningBuilder.Build(bohlenPierce);

        Assert.Equal(13, bohlenPierce.DegreeCount);
        Assert.Equal(1901.955, bohlenPierce.PeriodCents, 3);
        // Thirteen keys up is a factor of three, not of two.
        Assert.Equal(3.0, table.FrequencyHz(73) / table.FrequencyHz(60), 9);
        Assert.Equal(3.0, table.FrequencyHz(60) / table.FrequencyHz(47), 9);
        Assert.NotEqual(2.0, table.FrequencyHz(72) / table.FrequencyHz(60), 3);
    }

    [Fact]
    public void AKeyMarkedXSoundsNothing_ButStillCarriesAPitchInTheArray()
    {
        // A 7-degree scale laid on the white keys only: the five slots marked x are to
        // sound nothing. FluidSynth's array has no way to say "silent", so the flag is
        // what carries it and the slot keeps its standard pitch.
        var scale = ScalaScale.EqualDivisionsOfTheOctave(12);
        var mapping = ScalaKeyboardMapping.ParseText("12\n0\n127\n60\n69\n440.0\n12\n0\nx\n2\nx\n4\n5\nx\n7\nx\n9\nx\n11\n");

        var table = ScalaTuningBuilder.Build(scale, mapping);

        Assert.True(table.HasUnmappedKeys);
        foreach (var silent in new[] { 61, 63, 66, 68, 70, 49, 73 })
        {
            Assert.False(table.IsMapped(silent));
            Assert.Equal(silent * 100.0, table.CentsFor(silent), 9);
        }
        foreach (var sounding in new[] { 60, 62, 64, 65, 67, 69, 71, 72 })
            Assert.True(table.IsMapped(sounding));

        Assert.Equal(440.0, table.FrequencyHz(69), 9);
    }

    [Fact]
    public void KeysOutsideTheRetuneRange_KeepStandardTuningAndGoOnSounding()
    {
        // The range is not the same thing as an unmapped key: an out-of-range key
        // sounds, at its ordinary pitch.
        var mapping = ScalaKeyboardMapping.ParseText("0\n60\n72\n60\n69\n432.0\n0\n");
        var table = ScalaTuningBuilder.Build(ScalaScale.EqualDivisionsOfTheOctave(12), mapping);

        Assert.Equal(432.0, table.FrequencyHz(69), 9);
        Assert.Equal(2.0, table.FrequencyHz(72) / table.FrequencyHz(60), 9);

        foreach (var outside in new[] { 0, 59, 73, 127 })
        {
            Assert.True(table.IsMapped(outside));
            Assert.Equal(outside * 100.0, table.CentsFor(outside), 9);
        }

        // Inside the range the 432 Hz anchor has moved everything down by the same
        // amount, so key 60 is no longer at its standard 6000 cents.
        Assert.NotEqual(6000.0, table.CentsFor(60), 3);
        Assert.False(table.HasUnmappedKeys);
    }

    [Fact]
    public void TheReferenceFrequencyMovesEveryRetunedKeyByTheSameAmount()
    {
        var at440 = ScalaTuningBuilder.Build(ScalaScale.EqualDivisionsOfTheOctave(12));
        var at415 = ScalaTuningBuilder.Build(
            ScalaScale.EqualDivisionsOfTheOctave(12),
            ScalaKeyboardMapping.Linear(referenceFrequencyHz: 415.0));

        var shift = 1200.0 * Math.Log2(415.0 / 440.0);
        for (int key = 0; key < TuningTable.KeyCount; key++)
            Assert.Equal(at440.CentsFor(key) + shift, at415.CentsFor(key), 6);

        Assert.Equal(415.0, at415.FrequencyHz(69), 9);
    }

    [Fact]
    public void TheFormalOctaveDegree_AndNotTheScaleLength_SetsThePatternDistance()
    {
        // A 12-degree scale mapped seven keys at a time, repeating at degree 7 — a
        // fifth, not an octave. Taking the scale's last degree as the period instead
        // would give 1200 cents here and be wrong by a fourth every seven keys.
        var scale = ScalaScale.EqualDivisionsOfTheOctave(12);
        var mapping = ScalaKeyboardMapping.ParseText("7\n0\n127\n60\n69\n440.0\n7\n0\n1\n2\n3\n4\n5\n6\n");

        var table = ScalaTuningBuilder.Build(scale, mapping);

        Assert.Equal(700.0, table.CentsFor(67) - table.CentsFor(60), 6);
        Assert.Equal(1400.0, table.CentsFor(74) - table.CentsFor(60), 6);
        Assert.Equal(100.0, table.CentsFor(61) - table.CentsFor(60), 6);
    }

    [Fact]
    public void ADegreePastTheEndOfTheScale_IsReducedByWholePeriods()
    {
        // Entry 12 with a formal octave of degree 7: that is degree 5 one period up,
        // which in a 12-equal scale is 500 + 700 = 1200 cents.
        var scale = ScalaScale.EqualDivisionsOfTheOctave(12);
        var mapping = ScalaKeyboardMapping.ParseText("5\n0\n127\n60\n60\n440.0\n7\n0\n3\n6\n9\n12\n");

        var table = ScalaTuningBuilder.Build(scale, mapping);

        Assert.Equal(0.0, table.CentsFor(60) - table.CentsFor(60), 6);
        Assert.Equal(300.0, table.CentsFor(61) - table.CentsFor(60), 6);
        Assert.Equal(900.0, table.CentsFor(63) - table.CentsFor(60), 6);
        Assert.Equal(1200.0, table.CentsFor(64) - table.CentsFor(60), 6);
        // The pattern is 5 keys wide and repeats at the formal octave, a fifth.
        Assert.Equal(700.0, table.CentsFor(65) - table.CentsFor(60), 6);
    }

    [Fact]
    public void AScaleWithNoDegrees_PutsOnePitchOnEveryRetunedKey()
    {
        var table = ScalaTuningBuilder.Build(ScalaScale.ParseText("trivial\n0\n"));

        Assert.Equal(440.0, table.FrequencyHz(0), 6);
        Assert.Equal(440.0, table.FrequencyHz(60), 6);
        Assert.Equal(440.0, table.FrequencyHz(127), 6);
        Assert.False(table.HasUnmappedKeys);
    }

    [Fact]
    public void AReferenceKeyThePatternSilences_StillPlacesTheTuning()
    {
        // Malformed but usable: the mapping anchors on a key its own pattern marks x.
        // Refusing the file would throw away a mapping that is otherwise complete, so
        // the slot's index is read as the degree and the tuning is still produced.
        var scale = ScalaScale.EqualDivisionsOfTheOctave(12);
        var mapping = ScalaKeyboardMapping.ParseText("12\n0\n127\n60\n69\n440.0\n12\n0\n1\n2\n3\n4\n5\n6\n7\n8\nx\n10\n11\n");

        var table = ScalaTuningBuilder.Build(scale, mapping);

        Assert.False(table.IsMapped(69));
        Assert.True(table.IsMapped(60));
        // Slot 9 read as degree 9 puts key 60 exactly where an unbroken pattern would.
        Assert.Equal(6000.0, table.CentsFor(60), 6);
    }

    [Fact]
    public void TheTableAlwaysHands128FinitePitchesToTheSynth()
    {
        var table = ScalaTuningBuilder.Build(QuarterCommaMeantone());
        var pitches = table.ToPitchArray();

        Assert.Equal(128, pitches.Length);
        foreach (var cents in pitches)
            Assert.True(double.IsFinite(cents));

        // The array handed out is a copy: writing to it cannot corrupt the table.
        pitches[60] = 12345.0;
        Assert.NotEqual(12345.0, table.CentsFor(60));
    }
}

public class TuningTableTests
{
    [Fact]
    public void CentsAndHertzConvertBothWaysAroundTheSamePoint()
    {
        foreach (var hz in new[] { 8.1757989156437073, 261.6255653005986, 415.0, 440.0, 12543.85 })
            Assert.Equal(hz, TuningTable.CentsToFrequencyHz(TuningTable.FrequencyHzToCents(hz)), 9);
    }

    [Fact]
    public void EqualTemperamentPutsKey69At440AndSoundsEveryKey()
    {
        var table = TuningTable.EqualTemperament();

        Assert.Equal(440.0, table.FrequencyHz(69), 9);
        Assert.Equal(6900.0, table.CentsFor(69), 9);
        Assert.False(table.HasUnmappedKeys);
        for (int key = 0; key < TuningTable.KeyCount; key++)
            Assert.True(table.IsMapped(key));
    }

    [Fact]
    public void ATableNeedsExactlyOnePitchPerKey()
    {
        Assert.Throws<ArgumentException>(() => new TuningTable("short", new double[127]));
        Assert.Throws<ArgumentException>(() => new TuningTable("long", new double[129]));
        Assert.Throws<ArgumentException>(() => new TuningTable("mismatched flags", new double[128], new bool[12]));
    }

    [Fact]
    public void AKeyOutsideTheMidiRangeIsRejectedRatherThanGuessedAt()
    {
        var table = TuningTable.EqualTemperament();

        Assert.Throws<ArgumentOutOfRangeException>(() => table.CentsFor(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.CentsFor(128));
        Assert.False(table.IsMapped(-1));
        Assert.False(table.IsMapped(128));
    }
}
