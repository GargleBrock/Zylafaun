using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// The silent scaffold and the C23 cantus treatments. Rulings C17/C21 built
/// the scaffold — the chant carrying the rhythm grid, the phrases, the
/// finals and the soggetti while heard by nothing — and ruling C23
/// (2026-08-05) withdrew it as an OUTPUT: the cantus firmus voice always
/// sounds, and the scaffold survives only as the internal posture of the
/// STRUCTURED-PARAPHRASE treatment, where a composed florid voice in the
/// chant's own register sounds in the chant's place. These pin the engine's
/// scaffold reading (no side gate, no pair judging, no register rank), the
/// Stage 2 planners (cross-entry verification, the bass approach and the
/// suspension over it), the paraphrase voice's standing leadership at the
/// prime, and the deployments of both treatments.
/// </summary>
public class DissolvedCantusTests
{
    private static readonly long W =
        checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private static FreeVoiceSlotSpec FloridAbove() =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec FloridBelow() =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>Two 9-note phrases of 480-chronon notes with the ruled
    /// one-semibreve breath between them — the ImitationPlannerTests shape.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhrases()
    {
        int[] shape = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(i * 480L, 480L, shape[i]));
        long second = 9 * 480L + W;
        for (int i = 0; i < shape.Length; i++)
            cf.Add(new VoiceEvent(second + i * 480L, 480L, shape[i]));
        var phrases = new List<(ulong, ulong)>
        {
            (0UL, (ulong)(9 * 480L)),
            ((ulong)second, (ulong)(second + 9 * 480L)),
        };
        return (cf, phrases);
    }

    // ── The Stage 2 planner ───────────────────────────────────────────────────

    [Fact]
    public void Planner_Dissolved_TheLeaderMakesTheFirstStatementAtThePhraseStart()
    {
        // With no chant statement to answer, the leader states the soggetto at
        // the phrase's first given note itself — with the Form B pre-statement
        // where the breath exists (phrase 1), plainly where it does not
        // (phrase 0) — and the followers still enter at their delays.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 1, cantusSounds: false);

        var p0 = plans.Single(p => p.Phrase == 0);
        var leader0 = p0.Entries.Single(e => e.EntryGivenIndex == 0);
        Assert.False(leader0.PreStatement); // no breath before the piece
        Assert.NotEmpty(leader0.Pins);
        Assert.Contains(p0.Entries, e => e.EntryGivenIndex > 0); // a delayed follower

        var p1 = plans.Single(p => p.Phrase == 1);
        var leader1 = p1.Entries.Single(e => e.PreStatement);
        Assert.Equal(9, leader1.EntryGivenIndex);
        Assert.NotEmpty(leader1.BreathTones);

        // Degree transposition still pins no ficta.
        Assert.All(plans.SelectMany(p => p.Entries).SelectMany(e => e.Pins),
            p => Assert.Contains(((p.Pitch % 12) + 12) % 12, WhiteKeys));
    }

    [Fact]
    public void Planner_Dissolved_CrossEntry_StrongTonesAreConsonantWithEarlierPins()
    {
        // Statements overlap at the entry delay; a later entry's STRONG tones
        // must be consonant with every earlier entry's pinned tone sounding at
        // the same moment — the planner truncates rather than pin a defect.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 1, cantusSounds: false);
        Assert.NotEmpty(plans);

        foreach (var point in plans)
        {
            var earlier = new List<(long Start, long End, int Pitch)>();
            foreach (var entry in point.Entries)
            {
                var shapeOf = entry.Shapes.ToDictionary(s => s.GivenIndex, s => s.Shape);
                foreach (var b in entry.BreathTones)
                {
                    if (b.IsStrong)
                        AssertConsonantAgainstOverlaps(
                            b.StartChronons, b.StartChronons + b.LengthChronons, b.Pitch, earlier);
                    earlier.Add((b.StartChronons, b.StartChronons + b.LengthChronons, b.Pitch));
                }
                foreach (var pin in entry.Pins)
                {
                    var g = cf[pin.GivenIndex];
                    long start = g.StartChronons, end = g.StartChronons + g.LengthChronons;
                    if (shapeOf.TryGetValue(pin.GivenIndex, out var shape)
                        && shape == GivenNoteRhythm.TwoNotes)
                    {
                        long half = g.LengthChronons / 2;
                        start = g.StartChronons + pin.AttackOrdinal * half;
                        end = start + half;
                    }
                    if (pin.AttackOrdinal == 0)
                        AssertConsonantAgainstOverlaps(start, end, pin.Pitch, earlier);
                    earlier.Add((start, end, pin.Pitch));
                }
            }
        }

        static void AssertConsonantAgainstOverlaps(
            long start, long end, int pitch, List<(long Start, long End, int Pitch)> earlier)
        {
            foreach (var (ps, pe, pp) in earlier)
            {
                if (ps >= end || pe <= start) continue;
                int iv = Math.Abs(pitch - pp) % 12;
                Assert.True(iv is 0 or 3 or 4 or 7 or 8 or 9,
                    $"strong pinned tone {pitch} sounds a dissonance against earlier pin {pp}");
            }
        }
    }

    [Fact]
    public void Planner_CantusVoice_JoinsTheRotation()
    {
        // Ruling C125 (2026-11-09): the composed cantus voice is an ordinary
        // florid voice to the planner — it takes its place in the
        // phrase-by-phrase rotation (not first in every point) and its
        // statements may be transposed. (The C23/C24 standing leadership,
        // prime-only statements and interior chant-tone pins of the retired
        // middle station were pinned here before.)
        var cantusVoiceSlot = new FreeVoiceSlotSpec(
            "Cantus voice", Above: true, StackIndex: 0, new Ambitus(56, 69),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow(), cantusVoiceSlot };
        var plans = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 1,
            cantusSounds: false, cantusVoice: new CantusVoiceRole(2));
        Assert.Equal(2, plans.Count);
        Assert.Contains(plans, p => p.Entries.First().Slot != 2);
        // No pin outside a statement: nothing carries the chant's own
        // interior tones into the line.
        foreach (var entry in plans.SelectMany(p => p.Entries).Where(e => e.Slot == 2))
            Assert.All(entry.Pins, pin => Assert.True(pin.StatementTone || pin.ClosingTone
                || pin.SourceGiven != pin.GivenIndex,
                $"pin at given {pin.GivenIndex} is a bare interior chant tone"));
    }

    [Fact]
    public void Planner_DefaultStaysStageOne()
    {
        // The cantusSounds parameter defaults to true: every Stage 1 caller
        // is unchanged, byte for byte.
        var (cf, phrases) = TwoPhrases();
        var slots = new[] { FloridAbove(), FloridBelow() };
        var byDefault = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 1);
        var explicitly = ImitationPlanner.Plan(cf, phrases, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 1, cantusSounds: true);
        Assert.Equal(
            byDefault.SelectMany(p => p.Entries).SelectMany(e => e.Pins),
            explicitly.SelectMany(p => p.Entries).SelectMany(e => e.Pins));
        Assert.Equal(
            byDefault.SelectMany(p => p.Entries).Select(e => e.EntryGivenIndex),
            explicitly.SelectMany(p => p.Entries).Select(e => e.EntryGivenIndex));
    }

    // ── The engine's silent scaffold ──────────────────────────────────────────

    [Fact]
    public void Engine_SilentScaffold_AVoiceMaySoundInTheChantsOwnRegister()
    {
        // The free voice's whole window lies UNDER the chant's tones. With the
        // cantus sounding, every candidate falls to the tessitura side gate
        // and the search dead-ends; with the silent scaffold the windows alone
        // place the register and the voice solves there.
        var cf = Enumerable.Range(0, 6)
            .Select(i => new VoiceEvent(i * 480L, 480L, 72)).ToList();
        var phrases = new List<(ulong, ulong)> { (0UL, 6UL * 480) };
        var slot = new FreeVoiceSlotSpec(
            "Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(60, 70));

        JointVoiceSearchRequest Req(bool sounding) => new(
            new List<FixedVoiceSpec>
                { new("Cantus", cf, JudgePairwise: true, Sounding: sounding) },
            new[] { slot }, phrases,
            DDorian(), RuleWeights.None, Seed: 7);

        Assert.IsType<JointVoiceSearchDeadEnd>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Req(true)));
        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Req(false)));
        Assert.All(success.Voices.Single().Events,
            e => Assert.InRange(e.Pitch, 60, 70));
    }

    [Fact]
    public void Engine_SilentScaffold_TheBottomFreeVoiceTakesTheBassRole()
    {
        // The scaffold's tones sit BELOW both free voices. Sounding, the chant
        // would be the texture's bottom register; silent, it has no rank — the
        // lower FREE voice is the bass, and the piece-final refusal binds it:
        // its closing tone must be the final's pitch class.
        var cf = Enumerable.Range(0, 6)
            .Select(i => new VoiceEvent(i * 480L, 480L, 50)).ToList();
        var phrases = new List<(ulong, ulong)> { (0UL, 6UL * 480) };
        var upper = new FreeVoiceSlotSpec(
            "Upper", Above: true, StackIndex: 2, new Ambitus(72, 84));
        var lower = new FreeVoiceSlotSpec(
            "Lower", Above: true, StackIndex: 1, new Ambitus(60, 71));

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(new JointVoiceSearchRequest(
                new List<FixedVoiceSpec>
                    { new("Cantus", cf, JudgePairwise: true, Sounding: false) },
                new[] { upper, lower }, phrases,
                DDorian(), RuleWeights.None, Seed: 7)));

        var lowerEvents = success.Voices.Single(v => v.Slot.Name == "Lower").Events;
        // The scaffold's final is pitch 50 (pc 2, D): the bottom free voice
        // closes on that class — 62 is the only D in its window.
        Assert.Equal(2, ((lowerEvents[^1].Pitch % 12) + 12) % 12);
    }

    // ── The dissolved cadence plans ───────────────────────────────────────────

    [Fact]
    public void CadencePlanner_Dissolved_PlansTheBassFifth_AndTheSuspensionOverIt()
    {
        // The chant's penultimate lies LOW (46): in the retained reading the
        // bass close (50, the final's lower octave) would stand ABOVE the
        // sounding chant, so no bass role is planned at all; dissolved,
        // nothing sounds there — the classic falling fifth is planned, and
        // the cantizans suspension strikes DISSONANT against that planned
        // bass approach (74 over 57: a fourth), so the syncope is staged.
        // Semibreves: a cadence suspension is staged only over notes that
        // long (C139 third amendment).
        const long W = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var cf = new List<VoiceEvent>
        {
            new(0L, W, 62),
            new(W, W, 62),
            new(2 * W, W, 46),
            new(3 * W, W, 62),
        };
        var phrases = new List<(ulong, ulong)> { (0UL, 4UL * (ulong)W) };
        var slots = new[] { FloridAbove(), FloridBelow() };

        var retained = CadencePlanner.Plan(cf, phrases, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1);
        var dissolved = CadencePlanner.Plan(cf, phrases, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1, cantusSounds: false);

        Assert.DoesNotContain(retained.Single().Voices, v => v.Slot == 1);
        var retainedTop = retained.Single().Voices.Single(v => v.Slot == 0);
        Assert.Equal(CadenceDevice.None, retainedTop.Device);

        var dissolvedBass = dissolved.Single().Voices.Single(v => v.Slot == 1);
        Assert.Equal(CadenceRole.Basizans, dissolvedBass.Role);
        // The fifth above 50, from the bar's start: the suspension is staged over it (C180 eighth amendment).
        Assert.Contains(new PlannedPitch(2, 0, 57), dissolvedBass.Pins);
        var dissolvedTop = dissolved.Single().Voices.Single(v => v.Slot == 0);
        Assert.Equal(CadenceDevice.Suspension, dissolvedTop.Device);
        // The preparation pin sits at attack ordinal 1 — the SECOND minim of
        // the sung TwoNotesTied pair, tied over into the strike (C27 Phase 1).
        Assert.Contains(new PlannedPitch(1, 1, 74), dissolvedTop.Pins); // the preparation
        Assert.Contains(new PlannedPitch(2, 0, 73), dissolvedTop.Pins); // the resolution
        Assert.Contains(new PlannedPitch(3, 0, 74, ClosingTone: true), dissolvedTop.Pins); // the close
    }

    // ── The deployments of the two C23 treatments ─────────────────────────────

    private static CounterpointStyleAgentDefinition FloridAgent(
        string name, int above, int below) =>
        CounterpointStyleAgentDefinition.CreateNew(
            name, new List<TextureUnitEntry>
                { new("organum-a", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below) })
            with
            {
                StyleLabel = "Palestrina",
                StyleYear = 1570,
                RealizationManner = "StyleApproximation",
                // The studio's own starting value (the drawer's DropList opens
                // at 1); the agent record's null would read as 0.
            };

    // The structured-paraphrase deployment test (C23, the dial's middle
    // station) was removed with that station under ruling C125 (2026-11-09).
    // C23's rule that N requested voices all SOUND, the cantus among them,
    // is pinned by the free-fabric test below (three channels) and the Cantus
    // firmus test after it.

    [Fact]
    public void Deploy_CompleteFreedom_IsTheFreeFabricMode()
    {
        // Rulings C41/C42 (2026-08-11): in Chant paraphrase (the free-fabric
        // mode) the
        // chant is a DERIVATION SOURCE only. The form planner draws the piece
        // as FormPointCount points of imitation; the emitted scaffold is the
        // silent given voice, so every voice's phrase count is the POINT
        // count, not the chant's phrase count; and the composition carries no
        // frozen chant source (the scaffold is not the chant — the named
        // limitation of the first wiring).
        var before = CounterpointPlanSettings.Current;
        try
        {
            CounterpointPlanSettings.Current =
                CounterpointPlanSettings.Values.PracticeDefault with
                { SoggettoSource = SoggettoSourceApproach.ChantParaphrase, FormPointCount = 3 };
            var agent = FloridAgent("Free fabric test agent", above: 1, below: 0);

            // Chant supply moved to the CORPUS commissioner on 2026-08-27: the
            // generated-chant supply broke this test twice in two days (seed 7
            // at the fortieth merge, its seed-3 re-base at the forty-first) —
            // each merge's chant changes altered the commissioned chants, and
            // by 2026-08-27 a 30-seed sweep found NO generated chant deriving a
            // soggetto (phrases average under three notes), so the run always
            // takes the designed chant-clocked fallback, which is not the mode
            // this test pins. A corpus chant is a stored file — real phrases,
            // immune to generator drift. The generated-chant scarcity is
            // reported as its own finding, not this test's subject.
            var result = CounterpointAgentDeployment.Deploy(
                new Zylafaun.Models.InMemoryBlackboard(), agent, 3, null,
                new GregorianCantusFirmusCommissioner());

            Assert.True(result.Success, result.Message);
            // The cantus channel sounds the composed cantus voice; the one
            // free voice's phrases are the PLANNED points.
            Assert.NotEmpty(result.Piece!.CantusFirmus);
            Assert.Equal(3, result.Piece.Voices.Single().Phrases.Count);
            Assert.Null(result.Assembled!.Composition.CantusSource);
            // The theme table rides: the points' soggetti are named material.
            Assert.NotNull(result.Assembled.Composition.ThemeTable);
            Assert.Contains(result.Assembled.Composition.ThemeTable!,
                t => t.Kind == (byte)Zylafaun.Services.Generators.Counterpoint.Figures.FigureKind.Soggetto);
            // Ruling C45 (his seed-1004 report: semiquaver runs): with no
            // artifact slot in the scaffold, nothing realized anywhere is
            // shorter than a quaver.
            Assert.All(result.Piece.CantusFirmus,
                e => Assert.True(e.LengthChronons >= W / 8,
                    $"cantus note of {e.LengthChronons} chronons is shorter than a quaver"));
            Assert.All(result.Piece.Voices.SelectMany(v => v.Events),
                e => Assert.True(e.LengthChronons >= W / 8,
                    $"free-voice note of {e.LengthChronons} chronons is shorter than a quaver"));
        }
        finally
        {
            CounterpointPlanSettings.Current = before;
        }
    }

    [Fact]
    public void Deploy_CantusFirmus_TwoVoices_TheChantSounds()
    {
        // The Cantus firmus approach (C73; C23's followed-closely, the old
        // scale's exact end) on a texture the retained chant always solved
        // (two voices): the chant sounds as it stands — the cantus channel
        // exists and carries it.
        var before = CounterpointPlanSettings.Current;
        try
        {
            CounterpointPlanSettings.Current =
                CounterpointPlanSettings.Values.PracticeDefault with
                { SoggettoSource = SoggettoSourceApproach.CantusFirmus };
            var agent = FloridAgent("Followed-closely test agent", above: 1, below: 0);

            var result = CounterpointAgentDeployment.Deploy(
                new Zylafaun.Models.InMemoryBlackboard(), agent, 7, null,
                new GregorianCantusFirmusCommissioner());

            Assert.True(result.Success, result.Message);
            Assert.NotEmpty(result.Piece!.CantusFirmus);
            Assert.Single(result.Piece.Voices);
            Assert.True(result.Assembled!.CfChannelIndex >= 0);
        }
        finally
        {
            CounterpointPlanSettings.Current = before;
        }
    }
}
