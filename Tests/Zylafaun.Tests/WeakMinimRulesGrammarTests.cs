using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C153 first amendment (2026-11-22): the three rules of the weak minim in the
/// treatment grammar — the consonant fourth, the descending passing crotchet, the
/// ascending passing minim — each in force only where the style's weights name it.
/// </summary>
public class WeakMinimRulesGrammarTests
{
    const long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    const long Minim = Whole / 2, Crotchet = Whole / 4;

    static readonly ModeContext Dorian = new(
        Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    static readonly GrammarParser Parser = new(IntervalTables.Renaissance);

    static bool Refused(IEnumerable<TreatmentCharge> charges)
        => charges.Any(c => c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold);

    /// <summary>A note struck on the weak minim: the held lowest voice's D3 below,
    /// the candidate reached from <paramref name="from"/>.</summary>
    static CandidateContext StrikeOnWeakMinim(int candidate, int from, long length, WeakMinimRules rules,
        int heldLowest = 50, bool partnerIsLowest = true, WeakMinimRules withheld = WeakMinimRules.None,
        bool lowestHoldsPastTheLine = true)
        => new(
            CfPitch: heldLowest, CandidatePitch: candidate, PrevCfPitch: heldLowest, PrevFreePitch: from,
            FreeIsUpper: true, IsFirst: false, IsLast: false, IsPenultimate: false, Mode: Dorian,
            IsStrongPosition: true, PrevPrevFreePitch: from + 2,
            SubdivisionCount: 4, SubdivisionIndex: 2,
            CandidateDurationChronons: length, PrevOwnDurationChronons: Minim,
            StrikePlace: 2, PrevStrikePlace: 0, PartnerHeld: true, PartnerIsLowest: partnerIsLowest,
            PartnerHoldsPastTheLine: lowestHoldsPastTheLine,
            WeakMinimRules: rules, WeakMinimWithheld: withheld);

    /// <summary>The note after one struck on the weak minim: the exit the grammar judges.</summary>
    static CandidateContext ExitFromWeakMinim(int candidate, int struck, int reachedFrom, long struckLength,
        WeakMinimRules rules, int heldLowest = 50, WeakMinimRules withheldAtTheStrike = WeakMinimRules.None)
        => new(
            CfPitch: heldLowest, CandidatePitch: candidate, PrevCfPitch: heldLowest, PrevFreePitch: struck,
            FreeIsUpper: true, IsFirst: false, IsLast: false, IsPenultimate: false, Mode: Dorian,
            IsStrongPosition: false, PrevPrevFreePitch: reachedFrom,
            SubdivisionCount: 4, SubdivisionIndex: 3,
            CandidateDurationChronons: Crotchet, PrevOwnDurationChronons: struckLength,
            StrikePlace: 3, PrevStrikePlace: 2, PartnerHeld: true, PartnerIsLowest: true,
            WeakMinimRules: rules, PrevWeakMinimWithheld: withheldAtTheStrike);

    // ── The weight is a share: at a place where a rule withholds its device ──

    [Fact]
    public void WhereTheRuleWithholdsIt_TheConsonantFourthIsRefused()
    {
        var ctx = StrikeOnWeakMinim(candidate: 67, from: 65, length: Whole, WeakMinimRules.ConsonantFourth,
            withheld: WeakMinimRules.ConsonantFourth);
        Assert.False(GrammarParser.IsConsonantFourthStrike(in ctx));
        Assert.True(Refused(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment)));
    }

    [Fact]
    public void WhereTheRuleWithholdsIt_ThePassingCrotchetIsRefused_AtItsStrikeAndAtItsExit()
    {
        var strike = StrikeOnWeakMinim(candidate: 60, from: 62, length: Crotchet, WeakMinimRules.PassingCrotchet,
            withheld: WeakMinimRules.PassingCrotchet);
        Assert.True(Refused(Parser.AnalyzeCharges(in strike, TreatmentAnalysisScope.EntryTreatment)));
        var exit = ExitFromWeakMinim(candidate: 59, struck: 60, reachedFrom: 62, struckLength: Crotchet,
            WeakMinimRules.PassingCrotchet, withheldAtTheStrike: WeakMinimRules.PassingCrotchet);
        Assert.True(Refused(Parser.AnalyzeCharges(in exit, TreatmentAnalysisScope.ExitTreatment)));
    }

