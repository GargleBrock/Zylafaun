using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Per-voice rhythm grids (RULINGS C10-2/6/10/11, stages 1–2 of the D61 build).
/// The joint voice search engine used to have one grid — the given voice's
/// onsets — with every free voice writing one note per given note. These pin
/// the grid, the species shapes, and the two facts the 1:1 case must keep.
/// </summary>
public class VoiceRhythmGridTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    /// <summary>Four given notes of 480 chronons, back to back.</summary>
    private static (long, long)[] FourGiven() =>
        new (long, long)[] { (0, 480), (480, 480), (960, 480), (1440, 480) };

    // ── The species shapes ────────────────────────────────────────────────

    [Fact]
    public void OneToOne_IsOneSlotPerGivenNote_EveryOneStrong()
    {
        var slots = VoiceRhythmGrid.Build(FourGiven(), SpeciesLevel.OneToOne);

        Assert.Equal(4, slots.Count);
        Assert.Equal(new long[] { 0, 480, 960, 1440 }, slots.Select(s => s.Start));
        Assert.Equal(new[] { 0, 1, 2, 3 }, slots.Select(s => s.GivenIndex));
        Assert.All(slots, s => Assert.True(s.IsStrong));
        Assert.All(slots, s => Assert.False(s.RunsPastItsGivenNote));
    }

    [Fact]
    public void TwoToOne_DividesEachGivenNoteInHalf_StrongThenWeak()
    {
        var slots = VoiceRhythmGrid.Build(FourGiven(), SpeciesLevel.TwoToOne);

        Assert.Equal(8, slots.Count);
        Assert.Equal(new long[] { 0, 240, 480, 720, 960, 1200, 1440, 1680 },
            slots.Select(s => s.Start));
        Assert.Equal(new[] { true, false, true, false, true, false, true, false },
            slots.Select(s => s.IsStrong));
    }

    [Fact]
    public void FourToOne_DividesInFour_FirstAndThirdStrong()
    {
        var slots = VoiceRhythmGrid.Build(FourGiven(), SpeciesLevel.FourToOne);

        Assert.Equal(16, slots.Count);
        Assert.Equal(new long[] { 0, 120, 240, 360 }, slots.Take(4).Select(s => s.Start));
        Assert.Equal(new[] { true, false, true, false }, slots.Take(4).Select(s => s.IsStrong));
    }

    [Fact]
    public void Syncopated_AttacksAtTheMidpoint_AndTiesIntoTheNextGivenNote()
    {
        var slots = VoiceRhythmGrid.Build(FourGiven(), SpeciesLevel.Syncopated);

        Assert.Equal(4, slots.Count);
        Assert.Equal(new long[] { 240, 720, 1200, 1680 }, slots.Select(s => s.Start));
        // The attack falls on the weak half; the strong position it creates is
        // the HELD pitch at the next given note's column.
        Assert.All(slots, s => Assert.False(s.IsStrong));
        // Every one but the last ties over — the last has no given note to
        // sound into.
        Assert.Equal(new[] { true, true, true, false }, slots.Select(s => s.RunsPastItsGivenNote));
    }

    [Fact]
    public void ATieIsNotWrittenAcrossARest()
    {
        // A chant cantus firmus carries rests. A note held across a rest is not
        // a suspension — the free voices breathe with the given voice.
        var given = new (long, long)[] { (0, 360), (480, 480), (960, 480) };

        var slots = VoiceRhythmGrid.Build(given, SpeciesLevel.Syncopated);

        Assert.False(slots[0].RunsPastItsGivenNote);  // a rest follows given note 0
        Assert.True(slots[1].RunsPastItsGivenNote);   // given note 2 begins where 1 ends
    }

    [Fact]
    public void TwoNotesTied_SingsTheFirstMinim_AndTiesTheSecondOver()
    {
        // C27 Phase 1: the sung suspension preparation — two minims, the
        // first sung in motion (strong), the second the preparation (weak),
        // tied into the next given note. Exists so a planned preparation is
        // never an entry from silence (C26). Prescribed by the cadence
        // planner only; no chooser draws it.
        var prescribed = new Dictionary<int, GivenNoteRhythm>
        {
            [1] = GivenNoteRhythm.TwoNotesTied,
            [3] = GivenNoteRhythm.TwoNotesTied,
        };
        var slots = VoiceRhythmGrid.Build(FourGiven(), SpeciesLevel.OneToOne,
            prescribedShapes: prescribed);

        var noteOne = slots.Where(s => s.GivenIndex == 1).ToList();
        Assert.Equal(new long[] { 480, 720 }, noteOne.Select(s => s.Start));
        Assert.Equal(new[] { true, false }, noteOne.Select(s => s.IsStrong));
        // Only the SECOND minim ties over, and only where a next given note
        // abuts: note 3 is the last, so its second minim has nothing to tie into.
        Assert.Equal(new[] { false, true }, noteOne.Select(s => s.RunsPastItsGivenNote));
        var noteThree = slots.Where(s => s.GivenIndex == 3).ToList();
        Assert.Equal(new[] { false, false }, noteThree.Select(s => s.RunsPastItsGivenNote));
    }

    [Fact]
    public void TheFloridMixture_RefusesToRunWithoutAChooser()
    {
        // Ruling C10-11: what chooses the shape is the difference between the
        // two realization manners, so the grid will not pick one on its own.
        Assert.Throws<ArgumentNullException>(
            () => VoiceRhythmGrid.Build(FourGiven(), SpeciesLevel.Florid));
    }

    // ── The Fux chooser: named rules, seed only among the survivors ────────

    private static IReadOnlyList<GivenNoteRhythm> FuxShapes(
        int givenCount, IReadOnlyList<int> phraseOf, long seed, out FuxFloridShapeChooser chooser)
    {
        var given = Enumerable.Range(0, givenCount)
            .Select(i => ((long)i * 480, 480L)).ToArray();
        var c = new FuxFloridShapeChooser();
        chooser = c;
        var slots = VoiceRhythmGrid.Build(given, SpeciesLevel.Florid, phraseOf, c, seed);
        // One shape per given note, recovered from the slots it produced.
        return Enumerable.Range(0, givenCount)
            .Select(g => ShapeOf(slots.Where(s => s.GivenIndex == g).ToList()))
            .ToList();
    }

    private static GivenNoteRhythm ShapeOf(IReadOnlyList<VoiceRhythmSlot> ofOneGivenNote) =>
        ofOneGivenNote.Count switch
        {
            1 when ofOneGivenNote[0].IsStrong => GivenNoteRhythm.SingleNote,
            1 => GivenNoteRhythm.SuspensionAttack,
            2 => GivenNoteRhythm.TwoNotes,
            3 => GivenNoteRhythm.ThreeNotes,
            _ => GivenNoteRhythm.FourNotes,
        };

    [Fact]
    public void Fux_OpensWithoutTheFastestValueAndWithoutATie()
    {
        var phraseOf = Enumerable.Repeat(0, 8).ToList();
        foreach (long seed in new long[] { 1, 12345, 777, 424242 })
        {
            var shapes = FuxShapes(8, phraseOf, seed, out _);
            Assert.NotEqual(GivenNoteRhythm.FourNotes, shapes[0]);
            Assert.NotEqual(GivenNoteRhythm.SuspensionAttack, shapes[0]);
        }
    }

    [Fact]
    public void Fux_ClosesEachPhraseOnOneNote_ApproachedByASuspension()
    {
        // Two phrases of five given notes.
        var phraseOf = new List<int> { 0, 0, 0, 0, 0, 1, 1, 1, 1, 1 };
        foreach (long seed in new long[] { 1, 12345, 777 })
        {
            var shapes = FuxShapes(10, phraseOf, seed, out _);
            Assert.Equal(GivenNoteRhythm.SingleNote, shapes[4]);
            Assert.Equal(GivenNoteRhythm.SingleNote, shapes[9]);
            Assert.Equal(GivenNoteRhythm.SuspensionAttack, shapes[3]);
            Assert.Equal(GivenNoteRhythm.SuspensionAttack, shapes[8]);
        }
    }

    [Fact]
    public void Fux_NeverWritesTwoUndividedGivenNotesInARow()
    {
        var phraseOf = Enumerable.Repeat(0, 16).ToList();
        foreach (long seed in new long[] { 1, 2, 3, 12345, 777, 424242 })
        {
            var shapes = FuxShapes(16, phraseOf, seed, out _);
            for (int g = 1; g < shapes.Count; g++)
                Assert.False(
                    shapes[g] == GivenNoteRhythm.SingleNote
                    && shapes[g - 1] == GivenNoteRhythm.SingleNote,
                    $"two single notes in a row at given note {g} (seed {seed})");
        }
    }

    [Fact]
    public void Fux_UsesTheFastestValueSparingly()
    {
        var phraseOf = Enumerable.Repeat(0, 24).ToList();
        foreach (long seed in new long[] { 1, 12345, 777, 424242, 345 })
        {
            var shapes = FuxShapes(24, phraseOf, seed, out _);
            int run = 0;
            foreach (var shape in shapes)
            {
                run = shape == GivenNoteRhythm.FourNotes ? run + 1 : 0;
                Assert.True(run <= FuxFloridShapeChooser.MaxConsecutiveFastest,
                    $"the fastest value ran over {run} given notes (seed {seed})");
            }
        }
    }

    [Fact]
    public void Fux_ReportsWhichRuleExcludedWhat()
    {
        // Ruling C10-11's "make sure it's explicit": every exclusion is
        // attributable to a NAMED rule, and the rule book is readable.
        var phraseOf = new List<int> { 0, 0, 0, 0, 0, 0 };
        FuxShapes(6, phraseOf, seed: 12345, out var chooser);

        Assert.NotEmpty(chooser.Applications);
        Assert.All(chooser.Applications, a => Assert.False(string.IsNullOrWhiteSpace(a.RuleName)));
        Assert.Contains(chooser.Applications, a => a.GivenIndex == 0 && a.RuleName.StartsWith("opening-"));
        Assert.Contains(chooser.Applications, a => a.GivenIndex == 5 && a.RuleName == "final-single-note");
        Assert.Equal(7, FuxFloridShapeChooser.RuleBook.Count);
        Assert.All(FuxFloridShapeChooser.RuleBook,
            r => Assert.False(string.IsNullOrWhiteSpace(r.Doctrine)));
    }

    [Fact]
    public void Fux_SameSeedGivesTheSameShapes()
    {
        var phraseOf = Enumerable.Repeat(0, 12).ToList();
        Assert.Equal(FuxShapes(12, phraseOf, 12345, out _), FuxShapes(12, phraseOf, 12345, out _));
        Assert.NotEqual(FuxShapes(12, phraseOf, 12345, out _), FuxShapes(12, phraseOf, 999, out _));
    }

    // ── The style chooser: a weight table, not rules ───────────────────────

    [Fact]
    public void Style_DrawsFromItsOwnTable_AndTwoStylesDiffer()
    {
        // Ruling C54 (2026-08-18): shapes are admitted by slot value class, so
        // the given slots must be real semibreves for the two styles' full
        // tables to be in play — a toy 480-chronon slot is below minim class
        // and would collapse every draw to SingleNote in both styles.
        long w = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var given = Enumerable.Range(0, 24).Select(i => ((long)i * w, w)).ToArray();
        var phraseOf = Enumerable.Repeat(0, 24).ToList();

        var palestrina = VoiceRhythmGrid.Build(given, SpeciesLevel.Florid, phraseOf,
            new StyleFloridShapeChooser("Late Renaissance polyphony"), 12345);
        var antico = VoiceRhythmGrid.Build(given, SpeciesLevel.Florid, phraseOf,
            new StyleFloridShapeChooser("Stile antico"), 12345);

        Assert.NotEqual(palestrina.Count, antico.Count);
    }

    [Fact]
    public void Style_AnUnseededLabelFallsBackRatherThanGuessing()
    {
        var chooser = new StyleFloridShapeChooser("Ars subtilior");
        Assert.Equal(StyleFloridWeights.Balanced, chooser.Weights);
    }

    [Fact]
    public void Style_ACloseDrawsTheArrivalDevices_NotOnlyASingleNote()
    {
        // Ruling C48 (2026-08-13): at a phrase-final given note the style
        // chooser prices the corpus arrival devices — strike-and-hold,
        // still-resolving division, late re-entry — instead of forcing every
        // voice to one simultaneous held note (the joint freeze). Run shapes
        // and tie shapes never appear at a close.
        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony");
        var weighted = chooser.WeightedShapes(
            5, 8, isPhraseLast: true, isPhrasePenultimate: false,
            previous: Array.Empty<GivenNoteRhythm>());

        var byShape = weighted.ToDictionary(e => e.Shape, e => e.Weight);
        Assert.Equal(
            new HashSet<GivenNoteRhythm>
            {
                GivenNoteRhythm.SingleNote, GivenNoteRhythm.TwoNotes,
                GivenNoteRhythm.RestThenNote,
            },
            byShape.Keys.ToHashSet());
        // The plain strike stays the majority device; the resting re-entry is
        // the rarest (§2.5's measured 11%).
        Assert.True(byShape[GivenNoteRhythm.SingleNote] > byShape[GivenNoteRhythm.TwoNotes]);
        Assert.True(byShape[GivenNoteRhythm.TwoNotes] > byShape[GivenNoteRhythm.RestThenNote]);
    }

    [Fact]
    public void Style_ThePiecesFirstGivenNoteKeepsThePlainSingleNote()
    {
        // A one-note opening phrase has no arrival to stagger into (C48).
        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony");
        var weighted = chooser.WeightedShapes(
            0, 8, isPhraseLast: true, isPhrasePenultimate: false,
            previous: Array.Empty<GivenNoteRhythm>());
        Assert.Equal(GivenNoteRhythm.SingleNote, Assert.Single(weighted).Shape);
    }

    // ── C85 Phase 4a: the handoff (C84.2) ─────────────────────────────────

    private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>The FourNotes weight at one interior given note, previous
    /// note a held semibreve (no run in being), under the given handoff gap.</summary>
    private static int QuickInitiationWeight(StyleFloridShapeChooser chooser, int? handoffGapSlots)
        => chooser.WeightedShapes(
                3, 8, isPhraseLast: false, isPhrasePenultimate: false,
                previous: new[] { GivenNoteRhythm.SingleNote },
                givenLengthChronons: Semibreve,
                previousLengthChronons: new long?[] { Semibreve },
                phrasePosition: null, handoffGapSlots: handoffGapSlots)
            .Single(e => e.Shape == GivenNoteRhythm.FourNotes).Weight;

    [Fact]
    public void Handoff_AnOpportunityScalesQuickInitiation_ByTheFittedSeamMix()
    {
        // C85 Phase 4a: a decided run end in another voice within two of its
        // short-note slots scales quick INITIATION up. The three gap classes
        // divide the profile's fitted seam mix — the one-slot delay carries
        // the largest share of corpus seams (PASSED_RUNS.md §2), so it takes
        // the peak multiplier, the seamless tranche next, the two-slot delay
        // least; every class beats no opportunity at all.
        var profile = RunProfile.AtSmoothness(RunProfile.SmoothnessDefault);
        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony", runProfile: profile);

        int none = QuickInitiationWeight(chooser, null);
        int seamless = QuickInitiationWeight(chooser, 0);
        int oneSlot = QuickInitiationWeight(chooser, 1);
        int twoSlot = QuickInitiationWeight(chooser, 2);

        Assert.True(oneSlot > seamless);
        Assert.True(seamless > twoSlot);
        Assert.True(twoSlot > none);
        // The most-favored class carries the full HandoffInitiationScale.
        Assert.Equal((int)Math.Round(none * profile.HandoffInitiationScale), oneSlot);
    }

    // ── Ruling C89: the planned run-chain intent ──────────────────────────

    [Fact]
    public void RunIntent_ScalesQuickInitiation_ByTheProfileKnobTimesItsOwnScale()
    {
        // C89: a plan's run-chain intent at this given note scales quick
        // INITIATION by IntentInitiationScale times the intent's own scale
        // (the D285 strengthened retry passes 2). Soft — a multiplier on the
        // same weights, never a gate.
        var profile = RunProfile.AtSmoothness(RunProfile.SmoothnessDefault);
        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony", runProfile: profile);
        int At(double? intent) => chooser.WeightedShapes(
                3, 8, isPhraseLast: false, isPhrasePenultimate: false,
                previous: new[] { GivenNoteRhythm.SingleNote },
                givenLengthChronons: Semibreve,
                previousLengthChronons: new long?[] { Semibreve },
                phrasePosition: null, handoffGapSlots: null, runIntentScale: intent)
            .Single(e => e.Shape == GivenNoteRhythm.FourNotes).Weight;

        int none = At(null);
        Assert.Equal((int)Math.Round(none * profile.IntentInitiationScale), At(1.0));
        Assert.Equal((int)Math.Round(none * profile.IntentInitiationScale * 2), At(2.0));
    }

    [Fact]
    public void Handoff_WithoutARunProfileTheGapChangesNothing()
    {
        // No run profile = the ladder is off entirely; a handoff gap handed
        // to such a chooser is inert, so every pre-4a caller keeps its
        // exact output.
        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony");
        Assert.Equal(
            QuickInitiationWeight(chooser, null),
            QuickInitiationWeight(chooser, 0));
    }

    [Fact]
    public void Handoff_ARunInBeingKeepsItsContinueOdds_TheGapReadsOnlyAtInitiation()
    {
        // With three or more trailing short notes the ladder is in its
        // continuation branch — the length table's continue-odds govern and
        // the handoff gap is not consulted (a running voice is not taking
        // up a handoff; it is already running).
        var profile = RunProfile.AtSmoothness(RunProfile.SmoothnessDefault);
        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony", runProfile: profile);
        IReadOnlyList<(GivenNoteRhythm Shape, int Weight)> WeightedAt(int? gap)
            => chooser.WeightedShapes(
                3, 8, isPhraseLast: false, isPhrasePenultimate: false,
                previous: new[] { GivenNoteRhythm.FourNotes },
                givenLengthChronons: Semibreve,
                previousLengthChronons: new long?[] { Semibreve },
                phrasePosition: null, handoffGapSlots: gap);
        Assert.Equal(WeightedAt(null), WeightedAt(0));
    }

    [Fact]
    public void CloseArrivalWeights_DefaultIsTheC48Fit_AndACustomRecordGoverns()
    {
        // Parameterized 2026-08-13 on his instruction ("set the 70 19 11 as
        // default"): the record's defaults are the C48 corpus fit, and a
        // chooser built with a custom record draws the close from it.
        Assert.Equal(70, CloseArrivalWeights.Default.SingleNote);
        Assert.Equal(19, CloseArrivalWeights.Default.TwoNotes);
        Assert.Equal(11, CloseArrivalWeights.Default.RestThenNote);

        var custom = new CloseArrivalWeights(SingleNote: 1, TwoNotes: 2, RestThenNote: 97);
        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony", custom);
        var byShape = chooser.WeightedShapes(
                5, 8, isPhraseLast: true, isPhrasePenultimate: false,
                previous: Array.Empty<GivenNoteRhythm>())
            .ToDictionary(e => e.Shape, e => e.Weight);
        Assert.Equal(97, byShape[GivenNoteRhythm.RestThenNote]);
        Assert.Equal(1, byShape[GivenNoteRhythm.SingleNote]);
    }

    [Fact]
    public void RestThenNote_RestsTheFirstHalf_AndNeverTies()
    {
        var (num, den, strong) = Assert.Single(
            VoiceRhythmGrid.AttacksOf(GivenNoteRhythm.RestThenNote));
        Assert.Equal(1, num);
        Assert.Equal(2, den);
        Assert.False(strong);
        Assert.False(VoiceRhythmGrid.ShapeTiesOver(GivenNoteRhythm.RestThenNote));
    }

    [Fact]
    public void Style_AZeroWeightExcludesAShapeEntirely()
    {
        var given = Enumerable.Range(0, 20).Select(i => ((long)i * 480, 480L)).ToArray();
        var phraseOf = Enumerable.Repeat(0, 20).ToList();
        var noFastest = new StyleFloridWeights(
            SingleNote: 30, TwoNotes: 40, FourNotes: 0, SuspensionAttack: 30);

        var slots = VoiceRhythmGrid.Build(given, SpeciesLevel.Florid, phraseOf,
            new StyleFloridShapeChooser(noFastest), 12345);

        for (int g = 0; g < 20; g++)
            Assert.NotEqual(4, slots.Count(s => s.GivenIndex == g));
    }

    // ── Through the engine ─────────────────────────────────────────────────

    private static JointVoiceSearchRequest EngineRequest(
        IReadOnlyList<VoiceEvent> cantus, params FreeVoiceSlotSpec[] slots)
        => new(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots.ToList(),
            new List<(ulong, ulong)> { (0UL, (ulong)(cantus.Count * 480)) },
            DDorian(), RuleWeights.None, Seed: 12345);

    private static List<VoiceEvent> Cantus(int count) =>
        Enumerable.Range(0, count)
            .Select(i => new VoiceEvent(i * 480L, 480L,
                new[] { 62, 64, 65, 67, 65, 64, 62, 62 }[i % 8]))
            .ToList();

    [Fact]
    public void FreeVoiceNotes_StopWithTheirGivenNote_NotAtTheNextOne()
    {
        // Here each given note sounds for 360 of the 480 chronons before the
        // next one begins. Reading a free voice's note length as the distance
        // to the next onset would let every note swallow the rest — the defect
        // the byte-identity sweep caught while the per-voice grid was built.
        var cantus = Enumerable.Range(0, 8)
            .Select(i => new VoiceEvent(i * 480L, 360L, new[] { 62, 64, 65, 67, 65, 64, 62, 62 }[i]))
            .ToList();

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(EngineRequest(cantus,
                new("Free voice 1 (above)", true, 1, new Ambitus(60, 76)),
                new("Free voice 2 (above)", true, 2, new Ambitus(72, 88)))));

        foreach (var voice in success.Voices)
        {
            Assert.Equal(8, voice.Events.Count);
            Assert.All(voice.Events, e => Assert.Equal(360L, e.LengthChronons));
        }
    }

    [Fact]
    public void EveryFreeVoiceStillWritesOneNotePerGivenNote_AtOneToOne()
    {
        var cantus = Cantus(6);

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(EngineRequest(cantus,
                new("Free voice 1 (above)", true, 1, new Ambitus(60, 76)),
                new("Free voice 2 (above)", true, 2, new Ambitus(72, 88)))));

        Assert.All(success.Voices, v =>
        {
            Assert.Equal(cantus.Count, v.Events.Count);
            Assert.Equal(cantus.Select(c => c.StartChronons), v.Events.Select(e => e.StartChronons));
            Assert.Equal(cantus.Select(c => c.LengthChronons), v.Events.Select(e => e.LengthChronons));
        });
    }

    [Fact]
    public void TheEngineSolvesAVoiceWritingTwoNotesPerGivenNote()
    {
        // The point of the whole stage: a voice whose grid is finer than the
        // given voice's is searched like any other.
        var cantus = Cantus(8);

        var success = Assert.IsType<JointVoiceSearchSuccess>(
            new JointVoiceSearchEngine(CalmPolicy()).Solve(EngineRequest(cantus,
                new("Free voice 1 (above)", true, 1, new Ambitus(60, 76), SpeciesLevel.TwoToOne),
                new("Free voice 2 (above)", true, 2, new Ambitus(72, 88)))));

        Assert.Equal(16, success.Voices[0].Events.Count);
        Assert.All(success.Voices[0].Events, e => Assert.Equal(240L, e.LengthChronons));
        Assert.Equal(8, success.Voices[1].Events.Count);
        Assert.All(success.Voices[1].Events, e => Assert.Equal(480L, e.LengthChronons));
    }
}
