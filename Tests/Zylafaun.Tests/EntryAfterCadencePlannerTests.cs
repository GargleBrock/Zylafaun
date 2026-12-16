using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C180 second amendment (2026-12-08, an experiment on a switch): the voice whose entry
/// begins the next point of imitation rests through the end of a full cadence. The planner
/// alone, on a frame of eight whole bars in two phrases of four; what the search makes of the
/// rests is measured, not tested.
/// </summary>
public class EntryAfterCadencePlannerTests
{
    private const long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static List<VoiceEvent> Frame(int bars = 8)
        => Enumerable.Range(0, bars).Select(g => new VoiceEvent(g * Bar, Bar, 62)).ToList();

    private static readonly (ulong Start, ulong End)[] TwoPhrases =
    {
        (0UL, (ulong)(4 * Bar)), ((ulong)(4 * Bar), (ulong)(8 * Bar)),
    };

    private static PlannedPitch Tone(int given, int pitch = 62) => new(given, 0, pitch);

    /// <summary>The first phrase's cadence: the top voice (slot 0) and the lowest (slot 3)
    /// hold its two last bars; <paramref name="also"/> adds one more voice's closing tone.</summary>
    private static CadencePlanEntry[] Cadence(CadenceGrade grade = CadenceGrade.Full, int also = -1, int phrase = 0)
    {
        int penult = phrase * 4 + 2, last = phrase * 4 + 3;
        var voices = new List<CadenceVoicePlan>
        {
            new(0, CadenceRole.Cantizans, CadenceDevice.None, Array.Empty<PlannedShape>(), new[] { Tone(penult, 73), Tone(last, 74) }),
            new(3, CadenceRole.Basizans, CadenceDevice.None, Array.Empty<PlannedShape>(), new[] { Tone(penult, 57), Tone(last, 50) }),
        };
        if (also >= 0)
            voices.Add(new(also, CadenceRole.Altizans, CadenceDevice.None, Array.Empty<PlannedShape>(), new[] { Tone(last, 66) }));
        return new[] { new CadencePlanEntry(phrase, grade, 62, voices) };
    }

    /// <summary>The second phrase's point: slot 1 states first, its first fixed tone in bar
    /// index <paramref name="leaderFirst"/>; slot 2 follows a bar after the phrase begins.</summary>
    private static ImitationPlanEntry[] Point(int leaderFirst = 4) => new[]
    {
        new ImitationPlanEntry(1, 4, new[]
        {
            new ImitationEntry(1, false, Array.Empty<BreathTone>(), 4, Array.Empty<PlannedShape>(), new[] { Tone(leaderFirst, 69) }),
            new ImitationEntry(2, false, Array.Empty<BreathTone>(), 5, Array.Empty<PlannedShape>(), new[] { Tone(5, 62) }, RestMinims: 2),
        }),
    };

    private static EntryAfterCadencePlanner.Result Plan(
        IReadOnlyList<CadencePlanEntry>? cadences, IReadOnlyList<ImitationPlanEntry>? points,
        double share = 1, long seed = 7)
        => EntryAfterCadencePlanner.Plan(Frame(), TwoPhrases, 4, cadences, points, null, null, null, null, share, seed);

    [Fact]
    public void NothingIsPlannedWhileTheShareIsZero()
    {
        var result = Plan(Cadence(), Point(), share: 0);
        Assert.Empty(result.Rests);
        Assert.Equal(0, result.Tally.FullCadences);
    }

    [Fact]
    public void TheVoiceThatBeginsTheNextPointRestsThroughTheBarBeforeItsEntry()
    {
        for (long seed = 1; seed <= 20; seed++)
        {
            var result = Plan(Cadence(), Point(), seed: seed);
            var rest = Assert.Single(result.Rests);
            Assert.True(rest.LineEnding);
            Assert.Equal(0, rest.Phrase);
            var part = Assert.Single(rest.Voices);
            Assert.Equal(1, part.Slot);
            Assert.Empty(part.Pins);
            Assert.Empty(part.Shapes);
            // The arrival's bar (index 3), or that and the bar before: the voice enters on
            // its fresh phrase in the bar after the arrival.
            var bars = part.RestGiven!;
            Assert.Equal(result.Tally.TwoBars == 1 ? new[] { 2, 3 } : new[] { 3 }, bars);
            Assert.Equal(1, result.Tally.Planned);
        }
    }

