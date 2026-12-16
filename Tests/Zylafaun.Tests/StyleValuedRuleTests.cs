using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// The style-valued rules wired 2026-07-27 (DIATONIC_MODALITY_STYLE_SETTINGS
/// wiring debt): stepwise-preference, leap-recovery, avoid-harmonic-tritone,
/// mi-contra-fa, limit-parallel-imperfects. The load-bearing property in every
/// test pair: the rule charges ONLY when the weight bag names it explicitly —
/// a bag without the key (every agent and stored audit that predates these
/// rules) scores byte-identically to the pre-wiring build.
/// </summary>
public class StyleValuedRuleTests
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static CandidateContext Ctx(
        int cf, int candidate, int? prevCf = null, int? prevFree = null,
        int? prevPrev = null, bool freeIsUpper = true) => new(
        CfPitch: cf, CandidatePitch: candidate,
        PrevCfPitch: prevCf, PrevFreePitch: prevFree,
        FreeIsUpper: freeIsUpper, IsFirst: false, IsLast: false, IsPenultimate: false,
        Mode: DDorian(), PrevPrevFreePitch: prevPrev);

    private static readonly ModalRuleset Ruleset = new(new GrammarParser(IntervalTables.Renaissance));

    private static RuleWeights Valued(string ruleId, double weight = 50) =>
        new(new Dictionary<string, double> { [ruleId] = weight });

    private static bool Charged(in CandidateContext ctx, RuleWeights weights, string ruleId) =>
        Ruleset.Score(in ctx, weights).Violations.Any(v => v.RuleId == ruleId);

    [Fact]
    public void StepwisePreference_ChargesALeap_OnlyWhenValued()
    {
        // D–A leap over static cantus: a fifth up (consonant vertical at A).
        var ctx = Ctx(cf: 50, candidate: 69, prevCf: 50, prevFree: 62);
        Assert.True(Charged(in ctx, Valued(ModalRuleKeys.StepwisePreference), ModalRuleKeys.StepwisePreference));
        Assert.False(Charged(in ctx, RuleWeights.None, ModalRuleKeys.StepwisePreference));
        // A step never charges, valued or not.
        var step = Ctx(cf: 50, candidate: 64, prevCf: 50, prevFree: 62);
        Assert.False(Charged(in step, Valued(ModalRuleKeys.StepwisePreference), ModalRuleKeys.StepwisePreference));
    }

    [Fact]
    public void LeapRecovery_ChargesContinuationAfterALeap_OnlyWhenValued()
    {
        // Two back: D (62) leapt up to A (69); now continuing UP to B (71).
        var unrecovered = Ctx(cf: 50, candidate: 71, prevCf: 50, prevFree: 69, prevPrev: 62);
        Assert.True(Charged(in unrecovered, Valued(ModalRuleKeys.LeapRecovery), ModalRuleKeys.LeapRecovery));
        Assert.False(Charged(in unrecovered, RuleWeights.None, ModalRuleKeys.LeapRecovery));

        // The classic recovery — step back DOWN after the leap — never charges.
        var recovered = Ctx(cf: 50, candidate: 67, prevCf: 50, prevFree: 69, prevPrev: 62);
        Assert.False(Charged(in recovered, Valued(ModalRuleKeys.LeapRecovery), ModalRuleKeys.LeapRecovery));
    }

    [Fact]
    public void AvoidHarmonicTritone_ChargesTheVertical_OnlyWhenValued()
    {
        // F over B: the harmonic tritone (6 semitones).
        var ctx = Ctx(cf: 59, candidate: 65, prevCf: 57, prevFree: 64);
        Assert.True(Charged(in ctx, Valued(ModalRuleKeys.AvoidHarmonicTritone), ModalRuleKeys.AvoidHarmonicTritone));
        Assert.False(Charged(in ctx, RuleWeights.None, ModalRuleKeys.AvoidHarmonicTritone));
    }

    [Fact]
    public void MiContraFa_ChargesTheCrossRelation_OnlyWhenValued()
    {
        // The other voice sounded B (71) at the previous onset; this voice now
        // takes F (65) — the cross tritone relation, no simultaneous tritone.
        var ctx = Ctx(cf: 67, candidate: 65, prevCf: 71, prevFree: 64);
        Assert.True(Charged(in ctx, Valued(ModalRuleKeys.MiContraFa), ModalRuleKeys.MiContraFa));
        Assert.False(Charged(in ctx, RuleWeights.None, ModalRuleKeys.MiContraFa));
    }

    [Fact]
    public void LimitParallelImperfects_ChargesSameFamilyParallels_OnlyWhenValued()
    {
        // Thirds moving up in similar motion: C–E then D–F (major then minor
        // third — one FAMILY, so the diatonic chain still counts as parallel).
        var ctx = Ctx(cf: 62, candidate: 65, prevCf: 60, prevFree: 64);
        Assert.True(Charged(in ctx, Valued(ModalRuleKeys.LimitParallelImperfects), ModalRuleKeys.LimitParallelImperfects));
        Assert.False(Charged(in ctx, RuleWeights.None, ModalRuleKeys.LimitParallelImperfects));

        // A third moving to a SIXTH in similar motion is not a parallel pair.
        var crossFamily = Ctx(cf: 62, candidate: 71, prevCf: 60, prevFree: 64);
        Assert.False(Charged(in crossFamily, Valued(ModalRuleKeys.LimitParallelImperfects), ModalRuleKeys.LimitParallelImperfects));
    }

    [Fact]
    public void ValuedAtZero_IsSilent()
    {
        // 0 = rule off, the same reading every slider has.
        var ctx = Ctx(cf: 50, candidate: 69, prevCf: 50, prevFree: 62);
        Assert.False(Charged(in ctx, Valued(ModalRuleKeys.StepwisePreference, 0), ModalRuleKeys.StepwisePreference));
    }
}
