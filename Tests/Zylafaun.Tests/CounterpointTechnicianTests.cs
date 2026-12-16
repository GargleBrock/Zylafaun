using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The technician (single-note evaluator) and the idiot caller (taste-less
/// generator built on it). Confirms: the technician judges one note at a time and
/// never chooses; and the idiot caller — enumerate-and-defer over the full ambitus
/// — reproduces the engine's output exactly, because both keep the argmin of the
/// same idiom scores. All deterministic at a fixed seed; still pure.
/// </summary>
public class CounterpointTechnicianTests
{
    private const long Seed = 12345;

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static GivenVoice CantusFirmus()
    {
        long q = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        int[] pitches = { 62, 64, 65, 64, 62 }; // D E F E D
        var notes = new List<VoiceEvent>();
        for (int i = 0; i < pitches.Length; i++)
            notes.Add(new VoiceEvent(StartChronons: i * q, LengthChronons: q, Pitch: pitches[i]));
        return new GivenVoice(notes);
    }

    private static TextureTopology TwoVoiceCase1Upper()
    {
        var voices = new List<LateralTreeNode>
        {
            new(ChannelIndex: 0, Kind: VoiceKind.Given, MelodicSalience: 1.0,
                Range: new Ambitus(60, 72), Species: SpeciesLevel.OneToOne),
            new(ChannelIndex: 1, Kind: VoiceKind.Free, MelodicSalience: 1.0,
                Range: new Ambitus(67, 81), Species: SpeciesLevel.OneToOne),
        };
        var edges = new List<InterTreeObligation> { new(FromVoice: 1, ToVoice: 0, Directional: true) };
        return new TextureTopology(voices, edges);
    }

    // ── The technician judges one note and never chooses ──────────────────────

    [Fact]
    public void Technician_RatesACleanNoteBetterThanADissonantOne()
    {
        var tech = new CounterpointTechnician(new ModalRuleset());
        var weights = RuleWeights.AllMax();

        // Over CF pitch 64 (E), at an interior onset: a perfect fifth above (71, B)
        // is a clean consonance; a minor second above (65, F) is a dissonance.
        var consonant = tech.Assess(
            candidatePitch: 71, cfPitch: 64, prevCfPitch: 62, prevFreePitch: 69,
            freeIsUpper: true, isFirst: false, isLast: false, isPenultimate: false,
            mode: DDorian(), weights: weights);
        var dissonant = tech.Assess(
            candidatePitch: 65, cfPitch: 64, prevCfPitch: 62, prevFreePitch: 69,
            freeIsUpper: true, isFirst: false, isLast: false, isPenultimate: false,
            mode: DDorian(), weights: weights);

        Assert.True(consonant.TotalPenalty < dissonant.TotalPenalty,
            $"clean note ({consonant.TotalPenalty}) should score below dissonant ({dissonant.TotalPenalty})");
        // It reports WHY, and it never returns a chosen note — only a verdict.
        Assert.Contains(dissonant.Violations, v => v.RuleId == ModalRuleKeys.ConsonantDownbeat);
    }

    [Fact]
    public void Technician_IsCleanWhenNoWeightedRuleIsStrained()
    {
        var tech = new CounterpointTechnician(new ModalRuleset());
        // A perfect fifth above a first-onset CF note is a legal opening.
        var verdict = tech.Assess(
            candidatePitch: 69, cfPitch: 62, prevCfPitch: null, prevFreePitch: null,
            freeIsUpper: true, isFirst: true, isLast: false, isPenultimate: false,
            mode: DDorian(), weights: RuleWeights.AllMax());
        Assert.True(verdict.IsClean, $"opening P5 should be clean, was {verdict.TotalPenalty}");
    }

    // ── The idiot caller reproduces the engine (same enumerate-and-argmin) ─────

    [Fact]
    public void IdiotCaller_MatchesTheEngineNoteForNote()
    {
        var cf = CantusFirmus();
        var topo = TwoVoiceCase1Upper();
        var weights = RuleWeights.AllMax();

        var engine = new ContrapuntalEngine()
            .Solve(cf, topo, new ModalRuleset(), weights, DDorian(), Seed);

        var idiot = new IdiotCaller(new CounterpointTechnician(new ModalRuleset()))
            .Generate(cf, topo, weights, DDorian(), Seed);

        Assert.Equal(engine.FreeVoice, idiot.FreeVoice);
    }

    [Fact]
    public void IdiotCaller_IsDeterministicForFixedSeed()
    {
        var cf = CantusFirmus();
        var topo = TwoVoiceCase1Upper();
        var weights = RuleWeights.AllMax();
        var caller = new IdiotCaller(new CounterpointTechnician(new ModalRuleset()));

        var a = caller.Generate(cf, topo, weights, DDorian(), Seed);
        var b = caller.Generate(cf, topo, weights, DDorian(), Seed);
        Assert.Equal(a.FreeVoice, b.FreeVoice);
    }

    [Fact]
    public void IdiotCaller_StaysWithinAmbitus()
    {
        var cf = CantusFirmus();
        var topo = TwoVoiceCase1Upper();
        var free = topo.Voices.First(v => v.Kind == VoiceKind.Free).Range;

        var outcome = new IdiotCaller(new CounterpointTechnician(new ModalRuleset()))
            .Generate(cf, topo, RuleWeights.AllMax(), DDorian(), Seed);

        Assert.All(outcome.FreeVoice, n => Assert.InRange(n.Pitch, free.Lowest, free.Highest));
    }
}
