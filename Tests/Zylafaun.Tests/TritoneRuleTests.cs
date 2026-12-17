using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C156 fifth amendment (2026-11-25, his "Try this. rule: neither member of the
/// tritone may leave the tritone by leap. Neither may they move in parallel"): the diminished
/// triad admitted under that rule, an experiment on the style's switch "Diminished triads
/// admitted" (SonorityProfile), off as shipped.
/// </summary>
public class TritoneRuleTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    [Theory]
    [InlineData(new[] { 50, 65, 71 }, true)]          // D below F and B
    [InlineData(new[] { 50, 59, 65, 74 }, true)]      // the third doubled, B below F
    [InlineData(new[] { 38, 65, 71, 77 }, true)]      // the fifth doubled, wide
    [InlineData(new[] { 47, 62, 65 }, false)]         // B lowest
    [InlineData(new[] { 53, 62, 71 }, false)]         // F lowest
    [InlineData(new[] { 50, 65, 69 }, false)]         // D minor
    [InlineData(new[] { 50, 65, 69, 71 }, false)]     // four different notes
    [InlineData(new[] { 65, 71 }, false)]             // the tritone alone
    [InlineData(new[] { 50, 65 }, false)]             // a third alone
    public void ADiminishedTriadWithItsThirdLowest_IsRecognized(int[] pitches, bool expected)
        => Assert.Equal(expected, JointVoiceSearchEngine.ThirdLowestDiminished(pitches));

    /// <summary>Ruling C156 seventh amendment: the switch ships on, with the two rules on,
    /// leaving together onto a fourth allowed, and the three fitted amounts.</summary>
    [Fact]
    public void TheSwitchAndItsSixValuesAsShipped()
    {
        var shipped = new SonorityProfile();
        Assert.True(shipped.DiminishedTriadsAdmitted);
        Assert.True(shipped.TritoneLeftTogetherOntoAFourth);
        Assert.True(shipped.DiminishedTriadsOffTheStrongMinim);
        Assert.True(shipped.DiminishedTriadsAMinimAtMost);
        Assert.Equal(200.0, shipped.DiminishedRootRisesPreference);
        Assert.Equal(400.0, shipped.DiminishedOverDescendingLowestPreference);
        Assert.Equal(400.0, shipped.DiminishedOverStandingLowestPrice);
    }

    private static bool HoldsATritone(ReadOnlySpan<int> pitches, int without = -1)
    {
        for (int i = 0; i < pitches.Length; i++)
            for (int j = i + 1; j < pitches.Length; j++)
                if (i != without && j != without && Math.Abs(pitches[i] - pitches[j]) % 12 == 6) return true;
        return false;
    }

    /// <summary>Three written voices over a frame that is not heard, as the app writes when
    /// the chant is not sung. A sonority holding a tritone measures over the ceiling, as a
    /// diminished triad does in the app.</summary>
    private static JointVoiceSearchResult Solve(bool admitted, long seed, bool noteAgainstNote = false)
        => Solve(new SonorityProfile(DiminishedTriadsAdmitted: admitted), seed, noteAgainstNote);

    /// <summary>His trial rule exactly as he spoke it (the fifth and sixth amendments alone):
    /// the seventh amendment's two rules and three amounts off, and no leaving together.</summary>
    private static readonly SonorityProfile TrialRuleAlone = new(
        DiminishedTriadsAdmitted: true, TritoneLeftTogetherOntoAFourth: false,
        DiminishedTriadsOffTheStrongMinim: false, DiminishedTriadsAMinimAtMost: false,
        DiminishedRootRisesPreference: 0, DiminishedOverDescendingLowestPreference: 0,
        DiminishedOverStandingLowestPrice: 0);

    private static JointVoiceSearchResult Solve(SonorityProfile profile, long seed, bool noteAgainstNote = false)
    {
        int[] tones = { 62, 64, 65, 67, 69, 67, 65, 64, 62, 60, 62, 65, 64, 62 };
        var given = tones.Select((p, i) => new VoiceEvent(i * W, W, p)).ToList();
        var phrases = new List<(ulong, ulong)> { (0UL, (ulong)(tones.Length * W)) };
        var policy = new SonorityPolicy(
            Tension: p => HoldsATritone(p) ? 8.3 : 8.2,
            TensionWithout: (p, drop) => HoldsATritone(p, drop) ? 8.3 : 8.2,
            Limit: 8.2);
        var mode = new ModeContext(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        FreeVoiceSlotSpec Slot(string name, bool above, int stack, int low, int high) => noteAgainstNote
            ? new(name, Above: above, StackIndex: stack, new Ambitus(low, high))
            : new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Frame", given, JudgePairwise: true, Sounding: false) },
            new List<FreeVoiceSlotSpec>
            {
                Slot("Free voice 2 (above)", true, 2, 67, 81),
                Slot("Free voice 1 (above)", true, 1, 57, 72),
                Slot("Free voice 1 (below)", false, 1, 43, 60),
            },
            phrases, mode, RuleWeights.None, Seed: seed,
            SonorityProfile: profile);
        return new JointVoiceSearchEngine(policy).Solve(request);
    }

    /// <summary>The same three voices for OpeningAndFormsTests (ruling C190); null where unsolved.</summary>
    internal static JointVoiceSearchSuccess? SolveForOpening(SonorityProfile profile, long seed)
        => Solve(profile, seed) as JointVoiceSearchSuccess;

    private sealed record Stretch(int Pitch, long Start, long End);

    /// <summary>One stretch for each run of one pitch with no rest inside.</summary>
    private static List<Stretch> Stretches(SolvedVoice voice)
    {
        var list = new List<Stretch>();
        foreach (var e in voice.Events.OrderBy(e => e.StartChronons))
        {
            if (list.Count > 0 && list[^1].Pitch == e.Pitch && list[^1].End == e.StartChronons)
                list[^1] = list[^1] with { End = e.StartChronons + e.LengthChronons };
            else list.Add(new Stretch(e.Pitch, e.StartChronons, e.StartChronons + e.LengthChronons));
        }
        return list;
    }

    /// <summary>Every tritone between two voices of the piece, with what each of its two
    /// notes does at the moment it ends: the semitones it moves by, or null where it sounds
    /// on or a rest follows.</summary>
    private static List<(int? Lower, int? Upper, long At)> TritonesLeft(JointVoiceSearchSuccess success)
    {
        var voices = success.Voices.Select(Stretches).ToList();
        var found = new List<(int? Lower, int? Upper, long At)>();
        for (int a = 0; a < voices.Count; a++)
            for (int b = a + 1; b < voices.Count; b++)
            {
                int i = 0, j = 0;
                while (i < voices[a].Count && j < voices[b].Count)
                {
                    var x = voices[a][i]; var y = voices[b][j];
                    long start = Math.Max(x.Start, y.Start), end = Math.Min(x.End, y.End);
                    if (start < end && x.Pitch != y.Pitch && Math.Abs(x.Pitch - y.Pitch) % 12 == 6)
                    {
                        int? Move(List<Stretch> voice, int index)
                            => voice[index].End > end || index + 1 >= voice.Count || voice[index + 1].Start != voice[index].End
                                ? null : voice[index + 1].Pitch - voice[index].Pitch;
                        int? mx = Move(voices[a], i), my = Move(voices[b], j);
                        found.Add(x.Pitch < y.Pitch ? (mx, my, end) : (my, mx, end));
                    }
                    if (x.End <= y.End) i++; else j++;
                }
            }
        return found;
    }

    private static int ThirdLowestDiminishedTriadsOnAMinim(JointVoiceSearchSuccess success)
    {
        // On the minim grid the ceiling stands as it is; between minims the style's own
        // allowance (SonorityProfile.OffGridCeilingScale) lets passing sonorities through.
        var times = success.Voices.SelectMany(v => v.Events.Select(e => e.StartChronons)).Distinct().Where(t => t % (W / 2) == 0);
        return times.Count(t =>
        {
            int[] pitches = success.Voices
                .Select(v => v.Events.Where(e => e.StartChronons <= t && t < e.StartChronons + e.LengthChronons).ToList())
                .Where(l => l.Count > 0).Select(l => l[0].Pitch).ToArray();
            return JointVoiceSearchEngine.ThirdLowestDiminished(pitches);
        });
    }

    private static readonly long[] Seeds = Enumerable.Range(11, 24).Select(i => (long)i).ToArray();

    /// <summary>With the switch on, no note of a tritone leaves it by more than a tone. With
    /// "Tritone left together onto a fourth" at no (his trial rule as he spoke it) the two
    /// never leave it together in the same direction; at yes, as shipped, they do so only
    /// where they arrive a fourth apart.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithTheSwitchOn_NoTritoneIsLeftByLeap_NorTogetherOtherThanOntoAFourth(bool ontoAFourth)
    {
        int tritones = 0, written = 0;
        var profile = ontoAFourth ? TrialRuleAlone with { TritoneLeftTogetherOntoAFourth = true } : TrialRuleAlone;
        foreach (long seed in Seeds)
        {
            if (Solve(profile, seed) is not JointVoiceSearchSuccess success) continue;
            written++;
            foreach (var (lower, upper, at) in TritonesLeft(success))
            {
                tritones++;
                string where = $"seed {seed}, the tritone ending at semibreve {at / (double)W + 1:0.###}";
                Assert.False(lower is int l && Math.Abs(l) > 2, $"{where}: its lower note leaves by {lower} semitones");
                Assert.False(upper is int u && Math.Abs(u) > 2, $"{where}: its upper note leaves by {upper} semitones");
                if (lower is int l2 && upper is int u2 && l2 != 0 && u2 != 0 && Math.Sign(l2) == Math.Sign(u2))
                    // A tritone is six semitones: a fourth is reached where the upper note moves
                    // one semitone less than the lower.
                    Assert.True(ontoAFourth && u2 - l2 == -1,
                        $"{where}: both notes leave it in the same direction ({lower} and {upper} semitones)");
            }
        }
        Assert.True(written >= Seeds.Length / 2, $"{written} of {Seeds.Length} pieces were written");
        Assert.True(tritones > 0, "no piece held a tritone between two voices, so the rule was not tried");
    }

    // ── Ruling C156 seventh amendment (2026-11-26): where a diminished triad may stand ──

    /// <summary>Every stretch of the piece in which the notes sounding are exactly a
    /// diminished triad with its third lowest: where it begins and where it ends.</summary>
    private static List<(long Start, long End)> ThirdLowestDiminishedStretches(JointVoiceSearchSuccess success)
    {
        var moments = success.Voices.SelectMany(v => v.Events.SelectMany(e => new[] { e.StartChronons, e.StartChronons + e.LengthChronons }))
            .Distinct().OrderBy(t => t).ToList();
        var stretches = new List<(long Start, long End)>();
        long began = -1;
        int rootBefore = -1;
        for (int i = 0; i + 1 < moments.Count; i++)
        {
            long t = moments[i];
            int[] pitches = success.Voices
                .Select(v => v.Events.Where(e => e.StartChronons <= t && t < e.StartChronons + e.LengthChronons).ToList())
                .Where(l => l.Count > 0).Select(l => l[0].Pitch).ToArray();
            int root = JointVoiceSearchEngine.ThirdLowestDiminished(pitches)
                ? JointVoiceSearchEngine.DiminishedRoot(pitches.Aggregate(0, (m, p) => m | 1 << (p % 12))) : -1;
            if (root != rootBefore && began >= 0) { stretches.Add((began, t)); began = -1; }
            if (root >= 0 && began < 0) began = t;
            rootBefore = root;
        }
        if (began >= 0) stretches.Add((began, moments[^1]));
        return stretches;
    }

    /// <summary>With the two rules at yes, as shipped, no diminished triad with its third
    /// lowest begins on a strong minim (the bar's start) and none stands longer than a minim;
    /// with the two rules at no the same seeds hold such triads, so the rules are what keeps
    /// them out. Both sides are written under a strong preference for completing a
    /// diminished triad over any lowest note, so that this small piece holds many.</summary>
    [Fact]
    public void WithTheTwoRules_NoDiminishedTriadBeginsOnAStrongMinim_AndNoneOutlastsAMinim()
    {
        var shipped = new SonorityProfile(DiminishedTriadsAdmitted: true,
            DiminishedOverDescendingLowestPreference: 2000, DiminishedOverStandingLowestPrice: -2000).WithoutTheOpeningRules(); // (C190: this small piece keeps its triads at the opening)
        var unruled = shipped with { DiminishedTriadsOffTheStrongMinim = false, DiminishedTriadsAMinimAtMost = false };
        int ruledTriads = 0, unruledBroken = 0;
        foreach (long seed in Seeds)
        {
            if (Solve(shipped, seed) is JointVoiceSearchSuccess ruled)
                foreach (var (start, end) in ThirdLowestDiminishedStretches(ruled))
                {
                    ruledTriads++;
                    string where = $"seed {seed}, the diminished triad at semibreve {start / (double)W + 1:0.###}";
                    Assert.False(start % W == 0, $"{where} begins on a strong minim");
                    Assert.True(end - start <= W / 2, $"{where} stands for {(end - start) / (double)(W / 4):0.##} crotchets");
                }
            if (Solve(unruled, seed) is JointVoiceSearchSuccess free)
                unruledBroken += ThirdLowestDiminishedStretches(free).Count(s => s.Start % W == 0 || s.End - s.Start > W / 2);
        }
        Assert.True(ruledTriads > 0, "no piece held a diminished triad, so the rules were not tried");
        Assert.True(unruledBroken > 0, "with the two rules at no, no piece held a diminished triad they would refuse");
    }

    // ── Ruling C156 sixth amendment (his "yes, bind the B"): the triad's root is bound ──

    [Theory]
    [InlineData(new[] { 11, 2, 5 }, 11)]      // B, D, F: the root is B
    [InlineData(new[] { 4, 7, 10 }, 4)]       // E, G, B flat: the root is E
    [InlineData(new[] { 6, 9, 0 }, 6)]        // F sharp, A, C: the root is F sharp
    [InlineData(new[] { 2, 5, 9 }, -1)]       // D minor
    [InlineData(new[] { 11, 5 }, -1)]         // the tritone alone
    [InlineData(new[] { 11, 2, 5, 9 }, -1)]   // four different notes
    public void TheRootOfADiminishedTriad_IsFound(int[] pitchClasses, int expected)
        => Assert.Equal(expected, JointVoiceSearchEngine.DiminishedRoot(pitchClasses.Aggregate(0, (m, pc) => m | 1 << pc)));

    /// <summary>With the switch on: wherever the notes sounding are exactly a diminished
    /// triad, the voice holding its root next strikes a semitone above or a tone below, and
    /// while the root sounds on no voice strikes a note outside the triad.</summary>
    [Fact]
    public void WithTheSwitchOn_TheDiminishedTriadsRootGoesUpASemitoneOrDownATone()
    {
        foreach (long seed in Seeds)
        {
            if (Solve(admitted: true, seed) is not JointVoiceSearchSuccess success) continue;
            var voices = success.Voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList();
            var moments = voices.SelectMany(v => v.Select(e => e.StartChronons)).Distinct().OrderBy(t => t).ToList();
            VoiceEvent? At(List<VoiceEvent> voice, long t)
            {
                foreach (var e in voice) if (e.StartChronons <= t && t < e.StartChronons + e.LengthChronons) return e;
                return null;
            }
            foreach (long t in moments.Where(t => t > 0))
            {
                var before = voices.Select(v => At(v, t - 1)).ToList();
                int mask = before.Where(e => e is not null).Aggregate(0, (m, e) => m | 1 << (e!.Value.Pitch % 12));
                int root = JointVoiceSearchEngine.DiminishedRoot(mask);
                if (root < 0) continue;
                var now = voices.Select(v => At(v, t)).ToList();
                bool left = now.Any(e => e is { } struck && struck.StartChronons == t && (mask >> (struck.Pitch % 12) & 1) == 0);
                string where = $"seed {seed}, semibreve {t / (double)W + 1:0.###}";
                for (int v = 0; v < voices.Count; v++)
                {
                    if (before[v] is not { } held || held.Pitch % 12 != root || now[v] is not { } next) continue;
                    if (next.StartChronons == t)
                        Assert.True(next.Pitch - held.Pitch is 1 or -2, $"{where}: the root moves by {next.Pitch - held.Pitch} semitones");
                    else
                        Assert.False(left, $"{where}: a voice strikes a note outside the triad while its root sounds on");
                }
            }
        }
    }

    /// <summary>With the switch off the search lets no sonority through the ceiling as a
    /// diminished triad ("diminished-triad-admitted" is never counted), and no piece holds
    /// one with its third lowest on a minim. What the switch lets through is measured on
    /// the app's pieces, not here: this small piece never brings such a candidate to the
    /// ceiling. There the diminished triads with the third lowest that begin on a minim
    /// went from 23 to 244 over 232 pieces (2026-11-25, the first technique).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithTheSwitchOff_NoDiminishedTriadIsLetThroughTheCeiling(bool noteAgainstNote)
    {
        foreach (long seed in Seeds)
        {
            if (Solve(admitted: false, seed, noteAgainstNote) is not JointVoiceSearchSuccess off) continue;
            Assert.False(off.Diagnostics.RefusalCounts.ContainsKey("diminished-triad-admitted"));
            Assert.Equal(0, ThirdLowestDiminishedTriadsOnAMinim(off));
        }
    }
}
