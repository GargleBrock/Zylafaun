using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Designs;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>Ruling C207: the top voice's high points, chosen before anything else of it is written.</summary>
public class TopVoiceHighPointsTests
{
    private static readonly ModeContext Dorian = new(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11));
    private static readonly Ambitus Range = new(60, 76);
    private static readonly ulong[] Twelve = Enumerable.Repeat(1000UL, 12).ToArray();

    private static MelodicProfile Style(double once) => new() { TopVoiceCeilingOnceShare = once };

    private static List<int> Reaching(IReadOnlyList<int> heights)
        => Enumerable.Range(0, heights.Count).Where(p => heights[p] == Range.Highest).ToList();

    [Fact]
    public void TwoPhrasesReachTheHighestNote_OneEarlyAndOneNearTheEnd()
    {
        for (long seed = 1; seed <= 200; seed++)
        {
            var reaching = Reaching(TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, Style(once: 0)));
            Assert.Equal(2, reaching.Count);
            Assert.InRange(reaching[0], 0, 3);
            Assert.InRange(reaching[1], 8, 11);
        }
    }

    [Fact]
    public void AtTheStylesShareOnePhraseAloneReachesIt()
    {
        for (long seed = 1; seed <= 50; seed++)
            Assert.Single(Reaching(TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, Style(once: 1))));
        int alone = Enumerable.Range(1, 1000).Count(seed => Reaching(TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, Style(once: 0.2))).Count == 1);
        Assert.InRange(alone, 160, 240);
        Assert.Equal(new[] { Range.Highest }, TopVoiceHighPoints.Draw(3, new[] { 1000UL }, Range, Dorian, Style(once: 0)));
    }

    [Fact]
    public void TheOtherPhrasesStopStepsOfTheModeBelowIt_AndASeedGivesOnePlan()
    {
        var below = new List<int>();
        for (long seed = 1; seed <= 200; seed++)
        {
            var heights = TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, Style(once: 0));
            Assert.Equal(heights, TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, Style(once: 0)));
            below.AddRange(heights.Where(h => h != Range.Highest));
        }
        Assert.All(below, h => Assert.True(Dorian.IsInMode(h) && h < Range.Highest && h >= Range.Lowest + 7));
        // One step below in some 45 of 100 phrases, as in Palestrina's.
        Assert.InRange(below.Count(h => h == 74) / (double)below.Count, 0.40, 0.50);
    }

    [Fact]
    public void ALongPhraseIsChosenBeforeAShortOne()
    {
        var lengths = Twelve.ToArray();
        lengths[1] = 100_000;   // in the first third
        int there = Enumerable.Range(1, 200).Count(seed => TopVoiceHighPoints.Draw(seed, lengths, Range, Dorian, Style(once: 0))[1] == Range.Highest);
        Assert.True(there > 170, $"{there} of 200");
    }

    [Fact]
    public void TheHighestNoteIsNeverATritoneAboveTheFinal()
    {
        var lydian = new ModeContext(65, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11));
        Assert.Equal(69, TopVoiceHighPoints.HighestNote(new Ambitus(55, 71), lydian));
        Assert.Equal(76, TopVoiceHighPoints.HighestNote(Range, Dorian));
    }

    [Fact]
    public void AVoicesRangeEndsAtThePhrasesHeight()
    {
        var voice = new FreeVoiceSlotSpec("Soprano", true, 0, Range, HighestByPhrase: new[] { 76, 72 });
        Assert.Same(voice, voice.In(0));
        Assert.Equal(new Ambitus(60, 72), voice.In(1).Window);
        Assert.Equal(76, voice.HighestIn(5));   // a phrase the plan does not know: the range alone
    }

    /// <summary>First amendment: as many phrases as the style's pieces have, and wherever they fall.</summary>
    [Fact]
    public void WhereTheStyleHasNoEarlyAndLate_AsManyPhrasesAsItsSharesSay_AnywhereInThePiece()
    {
        var style = new MelodicProfile
        {
            TopVoiceCeilingOnceShare = 0, HighestNoteEarlyAndLate = false,
            HighestNoteInMorePhrasesShares = new double[] { 0, 50, 0, 0, 50, 0, 0 },   // three phrases or six
        };
        var plans = Enumerable.Range(1, 400).Select(seed => Reaching(TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, style))).ToList();
        Assert.All(plans, r => Assert.True(r.Count is 3 or 6, $"{r.Count}"));
        Assert.InRange(plans.Count(r => r.Count == 3), 160, 240);
        Assert.Contains(plans, r => r.All(p => p > 3));    // no early one
        Assert.Contains(plans, r => r.All(p => p < 8));    // no late one
        Assert.All(Enumerable.Range(0, 12), p => Assert.Contains(plans, r => r.Contains(p)));
        // Never more than the piece has phrases.
        Assert.Equal(2, Reaching(TopVoiceHighPoints.Draw(1, new[] { 1000UL, 1000UL }, Range, Dorian, style)).Count);
    }

    [Fact]
    public void WithEarlyAndLate_AndMorePhrases_OneIsEarlyAndOneIsLate()
    {
        var style = new MelodicProfile { TopVoiceCeilingOnceShare = 0, HighestNoteInMorePhrasesShares = new double[] { 0, 0, 100, 0, 0, 0, 0 } };
        for (long seed = 1; seed <= 200; seed++)
        {
            var reaching = Reaching(TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, style));
            Assert.Equal(4, reaching.Count);
            Assert.InRange(reaching[0], 0, 3);
            Assert.InRange(reaching[^1], 8, 11);
        }
    }

    /// <summary>Second amendment, his "Could we try reselecting the high points? ... They could be shuffled in time
    /// just a bit": where a piece is stuck, the kept music's heights stay, and each highest note to come goes to
    /// a phrase beside the one it was first planned for. No pitch of the plan is lost or added.</summary>
    [Fact]
    public void ChosenAgain_TheKeptPhrasesStay_AndTheHighestNotesToComeMoveByOnePhraseAtMost()
    {
        int differ = 0;
        foreach (var style in new[] { PalestrinaCorpusProfiles.Melodic, LassusProfiles.Melodic, GesualdoProfiles.Melodic })
            for (long seed = 1; seed <= 200; seed++)
            {
                var first = TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, style);
                IReadOnlyList<int> now = first;
                for (int choice = 1; choice <= 3; choice++)
                {
                    int stuckIn = 4 + choice, kept = stuckIn - 2;
                    var again = TopVoiceHighPoints.ChosenAgain(first, now, kept, stuckIn, choice, seed, Twelve, Range, style);
                    Assert.Equal(again, TopVoiceHighPoints.ChosenAgain(first, now, kept, stuckIn, choice, seed, Twelve, Range, style));
                    if (again is null) continue;
                    Assert.NotEqual(now, again);
                    Assert.Equal(now.Take(kept), again.Take(kept));
                    Assert.Equal(first.OrderBy(h => h), again.OrderBy(h => h));
                    var (planned, moved) = (Reaching(first), Reaching(again));
                    for (int n = 0; n < planned.Count; n++)
                    {
                        Assert.InRange(moved[n], planned[n] - 1, planned[n] + 1);
                        if (style.HighestNoteEarlyAndLate) Assert.Equal(planned[n] < 6, moved[n] < 6);
                    }
                    if (choice == 2) differ++;
                    now = again;
                }
            }
        Assert.True(differ > 400, $"{differ} plans changed a second time");
    }

    /// <summary>C207 third amendment: the way down from the highest note, E5 at a semibreve's end,
    /// to D5, against one other note.</summary>
    [Theory]
    [InlineData(65, 65, 0, 8, false, false, true)]     // F4 held: a sixth
    [InlineData(64, 64, 0, 8, false, false, false)]    // E4 held through: a seventh, on a strong beat
    [InlineData(69, 69, 0, 8, false, false, true)]     // A4 held, a fourth, not under the lowest voice: allowed
    [InlineData(69, 69, 0, 8, false, true, false)]     // the same of the lowest voice: a dissonance
    [InlineData(69, 69, 0, 8, true, false, false)]     // the same of a note planned: refused, as the search refuses it
    [InlineData(57, 55, 4, 8, false, false, false)]    // A3 to G3 under E5 to D5: fifths in parallel
    [InlineData(55, 55, 0, 8, false, false, true)]     // G3 held: a sixth to a fifth
    public void TheWayDownFromTheHighestNote_IsJudgedAgainstWhatIsKnown(int before, int now, int start, int end, bool planned, bool lowest, bool canBeSung)
    {
        long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
        var beside = new List<JointVoiceSearchEngine.KnownNote> { new(before, now, start * crotchet, end * crotchet, planned, lowest) };
        Assert.Equal(canBeSung, JointVoiceSearchEngine.StepCanBeSung(beside, 76, 74, 4 * crotchet));
    }

    [Fact]
    public void ACrotchetPassingInsideAHeldNote_IsAWayDown()
    {
        long crotchet = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4;
        var beside = new List<JointVoiceSearchEngine.KnownNote> { new(64, 64, 0, 8 * crotchet, true, true) };   // E4 held for two semibreves
        Assert.True(JointVoiceSearchEngine.StepCanBeSung(beside, 76, 74, 3 * crotchet));    // D5 on the fourth crotchet
        Assert.False(JointVoiceSearchEngine.StepCanBeSung(beside, 76, 74, 2 * crotchet));   // on the third
        Assert.False(JointVoiceSearchEngine.StepCanBeSung(beside, 76, 74, 7 * crotchet));   // the held note ends with it
    }

    [Fact]
    public void ChosenAgain_WhereEveryPhraseIsKept_ThereIsNoOtherPlan()
    {
        var first = TopVoiceHighPoints.Draw(1, Twelve, Range, Dorian, Style(once: 0));
        Assert.Null(TopVoiceHighPoints.ChosenAgain(first, first, 12, 11, 1, 1, Twelve, Range, Style(once: 0)));
        Assert.Null(TopVoiceHighPoints.ChosenAgain(new[] { 76 }, new[] { 76 }, 0, 0, 1, 1, new[] { 1000UL }, Range, Style(once: 0)));
    }

    /// <summary>The plans of the three styles, 12 phrases, against the counts they were made from: in one
    /// phrase alone, and in four or more.</summary>
    [Fact]
    public void EachStylePlansThemByItsOwnHabits()
    {
        (double One, double FourOrMore, double EarlyAndLate) Plans(MelodicProfile style)
        {
            Assert.True(style.TopVoiceCeilingStrength > 0);
            var plans = Enumerable.Range(1, 2000).Select(seed => Reaching(TopVoiceHighPoints.Draw(seed, Twelve, Range, Dorian, style))).ToList();
            return (plans.Count(r => r.Count == 1) / 2000.0, plans.Count(r => r.Count > 3) / 2000.0, plans.Count(r => r[0] < 4 && r[^1] > 7) / 2000.0);
        }
        var palestrina = Plans(PalestrinaCorpusProfiles.Melodic);
        Assert.InRange(palestrina.One, 0.17, 0.23);
        Assert.Equal(0, palestrina.FourOrMore);
        Assert.InRange(palestrina.EarlyAndLate, 0.77, 0.83);   // all the others
        var lassus = Plans(LassusProfiles.Melodic);
        Assert.InRange(lassus.One, 0.38, 0.46);
        Assert.InRange(lassus.FourOrMore, 0.18, 0.27);
        var gesualdo = Plans(GesualdoProfiles.Melodic);
        Assert.InRange(gesualdo.One, 0.19, 0.27);
        Assert.InRange(gesualdo.FourOrMore, 0.39, 0.50);
    }
}
