using System.Collections.Generic;
using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C98 stage one: the line refusals, separated from the four-voice
/// search, judged from explicit facts as a caller holding a finished score
/// would pass them. D Dorian throughout (final D4 = 62, ficta allowed).
/// </summary>
public class LineRefusalRulesTests
{
    private static readonly ModeContext DDorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    /// <summary>A florid voice in mid-phrase after a contiguous minim D4:
    /// no phrase-close facts, no plan, the piece's chromatic pairs those of
    /// a D close (C beside C-sharp).</summary>
    private static LineNoteFacts MidPhrase(int? previous = 62) => new(
        Mode: DDorian,
        Florid: true,
        PreviousPitch: previous,
        ContiguousWithPrevious: previous is not null,
        PreviousValueClass: MelodicValueClass.Minim,
        PreviousOnMinimGrid: true,
        AtPhraseLastOrPenultimate: false,
        IsClosingAttack: false,
        IsBottomVoice: false,
        InLastPhrase: false,
        PhraseFinalPitch: 62,
        PhraseHasActivePlan: false,
        ChromaticPairLows: LineRefusalRules.ChromaticPairLowsOf(DDorian, new int?[] { 62 }));

    [Fact]
    public void OutOfMode_IsRefused_InMode_IsNot()
    {
        Assert.True(LineRefusalRules.RefusesOutOfMode(MidPhrase(), 63));   // E-flat
        Assert.False(LineRefusalRules.RefusesOutOfMode(MidPhrase(), 64));  // E
    }

    [Fact]
    public void TheLeadingToneToThePhrasesFinal_IsLicensed_OnlyAtTheApproach()
    {
        var approach = MidPhrase() with { AtPhraseLastOrPenultimate = true };
        Assert.False(LineRefusalRules.RefusesOutOfMode(approach, 61));      // C-sharp before D
        Assert.True(LineRefusalRules.RefusesOutOfMode(approach with { IsBottomVoice = true }, 61));
        Assert.True(LineRefusalRules.RefusesOutOfMode(approach with { IsClosingAttack = true }, 61));
        Assert.True(LineRefusalRules.RefusesOutOfMode(approach with { PhraseHasActivePlan = true }, 61));
        Assert.True(LineRefusalRules.RefusesOutOfMode(MidPhrase(), 61));    // not at the approach
    }

