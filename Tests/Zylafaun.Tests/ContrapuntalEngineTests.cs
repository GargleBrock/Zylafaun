using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Stage 1 gate (§6): modal idiom, 1:1, one given + one free voice. The generated
/// free voice must satisfy the cantus-firmus rules, and lowering a slider must
/// measurably relax the corresponding rule (proving soft-CSP, not hardcoded).
/// All cases are deterministic at a fixed seed. Still pure — no UI/blackboard.
/// </summary>
public class ContrapuntalEngineTests
{
    private const long Seed = 12345;

    // White-key pitch classes — used as a diatonic mode (D-Dorian: finalis D).
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    // D-Dorian: finalis D4 = MIDI 62.
    private static ModeContext DDorian(bool allowFicta = true) =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: allowFicta);

    // A short stepwise diatonic cantus firmus in D-Dorian: D E F E D.
    private static GivenVoice CantusFirmus()
    {
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        int[] pitches = { 62, 64, 65, 64, 62 }; // D E F E D
        var notes = new List<VoiceEvent>();
        for (int i = 0; i < pitches.Length; i++)
            notes.Add(new VoiceEvent(StartChronons: i * q, LengthChronons: q, Pitch: pitches[i]));
        return new GivenVoice(notes);
    }

    // Two-voice Case 1: one Given (pinned) + one Free voice above, directional edge.
    // Free ambitus sits above the CF so the free voice is the upper line.
    private static TextureTopology TwoVoiceCase1Upper()
    {
        var voices = new List<LateralTreeNode>
        {
            new(ChannelIndex: 0, Kind: VoiceKind.Given, MelodicSalience: 1.0,
                Range: new Ambitus(60, 72), Species: SpeciesLevel.OneToOne),
            new(ChannelIndex: 1, Kind: VoiceKind.Free, MelodicSalience: 1.0,
                Range: new Ambitus(67, 81), Species: SpeciesLevel.OneToOne), // G4..A5
        };
        var edges = new List<InterTreeObligation> { new(FromVoice: 1, ToVoice: 0, Directional: true) };
        return new TextureTopology(voices, edges);
    }

    private static GenerationOutcome SolveMax(out GivenVoice cf, out TextureTopology topo)
    {
        cf = CantusFirmus();
        topo = TwoVoiceCase1Upper();
        return new ContrapuntalEngine().Solve(
            cf, topo, new ModalRuleset(), RuleWeights.AllMax(), DDorian(), Seed);
    }

    private static int Interval(int a, int b) => System.Math.Abs(a - b);
    private static int IntervalClass(int semis) => (((semis % 12) + 12) % 12);

    // ── §6 case 1: begin and end on a perfect consonance ─────────────────────
    [Fact]
    public void BeginsAndEndsOnPerfectConsonance()
    {
        var outcome = SolveMax(out var cf, out _);
        var free = outcome.FreeVoice;
        Assert.Equal(cf.Notes.Count, free.Count);

        int first = IntervalClass(Interval(free[0].Pitch, cf.Notes[0].Pitch));
        int last = IntervalClass(Interval(free[^1].Pitch, cf.Notes[^1].Pitch));

        Assert.True(first is 0 or 7, $"opening interval class {first} not perfect");
        Assert.True(last is 0 or 7, $"closing interval class {last} not perfect");
    }

    // ── §6 case 2: only consonances on every downbeat at max hardness ─────────
    [Fact]
    public void AllDownbeatsConsonant_AtMaxHardness()
    {
        var outcome = SolveMax(out var cf, out _);
        for (int i = 0; i < cf.Notes.Count; i++)
        {
            int ic = IntervalClass(Interval(outcome.FreeVoice[i].Pitch, cf.Notes[i].Pitch));
            bool consonant = ic is 0 or 3 or 4 or 7 or 8 or 9; // P1/8, 3rds, P5, 6ths
            Assert.True(consonant, $"onset {i}: interval class {ic} is dissonant");
        }
    }

    // ── §6 case 3: no parallel perfect fifths or octaves at max hardness ──────
    [Fact]
    public void NoParallelPerfects_AtMaxHardness()
    {
        var outcome = SolveMax(out var cf, out _);
        var free = outcome.FreeVoice;

        int parallels = 0;
        for (int i = 1; i < cf.Notes.Count; i++)
        {
            int prev = IntervalClass(Interval(free[i - 1].Pitch, cf.Notes[i - 1].Pitch));
            int now = IntervalClass(Interval(free[i].Pitch, cf.Notes[i].Pitch));
            int cfMove = cf.Notes[i].Pitch - cf.Notes[i - 1].Pitch;
            int frMove = free[i].Pitch - free[i - 1].Pitch;
            bool similar = System.Math.Sign(cfMove) == System.Math.Sign(frMove) && cfMove != 0 && frMove != 0;
            if (similar && ((prev == 7 && now == 7) || (prev == 0 && now == 0)))
                parallels++;
        }
        Assert.Equal(0, parallels);
        Assert.DoesNotContain(outcome.Violations,
            v => v.RuleId == ModalRuleKeys.NoParallelFifths || v.RuleId == ModalRuleKeys.NoParallelOctaves);
    }

    // ── §6 case 4: stay within the configured ambitus ────────────────────────
    [Fact]
    public void StaysWithinAmbitus()
    {
        var outcome = SolveMax(out _, out var topo);
        var free = topo.Voices.First(v => v.Kind == VoiceKind.Free).Range;
        Assert.All(outcome.FreeVoice,
            n => Assert.InRange(n.Pitch, free.Lowest, free.Highest));
    }

    // ── §6 case 5: prefer contrary/oblique — parallel-motion count below threshold ──
    [Fact]
    public void PrefersContraryOrObliqueMotion()
    {
        var outcome = SolveMax(out var cf, out _);
        var free = outcome.FreeVoice;
        int similar = 0;
        for (int i = 1; i < cf.Notes.Count; i++)
        {
            int cfMove = cf.Notes[i].Pitch - cf.Notes[i - 1].Pitch;
            int frMove = free[i].Pitch - free[i - 1].Pitch;
            if (System.Math.Sign(cfMove) == System.Math.Sign(frMove) && cfMove != 0 && frMove != 0)
                similar++;
        }
        // With 4 motions, at most one similar motion is tolerated.
        Assert.True(similar <= 1, $"too much similar motion: {similar}");
    }

    // ── §6 case 6: relax measurably when a slider is lowered ──────────────────
    // The brief's example (the parallel-fifth slider) turns out NOT to be binding
    // in this two-voice engine — the strong contrary-motion preference already
    // steers the free voice away from parallels before the parallel-fifth rule
    // could ever fire, so relaxing it changes nothing. We instead prove soft-CSP
    // with a rule that IS binding here — melodic smoothness (max-leap): with it at
    // max the line is stepwise; drop it to 0 and the engine takes wider consonant
    // leaps, so the output measurably changes. This is faithful to §6 case 6's
    // intent ("relax measurably when a slider is lowered"), just via a slider that
    // actually bites.
    [Fact]
    public void RelaxingMelodicSmoothnessSlider_ChangesOutputMeasurably()
    {
        var cf = CantusFirmus();
        var topo = TwoVoiceCase1Upper();
        var engine = new ContrapuntalEngine();

        var strict = engine.Solve(cf, topo, new ModalRuleset(), RuleWeights.AllMax(), DDorian(), Seed);
        var relaxedWeights = RuleWeights.AllMax().With(ModalRuleKeys.MaxLeap, 0.0);
        var relaxed = engine.Solve(cf, topo, new ModalRuleset(), relaxedWeights, DDorian(), Seed);

        // Strict output is stepwise (no leap wider than a whole step).
        Assert.True(LargestLeap(strict.FreeVoice) <= 2,
            $"strict line should be stepwise, largest leap was {LargestLeap(strict.FreeVoice)}");

        // Relaxing the slider changes the line, and it takes at least one real leap
        // it would not take under the hard rule.
        Assert.NotEqual(strict.FreeVoice, relaxed.FreeVoice);
        Assert.True(LargestLeap(relaxed.FreeVoice) > 2,
            "relaxed line should contain a leap wider than a step");
    }

    private static int LargestLeap(IReadOnlyList<VoiceEvent> free)
    {
        int max = 0;
        for (int i = 1; i < free.Count; i++)
            max = System.Math.Max(max, System.Math.Abs(free[i].Pitch - free[i - 1].Pitch));
        return max;
    }

    // ── §6 case 7: determinism — same inputs ⇒ identical output ───────────────
    [Fact]
    public void DeterministicForFixedSeed()
    {
        var cf = CantusFirmus();
        var topo = TwoVoiceCase1Upper();
        var a = new ContrapuntalEngine().Solve(cf, topo, new ModalRuleset(), RuleWeights.AllMax(), DDorian(), Seed);
        var b = new ContrapuntalEngine().Solve(cf, topo, new ModalRuleset(), RuleWeights.AllMax(), DDorian(), Seed);
        Assert.Equal(a.FreeVoice, b.FreeVoice);
    }

    // ── §6 case 8: cadence — penultimate within a step of the final's pitch class ──
    [Fact]
    public void CadenceApproachesFinalByStep()
    {
        var outcome = SolveMax(out var cf, out _);
        var free = outcome.FreeVoice;
        // The free voice's last two notes form the cadence; the penultimate should
        // be within a whole step (≤2 semitones, pitch-class) of where it lands.
        int penultimate = free[^2].Pitch;
        int final = free[^1].Pitch;
        int step = System.Math.Abs(penultimate - final);
        Assert.True(step <= 2, $"cadential step {step} is not stepwise");
        Assert.DoesNotContain(outcome.Violations,
            v => v.RuleId == ModalRuleKeys.StepwiseCadenceApproach);
    }
}
