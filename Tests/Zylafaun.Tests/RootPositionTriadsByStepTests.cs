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
/// Ruling C196 (2026-12-21) with its first amendment: a complete root-position triad does not move a crotchet later to
/// another with every sounding pitch one step away in one direction as heard, whichever voices
/// carry the pitches (as first built: where four voices sound at both chords, and a second such
/// move within the two bars after one where fewer sound). Four written voices over a frame that is not heard.
/// </summary>
public class RootPositionTriadsByStepTests
{
    private readonly ITestOutputHelper _output;
    public RootPositionTriadsByStepTests(ITestOutputHelper output) => _output = output;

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
            // C197 is off in both arms: on, it removes this test's moves (they fall on beats 2 and 4) by itself.
            SonorityProfile: new SonorityProfile(RootPositionTriadsByStepAsHeardRefused: refused, EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused: false));
        using (ByLengthPitchTogetherWriting.PutInForce(ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian")))
            return new JointVoiceSearchEngine(policy).Solve(request) as JointVoiceSearchSuccess;
    }

    private static bool RootPosition(List<int> pitches)
    {
        var names = pitches.Select(p => p % 12).ToHashSet();
        if (names.Count != 3) return false;
        int r = pitches.Min() % 12;
        bool Has(int above) => names.Contains((r + above) % 12);
        return (Has(4) && Has(7)) || (Has(3) && Has(7)) || (Has(3) && Has(6));
    }

    /// <summary>The moves of a whole root-position triad by step as heard: all of them, those with
    /// four voices sounding at both chords, and those within two bars of the one before.</summary>
    private static (int All, int Four, int Near) Moves(JointVoiceSearchSuccess r)
    {
        var voices = r.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList();
        long end = voices.Max(v => v[^1].StartChronons + v[^1].LengthChronons);
        List<int> At(long x) => voices.Select(v => v.FindIndex(e => e.StartChronons <= x && x < e.StartChronons + e.LengthChronons))
            .Select((i, v) => i < 0 ? (int?)null : voices[v][i].Pitch).Where(p => p != null).Select(p => p!.Value).ToList();
        int all = 0, four = 0, near = 0;
        long last = long.MinValue;
        for (long x = Q; x < end; x += Q)
        {
            var a = At(x - Q); var b = At(x);
            if (a.Count < 3 || b.Count < 3 || !RootPosition(a) || !RootPosition(b)) continue;
            bool moved = false;
            foreach (int d in new[] { 1, -1 })
                if (a.All(p => b.Any(o => (o - p) * d is 1 or 2)) && b.All(o => a.Any(p => (o - p) * d is 1 or 2))) moved = true;
            if (!moved) continue;
            all++;
            if (a.Count >= 4 && b.Count >= 4) four++;
            else if (last != long.MinValue && x - last <= 8 * Q) near++;
            last = x;
        }
        return (all, four, near);
    }

    /// <summary>The moves in the piece of a seed, with the rule or without; null where it is not written.</summary>
    internal static (int All, int Four, int Near)? MovesAt(bool refused, long seed) => Solve(refused, seed) is { } r ? Moves(r) : null;

    [Fact]
    public void NoWholeRootPositionTriadMovesByStepWithFourVoicesOrTwiceWithinTwoBars()
    {
        int solved = 0, solvedWithout = 0, all = 0, four = 0, near = 0, allWithout = 0, fourWithout = 0, nearWithout = 0;
        // Since ruling C222 (2026-12-31) such a move arises without the rule at 11 of the seeds 1 to 400:
        // 132, 213, 229, 255, 307, 313, 318, 339, 358, 364, 377. (Ruling C205: at 7 of the seeds 1 to 200,
        // first at 27 and 40; the seeds were 21 to 44.)
        for (long seed = 301; seed <= 324; seed++)
        {
            if (Solve(true, seed) is { } r) { solved++; var m = Moves(r); all += m.All; four += m.Four; near += m.Near; }
            if (Solve(false, seed) is { } q) { solvedWithout++; var m = Moves(q); allWithout += m.All; fourWithout += m.Four; nearWithout += m.Near; }
        }
        _output.WriteLine($"with the rule: {solved} of 24 solved, {all} moves, {four} with four voices, {near} within two bars of one before; "
            + $"without: {solvedWithout} of 24, {allWithout} moves, {fourWithout} with four voices, {nearWithout} within two bars");
        Assert.True(solved >= 12, $"{solved} of 24 solved");
        Assert.Equal(0, all);   // first amendment: every such move is refused

        Assert.True(allWithout > 0, "no such move without the rule: the test shows nothing");
    }

    [Fact]
    public void TheValueAsShipped()
        => Assert.True(new SonorityProfile().RootPositionTriadsByStepAsHeardRefused);
}
