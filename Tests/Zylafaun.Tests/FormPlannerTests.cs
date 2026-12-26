using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Free-fabric Phase 2 (rulings C34/C37/C39): the multi-point FormPlanner —
/// corpus-table draws for lengths, cadence degrees and the soggetto sequence —
/// and the multi-point scaffold solving end to end.
/// </summary>
public class FormPlannerTests
{
    private static readonly long W =
        checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    /// <summary>Two nine-semibreve phrases — a vocabulary of two soggetti.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) TwoPhrases()
    {
        int[] first = { 62, 64, 62, 60, 62, 64, 65, 64, 62 };
        int[] second = { 65, 64, 62, 64, 65, 67, 65, 64, 62 };
        var cf = new List<VoiceEvent>();
        for (int i = 0; i < first.Length; i++)
            cf.Add(new VoiceEvent(i * W, W, first[i]));
        for (int i = 0; i < second.Length; i++)
            cf.Add(new VoiceEvent((9 + i) * W, W, second[i]));
        return (cf, new List<(ulong, ulong)>
            { (0UL, (ulong)(9 * W)), ((ulong)(9 * W), (ulong)(18 * W)) });
    }

    private static (List<VoiceEvent> Cf, FigureVocabulary Vocab) Source(long seed = 5)
    {
        var (cf, phrases) = TwoPhrases();
        var vocab = FigureVocabularyPlanner.Plan(
            cf, phrases, DDorian(), FigureVocabularyOptions.PracticeDefault, seed);
        return (cf, vocab);
    }

    [Fact]
    public void Plan_IsDeterministic()
    {
        var (cf, vocab) = Source();
        var a = FormPlanner.Plan(7, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault, seed: 12345);
        var b = FormPlanner.Plan(7, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault, seed: 12345);

        Assert.NotNull(a); Assert.NotNull(b);
        Assert.Equal(a!.Points.Count, b!.Points.Count);
        for (int i = 0; i < a.Points.Count; i++)
        {
            Assert.Equal(a.Points[i].LengthChronons, b.Points[i].LengthChronons);
            Assert.Same(a.Points[i].Soggetto, b.Points[i].Soggetto);
            Assert.Equal(a.Points[i].SoggettoStartTone, b.Points[i].SoggettoStartTone);
            Assert.Equal(a.Points[i].CadenceTone, b.Points[i].CadenceTone);
        }
    }

    [Fact]
    public void EveryPoint_HoldsItsSoggettoAndClose_AndClosesInMode()
    {
        var (cf, vocab) = Source();
        foreach (long seed in new[] { 1L, 2L, 3L, 12345L, 777L })
        {
            var plan = FormPlanner.Plan(7, cf, vocab, DDorian(),
                FormPlannerOptions.PracticeDefault, seed);
            Assert.NotNull(plan);
            foreach (var point in plan!.Points)
            {
                long soggettoDur = point.Soggetto.CanonicalDurations.Sum();
                Assert.True(point.LengthChronons >= soggettoDur + W,
                    $"point of {point.LengthChronons} cannot hold soggetto {soggettoDur} + close");
                Assert.True(DDorian().IsInMode(point.CadenceTone));
                Assert.InRange(Math.Abs(point.CadenceTone - 62), 0, 6);
            }
        }
    }

    // ── Ruling C89: the planned run chains ────────────────────────────────

    private static int FillersOf(FormPointPlan point)
    {
        long soggettoDur = point.Soggetto.CanonicalDurations.Sum();
        long remaining = point.LengthChronons - soggettoDur;
        long closeLength = W + remaining % W;
        return (int)((remaining - closeLength) / W);
    }

    [Fact]
    public void C89_ChainsDrawnAtAForcedRate_SitInsideTheInterior_Deterministically()
    {
        // At a rate that makes the per-point draw certain, every point with
        // two or more interior fillers carries a chain, and the chain lies
        // wholly inside the interior: at least two segments, on consecutive
        // fillers, never touching the soggetto or the close.
        var (cf, vocab) = Source();
        var options = FormPlannerOptions.PracticeDefault with
            { Form = PalestrinaCorpusProfiles.Form with { HandedChainsPer100Semibreves = 10_000 } };
        var a = FormPlanner.Plan(7, cf, vocab, DDorian(), options, seed: 4242);
        var b = FormPlanner.Plan(7, cf, vocab, DDorian(), options, seed: 4242);
        Assert.NotNull(a);
        bool any = false;
        for (int i = 0; i < a!.Points.Count; i++)
        {
            var point = a.Points[i];
            int fillers = FillersOf(point);
            if (fillers < 2)
            {
                Assert.Null(point.PlannedRunChains);
                continue;
            }
            var chain = Assert.Single(point.PlannedRunChains!);
            any = true;
            Assert.InRange(chain.Segments, 2, fillers);
            Assert.InRange(chain.StartFillerOrdinal, 0, fillers - chain.Segments);
            // deterministic: the same seed draws the same chain
            var other = Assert.Single(b!.Points[i].PlannedRunChains!);
            Assert.Equal(chain, other);
        }
        Assert.True(any, "no point offered two fillers — the fixture is too small to test with");
    }

