using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Rulings C53/C54 (2026-08-18, ISS-170/ISS-152): melodic interval conditioned
/// on note value in the corpus's own shape, and florid shapes admitted by slot
/// value class. Pins the value-class boundaries, the fusa-class admission rule
/// with its one ornamental licence, the semiminim flank-order pricing, the
/// value-conditioned repetition and successive-leap charges, the
/// duration-less-caller invariance, and the C54 palette filtering.
/// </summary>
public class MelodicValueRulesTests
{
    private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static ModalRuleset TreatmentRuleset() =>
        new(new GrammarParser(IntervalTables.Renaissance));

    /// <summary>Interior florid-grammar context: consonant vertical unless the
    /// pitches say otherwise, subdivision fields set so the florid rules fire.</summary>
    private static CandidateContext Florid(
        int cf, int candidate, int prevFree, int? prevPrev = null,
        long? candDur = null, long? prevDur = null) =>
        new(
            CfPitch: cf,
            CandidatePitch: candidate,
            PrevCfPitch: cf,
            PrevFreePitch: prevFree,
            FreeIsUpper: true,
            IsFirst: false,
            IsLast: false,
            IsPenultimate: false,
            Mode: DDorian(),
            IsStrongPosition: true,
            PrevPrevFreePitch: prevPrev,
            SubdivisionCount: 2,
            SubdivisionIndex: 1,
            CandidateDurationChronons: candDur,
            PrevOwnDurationChronons: prevDur);

    private static bool Has(RuleAssessment a, string ruleId) =>
        a.Violations.Any(v => v.RuleId == ruleId);

    private static string Detail(RuleAssessment a, string ruleId) =>
        a.Violations.First(v => v.RuleId == ruleId).Detail;

    // ── The value classes (§16.1's grouping) ─────────────────────────────────

    [Fact]
    public void ValueClasses_FollowTheDottedProlongationBoundaries()
    {
        Assert.Equal(MelodicValueClass.Unknown, MelodicValueClasses.ClassOf(null));
        Assert.Equal(MelodicValueClass.Fusa, MelodicValueClasses.ClassOf(W / 8));
        Assert.Equal(MelodicValueClass.Fusa, MelodicValueClasses.ClassOf(W * 3 / 16));
        Assert.Equal(MelodicValueClass.Semiminim, MelodicValueClasses.ClassOf(W / 4));
        Assert.Equal(MelodicValueClass.Semiminim, MelodicValueClasses.ClassOf(W * 3 / 8));
        Assert.Equal(MelodicValueClass.Minim, MelodicValueClasses.ClassOf(W / 2));
        Assert.Equal(MelodicValueClass.Minim, MelodicValueClasses.ClassOf(W * 3 / 4));
        Assert.Equal(MelodicValueClass.Semibreve, MelodicValueClasses.ClassOf(W));
        Assert.Equal(MelodicValueClass.BrevePlus, MelodicValueClasses.ClassOf(W * 2));
        // The canonical conditioning is the SHORTER flank (§16.5).
        Assert.Equal(MelodicValueClass.Fusa, MelodicValueClasses.ShorterFlank(W, W / 8));
        Assert.Equal(MelodicValueClass.Unknown, MelodicValueClasses.ShorterFlank(W, null));
    }

    // ── C53: the fusa-class admission rule ───────────────────────────────────

