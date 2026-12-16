using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The treatment-grammar dissonance judgment (ISS-100): device licenses charged
/// at cost-of-use, constraint penalties on preparation/resolution, and the
/// unlicensed-dissonance master rule superseding the blunt downbeat rule when
/// this judge is configured. All scenarios drive ModalRuleset.Score directly
/// with hand-built contexts (including weak positions the 1:1 engine cannot
/// produce yet); the species-table path is pinned unchanged.
/// </summary>
public class TreatmentGrammarTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static ModalRuleset TreatmentRuleset() =>
        new(new GrammarParser(IntervalTables.Renaissance));

    /// <summary>Interior-onset context builder (never first/last).</summary>
    private static CandidateContext Ctx(
        int cf, int candidate, int? prevCf = null, int? prevFree = null,
        bool freeIsUpper = true, bool strong = true, int? prevPrev = null,
        int? nextCf = null, bool firstSpecies = false) =>
        new(
            CfPitch: cf,
            CandidatePitch: candidate,
            PrevCfPitch: prevCf,
            PrevFreePitch: prevFree,
            FreeIsUpper: freeIsUpper,
            IsFirst: false,
            IsLast: false,
            IsPenultimate: false,
            Mode: DDorian(),
            IsStrongPosition: strong,
            PrevPrevFreePitch: prevPrev,
            NextCfPitch: nextCf,
            IsFirstSpecies: firstSpecies);

    private static bool Has(RuleAssessment a, string ruleId) =>
        a.Violations.Any(v => v.RuleId == ruleId);

    // ── Registry & classification ─────────────────────────────────────────────

    [Fact]
    public void Registry_OffersTheGrammarParser()
    {
        var judge = DissonanceMethods.ById(GrammarParser.Id);
        Assert.NotNull(judge);
        Assert.IsType<GrammarParser>(judge);
    }

    [Fact]
    public void SonorityClassification_MatchesTheSpeciesTable()
    {
        // The SOUND of an interval does not change under the treatment judge —
        // only its legality does.
        var judge = new GrammarParser(IntervalTables.Renaissance);
        for (int interval = 0; interval <= 24; interval++)
        {
            var ctx = Ctx(cf: 60, candidate: 60 + interval);
            Assert.Equal(IntervalTables.Renaissance.Classify(interval), judge.Classify(in ctx));
        }
    }

    // ── Suspension strikes: licensed by subtype ───────────────────────────────

    [Fact]
    public void Suspension43_HeldPreparedStrike_IsLicensedNotUnlicensed()
    {
        // G held over C→D: prep G/C = P5 (consonant), strike G/D = 4th (dissonant).
        var a = TreatmentRuleset().Score(
            Ctx(cf: 62, candidate: 67, prevCf: 60, prevFree: 67), RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.Suspension43));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
        Assert.False(Has(a, ModalRuleKeys.SuspensionPreparation));
    }

    // ── First species: every license refused (ISS-127 fix (a), ruling D70) ────

    [Fact]
    public void FirstSpecies_HeldPreparedStrike_LicenseRefusedNotSold()
    {
        // The exact context the 4-3 suspension test licenses — but marked 1:1.
        // No rhythmic differentiation exists to prepare or resolve a suspension,
        // so the held strike is just a dissonant vertical: unlicensed.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 62, candidate: 67, prevCf: 60, prevFree: 67, firstSpecies: true),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.UnlicensedDissonance));
        Assert.False(Has(a, ModalRuleKeys.Suspension43));
    }

    [Fact]
    public void FirstSpecies_ConsonantExitFromDissonance_NotBilledAgainAtTheExit()
    {
        // The passing-tone exit context (dissonance left by step onto a fifth) —
        // marked 1:1. The previous vertical was billed unlicensed at its own
        // onset; the exit identifies no device and adds no second charge.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 67, prevCf: 60, prevFree: 65, prevPrev: 64,
                firstSpecies: true),
            RuleWeights.None);

        Assert.False(Has(a, ModalRuleKeys.PassingTone));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void FirstSpecies_ConsonantVertical_ChargesNothing()
    {
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 67, prevCf: 62, prevFree: 65, firstSpecies: true),
            RuleWeights.None);

        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void FirstSpecies_TechnicianOverload_ForwardsTheFlag()
    {
        // Same held strike through the convenience overload with
        // isFirstSpecies: true — the flag must reach the grammar.
        var technician = new CounterpointTechnician(TreatmentRuleset());
        var verdict = technician.Assess(
            candidatePitch: 67, cfPitch: 62, prevCfPitch: 60, prevFreePitch: 67,
            freeIsUpper: true, isFirst: false, isLast: false, isPenultimate: false,
            mode: DDorian(), weights: RuleWeights.None,
            isFirstSpecies: true);

        Assert.Contains(verdict.Violations, v => v.RuleId == ModalRuleKeys.UnlicensedDissonance);
        Assert.DoesNotContain(verdict.Violations, v => v.RuleId == ModalRuleKeys.Suspension43);
    }

    [Fact]
    public void Suspension76_StrikeIntervalOfASeventh_PicksThe76Subtype()
    {
        // G held over G→A: prep = octave, strike G/A(57) = minor 7th above the bass...
        // 67-57 = 10 semitones = the 7th: the 7-6 suspension.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 57, candidate: 67, prevCf: 55, prevFree: 67), RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.Suspension76));
        Assert.False(Has(a, ModalRuleKeys.Suspension43));
    }

    [Fact]
    public void Suspension23_FreeVoiceBelow_PicksTheBassSubtype()
    {
        // Free voice UNDER the given line: G held while the upper voice moves E→A;
        // strike A/G = 2 semitones = the 2nd against the lowest voice (2-3).
        var a = TreatmentRuleset().Score(
            Ctx(cf: 69, candidate: 67, prevCf: 64, prevFree: 67, freeIsUpper: false),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.Suspension23));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void UnpreparedStrongDissonance_ChargesTheMasterRule()
    {
        // Dissonance struck in motion (not held) on a strong position.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 62, candidate: 67, prevCf: 60, prevFree: 65), RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.UnlicensedDissonance));
        Assert.False(Has(a, ModalRuleKeys.Suspension43));
    }

    // ── The strike license's resolution lookahead (ISS-119, ruled 2026-07-26) ─

    [Fact]
    public void SuspensionStrike_NoConsonantResolutionAhead_LicenseRefused()
    {
        // G held over C→D (a 4-3 strike), but the NEXT given note returns to C:
        // both down-by-step resolutions (F#=tritone, F=fourth against C) are
        // dissonant — the license is refused and the master rule bills it.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 62, candidate: 67, prevCf: 60, prevFree: 67, nextCf: 60),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.UnlicensedDissonance));
        Assert.False(Has(a, ModalRuleKeys.Suspension43));
    }

    [Fact]
    public void SuspensionStrike_ConsonantResolutionAhead_LicenseGranted()
    {
        // Same strike, but the next given note holds on D: F(65)/D(62) is a
        // minor third — a consonant resolution exists, so the license stands.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 62, candidate: 67, prevCf: 60, prevFree: 67, nextCf: 62),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.Suspension43));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void SuspensionStrike_UnknownNextCf_LicenseGrantedAsBefore()
    {
        // A caller that cannot look ahead (NextCfPitch null) keeps the prior
        // behavior: the strike takes its license.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 62, candidate: 67, prevCf: 60, prevFree: 67, nextCf: null),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.Suspension43));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    // ── Resolution obligations ────────────────────────────────────────────────

    [Fact]
    public void SuspensionResolution_DownByStep_IsFree()
    {
        // Previous onset was a held strike (prevPrev == prevFree, prev pair
        // dissonant); resolving down a whole step to a consonance charges nothing.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 57, candidate: 65, prevCf: 62, prevFree: 67, prevPrev: 67),
            RuleWeights.None);

        Assert.False(Has(a, ModalRuleKeys.ResolutionDownByStep));
        Assert.False(Has(a, ModalRuleKeys.ResolutionImmediacy));
    }

    [Fact]
    public void SuspensionResolution_Upward_IsCharged()
    {
        var a = TreatmentRuleset().Score(
            Ctx(cf: 57, candidate: 69, prevCf: 62, prevFree: 67, prevPrev: 67),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.ResolutionDownByStep));
    }

    [Fact]
    public void SuspensionResolution_Delayed_ChargesImmediacy()
    {
        // Still holding the dissonant pitch (now consonant against the new CF
        // note): the resolution is late.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 67, prevCf: 62, prevFree: 67, prevPrev: 67),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.ResolutionImmediacy));
    }

    // ── Weak-position devices: identity revealed at the exit ──────────────────

    [Fact]
    public void WeakStepwiseDissonance_ChargesNothingAtEntry()
    {
        // E→F over C: the F is dissonant... F(65)/C(60) = 4th. Weak, entered by
        // step — judgment deferred to the exit.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 65, prevCf: 60, prevFree: 64, strong: false, prevPrev: 62),
            RuleWeights.None);

        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
        Assert.False(Has(a, ModalRuleKeys.PassingTone));
    }

    [Fact]
    public void PassingTone_StepThrough_LicensedAtTheExit()
    {
        // Previous onset: F(65)/C(60) dissonant, entered by step from E(64);
        // now stepping ON to G(67) over C — a passing tone, charged here.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 67, prevCf: 60, prevFree: 65, prevPrev: 64),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.PassingTone));
        Assert.False(Has(a, ModalRuleKeys.NeighborTone));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void NeighborTone_StepwiseReturn_LicensedAtTheExit()
    {
        // Entered F from E, returning to E: a neighbor, not a passing tone.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 64, prevCf: 60, prevFree: 65, prevPrev: 64),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.NeighborTone));
        Assert.False(Has(a, ModalRuleKeys.PassingTone));
    }

    [Fact]
    public void Cambiata_ThirdDownFromStepwiseDissonance_IsLicensed()
    {
        // G→F over C (dissonant, step down in), then the leap of a third down to
        // D over B-flat-free harmony: the cambiata's signature exit.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 58, candidate: 62, prevCf: 60, prevFree: 65, prevPrev: 67),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.Cambiata));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void WeakDissonanceLeftByLeap_IsUnlicensed()
    {
        // Dissonance entered by step but abandoned by an upward leap of a fourth.
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 71, prevCf: 60, prevFree: 65, prevPrev: 64),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void WeakDissonanceEnteredByLeap_IsUnlicensedAtEntry()
    {
        var a = TreatmentRuleset().Score(
            Ctx(cf: 60, candidate: 65, prevCf: 60, prevFree: 60, strong: false),
            RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    // ── The license scale: 0 = free, 100 = effectively banned ────────────────

    [Fact]
    public void LicenseWeight_ScalesTheCostOfUse()
    {
        var passingCtx = Ctx(cf: 60, candidate: 67, prevCf: 60, prevFree: 65, prevPrev: 64);
        var ruleset = TreatmentRuleset();

        double free = ruleset.Score(passingCtx, RuleWeights.None.With(ModalRuleKeys.PassingTone, 0)).TotalPenalty;
        double dear = ruleset.Score(passingCtx, RuleWeights.None.With(ModalRuleKeys.PassingTone, 100)).TotalPenalty;

        Assert.True(dear > free + 1.0,
            $"banning the device should cost decisively more (free={free}, banned={dear})");
    }

    // ── Boundary dissonance: unlicensable, billed by the master rule ──────────

    [Fact]
    public void BoundaryDissonance_AtTheLastOnset_ChargesTheMasterRule()
    {
        // A suspension struck on the last onset has no onset left to resolve
        // into — no device can license a phrase-close dissonance. Without this
        // charge, end-perfect grades a tritone the same as a third.
        var ctx = new CandidateContext(
            CfPitch: 62, CandidatePitch: 67, PrevCfPitch: 60, PrevFreePitch: 67,
            FreeIsUpper: true, IsFirst: false, IsLast: true, IsPenultimate: false,
            Mode: DDorian(), IsStrongPosition: true, PrevPrevFreePitch: 65);
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void BoundaryConsonance_AtTheLastOnset_IsNotDoubleBilled()
    {
        // An imperfect consonance at the close stays solely under end-perfect.
        var ctx = new CandidateContext(
            CfPitch: 62, CandidatePitch: 66, PrevCfPitch: 60, PrevFreePitch: 67,
            FreeIsUpper: true, IsFirst: false, IsLast: true, IsPenultimate: false,
            Mode: DDorian(), IsStrongPosition: true, PrevPrevFreePitch: 65);
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
        Assert.True(Has(a, ModalRuleKeys.EndPerfect));
    }

    // ── The technician's convenience overload carries the two-back pitch ──────

    [Fact]
    public void TechnicianConvenienceOverload_ForwardsPrevPrev_SoResolutionRulesFire()
    {
        // The IdiotCaller path goes through this overload; before 2026-07-24 it
        // dropped PrevPrevFreePitch, so a held suspension strike could never be
        // billed its resolution obligation (the unresolved-fake-suspension defect).
        var tech = new CounterpointTechnician(TreatmentRuleset());
        var verdict = tech.Assess(
            candidatePitch: 69, cfPitch: 57, prevCfPitch: 62, prevFreePitch: 67,
            freeIsUpper: true, isFirst: false, isLast: false, isPenultimate: false,
            mode: DDorian(), weights: RuleWeights.None, prevPrevFreePitch: 67);

        Assert.Contains(verdict.Violations, v => v.RuleId == ModalRuleKeys.ResolutionDownByStep);
    }

    // ── The species-table path is untouched ───────────────────────────────────

    [Fact]
    public void SimpleLookup_KeepsTheDownbeatRule()
    {
        var legacy = new ModalRuleset(); // default: species table
        var a = legacy.Score(
            Ctx(cf: 62, candidate: 67, prevCf: 60, prevFree: 65), RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.ConsonantDownbeat));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    // ── Florid conditions (2026-08-02): chains and preparation duration ───────

    [Fact]
    public void ConsecutiveDissonances_OnAFloridContext_ChargeTheChainRule()
    {
        // D over C (dissonant) followed by another dissonance in the same
        // voice: a weak passing entry, stepwise, but the SECOND dissonant
        // onset in a row — the chain link is priced.
        var ctx = Ctx(cf: 60, candidate: 65, prevCf: 60, prevFree: 62,
                      strong: false, prevPrev: 64) with
        { SubdivisionCount = 4, SubdivisionIndex = 1 };
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.SuspensionChains));
    }

    [Fact]
    public void ConsecutiveDissonances_WithoutTheFloridFields_ChargeNoChain()
    {
        // The identical musical situation from a caller with no rhythm grid
        // (technician, florid organum): byte-identity by construction — the
        // chain rule stays silent.
        var ctx = Ctx(cf: 60, candidate: 65, prevCf: 60, prevFree: 62,
                      strong: false, prevPrev: 64);
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.False(Has(a, ModalRuleKeys.SuspensionChains));
    }

    [Fact]
    public void SuspensionStrike_PreparedShorterThanTheStrike_ChargesDissonanceDuration()
    {
        // A held pitch struck dissonant on the strong position (7th above the
        // cantus = the 7-6 suspension), but the preparation lasted only a
        // quarter of the strike's length: Jeppesen's duration rule bills it.
        var strike = Ctx(cf: 62, candidate: 72, prevCf: 60, prevFree: 72,
                         strong: true, prevPrev: 74) with
        {
            SubdivisionCount = 1,
            SubdivisionIndex = 0,
            CandidateDurationChronons = 480,
            PrevOwnDurationChronons = 120,
        };
        var a = TreatmentRuleset().Score(strike, RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.DissonanceDuration));

        // The classic shape — preparation as long as the strike — pays only
        // the license.
        var classic = strike with { PrevOwnDurationChronons = 480 };
        var b = TreatmentRuleset().Score(classic, RuleWeights.None);

        Assert.False(Has(b, ModalRuleKeys.DissonanceDuration));
        Assert.True(Has(b, ModalRuleKeys.Suspension76));
    }

    // ── Florid melodic discipline (2026-08-02) ────────────────────────────────

    [Fact]
    public void ImmediateRepetition_OnAFloridContext_IsCharged_AndFreeElsewhere()
    {
        // E over C repeated: consonant, so no dissonance machinery — the
        // repetition rule alone. Florid context charges it; the identical
        // context without the grid fields (or in first species) stays free.
        var floridRepeat = Ctx(cf: 60, candidate: 64, prevCf: 60, prevFree: 64) with
        { SubdivisionCount = 2, SubdivisionIndex = 1 };
        var legacyRepeat = Ctx(cf: 60, candidate: 64, prevCf: 60, prevFree: 64);

        Assert.True(Has(TreatmentRuleset().Score(floridRepeat, RuleWeights.None),
            ModalRuleKeys.AvoidImmediateRepetition));
        Assert.False(Has(TreatmentRuleset().Score(legacyRepeat, RuleWeights.None),
            ModalRuleKeys.AvoidImmediateRepetition));
    }

    [Fact]
    public void RepeatedStrike_OfAHeldSuspension_PaysNoRepetitionCharge()
    {
        // The suspension mechanism IS a repetition (preparation re-struck
        // dissonant on the strong position) — the repetition rule must not
        // tax the style's crown device.
        var strike = Ctx(cf: 62, candidate: 72, prevCf: 60, prevFree: 72,
                         strong: true, prevPrev: 74) with
        { SubdivisionCount = 1, SubdivisionIndex = 0 };
        var a = TreatmentRuleset().Score(strike, RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.Suspension76));
        Assert.False(Has(a, ModalRuleKeys.AvoidImmediateRepetition));
    }

    [Fact]
    public void FloridLeapVocabulary_ThirdsCheap_SeventhsProhibitive()
    {
        // A consonant third-skip must undercut even a passing dissonance's
        // total price under the florid vocabulary (the measured inversion:
        // 0.4 per third vs 0.05 per dissonance produced step-mush that
        // sprayed dissonance). Sevenths price out entirely.
        RuleAssessment Score(int prevFree, int candidate) =>
            TreatmentRuleset().Score(
                Ctx(cf: 57, candidate: candidate, prevCf: 57, prevFree: prevFree,
                    strong: false) with
                { SubdivisionCount = 4, SubdivisionIndex = 1 }, RuleWeights.None);

        double third = Score(69, 72).TotalPenalty;    // A4→C5 over A3: consonant skip
        Assert.True(third < 0.2, $"a consonant third should be cheap (got {third})");

        var seventhLeap = TreatmentRuleset().Score(
            Ctx(cf: 57, candidate: 71, prevCf: 57, prevFree: 61, strong: false) with
            { SubdivisionCount = 4, SubdivisionIndex = 1 }, RuleWeights.None);
        Assert.Contains(seventhLeap.Violations,
            v => v.RuleId == ModalRuleKeys.MaxLeap && v.Detail.Contains("10 semitones"));
        Assert.True(seventhLeap.TotalPenalty >= 2.0,
            $"a melodic seventh should be priced out (got {seventhLeap.TotalPenalty})");
    }

    [Fact]
    public void FloridContext_SkipsThePairBlindSpacingCharge()
    {
        // The classic modal rule (2026-08-02): florid contexts hand spacing to
        // the engine's adjacency-aware form; the pair-blind charge here would
        // bill the outer pair even with a voice standing between. Non-florid
        // contexts keep it.
        var wide = Ctx(cf: 48, candidate: 72, prevCf: 48, prevFree: 71);
        Assert.True(Has(TreatmentRuleset().Score(wide, RuleWeights.None),
            ModalRuleKeys.SpacingLimit));

        var floridWide = wide with { SubdivisionCount = 2, SubdivisionIndex = 1 };
        Assert.False(Has(TreatmentRuleset().Score(floridWide, RuleWeights.None),
            ModalRuleKeys.SpacingLimit));
    }

    // ── The historical-rules-corpus audit corrections (2026-08-03, C13) ──────

    [Fact]
    public void StepwiseExit_AgainstTheEntryDirection_IsTheEscapeFigure()
    {
        // Entered up by step onto a weak dissonance (F over C, a fourth),
        // left down by step WITHOUT returning to the origin: corpus II.13.C —
        // that is not a passing tone; it is the escape figure, licensed
        // separately and dearer.
        var ctx = Ctx(cf: 60, candidate: 63, prevCf: 60, prevFree: 65,
                      strong: false, prevPrev: 64);
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.EscapeTone));
        Assert.False(Has(a, ModalRuleKeys.PassingTone));
    }

    [Fact]
    public void StepwiseExit_InTheEntryDirection_StaysAPassingTone()
    {
        // The same weak dissonance continued by step in the SAME direction:
        // the ordinary passing tone, at passing prices.
        var ctx = Ctx(cf: 60, candidate: 67, prevCf: 60, prevFree: 65,
                      strong: false, prevPrev: 64);
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.True(Has(a, ModalRuleKeys.PassingTone));
        Assert.False(Has(a, ModalRuleKeys.EscapeTone));
    }

    [Fact]
    public void LeapEnteredDissonance_ChargesNothingAtItsExit()
    {
        // A leap onto a weak dissonance was billed unlicensed at its own
        // onset; classifying its stepwise exit as a license would misprice
        // the figure, and billing it unlicensed again would charge one
        // vertical twice. The exit is silent.
        var ctx = Ctx(cf: 60, candidate: 64, prevCf: 60, prevFree: 65,
                      strong: false, prevPrev: 60);
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.False(Has(a, ModalRuleKeys.PassingTone));
        Assert.False(Has(a, ModalRuleKeys.EscapeTone));
        Assert.False(Has(a, ModalRuleKeys.UnlicensedDissonance));
    }

    [Fact]
    public void SimilarMotionIntoAPerfect_WithTheUpperVoiceLeaping_ChargesHiddenPerfects()
    {
        // Corpus II.13.A.6 [T/R]: a sixth moving by similar motion onto an
        // octave, the upper (free) voice leaping — hidden perfects. The row is
        // style-valued: it charges only when the bag names it.
        var ctx = Ctx(cf: 62, candidate: 74, prevCf: 60, prevFree: 69);
        var named = RuleWeights.None.With(ModalRuleKeys.HiddenPerfects, 60);

        Assert.True(Has(TreatmentRuleset().Score(ctx, named),
            ModalRuleKeys.HiddenPerfects));
        Assert.False(Has(TreatmentRuleset().Score(ctx, RuleWeights.None),
            ModalRuleKeys.HiddenPerfects));
    }

    [Fact]
    public void SimilarMotionIntoAPerfect_WithTheUpperVoiceStepping_IsAllowed()
    {
        // The classic allowance: the pair's upper voice moving by step waives
        // the hidden-perfects charge.
        var ctx = Ctx(cf: 62, candidate: 74, prevCf: 60, prevFree: 73);
        var named = RuleWeights.None.With(ModalRuleKeys.HiddenPerfects, 60);

        Assert.False(Has(TreatmentRuleset().Score(ctx, named),
            ModalRuleKeys.HiddenPerfects));
    }

    // ── The three-note cadence figure (ruling C14.3, 2026-08-03) ─────────────

    [Fact]
    public void FinalApproachedByRepetition_ChargesTheCadenceRule()
    {
        // 23 of 64 measured voice-cadences arrived by re-striking the tone.
        // The final must be reached BY STEP; a repetition now charges.
        var ctx = Ctx(cf: 62, candidate: 74, prevCf: 64, prevFree: 74)
            with { IsLast = true };
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.Contains(a.Violations, v =>
            v.RuleId == ModalRuleKeys.StepwiseCadenceApproach
            && v.Detail.Contains("repetition"));
    }

    [Fact]
    public void PenultimateReachedByLeap_ChargesTheCadenceRule()
    {
        // His amendment: three notes judge the close. A leap INTO the
        // penultimate charges even when the final itself is reached by step.
        var ctx = Ctx(cf: 62, candidate: 74, prevCf: 64, prevFree: 73, prevPrev: 67)
            with { IsLast = true };
        var a = TreatmentRuleset().Score(ctx, RuleWeights.None);

        Assert.Contains(a.Violations, v =>
            v.RuleId == ModalRuleKeys.StepwiseCadenceApproach
            && v.Detail.Contains("penultimate reached by leap"));
    }

    // ── Ruling C18.2 (2026-08-03): the cadence roles split ───────────────────

    [Fact]
    public void BottomVoiceFallingFifthClose_IsLicensed()
    {
        // The clausula basizans: the bottom-register voice closing by a
        // falling fifth (or rising fourth) onto the final charges nothing.
        var falling = Ctx(cf: 62, candidate: 38, prevCf: 64, prevFree: 45, freeIsUpper: false)
            with { IsLast = true, FreeIsBottomRegister = true };
        Assert.False(Has(TreatmentRuleset().Score(falling, RuleWeights.None),
            ModalRuleKeys.StepwiseCadenceApproach));

        var rising = Ctx(cf: 62, candidate: 50, prevCf: 64, prevFree: 45, freeIsUpper: false)
            with { IsLast = true, FreeIsBottomRegister = true };
        Assert.False(Has(TreatmentRuleset().Score(rising, RuleWeights.None),
            ModalRuleKeys.StepwiseCadenceApproach));
    }

    [Fact]
    public void BottomVoiceOtherLeapClose_StillCharges()
    {
        // The license is exactly the fifth-down/fourth-up pair: a bass close
        // by a falling fourth still charges.
        var ctx = Ctx(cf: 62, candidate: 45, prevCf: 64, prevFree: 50, freeIsUpper: false)
            with { IsLast = true, FreeIsBottomRegister = true };
        Assert.Contains(TreatmentRuleset().Score(ctx, RuleWeights.None).Violations, v =>
            v.RuleId == ModalRuleKeys.StepwiseCadenceApproach
            && v.Detail.Contains("leap"));
    }

    [Fact]
    public void UpperVoiceFallingFifthClose_StillCharges()
    {
        // The basizans license belongs to the bottom register alone.
        var ctx = Ctx(cf: 62, candidate: 67, prevCf: 64, prevFree: 74)
            with { IsLast = true };
        Assert.Contains(TreatmentRuleset().Score(ctx, RuleWeights.None).Violations, v =>
            v.RuleId == ModalRuleKeys.StepwiseCadenceApproach
            && v.Detail.Contains("leap"));
    }

    // ── Ruling C18.1 (2026-08-03): the ficta license corrections ─────────────

    [Fact]
    public void FictaForgiveness_TargetsTheLocalClosingTone()
    {
        // A phrase closing on A (69) forgives G# (68) at the penultimate —
        // the local subsemitonium, not the mode final's C#.
        var gSharp = Ctx(cf: 69, candidate: 68, prevCf: 71, prevFree: 69)
            with { IsPenultimate = true, PhraseFinalPitch = 69 };
        Assert.False(Has(TreatmentRuleset().Score(gSharp, RuleWeights.None),
            ModalRuleKeys.ModeMembership));

        // C# (61) at that same A-final phrase is NOT the local leading tone
        // and is charged as out-of-mode.
        var cSharp = Ctx(cf: 69, candidate: 61, prevCf: 71, prevFree: 62)
            with { IsPenultimate = true, PhraseFinalPitch = 69 };
        Assert.True(Has(TreatmentRuleset().Score(cSharp, RuleWeights.None),
            ModalRuleKeys.ModeMembership));
    }

    [Fact]
    public void FictaForgiveness_NeverAtTheArrival_NeverInTheBottomVoice()
    {
        // The subsemitonium is an approach tone: at the LAST onset (the
        // arrival) the out-of-mode tone is charged even when it is the
        // leading tone to the close.
        var arrival = Ctx(cf: 62, candidate: 61, prevCf: 64, prevFree: 62)
            with { IsLast = true, PhraseFinalPitch = 62 };
        Assert.True(Has(TreatmentRuleset().Score(arrival, RuleWeights.None),
            ModalRuleKeys.ModeMembership));

        // And the bottom-register voice carries no leading tone at all.
        var bottom = Ctx(cf: 62, candidate: 61, prevCf: 64, prevFree: 62, freeIsUpper: false)
            with { IsPenultimate = true, PhraseFinalPitch = 62, FreeIsBottomRegister = true };
        Assert.True(Has(TreatmentRuleset().Score(bottom, RuleWeights.None),
            ModalRuleKeys.ModeMembership));
    }

    [Fact]
    public void ClassicThreeNoteClose_ChargesNoCadenceRule()
    {
        // Step into the penultimate, step onto the final: the clausula shape.
        // The preparation (repetition into the penultimate) is equally free.
        var stepped = Ctx(cf: 62, candidate: 74, prevCf: 64, prevFree: 73, prevPrev: 72)
            with { IsLast = true };
        Assert.False(Has(TreatmentRuleset().Score(stepped, RuleWeights.None),
            ModalRuleKeys.StepwiseCadenceApproach));

        var prepared = Ctx(cf: 62, candidate: 74, prevCf: 64, prevFree: 73, prevPrev: 73)
            with { IsLast = true };
        Assert.False(Has(TreatmentRuleset().Score(prepared, RuleWeights.None),
            ModalRuleKeys.StepwiseCadenceApproach));
    }
}
