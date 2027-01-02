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

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C184 (2026-12-13): two planned rests of one voice never leave fewer than five minims
/// to sing between them. The pass alone, on a frame of thirty whole bars and four voices; how
/// the finished pieces' phrases compare with Palestrina's is measured, not tested.
/// </summary>
public class RestJoiningPlannerTests
{
    private const long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const int Bars = 30;

    private static readonly List<VoiceEvent> Frame =
        Enumerable.Range(0, Bars).Select(g => new VoiceEvent(g * Bar, Bar, 60)).ToList();

    private static readonly (ulong Start, ulong End)[] Phrases =
        { (0, (ulong)(15 * Bar)), ((ulong)(15 * Bar), (ulong)(Bars * Bar)) };

    /// <summary>A rest at a seam over the given notes from to (exclusive).</summary>
    private static SeamPlanEntry Seam(int slot, int from, int to, bool endsAtMiddle = false)
        => new(0, Array.Empty<SeamBridge>(), new[] { slot }, from, to, 0, 0, null, endsAtMiddle);

    /// <summary>A pass's whole bars of rest (the leading entry's, at a full cadence).</summary>
    private static CadencePlanEntry PassRest(int slot, params int[] bars)
        => new(0, CadenceGrade.Weakened, 60,
            new[]
            {
                new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                    Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestGiven: bars),
            }, LineEnding: true);

    /// <summary>The minim of rest a voice takes after a full cadence's arrival.</summary>
    private static CadencePlanEntry MinimAfterAnArrival(int slot, int bar)
        => new(0, CadenceGrade.Weakened, 60,
            new[]
            {
                new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                    new[] { new PlannedShape(bar, GivenNoteRhythm.RestThenNote) }, Array.Empty<PlannedPitch>()),
            }, LineEnding: true);

    /// <summary>A cadence's own part: a tone fixed in that bar.</summary>
    private static CadencePlanEntry Cadence(int slot, int bar)
        => new(0, CadenceGrade.Full, 60,
            new[]
            {
                new CadenceVoicePlan(slot, CadenceRole.Cantizans, CadenceDevice.None,
                    new[] { new PlannedShape(bar, GivenNoteRhythm.SingleNote) }, new[] { new PlannedPitch(bar, 0, 60, ClosingTone: true) }),
            });

    /// <summary>A point whose one entry rests before bar <paramref name="at"/>; with
    /// <paramref name="states"/> it states a soggetto there, else the voice enters freely.</summary>
    private static ImitationPlanEntry Point(int slot, int at, int restMinims, bool atMiddle = false, bool states = true)
    {
        var rhythm = atMiddle ? GivenNoteRhythm.RestThenNote : GivenNoteRhythm.SingleNote;
        return new ImitationPlanEntry(0, 2, new[]
        {
            new ImitationEntry(slot, false, Array.Empty<BreathTone>(), at,
                states || atMiddle ? new[] { new PlannedShape(at, rhythm) } : Array.Empty<PlannedShape>(),
                states ? new[] { new PlannedPitch(at, 0, 62) } : Array.Empty<PlannedPitch>(),
                restMinims, atMiddle),
        });
    }

    private static RestJoiningPlanner.Result Plan(
        IReadOnlyList<CadencePlanEntry>? cadences = null, IReadOnlyList<ImitationPlanEntry>? points = null,
        IReadOnlyList<SeamPlanEntry>? seams = null, IReadOnlyList<IReadOnlyCollection<int>?>? user = null, int voices = 4)
        => RestJoiningPlanner.Plan(Frame, Phrases, voices, cadences, points, seams, null, null, user, seed: 7);

    private static int[] SilentBars(RestJoiningPlanner.Result result, int slot)
        => (result.CadencePlans ?? Array.Empty<CadencePlanEntry>()).SelectMany(c => c.Voices)
            .Where(v => v.Slot == slot && v.RestGiven is not null).SelectMany(v => v.RestGiven!).Distinct().OrderBy(g => g).ToArray();

    [Fact]
    public void RestsFarEnoughApart_StandAsPlanned()
    {
        // Bars 5 and 6 at rest, the next rest from bar 9 with a half: five minims to sing.
        var seams = new[] { Seam(1, 5, 7, endsAtMiddle: true) };
        var points = new[] { Point(1, at: 10, restMinims: 2) };
        var result = Plan(points: points, seams: seams);
        Assert.Equal(0, result.Tally.TooClose);
        Assert.Same(seams[0], result.SeamPlans!.Single());
        Assert.Same(points[0], result.ImitationPlans!.Single());
    }

    [Fact]
    public void OneMinimBetweenASeamsRestAndAnEntrysRest_BecomesOneLongRest()
    {
        // The commonest form measured: the seam's rest ends at the middle of bar 7, the rest
        // before the entry begins with bar 8.
        var result = Plan(points: new[] { Point(1, at: 9, restMinims: 2) }, seams: new[] { Seam(1, 5, 8, endsAtMiddle: true) });
        Assert.Equal(new RestJoiningPlanner.Tally(1, 1, 0, 0), result.Tally);
        Assert.False(result.SeamPlans!.Single().RestEndsAtBarMiddle);
        Assert.Equal(new[] { 7 }, SilentBars(result, 1));
        Assert.Single(result.ImitationPlans!.Single().Entries);
    }

    /// <summary>C204 thirty-first amendment: a voice silent from the piece's beginning stays so until its
    /// place, and it is the rest after it that goes; the same rest further on may be taken away.</summary>
    [Fact]
    public void ASilenceFromThePiecesBeginning_StandsAsPlanned()
    {
        var opening = PassRest(1, 0, 1, 2);
        var result = Plan(cadences: new[] { opening }, seams: new[] { Seam(1, 4, 6) });
        Assert.Equal(1, result.Tally.TooClose);
        Assert.Same(opening, result.CadencePlans!.Single());
        Assert.Empty(result.SeamPlans!.Single().RestingSlots);

        result = Plan(cadences: new[] { MinimAfterAnArrival(1, 0) }, seams: new[] { Seam(1, 2, 4) });
        Assert.Single(result.CadencePlans!);
        Assert.Empty(result.SeamPlans!.Single().RestingSlots);

        result = Plan(cadences: new[] { PassRest(1, 1, 2, 3) }, seams: new[] { Seam(1, 5, 7) });
        Assert.Equal(1, result.Tally.Joined + result.Tally.TakenAway);
    }

    [Fact]
    public void AnEntryThatStatesNothing_GoesIntoTheLongRest()
    {
        // The voice comes in freely at the middle of bar 9 and rests again from bar 11.
        var result = Plan(
            cadences: new[] { PassRest(1, 11, 12) },
            points: new[] { Point(1, at: 9, restMinims: 3, atMiddle: true, states: false) });
        Assert.Equal(1, result.Tally.Joined);
        Assert.Empty(result.ImitationPlans!);
        Assert.Equal(new[] { 8, 9, 10, 11, 12 }, SilentBars(result, 1));
    }

    [Fact]
    public void AMinimAfterAnArrival_GoesIntoTheLongRest()
    {
        var result = Plan(
            cadences: new[] { MinimAfterAnArrival(1, 8) },
            points: new[] { Point(1, at: 10, restMinims: 1, atMiddle: true) });
        Assert.Equal(1, result.Tally.Joined);
        Assert.Equal(new[] { 8, 9 }, SilentBars(result, 1));
        Assert.DoesNotContain(result.CadencePlans!, c => c.Voices.Any(v => v.Shapes.Count > 0));
    }

    [Fact]
    public void WhereAPlanHoldsTheNotesBetween_OneOfTheTwoRestsGoes()
    {
        // A cadence's tone stands in bar 8: the seam's rest goes, the entry keeps its own.
        var result = Plan(
            cadences: new[] { Cadence(1, 8) },
            points: new[] { Point(1, at: 10, restMinims: 2) },
            seams: new[] { Seam(1, 5, 8) });
        Assert.Equal(new RestJoiningPlanner.Tally(1, 0, 1, 0), result.Tally);
        Assert.Empty(result.SeamPlans!.Single().RestingSlots);
        Assert.Equal(2, result.ImitationPlans!.Single().Entries.Single().RestMinims);
        Assert.Empty(SilentBars(result, 1));
    }

    [Fact]
    public void ALongerSilenceIsNotMade_WhereFewerThanTwoOtherVoicesWouldSing()
    {
        // Two of the three other voices rest in bar 8.
        var result = Plan(
            cadences: new[] { PassRest(2, 6, 7, 8, 9), PassRest(3, 6, 7, 8, 9) },
            points: new[] { Point(1, at: 10, restMinims: 2) },
            seams: new[] { Seam(1, 5, 8) });
        Assert.Equal(0, result.Tally.Joined);
        Assert.Equal(1, result.Tally.TakenAway);
        Assert.Empty(SilentBars(result, 1));
    }

    [Fact]
    public void AnEntryGivenNoRest_KeepsItsTones()
    {
        // Both rests belong to statements: the shorter goes, its first tone now the second
        // minim of its bar.
        var first = Point(1, at: 6, restMinims: 4);
        var second = Point(1, at: 8, restMinims: 1, atMiddle: true);
        var result = Plan(points: new[] { first, second });
        Assert.Equal(1, result.Tally.TakenAway);
        var entry = result.ImitationPlans![1].Entries.Single();
        Assert.Equal(0, entry.RestMinims);
        Assert.Equal(GivenNoteRhythm.TwoNotes, entry.Shapes.Single().Shape);
        Assert.Equal(1, entry.Pins.Single().AttackOrdinal);
        Assert.Equal(62, entry.Pins.Single().Pitch);
        Assert.Same(first, result.ImitationPlans[0]);
    }

    [Fact]
    public void TheUsersOwnNotesAreNeverMadePartOfARest()
    {
        var user = new IReadOnlyCollection<int>?[] { null, new[] { 5, 6, 7 }, null, null };
        var result = Plan(points: new[] { Point(1, at: 10, restMinims: 2, states: false) }, user: user);
        Assert.Equal(0, result.Tally.Joined);
        Assert.Equal(1, result.Tally.TakenAway);
        Assert.Empty(SilentBars(result, 1));
    }

    [Fact]
    public void ARestJustBeforeThePiecesEnd_IsTakenAway()
    {
        var result = Plan(seams: new[] { Seam(1, Bars - 4, Bars - 2) });
        Assert.Equal(1, result.Tally.TakenAway);
        Assert.Empty(result.SeamPlans!.Single().RestingSlots);
    }
}