    // ── The consonant fourth ─────────────────────────────────────────────────

    [Fact]
    public void ConsonantFourth_StruckByStepOverTheHeldLowestVoice_IsLicensed()
    {
        // G4 over the held D3 (an eleventh), reached by step from F4, a semibreve long.
        var ctx = StrikeOnWeakMinim(candidate: 67, from: 65, length: Whole, WeakMinimRules.ConsonantFourth);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment);
        Assert.False(Refused(charges));
        Assert.Contains(charges, c => c.RuleId == ModalRuleKeys.ConsonantFourth);
        // It pays neither the weak-minim strike's price nor any other charge.
        Assert.Single(charges);
    }

    [Fact]
    public void ConsonantFourth_WhereTheStyleDoesNotNameTheRule_IsRefusedAsBefore()
    {
        var ctx = StrikeOnWeakMinim(candidate: 67, from: 65, length: Whole, WeakMinimRules.None);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment);
        Assert.True(Refused(charges));
        Assert.DoesNotContain(charges, c => c.RuleId == ModalRuleKeys.ConsonantFourth);
    }

    [Theory]
    [InlineData(67, 62, (long)2)]   // reached by a leap of a fourth
    [InlineData(67, 65, (long)1)]   // a minim: it does not sound across the strong minim
    [InlineData(68, 67, (long)2)]   // a tritone above the lowest voice, not a perfect fourth
    public void ConsonantFourth_OutsideItsShape_IsNotLicensed(int candidate, int from, long lengthInMinims)
    {
        var ctx = StrikeOnWeakMinim(candidate, from, lengthInMinims * Minim, WeakMinimRules.ConsonantFourth);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment);
        Assert.DoesNotContain(charges, c => c.RuleId == ModalRuleKeys.ConsonantFourth);
        Assert.True(Refused(charges));
    }

    [Fact]
    public void ConsonantFourth_OverAHeldVoiceThatIsNotTheLowest_IsNotLicensed()
    {
        var ctx = StrikeOnWeakMinim(candidate: 67, from: 65, length: Whole, WeakMinimRules.ConsonantFourth,
            partnerIsLowest: false);
        Assert.False(GrammarParser.IsConsonantFourthStrike(in ctx));
    }

    [Fact]
    public void ConsonantFourth_OverALowestVoiceThatMovesAtTheLine_IsNotLicensed()
    {
        // The lowest voice must hold on past the strong minim: there the fourth is the suspension.
        var ctx = StrikeOnWeakMinim(candidate: 67, from: 65, length: Whole, WeakMinimRules.ConsonantFourth,
            lowestHoldsPastTheLine: false);
        Assert.False(GrammarParser.IsConsonantFourthStrike(in ctx));
        Assert.True(Refused(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment)));
    }

    [Fact]
    public void ConsonantFourth_TiedOverTheLine_IsLicensedWhateverLengthItReadsAt()
    {
        // In the search a tied note reads to its given note's end until the next is decided.
        var ctx = StrikeOnWeakMinim(candidate: 67, from: 65, length: Minim, WeakMinimRules.ConsonantFourth)
            with { CandidateTiedOver = true };
        Assert.True(GrammarParser.IsConsonantFourthStrike(in ctx));
    }

    [Fact]
    public void ConsonantFourth_LeftByTheStepDown_IsChargedNothingMore()
    {
        var ctx = ExitFromWeakMinim(candidate: 66, struck: 67, reachedFrom: 65, struckLength: Whole,
            WeakMinimRules.ConsonantFourth);
        Assert.Empty(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment));
    }

    [Theory]
    [InlineData(69)]   // a step up
    [InlineData(64)]   // a third down
    [InlineData(67)]   // the same note again
    public void ConsonantFourth_LeftOtherwise_IsRefused(int exitTo)
    {
        var ctx = ExitFromWeakMinim(candidate: exitTo, struck: 67, reachedFrom: 65, struckLength: Whole,
            WeakMinimRules.ConsonantFourth);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment);
        Assert.Contains(charges, c => c.RuleId == ModalRuleKeys.ResolutionDownByStep
            && c.BasePenalty >= DissonanceRefusalRules.ViolationClassThreshold);
    }

    // ── The descending passing crotchet on the weak minim ────────────────────

    [Fact]
    public void PassingCrotchet_ReachedByAStepDown_IsNotRefusedAtItsStrike()
    {
        // C4 over the held D3 (a minor seventh), reached by step from D4.
        var ctx = StrikeOnWeakMinim(candidate: 60, from: 62, length: Crotchet, WeakMinimRules.PassingCrotchet);
        Assert.Empty(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment));
    }

    [Fact]
    public void PassingCrotchet_ReachedByAStepUp_IsRefusedAtItsStrike()
    {
        var ctx = StrikeOnWeakMinim(candidate: 60, from: 59, length: Crotchet, WeakMinimRules.PassingCrotchet);
        Assert.True(Refused(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment)));
    }

    [Fact]
    public void PassingCrotchet_WhereTheStyleDoesNotNameTheRule_IsRefusedAsBefore()
    {
        var ctx = StrikeOnWeakMinim(candidate: 60, from: 62, length: Crotchet, WeakMinimRules.None);
        Assert.True(Refused(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.EntryTreatment)));
    }

    [Fact]
    public void PassingCrotchet_LeftByAStepDown_PaysItsOwnLicence()
    {
        var ctx = ExitFromWeakMinim(candidate: 59, struck: 60, reachedFrom: 62, struckLength: Crotchet,
            WeakMinimRules.PassingCrotchet);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment);
        Assert.False(Refused(charges));
        Assert.Contains(charges, c => c.RuleId == ModalRuleKeys.PassingCrotchetOnWeakMinim);
        Assert.DoesNotContain(charges, c => c.RuleId == ModalRuleKeys.PassingTone);
    }

    [Theory]
    [InlineData(62)]   // back up: the upper side of a turn
    [InlineData(57)]   // a third down
    [InlineData(60)]   // the same note again
    public void PassingCrotchet_LeftOtherwise_IsRefused(int exitTo)
    {
        var ctx = ExitFromWeakMinim(candidate: exitTo, struck: 60, reachedFrom: 62, struckLength: Crotchet,
            WeakMinimRules.PassingCrotchet);
        Assert.True(Refused(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment)));
    }

    // ── The ascending passing minim on the weak minim ────────────────────────

    [Fact]
    public void AscendingPassingMinim_WhereTheRuleRefusesIt_IsRefused()
    {
        // B3 to C4 to D4 over the held D3: the C4 a minor seventh, passing up.
        var ctx = ExitFromWeakMinim(candidate: 62, struck: 60, reachedFrom: 59, struckLength: Minim,
            WeakMinimRules.AscendingPassingMinim, withheldAtTheStrike: WeakMinimRules.AscendingPassingMinim);
        Assert.True(Refused(Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment)));
    }

    [Fact]
    public void AscendingPassingMinim_WhereTheRuleDoesNotRefuseIt_IsAPassingTone()
    {
        var ctx = ExitFromWeakMinim(candidate: 62, struck: 60, reachedFrom: 59, struckLength: Minim,
            WeakMinimRules.AscendingPassingMinim);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment);
        Assert.False(Refused(charges));
        Assert.Contains(charges, c => c.RuleId == ModalRuleKeys.PassingTone);
    }

    [Fact]
    public void DescendingPassingMinim_KeepsThePassingTonesLicence_EvenWhereTheRuleRefusesTheAscendingOne()
    {
        var ctx = ExitFromWeakMinim(candidate: 59, struck: 60, reachedFrom: 62, struckLength: Minim,
            WeakMinimRules.AscendingPassingMinim, withheldAtTheStrike: WeakMinimRules.AscendingPassingMinim);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment);
        Assert.False(Refused(charges));
        Assert.Contains(charges, c => c.RuleId == ModalRuleKeys.PassingTone);
    }

    [Fact]
    public void AscendingPassingMinim_WhereTheStyleDoesNotNameTheRule_IsAPassingToneAsBefore()
    {
        var ctx = ExitFromWeakMinim(candidate: 62, struck: 60, reachedFrom: 59, struckLength: Minim,
            WeakMinimRules.None);
        var charges = Parser.AnalyzeCharges(in ctx, TreatmentAnalysisScope.ExitTreatment);
        Assert.Contains(charges, c => c.RuleId == ModalRuleKeys.PassingTone);
    }

    // ── The exit rule asked of a written note, and the style's naming ────────

    [Fact]
    public void ExitLicence_ReadsTheWeakMinimsRulesOnlyWhereThePlaceIsGiven()
    {
        // A crotchet on the weak minim going up and on up: a passing tone where the
        // place is not given, no licence where it is and the style names the rule.
        Assert.Equal(ModalRuleKeys.PassingTone,
            GrammarParser.ExitLicence(1, 2, Crotchet, bottomRegister: false, style: null)!.Value.RuleId);
        Assert.Null(GrammarParser.ExitLicence(1, 2, Crotchet, bottomRegister: false, style: null,
            strikePlace: 2, weakMinimRules: WeakMinimRules.PassingCrotchet));
        Assert.Equal(ModalRuleKeys.PassingCrotchetOnWeakMinim,
            GrammarParser.ExitLicence(-2, -1, Crotchet, bottomRegister: false, style: null,
                strikePlace: 2, weakMinimRules: WeakMinimRules.PassingCrotchet)!.Value.RuleId);
        // The descending passing crotchet has no licence where its rule withholds it.
        Assert.Null(GrammarParser.ExitLicence(-2, -1, Crotchet, bottomRegister: false, style: null,
            strikePlace: 2, weakMinimRules: WeakMinimRules.PassingCrotchet,
            weakMinimWithheld: WeakMinimRules.PassingCrotchet));
        // A passing minim going up: a passing tone, but for the places where its rule refuses it.
        Assert.Equal(ModalRuleKeys.PassingTone,
            GrammarParser.ExitLicence(2, 2, Minim, bottomRegister: false, style: null,
                strikePlace: 2, weakMinimRules: WeakMinimRules.AscendingPassingMinim)!.Value.RuleId);
        Assert.Null(GrammarParser.ExitLicence(2, 2, Minim, bottomRegister: false, style: null,
            strikePlace: 2, weakMinimRules: WeakMinimRules.AscendingPassingMinim,
            weakMinimWithheld: WeakMinimRules.AscendingPassingMinim));
        // Off the weak minim nothing changes.
        Assert.Equal(ModalRuleKeys.PassingTone,
            GrammarParser.ExitLicence(1, 2, Crotchet, bottomRegister: false, style: null,
                strikePlace: 1, weakMinimRules: WeakMinimRules.PassingCrotchet)!.Value.RuleId);
    }

    [Fact]
    public void TheRulesAreInForceOnlyWhereTheWeightsNameThem()
    {
        Assert.Equal(WeakMinimRules.None, GrammarParser.WeakMinimRulesOf(RuleWeights.None));
        Assert.Equal(WeakMinimRules.None, GrammarParser.WeakMinimRulesOf(RuleWeights.AllMax()));
        var palestrina = new RuleWeights(StyleSettingsPresets.ReferencePalestrinaBag);
        Assert.Equal(
            WeakMinimRules.ConsonantFourth | WeakMinimRules.PassingCrotchet | WeakMinimRules.AscendingPassingMinim,
            GrammarParser.WeakMinimRulesOf(palestrina));
        // A rule the style refuses outright is not in force.
        var refusing = new RuleWeights(StyleSettingsPresets.ReferencePalestrinaBag,
            new HashSet<string> { ModalRuleKeys.ConsonantFourth });
        Assert.Equal(WeakMinimRules.PassingCrotchet | WeakMinimRules.AscendingPassingMinim,
            GrammarParser.WeakMinimRulesOf(refusing));
        // The weight of each row is the share of weak minims where its device is withheld.
        Assert.Equal(0.75, GrammarParser.WithheldShare(
            palestrina.With(ModalRuleKeys.ConsonantFourth, 75), ModalRuleKeys.ConsonantFourth));
        Assert.Equal(1.0, GrammarParser.WithheldShare(
            palestrina.With(ModalRuleKeys.ConsonantFourth, 250), ModalRuleKeys.ConsonantFourth));
    }
}
