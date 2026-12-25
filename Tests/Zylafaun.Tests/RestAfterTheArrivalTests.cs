using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C180 seventh amendment (2026-12-10, an experiment on a switch, 0 as shipped): a voice
/// of a full cadence sings the arrival's note, rests a minim and begins again at the middle of
/// the next bar. The planner alone, on a frame of twelve whole bars in two phrases (four bars
/// and eight); what the search makes of the rests is measured, not tested.
/// </summary>
public class RestAfterTheArrivalTests
{
    private const long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static List<VoiceEvent> Frame(int bars = 12)
        => Enumerable.Range(0, bars).Select(g => new VoiceEvent(g * Bar, Bar, 62)).ToList();

    private static readonly (ulong Start, ulong End)[] TwoPhrases =
    {
        (0UL, (ulong)(4 * Bar)), ((ulong)(4 * Bar), (ulong)(12 * Bar)),
    };

    /// <summary>The first phrase's cadence as the cadence planner lays it for florid voices:
    /// the top voice (slot 0) and the lowest (slot 3) each given the arrival's tone as the
    /// one note of the phrase's last bar (index 3).</summary>
    private static CadencePlanEntry[] Cadence(CadenceGrade grade = CadenceGrade.Full, int phrase = 0,
        GivenNoteRhythm? arrivalRhythm = GivenNoteRhythm.SingleNote)
    {
        int penult = phrase * 4 + 2, last = phrase * 4 + 3;
        IReadOnlyList<PlannedShape> shapes = arrivalRhythm is { } rhythm
            ? new[] { new PlannedShape(last, rhythm) } : Array.Empty<PlannedShape>();
        return new[]
        {
            new CadencePlanEntry(phrase, grade, 62, new[]
            {
                new CadenceVoicePlan(0, CadenceRole.Cantizans, CadenceDevice.None, shapes,
                    new[] { new PlannedPitch(penult, 0, 73), new PlannedPitch(last, 0, 74, ClosingTone: true) }),
                new CadenceVoicePlan(3, CadenceRole.Basizans, CadenceDevice.None, shapes,
                    new[] { new PlannedPitch(penult, 0, 57), new PlannedPitch(last, 0, 50, ClosingTone: true) }),
            }),
        };
    }

    /// <summary>The second phrase's point: slot 1 states first in bar 4, slot 2 follows in
    /// bar 6. Neither is a voice of the cadence.</summary>
    private static ImitationPlanEntry[] Point(ImitationEntry? also = null)
    {
        var entries = new List<ImitationEntry>
        {
            new(1, false, Array.Empty<BreathTone>(), 4, Array.Empty<PlannedShape>(), new[] { new PlannedPitch(4, 0, 69) }),
            new(2, false, Array.Empty<BreathTone>(), 6, Array.Empty<PlannedShape>(), new[] { new PlannedPitch(6, 0, 62) }, RestMinims: 2),
        };
        if (also is not null) entries.Add(also);
        return new[] { new ImitationPlanEntry(1, 4, entries) };
    }

    private static EntryAfterCadencePlanner.Result Plan(
        IReadOnlyList<CadencePlanEntry> cadences, IReadOnlyList<ImitationPlanEntry> points,
        double share = 1, long seed = 7, IReadOnlyList<SeamPlanEntry>? seams = null, double leadingEntryShare = 0)
        => EntryAfterCadencePlanner.Plan(Frame(), TwoPhrases, 4, cadences, points, seams, null, null, null,
            leadingEntryShare, seed, restAfterTheArrivalShare: share);

    [Fact]
    public void WhileTheShareIsZero_NothingIsPlanned()
    {
        var result = Plan(Cadence(), Point(), share: 0);
        Assert.Empty(result.Rests);
        Assert.Null(result.ImitationPlans);
        Assert.Equal(0, result.Tally.RestAfterTheArrival);
    }

