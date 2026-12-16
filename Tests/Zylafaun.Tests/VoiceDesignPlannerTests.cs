using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint.Designs;

namespace Zylafaun.Tests;

public class VoiceDesignPlannerTests
{
    private static DesignFacts Facts(long seed = 7, params RestFact[] rests) => new(
        new[]
        {
            new VoiceFact(0, 0, 60, 79), new VoiceFact(1, 1, 55, 72),
            new VoiceFact(2, 2, 48, 67), new VoiceFact(3, 3, 36, 55),
        },
        PhraseCount: 4, rests, seed);

    [Fact]
    public void EveryVoiceGetsAnOwnContourGoalInEveryPhrase_SopranoFirst()
    {
        var goals = VoiceDesignPlanner.Plan(Facts(), new DesignPlannerOptions(PairShare: 0));
        Assert.Equal(16, goals.Count(g => g.Kind == DesignGoalKind.OwnContour));
        Assert.Equal(0, goals[0].Slot);               // soprano first (register rank 0)
        Assert.All(goals, g => Assert.Equal(DesignGoalKind.OwnContour, g.Kind));
    }

    [Fact]
    public void APairedVoiceHasNoOwnContourGoalInThePairedPhrase()
    {
        var goals = VoiceDesignPlanner.Plan(Facts(), new DesignPlannerOptions(PairShare: 1));
        var paired = goals.Where(g => g.Kind == DesignGoalKind.PairedMotion).ToList();
        Assert.NotEmpty(paired);
        foreach (var p in paired)
            Assert.DoesNotContain(goals, g => g.Kind == DesignGoalKind.OwnContour
                                              && g.Slot == p.Slot && g.Phrase == p.Phrase);
        // The outer voices (never paired) keep an own-contour goal in every phrase.
        Assert.Equal(4, goals.Count(g => g.Kind == DesignGoalKind.OwnContour && g.Slot == 0));
        Assert.Equal(4, goals.Count(g => g.Kind == DesignGoalKind.OwnContour && g.Slot == 3));
    }

    [Fact]
    public void PairsAreMadeEvenWhenTheOwnContourKindIsOff()
    {
        var goals = VoiceDesignPlanner.Plan(Facts(), new DesignPlannerOptions(OwnStrength: 0, PairShare: 1));
        Assert.NotEmpty(goals);
        Assert.All(goals, g => Assert.Equal(DesignGoalKind.PairedMotion, g.Kind));
    }

    [Fact]
    public void PairedGoalsAreInnerOnly_AdjacentRank_AndNeverMutual()
    {
        var goals = VoiceDesignPlanner.Plan(Facts(), new DesignPlannerOptions(PairShare: 1));
        var paired = goals.Where(g => g.Kind == DesignGoalKind.PairedMotion).ToList();
        Assert.NotEmpty(paired);
        Assert.All(paired, g => Assert.Contains(g.Slot, new[] { 1, 2 }));            // inner voices
        Assert.All(paired, g => Assert.Equal(1, System.Math.Abs(g.Slot - g.PartnerSlot))); // adjacent
        Assert.DoesNotContain(paired, g => paired.Any(h =>
            h.Phrase == g.Phrase && h.Slot == g.PartnerSlot && h.PartnerSlot == g.Slot));
    }

    [Fact]
    public void NoVoiceIsPairedWithAPartnerThatRests()
    {
        var rests = Enumerable.Range(0, 4).Select(p => new RestFact(2, p)).ToArray();
        var goals = VoiceDesignPlanner.Plan(Facts(7, rests), new DesignPlannerOptions(PairShare: 1));
        Assert.DoesNotContain(goals, g => g.Kind == DesignGoalKind.PairedMotion
                                          && (g.PartnerSlot == 2 || g.Slot == 2));
    }

    [Fact]
    public void ZeroStrengthSwitchesAKindOff()
    {
        var none = VoiceDesignPlanner.Plan(Facts(), new DesignPlannerOptions(OwnStrength: 0, PairStrength: 0));
        Assert.Empty(none);
    }

    [Fact]
    public void SameFactsSamePlan_AndTheRuleOrderDoesNotChangeADraw()
    {
        var a = VoiceDesignPlanner.Plan(Facts(11), new DesignPlannerOptions());
        var b = VoiceDesignPlanner.Plan(Facts(11), new DesignPlannerOptions());
        Assert.Equal(a, b);
        // The own-contour draws are keyed to voice and phrase: dropping the pairing rule
        // adds own-contour goals in the phrases that were paired and leaves every other
        // own-contour goal exactly as it was.
        var ownOnly = VoiceDesignPlanner.Plan(Facts(11), new DesignPlannerOptions(),
            VoiceDesignPlanner.StandardRules.Where(r => r.Name == "own-contour").ToList());
        var aOwn = a.Where(g => g.Kind == DesignGoalKind.OwnContour).ToList();
        Assert.True(aOwn.Count < ownOnly.Count);
        Assert.All(aOwn, g => Assert.Contains(g, ownOnly));
    }
}
