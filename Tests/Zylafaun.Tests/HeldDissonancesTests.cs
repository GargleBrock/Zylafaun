using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C191 (2026-12-19): a note held over a semibreve's beginning that is dissonant there
/// with a note struck there and falls a step, and what stands around it; and every voice on one
/// note name at a semibreve's beginning. Four written voices over a frame that is not heard.
/// </summary>
public class HeldDissonancesTests
{
    private readonly ITestOutputHelper _output;
    public HeldDissonancesTests(ITestOutputHelper output) => _output = output;

    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly SonorityProfile Without = new(
        HeldDissonanceAgainstOneNoteNameRefused: false, HeldDissonanceOthersOnOnePitchRefusedShare: 0,
        HeldDissonanceStraightBackRefused: false, EveryVoiceOnOneNoteNameRefused: false, HeldDissonanceDoubledRefused: false,
        RestruckDissonanceResolutionSoundingRefused: false, RestruckDissonanceUnderAMinimRefused: false);

    // As shipped the rule on one pitch holds in 95 bars of 100; here in every bar.
    private static readonly SonorityProfile InEveryBar = new(HeldDissonanceOthersOnOnePitchRefusedShare: 1);

    private static JointVoiceSearchSuccess? Solve(SonorityProfile profile, long seed)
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
                Slot("Free voice 3 (above)", true, 3, 67, 81),
                Slot("Free voice 2 (above)", true, 2, 60, 74),
                Slot("Free voice 1 (above)", true, 1, 53, 69),
                Slot("Free voice 1 (below)", false, 1, 43, 60),
            },
            new List<(ulong, ulong)> { (0UL, (ulong)(tones.Length * W)) }, mode, RuleWeights.None, Seed: seed, SonorityProfile: profile);
        return new JointVoiceSearchEngine(policy).Solve(request) as JointVoiceSearchSuccess;
    }

    private sealed record Note(long Start, long End, int Pitch);

    /// <summary>The faults of a piece, by rule: 1 one note name, 2 one pitch, 3 straight back,
    /// 4 every voice on one note name, 5 another voice on the held note's own name where it is
    /// dissonant with the lowest voice; of a dissonance struck again on the semibreve's first minim,
    /// 6 another voice already sounds the note it falls to, 7 it lasts less than a minim; 8 and 9 the
    /// same two on the second minim.</summary>
    private static int[] Faults(JointVoiceSearchSuccess r, List<string>? places = null)
    {
        var voices = r.Voices.Select(v =>
        {
            var list = new List<Note>();
            foreach (var e in v.Events.OrderBy(e => e.StartChronons)) list.Add(new Note(e.StartChronons, e.StartChronons + e.LengthChronons, e.Pitch));
            return list;
        }).ToList();
        Note? At(int v, long t) => voices[v].FirstOrDefault(n => n.Start <= t && n.End > t);
        var faults = new int[9];
        long end = voices.Max(v => v[^1].End);
        for (long t = W; t < end - W; t += W / 2)
        {
            bool semibreve = t % W == 0;
            var now = Enumerable.Range(0, voices.Count).Select(v => At(v, t)).ToArray();
            var sounding = now.Where(n => n is not null).Select(n => n!).ToList();
            if (sounding.Count < 3) continue;
            if (semibreve && t >= 2 * W && sounding.Count >= 4 && sounding.Select(n => n.Pitch % 12).Distinct().Count() == 1) faults[3]++;
            int lowest = sounding.Min(n => n.Pitch);
            for (int v = 0; v < voices.Count; v++)
            {
                if (now[v] is not { } held) continue;
                int i = voices[v].IndexOf(held);
                if (held.Start == t && i > 0 && voices[v][i - 1].End == t && voices[v][i - 1].Pitch == held.Pitch && i + 1 < voices[v].Count
                    && voices[v][i + 1].Start == held.End && held.Pitch - voices[v][i + 1].Pitch is 1 or 2
                    && ((held.Pitch != lowest && Dissonant(held.Pitch, lowest, lowest))
                        || now.Where((n, w) => w != v && n is not null).Any(n => n!.Start == t && Dissonant(n.Pitch, held.Pitch, lowest))))
                {
                    if (now.Where((n, w) => w != v && n is not null).Any(n => n!.Pitch % 12 == voices[v][i + 1].Pitch % 12)) faults[semibreve ? 5 : 7]++;
                    if (held.End - held.Start < W / 2) faults[semibreve ? 6 : 8]++;
                }
                if (!semibreve || held.Start >= t) continue;
                if (i + 1 >= voices[v].Count || voices[v][i + 1].Start != held.End || held.Pitch - voices[v][i + 1].Pitch is not (1 or 2)) continue;
                if (held.End >= t + W) continue;
                var others = now.Where((n, w) => w != v && n is not null).Select(n => n!).ToList();
                if (!others.Any(o => o.Start == t && Dissonant(o.Pitch, held.Pitch, lowest))) continue;
                // A voice that doubles the held note's own name is left out of the count.
                if (others.Count >= 3 && others.Select(o => o.Pitch % 12).Where(n => n != held.Pitch % 12).Distinct().Count() == 1) faults[0]++;
                if (others.Select(o => o.Pitch).Distinct().Count() < others.Count) faults[1]++;
                if (others.Select(o => o.Pitch).Distinct().Count() < others.Count || (others.Count >= 3 && others.Select(o => o.Pitch % 12).Where(n => n != held.Pitch % 12).Distinct().Count() == 1))
                    places?.Add($"bar {t / W + 1}, voice {v + 1} held: " + string.Join(" / ", voices.Select(l => string.Join(" ", l.Where(n => n.End > t - W && n.Start < t + W).Select(n => $"{n.Pitch}@{(n.Start - t) * 4.0 / W:0.##}:{(n.End - n.Start) * 4.0 / W:0.##}")))));
                if (held.Pitch != lowest && Dissonant(held.Pitch, lowest, lowest) && others.Any(o => o.Pitch % 12 == held.Pitch % 12))
                {
                    faults[4]++;
                    places?.Add($"bar {t / W + 1}, voice {v + 1} held {held.Pitch} and doubled: " + string.Join(" ", now.Select(n => n is null ? "-" : $"{n.Pitch}@{(n.Start - t) * 4.0 / W:0.##}")));
                }
                var fell = voices[v][i + 1];
                if (fell.End - fell.Start <= W / 4 && i + 2 < voices[v].Count && voices[v][i + 2].Start == fell.End && voices[v][i + 2].Pitch == held.Pitch) faults[2]++;
            }
        }
        return faults;
    }

    private static bool Dissonant(int a, int b, int lowest) => (Math.Abs(a - b) % 12) switch
    {
        1 or 2 or 6 or 10 or 11 => true,
        5 => Math.Min(a, b) == lowest,
        _ => false,
    };

    [Fact]
    public void FourVoices_HoldNoneOfTheFaults_AndHoldSomeWithoutTheRules()
    {
        var with = new int[9]; var without = new int[9]; int solved = 0, solvedWithout = 0;
        foreach (var (seed, r, q) in SideBySide.Compose(Enumerable.Range(1, 32), seed => (seed, Solve(InEveryBar, seed), Solve(Without, seed))))
        {
            if (r is not null) { solved++; var places = new List<string>(); var f = Faults(r, places); foreach (string place in places) _output.WriteLine($"seed {seed}, {place}"); for (int i = 0; i < 9; i++) with[i] += f[i]; }
            if (q is not null) { solvedWithout++; var f = Faults(q); for (int i = 0; i < 9; i++) without[i] += f[i]; }
        }
        _output.WriteLine($"with the rules: {solved} of 32, faults {string.Join(" ", with)}; without: {solvedWithout} of 32, faults {string.Join(" ", without)}");
        Assert.True(solved >= 16, $"{solved} of 32 solved");
        Assert.Equal(new int[9], with);
        Assert.True(without.Skip(4).All(n => n > 0), "no fault without the rules: the test shows nothing");
    }

    [Fact]
    public void TheSevenValuesAsShipped()
    {
        var s = new SonorityProfile();
        Assert.True(s.HeldDissonanceAgainstOneNoteNameRefused);
        Assert.Equal(0.95, s.HeldDissonanceOthersOnOnePitchRefusedShare);
        Assert.True(s.HeldDissonanceStraightBackRefused);
        Assert.True(s.EveryVoiceOnOneNoteNameRefused);
        Assert.True(s.HeldDissonanceDoubledRefused);
        Assert.True(s.RestruckDissonanceResolutionSoundingRefused);
        Assert.True(s.RestruckDissonanceUnderAMinimRefused);
    }
}