    [Fact]
    public void BothLengthsOfRestAreDrawn()
    {
        var lengths = Enumerable.Range(1, 60).Select(seed => Plan(Cadence(), Point(), seed: seed).Tally.TwoBars).ToList();
        Assert.Contains(0, lengths);
        Assert.Contains(1, lengths);
    }

    [Fact]
    public void WhereTheEntrySoundsAgainstTheArrival_TheRestEndsBeforeTheArrival()
    {
        // The leading voice's first fixed tone lies in the first phrase's last bar.
        var result = Plan(Cadence(), Point(leaderFirst: 3));
        var bars = Assert.Single(Assert.Single(result.Rests).Voices).RestGiven!;
        Assert.Equal(2, bars[^1]);
        Assert.All(bars, g => Assert.InRange(g, 1, 2));
    }

    [Fact]
    public void AVoiceThatSingsInTheCadenceIsLeftSinging()
    {
        var result = Plan(Cadence(also: 1), Point());
        Assert.Empty(result.Rests);
        Assert.Equal(1, result.Tally.LeaderInTheCadence);
    }

    [Fact]
    public void OnlyAFullCadenceInsideThePieceIsCounted()
    {
        Assert.Equal(0, Plan(Cadence(CadenceGrade.Weakened), Point()).Tally.FullCadences);
        // The piece's last cadence has no point after it.
        Assert.Equal(0, Plan(Cadence(phrase: 1), Point()).Tally.FullCadences);
    }

    [Fact]
    public void ABarAnotherPlanHoldsIsNotRemoved()
    {
        // An earlier point's entry fixes a tone for the same voice in the arrival's bar.
        var points = Point().Concat(new[]
        {
            new ImitationPlanEntry(0, 0, new[]
            {
                new ImitationEntry(1, false, Array.Empty<BreathTone>(), 0, Array.Empty<PlannedShape>(), new[] { Tone(0), Tone(3, 65) }),
            }),
        }).ToArray();
        var result = Plan(Cadence(), points);
        Assert.Empty(result.Rests);
        Assert.Equal(1, result.Tally.LeaderHeldOrResting);
    }

    [Fact]
    public void WithNoPointAfterTheCadence_NothingIsPlanned()
    {
        var result = Plan(Cadence(), Array.Empty<ImitationPlanEntry>());
        Assert.Empty(result.Rests);
        Assert.Equal(1, result.Tally.NoPointAfter);
    }

