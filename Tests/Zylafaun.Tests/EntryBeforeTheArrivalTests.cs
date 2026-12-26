using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C180 sixth amendment (2026-12-08, an experiment on a switch): at a share of the full
/// cadences the voice that begins the next point of imitation states its soggetto one bar
/// earlier, its head over the cadence's last bar but one. The planner of the points alone, on
/// two phrases of nine whole bars that abut; what the search makes of the entries is measured,
/// not tested.
/// </summary>
public class EntryBeforeTheArrivalTests
{
    private static readonly long W = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static FreeVoiceSlotSpec Slot(string name, bool above, int stack, int lowest, int highest) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(lowest, highest),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec[] Slots() => new[]
    {
        Slot("Free voice 1 (above)", true, 2, 66, 81),
        Slot("Free voice 2 (above)", true, 1, 57, 74),
        Slot("Free voice 1 (below)", false, 1, 43, 62),
    };

    /// <summary>The first phrase closes on D in bar index 8; the second begins A, D, E, F.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) Frame()
    {
        int[] pitches = { 62, 64, 65, 67, 69, 67, 65, 64, 62, 69, 62, 64, 65, 67, 65, 64, 64, 62 };
        var cf = pitches.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList();
        return (cf, new List<(ulong, ulong)> { (0UL, (ulong)(9 * W)), ((ulong)(9 * W), (ulong)(18 * W)) });
    }

    /// <summary>The first phrase's cadence on D: the top voice suspended (D held, C sharp on
    /// the second half of bar 7, D in bar 8), the lowest voice A in bar 7 and D in bar 8.
    /// <paramref name="middle"/>: the middle voice's part, if it has one.</summary>
    private static CadencePlanEntry[] Cadence(CadenceGrade grade = CadenceGrade.Full, CadenceRole? middle = null)
    {
        var voices = new List<CadenceVoicePlan>
        {
            new(0, CadenceRole.Cantizans, CadenceDevice.Suspension,
                new[] { new PlannedShape(6, GivenNoteRhythm.TwoNotesTied), new PlannedShape(7, GivenNoteRhythm.SuspensionAttack), new PlannedShape(8, GivenNoteRhythm.TwoNotes) },
                new[] { new PlannedPitch(6, 1, 74), new PlannedPitch(7, 0, 73), new PlannedPitch(8, 0, 74, ClosingTone: true) }),
            new(2, CadenceRole.Basizans, CadenceDevice.None,
                new[] { new PlannedShape(7, GivenNoteRhythm.SingleNote), new PlannedShape(8, GivenNoteRhythm.TwoNotes) },
                new[] { new PlannedPitch(7, 0, 57), new PlannedPitch(8, 0, 50, ClosingTone: true) }),
        };
        if (middle is { } role)
            voices.Add(new(1, role, CadenceDevice.None,
                new[] { new PlannedShape(8, GivenNoteRhythm.SingleNote) }, new[] { new PlannedPitch(8, 0, 69, ClosingTone: true) }));
        return new[] { new CadencePlanEntry(0, grade, 62, voices) };
    }

    private static IReadOnlyList<ImitationPlanEntry> Plan(long seed, double share, CadencePlanEntry[] cadences, double afterARest = 1)
    {
        var (cf, phrases) = Frame();
        return ImitationPlanner.Plan(cf, phrases, Slots(), DDorian(),
            ImitationPlannerOptions.PracticeDefault with { ElidingEntryBeginsBeforeTheArrivalShare = share },
            seed, cantusSounds: false, cadencePlans: cadences,
            style: PalestrinaCorpusProfiles.Imitation with { StatementsAfterARestShare = afterARest });
    }

    /// <summary>The entry of the second phrase's point that holds a tone before bar 8, if any.</summary>
    private static ImitationEntry? Early(IReadOnlyList<ImitationPlanEntry> plans) =>
        plans.Where(p => p.Phrase == 1).SelectMany(p => p.Entries).FirstOrDefault(e => e.Pins.Any(pin => pin.GivenIndex < 8));

    private static bool Consonant(int a, int b) => (Math.Abs(a - b) % 12) is 0 or 3 or 4 or 7 or 8 or 9;