    [Fact]
    public void C89_RateZero_DrawsNoChains()
    {
        var (cf, vocab) = Source();
        var plan = FormPlanner.Plan(7, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault with { Form = PalestrinaCorpusProfiles.Form with { HandedChainsPer100Semibreves = 0 } },
            seed: 4242);
        Assert.All(plan!.Points, p => Assert.Null(p.PlannedRunChains));
    }

    [Fact]
    public void TheFirstPoint_TakesTheChantsFirstSoggetto_Fresh()
    {
        var (cf, vocab) = Source();
        foreach (long seed in new[] { 1L, 2L, 12345L })
        {
            var plan = FormPlanner.Plan(5, cf, vocab, DDorian(),
                FormPlannerOptions.PracticeDefault, seed);
            Assert.Equal(0, plan!.Points[0].Soggetto.Phrase);
        }
    }

    [Fact]
    public void PointVocabulary_RelabelsSourceFiguresByPoint()
    {
        var (cf, vocab) = Source();
        var plan = FormPlanner.Plan(4, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault, seed: 12345)!;

        var pointVocab = FormPlanner.BuildPointVocabulary(plan, vocab);

        for (int i = 0; i < plan.Points.Count; i++)
        {
            // The point's OWN figure group (FiguresForPhrase would add the
            // piece's head figure to every phrase, by design).
            var figures = pointVocab.Figures.Where(f => f.Phrase == i).ToList();
            Assert.NotEmpty(figures);
            var soggetto = figures.Single(f => f.Kind == FigureKind.Soggetto);
            // The point's soggetto, relabeled: same contour, same source index.
            Assert.Equal(plan.Points[i].Soggetto.DegreeContour, soggetto.DegreeContour);
            Assert.Equal(plan.Points[i].Soggetto.FirstGivenIndex, soggetto.FirstGivenIndex);
        }
    }

    [Fact]
    public void MultiPointScaffold_TilesAndSolves()
    {
        var (cf, vocab) = Source();
        var plan = FormPlanner.Plan(3, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault, seed: 12345)!;
        var (scaffold, spans) = FormPlanScaffoldEmitter.Emit(plan, DDorian());

        // The spans tile the whole form; each carries its point's material
        // and, at a boundary drawn NOT to elide (C72), the C46 breath at its
        // end — an elided boundary adds nothing.
        Assert.Equal(3, spans.Count);
        Assert.Equal(0UL, spans[0].Start);
        for (int i = 1; i < spans.Count; i++)
            Assert.Equal(spans[i - 1].End, spans[i].Start);
        int breathed = plan.Points.Take(spans.Count - 1)
            .Count(pt => !pt.ElidesIntoNext);
        Assert.Equal((ulong)(plan.TotalChronons + breathed * W), spans[^1].End);

        int hi = scaffold.Max(e => e.Pitch), lo = scaffold.Min(e => e.Pitch);
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1,
                new Ambitus(hi + 5 - 7, hi + 5 + 7),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
            new("Free voice 1 (below)", Above: false, StackIndex: 1,
                new Ambitus(lo - 5 - 7, lo - 5 + 7),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        };
        var cadences = CadencePlanner.Plan(scaffold, spans, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 12345, cantusSounds: false);
        var imitation = ImitationPlanner.Plan(scaffold, spans, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 12345, cantusSounds: false);

        var outcome = new JointVoiceSearchEngine(CalmPolicy()).Solve(
            new JointVoiceSearchRequest(
                new List<FixedVoiceSpec>
                    { new("Cantus", scaffold, JudgePairwise: true, Sounding: false) },
                slots, spans, DDorian(), RuleWeights.None,
                Seed: 12345,
                CadencePlans: cadences,
                ImitationPlans: imitation,
                FigureVocabulary: FormPlanner.BuildPointVocabulary(plan, vocab)));

        var success = Assert.IsType<JointVoiceSearchSuccess>(outcome);
        foreach (var voice in success.Voices)
            Assert.NotEmpty(voice.Events);
    }

