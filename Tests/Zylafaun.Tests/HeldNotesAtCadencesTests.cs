using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>Ruling C188 eleventh amendment: in a finished piece, a note a voice strikes at a
/// cadence's arrival is held over from before where the style's rules allow it.</summary>
public class HeldNotesAtCadencesTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const long M = W / 2;

    private static readonly ModeContext DDorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static RuleCheckStyle Palestrina() => new(
        new GrammarParser(IntervalTables.Renaissance),
        new SonorityTensionOracle(DDorian).CreatePolicy(),
        PalestrinaCorpusProfiles.Sonority,
        PalestrinaCorpusProfiles.Melodic);

    private static ScoreNote[] Line(params (long Length, int Pitch)[] notes)
    {
        long at = 0;
        var line = new List<ScoreNote>();
        foreach (var (length, pitch) in notes) { line.Add(new ScoreNote(at, length, pitch)); at += length; }
        return line.ToArray();
    }

    private static FinishedScore Score(params ScoreNote[][] voices) => new(voices, DDorian, new[] { (2 * W, 50) });

    private static readonly ScoreNote[] Rising = Line((W, 74), (W, 73), (2 * W, 74));

    /// <summary>The lowest voice from the fifth; the alto strikes A again at the arrival.</summary>
    private static FinishedScore FifthStruckAgain() => Score(
        Rising, Line((W, 69), (W, 69), (W, 69)), Line((W, 65), (W, 64), (W, 65)), Line((W, 50), (W, 45), (W, 50)));

    /// <summary>The lowest voice from the second; the alto falls from G to F at the arrival.</summary>
    private static FinishedScore FourthFalls(params (long, int)[] after) => Score(
        Rising, Line(new (long, int)[] { (W, 69), (W, 67) }.Concat(after).ToArray()),
        Line((W, 57), (W, 55), (W, 57)), Line((W, 50), (W, 52), (W, 50)));

    [Fact]
    public void AFifthStruckAgainAtTheArrival_BecomesOneHeldNote()
    {
        var score = FifthStruckAgain();
        var place = Assert.Single(HeldNotesAtCadences.Find(score.Voices, DDorian));
        Assert.Equal(new HeldNotePlace(1, 1, 2 * W, HeldNoteKind.FifthStruckAgain), place);
        Assert.Null(HeldNotesAtCadences.RuleBroken(score, place, Palestrina()));
        var alto = HeldNotesAtCadences.WithTheNoteHeld(score.Voices, place)[1];
        Assert.Equal(new[] { new ScoreNote(0, W, 69), new ScoreNote(W, 2 * W, 69) }, alto);
    }

    [Fact]
    public void AFourthFallingToTheThird_IsHeldAMinim_AndTheThirdComesAMinimLater()
    {
        var score = FourthFalls((W, 65));
        var place = Assert.Single(HeldNotesAtCadences.Find(score.Voices, DDorian));
        Assert.Equal(new HeldNotePlace(1, 1, 2 * W, HeldNoteKind.FourthFallsToTheThird), place);
        Assert.Null(HeldNotesAtCadences.RuleBroken(score, place, Palestrina()));
        var alto = HeldNotesAtCadences.WithTheNoteHeld(score.Voices, place)[1];
        Assert.Equal(new[] { new ScoreNote(0, W, 69), new ScoreNote(W, W + M, 67), new ScoreNote(2 * W + M, M, 65) }, alto);
    }

    [Fact]
    public void WhereTheThirdLastsAMinim_ItTakesTheNextNotesPlace()
    {
        var score = FourthFalls((M, 65), (M, 64));
        var place = Assert.Single(HeldNotesAtCadences.Find(score.Voices, DDorian));
        Assert.Equal(HeldNoteKind.FourthFallsInTheNextNotesPlace, place.Kind);
        var alto = HeldNotesAtCadences.WithTheNoteHeld(score.Voices, place)[1];
        Assert.Equal(new[] { new ScoreNote(0, W, 69), new ScoreNote(W, W + M, 67), new ScoreNote(2 * W + M, M, 65) }, alto);
    }

    [Fact]
    public void NoFourthIsHeldAgainstAnotherVoicesThird()
        => Assert.Empty(HeldNotesAtCadences.Find(Score(
            Rising, Line((W, 69), (W, 67), (W, 65)), Line((W, 57), (W, 55), (W, 53)), Line((W, 50), (W, 52), (W, 50))).Voices, DDorian));

    [Fact]
    public void AFallInParallelFifths_IsRefused()
    {
        // The soprano goes on from D to C as the alto falls from G to F.
        var score = Score(Line((W, 74), (W, 73), (M, 74), (M, 72)), Line((W, 69), (W, 67), (W, 65)),
            Line((W, 57), (W, 55), (W, 57)), Line((W, 50), (W, 52), (W, 50)));
        var place = Assert.Single(HeldNotesAtCadences.Find(score.Voices, DDorian));
        Assert.Equal("parallel fifths or octaves at the fall", HeldNotesAtCadences.RuleBroken(score, place, Palestrina()));
    }

    [Fact]
    public void WithoutASharpenedNoteRising_NothingIsHeld()
        => Assert.Empty(HeldNotesAtCadences.Find(Score(
            Line((W, 74), (W, 72), (2 * W, 74)), Line((W, 69), (W, 69), (W, 69)),
            Line((W, 65), (W, 64), (W, 65)), Line((W, 50), (W, 45), (W, 50))).Voices, DDorian));

    [Fact]
    public void BesideAHeldFourth_TheOtherVoiceCanStrikeTheSixth_AndFallToTheFifth()
    {
        var fourth = FourthFalls((W, 65));
        var held = fourth with { Voices = HeldNotesAtCadences.WithTheNoteHeld(fourth.Voices, HeldNotesAtCadences.Find(fourth.Voices, DDorian).Single()) };
        var (voice, index, arrival, sixth) = Assert.Single(HeldNotesAtCadences.FindSixths(held.Voices, DDorian));
        Assert.Equal((2, 2, 2 * W, 59), (voice, index, arrival, sixth));
        Assert.Null(HeldNotesAtCadences.SixthRefused(held, voice, index, sixth, Palestrina()));
        var tenor = HeldNotesAtCadences.WithTheSixth(held.Voices, voice, index, sixth)[2];
        Assert.Equal(new[] { new ScoreNote(0, W, 57), new ScoreNote(W, W, 55), new ScoreNote(2 * W, M, 59), new ScoreNote(2 * W + M, M, 57) }, tenor);
    }

    [Fact]
    public void NoSixthWithoutAHeldFourth()
        => Assert.Empty(HeldNotesAtCadences.FindSixths(FourthFalls((W, 65)).Voices, DDorian));

    [Fact]
    public void AFifthLeftForTheGoalsNote_IsStruckAgainInstead()
    {
        // The alto leaves A for D while the tenor has the third.
        var score = Score(Rising, Line((W, 69), (W, 69), (W, 62)), Line((W, 65), (W, 64), (W, 65)), Line((W, 50), (W, 45), (W, 50)));
        var left = Assert.Single(HeldNotesAtCadences.FindFifthsLeft(score.Voices, DDorian));
        Assert.Equal("the goal's note", left.What);
        Assert.Null(HeldNotesAtCadences.FifthKeptRefused(score, left, Palestrina()));
        Assert.Equal(new[] { 69, 69, 69 }, HeldNotesAtCadences.WithTheFifthKept(score.Voices, left)[1].Select(n => n.Pitch));
    }

    [Fact]
    public void TheFallFromTheFifthToTheThird_BesideTheGoalsNote_IsLeftAlone()
        => Assert.Empty(HeldNotesAtCadences.FindFifthsLeft(Score(
            Rising, Line((W, 69), (W, 69), (W, 65)), Line((W, 65), (W, 64), (W, 62)), Line((W, 50), (W, 45), (W, 50))).Voices, DDorian));

    [Fact]
    public void WhereTwoVoicesChangePlaces_OneKeepsTheFifth_AndTheOtherRisesToTheThird()
    {
        var score = Score(Rising, Line((W, 69), (W, 69), (W, 65)), Line((W, 65), (W, 64), (W, 57)), Line((W, 50), (W, 45), (W, 50)));
        var left = Assert.Single(HeldNotesAtCadences.FindFifthsLeft(score.Voices, DDorian));
        var kept = HeldNotesAtCadences.WithTheFifthKept(score.Voices, left);
        Assert.Equal(69, kept[1][2].Pitch);
        Assert.Equal(65, kept[2][2].Pitch);
    }

    [Fact]
    public void AFifthKept_IsRefusedWhereItLeadsToParallelOctaves()
    {
        // After the arrival the alto and the bass would both go up a tone or more from A over D to a fifth again.
        var score = Score(Rising, Line((W, 69), (W, 69), (M, 62), (M, 71)), Line((W, 65), (W, 64), (W, 65)), Line((W, 50), (W, 45), (M, 50), (M, 52)));
        var left = Assert.Single(HeldNotesAtCadences.FindFifthsLeft(score.Voices, DDorian));
        Assert.Equal("parallel fifths or octaves", HeldNotesAtCadences.FifthKeptRefused(score, left, Palestrina()));
    }

    [Theory]
    [InlineData(7, 12, 7, 2, true)]    // the fifth to the fifth an octave higher
    [InlineData(7, 0, 7, 2, false)]    // the fifth struck again
    [InlineData(2, 5, 7, 7, true)]     // the second to the fifth, the other voice having stood there
    [InlineData(2, 5, 7, 5, false)]
    [InlineData(7, -4, 3, 2, false)]   // the fall to the third
    public void TheTwoMovesTheSearchIsRefused(int before, int moved, int at, int other, bool refused)
        => Assert.Equal(refused, JointVoiceSearchEngine.ChangesPlacesAtTheArrival(before, moved, at, other));

    [Fact]
    public void AFifthKept_IsRefusedWhereTheNextNoteIsAPassingDissonance_ThenReachedByALeap()
    {
        // The alto's E after D passes against the bass's D; from A it would be reached by a leap.
        var score = Score(Rising, Line((W, 69), (W, 69), (M + M / 2, 62), (M / 2, 64), (W, 65)),
            Line((W, 65), (W, 64), (W, 65)), Line((W, 50), (W, 45), (W, 50)));
        var left = Assert.Single(HeldNotesAtCadences.FindFifthsLeft(score.Voices, DDorian));
        Assert.NotNull(HeldNotesAtCadences.FifthKeptRefused(score, left, Palestrina()));
    }
}
