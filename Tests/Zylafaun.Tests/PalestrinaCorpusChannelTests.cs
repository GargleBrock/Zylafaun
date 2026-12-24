using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// C25 Phase 2 (2026-08-06): the corpus-grounded channels — the weak-minim
// struck-dissonance row, the bass's separate melodic budget, and the style
// profile blocks on the Palestrina-family presets. Every test pins BOTH sides
// of a channel: that it engages with the profile/bag present, and that its
// absence leaves the pre-existing behavior exactly alone.
// ─────────────────────────────────────────────────────────────────────────────
public class PalestrinaCorpusChannelTests
{
    private static readonly ModeContext Dorian = new(
        Finalis: 62,
        PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11),
        AllowFicta: true); // D dorian on the white keys

    private static RuleWeights Valued(string ruleId, double weight = 90)
        => RuleWeights.None.With(ruleId, weight);

    /// <summary>A florid-grid context: candidate D5 (74) a whole step over the
    /// held C5-vs-CF... candidate forms a dissonance (M2) against CfPitch 72.
    /// Shape fields say which attack of which subdivision this is.</summary>
    private static CandidateContext FloridDissonantContext(
        int subdivisionCount, int subdivisionIndex, bool isStrong,
        MelodicProfile? melodic = null, bool bottomRegister = false)
        => new(
            CfPitch: 72, CandidatePitch: 74,       // major second: dissonant
            PrevCfPitch: 72, PrevFreePitch: 73,    // stepwise entry (73 → 74)
            FreeIsUpper: true,
            IsFirst: false, IsLast: false, IsPenultimate: false,
            Mode: Dorian,
            IsStrongPosition: isStrong,
            PrevPrevFreePitch: 71,
            IsFirstSpecies: false,
            SubdivisionCount: subdivisionCount,
            SubdivisionIndex: subdivisionIndex,
            FreeIsBottomRegister: bottomRegister,
            MelodicStyle: melodic);

    private static bool Charged(in CandidateContext ctx, RuleWeights weights, string ruleId)
    {
        var ruleset = new ModalRuleset(new GrammarParser(IntervalTables.Renaissance));
        return ruleset.Score(in ctx, weights).Violations.Any(v => v.RuleId == ruleId);
    }

    // ── The weak-minim row (C25.5) ───────────────────────────────────────────

    [Fact]
    public void WeakMinimRow_SitsInBaselineR_NearTheTopOfTheScale()
    {
        Assert.Equal(90,
            StyleSettingsPresets.ReferenceBaselineR[ModalRuleKeys.WeakBeatStruckDissonance]);
        Assert.False(StyleSettingsPresets.ReferenceBaselineM
            .ContainsKey(ModalRuleKeys.WeakBeatStruckDissonance));
        Assert.Contains(ModalRuleKeys.WeakBeatStruckDissonance,
            ModalRuleKeys.ExplicitlyValuedOnly);
        Assert.DoesNotContain(ModalRuleKeys.WeakBeatStruckDissonance, ModalRuleKeys.All);
    }

    [Fact]
    public void WeakMinimStrike_TwoMinimShapeSecondAttack_ChargedOnlyWhenValued()
    {
        // TwoNotes second attack = the weak minim (grid marks it weak).
        var ctx = FloridDissonantContext(subdivisionCount: 2, subdivisionIndex: 1, isStrong: false);
        Assert.True(Charged(in ctx, Valued(ModalRuleKeys.WeakBeatStruckDissonance),
            ModalRuleKeys.WeakBeatStruckDissonance));
        // A bag that never names the row keeps its exact pre-C25 output.
        Assert.False(Charged(in ctx, RuleWeights.None, ModalRuleKeys.WeakBeatStruckDissonance));
        Assert.False(Charged(in ctx, RuleWeights.AllMax(), ModalRuleKeys.WeakBeatStruckDissonance));
    }

    [Fact]
    public void WeakMinimStrike_FourCrotchetShapeThirdAttack_Charged_DespiteGridStrongFlag()
    {
        // FourNotes third attack sits at the mid-given-note position — the
        // weak MINIM — though the crotchet-level grid calls it strong.
        var ctx = FloridDissonantContext(subdivisionCount: 4, subdivisionIndex: 2, isStrong: true);
        Assert.True(Charged(in ctx, Valued(ModalRuleKeys.WeakBeatStruckDissonance),
            ModalRuleKeys.WeakBeatStruckDissonance));
    }

    [Fact]
    public void OffGridAndGivenNoteStartAttacks_NeverChargeTheWeakMinimRow()
    {
        var weights = Valued(ModalRuleKeys.WeakBeatStruckDissonance);
        // FourNotes second/fourth attacks: off the minim grid (passing territory).
        var off1 = FloridDissonantContext(4, 1, isStrong: false);
        var off3 = FloridDissonantContext(4, 3, isStrong: false);
        // Given-note start: the strong minim (suspension territory).
        var start = FloridDissonantContext(2, 0, isStrong: true);
        // No grid fields at all (1:1 caller): the predicate can never hold.
        var oneToOne = FloridDissonantContext(2, 1, isStrong: false) with
        { SubdivisionCount = null, SubdivisionIndex = null };

        Assert.False(Charged(in off1, weights, ModalRuleKeys.WeakBeatStruckDissonance));
        Assert.False(Charged(in off3, weights, ModalRuleKeys.WeakBeatStruckDissonance));
        Assert.False(Charged(in start, weights, ModalRuleKeys.WeakBeatStruckDissonance));
        Assert.False(Charged(in oneToOne, weights, ModalRuleKeys.WeakBeatStruckDissonance));
    }

    [Fact]
    public void ConsonantWeakMinimAttack_NotCharged()
    {
        var ctx = FloridDissonantContext(2, 1, isStrong: false) with
        { CandidatePitch = 76 };   // major third over 72: consonant
        Assert.False(Charged(in ctx, Valued(ModalRuleKeys.WeakBeatStruckDissonance),
            ModalRuleKeys.WeakBeatStruckDissonance));
    }

    // ── The bass melodic budget (corpus §3.1) ────────────────────────────────

    private static double LeapPenalty(int from, int to,
        MelodicProfile? melodic, bool bottomRegister)
    {
        var ruleset = new ModalRuleset(new GrammarParser(IntervalTables.Renaissance));
        // Consonant target over a held CF so the leap is the only melodic
        // charge in play; florid grammar fields present.
        var ctx = new CandidateContext(
            CfPitch: 60, CandidatePitch: to,
            PrevCfPitch: 60, PrevFreePitch: from,
            FreeIsUpper: true,
            IsFirst: false, IsLast: false, IsPenultimate: false,
            Mode: Dorian,
            IsStrongPosition: true,
            SubdivisionCount: 2, SubdivisionIndex: 0,
            FreeIsBottomRegister: bottomRegister,
            MelodicStyle: melodic);
        var assessment = ruleset.Score(in ctx, RuleWeights.None.With(ModalRuleKeys.MaxLeap, 100));
        return assessment.TotalPenalty;
    }

    [Fact]
    public void BassFifthLeap_CheaperUnderTheProfile_UpperVoicesUnchanged()
    {
        var melodic = PalestrinaCorpusProfiles.Melodic;
        // 65 → 72: an ascending fifth landing on the octave over the CF — the
        // leap is the only melodic charge in play.
        double bassWith = LeapPenalty(65, 72, melodic, bottomRegister: true);
        double bassWithout = LeapPenalty(65, 72, null, bottomRegister: true);
        double upperWith = LeapPenalty(65, 72, melodic, bottomRegister: false);
        double upperWithout = LeapPenalty(65, 72, null, bottomRegister: false);

        Assert.True(bassWith < bassWithout);       // the profile cheapens the bass fifth
        Assert.Equal(upperWithout, upperWith);     // upper voices keep the shared table
        Assert.Equal(bassWithout, upperWithout);   // no profile → register makes no difference
    }

    [Fact]
    public void DescendingOctave_PricedAboveAscending_OnlyWithTheProfile()
    {
        var melodic = PalestrinaCorpusProfiles.Melodic;
        double downWith = LeapPenalty(76, 64, melodic, bottomRegister: false);
        double upWith = LeapPenalty(64, 76, melodic, bottomRegister: false);
        double downWithout = LeapPenalty(76, 64, null, bottomRegister: false);
        double upWithout = LeapPenalty(64, 76, null, bottomRegister: false);

        Assert.True(downWith > upWith);            // corpus: octaves ascend 3.4:1
        Assert.Equal(downWithout, upWithout);      // without a profile the octave is flat
    }

    // ── The bass ornament scarcity (corpus §4) ───────────────────────────────

    [Fact]
    public void BassPassingLicense_CostsMore_UnderTheProfile()
    {
        // Exit context: the PREVIOUS onset was a stepwise dissonance, this
        // onset continues by step in the same direction — the passing charge
        // lands here, scaled for the bottom register when the profile is set.
        static CandidateContext ExitCtx(MelodicProfile? melodic, bool bottom) => new(
            CfPitch: 72, CandidatePitch: 75,       // exit target: minor third — consonant
            PrevCfPitch: 72, PrevFreePitch: 74,    // previous vertical: M2 dissonance
            FreeIsUpper: true,
            IsFirst: false, IsLast: false, IsPenultimate: false,
            Mode: Dorian,
            IsStrongPosition: false,
            PrevPrevFreePitch: 73,                  // stepwise entry, same direction
            SubdivisionCount: 2, SubdivisionIndex: 1,
            FreeIsBottomRegister: bottom,
            MelodicStyle: melodic);

        var judge = new GrammarParser(IntervalTables.Renaissance);
        var bassCtx = ExitCtx(PalestrinaCorpusProfiles.Melodic, bottom: true);
        var upperCtx = ExitCtx(PalestrinaCorpusProfiles.Melodic, bottom: false);
        var bareCtx = ExitCtx(null, bottom: true);

        double Cost(in CandidateContext c) => judge.AnalyzeCharges(in c)
            .Where(ch => ch.RuleId == ModalRuleKeys.PassingTone).Sum(ch => ch.BasePenalty);

        Assert.Equal(Cost(in upperCtx) * PalestrinaCorpusProfiles.Melodic.BassOrnamentCostScale,
            Cost(in bassCtx), precision: 10);
        Assert.Equal(Cost(in upperCtx), Cost(in bareCtx), precision: 10);
    }

    // ── The profile blocks on the presets (C25.3) ────────────────────────────

    [Fact]
    public void PalestrinaFamilyPresets_CarryTheSharedProfileBlocks()
    {
        var classical = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        var roman = StyleSettingsPresets.For(StyleSettingsPresets.RomanSchool)!;

        Assert.Same(PalestrinaCorpusProfiles.Melodic, classical.MelodicProfile);
        Assert.Same(PalestrinaCorpusProfiles.Melodic, roman.MelodicProfile);
        Assert.Same(classical.RhythmProfile, roman.RhythmProfile);
        Assert.Same(classical.CadenceProfile, roman.CadenceProfile);
        Assert.Same(classical.SonorityProfile, roman.SonorityProfile);
        Assert.Same(classical.TextureProfile, roman.TextureProfile);
        Assert.Same(classical.ImitationProfile, roman.ImitationProfile);

        // Every other preset states nothing — null blocks, current behavior.
        foreach (string label in StyleSettingsPresets.PresetLabels
            .Where(l => l != StyleSettingsPresets.LateRenaissancePolyphony
                     && l != StyleSettingsPresets.RomanSchool))
        {
            var preset = StyleSettingsPresets.For(label)!;
            Assert.Null(preset.MelodicProfile);
            Assert.Null(preset.RhythmProfile);
        }
    }

    [Fact]
    public void ImitationProfile_LagWeights_AreTheCorpusCounts()
    {
        var lags = PalestrinaCorpusProfiles.Imitation.EntryLagWeights;
        // Ruling C202: the counts the planner composes from (26,497 entries), in place of the
        // old 37-movement sample that nothing read.
        Assert.Equal(new[] { 2826, 2330, 2195, 2053, 1301, 1256 }, lags);
    }
}
