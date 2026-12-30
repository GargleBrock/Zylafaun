using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C180 and its amendments (2026-12-08; experiments on switches, off as shipped): with
/// the frame silent, the rising voice of a cadence may close in its own range, the lowest
/// voice holds its tone under the suspension, and a close inside the piece is carried out as
/// a full cadence at a share for the degree it stands on. The planner alone.
/// </summary>
public class FullCadenceExperimentTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    private static FreeVoiceSlotSpec FloridAbove(int lo = 66, int hi = 80) =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(lo, hi),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec FloridBelow() =>
        new("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>A frame of whole bars closing on D, one phrase of four bars for each
    /// <paramref name="phrases"/>: the lowest voice comes to its close from the fifth above
    /// (A), and the top voice's D an octave above is a fourth over that A.</summary>
    private static (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) Frame(int phrases = 1, int firstClose = 62)
    {
        var cf = new List<VoiceEvent>();
        var spans = new List<(ulong, ulong)>();
        for (int p = 0; p < phrases; p++)
        {
            int close = p == 0 && phrases > 1 ? firstClose : 62;
            long at = p * 4 * W;
            cf.Add(new(at, W, close));
            cf.Add(new(at + W, W, close));
            cf.Add(new(at + 2 * W, W, close - 16));
            cf.Add(new(at + 3 * W, W, close));
            spans.Add(((ulong)at, (ulong)(at + 4 * W)));
        }
        return (cf, spans);
    }

    private static IReadOnlyList<CadencePlanEntry> Plan(
        (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) frame, CadenceExperiments? experiments,
        FreeVoiceSlotSpec? top = null, long seed = 1)
        => CadencePlanner.Plan(frame.Cf, frame.Phrases, new[] { top ?? FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: seed, cantusSounds: false, experiments: experiments);

    private static string Text(IReadOnlyList<CadencePlanEntry> plans) => string.Join(" | ", plans.Select(c =>
        $"{c.Phrase} {c.Grade} " + string.Join("; ", c.Voices.Select(v => $"{v.Slot} {v.Role} {v.Device} "
            + string.Join(",", v.Pins.Select(p => $"{p.GivenIndex}.{p.AttackOrdinal}={p.Pitch}"))
            + "/" + string.Join(",", v.Shapes.Select(s => $"{s.GivenIndex}{s.Shape}"))))));

    // ── The rising voice closes in its own range ──────────────────────────────

    [Fact]
    public void TheRisingVoicesCloseIsTheOctaveAboveWhereItsRangeHoldsIt()
    {
        var top = FloridAbove(62, 79);
        Assert.Null(CadencePlanner.RisingVoiceClose(top, 62));   // 74 lies in the range
        Assert.Null(CadencePlanner.RisingVoiceClose(top, 57));   // 69 lies in the range
    }

    [Fact]
    public void OtherwiseItIsTheHighestToneOfThatNameInTheRange_WithRoomBelowForTheStep()
    {
        var top = FloridAbove(62, 79);
        Assert.Equal(69, CadencePlanner.RisingVoiceClose(top, 69));   // 81 is too high: the A below
        Assert.Equal(74, CadencePlanner.RisingVoiceClose(top, 38));   // 50 is too low: the highest D
        // A range that holds the tone only as its lowest note leaves no room for the step below.
        Assert.Null(CadencePlanner.RisingVoiceClose(FloridAbove(62, 72), 74));
        Assert.Equal(64, CadencePlanner.RisingVoiceClose(FloridAbove(62, 72), 76));
    }

    [Fact]
    public void AsShipped_ATopVoiceWhoseRangeEndsBelowTheOctaveStagesNoSuspension()
    {
        var plan = Plan(Frame(), null, top: FloridAbove(60, 72)).Single();
        Assert.DoesNotContain(plan.Voices, v => v.Device == CadenceDevice.Suspension);
    }

    [Fact]
    public void WithTheSwitchOn_ThatVoiceStagesTheSuspensionOnItsOwnD()
    {
        var plan = Plan(Frame(), new CadenceExperiments(RisingVoiceClosesInItsOwnRange: true), top: FloridAbove(60, 72)).Single();
        var rising = plan.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.Suspension, rising.Device);
        Assert.Contains(new PlannedPitch(1, 1, 62), rising.Pins);                      // the preparation
        Assert.Contains(new PlannedPitch(2, 0, 61), rising.Pins);                      // the resolution
        Assert.Contains(new PlannedPitch(3, 0, 62, ClosingTone: true), rising.Pins);   // the close
    }

    [Fact]
    public void WithTheSwitchOn_AVoiceWhoseRangeHoldsTheOctaveIsPlannedAsBefore()
        => Assert.Equal(Text(Plan(Frame(), null)),
            Text(Plan(Frame(), new CadenceExperiments(RisingVoiceClosesInItsOwnRange: true))));

    // ── The lowest voice holds under the suspension ───────────────────────────

    // The rule since the eighth amendment (2026-12-29); a value of the style before.

    [Fact]
    public void WhereNoSuspensionIsStaged_TheLowestVoicesToneBeforeItsCloseIsItsLastNoteOfTheBar()
    {
        // The top voice's range ends below the octave: no rising voice, and so no suspension.
        var plan = Plan(Frame(), null, top: FloridAbove(60, 72)).Single();
        Assert.DoesNotContain(plan.Voices, v => v.Device == CadenceDevice.Suspension);
        var lowest = plan.Voices.Single(v => v.Slot == 1);
        Assert.Contains(new PlannedPitch(2, -1, 57), lowest.Pins);
        Assert.DoesNotContain(lowest.Shapes, s => s.GivenIndex == 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnderAStagedSuspension_ThatToneBeginsTheBar_AndTheBarIsOneNote(bool valuesGiven)
    {
        var plan = Plan(Frame(), valuesGiven ? new CadenceExperiments() : null).Single();
        Assert.Contains(plan.Voices, v => v.Role == CadenceRole.Cantizans && v.Device == CadenceDevice.Suspension);
        var lowest = plan.Voices.Single(v => v.Slot == 1);
        Assert.Contains(new PlannedPitch(2, 0, 57), lowest.Pins);
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNote), lowest.Shapes);
        Assert.Single(lowest.Pins, p => p.ClosingTone);
    }

    /// <summary>Notes that stand on the page (a given melody that sounds, another staff): the lowest
    /// voice's tone is held from the bar's start only where it is consonant with them through the bar.</summary>
    [Theory]
    [InlineData(64, 2, true)]    // E over the A: the tone stays held
    [InlineData(58, 1, false)]   // B flat against the A: the tone is the voice's last note of the bar again
    public void AgainstNotesOnThePage_TheToneIsHeldOnlyWhereItIsConsonantWithThem(int standing, int atQuarter, bool held)
    {
        var frame = Frame();
        var slots = new[] { FloridAbove(), FloridBelow() };
        IReadOnlyList<CadencePlanEntry> PlanWith(CadencePlannerOptions options) => CadencePlanner.Plan(
            frame.Cf, frame.Phrases, slots, DDorian(), options, seed: 1, cantusSounds: false);
        var plans = PlanWith(CadencePlannerOptions.PracticeDefault);
        var plain = PlanWith(CadencePlannerOptions.PracticeDefault with { SuspensionsAtFullGrades = false });
        var onThePage = new List<VoiceEvent> { new(2 * W + atQuarter * W / 4, W / 4, standing) };

        var fitted = CadencePlanner.FitSuspensionsToSoundingVoices(plans, plain, frame.Cf,
            new[] { onThePage }, out int kept, out _).Single();

        Assert.Equal(1, kept);   // the suspension itself fits and stands
        var lowest = fitted.Voices.Single(v => v.Slot == 1);
        Assert.Contains(new PlannedPitch(2, held ? 0 : -1, 57), lowest.Pins);
        Assert.Equal(held, lowest.Shapes.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNote)));
        Assert.Single(lowest.Pins, p => p.ClosingTone);
    }

    // ── Full cadences at a share for the degree ───────────────────────────────

    [Fact]
    public void AtSharesOfOne_NothingChanges()
        => Assert.Equal(Text(Plan(Frame(2), null)), Text(Plan(Frame(2), new CadenceExperiments())));

    [Fact]
    public void AtAShareOfZeroOnTheFinal_ACloseInsideThePieceIsNotFull_AndThePiecesLastCloseStaysFull()
    {
        var shipped = Plan(Frame(2), null);
        Assert.All(shipped, c => Assert.Equal(CadenceGrade.Full, c.Grade));

        var thinned = Plan(Frame(2), new CadenceExperiments(FullCadenceShareOnTheFinal: 0));
        var inside = thinned.Single(c => c.Phrase == 0);
        Assert.Equal(CadenceGrade.Weakened, inside.Grade);
        Assert.DoesNotContain(inside.Voices, v => v.Device == CadenceDevice.Suspension);
        Assert.Equal(CadenceGrade.Full, thinned.Single(c => c.Phrase == 1).Grade);
    }

    [Fact]
    public void TheShareIsDrawnByThePlace_AndAnotherDegreesShareLeavesTheFinalAlone()
    {
        int full = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            var half = new CadenceExperiments(FullCadenceShareOnTheFinal: 0.5);
            var grade = Plan(Frame(2), half, seed: seed).Single(c => c.Phrase == 0).Grade;
            Assert.Equal(grade, Plan(Frame(2), half, seed: seed).Single(c => c.Phrase == 0).Grade);
            if (grade == CadenceGrade.Full) full++;
        }
        Assert.InRange(full, 70, 130);
        var others = new CadenceExperiments(FullCadenceShareOnTheFifth: 0, FullCadenceShareOnOtherDegrees: 0);
        Assert.Equal(Text(Plan(Frame(2), null)), Text(Plan(Frame(2), others)));
    }

    [Fact]
    public void ACloseOnTheFifth_TakesTheFifthsShare()
    {
        // The first phrase closes on A; the top voice's range holds the A an octave above.
        var top = FloridAbove(66, 84);
        var frame = Frame(2, firstClose: 69);
        var on = new CadenceExperiments(SuspensionCadencesOnOtherDegrees: true);
        var full = Plan(frame, on, top).Single(c => c.Phrase == 0);
        Assert.Equal(CadenceGrade.Full, full.Grade);

        var none = Plan(frame, on with { FullCadenceShareOnTheFifth = 0 }, top).Single(c => c.Phrase == 0);
        Assert.Equal(CadenceGrade.Weakened, none.Grade);
        Assert.DoesNotContain(none.Voices, v => v.Device == CadenceDevice.Suspension);
        // The shares of the other degrees do not reach it.
        var untouched = on with { FullCadenceShareOnTheFinal = 0, FullCadenceShareOnOtherDegrees = 0 };
        Assert.Equal(CadenceGrade.Full, Plan(frame, untouched, top).Single(c => c.Phrase == 0).Grade);
    }

    // ── The suspension at a full stop (C204 twenty-third amendment) ───────────

    private static IReadOnlyList<CadencePlanEntry> PlanWithAFullStop(CadenceExperiments? experiments, long seed = 1)
    {
        var frame = Frame(2);
        return CadencePlanner.Plan(frame.Cf, frame.Phrases, new[] { FloridAbove(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: seed, cantusSounds: false, experiments: experiments,
            fullStopPhrases: new HashSet<int> { 0 });
    }

    [Fact]
    public void AtAShareOfOne_AFullStopTakesItsSuspension_AsBefore()
    {
        Assert.Equal(Text(PlanWithAFullStop(null)), Text(PlanWithAFullStop(new CadenceExperiments())));
        Assert.Contains(PlanWithAFullStop(null).Single(c => c.Phrase == 0).Voices, v => v.Device == CadenceDevice.Suspension);
    }

    [Fact]
    public void AtAShareOfZero_AFullStopStaysAFullClose_WithNoHeldToneBeforeIt_AndNoOtherCloseIsTouched()
    {
        var none = new CadenceExperiments(SuspensionAtAFullStopShare: 0);
        var plans = PlanWithAFullStop(none);
        var stop = plans.Single(c => c.Phrase == 0);
        Assert.Equal(CadenceGrade.Full, stop.Grade);
        Assert.DoesNotContain(stop.Voices, v => v.Device == CadenceDevice.Suspension);
        // The rising voice still steps up onto the close (C sharp to D), and the lowest voice's tone is as it was.
        var rising = stop.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Contains(rising.Pins, p => p.GivenIndex == 2 && !p.ClosingTone && p.Pitch == 73);
        Assert.Contains(rising.Pins, p => p.ClosingTone && p.Pitch == 74);
        Assert.Contains(stop.Voices.Single(v => v.Slot == 1).Pins, p => p.ClosingTone && p.Pitch == 50);
        // The piece's last close keeps its suspension, and where there is no full stop nothing changes.
        Assert.Contains(plans.Single(c => c.Phrase == 1).Voices, v => v.Device == CadenceDevice.Suspension);
        Assert.Equal(Text(Plan(Frame(2), null)), Text(Plan(Frame(2), none)));
    }

    [Fact]
    public void TheSuspensionAtAFullStopIsDrawnByThePlace_AndTheDegreesSharesDoNotReachIt()
    {
        int held = 0;
        for (long seed = 1; seed <= 200; seed++)
            if (PlanWithAFullStop(new CadenceExperiments(SuspensionAtAFullStopShare: 0.5), seed)
                .Single(c => c.Phrase == 0).Voices.Any(v => v.Device == CadenceDevice.Suspension)) held++;
        Assert.InRange(held, 70, 130);
        Assert.Equal(Text(PlanWithAFullStop(null)), Text(PlanWithAFullStop(new CadenceExperiments(FullCadenceShareOnTheFinal: 0))));
    }

    // ── The lowest voice steps down under the held tone ───────────────────────

    [Fact]
    public void AtAShareOfOne_TheLowestVoiceStepsDownOntoACloseInsideThePiece_AndLeapsAtThePiecesEnd()
    {
        var plans = Plan(Frame(2), new CadenceExperiments(LowestVoiceStepsDownUnderTheSuspensionShare: 1));
        var inside = plans.Single(c => c.Phrase == 0);
        var lowest = inside.Voices.Single(v => v.Slot == 1);
        Assert.Equal(CadenceRole.StepClose, lowest.Role);
        Assert.Contains(lowest.Pins, p => p.GivenIndex == 2 && !p.ClosingTone && p.Pitch == 52);   // E, a whole tone over the D
        Assert.Contains(lowest.Pins, p => p.ClosingTone && p.Pitch == 50);
        // The held D a seventh over that E, resolving to the C sharp a sixth over it.
        var rising = inside.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.Suspension, rising.Device);
        Assert.Contains(new PlannedPitch(2, 0, 73), rising.Pins);
        Assert.Equal(CadenceGrade.Full, inside.Grade);

        var atTheEnd = plans.Single(c => c.Phrase == 1).Voices.Single(v => v.Slot == 1);
        Assert.Equal(CadenceRole.Basizans, atTheEnd.Role);
        Assert.Contains(atTheEnd.Pins, p => p.GivenIndex == 6 && p.Pitch == 57);
    }

    [Fact]
    public void OntoAToneWithASemitoneAboveIt_TheLowestVoiceStepsDownThatSemitone_AndTheHeldToneFallsAWholeTone()
    {
        // The first phrase closes on E: F falls to E in the lowest voice; the held E steps
        // down to D (a seventh to a sixth over the F), not to a raised D sharp.
        var on = new CadenceExperiments(SuspensionCadencesOnOtherDegrees: true, LowestVoiceStepsDownUnderTheSuspensionShare: 1);
        var inside = Plan(Frame(2, firstClose: 64), on).Single(c => c.Phrase == 0);
        var lowest = inside.Voices.Single(v => v.Slot == 1);
        Assert.Equal(CadenceRole.StepClose, lowest.Role);
        Assert.Contains(lowest.Pins, p => p.GivenIndex == 2 && !p.ClosingTone && p.Pitch == 53);
        Assert.Contains(lowest.Pins, p => p.ClosingTone && p.Pitch == 52);
        var rising = inside.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.Suspension, rising.Device);
        Assert.Contains(new PlannedPitch(2, 0, 74), rising.Pins);
    }

    [Fact]
    public void TheSteppingToneBeginsTheBarToo()
    {
        var plans = Plan(Frame(2), new CadenceExperiments(LowestVoiceStepsDownUnderTheSuspensionShare: 1));
        var lowest = plans.Single(c => c.Phrase == 0).Voices.Single(v => v.Slot == 1);
        Assert.Contains(new PlannedPitch(2, 0, 52), lowest.Pins);
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNote), lowest.Shapes);
    }

    [Fact]
    public void TheStepIsDrawnByThePlace()
    {
        int stepping = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            var half = new CadenceExperiments(LowestVoiceStepsDownUnderTheSuspensionShare: 0.5);
            var role = Plan(Frame(2), half, seed: seed).Single(c => c.Phrase == 0).Voices.Single(v => v.Slot == 1).Role;
            if (role == CadenceRole.StepClose) stepping++;
        }
        Assert.InRange(stepping, 70, 130);
    }

    [Fact]
    public void TheStyleShipsTheseExperimentsOff()
    {
        // Ruling C180 ninth amendment (2026-12-29): the stepping share is 0.78 as shipped for Palestrina;
        // the planner's own switches, handed nothing, stay at 0.
        Assert.Equal(0.78, new CadenceProfile().LowestVoiceStepsDownUnderTheSuspensionShare);
        Assert.Equal(0.78, new CadenceProfile().ExperimentSwitches().LowestVoiceStepsDownUnderTheSuspensionShare);
        Assert.Equal(0.0, new CadenceExperiments().LowestVoiceStepsDownUnderTheSuspensionShare);
        Assert.Equal(0.6, (new CadenceProfile() with { LowestVoiceStepsDownUnderTheSuspensionShare = 0.6 })
            .ExperimentSwitches().LowestVoiceStepsDownUnderTheSuspensionShare);
        var shipped = new CadenceProfile();
        Assert.False(shipped.RisingVoiceClosesInItsOwnRange);
        Assert.Equal(1.0, shipped.FullCadenceShareOnTheFinal);
        Assert.Equal(1.0, shipped.FullCadenceShareOnTheFifth);
        Assert.Equal(1.0, shipped.FullCadenceShareOnOtherDegrees);
        var switches = shipped.ExperimentSwitches();
        Assert.False(switches.RisingVoiceClosesInItsOwnRange);
        Assert.Equal(1.0, switches.FullCadenceShareOnTheFinal);
        Assert.Equal(1.0, switches.FullCadenceShareOnTheFifth);
        Assert.Equal(1.0, switches.FullCadenceShareOnOtherDegrees);
        Assert.Equal(1.0, shipped.SuspensionAtAFullStopShare);
        Assert.Equal(1.0, switches.SuspensionAtAFullStopShare);
        Assert.Equal(0.3, (shipped with { SuspensionAtAFullStopShare = 0.3 }).ExperimentSwitches().SuspensionAtAFullStopShare);

        var on = (shipped with
        {
            RisingVoiceClosesInItsOwnRange = true,
            FullCadenceShareOnTheFinal = 0.5, FullCadenceShareOnTheFifth = 0.8, FullCadenceShareOnOtherDegrees = 0.9,
        }).ExperimentSwitches();
        Assert.True(on.RisingVoiceClosesInItsOwnRange);
        Assert.Equal((0.5, 0.8, 0.9),
            (on.FullCadenceShareOnTheFinal, on.FullCadenceShareOnTheFifth, on.FullCadenceShareOnOtherDegrees));
    }
}
