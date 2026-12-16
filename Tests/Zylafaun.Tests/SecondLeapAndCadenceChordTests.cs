using Xunit;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C187 (2026-12-13): the price on a second leap in a row the same way, and the judgment
/// of the chord under a sharpened note. The refusal of the worst pairs of leaps is tested in
/// <see cref="LineRefusalRulesTests"/>.
/// </summary>
public class SecondLeapAndCadenceChordTests
{
    [Theory]
    [InlineData(4, 3, 800)]     // a major and a minor third, together a fifth: once
    [InlineData(-5, -7, 800)]   // a fourth and a fifth down, together an octave: once
    [InlineData(5, 5, 1600)]    // two fourths, together a minor seventh: twice over
    [InlineData(3, 5, 1600)]    // together a minor sixth: twice over
    [InlineData(7, -3, 0)]      // the second leap goes back
    [InlineData(2, 5, 0)]       // a step, then a leap
    [InlineData(5, 2, 0)]       // a leap, then a step
    [InlineData(5, 0, 0)]       // the note repeated
    public void ASecondLeapTheSameWay_IsPriced(int first, int second, double price)
        => Assert.Equal(price, JointVoiceSearchEngine.SecondLeapPriceOf(first, second, 800));

    [Fact]
    public void WithNoPrice_NothingIsAsked()
        => Assert.Equal(0, JointVoiceSearchEngine.SecondLeapPriceOf(5, 5, 0));

    /// <summary>The pairs of leaps the line rule refuses are a part of those the price would
    /// reach: every refused pair is two leaps the same way.</summary>
    [Fact]
    public void EveryRefusedPairOfLeaps_IsTwoLeapsTheSameWay()
    {
        for (int first = -12; first <= 12; first++)
            for (int second = -12; second <= 12; second++)
                if (FloridMelodicBan.BansTwoLeaps(first, second))
                    Assert.True(JointVoiceSearchEngine.SecondLeapPriceOf(first, second, 1) > 0, $"{first} then {second}");
    }

    /// <summary>C187 first amendment: the two kinds of a second leap the same way, each refused
    /// at a share of its own. Together a fifth (the triad's two thirds) or an octave (a fourth
    /// and a fifth) is the one kind, everything else the other.</summary>
    [Theory]
    [InlineData(4, 3, false)]     // together a fifth
    [InlineData(-3, -4, false)]
    [InlineData(5, 7, false)]     // together an octave
    [InlineData(-7, -5, false)]
    [InlineData(5, 5, true)]      // a minor seventh
    [InlineData(3, 5, true)]      // a minor sixth
    [InlineData(-5, -4, true)]    // a major sixth
    [InlineData(4, -3, false)]    // not the same way
    [InlineData(2, 5, false)]     // a step and a leap
    public void ASecondLeapTheSameWay_IsOfOneOfTwoKinds(int first, int second, bool outsideFifthAndOctave)
        => Assert.Equal(outsideFifthAndOctave, FloridMelodicBan.IsSecondLeapOutsideFifthAndOctave(first, second));

    // His Audit's chord, 2026-12-13: F sharp over three voices on one D.
    private const int FSharpAndD = (1 << 6) | (1 << 2);

    [Fact]
    public void AThirdVoiceOnOnePitchUnderASharpenedNote_IsNamed()
    {
        // Two voices stand on D4; the candidate would be the third there.
        var onD = JointVoiceSearchEngine.CadenceChordOf(FSharpAndD, voices: 4, toCome: 0, samePitch: 2, pitch: 62);
        Assert.True(onD.ThirdOnOnePitch);
        Assert.True(onD.TwoNames);
        // The same voice on A completes the chord.
        var onA = JointVoiceSearchEngine.CadenceChordOf(FSharpAndD, voices: 4, toCome: 0, samePitch: 0, pitch: 69);
        Assert.Equal((false, false, false), onA);
    }

    [Fact]
    public void TwoNoteNamesInFourVoices_AreNamedOnlyWhereNoVoiceIsLeftToBringAThird()
    {
        // D in another octave: no third voice on one pitch, but still two names only.
        var octave = JointVoiceSearchEngine.CadenceChordOf(FSharpAndD, voices: 4, toCome: 0, samePitch: 0, pitch: 50);
        Assert.Equal((false, true, false), octave);
        // One voice has still to take its tone: the doubling is named, the chord is not yet judged.
        var early = JointVoiceSearchEngine.CadenceChordOf(FSharpAndD, voices: 4, toCome: 1, samePitch: 1, pitch: 62);
        Assert.Equal((false, false, true), early);
    }