    [Fact]
    public void EachVoiceOfTheCadence_IsGivenAMinimOfRestAtTheStartOfTheNextBar()
    {
        for (long seed = 1; seed <= 20; seed++)
        {
            var result = Plan(Cadence(), Point(), seed: seed);
            Assert.Equal(new[] { 0, 3 }, result.Rests.Select(r => Assert.Single(r.Voices).Slot).OrderBy(s => s));
            foreach (var rest in result.Rests)
            {
                Assert.True(rest.LineEnding);
                Assert.Equal(0, rest.Phrase);
                var part = Assert.Single(rest.Voices);
                // The bar after the arrival (index 4): a minim of rest, then a note of the
                // search's choosing. No bar is removed and no tone is fixed.
                Assert.Equal(new PlannedShape(4, GivenNoteRhythm.RestThenNote), Assert.Single(part.Shapes));
                Assert.Empty(part.Pins);
                Assert.Null(part.RestGiven);
            }
            Assert.Equal(2, result.Tally.CadenceVoices);
            Assert.Equal(2, result.Tally.RestAfterTheArrival);
            Assert.Equal(0, result.Tally.RestAfterTheArrivalThenAnEntry);
            // The points stand as they were drawn.
            Assert.Null(result.ImitationPlans);
        }
    }

    [Fact]
    public void AVoiceThatRestsWithinTheNextThreeBars_IsLeftAsItIs()
    {
        // The lowest voice is the seam's resting voice: silent through bars 5 and 6.
        var seams = new[]
        {
            new SeamPlanEntry(0, Array.Empty<SeamBridge>(), new[] { 3 }, 5, 7, 0, 0, null),
        };
        var result = Plan(Cadence(), Point(), seams: seams);
        Assert.Equal(0, Assert.Single(Assert.Single(result.Rests).Voices).Slot);
        Assert.Equal(2, result.Tally.CadenceVoices);
        Assert.Equal(1, result.Tally.RestAfterTheArrival);
    }

    [Fact]
    public void WhereTheVoicesOwnEntryBeginsTheNextBarWithAToneAWholeBarLong_TheToneIsStruckAtTheBarsMiddle()
    {
        var entry = new ImitationEntry(0, false, Array.Empty<BreathTone>(), 4,
            new[] { new PlannedShape(4, GivenNoteRhythm.SingleNote), new PlannedShape(5, GivenNoteRhythm.SingleNote) },
            new[] { new PlannedPitch(4, 0, 69), new PlannedPitch(5, 0, 71) });
        var result = Plan(Cadence(), Point(entry));
        // The lowest voice is free in bar 4; the top voice's entry is moved, no rest entry for it.
        Assert.Equal(3, Assert.Single(Assert.Single(result.Rests).Voices).Slot);
        var moved = result.ImitationPlans!.Single().Entries.Single(e => e.Slot == 0);
        Assert.Equal(GivenNoteRhythm.RestThenNote, moved.Shapes.Single(sh => sh.GivenIndex == 4).Shape);
        Assert.Equal(new PlannedPitch(4, 0, 69), moved.Pins.Single(pin => pin.GivenIndex == 4));
        Assert.Equal(new PlannedPitch(5, 0, 71), moved.Pins.Single(pin => pin.GivenIndex == 5));
        // Marked, so that the search holds the voice's arrival note to the rest (C175).
        Assert.True(moved.EntryAtBarMiddle);
        // The other entries are handed back untouched.
        Assert.Equal(6, result.ImitationPlans!.Single().Entries.Single(e => e.Slot == 2).EntryGivenIndex);
        Assert.Equal(2, result.Tally.RestAfterTheArrival);
        Assert.Equal(1, result.Tally.RestAfterTheArrivalThenAnEntry);
    }

