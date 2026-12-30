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
/// Ruling C177 second amendment (2026-12-09, an experiment on a switch): at a share of a voice's
/// rests before its entry that are drawn an odd count of minims, the rest keeps its length, begins
/// on a bar's start and ends at the middle of the entry's bar. The planner of the points alone, on
/// two phrases of twelve whole bars; what the search makes of the entries is measured, not tested.
/// </summary>
public class EntryRestEndsAtBarMiddleTests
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

    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) Frame()
    {
        int[] pitches =
        {
            62, 64, 65, 67, 69, 67, 65, 64, 65, 64, 64, 62,
            69, 62, 64, 65, 67, 69, 67, 65, 64, 65, 64, 62,
        };
        var cf = pitches.Select((pitch, i) => new VoiceEvent(i * W, W, pitch)).ToList();
        return (cf, new List<(ulong, ulong)> { (0UL, (ulong)(12 * W)), ((ulong)(12 * W), (ulong)(24 * W)) });
    }

    private static List<(ImitationPlanEntry Point, ImitationEntry Entry)> Entries(long seed, double share, bool wholeBars = true)
    {
        var (cf, phrases) = Frame();
        var plans = ImitationPlanner.Plan(cf, phrases, Slots(), DDorian(),
            ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = wholeBars, EntryRestEndsAtBarMiddleShare = share },
            seed, cantusSounds: false, style: ImitationWithTheValuesOff.Palestrinas);
        return plans.SelectMany(p => p.Entries.Select(e => (p, e))).ToList();
    }

    [Fact]
    public void AtAShareOfOne_AnOddRestBeginsOnABarsStartAndEndsAtTheMiddleOfTheEntrysBar()
    {
        int moved = 0, statements = 0, wholeBars = 0;
        for (long seed = 1; seed <= 60; seed++)
            foreach (var (point, entry) in Entries(seed, 1))
            {
                if (!entry.EntryAtBarMiddle)
                {
                    // Every other rest is a whole number of bars, as C177 built it.
                    if (entry.RestMinims >= 0) { Assert.Equal(0, entry.RestMinims % 2); wholeBars++; }
                    continue;
                }
                moved++;
                int at = entry.EntryGivenIndex;
                Assert.Equal(1, entry.RestMinims % 2);
                // Whole bars before the entry, no second half of an earlier bar.
                Assert.Equal(-1, entry.HalfRestGivenIndex(point.FirstGivenIndex));
                Assert.Equal(at - entry.RestMinims / 2, entry.RestFromGivenIndex(point.FirstGivenIndex));
                Assert.True(entry.RestFromGivenIndex(point.FirstGivenIndex) >= point.FirstGivenIndex);
                // The entry's own bar: a minim of rest, then one tone.
                Assert.Equal(GivenNoteRhythm.RestThenNote, Assert.Single(entry.Shapes, sh => sh.GivenIndex == at).Shape);
                var here = entry.Pins.Where(pin => pin.GivenIndex == at).ToList();
                if (entry.Pins.Count > 0)
                {
                    statements++;
                    Assert.Equal(0, Assert.Single(here).AttackOrdinal);
                }
                Assert.Empty(entry.BreathTones);
            }
        Assert.True(moved >= 20, $"{moved} entries were laid at the middle of a bar in 60 seeds");
        Assert.True(statements >= 10, $"{statements} of them state the soggetto");
        Assert.True(wholeBars > 0);
    }

    [Fact]
    public void WhileTheShareIsZero_ThePlansAreTheSame_AndNoEntryStandsAtABarsMiddle()
    {
        var (cf, phrases) = Frame();
        for (long seed = 1; seed <= 40; seed++)
        {
            var before = ImitationPlanner.Plan(cf, phrases, Slots(), DDorian(),
                ImitationPlannerOptions.PracticeDefault with { EntryRestsOfWholeBars = true }, seed, cantusSounds: false, style: ImitationWithTheValuesOff.Palestrinas);
            var entries = Entries(seed, 0);
            Assert.All(entries, x => Assert.False(x.Entry.EntryAtBarMiddle));
            Assert.Equal(
                before.SelectMany(p => p.Entries).Select(Describe).ToList(),
                entries.Select(x => Describe(x.Entry)).ToList());
        }
    }

    [Fact]
    public void OnlyUnderRestsOfWholeBars()
    {
        for (long seed = 1; seed <= 40; seed++)
            Assert.All(Entries(seed, 1, wholeBars: false), x => Assert.False(x.Entry.EntryAtBarMiddle));
    }

    [Fact]
    public void TheShareThinsTheDraws()
    {
        int all = Enumerable.Range(1, 200).Sum(seed => Entries(seed, 1).Count(x => x.Entry.EntryAtBarMiddle));
        int half = Enumerable.Range(1, 200).Sum(seed => Entries(seed, 0.5).Count(x => x.Entry.EntryAtBarMiddle));
        Assert.InRange(half, all * 3 / 10, all * 7 / 10);
    }

    [Fact]
    public void AStatementThatBeginsWithTwoMinimsIsNotMoved_OneThatBeginsWithAWholeBarIs()
    {
        var (cf, _) = Frame();
        var whole = new ImitationEntry(1, false, Array.Empty<BreathTone>(), 14,
            new[] { new PlannedShape(14, GivenNoteRhythm.SingleNote), new PlannedShape(15, GivenNoteRhythm.TwoNotes) },
            new[] { new PlannedPitch(14, 0, 69), new PlannedPitch(15, 0, 62), new PlannedPitch(15, 1, 64) });
        var moved = ImitationPlanner.AtBarMiddle(whole, cf);
        Assert.NotNull(moved);
        Assert.True(moved!.EntryAtBarMiddle);
        Assert.Equal(GivenNoteRhythm.RestThenNote, moved.Shapes.Single(sh => sh.GivenIndex == 14).Shape);
        Assert.Equal(GivenNoteRhythm.TwoNotes, moved.Shapes.Single(sh => sh.GivenIndex == 15).Shape);
        Assert.Equal(new[] { 69, 62, 64 }, moved.Pins.Select(pin => pin.Pitch).ToArray());

        var twoMinims = whole with
        {
            Shapes = new[] { new PlannedShape(14, GivenNoteRhythm.TwoNotes), new PlannedShape(15, GivenNoteRhythm.TwoNotes) },
            Pins = new[] { new PlannedPitch(14, 0, 69), new PlannedPitch(14, 1, 62), new PlannedPitch(15, 0, 64) },
        };
        Assert.Null(ImitationPlanner.AtBarMiddle(twoMinims, cf));

        // A voice that enters without a statement is given the bar's rhythm alone.
        var free = new ImitationEntry(1, false, Array.Empty<BreathTone>(), 14, new List<PlannedShape>(), new List<PlannedPitch>());
        var freeMoved = ImitationPlanner.AtBarMiddle(free, cf);
        Assert.NotNull(freeMoved);
        Assert.Equal(GivenNoteRhythm.RestThenNote, Assert.Single(freeMoved!.Shapes).Shape);
        Assert.Empty(freeMoved.Pins);
    }

    [Fact]
    public void TheShareIsOneAsShippedForPalestrina_InEveryMode_ZeroForLassusAndGesualdo_AndReachesThePlanner()
    {
        // Ruling C180 ninth amendment (2026-12-29): 1 for Palestrina; Lassus and Gesualdo keep 0.
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            Assert.Equal(1, ByLengthPitchTogetherWritingSettings.ShippedFor(mode).EntryRestEndsAtBarMiddleShare);
            Assert.Equal(0, ByLengthPitchTogetherWritingSettings.ShippedFor(mode, Zylafaun.Services.Styles.StyleLibrary.Lassus).EntryRestEndsAtBarMiddleShare);
            Assert.Equal(0, ByLengthPitchTogetherWritingSettings.ShippedFor(mode, Zylafaun.Services.Styles.StyleLibrary.Gesualdo).EntryRestEndsAtBarMiddleShare);
        }
        Assert.Equal(0, ImitationPlannerOptions.PracticeDefault.EntryRestEndsAtBarMiddleShare);

        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Entry rest test agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
            with
            {
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
            };
        var settings = ByLengthPitchTogetherWritingSettings.ShippedFor("Dorian");
        Assert.Equal(1, ByLengthPitchTogetherWriting.AgentUnder(agent, settings).PlanSettings!.Imitation.EntryRestEndsAtBarMiddleShare);
        Assert.Equal(0, ByLengthPitchTogetherWriting.AgentUnder(agent, settings with { EntryRestEndsAtBarMiddleShare = 0 })
            .PlanSettings!.Imitation.EntryRestEndsAtBarMiddleShare);
        Assert.Equal(0.75, ByLengthPitchTogetherWriting.AgentUnder(agent, settings with { EntryRestEndsAtBarMiddleShare = 0.75 })
            .PlanSettings!.Imitation.EntryRestEndsAtBarMiddleShare);
    }

    private static string Describe(ImitationEntry e) =>
        $"{e.Slot}@{e.EntryGivenIndex} rest {e.RestMinims} "
        + string.Join(",", e.Shapes.Select(sh => $"{sh.GivenIndex}:{sh.Shape}")) + " "
        + string.Join(",", e.Pins.Select(pin => $"{pin.GivenIndex}/{pin.AttackOrdinal}={pin.Pitch}"));
}
