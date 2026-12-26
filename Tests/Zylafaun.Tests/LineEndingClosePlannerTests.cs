using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C179 (2026-12-07, an experiment on a switch): a close planned at a voice's line
/// ending, a second voice given the opposite step. The planner alone, on a frame of eight
/// whole bars in Dorian on D; what the search makes of the plans is measured, not tested.
/// </summary>
public class LineEndingClosePlannerTests
{
    private const long Bar = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ModeContext Dorian = new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11));

    // Four florid voices, the top first: slot 0 the top voice, 1 and 2 inner, 3 the lowest.
    private static readonly FreeVoiceSlotSpec[] Voices =
    {
        new("Top", true, 0, new Ambitus(62, 79), SpeciesLevel.Florid),
        new("Second", true, 1, new Ambitus(55, 72), SpeciesLevel.Florid),
        new("Third", true, 2, new Ambitus(50, 67), SpeciesLevel.Florid),
        new("Lowest", false, 3, new Ambitus(41, 60), SpeciesLevel.Florid),
    };

    private static List<VoiceEvent> Frame(int bars = 8)
        => Enumerable.Range(0, bars).Select(g => new VoiceEvent(g * Bar, Bar, 62)).ToList();

    private static readonly (ulong Start, ulong End)[] OnePhrase = { (0UL, (ulong)(8 * Bar)) };

    /// <summary>A point in which <paramref name="slot"/> enters at bar index 6 after a rest of
    /// two whole bars: its line ends in bar index 3.</summary>
    private static ImitationPlanEntry[] RestBeforeAnEntry(int slot) => new[]
    {
        new ImitationPlanEntry(0, 0, new[]
        {
            new ImitationEntry(slot, false, Array.Empty<BreathTone>(), 6, Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestMinims: 4),
        }),
    };

    private static LineEndingClosePlanner.Result Plan(
        int endingSlot, double share = 1, double suspended = 0,
        IReadOnlyList<CadencePlanEntry>? cadences = null, long seed = 7)
        => LineEndingClosePlanner.Plan(Frame(), OnePhrase, Voices, Dorian, cadences, RestBeforeAnEntry(endingSlot),
            null, null, null, null,
            new LineEndingCloseOptions(share, suspended, LineEndingCloseFit.Dorian), seed);

    private static PlannedPitch ArrivalOf(CadenceVoicePlan part) => part.Pins.Single(p => p.ClosingTone);
    private static PlannedPitch BeforeOf(CadenceVoicePlan part, int given) => part.Pins.Single(p => p.GivenIndex == given && !p.ClosingTone);

    [Theory]
    [InlineData(2, 1, 2)]    // D: a raised semitone up (C sharp), a whole tone down (E)
    [InlineData(0, 1, 2)]    // C: the mode's own semitone up (B)
    [InlineData(9, 1, 2)]    // A: G sharp up, B down
    [InlineData(4, 2, 1)]    // E: closed on by the semitone from above (F); a whole tone up
    [InlineData(11, 2, 1)]   // B: the same, with C
    public void TheStepsOfACloseFollowTheMode(int arrivalPc, int below, int above)
        => Assert.Equal((below, above), LineEndingClosePlanner.StepsOnto(arrivalPc, Dorian));

    [Fact]
    public void AModeHoldingBFlatBesideBKeepsTheRaisedToneToA_AndAModeWithoutRaisedTonesTakesItsOwnWholeTone()
    {
        var withBFlat = new ModeContext(62, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 10, 11), InflectionPairLows: ImmutableArray.Create(10));
        // A in a mode holding B flat beside B keeps its raised leading tone (ruling C170's test).
        Assert.Equal((1, 2), LineEndingClosePlanner.StepsOnto(9, withBFlat));
        var noFicta = Dorian with { AllowFicta = false };
        Assert.Equal((2, 2), LineEndingClosePlanner.StepsOnto(2, noFicta));
    }

    [Theory]
    [InlineData(2, true, 1, 2)]    // onto D, the held step a semitone up: answered by a whole tone down
    [InlineData(2, true, 2, 2)]    // the held step a whole tone up, no semitone above D in the mode: a whole tone down
    [InlineData(4, true, 2, 1)]    // onto E, a whole tone up: answered by the semitone down (F)
    [InlineData(2, false, 2, 2)]   // onto D, the held step a whole tone down: answered by a whole tone up (C)
    [InlineData(0, false, 2, 1)]   // onto C, a whole tone down: answered by the mode's semitone up (B)
    public void AStepAnotherPlanHoldsIsAnsweredFromTheOtherSide(int arrivalPc, bool answerFalls, int heldStep, int expected)
        => Assert.Equal(expected, LineEndingClosePlanner.AnsweringStep(arrivalPc, answerFalls, heldStep, Dorian));

    [Fact]
    public void TheDrawsAreOfThePlaceAlone()
    {
        double a = LineEndingClosePlanner.Roll(11, 5, 2, 0);
        Assert.InRange(a, 0, 1);
        Assert.Equal(a, LineEndingClosePlanner.Roll(11, 5, 2, 0));
        Assert.NotEqual(a, LineEndingClosePlanner.Roll(11, 5, 3, 0));
        Assert.NotEqual(a, LineEndingClosePlanner.Roll(11, 6, 2, 0));
        Assert.NotEqual(a, LineEndingClosePlanner.Roll(12, 5, 2, 0));
    }

    [Fact]
    public void NothingIsPlannedWhileTheShareIsZero()
    {
        var result = Plan(endingSlot: 1, share: 0);
        Assert.Empty(result.Closes);
        Assert.Equal(0, result.Tally.LineEndings);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ALineEndingTakesACloseOfTwoVoicesSteppingFromOppositeSidesOntoOnePitchName(int endingSlot)
    {
        var result = Plan(endingSlot);
        Assert.Equal(1, result.Tally.LineEndings);
        Assert.Equal(1, result.Tally.Planned);
        var close = Assert.Single(result.Closes);
        Assert.True(close.LineEnding);
        Assert.Equal(2, close.Voices.Count);
        var rising = close.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        var falling = close.Voices.Single(v => v.Role == CadenceRole.StepClose);
        Assert.Contains(endingSlot, new[] { rising.Slot, falling.Slot });
        Assert.NotEqual(rising.Slot, falling.Slot);

        // The arrival: bar index 3, the two on one pitch name, each inside its voice's range.
        var up = ArrivalOf(rising); var down = ArrivalOf(falling);
        Assert.Equal(3, up.GivenIndex); Assert.Equal(3, down.GivenIndex);
        Assert.Equal(0, up.AttackOrdinal); Assert.Equal(0, down.AttackOrdinal);
        Assert.Equal(((up.Pitch % 12) + 12) % 12, ((down.Pitch % 12) + 12) % 12);
        Assert.InRange(up.Pitch, Voices[rising.Slot].Window.Lowest, Voices[rising.Slot].Window.Highest);
        Assert.InRange(down.Pitch, Voices[falling.Slot].Window.Lowest, Voices[falling.Slot].Window.Highest);

        // The steps: up from below and down from above, by the mode's steps for the tone.
        var (below, above) = LineEndingClosePlanner.StepsOnto(up.Pitch, Dorian)!.Value;
        Assert.Equal(up.Pitch - below, BeforeOf(rising, 2).Pitch);
        Assert.Equal(down.Pitch + above, BeforeOf(falling, 2).Pitch);

        // The ending voice's last note fills its bar; each planned bar has its rhythm.
        var ending = close.Voices.Single(v => v.Slot == endingSlot);
        Assert.Contains(new PlannedShape(3, GivenNoteRhythm.SingleNote), ending.Shapes);
        foreach (var part in close.Voices)
            foreach (var pin in part.Pins)
                Assert.Contains(part.Shapes, s => s.GivenIndex == pin.GivenIndex);
    }

    [Fact]
    public void TheVoiceOfTheHigherRegisterIsNeverTheLowerOfTheTwoAtTheArrival()
    {
        for (long seed = 1; seed <= 40; seed++)
            foreach (int endingSlot in new[] { 0, 1, 2, 3 })
            {
                var result = Plan(endingSlot, seed: seed);
                if (result.Closes.Count == 0) continue;
                var close = result.Closes[0];
                var a = close.Voices[0]; var b = close.Voices[1];
                var (higher, lower) = a.Slot < b.Slot ? (a, b) : (b, a);
                Assert.True(ArrivalOf(higher).Pitch >= ArrivalOf(lower).Pitch,
                    $"seed {seed}, slot {endingSlot}: {higher.Slot} on {ArrivalOf(higher).Pitch} under {lower.Slot} on {ArrivalOf(lower).Pitch}");
            }
    }

    [Fact]
    public void TheSuspendedFormPreparesTheArrivalToneAndResolvesItDownAStep()
    {
        var result = Plan(endingSlot: 1, suspended: 1);
        var close = Assert.Single(result.Closes);
        Assert.Equal(1, result.Tally.Suspended);
        var rising = close.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        var falling = close.Voices.Single(v => v.Role == CadenceRole.StepClose);
        Assert.Equal(CadenceDevice.Suspension, rising.Device);
        int arrival = ArrivalOf(rising).Pitch;
        Assert.Equal(new[]
        {
            new PlannedShape(1, GivenNoteRhythm.TwoNotesTied),
            new PlannedShape(2, GivenNoteRhythm.SuspensionAttack),
        }, rising.Shapes.Take(2).ToArray());
        Assert.Equal(3, rising.Shapes[2].GivenIndex);
        // The preparation on the weak minim two bars before: the arrival tone itself.
        Assert.Contains(new PlannedPitch(1, 1, arrival), rising.Pins);
        var (below, above) = LineEndingClosePlanner.StepsOnto(arrival, Dorian)!.Value;
        Assert.Contains(new PlannedPitch(2, 0, arrival - below), rising.Pins);
        // The falling voice: one note through the bar before, a seventh or a second from the held tone.
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNote), falling.Shapes);
        int struck = BeforeOf(falling, 2).Pitch;
        Assert.Equal(ArrivalOf(falling).Pitch + above, struck);
        Assert.Contains(Math.Abs(arrival - struck) % 12, new[] { 1, 2, 10, 11 });
    }

    [Fact]
    public void WhereThePhrasesOwnPlanGivesTheEndingVoiceTheStepUp_ASecondVoiceIsGivenTheStepDown()
    {
        // The top voice ends its line in bar index 3 on D5, rising from C sharp: the phrase's plan.
        var held = new[]
        {
            new CadencePlanEntry(0, CadenceGrade.Full, 62, new[]
            {
                new CadenceVoicePlan(0, CadenceRole.Cantizans, CadenceDevice.None,
                    new[] { new PlannedShape(3, GivenNoteRhythm.SingleNote) },
                    new[] { new PlannedPitch(2, -1, 73), new PlannedPitch(3, 0, 74, ClosingTone: true) }),
            }),
        };
        var result = Plan(endingSlot: 0, cadences: held);
        Assert.Equal(1, result.Tally.AnsweringThePhrasesClose);
        var close = Assert.Single(result.Closes);
        var answer = Assert.Single(close.Voices);
        Assert.NotEqual(0, answer.Slot);
        Assert.Equal(CadenceRole.StepClose, answer.Role);
        int arrival = ArrivalOf(answer).Pitch;
        Assert.Equal(2, ((arrival % 12) + 12) % 12);
        Assert.True(arrival < 74);
        Assert.Equal(arrival + 2, BeforeOf(answer, 2).Pitch);
    }

    [Fact]
    public void WhereAnotherVoiceHoldsTheStepUp_TheEndingVoiceAnswersIt_AndWhereBothStepsAreHeldNothingIsPlanned()
    {
        CadenceVoicePlan Rising(int slot, int from, int to) => new(slot, CadenceRole.Cantizans, CadenceDevice.None,
            new[] { new PlannedShape(3, GivenNoteRhythm.SingleNote) },
            new[] { new PlannedPitch(2, -1, from), new PlannedPitch(3, 0, to, ClosingTone: true) });
        CadenceVoicePlan Falling(int slot, int from, int to) => new(slot, CadenceRole.StepClose, CadenceDevice.None,
            new[] { new PlannedShape(3, GivenNoteRhythm.SingleNote) },
            new[] { new PlannedPitch(2, -1, from), new PlannedPitch(3, 0, to, ClosingTone: true) });

        // The second voice ends its line; the top voice rises onto D5 by the phrase's plan.
        var one = Plan(endingSlot: 1, cadences: new[] { new CadencePlanEntry(0, CadenceGrade.Full, 62, new[] { Rising(0, 73, 74) }) });
        var answer = Assert.Single(Assert.Single(one.Closes).Voices);
        Assert.Equal(1, answer.Slot);
        Assert.Equal(62, ArrivalOf(answer).Pitch);
        Assert.Equal(64, BeforeOf(answer, 2).Pitch);

        // The plan holds both steps onto D: the top voice up, the lowest voice down.
        var both = Plan(endingSlot: 1, cadences: new[]
        {
            new CadencePlanEntry(0, CadenceGrade.Full, 62, new[] { Rising(0, 73, 74), Falling(3, 52, 50) }),
        });
        Assert.Empty(both.Closes);
        Assert.Equal(1, both.Tally.AlreadyClosed);
    }

    [Fact]
    public void AVoiceAnotherPlanHoldsInTheBarBeforeIsNotUsed_AndNoPlannedToneClashesWithAFixedTone()
    {
        // The top voice states a soggetto tone in bars 2 and 3 (E5, then F5): it is no partner,
        // and no tone of the close sounds a second, a seventh, a tritone or a fourth against those.
        var points = new[]
        {
            new ImitationPlanEntry(0, 0, new[]
            {
                new ImitationEntry(1, false, Array.Empty<BreathTone>(), 6, Array.Empty<PlannedShape>(), Array.Empty<PlannedPitch>(), RestMinims: 4),
                new ImitationEntry(0, false, Array.Empty<BreathTone>(), 0, Array.Empty<PlannedShape>(),
                    new[] { new PlannedPitch(2, 0, 76), new PlannedPitch(3, 0, 77) }),
            }),
        };
        for (long seed = 1; seed <= 30; seed++)
        {
            var result = LineEndingClosePlanner.Plan(Frame(), OnePhrase, Voices, Dorian, null, points, null, null, null, null,
                new LineEndingCloseOptions(1, 0, LineEndingCloseFit.Dorian), seed);
            foreach (var close in result.Closes)
                foreach (var part in close.Voices)
                {
                    Assert.NotEqual(0, part.Slot);
                    foreach (var pin in part.Pins)
                    {
                        int against = pin.GivenIndex == 2 ? 76 : pin.GivenIndex == 3 ? 77 : -1;
                        if (against < 0) continue;
                        Assert.DoesNotContain(Math.Abs(pin.Pitch - against) % 12, new[] { 1, 2, 5, 6, 10, 11 });
                    }
                }
        }
    }

    [Fact]
    public void TheSameArgumentsGiveTheSamePlan()
    {
        static string Text(LineEndingClosePlanner.Result r) => string.Join(" | ", r.Closes.Select(c =>
            string.Join("; ", c.Voices.Select(v => v.Slot + ":" + string.Join(",", v.Pins.Select(p => $"{p.GivenIndex}.{p.AttackOrdinal}={p.Pitch}"))
                + "/" + string.Join(",", v.Shapes.Select(s => $"{s.GivenIndex}{s.Shape}"))))));
        Assert.Equal(Text(Plan(2, suspended: 0.583, seed: 31)), Text(Plan(2, suspended: 0.583, seed: 31)));
    }

    [Fact]
    public void TheSwitchIsOffAsShipped_InEveryMode_AndAPlagalModeReadsItsAuthenticModesDegrees()
    {
        foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
        {
            var shipped = ByLengthPitchTogetherWritingSettings.ShippedFor(mode);
            Assert.Equal(0, shipped.ClosePlannedAtALineEndingShare);
            Assert.Equal(LineEndingCloseShares.Suspended, shipped.ClosePlannedAtALineEndingSuspendedShare);
        }
        Assert.Same(LineEndingCloseFit.Dorian, LineEndingCloseFit.DegreesFor("Hypodorian"));
        Assert.Same(LineEndingCloseFit.Phrygian, LineEndingCloseFit.DegreesFor("Phrygian"));
        Assert.Same(LineEndingCloseShares.DegreesAllModes, LineEndingCloseFit.DegreesFor(""));
        foreach (var table in new[] { LineEndingCloseFit.Dorian, LineEndingCloseFit.Phrygian, LineEndingCloseFit.Lydian,
                     LineEndingCloseFit.Mixolydian, LineEndingCloseFit.Aeolian, LineEndingCloseFit.Ionian, LineEndingCloseShares.DegreesAllModes })
        {
            Assert.Equal(7, table.Length);
            Assert.InRange(table.Sum(), 99.0, 101.0);
        }
    }
}