    /// <summary>
    /// Rulings C46/C72: the scaffold leaves exactly one semibreve of silence
    /// at a point boundary drawn NOT to elide, NO silence at an elided
    /// boundary (the phrases abut — the next point's eliding entry carries
    /// the sound instead of a bridge), and nothing after the last point.
    /// </summary>
    [Fact]
    public void MultiPointScaffold_BoundariesElideOrBreathePerThePlan()
    {
        var (cf, vocab) = Source();
        var plan = FormPlanner.Plan(4, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault, seed: 12345)!;
        var (scaffold, spans) = FormPlanScaffoldEmitter.Emit(plan, DDorian());

        // The seed-12345 draw must exercise BOTH kinds, or the test says
        // nothing (it does: boundaries 0 and 2 elide, boundary 1 breathes).
        Assert.Contains(plan.Points.Take(3), pt => pt.ElidesIntoNext);
        Assert.Contains(plan.Points.Take(3), pt => !pt.ElidesIntoNext);

        // Inside a point the given notes tile with no gap; at each boundary
        // the gap is the plan's drawn treatment.
        for (int i = 1; i < scaffold.Count; i++)
        {
            long previousEnd = scaffold[i - 1].StartChronons + scaffold[i - 1].LengthChronons;
            long gap = scaffold[i].StartChronons - previousEnd;
            int boundaryPoint = -1;
            for (int b = 1; b < spans.Count; b++)
                if ((long)spans[b].Start == scaffold[i].StartChronons) boundaryPoint = b - 1;
            long expected = boundaryPoint < 0 ? 0
                : plan.Points[boundaryPoint].ElidesIntoNext ? 0 : W;
            Assert.Equal(expected, gap);
        }

        // The piece ends on the last close, breath-free.
        Assert.Equal((long)spans[^1].End,
            scaffold[^1].StartChronons + scaffold[^1].LengthChronons);
    }

    /// <summary>
    /// Ruling C46's REASON: the two mechanisms that carry sound across a point
    /// boundary — the C34 seam bridge and the Form B imitation pre-statement —
    /// are both reachable only through a gap in the given voice. Before the
    /// breath existed the scaffold tiled the timeline and BOTH were structurally
    /// unreachable in this mode, silently: the seam planner saw
    /// <c>hasGap == false</c> at every boundary and planned no bridge at all.
    /// </summary>
    [Fact]
    public void MultiPointScaffold_SeamPlannerFindsRealGaps_AndPlansBridges()
    {
        // C72 note: this test pins the BREATHED-boundary machinery, so the
        // elision draw is turned off — every boundary keeps its C46 breath.
        var (cf, vocab) = Source();
        var plan = FormPlanner.Plan(4, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault with { Form = PalestrinaCorpusProfiles.Form with { ElisionRate = 0.0 } },
            seed: 12345)!;
        var (scaffold, spans) = FormPlanScaffoldEmitter.Emit(plan, DDorian());

        int hi = scaffold.Max(e => e.Pitch), lo = scaffold.Min(e => e.Pitch);
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1,
                new Ambitus(hi + 5 - 7, hi + 5 + 7),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
            new("Free voice 1 (below)", Above: false, StackIndex: 1,
                new Ambitus(lo - 5 - 7, lo - 5 + 7),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        };
        var cadences = CadencePlanner.Plan(scaffold, spans, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: 12345, cantusSounds: false);
        var imitation = ImitationPlanner.Plan(scaffold, spans, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 12345, cantusSounds: false);

        var seams = Services.Generators.Counterpoint.Texture.SeamPlanner.Plan(
            scaffold, spans, slots, cadences, imitation,
            Services.Generators.Counterpoint.Texture.SeamPlannerOptions.PracticeDefault,
            seed: 12345);

        // Every boundary's gap is the breath, named in the plan entry.
        Assert.NotEmpty(seams);
        Assert.All(seams, s =>
            Assert.Equal(W, s.GapEndChronons - s.GapStartChronons));

        // And at least one boundary carries a bridge across it — the thing that
        // could never happen while the scaffold tiled.
        Assert.Contains(seams, s => s.Bridges.Count > 0);
    }