    /// <summary>Ruling C170 (2026-12-04): the note a semitone below E never rises to E in 361
    /// of Palestrina's four-voice movements. A tone the mode closes on by the semitone from
    /// above (E with F, B with C on the white keys) takes no raised leading tone.</summary>
    [Fact]
    public void NoRaisedLeadingTone_ToAToneTheModeClosesOnByTheSemitoneFromAbove()
    {
        Assert.True(DDorian.TakesNoRaisedLeadingTone(64));    // E: F above, no D sharp
        Assert.True(DDorian.TakesNoRaisedLeadingTone(71));    // B: C above, no A sharp
        Assert.False(DDorian.TakesNoRaisedLeadingTone(62));   // D keeps its C sharp
        Assert.False(DDorian.TakesNoRaisedLeadingTone(69));   // A keeps its G sharp
        Assert.False(DDorian.TakesNoRaisedLeadingTone(65));   // F: E below is the mode's own
        // B flat admitted beside B is the flat form of one degree, not a tone above A: A keeps its G sharp.
        var withBFlat = new ModeContext(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10, 11), AllowFicta: true,
            InflectionPairLows: ImmutableArray.Create(10));
        Assert.False(withBFlat.TakesNoRaisedLeadingTone(69));
        Assert.True(withBFlat.TakesNoRaisedLeadingTone(64));
        // One flat in the signature: A (with B flat above it) and E (with F) are such tones.
        var oneFlat = new ModeContext(67, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10), AllowFicta: true);
        Assert.True(oneFlat.TakesNoRaisedLeadingTone(69));
        Assert.True(oneFlat.TakesNoRaisedLeadingTone(64));
        Assert.False(oneFlat.TakesNoRaisedLeadingTone(67));
        // An unconstrained mode says nothing.
        Assert.False(new ModeContext(62, ImmutableArray<int>.Empty).TakesNoRaisedLeadingTone(64));

        // In the search: at the approach to a phrase closing on E the D sharp is refused; to one closing on A the G sharp is not.
        var toE = MidPhrase() with { AtPhraseLastOrPenultimate = true, PhraseFinalPitch = 64 };
        Assert.True(LineRefusalRules.RefusesOutOfMode(toE, 63));
        var toA = MidPhrase() with { AtPhraseLastOrPenultimate = true, PhraseFinalPitch = 69 };
        Assert.False(LineRefusalRules.RefusesOutOfMode(toA, 68));
    }

    [Fact]
    public void TheBannedMelodicIntervals_AreRefused_OnTheContiguousFloridLineOnly()
    {
        Assert.True(LineRefusalRules.RefusesMelodicInterval(MidPhrase(62), 68));   // tritone up
        Assert.True(LineRefusalRules.RefusesMelodicInterval(MidPhrase(62), 54));   // minor sixth down
        Assert.False(LineRefusalRules.RefusesMelodicInterval(MidPhrase(62), 70));  // minor sixth up
        Assert.False(LineRefusalRules.RefusesMelodicInterval(MidPhrase(62) with { ContiguousWithPrevious = false }, 68));
        Assert.False(LineRefusalRules.RefusesMelodicInterval(MidPhrase(62) with { Florid = false }, 68));
    }

    /// <summary>Ruling C185 (2026-12-13): a sharpened note is leapt to only by a third, the
    /// minor third above it or the major third below it (Palestrina: 474 of the 477 leaps to
    /// one with no rest between, the other three from a major sixth below).</summary>
    [Theory]
    [InlineData(65, 73, true)]    // F up to C sharp: the augmented fifth
    [InlineData(65, 61, true)]    // F down to C sharp: the diminished fourth
    [InlineData(60, 68, true)]    // C up to G sharp: his finding in "Aeolian seed 4, before"
    [InlineData(72, 68, true)]    // C down to G sharp
    [InlineData(65, 68, true)]    // F up to G sharp: the augmented second
    [InlineData(71, 66, true)]    // B down to F sharp: the fourth
    [InlineData(59, 66, true)]    // B up to F sharp: the fifth
    [InlineData(64, 61, false)]   // E down to C sharp: the minor third
    [InlineData(69, 73, false)]   // A up to C sharp: the major third
    [InlineData(62, 61, false)]   // D to C sharp: the step from above
    [InlineData(59, 61, false)]   // B to C sharp: the step from below
    [InlineData(61, 61, false)]   // repeated
    [InlineData(60, 69, false)]   // no sharpened note: the melodic ban's affair
    [InlineData(57, 65, false)]   // A up to F: the minor sixth of the mode itself
    public void ASharpenedNote_IsLeaptToOnlyByAThird(int from, int to, bool refused)
        => Assert.Equal(refused, LineRefusalRules.RefusesSharpenedToneLeap(MidPhrase(from), to));

    /// <summary>Ruling C185: nor is one left by an augmented second down or a diminished
    /// fourth up (2 of 15,253).</summary>
    [Theory]
    [InlineData(68, 65, true)]    // G sharp down to F
    [InlineData(61, 65, true)]    // C sharp up to F
    [InlineData(68, 69, false)]   // G sharp to A
    [InlineData(61, 64, false)]   // C sharp up to E
    [InlineData(66, 62, false)]   // F sharp down to D
    [InlineData(61, 69, false)]   // C sharp up to A
    public void ASharpenedNote_IsNotLeftByAnAugmentedSecondOrADiminishedFourth(int from, int to, bool refused)
        => Assert.Equal(refused, LineRefusalRules.RefusesSharpenedToneLeap(MidPhrase(from), to));

    /// <summary>Ruling C185: the voice's unbroken line only, florid voices only, and only a
    /// tone the mode does not hold.</summary>
    [Fact]
    public void TheLeapToASharpenedNote_IsJudgedInTheUnbrokenFloridLine_AndOutsideTheModeOnly()
    {
        Assert.False(LineRefusalRules.RefusesSharpenedToneLeap(MidPhrase(65) with { ContiguousWithPrevious = false }, 73));
        Assert.False(LineRefusalRules.RefusesSharpenedToneLeap(MidPhrase(65) with { Florid = false }, 73));
        Assert.False(LineRefusalRules.RefusesSharpenedToneLeap(MidPhrase(null), 73));
        // F sharp in the mode (G with a sharp): B down to F sharp is the mode's own fourth.
        var withFSharp = new ModeContext(67, ImmutableArray.Create(0, 2, 4, 6, 7, 9, 11), AllowFicta: true);
        Assert.False(LineRefusalRules.RefusesSharpenedToneLeap(MidPhrase(71) with { Mode = withFSharp }, 66));
        Assert.Contains(LineRefusalRules.SharpenedToneLeap, LineRefusalRules.Refusals(MidPhrase(65), 73));
    }

    /// <summary>Ruling C187 (2026-12-13; his Audit's approach to the cadence of measure 9): two
    /// leaps in a row the same way that Palestrina does not make. The counts are out of the
    /// 218,926 pairs of moves of his 499 four-voice movements.</summary>
    [Theory]
    [InlineData(67, 74, 78, true)]    // G up to D up to F sharp, a major seventh: his Audit's soprano
    [InlineData(74, 67, 63, true)]    // a fifth and a major third down: 6
    [InlineData(59, 62, 65, true)]    // B D F, a tritone: 1
    [InlineData(65, 62, 59, true)]    // F D B, a tritone: 3
    [InlineData(60, 64, 68, true)]    // two major thirds: none
    [InlineData(60, 64, 72, true)]    // a major third and a minor sixth, an octave: none
    [InlineData(60, 68, 72, true)]    // a minor sixth and a major third, an octave: none
    [InlineData(60, 72, 76, true)]    // an octave and a third more: 2
    [InlineData(60, 67, 74, true)]    // two fifths: 1
    [InlineData(60, 64, 67, false)]   // the triad upward: 130
    [InlineData(67, 64, 60, false)]   // the triad downward: 223
    [InlineData(60, 67, 72, false)]   // a fifth and a fourth, an octave: 21
    [InlineData(72, 67, 60, false)]   // a fourth and a fifth, an octave: 106
    [InlineData(62, 67, 72, false)]   // two fourths, a minor seventh: 20, priced and not refused
    [InlineData(67, 74, 71, false)]   // up and back
    [InlineData(67, 69, 73, false)]   // a step and a leap
    [InlineData(67, 74, 74, false)]   // the second note repeated
    public void TwoLeapsOneWay_AreRefusedWherePalestrinaMakesNone(int before, int previous, int to, bool refused)
    {
        var facts = MidPhrase(previous) with { PitchBeforePrevious = before };
        Assert.Equal(refused, LineRefusalRules.RefusesTwoLeapsOneWay(facts, to));
        Assert.Equal(refused, LineRefusalRules.Refusals(facts, to).Contains(LineRefusalRules.TwoLeapsOneWay));
        Assert.False(LineRefusalRules.RefusesTwoLeapsOneWay(facts with { PitchBeforePrevious = null }, to));
        Assert.False(LineRefusalRules.RefusesTwoLeapsOneWay(facts with { ContiguousWithPrevious = false }, to));
        Assert.False(LineRefusalRules.RefusesTwoLeapsOneWay(facts with { Florid = false }, to));
    }

    [Fact]
    public void TheHighNoteLaw_RefusesALeapUpFromAnAccentedCrotchet()
    {
        var fromCrotchet = MidPhrase(62) with { PreviousValueClass = MelodicValueClass.Semiminim };
        Assert.True(LineRefusalRules.RefusesHighNoteLaw(fromCrotchet, 65));                          // up a minor third
        Assert.False(LineRefusalRules.RefusesHighNoteLaw(fromCrotchet, 64));                         // up a step
        Assert.False(LineRefusalRules.RefusesHighNoteLaw(fromCrotchet with { PreviousOnMinimGrid = false }, 65));
        Assert.False(LineRefusalRules.RefusesHighNoteLaw(MidPhrase(62), 65));                        // from a minim
    }

    [Fact]
    public void ThePiecesLastBassNote_MustBeTheFinal()
    {
        var lastBass = MidPhrase() with { IsClosingAttack = true, IsBottomVoice = true, InLastPhrase = true };
        Assert.True(LineRefusalRules.RefusesPieceFinal(lastBass, 57));    // A
        Assert.False(LineRefusalRules.RefusesPieceFinal(lastBass, 50));   // D an octave down
    }

    [Fact]
    public void AnUpperVoiceArrivesAtItsCloseByStep_APinByItsFillLimit()
    {
        var close = MidPhrase(62) with { IsClosingAttack = true };
        Assert.True(LineRefusalRules.RefusesCadenceLeap(close, 67));                       // a fourth up
        Assert.False(LineRefusalRules.RefusesCadenceLeap(close, 64));                      // a step
        Assert.False(LineRefusalRules.RefusesCadenceLeap(close with { IsBottomVoice = true }, 67));
        Assert.False(LineRefusalRules.RefusesCadenceLeap(close, 69, pinnedFillLimitInterval: 5)); // a fifth, licensed
        Assert.True(LineRefusalRules.RefusesCadenceLeap(close, 71, pinnedFillLimitInterval: 5));  // a sixth, beyond
    }

    [Fact]
    public void AStepBetweenAToneAndItsReinflection_IsRefused()
    {
        Assert.True(LineRefusalRules.RefusesChromaticStep(MidPhrase(60), 61));   // C to C-sharp
        Assert.False(LineRefusalRules.RefusesChromaticStep(MidPhrase(60), 62));  // C to D
    }

    [Fact]
    public void Refusals_NamesEveryRefusingRule_AndAllowedPitches_ListsTheRest()
    {
        Assert.Equal(new List<string> { LineRefusalRules.ModeBan, LineRefusalRules.MelodicBan, LineRefusalRules.SharpenedToneLeap },
            LineRefusalRules.Refusals(MidPhrase(62), 68));   // G-sharp: out of mode and a tritone
        var allowed = LineRefusalRules.AllowedPitches(MidPhrase(62), 60, 65);
        Assert.Equal(new List<int> { 60, 62, 64, 65 }, allowed);
    }
}
