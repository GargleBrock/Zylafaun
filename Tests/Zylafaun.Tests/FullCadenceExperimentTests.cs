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

    /// <summary>The planner alone is tested here: no notes stand on the page, whatever a piece
    /// composed before on this thread left there (ruling C222; the composer sets them anew for
    /// every piece).</summary>
    public FullCadenceExperimentTests() => CadencePlanner.NotesOnThePage = null;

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

    // ── The highest voice steps down over the held tone (tenth amendment, 2026-12-31) ──

    private static FreeVoiceSlotSpec Highest() =>
        new("Free voice 2 (above)", Above: true, StackIndex: 2, new Ambitus(62, 81),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static FreeVoiceSlotSpec Inner() =>
        new("Free voice 1 (above)", Above: true, StackIndex: 1, new Ambitus(55, 72),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>Three voices: the highest (slot 0), one under it (slot 1), the lowest (slot 2).</summary>
    private static IReadOnlyList<CadencePlanEntry> PlanForThree(
        (List<VoiceEvent> Cf, List<(ulong, ulong)> Phrases) frame, CadenceExperiments? experiments, long seed = 1)
        => CadencePlanner.Plan(frame.Cf, frame.Phrases, new[] { Highest(), Inner(), FloridBelow() }, DDorian(),
            CadencePlannerOptions.PracticeDefault, seed: seed, cantusSounds: false, experiments: experiments);

    [Fact]
    public void AtAShareOfOne_TheHighestVoiceStepsDown_TheVoiceUnderItHoldsTheNote_AndTheLowestLeaps()
    {
        var inside = PlanForThree(Frame(2), new CadenceExperiments(VoiceAboveStepsDownOverTheSuspensionShare: 1)).Single(c => c.Phrase == 0);
        // The highest voice: E above the D, struck with the dissonance and held for the bar, then D.
        var highest = inside.Voices.Single(v => v.Slot == 0);
        Assert.Equal(CadenceRole.StepClose, highest.Role);
        Assert.Contains(new PlannedPitch(2, 0, 76), highest.Pins);
        Assert.Contains(new PlannedPitch(3, 0, 74, ClosingTone: true), highest.Pins);
        Assert.Contains(new PlannedShape(2, GivenNoteRhythm.SingleNote), highest.Shapes);
        // The voice under it: D held, a ninth under that E, falling to C sharp (a tenth), then D.
        var holds = inside.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(1, holds.Slot);
        Assert.Equal(CadenceDevice.Suspension, holds.Device);
        Assert.Contains(new PlannedPitch(1, 1, 62), holds.Pins);
        Assert.Contains(new PlannedPitch(2, 0, 61), holds.Pins);
        Assert.Contains(new PlannedPitch(3, 0, 62, ClosingTone: true), holds.Pins);
        // The lowest voice leaps from the fifth.
        var lowest = inside.Voices.Single(v => v.Slot == 2);
        Assert.Equal(CadenceRole.Basizans, lowest.Role);
        Assert.Contains(lowest.Pins, p => p.GivenIndex == 2 && p.Pitch == 57);
        Assert.Equal(CadenceGrade.Full, inside.Grade);
        // In the bar the D is prepared in, the highest voice's last note is F, the third above its
        // goal, and the lowest voice's is its own closing D; the bar's rhythm is theirs.
        Assert.Contains(new PlannedPitch(1, -1, 77), highest.Pins);
        Assert.DoesNotContain(highest.Shapes, s => s.GivenIndex == 1);
        Assert.Contains(new PlannedPitch(1, -1, 50), lowest.Pins);
        Assert.DoesNotContain(lowest.Shapes, s => s.GivenIndex == 1);
    }

    [Fact]
    public void ForMeasuring_ThePreparationsBarCanBePrescribed_OrOnlyTheLowestVoiceTold()
    {
        var on = new CadenceExperiments(VoiceAboveStepsDownOverTheSuspensionShare: 1);
        try
        {
            CadencePlanner.ProbePreparationRhythmPrescribed = true;
            var prescribed = PlanForThree(Frame(2), on).Single(c => c.Phrase == 0);
            Assert.Contains(new PlannedPitch(1, 1, 77), prescribed.Voices.Single(v => v.Slot == 0).Pins);
            Assert.Contains(new PlannedShape(1, GivenNoteRhythm.TwoNotes), prescribed.Voices.Single(v => v.Slot == 0).Shapes);
            CadencePlanner.ProbePreparationRhythmPrescribed = false;
            CadencePlanner.ProbeOnlyTheLowestVoiceToldThePreparation = true;
            var lowestOnly = PlanForThree(Frame(2), on).Single(c => c.Phrase == 0);
            Assert.DoesNotContain(lowestOnly.Voices.Single(v => v.Slot == 0).Pins, p => p.GivenIndex == 1);
            Assert.Contains(new PlannedPitch(1, -1, 50), lowestOnly.Voices.Single(v => v.Slot == 2).Pins);
        }
        finally
        {
            CadencePlanner.ProbePreparationRhythmPrescribed = false;
            CadencePlanner.ProbeOnlyTheLowestVoiceToldThePreparation = false;
        }
    }

    [Fact]
    public void AroundNotesOnThePage_TheHighestVoiceStepsDownOnlyWhereTheStyleSaysSo_AndItsTonesAgreeWithThem()
    {
        // Ruling C222 (2026-12-31). Bar 2 is the bar before the arrival, where the highest voice holds E.
        var on = new CadenceExperiments(VoiceAboveStepsDownOverTheSuspensionShare: 1);
        try
        {
            // An A stands on the page through that bar, a fifth under the E.
            CadencePlanner.NotesOnThePage = new[] { new List<VoiceEvent> { new(2 * W, W, 69) } };
            var withheld = PlanForThree(Frame(2), on).Single(c => c.Phrase == 0);
            Assert.NotEqual(CadenceRole.StepClose, withheld.Voices.Single(v => v.Slot == 0).Role);
            var alsoThere = on with { VoiceAboveStepsDownAlsoAroundAGivenMelody = true };
            var allowed = PlanForThree(Frame(2), alsoThere).Single(c => c.Phrase == 0);
            Assert.Equal(CadenceRole.StepClose, allowed.Voices.Single(v => v.Slot == 0).Role);
            // An F there, a seventh under the E: the form is not laid, and the cadence is planned as before.
            CadencePlanner.NotesOnThePage = new[] { new List<VoiceEvent> { new(2 * W, W, 65) } };
            var clashing = PlanForThree(Frame(2), alsoThere).Single(c => c.Phrase == 0);
            Assert.NotEqual(CadenceRole.StepClose, clashing.Voices.Single(v => v.Slot == 0).Role);
            // The style ships the form for its own pieces only.
            Assert.False(new CadenceProfile().VoiceAboveStepsDownAlsoAroundAGivenMelody);
            Assert.False(new CadenceProfile().ExperimentSwitches().VoiceAboveStepsDownAlsoAroundAGivenMelody);
            Assert.False(new Zylafaun.Services.Composing.ByLengthPitchTogetherWritingSettings().CrotchetRunsAlsoAroundAGivenMelody);
        }
        finally { CadencePlanner.NotesOnThePage = null; }
    }

    [Fact]
    public void ItIsDrawnBeforeTheLowestVoicesStep_AndNeverAtThePiecesEnd()
    {
        var both = new CadenceExperiments(LowestVoiceStepsDownUnderTheSuspensionShare: 1, VoiceAboveStepsDownOverTheSuspensionShare: 1);
        var plans = PlanForThree(Frame(2), both);
        var inside = plans.Single(c => c.Phrase == 0);
        Assert.Equal(CadenceRole.StepClose, inside.Voices.Single(v => v.Slot == 0).Role);
        Assert.Equal(CadenceRole.Basizans, inside.Voices.Single(v => v.Slot == 2).Role);
        var atTheEnd = plans.Single(c => c.Phrase == 1);
        Assert.Equal(CadenceRole.Cantizans, atTheEnd.Voices.Single(v => v.Slot == 0).Role);
    }

    [Fact]
    public void AtAShareOfNought_EveryCadenceIsPlannedAsBefore_AndTheShareIsDrawnByThePlace()
    {
        var lowestSteps = new CadenceExperiments(LowestVoiceStepsDownUnderTheSuspensionShare: 0.78);
        int above = 0;
        for (long seed = 1; seed <= 200; seed++)
        {
            Assert.Equal(Text(PlanForThree(Frame(2), lowestSteps, seed)),
                Text(PlanForThree(Frame(2), lowestSteps with { VoiceAboveStepsDownOverTheSuspensionShare = 0 }, seed)));
            var half = PlanForThree(Frame(2), lowestSteps with { VoiceAboveStepsDownOverTheSuspensionShare = 0.5 }, seed);
            if (half.Single(c => c.Phrase == 0).Voices.Single(v => v.Slot == 0).Role == CadenceRole.StepClose) above++;
        }
        Assert.InRange(above, 70, 130);
    }

    [Fact]
    public void OntoAToneWithASemitoneAboveIt_TheHighestVoiceDoesNotStepDown()
    {
        // The first phrase closes on E: F is a semitone above it, and the lowest voice cannot
        // leap to E from B under that F.
        var on = new CadenceExperiments(SuspensionCadencesOnOtherDegrees: true, VoiceAboveStepsDownOverTheSuspensionShare: 1);
        var inside = PlanForThree(Frame(2, firstClose: 64), on).Single(c => c.Phrase == 0);
        Assert.NotEqual(CadenceRole.StepClose, inside.Voices.Single(v => v.Slot == 0).Role);
    }

    [Fact]
    public void TheStyleShipsTheFittedValues_AndThePlannersOwnSwitchesStayOff()
    {
        // Ruling C222 (2026-12-31), the fitting of all Palestrina's values together: the highest voice steps
        // down over the held note at 0.26 of the full cadences, the lowest steps down at 0.95 of the others;
        // the rising voice closes in its own range; full cadences at 1, 0.9 and 1 by degree. The planner's
        // own switches, handed nothing, stay at 0. Lassus and Gesualdo keep their own.
        Assert.Equal(0.0, new CadenceExperiments().VoiceAboveStepsDownOverTheSuspensionShare);
        Assert.Equal(0.26, new CadenceProfile().VoiceAboveStepsDownOverTheSuspensionShare);
        Assert.Equal(0.26, new CadenceProfile().ExperimentSwitches().VoiceAboveStepsDownOverTheSuspensionShare);
        Assert.Equal(0.4, (new CadenceProfile() with { VoiceAboveStepsDownOverTheSuspensionShare = 0.4 })
            .ExperimentSwitches().VoiceAboveStepsDownOverTheSuspensionShare);
        Assert.Equal(0.0, LassusProfiles.Cadence.VoiceAboveStepsDownOverTheSuspensionShare);
        Assert.Equal(0.0, GesualdoProfiles.Cadence.VoiceAboveStepsDownOverTheSuspensionShare);
        Assert.Equal(0.95, new CadenceProfile().LowestVoiceStepsDownUnderTheSuspensionShare);
        Assert.Equal(0.95, new CadenceProfile().ExperimentSwitches().LowestVoiceStepsDownUnderTheSuspensionShare);
        Assert.Equal(0.0, new CadenceExperiments().LowestVoiceStepsDownUnderTheSuspensionShare);
        Assert.Equal(0.6, (new CadenceProfile() with { LowestVoiceStepsDownUnderTheSuspensionShare = 0.6 })
            .ExperimentSwitches().LowestVoiceStepsDownUnderTheSuspensionShare);
        var shipped = new CadenceProfile();
        Assert.True(shipped.RisingVoiceClosesInItsOwnRange);
        Assert.True(shipped.SuspensionCadencesOnOtherDegrees);
        Assert.Equal(1.0, shipped.FullCadenceShareOnTheFinal);
        Assert.Equal(0.9, shipped.FullCadenceShareOnTheFifth);
        Assert.Equal(1.0, shipped.FullCadenceShareOnOtherDegrees);
        Assert.Equal(1.0, LassusProfiles.Cadence.FullCadenceShareOnTheFifth);
        var switches = shipped.ExperimentSwitches();
        Assert.True(switches.RisingVoiceClosesInItsOwnRange);
        Assert.Equal(1.0, switches.FullCadenceShareOnTheFinal);
        Assert.Equal(0.9, switches.FullCadenceShareOnTheFifth);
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