    /// <summary>
    /// Ruling C72: at an ELIDED boundary the phrases abut — the seam planner
    /// sees no gap and plans no bridge there — and the next point's FIRST
    /// voice enters during the previous point's closing semibreve: its head
    /// tone is pinned at the close given note's second attack, consonant with
    /// the planned closing tone, and its statement continues at the phrase
    /// start.
    /// </summary>
    [Fact]
    public void ElidedBoundary_TheNextPointsFirstVoiceEntersDuringTheClose()
    {
        var (cf, vocab) = Source();
        var plan = FormPlanner.Plan(4, cf, vocab, DDorian(),
            FormPlannerOptions.PracticeDefault, seed: 12345)!;
        var (scaffold, spans) = FormPlanScaffoldEmitter.Emit(plan, DDorian());
        Assert.Contains(plan.Points.Take(3), pt => pt.ElidesIntoNext);

        int hi = scaffold.Max(e => e.Pitch), lo = scaffold.Min(e => e.Pitch);
        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1,
                new Ambitus(hi + 5 - 7, hi + 5 + 7),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
            new("Free voice 1 (below)", Above: false, StackIndex: 1,
                new Ambitus(lo - 5 - 7, lo - 5 + 7),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        };
        // C139 (2026-11-17): the grades as they stood before it. With a Full close
        // where the melody lands on the final, the top voice carries the suspension
        // there and is no longer free to enter during the close, so with two voices
        // this seed plans no eliding entry. Which of the two governs such a join is
        // his to rule; this test keeps testing the elision itself.
        var cadences = CadencePlanner.Plan(scaffold, spans, slots, DDorian(),
            CadencePlannerOptions.PracticeDefault with { FullWhereChantLandsOnFinal = false },
            seed: 12345, cantusSounds: false);
        var imitation = ImitationPlanner.Plan(scaffold, spans, slots, DDorian(),
            ImitationPlannerOptions.PracticeDefault, seed: 12345, cantusSounds: false,
            cadencePlans: cadences, style: ImitationWithTheValuesOff.Palestrinas);

        // No bridge and no gap at any elided boundary.
        var seams = Services.Generators.Counterpoint.Texture.SeamPlanner.Plan(
            scaffold, spans, slots, cadences, imitation,
            Services.Generators.Counterpoint.Texture.SeamPlannerOptions.PracticeDefault,
            seed: 12345);
        foreach (var s in seams)
            if (plan.Points[s.Boundary].ElidesIntoNext)
            {
                Assert.Equal(s.GapStartChronons, s.GapEndChronons);
                Assert.Empty(s.Bridges);
            }

        // At least one planned point after an elided boundary carries an
        // ELIDING entry: a pin at the previous phrase's LAST given note,
        // second attack, consonant with the close it sounds against.
        var givenStartOf = scaffold.Select(e => e.StartChronons).ToList();
        int FirstGivenOfPhrase(int p) =>
            givenStartOf.FindIndex(t => t >= (long)spans[p].Start);
        var rewritten = Services.Generators.Counterpoint.Imitation
            .ElidedCloseRewriter.OpenElidedCloses(
                cadences, imitation, FirstGivenOfPhrase);
        bool sawEliding = false;
        foreach (var point in imitation)
        {
            if (point.Phrase == 0
                || !plan.Points[point.Phrase - 1].ElidesIntoNext) continue;
            int gFirst = FirstGivenOfPhrase(point.Phrase);
            var eliding = point.Entries.FirstOrDefault(
                e => e.Pins.Any(pin => pin.GivenIndex == gFirst - 1));
            if (eliding is null) continue;
            sawEliding = true;
            var seamPin = eliding.Pins.Single(pin => pin.GivenIndex == gFirst - 1);
            Assert.Equal(1, seamPin.AttackOrdinal);
            Assert.Equal(GivenNoteRhythm.TwoNotes,
                eliding.Shapes.Single(sh => sh.GivenIndex == gFirst - 1).Shape);
            int closeTone = scaffold[gFirst - 1].Pitch;
            Assert.Contains(System.Math.Abs(seamPin.Pitch - closeTone) % 12,
                new[] { 0, 3, 4, 7, 8, 9 });
            // C72's restruck close: the eliding voice never holds the
            // fundament or a resolving suspension through the seam, and the
            // rewriter opens its own close to TwoNotes so the soggetto head
            // can take the second minim.
            var previousCadence = cadences.FirstOrDefault(
                c => c.Phrase == point.Phrase - 1);
            var seamRole = previousCadence?.Voices.FirstOrDefault(
                v => v.Slot == eliding.Slot);
            if (seamRole is not null)
            {
                Assert.NotEqual(CadenceRole.Basizans, seamRole.Role);
                Assert.NotEqual(CadenceRole.StepClose, seamRole.Role);
                Assert.NotEqual(CadenceDevice.Suspension, seamRole.Device);
                var openedVoice = rewritten
                    .First(c => c.Phrase == point.Phrase - 1).Voices
                    .First(v => v.Slot == eliding.Slot);
                Assert.Equal(GivenNoteRhythm.TwoNotes,
                    openedVoice.Shapes.Single(sh => sh.GivenIndex == gFirst - 1).Shape);
            }
        }
        Assert.True(sawEliding,
            "no elided boundary produced an eliding entry at seed 12345");
    }