    [Fact]
    public void FusaClassLeap_Unlicensed_IsEffectivelyRefused()
    {
        // A falling fifth between two fusas — seed-1984's figure, a measured
        // near-zero (§16.8). The interval-by-value charge must dwarf every
        // ordinary melodic price.
        var a = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 76, candDur: W / 8, prevDur: W / 8),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.IntervalByValue));
        Assert.Contains("corpus writes none", Detail(a, ModalRuleKeys.IntervalByValue));
        Assert.True(a.TotalPenalty >= 50.0);
    }

    [Fact]
    public void FusaClassLeap_OrnamentalRisingEntryIntoLongGoal_IsPricedNotRefused()
    {
        // The one corpus figure (43 of 49 occurrences): a fusa leaping UP a
        // fourth/fifth/octave into a goal tone of minim class or longer.
        var licensed = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 62, candDur: W / 2, prevDur: W / 8),
            RuleWeights.None);
        var refused = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 76, candDur: W / 8, prevDur: W / 8),
            RuleWeights.None);

        Assert.True(Has(licensed, ModalRuleKeys.IntervalByValue));
        Assert.Contains("licensed ornamental", Detail(licensed, ModalRuleKeys.IntervalByValue));
        Assert.True(licensed.TotalPenalty < refused.TotalPenalty);
    }

    // ── C53: the semiminim-class flank-order pricing ─────────────────────────

    [Fact]
    public void SemiminimClassFifth_LongerNoteFallingOntoIt_IsCheapest()
    {
        // §16.8: 1,403 of 2,363 semiminim-class 5th+/8ve leaps are the LONGER
        // note falling onto the semiminim — that order carries the licence.
        var longFallsOn = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 76, candDur: W / 4, prevDur: W / 2),
            RuleWeights.None);
        var fastToFast = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 76, candDur: W / 4, prevDur: W / 4),
            RuleWeights.None);

        Assert.True(Has(longFallsOn, ModalRuleKeys.IntervalByValue));
        Assert.True(Has(fastToFast, ModalRuleKeys.IntervalByValue));
        Assert.True(longFallsOn.TotalPenalty < fastToFast.TotalPenalty);
    }

    // ── C53: repetition priced by value class ────────────────────────────────

    [Fact]
    public void Repetition_IsDearOnFusas_CheapOnMinims()
    {
        var fusa = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 69, candDur: W / 8, prevDur: W / 8),
            RuleWeights.None);
        var minim = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 69, candDur: W / 2, prevDur: W / 2),
            RuleWeights.None);

        Assert.True(Has(fusa, ModalRuleKeys.AvoidImmediateRepetition));
        Assert.True(Has(minim, ModalRuleKeys.AvoidImmediateRepetition));
        Assert.True(minim.TotalPenalty < fusa.TotalPenalty);
    }

    // ── C53: successive same-direction leaps, wired per value class ──────────

    [Fact]
    public void SuccessiveLeaps_ChargeWhenDurationsKnown_SilentWithout()
    {
        // Two same-direction leaps (a third then a fourth) in minims.
        var known = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 64, prevPrev: 60,
                candDur: W / 2, prevDur: W / 2),
            RuleWeights.None);
        var durationless = TreatmentRuleset().Score(
            Florid(cf: 62, candidate: 69, prevFree: 64, prevPrev: 60),
            RuleWeights.None);

        Assert.True(Has(known, ModalRuleKeys.SuccessiveLeapLimit));
        // A caller supplying no durations keeps the row's old silence — the
        // legacy-invariance half of the ruling.
        Assert.False(Has(durationless, ModalRuleKeys.SuccessiveLeapLimit));
        Assert.False(Has(durationless, ModalRuleKeys.IntervalByValue));
    }

    // ── C54: shape admission by slot value class ─────────────────────────────

    private static StyleFloridShapeChooser Chooser() =>
        new StyleFloridShapeChooser("Late Renaissance polyphony");

    private static GivenNoteRhythm[] ShapesAt(long? slotLength) =>
        Chooser().WeightedShapes(
                givenIndex: 2, givenCount: 6, isPhraseLast: false,
                isPhrasePenultimate: false,
                previous: Array.Empty<GivenNoteRhythm>(),
                givenLengthChronons: slotLength)
            .Select(x => x.Shape).ToArray();

    [Fact]
    public void SubMinimSlot_AdmitsSingleNoteOnly()
    {
        Assert.Equal(new[] { GivenNoteRhythm.SingleNote }, ShapesAt(W / 4));
        Assert.Equal(new[] { GivenNoteRhythm.SingleNote }, ShapesAt(W / 8));
    }

    [Fact]
    public void MinimSlot_AdmitsTwoPartShapes_NeverTheFourPartDivision()
    {
        var shapes = ShapesAt(W / 2);
        Assert.Contains(GivenNoteRhythm.SingleNote, shapes);
        Assert.Contains(GivenNoteRhythm.TwoNotes, shapes);
        Assert.DoesNotContain(GivenNoteRhythm.FourNotes, shapes);
    }

    [Fact]
    public void SemibreveSlot_KeepsTheFullPalette()
    {
        var shapes = ShapesAt(W);
        Assert.Contains(GivenNoteRhythm.FourNotes, shapes);
        Assert.Contains(GivenNoteRhythm.TwoNotes, shapes);
    }

    [Fact]
    public void UnknownSlotLength_FiltersNothing()
    {
        // A caller with no slot duration keeps its exact palette — the C54
        // legacy-invariance half.
        Assert.Equal(ShapesAt(W), ShapesAt(null));
    }

    // ── C54 first amendment: station conditioning at the suspension station ──

    [Fact]
    public void PenultimateStation_ExcludesTheFourPartDivision_EvenOnASemibreveSlot()
    {
        var shapes = Chooser().WeightedShapes(
                givenIndex: 4, givenCount: 6, isPhraseLast: false,
                isPhrasePenultimate: true,
                previous: Array.Empty<GivenNoteRhythm>(),
                givenLengthChronons: W)
            .Select(x => x.Shape).ToArray();
        Assert.DoesNotContain(GivenNoteRhythm.FourNotes, shapes);
        Assert.Contains(GivenNoteRhythm.SuspensionAttack, shapes);
    }

    [Fact]
    public void PenultimateStation_SuppressesTwoNotes_AndRaisesTheSustainedNote()
    {
        (GivenNoteRhythm Shape, int Weight)[] At(bool penult) => Chooser().WeightedShapes(
                givenIndex: 4, givenCount: 6, isPhraseLast: false,
                isPhrasePenultimate: penult,
                previous: Array.Empty<GivenNoteRhythm>(),
                givenLengthChronons: W)
            .ToArray();
        int WeightOf((GivenNoteRhythm Shape, int Weight)[] set, GivenNoteRhythm s) =>
            set.Single(x => x.Shape == s).Weight;

        var body = At(false);
        var penultimate = At(true);
        Assert.True(WeightOf(penultimate, GivenNoteRhythm.TwoNotes)
                    < WeightOf(body, GivenNoteRhythm.TwoNotes));
        Assert.True(WeightOf(penultimate, GivenNoteRhythm.SingleNote)
                    > WeightOf(body, GivenNoteRhythm.SingleNote));
    }

    [Fact]
    public void PhraseFinalSubMinimSlot_TakesThePlainStrikeOnly()
    {
        var shapes = Chooser().WeightedShapes(
                givenIndex: 5, givenCount: 6, isPhraseLast: true,
                isPhrasePenultimate: false,
                previous: Array.Empty<GivenNoteRhythm>(),
                givenLengthChronons: W / 4)
            .Select(x => x.Shape).ToArray();
        Assert.Equal(new[] { GivenNoteRhythm.SingleNote }, shapes);
    }
}
