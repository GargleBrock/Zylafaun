using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// The Cadence and Musica-Ficta Obligation Engine (rulings C19/C20; corpus
/// §IV Phase-1 engine 7). These pin the planner's role assignment, the ficta
/// obligation, the Phrygian case, the suspension staging, and the engine's
/// realization of pinned closes with the per-phrase abandonment fallback.
/// </summary>
public class CadencePlannerTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    // Ruling C53 (2026-08-18): durations are melodically meaningful now, so
    // the fixture's chant notes are real semibreves (the old toy 480-chronon
    // ticks classify as fusas under the interval-by-value rules).
    private const long U = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>A toy chant line: semibreve notes, back to back, ending
    /// F E D (antepenultimate, penultimate, final) so the classic close is
    /// available.</summary>
    private static List<VoiceEvent> Cantus(params int[] pitches) =>
        pitches.Select((p, i) => new VoiceEvent(i * U, U, p)).ToList();

    private static FreeVoiceSlotSpec Above(int lo = 66, int hi = 80) =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(lo, hi));

    private static FreeVoiceSlotSpec Below(int lo = 43, int hi = 60) =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(lo, hi));

    // The florid pair — the deployment texture the planner stages suspensions
    // for (species voices keep their rhythm contract and take pins only).
    private static FreeVoiceSlotSpec FloridAbove() =>
        Above() with
        {
            Species = SpeciesLevel.Florid,
            FloridShapeChooser = new StyleFloridShapeChooser((string?)null),
        };

    private static FreeVoiceSlotSpec FloridBelow() =>
        Below() with
        {
            Species = SpeciesLevel.Florid,
            FloridShapeChooser = new StyleFloridShapeChooser((string?)null),
        };

    private static IReadOnlyList<(ulong, ulong)> OnePhrase(int noteCount) =>
        new List<(ulong, ulong)> { (0UL, (ulong)(noteCount * U)) };

    // ── The planner ───────────────────────────────────────────────────────────

    [Fact]
    public void DFinalFullGrade_PlansSuspendedCantizansAndBassFifthFall()
    {
        // One phrase = the piece final = the Full grade. Chant ends F E D:
        // the preparation (D5 over F4) is consonant, the strike (D5 over E4)
        // dissonant — the cadential suspension stages.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var plans = CadencePlanner.Plan(cf, OnePhrase(8),
            new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1);

        var plan = Assert.Single(plans);
        Assert.Equal(CadenceGrade.Full, plan.Grade);
        Assert.Equal(62, plan.ClosingTone);

        var cantizans = plan.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Equal(new[]
        {
            // C27 Phase 1: the preparation note takes the SUNG form — first
            // minim free and in motion, second minim the preparation tied over.
            new PlannedShape(5, GivenNoteRhythm.TwoNotesTied),
            new PlannedShape(6, GivenNoteRhythm.SuspensionAttack),
            new PlannedShape(7, GivenNoteRhythm.SingleNote),
        }, cantizans.Shapes);
        Assert.Equal(new[]
        {
            new PlannedPitch(5, 1, 74),   // the preparation (the shape's second attack), tied over
            new PlannedPitch(6, 0, 73),   // the resolution = the subsemitonium (planned ficta)
            new PlannedPitch(7, 0, 74, ClosingTone: true),   // the close on the final's octave
        }, cantizans.Pins);

        var bass = plan.Voices.Single(v => v.Role == CadenceRole.Basizans);
        Assert.Equal(new[]
        {
            new PlannedPitch(6, -1, 57),  // the fifth above the close
            new PlannedPitch(7, 0, 50, ClosingTone: true),   // the falling-fifth arrival on the final
        }, bass.Pins);
    }

    [Fact]
    public void StagedSuspension_StandsOnlyWhereItsTonesFitTheStandingNotes()
    {
        // Ruling C139 second amendment. The plan of the test above: the
        // preparation D5 struck at the middle of given note 5, the leading tone
        // C#5 at the middle of given note 6, the close D5 on given note 7.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = CadencePlanner.Plan(cf, OnePhrase(8), slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1);
        var plain = CadencePlanner.Plan(cf, OnePhrase(8), slots, DDorian(),
            CadencePlannerOptions.PracticeDefault with { SuspensionsAtFullGrades = false }, seed: 1);

        // A standing voice consonant with all three tones: the suspension stands.
        var fitting = new List<VoiceEvent> { new(5 * U, U, 65), new(6 * U, U, 64), new(7 * U, U, 62) };
        var same = CadencePlanner.FitSuspensionsToSoundingVoices(plans, plain, cf,
            new[] { (IReadOnlyList<VoiceEvent>)fitting }, out int kept, out int dropped);
        Assert.Equal((1, 0), (kept, dropped));
        Assert.Equal(CadenceDevice.Suspension, same[0].Voices.Single(v => v.Role == CadenceRole.Cantizans).Device);

        // A standing E4 sounding when the preparation D5 is struck (a seventh):
        // the suspension is not staged, and the voice keeps the plain clausula.
        var clashing = new List<VoiceEvent> { new(5 * U, U, 64), new(6 * U, U, 64), new(7 * U, U, 62) };
        var changed = CadencePlanner.FitSuspensionsToSoundingVoices(plans, plain, cf,
            new[] { (IReadOnlyList<VoiceEvent>)clashing }, out kept, out dropped);
        Assert.Equal((0, 1), (kept, dropped));
        var cantizans = changed[0].Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.None, cantizans.Device);
        Assert.Equal(CadenceGrade.Full, changed[0].Grade);
        Assert.Equal(74, cantizans.Pins[^1].Pitch);
    }

    [Fact]
    public void InteriorWeakenedGrade_PlansTheStepwiseClausula_NoSuspension()
    {
        // Two phrases: the first is interior = Weakened (C20.2 not yet ruled,
        // so no evasion exists) — a plain clausula with the subsemitonium
        // pinned at the penultimate's last attack.
        var cf = Cantus(62, 64, 65, 64, 62, /* phrase 2 */ 62, 64, 62);
        var phrases = new List<(ulong, ulong)> { (0UL, 5UL * (ulong)U), (5UL * (ulong)U, 8UL * (ulong)U) };
        // The first phrase lands on the final, so under C139 it is Full; the
        // Weakened clausula is tested with that rule off.
        var plans = CadencePlanner.Plan(cf, phrases,
            new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault with { FullWhereChantLandsOnFinal = false }, seed: 1);
        Assert.Equal(CadenceGrade.Full, CadencePlanner.Plan(cf, phrases,
            new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1).Single(p => p.Phrase == 0).Grade);

        var interior = plans.Single(p => p.Phrase == 0);
        Assert.Equal(CadenceGrade.Weakened, interior.Grade);
        var cantizans = interior.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.None, cantizans.Device);
        Assert.Equal(new[]
        {
            new PlannedPitch(3, -1, 73),
            new PlannedPitch(4, 0, 74, ClosingTone: true),
        }, cantizans.Pins);
    }

    [Fact]
    public void PhrygianClose_TakesTheWholeToneApproach_NoFicta()
    {
        // A phrase closing on E approached from F: the chant itself supplies
        // the descending semitone; the rising voice approaches by whole tone
        // (D), and no raised tone is planned.
        var cf = Cantus(64, 62, 64, 65, 64);
        var plans = CadencePlanner.Plan(cf, OnePhrase(5),
            new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 1);

        var cantizans = plans.Single().Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.None, cantizans.Device);   // Phrygian: no suspension staged
        Assert.Contains(new PlannedPitch(3, -1, 74), cantizans.Pins);   // D5, the whole tone below E5
        Assert.Contains(new PlannedPitch(4, 0, 76, ClosingTone: true), cantizans.Pins);
    }

    [Fact]
    public void Planner_IsDeterministic()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var a = CadencePlanner.Plan(cf, OnePhrase(8), new[] { Above(), Below() },
            DDorian(), CadencePlannerOptions.PracticeDefault, seed: 7);
        var b = CadencePlanner.Plan(cf, OnePhrase(8), new[] { Above(), Below() },
            DDorian(), CadencePlannerOptions.PracticeDefault, seed: 7);

        Assert.Equal(a.Count, b.Count);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(a[i].Grade, b[i].Grade);
            Assert.Equal(a[i].ClosingTone, b[i].ClosingTone);
            Assert.Equal(
                a[i].Voices.SelectMany(v => v.Pins),
                b[i].Voices.SelectMany(v => v.Pins));
        }
    }

    // ── The engine's realization ──────────────────────────────────────────────

    private static JointVoiceSearchRequest Request(
        IReadOnlyList<VoiceEvent> cantus,
        IReadOnlyList<CadencePlanEntry>? plans,
        params FreeVoiceSlotSpec[] slots)
        => new(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots.ToList(),
            new List<(ulong, ulong)> { (0UL, (ulong)(cantus.Count * U)) },
            DDorian(), RuleWeights.None, Seed: 12345,
            CadencePlans: plans);

    [Fact]
    public void PlannedCadence_RealizesThePinnedTones_AndTheSuspensionTie()
    {
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { FloridAbove(), FloridBelow() };
        var plans = CadencePlanner.Plan(cf, OnePhrase(8), slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 12345);

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(cf, plans, slots)));

        var above = success.Voices.Single(v => v.Slot.Above).Events;
        // The preparation: attacked at the antepenultimate's midpoint, TIED
        // across the barline — 240 of preparation + 240 of dissonant strike
        // (the note crosses the given-note boundary at 2880).
        var prep = above.Single(e => e.StartChronons == 5 * U + U / 2);
        Assert.Equal(74, prep.Pitch);
        Assert.Equal(U, prep.LengthChronons);
        Assert.True(prep.StartChronons + prep.LengthChronons > 6 * U);
        // The resolution: the subsemitonium at the penultimate's midpoint.
        var resolution = above.Single(e => e.StartChronons == 6 * U + U / 2);
        Assert.Equal(73, resolution.Pitch);
        // The close on the final's octave.
        Assert.Equal(74, above.Single(e => e.StartChronons == 7 * U).Pitch);

        var below = success.Voices.Single(v => !v.Slot.Above).Events;
        // The bass approach pin lands on its LAST attack within the
        // penultimate note (its florid shape there is the chooser's).
        Assert.Equal(57, below.Last(e =>
            e.StartChronons >= 6 * U && e.StartChronons < 7 * U).Pitch);
        Assert.Equal(50, below.Single(e => e.StartChronons == 7 * U).Pitch);
    }

    [Fact]
    public void UnrealizablePin_AbandonsThePhrasePlan_AndTheSearchStillSolves()
    {
        // A pin BELOW the cantus for an above voice is statically refused
        // (cantus-side); after the failure limit the phrase's plan is
        // abandoned and free enumeration resumes.
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { Above(), Below() };
        var doomed = new List<CadencePlanEntry>
        {
            new(Phrase: 0, Grade: CadenceGrade.Weakened, ClosingTone: 62,
                Voices: new[]
                {
                    new CadenceVoicePlan(Slot: 0, CadenceRole.Cantizans, CadenceDevice.None,
                        Shapes: Array.Empty<PlannedShape>(),
                        Pins: new[] { new PlannedPitch(7, 0, 60) }),
                }),
        };

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(cf, doomed, slots)));

        Assert.True(success.Diagnostics.RefusalCounts.ContainsKey("cadence-plan-abandoned"));
        // The abandoned close is free again — and legal (above the cantus).
        var closing = success.Voices.Single(v => v.Slot.Above).Events[^1];
        Assert.True(closing.Pitch > 62);
    }

    [Fact]
    public void NoPlans_IsByteIdenticalToThePrePlanEngine()
    {
        // Null and empty plan lists change nothing (the C19/C20 compatibility
        // pin — every pre-plan caller keeps its output).
        var cf = Cantus(62, 64, 65, 67, 65, 65, 64, 62);
        var slots = new[] { Above(), Below() };

        var withNull = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(Request(cf, null, slots)));
        var withEmpty = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(
                Request(cf, Array.Empty<CadencePlanEntry>(), slots)));

        for (int v = 0; v < withNull.Voices.Count; v++)
            Assert.Equal(
                withNull.Voices[v].Events.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)),
                withEmpty.Voices[v].Events.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
    }
}
