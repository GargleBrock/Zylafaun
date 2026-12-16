using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C181 (2026-12-11, an experiment on a switch, 0 as shipped): the bar of a cadence's
/// sharpened note planned as two minims, the first the note a semitone above or the whole tone
/// below. The pass alone, on a frame of eight whole bars in G Mixolydian, the close's sharpened
/// note F sharp in bar 6 and its arrival G in bar 7; what the search makes of the approaches,
/// and the refusal of the natural form near a sharpened note, are measured, not tested.
/// </summary>
public class SharpenedNoteApproachTests
{
    private const long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const int FSharp = 66, G = 67, E = 64;

    private static readonly ModeContext GMixolydian =
        new(Finalis: 67, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static List<VoiceEvent> Frame(long barLength = Bar)
        => Enumerable.Range(0, 8).Select(g => new VoiceEvent(g * barLength, barLength, 55)).ToList();

    private static FreeVoiceSlotSpec Voice(int lo, int hi, bool florid = true) =>
        new FreeVoiceSlotSpec("Free voice", Above: true, StackIndex: 1, new Ambitus(lo, hi)) with
        {
            Species = florid ? SpeciesLevel.Florid : SpeciesLevel.OneToOne,
            FloridShapeChooser = florid ? new StyleFloridShapeChooser((string?)null) : null,
        };

    private static FreeVoiceSlotSpec[] Voices(int topHighest = 79, bool florid = true) =>
        new[] { Voice(60, topHighest, florid), Voice(43, 60) };

    /// <summary>A close as the cadence planner lays it with no suspension: the rising voice
    /// (slot 0) given F sharp as its last note of bar 6 and G at bar 7, the lowest voice (slot 1)
    /// D to G.</summary>
    private static CadencePlanEntry[] Close(CadenceDevice device = CadenceDevice.None,
        IReadOnlyList<PlannedShape>? risingShapes = null, int sharpOrdinal = -1, CadenceVoicePlan? also = null)
    {
        var voices = new List<CadenceVoicePlan>
        {
            new(0, CadenceRole.Cantizans, device,
                risingShapes ?? new[] { new PlannedShape(7, GivenNoteRhythm.SingleNote) },
                new[] { new PlannedPitch(6, sharpOrdinal, FSharp), new PlannedPitch(7, 0, G, ClosingTone: true) }),
            new(1, CadenceRole.Basizans, CadenceDevice.None, new[] { new PlannedShape(7, GivenNoteRhythm.SingleNote) },
                new[] { new PlannedPitch(6, -1, 50), new PlannedPitch(7, 0, 43, ClosingTone: true) }),
        };
        var entries = new List<CadencePlanEntry> { new(0, CadenceGrade.Weakened, 55, voices) };
        if (also is not null) entries.Add(new CadencePlanEntry(0, CadenceGrade.Weakened, 55, new[] { also }, LineEnding: true));
        return entries.ToArray();
    }

    private static (IReadOnlyList<CadencePlanEntry> Plans, SharpenedNoteApproachPlanner.Tally Tally) Plan(
        IReadOnlyList<CadencePlanEntry> plans, double share = 1, double belowFirst = 0,
        FreeVoiceSlotSpec[]? voices = null, long barLength = Bar, long seed = 7, double fillsTheBar = 0)
        => SharpenedNoteApproachPlanner.Plan(plans, Frame(barLength), voices ?? Voices(), GMixolydian,
            new SharpenedNoteApproachPlanner.Options(share, belowFirst, fillsTheBar), seed);

    private static CadenceVoicePlan Rising(IReadOnlyList<CadencePlanEntry> plans) => plans[0].Voices[0];

    [Fact]
    public void WhileTheShareIsZero_ThePlansStandAsTheyWere()
    {
        var plans = Close();
        var result = Plan(plans, share: 0);
        Assert.Same(plans, result.Plans);
        Assert.Equal(0, result.Tally.Planned);
    }

    [Fact]
    public void TheBarBecomesTwoMinims_TheNoteAboveFirst_TheToneBelowAfterIt()
    {
        var plans = Close();
        var result = Plan(plans, belowFirst: 0);
        var rising = Rising(result.Plans);
        Assert.Contains(rising.Shapes, s => s.GivenIndex == 6 && s.Shape == GivenNoteRhythm.TwoNotes);
        var approach = Assert.Single(rising.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 0);
        Assert.Equal(G, approach.Pitch);
        Assert.True(approach.StepApproach);
        Assert.Equal(new[] { E }, approach.Fallbacks);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 1 && p.Pitch == FSharp);
        Assert.DoesNotContain(rising.Pins, p => p.AttackOrdinal == -1);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 7 && p.ClosingTone && p.Pitch == G);
        Assert.Equal(1, result.Tally.Planned);
        Assert.Equal(0, result.Tally.FromBelowFirst);
        // The lowest voice's D, its last note of bar 6, becomes the bar's second minim; its
        // first minim is free to stand under the approach.
        var lowest = result.Plans[0].Voices[1];
        Assert.Contains(lowest.Shapes, s => s.GivenIndex == 6 && s.Shape == GivenNoteRhythm.TwoNotes);
        Assert.Contains(lowest.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 1 && p.Pitch == 50);
        Assert.Contains(lowest.Pins, p => p.GivenIndex == 7 && p.ClosingTone && p.Pitch == 43);
        Assert.Equal(1, result.Tally.OtherVoicesSplit);
        Assert.Equal(plans[0].Voices[1].Shapes[0], lowest.Shapes[0]);
    }

    [Fact]
    public void AnotherVoiceWhoseBarIsPlannedAlready_IsLeftAsItWas()
    {
        var plans = Close();
        var held = plans[0] with
        {
            Voices = new[]
            {
                plans[0].Voices[0],
                plans[0].Voices[1] with { Shapes = new[] { new PlannedShape(6, GivenNoteRhythm.SingleNote), new PlannedShape(7, GivenNoteRhythm.SingleNote) } },
            },
        };
        var result = Plan(new[] { held });
        Assert.Same(held.Voices[1], result.Plans[0].Voices[1]);
        Assert.Equal(0, result.Tally.OtherVoicesSplit);
        Assert.Equal(1, result.Tally.Planned);
    }

    [Fact]
    public void AtTheToneBelowShare_TheToneBelowIsTriedFirst()
    {
        var result = Plan(Close(), belowFirst: 1);
        var approach = Assert.Single(Rising(result.Plans).Pins, p => p.StepApproach);
        Assert.Equal(E, approach.Pitch);
        Assert.Equal(new[] { G }, approach.Fallbacks);
        Assert.Equal(1, result.Tally.FromBelowFirst);
    }

    [Fact]
    public void ASharpenedNoteTurnedAside_IsComeToFromAboveFirst_WhateverTheShare()
    {
        // The evaded close: the voice arrives on E, two degrees below G.
        var plans = Close();
        var evaded = plans[0] with
        {
            Voices = new[]
            {
                plans[0].Voices[0] with
                {
                    Pins = new[] { new PlannedPitch(6, -1, FSharp), new PlannedPitch(7, 0, E, ClosingTone: true) },
                },
                plans[0].Voices[1],
            },
        };
        var result = Plan(new[] { evaded }, belowFirst: 1);
        var approach = Assert.Single(Rising(result.Plans).Pins, p => p.StepApproach);
        Assert.Equal(G, approach.Pitch);
        Assert.Equal(new[] { E }, approach.Fallbacks);
        Assert.Equal(0, result.Tally.FromBelowFirst);
    }

    [Fact]
    public void ACloseWithASuspension_IsLeftAsItWas()
    {
        var plans = Close(CadenceDevice.Suspension);
        var result = Plan(plans);
        Assert.Same(plans, result.Plans);
        Assert.Equal(1, result.Tally.SharpenedNotes);
        Assert.Equal(1, result.Tally.WithASuspension);
    }

    [Fact]
    public void ABarAlreadyOfTwoMinims_TakesOnlyTheApproach()
    {
        var shapes = new[] { new PlannedShape(6, GivenNoteRhythm.TwoNotes), new PlannedShape(7, GivenNoteRhythm.TwoNotes) };
        var result = Plan(Close(risingShapes: shapes, sharpOrdinal: 1));
        var rising = Rising(result.Plans);
        Assert.Equal(2, rising.Shapes.Count);
        Assert.Single(rising.Shapes, s => s.GivenIndex == 6);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 0 && p.StepApproach && p.Pitch == G);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 1 && p.Pitch == FSharp);
    }

    [Fact]
    public void ABarAnotherPlanHolds_IsLeftAsItWas()
    {
        var other = new CadenceVoicePlan(0, CadenceRole.StepClose, CadenceDevice.None,
            new[] { new PlannedShape(6, GivenNoteRhythm.SingleNote) }, Array.Empty<PlannedPitch>());
        var plans = Close(also: other);
        var result = Plan(plans);
        Assert.Same(plans, result.Plans);
        Assert.Equal(1, result.Tally.BarHeldByAnotherPlan);
    }

    [Fact]
    public void WhereTheNoteAboveLiesOutsideTheRange_OnlyTheToneBelowIsPlanned()
    {
        var result = Plan(Close(), voices: Voices(topHighest: 66));
        var approach = Assert.Single(Rising(result.Plans).Pins, p => p.StepApproach);
        Assert.Equal(E, approach.Pitch);
        Assert.Empty(approach.Fallbacks!);
        Assert.Equal(1, result.Tally.OneApproachOnly);
    }

    [Fact]
    public void AVoiceNotFlorid_OrABarShorterThanASemibreve_IsLeftAsItWas()
    {
        var plans = Close();
        Assert.Same(plans, Plan(plans, voices: Voices(florid: false)).Plans);
        var shortBars = Plan(plans, barLength: Bar / 2);
        Assert.Same(plans, shortBars.Plans);
        Assert.Equal(1, shortBars.Tally.BarTooShort);
    }

    [Fact]
    public void ANoteTheModeHolds_IsNoSharpenedNote()
    {
        // The same close a step lower: E to F in G Mixolydian, both the mode's own.
        var plans = new[]
        {
            new CadencePlanEntry(0, CadenceGrade.Weakened, 53, new[]
            {
                new CadenceVoicePlan(0, CadenceRole.Cantizans, CadenceDevice.None, Array.Empty<PlannedShape>(),
                    new[] { new PlannedPitch(6, -1, 64), new PlannedPitch(7, 0, 65, ClosingTone: true) }),
            }),
        };
        var result = Plan(plans);
        Assert.Same(plans, result.Plans);
        Assert.Equal(0, result.Tally.SharpenedNotes);
    }

    [Fact]
    public void AtAShare_TheDrawDependsOnTheSeedAndIsTheSameForTheSameSeed()
    {
        int planned = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            var a = Plan(Close(), share: 0.5, seed: seed);
            var b = Plan(Close(), share: 0.5, seed: seed);
            Assert.Equal(a.Tally, b.Tally);
            planned += a.Tally.Planned;
        }
        Assert.InRange(planned, 60, 140);
    }

    // ── Ruling C181 first amendment (2026-12-11, night): the sharpened note the whole bar ──

    [Fact]
    public void AtTheFillsTheBarShare_TheSharpenedNoteIsTheWholeBar_AndTheApproachTheLastNoteOfTheBarBefore()
    {
        var plans = Close();
        var result = Plan(plans, belowFirst: 1, fillsTheBar: 1);
        var rising = Rising(result.Plans);
        Assert.Contains(rising.Shapes, s => s.GivenIndex == 6 && s.Shape == GivenNoteRhythm.SingleNote);
        Assert.DoesNotContain(rising.Shapes, s => s.Shape == GivenNoteRhythm.TwoNotes);
        var approach = Assert.Single(rising.Pins, p => p.StepApproach);
        Assert.Equal((5, -1, E), (approach.GivenIndex, approach.AttackOrdinal, approach.Pitch));
        Assert.Equal(new[] { G }, approach.Fallbacks);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 0 && p.Pitch == FSharp);
        Assert.Single(rising.Pins, p => p.GivenIndex == 6);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 7 && p.ClosingTone && p.Pitch == G);
        Assert.Equal(1, result.Tally.Planned);
        Assert.Equal(1, result.Tally.FillingTheBar);
        // The lowest voice's D is held the whole bar under it.
        var lowest = result.Plans[0].Voices[1];
        Assert.Contains(lowest.Shapes, s => s.GivenIndex == 6 && s.Shape == GivenNoteRhythm.SingleNote);
        Assert.Contains(lowest.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 0 && p.Pitch == 50);
        Assert.Equal(1, result.Tally.OtherVoicesHeld);
        Assert.Equal(0, result.Tally.OtherVoicesSplit);
    }

    [Fact]
    public void WhereAPlanHoldsTheBarBefore_TheBarIsTwoMinimsAsUnderC181()
    {
        var other = new CadenceVoicePlan(0, CadenceRole.StepClose, CadenceDevice.None,
            new[] { new PlannedShape(5, GivenNoteRhythm.SingleNote) }, Array.Empty<PlannedPitch>());
        var result = Plan(Close(also: other), fillsTheBar: 1);
        var rising = Rising(result.Plans);
        Assert.Contains(rising.Shapes, s => s.GivenIndex == 6 && s.Shape == GivenNoteRhythm.TwoNotes);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 0 && p.StepApproach);
        Assert.Equal(0, result.Tally.FillingTheBar);
        Assert.Equal(1, result.Tally.BarBeforeNotFree);
        Assert.Equal(1, result.Tally.OtherVoicesSplit);
    }

    [Fact]
    public void ABarAlreadyOfTwoMinims_StaysTwoMinims_WhateverTheFillsTheBarShare()
    {
        var shapes = new[] { new PlannedShape(6, GivenNoteRhythm.TwoNotes), new PlannedShape(7, GivenNoteRhythm.TwoNotes) };
        var result = Plan(Close(risingShapes: shapes, sharpOrdinal: 1), fillsTheBar: 1);
        var rising = Rising(result.Plans);
        Assert.Single(rising.Shapes, s => s.GivenIndex == 6 && s.Shape == GivenNoteRhythm.TwoNotes);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 6 && p.AttackOrdinal == 1 && p.Pitch == FSharp);
        Assert.Equal(0, result.Tally.FillingTheBar);
    }

    [Fact]
    public void WhileTheFillsTheBarShareIsZero_ThePlansAreThoseOfC181()
    {
        for (long seed = 1; seed <= 50; seed++)
        {
            var a = Plan(Close(), share: 0.7, belowFirst: 0.5, seed: seed);
            var b = Plan(Close(), share: 0.7, belowFirst: 0.5, seed: seed, fillsTheBar: 0);
            Assert.Equal(a.Tally, b.Tally);
            Assert.Equal(
                Rising(a.Plans).Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch, p.StepApproach)),
                Rising(b.Plans).Pins.Select(p => (p.GivenIndex, p.AttackOrdinal, p.Pitch, p.StepApproach)));
            Assert.Equal(0, a.Tally.FillingTheBar);
        }
    }

    [Fact]
    public void TheSwitchesAreOffAsShipped_InEveryMode()
    {
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            var shipped = ByLengthPitchTogetherWritingSettings.ShippedFor(mode);
            Assert.Equal(0, shipped.SharpenedNoteFillsTheBarShare);
            Assert.Equal(0, shipped.SharpenedNoteApproachedByStepShare);
            Assert.Equal(0, shipped.NaturalFormBeforeASharpenedNoteWithheldShare);
        }
    }
}
