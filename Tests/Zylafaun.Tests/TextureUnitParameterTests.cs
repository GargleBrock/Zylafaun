using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Phase 2 of the counterpoint agent generator: per-unit parameters. Pins: the
/// dialog's edit → entry normalization (defaults omitted, empty bag = null, an
/// explicit 0 = "rule off" is KEPT); per-unit resolution (the unit's values win,
/// null inherits the agent's); the rule catalogue stays in sync with the wired
/// rule keys; changed weights change the engine's scoring; and per-unit
/// parameters survive library persistence.
/// </summary>
public class TextureUnitParameterTests : IDisposable
{
    private readonly string _storageDir = Path.Combine(
        Path.GetTempPath(), "ZylafaunTests", "CounterpointAgents", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_storageDir, recursive: true); } catch { }
    }

    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() =>
        new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    // ── Edit → entry normalization (the dialog's data path) ─────────────────

    [Fact]
    public void Apply_OmitsDefaultWeights_AndStoresTheRest()
    {
        var entry = new TextureUnitEntry("organum-a", 1.0);
        var edited = new Dictionary<string, double>
        {
            [ModalRuleKeys.NoParallelFifths] = 100.0,          // explicit hard — kept
            [ModalRuleKeys.ConsonantDownbeat] = 0.0,           // explicit OFF — kept (0 ≠ default)
            [ModalRuleKeys.ModeMembership] = RuleWeights.DefaultWeight, // default — omitted
        };

        var result = TextureUnitParameterEdit.Apply(
            entry, ModalRuleset.Id, SimpleLookup.Id, edited);

        Assert.Equal(ModalRuleset.Id, result.IdiomId);
        Assert.Equal(SimpleLookup.Id, result.DissonanceMethodId);
        Assert.NotNull(result.RuleWeightValues);
        Assert.Equal(100.0, result.RuleWeightValues![ModalRuleKeys.NoParallelFifths]);
        Assert.Equal(0.0, result.RuleWeightValues[ModalRuleKeys.ConsonantDownbeat]);
        Assert.False(result.RuleWeightValues.ContainsKey(ModalRuleKeys.ModeMembership));
        // Texture identity and share are untouched by a parameter edit.
        Assert.Equal("organum-a", result.TextureKey);
        Assert.Equal(1.0, result.Weight);
    }

    [Fact]
    public void Apply_AllDefaultWeights_StoresNullBag()
    {
        var entry = new TextureUnitEntry("cf-drone", 2.0);
        var edited = ModalRuleKeys.All.ToDictionary(k => k, _ => RuleWeights.DefaultWeight);

        var result = TextureUnitParameterEdit.Apply(
            entry, ModalRuleset.Id, SimpleLookup.Id, edited);

        Assert.Null(result.RuleWeightValues);
    }

    // ── Per-unit resolution: unit wins, null inherits ────────────────────────

    [Fact]
    public void ResolveFor_UnitValuesWin_NullInheritsTheAgents()
    {
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Agent", new List<TextureUnitEntry>()) with
        {
            RuleWeightValues = new Dictionary<string, double> { [ModalRuleKeys.MaxLeap] = 7.0 },
        };

        var bare = new TextureUnitEntry("organum-a", 1.0);
        var overridden = new TextureUnitEntry("organum-a", 1.0,
            RuleWeightValues: new Dictionary<string, double> { [ModalRuleKeys.MaxLeap] = 42.0 });

        // Null bag → the agent's; non-null bag replaces outright.
        Assert.Equal(7.0, agent.ResolveRuleWeightsFor(bare).WeightFor(ModalRuleKeys.MaxLeap));
        Assert.Equal(42.0, agent.ResolveRuleWeightsFor(overridden).WeightFor(ModalRuleKeys.MaxLeap));

        // Idiom + judge follow the same rule.
        Assert.Equal(agent.IdiomId, agent.ResolveIdiomFor(bare).IdiomId);
        Assert.Equal(agent.DissonanceMethodId, agent.ResolveDissonanceMethodFor(bare).MethodId);
        var named = bare with { DissonanceMethodId = SimpleLookup.Id };
        Assert.Equal(SimpleLookup.Id, agent.ResolveDissonanceMethodFor(named).MethodId);
    }

    // ── The catalogue stays in sync with the wired keys ──────────────────────

    [Fact]
    public void Catalogue_WiredRows_AreExactlyTheModalRuleKeys()
    {
        // Wired = the all-hard baseline set PLUS the style-valued rules
        // (wired 2026-07-27; charged only on an explicit bag value, so they
        // stay OUT of ModalRuleKeys.All and of AllMax bags).
        var wired = ModalRuleCatalogue.All.Where(r => r.Wired).Select(r => r.RuleId).ToHashSet();
        var expected = ModalRuleKeys.All.Concat(ModalRuleKeys.ExplicitlyValuedOnly).ToHashSet();
        Assert.Equal(expected, wired);
    }

    [Fact]
    public void StyleValuedRules_StayOutOfTheAllHardBaseline()
    {
        // The separation is the byte-identity guarantee for every bag that
        // predates the style-valued rules: AllMax must not grow.
        foreach (var id in ModalRuleKeys.ExplicitlyValuedOnly)
            Assert.DoesNotContain(id, ModalRuleKeys.All);
    }

    [Fact]
    public void Catalogue_RuleIds_AreUnique()
    {
        var ids = ModalRuleCatalogue.All.Select(r => r.RuleId).ToList();
        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    // ── Changed weights change the engine's verdict ──────────────────────────

    [Fact]
    public void WeightChange_MovesTheTechniciansScore()
    {
        var unitHard = new TextureUnitEntry("organum-a", 1.0,
            RuleWeightValues: new Dictionary<string, double> { [ModalRuleKeys.ConsonantDownbeat] = 100.0 });
        var unitOff = new TextureUnitEntry("organum-a", 1.0,
            RuleWeightValues: new Dictionary<string, double> { [ModalRuleKeys.ConsonantDownbeat] = 0.0 });
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "Agent", new List<TextureUnitEntry> { unitHard, unitOff });

        var technician = new CounterpointTechnician(agent.ResolveIdiomFor(unitHard));

        // A dissonant mid-span candidate: minor second above the CF (65 over 64).
        TechnicalVerdict Assess(RuleWeights weights) => technician.Assess(
            candidatePitch: 65, cfPitch: 64, prevCfPitch: 62, prevFreePitch: 69,
            freeIsUpper: true, isFirst: false, isLast: false, isPenultimate: false,
            mode: DDorian(), weights: weights);

        double hard = Assess(agent.ResolveRuleWeightsFor(unitHard)).TotalPenalty;
        double off = Assess(agent.ResolveRuleWeightsFor(unitOff)).TotalPenalty;

        Assert.True(hard > off,
            $"consonant-downbeat at 100 ({hard}) must score above the same rule at 0 ({off})");
    }

    // ── Per-unit parameters survive persistence ──────────────────────────────

    [Fact]
    public void Library_RoundTripsPerUnitParameters()
    {
        var unit = new TextureUnitEntry("organum-a", 1.5,
            IdiomId: ModalRuleset.Id,
            DissonanceMethodId: SimpleLookup.Id,
            RuleWeightValues: new Dictionary<string, double>
            {
                [ModalRuleKeys.NoParallelFifths] = 100.0,
                [ModalRuleKeys.PreferContraryMotion] = 0.5,
            });
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "With parameters", new List<TextureUnitEntry> { unit, new("cf-drone", 1.0) });

        new CounterpointAgentLibrary(_storageDir).Save(agent);
        var loaded = new CounterpointAgentLibrary(_storageDir).ById(agent.AgentId)!;

        var loadedUnit = loaded.TextureSection[0];
        Assert.Equal(ModalRuleset.Id, loadedUnit.IdiomId);
        Assert.Equal(SimpleLookup.Id, loadedUnit.DissonanceMethodId);
        Assert.Equal(100.0, loadedUnit.RuleWeightValues![ModalRuleKeys.NoParallelFifths]);
        Assert.Equal(0.5, loadedUnit.RuleWeightValues[ModalRuleKeys.PreferContraryMotion]);

        // The parameter-less unit stays parameter-less (nulls survive as nulls).
        var plain = loaded.TextureSection[1];
        Assert.Null(plain.IdiomId);
        Assert.Null(plain.DissonanceMethodId);
        Assert.Null(plain.RuleWeightValues);
    }
}