    /// <summary>
    /// Ruling C87 (2026-09-04): a drawn elision is revoked when the two closes
    /// it joins lie a step or less apart (pitch-class distance 1..clearance);
    /// identical closes keep theirs, and clearance 0 turns revocation off.
    /// The probe filter runs BEFORE the pass, so a filter forcing closes and
    /// elisions exercises the pass directly.
    /// </summary>
    [Theory]
    [InlineData(2, new[] { 60, 59, 62, 62 }, new[] { false, true, true })]  // semitone revoked; 3 apart kept; identical kept
    [InlineData(2, new[] { 60, 62, 65, 62 }, new[] { false, true, true })]  // whole tone revoked; larger kept
    [InlineData(0, new[] { 60, 59, 62, 62 }, new[] { true, true, true })]   // clearance 0: nothing revoked
    public void DeElision_RevokesElisionsAtCrowdedCloses(
        int clearance, int[] closes, bool[] expectedElides)
    {
        var (cf, vocab) = Source();
        FormPlanner.ProbePlanFilter = plan => new FormPlan(
            plan.Points.Select((pt, i) => pt with
            {
                CadenceTone = closes[i],
                ElidesIntoNext = i < plan.Points.Count - 1,
            }).ToList());
        try
        {
            var plan = FormPlanner.Plan(4, cf, vocab, DDorian(),
                FormPlannerOptions.PracticeDefault with
                { ElisionCloseClearanceSemitones = clearance },
                seed: 12345)!;
            for (int i = 0; i < expectedElides.Length; i++)
                Assert.Equal(expectedElides[i], plan.Points[i].ElidesIntoNext);
        }
        finally
        {
            FormPlanner.ProbePlanFilter = null;
        }
    }

    // ── Ruling C109: points of imitation that span cadences ───────────────

    /// <summary>C109 switched on (its first amendment keeps it off by
    /// default until the search is faster).</summary>
    private static readonly FormPlannerOptions Spanning =
        FormPlannerOptions.PracticeDefault with { CorpusPointSpans = true };

    [Fact]
    public void C109_APointDrawsItsVoicesAndStretches_ThatSumToItsLength_Deterministically()
    {
        // With the texture's voice count given, every point draws two to four
        // voices stating its soggetto and is cut into stretches of at least
        // two semibreves, the first holding the soggetto and a close, the
        // stretches summing to the point; the same seed draws the same.
        var (cf, vocab) = Source();
        int multi = 0, points = 0;
        foreach (long seed in new[] { 1L, 2L, 3L, 12345L, 777L, 4242L })
        {
            var a = FormPlanner.Plan(7, cf, vocab, DDorian(), Spanning, seed, voiceCount: 4)!;
            var b = FormPlanner.Plan(7, cf, vocab, DDorian(), Spanning, seed, voiceCount: 4)!;
            for (int i = 0; i < a.Points.Count; i++)
            {
                var pt = a.Points[i];
                points++;
                Assert.InRange(pt.VoicesStating, 2, 4);
                Assert.NotNull(pt.Design);
                Assert.Equal(pt.LengthChronons, b.Points[i].LengthChronons);
                Assert.Equal(pt.VoicesStating, b.Points[i].VoicesStating);
                long soggettoDur = pt.Soggetto.CanonicalDurations.Sum();
                if (pt.Spans is not { Count: > 1 } spans) continue;
                multi++;
                Assert.Equal(pt.LengthChronons, spans.Sum(s => s.Semibreves) * W);
                Assert.True(spans[0].Semibreves * W >= soggettoDur + W);
                Assert.All(spans, s => Assert.True(s.Semibreves >= 2));
                Assert.Equal(pt.CadenceTone, spans[^1].CloseTone);
                Assert.All(spans, s => Assert.True(DDorian().IsInMode(s.CloseTone)));
                Assert.Equal(spans.Select(s => s.Semibreves), b.Points[i].Spans!.Select(s => s.Semibreves));
            }
        }
        Assert.True(multi > points / 3, $"only {multi} of {points} points span a cadence");
    }

