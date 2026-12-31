using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C193 (2026-12-20): four pitches that lie step by step, each a second from the next, sound
/// together at a crotchet only where exactly two voices strike, both come the same way from the
/// note before and both leave the same way. Four written voices over a frame that is not heard,
/// their ranges close together so that such places arise.
/// </summary>
public class FourPitchesStepByStepTests
{
    private readonly ITestOutputHelper _output;
    public FourPitchesStepByStepTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
    private static readonly long Q = W / 4;

    private static JointVoiceSearchSuccess? Solve(bool refused, long seed)
    {
        int[] tones = { 62, 64, 65, 67, 69, 67, 65, 64, 62, 60, 62, 65, 64, 62 };
        var given = tones.Select((p, i) => new VoiceEvent(i * W, W, p)).ToList();
        var policy = new SonorityPolicy(Tension: _ => 8.2, TensionWithout: (_, _) => 8.2, Limit: 8.2);
        var mode = new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        FreeVoiceSlotSpec Slot(string name, bool above, int stack, int low, int high)
            => new(name, Above: above, StackIndex: stack, new Ambitus(low, high), SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Frame", given, JudgePairwise: true, Sounding: false) },
            new List<FreeVoiceSlotSpec>
            {
                Slot("Free voice 3 (above)", true, 3, 62, 74),
                Slot("Free voice 2 (above)", true, 2, 60, 72),
                Slot("Free voice 1 (above)", true, 1, 57, 69),
                Slot("Free voice 1 (below)", false, 1, 53, 65),
            },
            new List<(ulong, ulong)> { (0UL, (ulong)(tones.Length * W)) }, mode, RuleWeights.None, Seed: seed,
            SonorityProfile: new SonorityProfile(FourPitchesStepByStepNotStruckInParallelRefused: refused));
        using (ByLengthPitchTogetherWriting.PutInForce(ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian")))
            return new JointVoiceSearchEngine(policy).Solve(request) as JointVoiceSearchSuccess;
    }

    /// <summary>The crotchets at which four pitches lie step by step: all of them, and those not
    /// in the form the rule lets stand.</summary>
    private static (int All, int Bad) Places(JointVoiceSearchSuccess r)
    {
        var voices = r.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList();
        long end = voices.Max(v => v[^1].StartChronons + v[^1].LengthChronons);
        int all = 0, bad = 0;
        for (long x = 0; x < end; x += Q)
        {
            var here = voices.Select(v => v.FindIndex(e => e.StartChronons <= x && x < e.StartChronons + e.LengthChronons)).ToList();
            var pitches = here.Select((i, v) => i < 0 ? (int?)null : voices[v][i].Pitch).Where(p => p != null).Select(p => p!.Value).Distinct().OrderBy(p => p).ToList();
            int run = 1, best = 1;
            for (int i = 1; i < pitches.Count; i++) { run = pitches[i] - pitches[i - 1] <= 2 ? run + 1 : 1; best = Math.Max(best, run); }
            if (best < 4) continue;
            all++;
            var struck = Enumerable.Range(0, voices.Count).Where(v => here[v] >= 0 && voices[v][here[v]].StartChronons == x).ToList();
            bool good = struck.Count == 2;
            int come = 0, leave = 0;
            foreach (int v in struck)
            {
                int i = here[v];
                var l = voices[v];
                int c = i > 0 && l[i - 1].StartChronons + l[i - 1].LengthChronons == x ? Math.Sign(l[i].Pitch - l[i - 1].Pitch) : 0;
                int g = i + 1 < l.Count ? Math.Sign(l[i + 1].Pitch - l[i].Pitch) : 0;
                if (c == 0 || g == 0 || (come != 0 && c != come) || (leave != 0 && g != leave)) good = false;
                come = c; leave = g;
            }
            if (!good) bad++;
        }
        return (all, bad);
    }

    [Fact]
    public void FourPitchesStepByStepStandOnlyWhereTwoVoicesComeAndLeaveTheSameWay()
    {
        int solved = 0, solvedWithout = 0, all = 0, bad = 0, allWithout = 0, badWithout = 0;
        foreach (var (r, q) in SideBySide.Compose(Enumerable.Range(1, 24), seed => (Solve(true, seed), Solve(false, seed))))
        {
            if (r is not null) { solved++; var p = Places(r); all += p.All; bad += p.Bad; }
            if (q is not null) { solvedWithout++; var p = Places(q); allWithout += p.All; badWithout += p.Bad; }
        }
        _output.WriteLine($"with the rule: {solved} of 24 solved, {all} places, {bad} not in the form; without: {solvedWithout} of 24, {allWithout} places, {badWithout} not in the form");
        Assert.True(solved >= 12, $"{solved} of 24 solved");
        Assert.Equal(0, bad);
        Assert.True(badWithout > 0, "no such place without the rule: the test shows nothing");
    }

    [Fact]
    public void TheValueAsShipped()
        => Assert.True(new SonorityProfile().FourPitchesStepByStepNotStruckInParallelRefused);
}