    [Fact]
    public void AnEntryThatBeginsWithTwoTonesInTheNextBar_StandsAsItWasDrawn()
    {
        var entry = new ImitationEntry(0, false, Array.Empty<BreathTone>(), 4,
            new[] { new PlannedShape(4, GivenNoteRhythm.TwoNotes) },
            new[] { new PlannedPitch(4, 0, 69), new PlannedPitch(4, 1, 71) });
        var result = Plan(Cadence(), Point(entry));
        Assert.Equal(3, Assert.Single(Assert.Single(result.Rests).Voices).Slot);
        Assert.Null(result.ImitationPlans);
        Assert.Equal(1, result.Tally.RestAfterTheArrival);
    }

    [Fact]
    public void AVoiceWhoseArrivalBarIsNotOneNoteOrTwo_IsNotCounted()
    {
        foreach (GivenNoteRhythm? rhythm in new GivenNoteRhythm?[] { null, GivenNoteRhythm.FourNotes, GivenNoteRhythm.SuspensionAttack })
        {
            var result = Plan(Cadence(arrivalRhythm: rhythm), Point());
            Assert.Empty(result.Rests);
            Assert.Equal(0, result.Tally.CadenceVoices);
        }
    }

    [Fact]
    public void AnArrivalLeftAtTheBarsMiddle_IsCountedLikeAnArrivalOfOneNote()
    {
        // The technique's closes are left at the bar's middle as shipped (two notes, the
        // arrival's tone the first); the search holds the tone the whole bar before a rest.
        var result = Plan(Cadence(arrivalRhythm: GivenNoteRhythm.TwoNotes), Point());
        Assert.Equal(2, result.Rests.Count);
        Assert.Equal(2, result.Tally.CadenceVoices);
        Assert.Equal(2, result.Tally.RestAfterTheArrival);
    }

    [Fact]
    public void OnlyAFullCadenceInsideThePieceIsRead()
    {
        Assert.Empty(Plan(Cadence(CadenceGrade.Weakened), Point()).Rests);
        // The piece's last cadence has no bar after its arrival.
        Assert.Empty(Plan(Cadence(phrase: 1), Point()).Rests);
    }

    [Fact]
    public void TheShareThinsTheDraws()
    {
        int given = 0;
        for (long seed = 1; seed <= 200; seed++)
            given += Plan(Cadence(), Point(), share: 0.5, seed: seed).Tally.RestAfterTheArrival;
        // 400 voices at one half.
        Assert.InRange(given, 160, 240);
    }

    [Fact]
    public void TheLeadingVoicesRestIsPlannedFirst_AndBothStandTogether()
    {
        // The leading voice (slot 1) rests through the arrival's bar; the cadence's two
        // voices are given their minim of rest after it.
        var result = Plan(Cadence(), Point(), leadingEntryShare: 1);
        Assert.Equal(3, result.Rests.Count);
        Assert.NotNull(result.Rests.Single(r => r.Voices[0].Slot == 1).Voices[0].RestGiven);
        Assert.Equal(2, result.Tally.RestAfterTheArrival);
        Assert.Equal(1, result.Tally.Planned);
    }

    [Fact]
    public void TheSameArgumentsGiveTheSamePlan()
    {
        static string Text(EntryAfterCadencePlanner.Result r) => string.Join(" | ", r.Rests.Select(c =>
            c.Phrase + ":" + string.Join(";", c.Voices.Select(v => v.Slot + "=" + string.Join(",", v.Shapes.Select(sh => sh.GivenIndex))))));
        Assert.Equal(Text(Plan(Cadence(), Point(), share: 0.5, seed: 31)), Text(Plan(Cadence(), Point(), share: 0.5, seed: 31)));
    }

    [Fact]
    public void TheShareAsShipped_InEveryMode_AndNoneForLassus()
    {
        // C203 first amendment: 0.3 for Palestrina, the value the user had chosen himself.
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            Assert.Equal(0.3, ByLengthPitchTogetherWritingSettings.ShippedFor(mode).CadenceVoiceRestsAMinimAfterTheArrivalShare);
            Assert.Equal(0, ByLengthPitchTogetherWritingSettings.ShippedFor(mode, StyleLibrary.Lassus).CadenceVoiceRestsAMinimAfterTheArrivalShare);
        }
    }
}