    [Fact]
    public void WithFewerThanFourVoices_NothingIsSaid()
        => Assert.Equal((false, false, false),
            JointVoiceSearchEngine.CadenceChordOf(FSharpAndD, voices: 3, toCome: 0, samePitch: 2, pitch: 62));

    /// <summary>Ruling C188 ninth amendment: at the arrival of a cadence (lowest and rising voice on
    /// the goal's note) a third voice's note is judged by what the fourth voice has there. Degrees
    /// are semitones above the goal's note.</summary>
    [Fact]
    public void AtTheArrival_TheSixthIsNamed_WhateverTheOtherVoiceHas()
    {
        Assert.Equal("sixth-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(9, false, false, false));
        Assert.Equal("sixth-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(8, false, true, false));
    }

    [Fact]
    public void AtTheArrival_AThirdBesideAThird_AndAFifthBesideAFifth_AreNamed()
    {
        Assert.Equal("third-doubled-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(3, thirdThere: true, fifthThere: false, goalThere: false));
        Assert.Equal("third-doubled-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(4, thirdThere: true, fifthThere: false, goalThere: false));
        Assert.Equal("fifth-doubled-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(7, thirdThere: false, fifthThere: true, goalThere: false));
    }

    [Fact]
    public void AtTheArrival_AChordLeftWithoutAFifthIsNamed()
    {
        // The goal's note beside the third, the third beside the goal's note, the goal's note beside itself.
        Assert.Equal("no-fifth-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(0, thirdThere: true, fifthThere: false, goalThere: false));
        Assert.Equal("no-fifth-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(4, thirdThere: false, fifthThere: false, goalThere: true));
        Assert.Equal("no-fifth-at-the-cadence-arrival", JointVoiceSearchEngine.CadenceArrivalRuleOf(0, thirdThere: false, fifthThere: false, goalThere: true));
    }

    [Fact]
    public void AtTheArrival_TheThirdOrTheGoalBesideTheFifth_AndTheFifthBesideEither_AreFree()
    {
        Assert.Null(JointVoiceSearchEngine.CadenceArrivalRuleOf(3, thirdThere: false, fifthThere: true, goalThere: false));
        Assert.Null(JointVoiceSearchEngine.CadenceArrivalRuleOf(0, thirdThere: false, fifthThere: true, goalThere: false));
        Assert.Null(JointVoiceSearchEngine.CadenceArrivalRuleOf(7, thirdThere: true, fifthThere: false, goalThere: false));
        Assert.Null(JointVoiceSearchEngine.CadenceArrivalRuleOf(7, thirdThere: false, fifthThere: false, goalThere: true));
        // Nothing known of the other voice yet: every note of the triad is free.
        Assert.Null(JointVoiceSearchEngine.CadenceArrivalRuleOf(0, false, false, false));
        Assert.Null(JointVoiceSearchEngine.CadenceArrivalRuleOf(3, false, false, false));
        // The fourth (a note held over the arrival) is not judged here.
        Assert.Null(JointVoiceSearchEngine.CadenceArrivalRuleOf(5, thirdThere: true, fifthThere: false, goalThere: false));
    }

    /// <summary>As shipped: the three prices are asked, a second leap the same way is refused at
    /// its two fitted shares (first amendment), the two refusals of the chord are an experiment and
    /// are off.</summary>
    [Fact]
    public void TheValuesAsShipped()
    {
        Assert.Equal(800, JointVoiceSearchEngine.SecondLeapOneWayPrice);
        Assert.Equal(0.78, JointVoiceSearchEngine.SecondLeapRefusedShare);
        Assert.Equal(0.4, JointVoiceSearchEngine.SecondLeapToFifthOrOctaveRefusedShare);
        Assert.Equal(1500, JointVoiceSearchEngine.ThirdVoiceOnOnePitchPrice);
        Assert.Equal(4000, JointVoiceSearchEngine.CadenceChordTwoNamesPrice);
        Assert.False(JointVoiceSearchEngine.ThirdVoiceUnderSharpenedNoteRefused);
        Assert.False(JointVoiceSearchEngine.TwoNamesUnderSharpenedNoteRefused);
        Assert.False(LineRefusalRules.ProbeTwoLeapsOneWayAllowed);
    }
}
