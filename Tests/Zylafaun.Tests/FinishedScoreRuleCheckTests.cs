using System.Collections.Immutable;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C98 stage two: the dissonance refusals separated from the search,
/// and the checker that asks every refusal of a note in a finished score.
/// </summary>
public class FinishedScoreRuleCheckTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ModeContext DDorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static RuleCheckStyle Palestrina() => new(
        new GrammarParser(IntervalTables.Renaissance),
        new SonorityTensionOracle(DDorian).CreatePolicy(),
        PalestrinaCorpusProfiles.Sonority,
        PalestrinaCorpusProfiles.Melodic);

    /// <summary>Two voices in semibreves, one cadence arriving on D3 at the
    /// third: upper A3 G3 A3 over lower D3 E3 D3 (a fifth, a minor third, a
    /// fifth).</summary>
    private static FinishedScore TwoVoices() => new(
        new[]
        {
            new[] { new ScoreNote(0, W, 57), new ScoreNote(W, W, 55), new ScoreNote(2 * W, W, 57) },
            new[] { new ScoreNote(0, W, 50), new ScoreNote(W, W, 52), new ScoreNote(2 * W, W, 50) },
        },
        DDorian,
        new[] { (2 * W, 50) });

    [Fact]
    public void TheWrittenConsonance_IsRefusedByNothing()
        => Assert.Empty(FinishedScoreRuleCheck.Refusals(TwoVoices(), Palestrina(), voice: 0, noteIndex: 1, pitch: 55));

    [Fact]
    public void ASecondStruckWithTheBassOnTheDownbeat_IsRefusedByThePairGate()
        => Assert.Contains(DissonanceRefusalRules.PairCategorical,
            FinishedScoreRuleCheck.Refusals(TwoVoices(), Palestrina(), voice: 0, noteIndex: 1, pitch: 53));

    [Fact]
    public void Check_ListsTheWrittenPitchAmongTheAllowed_AndLeavesTheSecondOut()
    {
        var check = FinishedScoreRuleCheck.Check(TwoVoices(), Palestrina(), voice: 0, noteIndex: 1, lowest: 50, highest: 62);
        Assert.Empty(check.WrittenRefusals);
        Assert.Contains(55, check.AllowedPitches);
        Assert.DoesNotContain(53, check.AllowedPitches);
    }

    [Fact]
    public void TheMetricClass_ReadsTheVoicesAttacksInItsSemibreve()
    {
        Assert.Equal(NoteMetricClass.StrongMinim, DissonanceRefusalRules.MetricClassOf(2, 0, isStrong: true));
        Assert.Equal(NoteMetricClass.WeakMinim, DissonanceRefusalRules.MetricClassOf(2, 1, isStrong: false));
        Assert.Equal(NoteMetricClass.WeakMinim, DissonanceRefusalRules.MetricClassOf(1, 0, isStrong: false)); // the suspension attack
        Assert.Equal(NoteMetricClass.OffTheMinimGrid, DissonanceRefusalRules.MetricClassOf(4, 1, isStrong: false));
        Assert.Equal(NoteMetricClass.Ungridded, DissonanceRefusalRules.MetricClassOf(0, -1, isStrong: false));
    }

    [Fact]
    public void ASuspendedTone_IsPreparedWhenHeldOrRestruck_AndResolvesDownByStep()
    {
        Assert.True(DissonanceRefusalRules.IsPrepared(attacksHere: false, previousPitch: null, previousAbuts: false, pitch: 60));
        Assert.True(DissonanceRefusalRules.IsPrepared(attacksHere: true, previousPitch: 60, previousAbuts: true, pitch: 60));
        Assert.False(DissonanceRefusalRules.IsPrepared(attacksHere: true, previousPitch: 62, previousAbuts: true, pitch: 60));
        Assert.True(DissonanceRefusalRules.ResolvesDownByStep(60, 59));
        Assert.True(DissonanceRefusalRules.ResolvesDownByStep(60, 58));
        Assert.False(DissonanceRefusalRules.ResolvesDownByStep(60, 62));
        Assert.True(DissonanceRefusalRules.ObligationAllows(null, 70));
        Assert.False(DissonanceRefusalRules.ObligationAllows(60, 62));
    }

    [Fact]
    public void TheCeiling_TheOutlierLine_AndTheCulprit()
    {
        // A tension that is the count of semitone clashes, so the culprit is
        // the tone in the most of them.
        static double Clashes(System.ReadOnlySpan<int> p)
        {
            int n = 0;
            for (int a = 0; a < p.Length; a++)
                for (int b = a + 1; b < p.Length; b++)
                    if (System.Math.Abs(p[a] - p[b]) % 12 is 1 or 11) n += 10;
            return n;
        }
        static double ClashesWithout(System.ReadOnlySpan<int> p, int k)
        {
            System.Span<int> q = stackalloc int[p.Length - 1];
            for (int i = 0, w = 0; i < p.Length; i++)
                if (i != k) q[w++] = p[i];
            return Clashes(q);
        }
        var policy = new SonorityPolicy(Clashes, ClashesWithout, Limit: 5);
        Assert.Equal(5.0, DissonanceRefusalRules.StableLimit(policy, 1.0, 1.0));
        Assert.Equal(7.5, DissonanceRefusalRules.StableLimit(policy, DissonanceRefusalRules.TransitionalLimitScale, 1.0));
        var (culprit, drop) = DissonanceRefusalRules.Culprit(policy, new[] { 60, 61, 62 }, 20);
        Assert.Equal(1, culprit);   // C-sharp clashes with both
        Assert.Equal(20, drop);
        Assert.False(DissonanceRefusalRules.IsUnresolvable(20, drop, 5));
        Assert.True(DissonanceRefusalRules.IsOutlier(policy, PalestrinaCorpusProfiles.Sonority, 20, 1.0));
    }
}
