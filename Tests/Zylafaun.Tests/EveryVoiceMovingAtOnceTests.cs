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
/// Ruling C197 (2026-12-21): where four voices sound, they do not all leave their notes for new
/// pitches at once on the second or the fourth crotchet of a bar. Four written voices over a frame
/// that is not heard.
/// </summary>
public class EveryVoiceMovingAtOnceTests
{
    private readonly ITestOutputHelper _output;
    public EveryVoiceMovingAtOnceTests(ITestOutputHelper output) => _output = output;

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
                Slot("Free voice 3 (above)", true, 3, 62, 76),
                Slot("Free voice 2 (above)", true, 2, 57, 72),
                Slot("Free voice 1 (above)", true, 1, 53, 67),
                Slot("Free voice 1 (below)", false, 1, 45, 62),
            },
            new List<(ulong, ulong)> { (0UL, (ulong)(tones.Length * W)) }, mode, RuleWeights.None, Seed: seed,
            SonorityProfile: new SonorityProfile(EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused: refused));
        using (ByLengthPitchTogetherWriting.PutInForce(ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian")))
            return new JointVoiceSearchEngine(policy).Solve(request) as JointVoiceSearchSuccess;
    }

    /// <summary>The second and fourth crotchets of a bar at which four voices sound and every one
    /// of them strikes a new pitch straight after its note before.</summary>
    private static int Places(JointVoiceSearchSuccess r)
    {
        var voices = r.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList();
        long end = voices.Max(v => v[^1].StartChronons + v[^1].LengthChronons);
        int places = 0;
        for (long x = Q; x < end; x += 2 * Q)
        {
            var here = voices.Select(v => v.FindIndex(e => e.StartChronons <= x && x < e.StartChronons + e.LengthChronons)).ToList();
            if (here.Count(i => i >= 0) < 4) continue;
            bool all = true;
            for (int v = 0; v < voices.Count && all; v++)
            {
                int i = here[v];
                if (i < 0) continue;
                var l = voices[v];
                all = l[i].StartChronons == x && i > 0 && l[i - 1].StartChronons + l[i - 1].LengthChronons == x && l[i - 1].Pitch != l[i].Pitch;
            }
            if (all) places++;
        }
        return places;
    }

    [Fact]
    public void FourVoicesDoNotAllMoveAtOnceOnBeatTwoOrFour()
    {
        int solved = 0, solvedWithout = 0, places = 0, placesWithout = 0;
        foreach (var (r, q) in SideBySide.Compose(Enumerable.Range(1, 24), seed => (Solve(true, seed), Solve(false, seed))))
        {
            if (r is not null) { solved++; places += Places(r); }
            if (q is not null) { solvedWithout++; placesWithout += Places(q); }
        }
        _output.WriteLine($"with the rule: {solved} of 24 solved, {places} places; without: {solvedWithout} of 24, {placesWithout} places");
        Assert.True(solved >= 12, $"{solved} of 24 solved");
        Assert.Equal(0, places);
        Assert.True(placesWithout > 0, "no such place without the rule: the test shows nothing");
    }

    [Fact]
    public void TheValueAsShipped()
        => Assert.True(new SonorityProfile().EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused);
}
