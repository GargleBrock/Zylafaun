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
/// Ruling C156 twelfth amendment (2026-11-28), his "yes, build it on its own switch and
/// measure": the suspension cadence two written voices make at a close of the chant inside the
/// piece, while the chant holds another tone of it. An experiment, off as shipped.
/// </summary>
public class CadenceBetweenWrittenVoicesTests
{
    // One crotchet; a minim is 2, a semibreve 4.
    private const long C = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);
    private const int D3 = 50, E3 = 52, F3 = 53, G3 = 55, A3 = 57, B3 = 59;

    private static readonly ModeContext Dorian =
        new(Finalis: D3, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static readonly CadenceExperiments On = new(SuspensionCadencesBetweenTwoWrittenVoices: true);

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

    /// <summary>Two phrases. The first ends on three notes: <paramref name="before"/> a minim
    /// that ends at the start of the third semibreve, <paramref name="held"/> there for
    /// <paramref name="heldLength"/> crotchets, then <paramref name="last"/>. The second
    /// phrase is the piece's last.</summary>
    private static (MelodyAsset Melody, List<ChrononSpan> Phrases) Chant(int before, int held, int last, long heldLength = 4)
    {
        long end = 8 + heldLength + 4;
        var melody = Melody(end + 2 + 12,
            (0, 4, F3), (4, 2, G3), (6, 2, before), (8, heldLength, held), (8 + heldLength, 4, last),
            (end + 2, 4, F3), (end + 6, 4, E3), (end + 10, 4, D3));
        return (melody, new List<ChrononSpan> { Span(0, end), Span(end + 2, end + 14) });
    }

    private static FreeVoiceSlotSpec[] Slots() => new[]
    {
        new FreeVoiceSlotSpec("Free voice 1 (above)", Above: true, StackIndex: 2, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        new FreeVoiceSlotSpec("Free voice 2 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        new FreeVoiceSlotSpec("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
    };

    private static CadencePlanEntry FirstClose((MelodyAsset Melody, List<ChrononSpan> Phrases) chant, CadenceExperiments? experiments)
    {
        var cf = MultiVoiceComposer.ReadCfEvents(chant.Melody);
        var plans = CadencePlanner.Plan(cf, chant.Phrases.Select(p => (p.Start, p.End)).ToList(), Slots(), Dorian,
            CadencePlannerOptions.PracticeDefault, seed: 12345, experiments: experiments);
        return plans.First(p => p.Phrase == 0);
    }

    [Fact]
    public void TheChantOnTheFifth_IsAdmittedOnThatArrivalToneOnly()
    {
        // F, then A held, then F: an arrival on D, the chant falling from its fifth to its third.
        var admitted = CadenceBetweenWrittenVoices.Admitted(F3, A3, F3, Dorian).ToList();
        Assert.Equal(new[] { (2, CadenceBetweenWrittenVoices.ChantTone.Fifth, true) }, admitted);
    }

    [Fact]
    public void WhereTheChantsLastNoteIsTheFifthOfTheArrival_NothingIsAdmitted()
    {
        // F, then A held, then A again; and F, then G held, then A: the arrival tone D would
        // stand a fourth above the chant's A in the voice the search writes first.
        Assert.Empty(CadenceBetweenWrittenVoices.Admitted(F3, A3, A3, Dorian));
        Assert.DoesNotContain(CadenceBetweenWrittenVoices.Admitted(F3, G3, A3, Dorian), c => c.ArrivalPc == 2);
    }

    [Fact]
    public void TheChantOnTheFourth_SteppingDownToTheThird_IsAdmitted()
    {
        // F, then G held, then F: an arrival on D, the chant going from its fourth to its third.
        var admitted = CadenceBetweenWrittenVoices.Admitted(F3, G3, F3, Dorian).ToList();
        Assert.Equal(new[] { (2, CadenceBetweenWrittenVoices.ChantTone.Fourth, true) }, admitted);
    }

    [Fact]
    public void TheChantOnTheSteppingVoicesTone_RisingToTheThird_IsAdmitted()
    {
        // G, then E held, then F: an arrival on D, the chant on the stepping voice's E, then the third.
        var admitted = CadenceBetweenWrittenVoices.Admitted(G3, E3, F3, Dorian).ToList();
        Assert.Equal(new[] { (2, CadenceBetweenWrittenVoices.ChantTone.SteppingTone, true) }, admitted);
    }

    [Fact]
    public void TheChantSteppingDownOntoItsLastNote_IsTheOlderCadence_NotThisOne()
    {
        // G, then E held, then D: the chant itself steps down onto D.
        Assert.DoesNotContain(CadenceBetweenWrittenVoices.Admitted(G3, E3, D3, Dorian), c => c.ArrivalPc == 2);
    }

    [Fact]
    public void TheFifthAboveAnArrivalToneWithASemitoneAboveIt_IsNotAdmitted()
    {
        // An arrival on E has F a semitone above it; B, its fifth, stands a tritone from F.
        Assert.DoesNotContain(CadenceBetweenWrittenVoices.Admitted(G3, B3, B3, Dorian), c => c.ArrivalPc == 4);
    }

    [Fact]
    public void AToneWithNoPerfectFifthInTheMode_IsNoArrivalTone()
    {
        // G, then E held, then D: by its intervals an arrival on B (E its fourth, D its third),
        // but B has no perfect fifth above it in the white-key modes.
        Assert.DoesNotContain(CadenceBetweenWrittenVoices.Admitted(G3, E3, D3, Dorian), c => c.ArrivalPc == 11);
    }

    [Fact]
    public void WithTheSwitchOff_ThePlanIsTheOlderOne()
    {
        var entry = FirstClose(Chant(F3, A3, A3), experiments: null);
        Assert.False(entry.BetweenWrittenVoices);
        Assert.DoesNotContain(entry.Voices, v => v.Device == CadenceDevice.Suspension);
    }

    [Fact]
    public void TheChantOnTheFifth_TheTwoVoicesAboveMakeTheCadence_AndTheVoiceBelowComesFromTheFifth()
    {
        // F, then A held, then F: an arrival on D, the chant falling from its fifth to its third.
        var entry = FirstClose(Chant(F3, A3, F3), On);
        Assert.True(entry.BetweenWrittenVoices);
        Assert.Equal(CadenceGrade.Full, entry.Grade);
        Assert.Equal(62, entry.ClosingTone);
        Assert.Equal(3, entry.Voices.Count);

        // The top written voice: D prepared over the chant's whole minim and tied over, C sharp
        // on the weak minim of the chant's held note, D at the arrival.
        var leading = entry.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(0, leading.Slot);
        Assert.Equal(CadenceDevice.Suspension, leading.Device);
        Assert.Equal(new[]
        {
            new PlannedShape(2, GivenNoteRhythm.SingleNoteTied),
            new PlannedShape(3, GivenNoteRhythm.SuspensionAttack),
            new PlannedShape(4, GivenNoteRhythm.SingleNote),
        }, leading.Shapes);
        Assert.Equal(new[] { (2, 0, 74), (3, 0, 73), (4, 0, 74) }, leading.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
        Assert.True(leading.Pins[^1].ClosingTone);

        // The second written voice: E through the chant's held note, then D.
        var stepping = entry.Voices.Single(v => v.Role == CadenceRole.StepClose);
        Assert.Equal(1, stepping.Slot);
        Assert.Equal(new[] { (3, 0, 64), (4, 0, 62) }, stepping.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
        Assert.Contains(new PlannedShape(3, GivenNoteRhythm.SingleNote), stepping.Shapes);

        // The written voice below the chant: A held under the chant's A, then up a fourth to D.
        var lowest = entry.Voices.Single(v => v.Role == CadenceRole.Basizans);
        Assert.Equal(2, lowest.Slot);
        Assert.Equal(new[] { (3, 0, 45), (4, 0, 50) }, lowest.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
        Assert.Contains(new PlannedShape(3, GivenNoteRhythm.SingleNote), lowest.Shapes);
    }

    [Fact]
    public void WhereTheChantEndsOnTheFifthOfTheArrival_NothingIsPlanned()
    {
        // F, then A held, then A again.
        var entry = FirstClose(Chant(F3, A3, A3), On);
        Assert.False(entry.BetweenWrittenVoices);
    }

    [Fact]
    public void WithNoVoiceBelowTheChant_TheTwoVoicesAboveStillMakeTheCadenceOverTheFifth()
    {
        var chant = Chant(F3, A3, F3);
        var cf = MultiVoiceComposer.ReadCfEvents(chant.Melody);
        var plans = CadencePlanner.Plan(cf, chant.Phrases.Select(p => (p.Start, p.End)).ToList(), Slots().Take(2).ToArray(), Dorian,
            CadencePlannerOptions.PracticeDefault, seed: 12345, experiments: On);
        var entry = plans.First(p => p.Phrase == 0);
        Assert.True(entry.BetweenWrittenVoices);
        Assert.Equal(2, entry.Voices.Count);
    }

    [Fact]
    public void TheChantOnTheFourth_TheVoiceBelowStepsDown_AndTheTopVoiceCarriesTheLeadingNote()
    {
        var entry = FirstClose(Chant(F3, G3, F3), On);
        Assert.True(entry.BetweenWrittenVoices);
        Assert.Equal(50, entry.ClosingTone);
        Assert.Equal(2, entry.Voices.Count);
        var stepping = entry.Voices.Single(v => v.Role == CadenceRole.StepClose);
        Assert.Equal(2, stepping.Slot);
        Assert.Equal(new[] { (3, 0, 52), (4, 0, 50) }, stepping.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
        var leading = entry.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(0, leading.Slot);
        Assert.Equal(new[] { (2, 0, 74), (3, 0, 73), (4, 0, 74) }, leading.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
    }

    [Fact]
    public void TheChantOnTheFourth_IsDrawnAtTheLeadingNoteTritoneShare()
    {
        // The leading note C sharp stands a tritone from the chant's G: at a share of 0 the
        // cadence is not planned.
        var entry = FirstClose(Chant(F3, G3, F3), On with { LeadingNoteTritoneShare = 0 });
        Assert.False(entry.BetweenWrittenVoices);
    }

    [Fact]
    public void TheChantOnTheSteppingVoicesTone_AVoiceAboveSingsItAnOctaveHigherAndStepsDown()
    {
        var entry = FirstClose(Chant(G3, E3, F3), On);
        Assert.True(entry.BetweenWrittenVoices);
        var stepping = entry.Voices.Single(v => v.Role == CadenceRole.StepClose);
        Assert.Equal(1, stepping.Slot);
        Assert.Equal(new[] { (3, 0, 64), (4, 0, 62) }, stepping.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
        var leading = entry.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(new[] { (2, 0, 74), (3, 0, 73), (4, 0, 74) }, leading.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
        // The written voice below comes from the fifth, A, under the chant's E.
        var lowest = entry.Voices.Single(v => v.Role == CadenceRole.Basizans);
        Assert.Equal(new[] { (3, 0, 45), (4, 0, 50) }, lowest.Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch)));
    }

    [Fact]
    public void WhereTheChantsHeldNoteIsNotASemibreve_NothingIsPlanned()
    {
        var entry = FirstClose(Chant(F3, A3, F3, heldLength: 2), On);
        Assert.False(entry.BetweenWrittenVoices);
    }

    [Fact]
    public void AtAShareOfNothing_NothingIsPlanned()
    {
        var entry = FirstClose(Chant(F3, A3, F3), On with { BetweenTwoWrittenVoicesShare = 0 });
        Assert.False(entry.BetweenWrittenVoices);
    }

    [Fact]
    public void ADegreeTheStyleGivesNoShare_IsNotTaken()
    {
        // Only the fifth degree has a share; the arrival on D is the final.
        var shares = new (int Steps, double Share)[] { (0, 0.0), (4, 1.0) };
        var entry = FirstClose(Chant(F3, A3, F3), On with { DegreeShares = shares });
        Assert.False(entry.BetweenWrittenVoices);
    }

    [Fact]
    public void TheLeadingNoteTritonePass_LeavesSuchACloseAsItIs()
    {
        var chant = Chant(G3, E3, F3);
        var cf = MultiVoiceComposer.ReadCfEvents(chant.Melody);
        var plans = CadencePlanner.Plan(cf, chant.Phrases.Select(p => (p.Start, p.End)).ToList(), Slots(), Dorian,
            CadencePlannerOptions.PracticeDefault, seed: 12345, experiments: On);
        var after = CadencePlanner.PlanLeadingNoteTritones(plans, cf, Slots(), Dorian, share: 1.0, seed: 12345,
            cantusSounds: true, phraseCount: 2);
        Assert.Equal(plans.First(p => p.Phrase == 0), after.First(p => p.Phrase == 0));
    }

    [Fact]
    public void TheChantsHeldNoteIsLengthenedAtSuchAClose_OnlyWithTheSwitchOn()
    {
        // F a minim, A a minim at the start of the third semibreve, A: the chant does not step
        // down onto its last note, so the older rule leaves it alone.
        var chant = Chant(F3, A3, F3, heldLength: 2);
        var off = ChantCloseLengthening.Apply(chant.Melody, chant.Phrases, D3, CadencePlannerOptions.PracticeDefault,
            experiments: new CadenceExperiments(), mode: Dorian);
        Assert.Empty(off.LengthenedAt);

        var on = ChantCloseLengthening.Apply(chant.Melody, chant.Phrases, D3, CadencePlannerOptions.PracticeDefault,
            experiments: On, mode: Dorian);
        Assert.Equal(new[] { 8 * C }, on.LengthenedAt);
        Assert.Equal(2 * C, on.AddedChronons);
        var cf = MultiVoiceComposer.ReadCfEvents(on.Melody);
        Assert.Equal(4 * C, cf[3].LengthChronons);
        Assert.Equal(SourceRelationKind.LengthenedForCadence, cf[3].Provenance.Relation);

        // And the planner then makes the cadence there.
        var plans = CadencePlanner.Plan(cf, on.Phrases.Select(p => (p.Start, p.End)).ToList(), Slots(), Dorian,
            CadencePlannerOptions.PracticeDefault, seed: 12345, experiments: On);
        Assert.True(plans.First(p => p.Phrase == 0).BetweenWrittenVoices);
    }

    [Fact]
    public void TheDrawIsTheSameForTheLengtheningAndThePlanner()
    {
        for (int i = 0; i < 50; i++)
        {
            bool first = CadenceBetweenWrittenVoices.Drawn(i, F3, A3, A3, 0.5);
            Assert.Equal(first, CadenceBetweenWrittenVoices.Drawn(i, F3, A3, A3, 0.5));
        }
        int drawn = Enumerable.Range(0, 400).Count(i => CadenceBetweenWrittenVoices.Drawn(i, F3, A3, A3, 0.5));
        Assert.InRange(drawn, 150, 250);
        Assert.True(CadenceBetweenWrittenVoices.Drawn(7, F3, A3, A3, 1.0));
        Assert.False(CadenceBetweenWrittenVoices.Drawn(7, F3, A3, A3, 0.0));
    }

    [Fact]
    public void TheStyleShipsTheExperimentOff_AtAShareOfOne()
    {
        var shipped = new CadenceProfile();
        Assert.False(shipped.SuspensionCadencesBetweenTwoWrittenVoices);
        Assert.Equal(1.0, shipped.BetweenTwoWrittenVoicesShare);
        var switches = shipped.ExperimentSwitches();
        Assert.False(switches.SuspensionCadencesBetweenTwoWrittenVoices);
        Assert.Equal(shipped.LeadingNoteTritoneShare, switches.LeadingNoteTritoneShare);
        Assert.Equal(7, switches.DegreeShares!.Count);
    }
}