    [Fact]
    public void TheShareThinsTheDraws_AndEveryCadenceIsAccountedFor()
    {
        int planned = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            var tally = Plan(Cadence(), Point(), share: 0.5, seed: seed).Tally;
            Assert.Equal(1, tally.FullCadences);
            Assert.Equal(1, tally.NotDrawn + tally.Planned + tally.NoPointAfter + tally.LeaderInTheCadence
                + tally.LeaderHeldOrResting + tally.NoRoom);
            planned += tally.Planned;
        }
        Assert.InRange(planned, 70, 130);
    }

    [Fact]
    public void TheSameArgumentsGiveTheSamePlan()
    {
        static string Text(EntryAfterCadencePlanner.Result r) => string.Join(" | ", r.Rests.Select(c =>
            c.Phrase + ":" + string.Join(";", c.Voices.Select(v => v.Slot + "=" + string.Join(",", v.RestGiven!)))));
        Assert.Equal(Text(Plan(Cadence(), Point(), seed: 31)), Text(Plan(Cadence(), Point(), seed: 31)));
    }

    [Fact]
    public void TheSwitchIsOffAsShipped_InEveryMode()
    {
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            Assert.Equal(0, ByLengthPitchTogetherWritingSettings.ShippedFor(mode).LeadingEntryRestsThroughTheCadenceShare);
            Assert.Equal(0, ByLengthPitchTogetherWritingSettings.ShippedFor(mode).LeadingEntryBeginsAtBarMiddleShare);
        }
    }

    // ── Ruling C180 fifth amendment: the entry at the middle of a bar ──────────────────────

    /// <summary>The second phrase's point with the leading voice's shapes as the planner of
    /// the points lays them: <paramref name="onTheArrival"/> = its head on the second minim
    /// of the arrival's bar (index 3, two notes, the head the second) and its next tone in
    /// bar 4; otherwise its first tone in bar 4, <paramref name="firstBar"/> its rhythm.</summary>
    private static ImitationPlanEntry[] ShapedPoint(bool onTheArrival,
        Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm firstBar
            = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.SingleNote)
    {
        var single = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.SingleNote;
        var two = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.TwoNotes;
        var leader = onTheArrival
            ? new ImitationEntry(1, false, Array.Empty<BreathTone>(), 4,
                new[] { new PlannedShape(3, two), new PlannedShape(4, single) },
                new[] { new PlannedPitch(3, 1, 69), new PlannedPitch(4, 0, 71) })
            : new ImitationEntry(1, false, Array.Empty<BreathTone>(), 4,
                new[] { new PlannedShape(4, firstBar), new PlannedShape(5, single) },
                new[] { new PlannedPitch(4, 0, 69), new PlannedPitch(5, 0, 71) });
        return new[]
        {
            new ImitationPlanEntry(1, 4, new[]
            {
                leader,
                new ImitationEntry(2, false, Array.Empty<BreathTone>(), 6, Array.Empty<PlannedShape>(), new[] { Tone(6, 62) }, RestMinims: 2),
            }),
        };
    }

    private static EntryAfterCadencePlanner.Result PlanAtTheMiddle(IReadOnlyList<ImitationPlanEntry> points, double barMiddleShare = 1, long seed = 7)
        => EntryAfterCadencePlanner.Plan(Frame(), TwoPhrases, 4, Cadence(), points, null, null, null, null, 1, seed, barMiddleShare);

    [Fact]
    public void AHeadOnTheSecondMinimOfTheArrivalsBar_LosesTheNoteBeforeIt_AndTheVoiceIsSilentAtTheArrival()
    {
        var rhythm = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.RestThenNote;
        for (long seed = 1; seed <= 20; seed++)
        {
            var result = PlanAtTheMiddle(ShapedPoint(onTheArrival: true), seed: seed);
            // The rest before it ends with the bar before the arrival's.
            var bars = Assert.Single(Assert.Single(result.Rests).Voices).RestGiven!;
            Assert.Equal(2, bars[^1]);
            Assert.Equal(1, result.Tally.AtBarMiddle);
            Assert.Equal(0, result.Tally.AfterTheArrivalsNote);
            var leader = result.ImitationPlans!.Single().Entries.Single(e => e.Slot == 1);
            Assert.Equal(rhythm, leader.Shapes.Single(sh => sh.GivenIndex == 3).Shape);
            // The head is the bar's one note; the tone after it stands as it was.
            Assert.Equal(new PlannedPitch(3, 0, 69), leader.Pins.Single(pin => pin.GivenIndex == 3));
            Assert.Equal(new PlannedPitch(4, 0, 71), leader.Pins.Single(pin => pin.GivenIndex == 4));
            // The other entry is handed back untouched.
            Assert.Equal(6, result.ImitationPlans!.Single().Entries.Single(e => e.Slot == 2).EntryGivenIndex);
        }
    }

    [Fact]
    public void AnEntryInTheBarAfterTheArrival_SingsTheArrivalsBarAsOneNote_AndEntersAtItsBarsMiddle()
    {
        var single = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.SingleNote;
        var rhythm = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.RestThenNote;
        var result = PlanAtTheMiddle(ShapedPoint(onTheArrival: false));
        var part = Assert.Single(Assert.Single(result.Rests).Voices);
        // No bar of rest: the arrival's bar is one note, of the search's choosing.
        Assert.Null(part.RestGiven);
        Assert.Equal(new PlannedShape(3, single), Assert.Single(part.Shapes));
        Assert.Empty(part.Pins);
        Assert.Equal(1, result.Tally.AfterTheArrivalsNote);
        Assert.Equal(0, result.Tally.AtBarMiddle);
        Assert.Equal(1, result.Tally.Planned);
        var leader = result.ImitationPlans!.Single().Entries.Single(e => e.Slot == 1);
        Assert.Equal(rhythm, leader.Shapes.Single(sh => sh.GivenIndex == 4).Shape);
        Assert.Equal(new PlannedPitch(4, 0, 69), leader.Pins.Single(pin => pin.GivenIndex == 4));
    }

    [Fact]
    public void AnEntryWhoseFirstBarHoldsTwoTones_KeepsItsRestOfWholeBars()
    {
        var two = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.TwoNotes;
        var result = PlanAtTheMiddle(ShapedPoint(onTheArrival: false, firstBar: two));
        Assert.NotNull(Assert.Single(Assert.Single(result.Rests).Voices).RestGiven);
        Assert.Null(result.ImitationPlans);
        Assert.Equal(0, result.Tally.AtBarMiddle + result.Tally.AfterTheArrivalsNote);
    }

    [Fact]
    public void WhileTheBarMiddleShareIsZero_TheEntriesStandAsTheyWereDrawn()
    {
        foreach (bool onTheArrival in new[] { true, false })
        {
            var result = PlanAtTheMiddle(ShapedPoint(onTheArrival), barMiddleShare: 0);
            Assert.Null(result.ImitationPlans);
            Assert.NotNull(Assert.Single(Assert.Single(result.Rests).Voices).RestGiven);
        }
    }

    // ── Ruling C180 sixth amendment: an entry laid over the bar before the arrival ─────────

    /// <summary>The second phrase's point, its leading voice's head on the second minim of
    /// the bar BEFORE the arrival (index 2) and its next tone on the arrival (index 3).</summary>
    private static ImitationPlanEntry[] PointBeforeTheArrival()
    {
        var single = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.SingleNote;
        var two = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.TwoNotes;
        return new[]
        {
            new ImitationPlanEntry(1, 4, new[]
            {
                new ImitationEntry(1, false, Array.Empty<BreathTone>(), 4,
                    new[] { new PlannedShape(2, two), new PlannedShape(3, single), new PlannedShape(4, single) },
                    new[] { new PlannedPitch(2, 1, 69), new PlannedPitch(3, 0, 62), new PlannedPitch(4, 0, 64) }),
                new ImitationEntry(2, false, Array.Empty<BreathTone>(), 6, Array.Empty<PlannedShape>(), new[] { Tone(6, 62) }, RestMinims: 2),
            }),
        };
    }

    [Fact]
    public void AnEntryOverTheBarBeforeTheArrival_RestsBeforeIt_WhateverTheShare()
    {
        var rhythm = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.GivenNoteRhythm.RestThenNote;
        for (long seed = 1; seed <= 20; seed++)
        {
            var result = EntryAfterCadencePlanner.Plan(Frame(), TwoPhrases, 4, Cadence(), PointBeforeTheArrival(),
                null, null, null, null, share: 0, seed, barMiddleShare: 1, entriesBeforeTheArrivalRest: true);
            // One bar of rest, the bar before the head's (the bar before that one is sung).
            Assert.Equal(new[] { 1 }, Assert.Single(Assert.Single(result.Rests).Voices).RestGiven);
            Assert.Equal(1, result.Tally.BeforeTheArrival);
            Assert.Equal(0, result.Tally.AtBarMiddle);
            // At the bar's middle: half a bar of rest, then the head.
            var leader = result.ImitationPlans!.Single().Entries.Single(e => e.Slot == 1);
            Assert.Equal(rhythm, leader.Shapes.Single(sh => sh.GivenIndex == 2).Shape);
            Assert.Equal(new PlannedPitch(2, 0, 69), leader.Pins.Single(pin => pin.GivenIndex == 2));
            Assert.Equal(new PlannedPitch(3, 0, 62), leader.Pins.Single(pin => pin.GivenIndex == 3));
        }
    }

    [Fact]
    public void WithoutThatWord_AnEntryOverTheBarBeforeTheArrivalIsDrawnAtTheShareLikeAnyOther()
    {
        var none = EntryAfterCadencePlanner.Plan(Frame(), TwoPhrases, 4, Cadence(), PointBeforeTheArrival(),
            null, null, null, null, share: 0, seed: 7);
        Assert.Empty(none.Rests);
        Assert.Equal(0, none.Tally.FullCadences);
    }

    [Fact]
    public void TheBarMiddleShareThinsTheDraws()
    {
        int moved = 0;
        for (long seed = 1; seed <= 200; seed++)
            moved += PlanAtTheMiddle(ShapedPoint(onTheArrival: true), barMiddleShare: 0.5, seed: seed).Tally.AtBarMiddle;
        Assert.InRange(moved, 70, 130);
    }
}
