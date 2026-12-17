using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C190 (2026-12-16): the weak opening, the two forms of a degree straight after one
/// another in two voices, and the fifth of a diminished triad falling silent under its root.
/// Three written voices over a frame that is not heard, all beginning together.
/// </summary>
public class OpeningAndFormsTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly SonorityProfile Without = new(
        OtherFormStraightAfterRefused: false, DiminishedFifthSilentUnderItsRootRefused: false,
        OpeningChordOnItsRoot: false, OpeningConsonantMinimsForCrotchets: 0, OpeningSixthRefusedShare: 0,
        OpeningPassingDissonanceRefusedShare: 0, OpeningLowestVoiceOtherDegreePrice: 0);

    private static JointVoiceSearchSuccess? Solve(SonorityProfile profile, long seed) => TritoneRuleTests.SolveForOpening(profile, seed);

    private static List<int> At(JointVoiceSearchSuccess r, long moment)
        => r.Voices.SelectMany(v => v.Events.Where(e => e.StartChronons <= moment && e.StartChronons + e.LengthChronons > moment).Select(e => e.Pitch)).ToList();

    [Fact]
    public void ThreeVoicesTogether_BeginOnAChordOnItsRoot_AndHoldNoDissonanceOnAMinimForTwoBars()
    {
        int solved = 0, weakWithout = 0;
        for (long seed = 1; seed <= 24; seed++)
        {
            var with = Solve(new SonorityProfile(), seed);
            if (with is not null)
            {
                solved++;
                Assert.False(Weak(with), $"seed {seed}");
            }
            var without = Solve(Without, seed);
            if (without is not null && Weak(without)) weakWithout++;
        }
        Assert.True(solved >= 16, $"{solved} of 24 solved");
        Assert.True(weakWithout > 0, "no opening was weak without the rule: the test shows nothing");
    }

    private static bool Weak(JointVoiceSearchSuccess r)
    {
        for (int minim = 0; minim < 4; minim++)
        {
            var notes = At(r, minim * W / 2);
            if (notes.Count < 3) continue;
            int low = notes.Min();
            var above = notes.Select(p => (p - low) % 12).ToList();
            if (above.Any(i => i is 1 or 2 or 5 or 6 or 10 or 11)) return true;
            if (notes.Any(a => notes.Any(b => Math.Abs(a - b) % 12 is 1 or 2 or 10 or 11))) return true;
            if (minim == 0 && (above.Any(i => i is 8 or 9) || !above.Any(i => i is 3 or 4 or 7))) return true;
        }
        return false;
    }

    /// <summary>An agent applied where other music sounds in the bar before its span writes no
    /// opening there; at the piece's start, or after silence, it does.</summary>
    [Fact]
    public void AfterOtherMusic_TheOpeningRulesAreOff_AndTheTwoOthersStand()
    {
        var after = new SonorityProfile().WithoutTheOpeningRules();
        Assert.False(after.OpeningChordOnItsRoot);
        Assert.Equal(0, after.OpeningConsonantMinimsForCrotchets);
        Assert.Equal(0.0, after.OpeningSixthRefusedShare);
        Assert.Equal(0.0, after.OpeningPassingDissonanceRefusedShare);
        Assert.Equal(0.0, after.OpeningLowestVoiceOtherDegreePrice);
        Assert.True(after.OtherFormStraightAfterRefused);
        Assert.True(after.DiminishedFifthSilentUnderItsRootRefused);

        var melody = Enumerable.Range(0, 8).Select(i => new VoiceEvent(i * W, W, new[] { 62, 64, 65, 67, 69, 67, 64, 62 }[i])).ToList();
        var score = SpanTechniqueTrial.ScoreWith(14, "Dorian", 62, 3, melody, null, "opening after other music (test)");
        int staff = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        bool Follows(ulong fromBar) => Zylafaun.Services.Composing.CounterpointAgentApplication.Prepare(score,
            new ChrononSpan(fromBar * (ulong)W, 4 * (ulong)W), ChordalBlockOpeningTests.Agent(), 1, melodyChannel: staff, captureAnnotations: false).Request!.FollowsOtherMusic;
        Assert.False(Follows(2));   // the melody's first note: silence before
        Assert.True(Follows(5));    // three notes of the melody before
    }

    [Fact]
    public void TheNineValuesAsShipped()
    {
        var s = new SonorityProfile();
        Assert.True(s.OtherFormStraightAfterRefused);
        Assert.True(s.DiminishedFifthSilentUnderItsRootRefused);
        Assert.True(s.OpeningChordOnItsRoot);
        Assert.Equal(8, s.OpeningConsonantMinimsForCrotchets);
    }
}