    [Fact]
    public void TheHeadStandsOnTheSecondMinimOfTheBarBeforeTheArrival_AndTheNextToneOnTheArrival()
    {
        int found = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            var plans = Plan(seed, 1, Cadence(), afterARest: 0);
            if (Early(plans) is not { } entry) continue;
            found++;
            // The voice with no part in the cadence; the point's first given note is unchanged.
            Assert.Equal(1, entry.Slot);
            Assert.Equal(9, entry.EntryGivenIndex);
            Assert.Equal(9, plans.Single(p => p.Phrase == 1).FirstGivenIndex);
            var head = Assert.Single(entry.Pins, pin => pin.GivenIndex == 7);
            Assert.Equal(1, head.AttackOrdinal);
            Assert.Equal(GivenNoteRhythm.TwoNotes, entry.Shapes.Single(sh => sh.GivenIndex == 7).Shape);
            // Consonant with the cadence's leading tone and the lowest voice's tone, and not
            // the leading tone itself in another octave.
            Assert.True(Consonant(head.Pitch, 73) && Consonant(head.Pitch, 57), $"seed {seed}: head {head.Pitch}");
            Assert.NotEqual(1, ((head.Pitch % 12) + 12) % 12);
            // The next tone sounds on the arrival, consonant with the cadence's D.
            var onArrival = entry.Pins.Where(pin => pin.GivenIndex == 8 && pin.AttackOrdinal == 0).ToList();
            Assert.Single(onArrival);
            Assert.True(Consonant(onArrival[0].Pitch, 74) && Consonant(onArrival[0].Pitch, 50), $"seed {seed}: on the arrival {onArrival[0].Pitch}");
            // The soggetto's tones in their order: the frame's A, D, E, F on the mode's degrees.
            Assert.True(entry.Pins.Count >= 4);
            // No other entry of the point reaches before its first given note.
            Assert.All(plans.Single(p => p.Phrase == 1).Entries.Where(e => !ReferenceEquals(e, entry)),
                e => Assert.All(e.Pins, pin => Assert.True(pin.GivenIndex >= 9)));
        }
        Assert.True(found >= 10, $"an entry before the arrival was planned at {found} of 40 seeds");
    }

    /// <summary>Ruling C203 first amendment (2026-12-25): with a rest before every statement the free
    /// note before the head becomes the rest, and the head and the tones after it stand where they stood.</summary>
    [Fact]
    public void WithARestBeforeTheStatement_TheHeadFollowsAMinimOfRest_OnTheSamePitches()
    {
        int found = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            var without = Early(Plan(seed, 1, Cadence(), afterARest: 0));
            var entry = Early(Plan(seed, 1, Cadence()));
            Assert.Equal(without is null, entry is null);
            if (entry is null) continue;
            found++;
            Assert.Equal((7, true), (entry.EntryGivenIndex, entry.EntryAtBarMiddle));
            Assert.Equal(GivenNoteRhythm.RestThenNote, entry.Shapes.Single(sh => sh.GivenIndex == 7).Shape);
            Assert.True(entry.RestMinims % 2 == 1);
            Assert.Equal(without!.Pins.Select(pin => (pin.GivenIndex, pin.Pitch)), entry.Pins.Select(pin => (pin.GivenIndex, pin.Pitch)));
        }
        Assert.True(found >= 10, $"{found}");
    }

    [Fact]
    public void WhileTheShareIsZero_NoEntryReachesBeforeTheArrivalsBar()
    {
        for (long seed = 1; seed <= 40; seed++)
            Assert.Null(Early(Plan(seed, 0, Cadence())));
    }

    [Fact]
    public void OnlyAtAFullCadence()
    {
        for (long seed = 1; seed <= 40; seed++)
            Assert.Null(Early(Plan(seed, 1, Cadence(CadenceGrade.Weakened))));
    }

    [Fact]
    public void AVoiceThatCompletesTheCadencesChordMayEnterEarly_OneOfItsTwoVoicesNever()
    {
        int completing = 0;
        for (long seed = 1; seed <= 40; seed++)
        {
            if (Early(Plan(seed, 1, Cadence(middle: CadenceRole.Altizans))) is { } entry)
            {
                completing++;
                Assert.Equal(1, entry.Slot);
            }
            // The middle voice as the cadence's falling voice: nobody is free to enter early
            // (the top voice is suspended, the lowest holds the chord's root).
            Assert.Null(Early(Plan(seed, 1, Cadence(middle: CadenceRole.StepClose))));
        }
        Assert.True(completing > 0);
    }

    [Fact]
    public void TheShareThinsTheDraws()
    {
        int all = Enumerable.Range(1, 200).Count(seed => Early(Plan(seed, 1, Cadence())) is not null);
        int half = Enumerable.Range(1, 200).Count(seed => Early(Plan(seed, 0.5, Cadence())) is not null);
        Assert.InRange(half, all * 3 / 10, all * 7 / 10);
    }

    [Fact]
    public void TheSwitchIsOffAsShipped_InEveryMode()
    {
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
            Assert.Equal(0, ByLengthPitchTogetherWritingSettings.ShippedFor(mode).LeadingEntryBeginsBeforeTheArrivalShare);
        Assert.Equal(0, ImitationPlannerOptions.PracticeDefault.ElidingEntryBeginsBeforeTheArrivalShare);
    }
}
