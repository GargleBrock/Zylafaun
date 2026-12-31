using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;

using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C156 ninth amendment (2026-11-27), his "yes, lengthen it and stage the suspension if
/// that's consistent with practice": the chant's note before its last, at a close inside the
/// piece, held a semibreve where the cadence's suspension is then staged in Palestrina's form,
/// and the planner staging it there.
/// </summary>
public class ChantCloseLengtheningTests
{
    // One crotchet; a minim is 2, a semibreve 4.
    private const long C = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
    private const int DFinal = 62;

    private static MelodyAsset Melody(long total, params (long Start, long Length, int Pitch)[] notes)
    {
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        foreach (var (start, length, pitch) in notes)
            bar.AddEventDirect(new ZyNote((ulong)(start * C), (ulong)(length * C), pitch,
                velocity: 90, channel: 0, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = (ulong)(start * C),
                MetricChronons = (ulong)(length * C),
            });
        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            ChannelKey = 0,
            ResourceNameId = "test melody",
            TotalChronons = (ulong)(total * C),
        };
    }

    private static ChrononSpan Span(long start, long end) => new((ulong)(start * C), (ulong)((end - start) * C));

    /// <summary>Two phrases in D Dorian. The first ends F E D, the F a minim, the E a minim
    /// beginning the third semibreve, the D on the final: a close inside the piece that
    /// qualifies. The second is the piece's last.</summary>
    private static (MelodyAsset Melody, List<ChrononSpan> Phrases) TwoPhrases(long shift = 0, long anteLength = 2)
    {
        long a = 8 - anteLength;
        var melody = Melody(28 + shift,
            (0 + shift, 4, 62), (4 + shift, a - 4, 65), (a + shift, anteLength, 65), (8 + shift, 2, 64), (10 + shift, 4, 62),
            (16 + shift, 4, 65), (20 + shift, 4, 64), (24 + shift, 4, 62));
        return (melody, new List<ChrononSpan> { Span(0 + shift, 14 + shift), Span(16 + shift, 28 + shift) });
    }

    private static (long Start, long Length, int Pitch)[] NotesOf(MelodyAsset melody) =>
        MultiVoiceComposer.ReadCfEvents(melody).Select(e => (e.StartChronons / C, e.LengthChronons / C, e.Pitch)).ToArray();

    [Fact]
    public void AQualifyingClose_HoldsTheNoteBeforeTheLastASemibreve_AndMovesEveryLaterNote()
    {
        var (melody, phrases) = TwoPhrases();
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault);

        Assert.Equal(new[] { 8 * C }, result.LengthenedAt);
        Assert.Equal(2 * C, result.AddedChronons);
        Assert.Equal(new[]
        {
            (0L, 4L, 62), (4L, 2L, 65), (6L, 2L, 65), (8L, 4L, 64), (12L, 4L, 62),
            (18L, 4L, 65), (22L, 4L, 64), (26L, 4L, 62),
        }, NotesOf(result.Melody));
        Assert.Equal((ulong)(30 * C), result.Melody.TotalChronons);
        Assert.Equal(new[] { Span(0, 16), Span(18, 30) }, result.Phrases);
        var events = MultiVoiceComposer.ReadCfEvents(result.Melody);
        Assert.Equal(SourceRelationKind.LengthenedForCadence, events[3].Provenance.Relation);
        Assert.All(events.Where((_, i) => i != 3), e => Assert.NotEqual(SourceRelationKind.LengthenedForCadence, e.Provenance.Relation));
    }

    [Fact]
    public void TheStepIsIdempotent()
    {
        var (melody, phrases) = TwoPhrases();
        var once = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault);
        var twice = ChantCloseLengthening.Apply(once.Melody, once.Phrases, DFinal, CadencePlannerOptions.PracticeDefault);
        Assert.Empty(twice.LengthenedAt);
        Assert.Same(once.Melody, twice.Melody);
    }

    [Fact]
    public void AnEarlierLengtheningMovesTheLaterCloses_AndEachIsJudgedWhereItThenStands()
    {
        // Four phrases. The first close qualifies and adds a minim. The second close's note
        // before its last began a semibreve as written; moved a minim later it begins the
        // semibreve's second minim, so it is left alone. The third's began on the second
        // minim as written; moved a minim later it begins a semibreve, so it is lengthened.
        var melody = Melody(62,
            (0, 4, 62), (4, 2, 65), (6, 2, 65), (8, 2, 64), (10, 4, 62),
            (16, 4, 62), (20, 2, 65), (22, 2, 65), (24, 2, 64), (26, 4, 62),
            (32, 4, 62), (36, 4, 65), (40, 2, 65), (42, 2, 64), (44, 4, 62),
            (50, 4, 65), (54, 4, 64), (58, 4, 62));
        var phrases = new List<ChrononSpan> { Span(0, 14), Span(16, 30), Span(32, 48), Span(50, 62) };

        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault);

        Assert.Equal(new[] { 8 * C, 44 * C }, result.LengthenedAt);
        Assert.Equal(4 * C, result.AddedChronons);
        Assert.Equal(new[]
        {
            (0L, 4L, 62), (4L, 2L, 65), (6L, 2L, 65), (8L, 4L, 64), (12L, 4L, 62),
            (18L, 4L, 62), (22L, 2L, 65), (24L, 2L, 65), (26L, 2L, 64), (28L, 4L, 62),
            (34L, 4L, 62), (38L, 4L, 65), (42L, 2L, 65), (44L, 4L, 64), (48L, 4L, 62),
            (54L, 4L, 65), (58L, 4L, 64), (62L, 4L, 62),
        }, NotesOf(result.Melody));
        // Every lengthened note begins a semibreve in the melody as it now stands.
        Assert.All(result.LengthenedAt, at => Assert.Equal(0, at % (4 * C)));
    }

    [Fact]
    public void ANoteBeforeTheLastOffTheSemibrevesStart_IsLeftAsItIs()
    {
        // Everything a crotchet later: the E would begin on the semibreve's second crotchet,
        // where Palestrina's dissonance all but never falls (0.1%).
        var (melody, phrases) = TwoPhrases(shift: 1);
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault);
        Assert.Empty(result.LengthenedAt);
        Assert.Same(melody, result.Melody);
    }

    [Fact]
    public void ACrotchetBeforeIt_IsNoPreparation_AndNothingIsLengthened()
    {
        // Palestrina prepares the suspended note for more than a crotchet in 99.8%.
        var (melody, phrases) = TwoPhrases(anteLength: 1);
        Assert.Empty(ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault).LengthenedAt);
    }

    [Fact]
    public void ACloseOffTheFinal_OrWithTheSuspensionsOff_IsLeftAsItIs()
    {
        var (melody, phrases) = TwoPhrases();
        Assert.Empty(ChantCloseLengthening.Apply(melody, phrases, finalisMidi: 64, CadencePlannerOptions.PracticeDefault).LengthenedAt);
        Assert.Empty(ChantCloseLengthening.Apply(melody, phrases, DFinal,
            CadencePlannerOptions.PracticeDefault with { SuspensionsAtFullGrades = false }).LengthenedAt);
    }

    [Fact]
    public void ThePlannerStagesTheSuspension_ThePreparationHeldOverTheWholeMinim()
    {
        var (melody, phrases) = TwoPhrases();
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault);
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody);
        var cantizans = Cantizans(cf, result.Phrases);

        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNoteTied), cantizans.Shapes);
        Assert.Contains(new PlannedShape(3, GivenNoteRhythm.SuspensionAttack), cantizans.Shapes);
        var prep = cantizans.Pins.First(p => p.GivenIndex == 2);
        Assert.Equal(0, prep.AttackOrdinal);
        Assert.Equal(74, prep.Pitch);
    }

    [Fact]
    public void WithoutTheMark_TheSameLengthsStageNoSuspension_AsBefore()
    {
        // The planner's old test (both notes a semibreve or longer) stands wherever the
        // chant's note was not lengthened for the suspension.
        var (melody, phrases) = TwoPhrases();
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault);
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody)
            .Select(e => e with { Provenance = default }).ToList();
        Assert.NotEqual(CadenceDevice.Suspension, Cantizans(cf, result.Phrases).Device);
    }

    [Fact]
    public void TheStyleShipsTheSwitchOn()
        => Assert.True(new CadenceProfile().ChantLengthenedForTheSuspension);

    // ── Ruling C156 tenth amendment: the note before lengthened as well (an experiment) ──

    /// <summary>The first phrase ends F (a crotchet) E (a minim, beginning on the bar's fourth
    /// crotchet) D: the pitches allow the suspension, the E does not begin a bar.</summary>
    private static (MelodyAsset Melody, List<ChrononSpan> Phrases) CrotchetThenMinimOffTheBar() =>
        (Melody(28, (0, 4, 62), (4, 2, 65), (6, 1, 65), (7, 2, 64), (9, 4, 62), (16, 4, 65), (20, 4, 64), (24, 4, 62)),
            new List<ChrononSpan> { Span(0, 13), Span(16, 28) });

    [Fact]
    public void WithTheSecondSwitchOff_ACloseOffTheBarIsLeftAsItIs()
    {
        var (melody, phrases) = CrotchetThenMinimOffTheBar();
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault);
        Assert.Empty(result.LengthenedAt);
        Assert.Empty(result.NoteBeforeLengthenedAt);
        Assert.Same(melody, result.Melody);
    }

    [Fact]
    public void WithTheSecondSwitchOn_ACrotchetBecomesAMinim_AndTheNextNoteBeginsABar()
    {
        var (melody, phrases) = CrotchetThenMinimOffTheBar();
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true);

        Assert.Equal(new[] { 6 * C }, result.NoteBeforeLengthenedAt);
        Assert.Equal(new[] { 8 * C }, result.LengthenedAt);
        Assert.Equal(3 * C, result.AddedChronons);
        Assert.Equal(new[]
        {
            (0L, 4L, 62), (4L, 2L, 65), (6L, 2L, 65), (8L, 4L, 64), (12L, 4L, 62),
            (19L, 4L, 65), (23L, 4L, 64), (27L, 4L, 62),
        }, NotesOf(result.Melody));
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody);
        Assert.Equal(SourceRelationKind.LengthenedBeforeCadence, cf[2].Provenance.Relation);
        Assert.Equal(SourceRelationKind.LengthenedForCadence, cf[3].Provenance.Relation);

        // The planner stages the suspension, its preparation over the whole minim.
        var cantizans = Cantizans(cf, result.Phrases);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNoteTied), cantizans.Shapes);
        Assert.Contains(new PlannedShape(3, GivenNoteRhythm.SuspensionAttack), cantizans.Shapes);
    }

    [Fact]
    public void WithTheSecondSwitchOn_AMinimBecomesASemibreve_AndThePreparationIsItsSecondHalf()
    {
        // F a minim, E a minim beginning on the bar's third crotchet, D.
        var melody = Melody(26, (0, 4, 62), (4, 2, 65), (6, 2, 64), (8, 4, 62), (14, 4, 65), (18, 4, 64), (22, 4, 62));
        var phrases = new List<ChrononSpan> { Span(0, 12), Span(14, 26) };
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true);

        Assert.Equal(new[]
        {
            (0L, 4L, 62), (4L, 4L, 65), (8L, 4L, 64), (12L, 4L, 62),
            (18L, 4L, 65), (22L, 4L, 64), (26L, 4L, 62),
        }, NotesOf(result.Melody));
        Assert.Equal(4 * C, result.AddedChronons);
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody);
        var cantizans = Cantizans(cf, result.Phrases);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Contains(new PlannedShape(1, GivenNoteRhythm.TwoNotesTied), cantizans.Shapes);
        Assert.Equal(1, cantizans.Pins.First(p => p.GivenIndex == 1).AttackOrdinal);
    }

    [Fact]
    public void WithTheSecondSwitchOn_ANoteThatWouldBecomeAnotherLengthIsLeftAsItIs()
    {
        // The F a minim, the E beginning on the bar's second crotchet: three crotchets more
        // would make the F a semibreve and a crotchet, which is neither length.
        var (melody, phrases) = TwoPhrases(shift: 1);
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true);
        Assert.Empty(result.LengthenedAt);
        Assert.Same(melody, result.Melody);
    }

    [Fact]
    public void TheStyleShipsTheSecondSwitchOff()
        => Assert.False(new CadenceProfile().ChantNoteBeforeAlsoLengthenedForTheSuspension);

    // ── Ruling C156 eleventh amendment: two more experiments, each on its own switch ──

    private static readonly CadenceExperiments PhrygianOn = new(SuspensionAtThePhrygianClose: true);
    private static readonly CadenceExperiments OtherDegreesOn = new(SuspensionCadencesOnOtherDegrees: true);
    private const int EFinal = 64;

    /// <summary>E Phrygian: the first phrase ends G (a minim) F (a minim beginning a bar) E,
    /// the chant coming down a semitone onto the final.</summary>
    private static (MelodyAsset Melody, List<ChrononSpan> Phrases) PhrygianClose() =>
        (Melody(28, (0, 4, 64), (4, 2, 67), (6, 2, 67), (8, 2, 65), (10, 4, 64), (16, 4, 67), (20, 4, 65), (24, 4, 64)),
            new List<ChrononSpan> { Span(0, 14), Span(16, 28) });

    /// <summary>D Dorian: the first phrase ends C (a minim) B (a minim beginning a bar) A,
    /// on the fifth degree an octave down; the second phrase ends the piece on D.</summary>
    private static (MelodyAsset Melody, List<ChrononSpan> Phrases) CloseOnTheFifth() =>
        (Melody(28, (0, 4, 62), (4, 2, 60), (6, 2, 60), (8, 2, 59), (10, 4, 57), (16, 4, 65), (20, 4, 64), (24, 4, 62)),
            new List<ChrononSpan> { Span(0, 14), Span(16, 28) });

    [Fact]
    public void ThePhrygianClose_IsLeftAloneAsShipped_AndTakesTheSuspensionWithItsSwitchOn()
    {
        var (melody, phrases) = PhrygianClose();
        Assert.Empty(ChantCloseLengthening.Apply(melody, phrases, EFinal, CadencePlannerOptions.PracticeDefault).LengthenedAt);

        var result = ChantCloseLengthening.Apply(melody, phrases, EFinal, CadencePlannerOptions.PracticeDefault,
            experiments: PhrygianOn);
        Assert.Equal(new[] { 8 * C }, result.LengthenedAt);
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody);

        // As shipped the planner stages no suspension there, even on the lengthened note.
        Assert.NotEqual(CadenceDevice.Suspension, FirstClose(cf, result.Phrases, EFinal).Cantizans.Device);
        // With the switch on: the E an octave above is held over the F and falls a whole
        // tone to D (a seventh to a sixth over the F), then rises back to E.
        var (entry, cantizans) = FirstClose(cf, result.Phrases, EFinal, PhrygianOn);
        Assert.Equal(CadenceGrade.Full, entry.Grade);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Equal(new[] { 76, 74, 76 }, cantizans.Pins.OrderBy(p => p.GivenIndex).Select(p => p.Pitch));
    }

    [Fact]
    public void ACloseOnAnotherDegree_IsLeftAloneAsShipped_AndClosesFullyWithItsSwitchOn()
    {
        var (melody, phrases) = CloseOnTheFifth();
        Assert.Empty(ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault).LengthenedAt);

        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            experiments: OtherDegreesOn);
        Assert.Equal(new[] { 8 * C }, result.LengthenedAt);
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody);

        // As shipped: the Weakened grade and no suspension (ruling C139).
        var shipped = FirstClose(cf, result.Phrases, DFinal);
        Assert.Equal(CadenceGrade.Weakened, shipped.Entry.Grade);
        Assert.NotEqual(CadenceDevice.Suspension, shipped.Cantizans.Device);
        // With the switch on: the A above is held over the B, falls a semitone to G sharp,
        // and rises back to A; the close is graded Full, so it is not evaded.
        var (entry, cantizans) = FirstClose(cf, result.Phrases, DFinal, OtherDegreesOn);
        Assert.Equal(CadenceGrade.Full, entry.Grade);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Equal(new[] { 69, 68, 69 }, cantizans.Pins.OrderBy(p => p.GivenIndex).Select(p => p.Pitch));
    }

    [Fact]
    public void ACloseOnAnotherDegreeWhereNoSuspensionIsStaged_StaysWeakened()
    {
        // The chant as written (its note before the last a minim): no suspension can be
        // staged, so the switch changes nothing there and the close may still be evaded.
        var (melody, phrases) = CloseOnTheFifth();
        var cf = MultiVoiceComposer.ReadCfEvents(melody);
        var (entry, cantizans) = FirstClose(cf, phrases, DFinal, OtherDegreesOn);
        Assert.Equal(CadenceGrade.Weakened, entry.Grade);
        Assert.NotEqual(CadenceDevice.Suspension, cantizans.Device);
    }

    [Fact]
    public void TheStyleShipsTheSuspensionAtThePhrygianCloseOff_AndOnOtherDegreesOn()
    {
        // Ruling C222 (2026-12-31), the fitting of all Palestrina's values together: suspension
        // cadences on other degrees are shipped (they were off); the Phrygian close stays off.
        var shipped = new CadenceProfile();
        Assert.False(shipped.SuspensionAtThePhrygianClose);
        Assert.True(shipped.SuspensionCadencesOnOtherDegrees);
        var switches = shipped.ExperimentSwitches();
        Assert.False(switches.SuspensionAtThePhrygianClose);
        Assert.True(switches.SuspensionCadencesOnOtherDegrees);
    }

    // ── Ruling C156 thirteenth amendment: the chant's two notes before the held note ──

    /// <summary>The first phrase ends F (a crotchet), F (a crotchet), E (a minim beginning on
    /// the bar's third crotchet), D: the pitches allow the suspension; one crotchet more would
    /// make the F before the E a dotted minim, so the tenth amendment's rule leaves it.</summary>
    private static (MelodyAsset Melody, List<ChrononSpan> Phrases) TwoCrotchetsThenMinimOnTheThirdCrotchet() =>
        (Melody(26, (0, 4, 62), (4, 1, 65), (5, 1, 65), (6, 2, 64), (8, 4, 62), (14, 4, 65), (18, 4, 64), (22, 4, 62)),
            new List<ChrononSpan> { Span(0, 12), Span(14, 26) });

    [Fact]
    public void WithTheThirdSwitchOff_TheCloseTheSecondRuleCannotReachIsLeftAsItIs()
    {
        var (melody, phrases) = TwoCrotchetsThenMinimOnTheThirdCrotchet();
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true);
        Assert.Empty(result.LengthenedAt);
        Assert.Same(melody, result.Melody);
    }

    [Fact]
    public void WithTheThirdSwitchOn_TwoCrotchetsBecomeTwoMinims_AndTheHeldNoteBeginsABar()
    {
        var (melody, phrases) = TwoCrotchetsThenMinimOnTheThirdCrotchet();
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true, lengthenTwoNotesBefore: true);

        Assert.Equal(new[] { 4 * C, 6 * C }, result.NoteBeforeLengthenedAt);
        Assert.Equal(new[] { 8 * C }, result.LengthenedAt);
        Assert.Equal(4 * C, result.AddedChronons);
        Assert.Equal(new[]
        {
            (0L, 4L, 62), (4L, 2L, 65), (6L, 2L, 65), (8L, 4L, 64), (12L, 4L, 62),
            (18L, 4L, 65), (22L, 4L, 64), (26L, 4L, 62),
        }, NotesOf(result.Melody));
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody);
        Assert.Equal(SourceRelationKind.LengthenedBeforeCadence, cf[1].Provenance.Relation);
        Assert.Equal(SourceRelationKind.LengthenedBeforeCadence, cf[2].Provenance.Relation);
        Assert.Equal(SourceRelationKind.LengthenedForCadence, cf[3].Provenance.Relation);

        // The planner stages the suspension, its preparation over the whole minim.
        var cantizans = Cantizans(cf, result.Phrases);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNoteTied), cantizans.Shapes);
        Assert.Contains(new PlannedShape(3, GivenNoteRhythm.SuspensionAttack), cantizans.Shapes);
    }

    [Fact]
    public void WithTheThirdSwitchOn_ACrotchetBeforeAHeldNoteThatBeginsABar_BecomesASemibreve_AndTheCrotchetBeforeItAMinim()
    {
        // G a minim, F a crotchet, F a crotchet, E a minim at the start of the third semibreve, D.
        var melody = Melody(28, (0, 4, 62), (4, 2, 67), (6, 1, 65), (7, 1, 65), (8, 2, 64), (10, 4, 62),
            (16, 4, 65), (20, 4, 64), (24, 4, 62));
        var phrases = new List<ChrononSpan> { Span(0, 14), Span(16, 28) };
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true, lengthenTwoNotesBefore: true);

        // Four crotchets are added before the held note either way; the way that adds less
        // to the earlier note is taken, so every lengthened note stands on a minim of the bar.
        Assert.Equal(new[]
        {
            (0L, 4L, 62), (4L, 2L, 67), (6L, 2L, 65), (8L, 4L, 65), (12L, 4L, 64), (16L, 4L, 62),
            (22L, 4L, 65), (26L, 4L, 64), (30L, 4L, 62),
        }, NotesOf(result.Melody));
        Assert.Equal(6 * C, result.AddedChronons);
        var cf = MultiVoiceComposer.ReadCfEvents(result.Melody);
        var cantizans = Cantizans(cf, result.Phrases);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        // The preparation is the second half of the semibreve before the held note.
        Assert.Contains(new PlannedShape(3, GivenNoteRhythm.TwoNotesTied), cantizans.Shapes);
        Assert.Equal(1, cantizans.Pins.First(p => p.GivenIndex == 3).AttackOrdinal);
    }

    [Fact]
    public void WithTheThirdSwitchOn_AMinimBeforeIt_IsKept_AndOnlyTheNoteBeforeThatIsLengthened()
    {
        // F a crotchet, F a minim, E a minim beginning on the bar's fourth crotchet, D: one
        // crotchet more on the minim would make a dotted minim; the crotchet becomes a minim.
        var melody = Melody(27, (0, 4, 62), (4, 1, 65), (5, 2, 65), (7, 2, 64), (9, 4, 62),
            (15, 4, 65), (19, 4, 64), (23, 4, 62));
        var phrases = new List<ChrononSpan> { Span(0, 13), Span(15, 27) };
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true, lengthenTwoNotesBefore: true);
        Assert.Equal(new[]
        {
            (0L, 4L, 62), (4L, 2L, 65), (6L, 2L, 65), (8L, 4L, 64), (12L, 4L, 62),
            (18L, 4L, 65), (22L, 4L, 64), (26L, 4L, 62),
        }, NotesOf(result.Melody));
        Assert.Equal(new[] { 4 * C }, result.NoteBeforeLengthenedAt);
    }

    [Fact]
    public void WithTheThirdSwitchOn_WhereNoEarlierNoteRunsIntoThem_TheCloseIsLeftAsItIs()
    {
        // The phrase is only F (a crotchet), E (a minim on the bar's third crotchet), D.
        var melody = Melody(24, (5, 1, 65), (6, 2, 64), (8, 4, 62), (14, 4, 65), (18, 4, 64), (22, 2, 62));
        var phrases = new List<ChrononSpan> { Span(5, 12), Span(14, 24) };
        var result = ChantCloseLengthening.Apply(melody, phrases, DFinal, CadencePlannerOptions.PracticeDefault,
            lengthenNoteBefore: true, lengthenTwoNotesBefore: true);
        Assert.Empty(result.LengthenedAt);
        Assert.Same(melody, result.Melody);
    }

    [Fact]
    public void TheStyleShipsTheThirdSwitchOff()
    {
        Assert.False(new CadenceProfile().ChantTwoNotesBeforeLengthenedForTheSuspension);
    }

    private static CadenceVoicePlan Cantizans(IReadOnlyList<VoiceEvent> cf, IReadOnlyList<ChrononSpan> phrases)
        => FirstClose(cf, phrases, DFinal).Cantizans;

    private static (CadencePlanEntry Entry, CadenceVoicePlan Cantizans) FirstClose(
        IReadOnlyList<VoiceEvent> cf, IReadOnlyList<ChrononSpan> phrases, int finalis, CadenceExperiments? experiments = null)
    {
        var slots = new[]
        {
            new FreeVoiceSlotSpec("Free voice 1 (above)", Above: true, StackIndex: 2, new Ambitus(66, 80),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
            new FreeVoiceSlotSpec("Free voice 2 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
            new FreeVoiceSlotSpec("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
                SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        };
        var mode = new ModeContext(Finalis: finalis, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);
        var plans = CadencePlanner.Plan(cf, phrases.Select(p => (p.Start, p.End)).ToList(), slots, mode,
            CadencePlannerOptions.PracticeDefault, seed: 12345, experiments: experiments);
        var entry = plans.First(p => p.Phrase == 0);
        return (entry, entry.Voices.First(v => v.Role == CadenceRole.Cantizans));
    }
}