    [Fact]
    public void C109_APointHoldsTheEntriesItDrew()
    {
        // The point's given notes — its soggetto's tones, then one per
        // semibreve — reach the last follower's entry; and the piece's last
        // point, which nothing follows, holds that entry's statement and the
        // cadence zone after it too. A point eliding into the next may let
        // its last statements carry past its close.
        var (cf, vocab) = Source();
        foreach (long seed in new[] { 1L, 2L, 3L, 12345L, 777L, 4242L })
        {
            var plan = FormPlanner.Plan(7, cf, vocab, DDorian(), Spanning, seed, voiceCount: 4)!;
            for (int i = 0; i < plan.Points.Count; i++)
            {
                var pt = plan.Points[i];
                var d = pt.Design!;
                long soggettoDur = pt.Soggetto.CanonicalDurations.Sum();
                int given = pt.Soggetto.ToneCount + (int)(pt.LengthChronons / W) - (int)((soggettoDur + W - 1) / W);
                int lastEntry = pt.EntryGaps is { Count: > 0 } gaps
                    ? gaps.Sum() : (pt.VoicesStating - 1) * Math.Max(1, d.LagGivenNotes);
                int need = i == plan.Points.Count - 1
                    ? lastEntry + SoggettoImitationDesign.NotesNeeded(d.HeadRhythm, Math.Min(4, pt.Soggetto.ToneCount)) + 3
                    : lastEntry + 1;
                Assert.True(given >= need, $"seed {seed}, point {i + 1}: {given} given notes, {need} needed");
            }
        }
    }

    [Fact]
    public void C109_SwitchedOff_ThePlanIsTheOneCadencePerPointPlan()
    {
        // Off — the default since C109's first amendment — the voice count
        // changes nothing: the plan is the one-cadence-per-point plan.
        var (cf, vocab) = Source();
        Assert.False(FormPlannerOptions.PracticeDefault.CorpusPointSpans);
        var a = FormPlanner.Plan(7, cf, vocab, DDorian(), FormPlannerOptions.PracticeDefault, seed: 12345, voiceCount: 4)!;
        var b = FormPlanner.Plan(7, cf, vocab, DDorian(), FormPlannerOptions.PracticeDefault, seed: 12345)!;
        Assert.Equal(a.Points.Select(p => p.LengthChronons), b.Points.Select(p => p.LengthChronons));
        Assert.All(a.Points, p => { Assert.Null(p.Spans); Assert.Equal(0, p.VoicesStating); });
    }

    [Fact]
    public void C109_TheEmitterWritesOnePhrasePerStretch_AbuttingInsideThePoint()
    {
        var (cf, vocab) = Source();
        var plan = Enumerable.Range(1, 40)
            .Select(s => FormPlanner.Plan(4, cf, vocab, DDorian(), Spanning, s, voiceCount: 4)!)
            .First(p => p.Points.Any(pt => pt.Spans is { Count: > 1 }));
        var (events, phrases) = FormPlanScaffoldEmitter.Emit(plan, DDorian());
        var pointOf = FormPlanScaffoldEmitter.PointOfPhrase(plan);
        Assert.Equal(phrases.Count, pointOf.Length);
        for (int q = 0; q + 1 < phrases.Count; q++)
            if (pointOf[q] == pointOf[q + 1])
            {
                Assert.Equal(phrases[q].End, phrases[q + 1].Start);
                // the stretch's close ends exactly where the next stretch begins
                var close = events.Last(e => (ulong)e.StartChronons < phrases[q].End);
                Assert.Equal((long)phrases[q].End, close.StartChronons + close.LengthChronons);
            }
        // each spanning point's last close is exactly one semibreve
        for (int q = 0; q < phrases.Count; q++)
            if ((q + 1 == phrases.Count || pointOf[q + 1] != pointOf[q])
                && plan.Points[pointOf[q]].Spans is { Count: > 1 })
            {
                var close = events.Last(e => (ulong)e.StartChronons < phrases[q].End);
                Assert.Equal(W, close.LengthChronons);
            }
    }
}
