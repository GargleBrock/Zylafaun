using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D443 fifth amendment (his words 2026-11-06: "perhaps % is not the way to decide its extent.
/// We may need to look at the configuration of notes ..."; and "For our purposes, we're
/// concerned with shape kind. A step away and back on to the recitation note should produce a
/// slight slowing on the note a step away from the recitation and then recover within the
/// first note or two of the repeated recitation"): the arsis read from the shape of the notes.
/// A recitation found by its shape quickens, a note a step away and back slows a little and the
/// recitation recovers, a phrase opening melodically is weaker, a melisma's rises quicken to an
/// eased top and slow as they descend; the notes before every cadence mark keep their lengths.
/// Arsis Extent is gone. Under Solesmes the urgency and the Thesis Ritardando still set the
/// shaping by melodic direction.
/// </summary>
public class ArsisShapeTests : IDisposable
{
    private const ulong T32 = ChrononTime.CHRONONS_PER_32ND_NOTE;
    private const ulong Eighth = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;
    private readonly RhythmRealizationParameters _savedParameters;

    public ArsisShapeTests() => _savedParameters = PseudoMetricRhythmAllocator.Parameters;
    public void Dispose() => PseudoMetricRhythmAllocator.Parameters = _savedParameters;

    private static ulong[] In(ulong unit, params int[] values) => values.Select(v => (ulong)v * unit).ToArray();
    private static int[] As(ulong unit, ulong[] values) => values.Select(v => (int)(v / unit)).ToArray();
    private static ulong[] Quarters32(int count) => In(T32, Enumerable.Repeat(16, count).ToArray());
    private static readonly CadenceApproachSlowing.ArsisStrengths Defaults = CadenceApproachSlowing.ArsisStrengths.Default;

    private static ChantNoteFlags[] CadenceLast(int count)
    {
        var flags = Enumerable.Repeat(ChantNoteFlags.StartOfNeume, count).ToArray();
        flags[^1] |= ChantNoteFlags.CadenceFinal;
        return flags;
    }

    // A recitation on A with a G a step away and back, then a descent to a cadence on D.
    private static readonly int[] Recitation = { 69, 69, 69, 67, 69, 69, 69, 69, 65, 64, 62, 62 };
    // An initium rising from D to A, a recitation on A, then a descent.
    private static readonly int[] InitiumIntoRecitation = { 62, 64, 65, 67, 69, 69, 69, 67, 65, 64, 62, 62 };
    // A rise of three steps D–G, a descent to C, a rise of two steps to E, then down to C.
    private static readonly int[] Melodic = { 62, 64, 65, 67, 65, 64, 62, 60, 62, 64, 62, 60 };

    [Fact]
    public void ARecitation_Quickens_TheNoteAStepAway_SlowsSlightly_AndTheRecitationRecoversInTwoNotes()
    {
        // Shares of the quickening 0, 0.5, 1 (D443 seventh amendment: a recitation that begins its
        // own accelerando starts at drawn speed), then the G 0.5, back 0.75, 1, 1, and the last
        // free note eased to 0.5; at full urgency × (1 − 0.5 × share). The descent and the two
        // notes of the cadence approach run as drawn.
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, Recitation, CadenceLast(12), null, 1.0, Defaults, T32, notesBeforeCadence: 1);
        Assert.Equal(new[] { 16, 12, 8, 12, 10, 8, 8, 12, 16, 16, 16, 16 }, As(T32, d));
    }

    [Fact]
    public void AnInitiumRisingIntoARecitation_IsALittleSlow_AndTheRecitationQuickens()
    {
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, InitiumIntoRecitation, CadenceLast(12), null, 1.0, Defaults, T32, notesBeforeCadence: 1);
        // D443 seventh amendment: the recitation never reaches the full (it eases at its last), so
        // the note before its fastest is lengthened toward the beginning: 20 to 10, twice.
        Assert.Equal(new[] { 20, 20, 20, 20, 14, 10, 12, 16, 16, 16, 16, 16 }, As(T32, d));
    }

    [Fact]
    public void AnOpeningThatRisesAboveTheRecitation_IsMelodic_AndWeaker()
    {
        // The same recitation reached after a note above it: no slow start, half strength.
        int[] pitches = { 62, 71, 65, 67, 69, 69, 69, 67, 65, 64, 62, 62 };
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, pitches, CadenceLast(12), null, 1.0, Defaults, T32, notesBeforeCadence: 1);
        // Recitation shares 0, 0.5, then 0.5 at its last; × (1 − 0.25 × share); its first note
        // lengthened to a third more than its fastest (the ratio at half strength, D443 seventh).
        Assert.Equal(new[] { 16, 16, 16, 16, 19, 14, 14, 16, 16, 16, 16, 16 }, As(T32, d));
    }

    [Fact]
    public void AMelodicOpening_ItsFirstRiseQuickensToAnEasedTop_AndSlowsAsItDescends()
    {
        // Shares 0, ⅓, ⅔, the top (three steps up) eased to 0.5, the descent 0.375, 0.25,
        // 0.125, 0 at its foot; the second rise is not the opening and runs as drawn.
        var full = Quarters32(12);
        CadenceApproachSlowing.Arsis(full, Melodic, CadenceLast(12), null, 1.0, new(1.0, 0.0), T32, notesBeforeCadence: 1);
        // D443 seventh amendment: its first notes lengthened so the first is twice the fastest.
        Assert.Equal(new[] { 22, 17, 11, 12, 13, 14, 15, 16, 16, 16, 16, 16 }, As(T32, full));

        // At the Melodic Opening's start, half: weaker.
        var half = Quarters32(12);
        CadenceApproachSlowing.Arsis(half, Melodic, CadenceLast(12), null, 1.0, Defaults, T32, notesBeforeCadence: 1);
        Assert.Equal(new[] { 18, 16, 13, 14, 15, 15, 16, 16, 16, 16, 16, 16 }, As(T32, half));
    }

    [Fact]
    public void InAMelisma_EveryRiseQuickens_ALongRiseEasesAtItsTop_AShortOneDoesNot()
    {
        var melisma = Enumerable.Repeat(true, 12).ToArray();
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, Melodic, CadenceLast(12), melisma, 1.0, new(0.5, 1.0), T32, notesBeforeCadence: 1);
        // The second rise, two steps up: 0, 0.5, then its top at the full (twice as fast).
        Assert.Equal(new[] { 22, 17, 11, 12, 13, 14, 15, 16, 12, 8, 16, 16 }, As(T32, d));

        var off = Quarters32(12);
        CadenceApproachSlowing.Arsis(off, Melodic, CadenceLast(12), melisma, 1.0, new(0.5, 0.0), T32, notesBeforeCadence: 1);
        Assert.Equal(Quarters32(12), off);
    }

    [Fact]
    public void ARecitation_IsFoundByItsShape()
    {
        Assert.Equal(new[] { (0, 2) }, CadenceApproachSlowing.Recitations(new[] { 69, 69, 69 }));
        Assert.Equal(new[] { (0, 3) }, CadenceApproachSlowing.Recitations(new[] { 69, 69, 67, 69 }));
        Assert.Equal(new[] { (1, 4) }, CadenceApproachSlowing.Recitations(new[] { 67, 69, 70, 69, 69, 62 }));
        // No note twice in a row: an oscillation, not a recitation.
        Assert.Empty(CadenceApproachSlowing.Recitations(new[] { 69, 67, 69, 67, 69 }));
        // A leap away is not a step away and back; a rest ends the stretch.
        Assert.Empty(CadenceApproachSlowing.Recitations(new[] { 69, 69, 65, 69 }));
        Assert.Empty(CadenceApproachSlowing.Recitations(new[] { 69, 69, TimedPitchEntry.RestPitch, 69 }));
        // Two notes a step away in a row end it.
        Assert.Equal(new[] { (0, 2) }, CadenceApproachSlowing.Recitations(new[] { 69, 69, 69, 67, 65, 67, 69 }));
    }

    [Fact]
    public void TheNotesBeforeEveryCadenceMark_KeepTheirLengths()
    {
        // A cadence mark inside the phrase (his "Yes", 2026-11-06) holds the notes before it
        // just as the phrase's last cadence does.
        var flags = CadenceLast(12);
        flags[5] |= ChantNoteFlags.CadenceInternal;
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, Recitation, flags, null, 1.0, Defaults, T32, notesBeforeCadence: 2);
        // Notes 3–5 held by the inner mark, 9–11 by the last; the recitation's last free note
        // (7) eases.
        Assert.Equal(new[] { 16, 12, 8, 16, 16, 16, 8, 12, 16, 16, 16, 16 }, As(T32, d));

        var shortPhrase = Quarters32(6);
        var before = (ulong[])shortPhrase.Clone();
        CadenceApproachSlowing.Arsis(shortPhrase, new[] { 69, 69, 69, 67, 65, 62 }, CadenceLast(6), null, 1.0, Defaults, T32);
        Assert.Equal(before, shortPhrase);
    }

    // ── D443 sixth amendment: the shape on knobs — greater changes, over fewer notes ──

    private static CadenceApproachSlowing.ArsisStrengths WithShape(ArsisShapeSettings shape, double opening = 0.5, double melisma = 0.5)
        => new(opening, melisma) { Shape = shape };

    [Fact]
    public void TheDefaultShape_IsTheFifthAmendments()
    {
        var d = ArsisShapeSettings.Default;
        Assert.Equal(0.5, d.Quickening, 12);
        Assert.Equal((2.0, 0.25, 3, 0.5, 2, 0.5, 0, 0.5, 0, 0.0),
            (d.TopSpeed, d.OpeningHold, d.RecitationOnset, d.NeighbourSlowing, d.NeighbourRecovery,
             d.RecitationEaseOut, d.RiseOnset, d.TopEase, d.DescentReach, d.DescentSlowing));
        Assert.Equal(d, default(CadenceApproachSlowing.ArsisStrengths).Shape);
        Assert.Equal(d, CadenceApproachSlowing.ArsisStrengths.Default.Shape);
    }

    [Fact]
    public void ATopSpeedOfFour_AndAOneNoteOnset_MakeTheRecitationQuickAtOnce()
    {
        // × 0.25 from the first reciting note; the step away gives up half (× 0.625) and the
        // recitation is back in two notes (× 0.4375, then × 0.25); the last free note eased.
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, Recitation, CadenceLast(12), null, 1.0,
            WithShape(new ArsisShapeSettings(TopSpeed: 4.0, RecitationOnset: 1)), T32, notesBeforeCadence: 1);
        Assert.Equal(new[] { 4, 4, 4, 10, 7, 4, 4, 10, 16, 16, 16, 16 }, As(T32, d));
    }

    [Fact]
    public void TheStepAway_CanBeSlowerThanDrawn_AndTheRecitationRecoverInOneNote()
    {
        // Step-away Slowing 150%: the note a step away × 1.25 (slower than drawn), the next
        // reciting note at full speed at once; Ease-out 100%: the last free note as drawn.
        var d = Quarters32(12);
        CadenceApproachSlowing.NotesSlowed = 0;
        CadenceApproachSlowing.Arsis(d, Recitation, CadenceLast(12), null, 1.0,
            WithShape(new ArsisShapeSettings(NeighbourSlowing: 1.5, NeighbourRecovery: 1, RecitationEaseOut: 1.0)),
            T32, notesBeforeCadence: 1);
        Assert.Equal(new[] { 16, 12, 8, 20, 8, 8, 8, 16, 16, 16, 16, 16 }, As(T32, d));
        Assert.Equal(1, CadenceApproachSlowing.NotesSlowed);
    }

    [Fact]
    public void AMelismaticRise_CanQuickenInOneNote_LingerAtItsTop_AndDescendSlowerThanDrawn()
    {
        // Rise Onset 1: full speed from the rise's second note; Top Ease 150%: the top × 1.25;
        // Descent Reach 1 and Descent Slowing 100%: the descent × 1.5 from its first note to its
        // foot. The short second rise reaches full speed at once and keeps it at its top.
        var melisma = Enumerable.Repeat(true, 12).ToArray();
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, Melodic, CadenceLast(12), melisma, 1.0,
            WithShape(new ArsisShapeSettings(RiseOnset: 1, TopEase: 1.5, DescentReach: 1, DescentSlowing: 1.0), melisma: 1.0),
            T32, notesBeforeCadence: 1);
        Assert.Equal(new[] { 16, 8, 8, 20, 24, 24, 24, 24, 8, 8, 16, 16 }, As(T32, d));
    }

    [Fact]
    public void TheShape_IsHeldToItsRanges()
    {
        var wild = new ArsisShapeSettings(TopSpeed: 9.0, OpeningHold: -1.0, RecitationOnset: 0, NeighbourSlowing: 3.0,
            NeighbourRecovery: 40, RecitationEaseOut: double.NaN, RiseOnset: -2, TopEase: 2.0, DescentReach: 9, DescentSlowing: 5.0).Clamped();
        Assert.Equal(new ArsisShapeSettings(4.0, 0.0, 1, 1.5, ArsisShapeSettings.MaxReach, 0.5, 0, 1.5, ArsisShapeSettings.MaxReach, 1.0), wild);
        Assert.Equal(0.75, wild.Quickening, 12);
        Assert.Equal(0.0, new ArsisShapeSettings(TopSpeed: 1.0).Quickening, 12);
    }

    [Fact]
    public void TheBreathCarriesTheShape_ToThePhrase()
    {
        var shape = new ArsisShapeSettings(TopSpeed: 3.0, RecitationOnset: 2, DescentSlowing: 0.4);
        var breath = ArsisThesisControls.Neutral with { ArsisShape = shape };
        Assert.Equal(shape, CadenceApproachSlowing.ArsisStrengthsFromBreath(breath).Shape);
        Assert.Equal(ArsisShapeSettings.Default, CadenceApproachSlowing.ArsisStrengthsFromBreath(ArsisThesisControls.Neutral).Shape);
    }

    [Fact]
    public void NoUrgency_ChangesNothing()
    {
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, Recitation, CadenceLast(12), Enumerable.Repeat(true, 12).ToArray(), 0.0, new(1.0, 1.0), T32, notesBeforeCadence: 1);
        Assert.Equal(Quarters32(12), d);
    }

    [Fact]
    public void ARest_IsNotTouched()
    {
        int[] pitches = (int[])InitiumIntoRecitation.Clone();
        pitches[1] = TimedPitchEntry.RestPitch;
        var d = Quarters32(12);
        CadenceApproachSlowing.Arsis(d, pitches, CadenceLast(12), null, 1.0, Defaults, T32, notesBeforeCadence: 1);
        Assert.Equal(new[] { 20, 16, 20, 20, 14, 10, 12, 16, 16, 16, 16, 16 }, As(T32, d));
    }

    [Fact]
    public void OnTheEighthGrid_AnEighthCannotQuicken_SoTheFirstNotesLengthen_AQuarterHalves()
    {
        var eighths = In(Eighth, Enumerable.Repeat(1, 12).ToArray());
        CadenceApproachSlowing.Arsis(eighths, Recitation, CadenceLast(12), null, 1.0, Defaults, Eighth, notesBeforeCadence: 1);
        // D443 seventh amendment, his example: the first notes lengthen to quarters instead.
        Assert.Equal(new[] { 2, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, As(Eighth, eighths));

        // Quarters: × 0.75 is an eighth and a half, kept a quarter; × 0.625 and × 0.5 an eighth.
        var quarters = In(Eighth, Enumerable.Repeat(2, 12).ToArray());
        CadenceApproachSlowing.Arsis(quarters, Recitation, CadenceLast(12), null, 1.0, Defaults, Eighth, notesBeforeCadence: 1);
        Assert.Equal(new[] { 2, 2, 1, 2, 1, 1, 1, 2, 2, 2, 2, 2 }, As(Eighth, quarters));
    }

    [Fact]
    public void TheUrgencyIsScaledByTheRhythmicWeight_TheStrengthsAreNot()
    {
        var breath = ArsisThesisControls.Neutral.With(ObligationDimension.Rhythmic, new Dial(0.5, 0.0))
            with { ThesisRitardando = 0.8, ArsisUrgency = 0.4, ArsisMelodicOpening = 0.3, ArsisMelisma = 0.9 };
        Assert.Equal(0.4, CadenceApproachSlowing.ThesisFromBreath(breath), 12);
        Assert.Equal(0.2, CadenceApproachSlowing.ArsisFromBreath(breath), 12);
        Assert.Equal(new CadenceApproachSlowing.ArsisStrengths(0.3, 0.9), CadenceApproachSlowing.ArsisStrengthsFromBreath(breath));
        Assert.Equal(0.0, CadenceApproachSlowing.ArsisFromBreath(ArsisThesisControls.Neutral));
        Assert.Equal(new CadenceApproachSlowing.ArsisStrengths(0.5, 0.5), CadenceApproachSlowing.ArsisStrengthsFromBreath(ArsisThesisControls.Neutral));
    }

    [Fact]
    public void ABreathSavedBeforeTheSliders_ReadsItsThesisFromTheRhythmicBias()
    {
        var old = ArsisThesisControls.Neutral.With(ObligationDimension.Rhythmic, new Dial(0.5, -0.6));
        Assert.Null(old.ThesisRitardando);
        Assert.Equal(0.3, CadenceApproachSlowing.ThesisFromBreath(old), 12);
        Assert.Equal(0.0, CadenceApproachSlowing.ArsisFromBreath(old));
    }

    [Fact]
    public void TheUrgencyAndStrengths_SurviveTheRecipe_AndASavedExtentIsIgnored()
    {
        var breath = ArsisThesisControls.Neutral.With(ObligationDimension.Rhythmic, new Dial(0.7, 0.0))
            with { ThesisRitardando = 0.35, ArsisUrgency = 0.65, ArsisMelodicOpening = 0.4, ArsisMelisma = 0.75,
                   ArsisShape = new ArsisShapeSettings(TopSpeed: 3.5, RiseOnset: 2, TopEase: 1.2, DescentSlowing: 0.3) };
        var recipe = ChantGenerationRecipeService.Build(
            new ChantSuiteNode { ArsisThesisDials = breath }, seed: 5, RhythmApproach.PseudoMetric, "System", "Test", null, null);
        var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe));
        Assert.Equal(breath, reloaded!.Suite.ArsisThesisDials);
        Assert.DoesNotContain("Lean", JsonSerializer.Serialize(ArsisThesisControls.Neutral));
        Assert.DoesNotContain("Strength", JsonSerializer.Serialize(ArsisThesisControls.Neutral));

        // A breath saved with the removed Arsis Extent loads; the extent is dropped.
        string saved = JsonSerializer.Serialize(breath).Replace("\"ArsisUrgency\"", "\"ArsisExtent\":0.3,\"ArsisUrgency\"");
        Assert.Contains("ArsisExtent", saved);
        Assert.Equal(breath, JsonSerializer.Deserialize<ArsisThesisControls>(saved));
    }

    [Fact]
    public void UnderSolesmes_TheUrgencyAndThesisSetTheShapingByMelodicDirection()
    {
        var off = SolesmesParameters.Default.WithContourFromBreath(0.0, 0.0);
        Assert.False(off.EnableContourShaping);
        var full = SolesmesParameters.Default.WithContourFromBreath(1.0, 1.0);
        Assert.True(full.EnableContourShaping);
        Assert.Equal(0.6, full.ArsisShortening, 12);
        Assert.Equal(1.5, full.ThesisLengthening, 12);
    }

    [Fact]
    public void TheMelismas_AreTheCauda_TheInternalMelisma_AndTheTerminalMelismaAppendage()
    {
        var melismas = Enum.GetValues<MelodicSegmentKind>().Where(PhraseCadenceApproach.IsMelisma).ToArray();
        Assert.Equal(new[] { MelodicSegmentKind.InternalMelisma, MelodicSegmentKind.Cauda, MelodicSegmentKind.TerminalMelismaAppendage }
            .OrderBy(k => k), melismas.OrderBy(k => k));
    }

    private static ChantSuiteNode Suite(double urgency)
    {
        var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile, NodeSeed = 2026 };
        root.ArsisThesisDials = root.ArsisThesisDials.With(ObligationDimension.Rhythmic, new Dial(1.0, 0.0))
            with { ThesisRitardando = 0.0, ArsisUrgency = urgency, ArsisMelodicOpening = 0.6, ArsisMelisma = 0.7 };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var first = new PhraseNode(PhraseComponentKind.Intonation);
        foreach (var k in new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Body, MelodicSegmentKind.Body, MelodicSegmentKind.Mediatio })
            first.Children.Add(new WordNode(k));
        var second = new PhraseNode(PhraseComponentKind.Intonation);
        foreach (var k in new[] { MelodicSegmentKind.Tenor, MelodicSegmentKind.Body, MelodicSegmentKind.Body, MelodicSegmentKind.Cauda, MelodicSegmentKind.Termination })
            second.Children.Add(new WordNode(k));
        unit.Children.Add(first);
        unit.Children.Add(second);
        root.Children.Add(unit);
        return root;
    }

    private static int[] PitchLine(IEnumerable<ZyNote> notes)
    {
        var line = new List<int>();
        foreach (var n in notes)
            if (line.Count == 0 || line[^1] != n.MidiNoteNum)
                line.Add(n.MidiNoteNum);
        return line.ToArray();
    }

    [Theory]
    [InlineData(RhythmApproach.PseudoMetric)]
    [InlineData(RhythmApproach.Solesmes)]
    [InlineData(RhythmApproach.Semiological)]
    public void TheArsis_ReachesEachPhrase_SlowingAndQuickening_PitchesUnchanged(RhythmApproach approach)
    {
        PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
        {
            PseudoMetric = false, EnableMeteredGradient = true, GradientRealization = 1.0,
        };
        int quickened = 0, slowed = 0;
        for (int seed = 1; seed <= 8; seed++)
        {
            var neutral = ChantMelodyGenerator.GenerateMelodies(Suite(0.0), rng: new Random(seed));
            var arsis = ChantMelodyGenerator.GenerateMelodies(Suite(1.0), rng: new Random(seed));
            Assert.All(arsis[0].PhraseArsis!, a => Assert.Equal(1.0, a));
            Assert.All(arsis[0].PhraseArsisStrengths!, s => Assert.Equal(new CadenceApproachSlowing.ArsisStrengths(0.6, 0.7), s));

            CadenceApproachSlowing.NotesQuickened = 0;
            CadenceApproachSlowing.NotesSlowed = 0;
            var a = ChantMelodyGenerator.ProcessAndEmitAll(neutral, approach, "n");
            Assert.Equal(0, CadenceApproachSlowing.NotesQuickened + CadenceApproachSlowing.NotesSlowed);
            var b = ChantMelodyGenerator.ProcessAndEmitAll(arsis, approach, "a");
            quickened += CadenceApproachSlowing.NotesQuickened;
            slowed += CadenceApproachSlowing.NotesSlowed;

            Assert.Equal(PitchLine(a[0].Events.OfType<ZyNote>()), PitchLine(b[0].Events.OfType<ZyNote>()));
        }
        // This suite's first phrase opens melodically (a long initium) and its second on a
        // recitation, so no note comes before an opening recitation to be slowed; the slow
        // start is tested above.
        Assert.True(quickened > 0, "no note quickened");
        Assert.True(quickened > slowed, "more notes slowed than quickened");
    }
}
