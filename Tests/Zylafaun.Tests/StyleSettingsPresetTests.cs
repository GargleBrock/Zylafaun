using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views.Controls.StyleTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The style-settings presets (DIATONIC_MODALITY_STYLE_SETTINGS integration,
/// 2026-07-27): label validity, judge validity, the one-source rule for the
/// Palestrina baseline, umbrella resolution, deviation semantics on the agent
/// definition, and the DTO round-trip of the UsesStylePresets flag.
/// </summary>
public class StyleSettingsPresetTests
{
    // ── Label and judge integrity ────────────────────────────────────────────

    [Fact]
    public void EveryPresetLabel_ExistsInTheStyleCatalog()
    {
        var catalog = DiatonicModalityStyleCatalog.All.Select(s => s.Label).ToHashSet();
        foreach (var label in StyleSettingsPresets.PresetLabels)
            Assert.Contains(label, catalog);
        // The umbrella resolver's own label too.
        Assert.Contains(StyleSettingsPresets.FrancoFlemishUmbrella, catalog);
    }

    [Fact]
    public void EveryPresetMethod_ResolvesInTheRegistry()
    {
        foreach (var label in StyleSettingsPresets.PresetLabels)
        {
            var preset = StyleSettingsPresets.For(label)!;
            Assert.NotNull(DissonanceMethods.ById(preset.DissonanceMethodId));
        }
    }

    [Fact]
    public void PresetValues_AreSliderDomain_AndNeverTheSilentDefault()
    {
        // A value equal to RuleWeights.DefaultWeight (1.0) would be dropped by
        // the drawer's omit-defaults merge and by deviation storage — a preset
        // must never rely on one.
        foreach (var label in StyleSettingsPresets.PresetLabels)
        {
            var preset = StyleSettingsPresets.For(label)!;
            foreach (var (ruleId, value) in preset.RuleWeightSettings)
            {
                Assert.InRange(value, 0, 100);
                Assert.NotEqual(RuleWeights.DefaultWeight, value);
                Assert.False(string.IsNullOrWhiteSpace(ruleId));
            }
        }
    }

    [Fact]
    public void PresetlessLabels_ReturnNull()
    {
        Assert.Null(StyleSettingsPresets.For("Plainchant"));
        Assert.Null(StyleSettingsPresets.For("Ars subtilior"));
        Assert.Null(StyleSettingsPresets.For("English Tudor polyphony"));
        Assert.Null(StyleSettingsPresets.For("Venetian school"));
        Assert.Null(StyleSettingsPresets.For("Stile antico"));
        Assert.Null(StyleSettingsPresets.For(null));
        Assert.Null(StyleSettingsPresets.For("no such label"));
    }

    // ── The one-source rule (source doc §6 Q5) ───────────────────────────────

    // Ruling C153 first amendment (2026-11-22): the two Palestrina presets share
    // ONE bag object still, which is Baseline R with exactly the three rules of
    // the weak minim added; Baseline R itself, and the presets derived from it,
    // do not carry them.
    [Fact]
    public void RomanSchoolAndLateRenaissancePolyphony_ShareThePalestrinaBagObject()
    {
        var roman = StyleSettingsPresets.For(StyleSettingsPresets.RomanSchool)!;
        var classical = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        Assert.Same(StyleSettingsPresets.ReferencePalestrinaBag, roman.RuleWeightSettings);
        Assert.Same(StyleSettingsPresets.ReferencePalestrinaBag, classical.RuleWeightSettings);
    }

    [Fact]
    public void ThePalestrinaBag_IsBaselineR_PlusTheThreeRulesOfTheWeakMinim()
    {
        var baseline = StyleSettingsPresets.ReferenceBaselineR;
        var palestrina = StyleSettingsPresets.ReferencePalestrinaBag;
        string[] added =
        {
            ModalRuleKeys.ConsonantFourth,
            ModalRuleKeys.PassingCrotchetOnWeakMinim,
            ModalRuleKeys.AscendingPassingMinim,
        };
        foreach (string rule in added)
        {
            Assert.False(baseline.ContainsKey(rule));
            Assert.True(palestrina.ContainsKey(rule));
        }
        Assert.Equal(baseline.Count + added.Length, palestrina.Count);
        foreach (var (rule, value) in baseline)
            Assert.Equal(value, palestrina[rule]);
        // A preset derived from Baseline R is not given the three rows.
        var josquin = StyleSettingsPresets.For(StyleSettingsPresets.Josquin)!;
        foreach (string rule in added)
            Assert.False(josquin.RuleWeightSettings.ContainsKey(rule));
    }

    // ── Umbrella resolution (source doc §3.11, provisional Q2 reading) ──────

    [Theory]
    [InlineData(1460, StyleSettingsPresets.Ockeghem)]
    [InlineData(1484, StyleSettingsPresets.Ockeghem)]
    [InlineData(1485, StyleSettingsPresets.Josquin)]
    [InlineData(1500, StyleSettingsPresets.Josquin)]
    [InlineData(1519, StyleSettingsPresets.Josquin)]
    [InlineData(1520, StyleSettingsPresets.GombertWillaert)]
    [InlineData(1555, StyleSettingsPresets.GombertWillaert)]
    public void Umbrella_ResolvesToTheGenerationUnderTheYear(int year, string expectedLabel)
    {
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.FrancoFlemishUmbrella, year);
        Assert.Equal(expectedLabel, preset!.StyleLabel);
    }

    [Fact]
    public void Umbrella_WithoutAYear_ResolvesToJosquin()
        => Assert.Equal(StyleSettingsPresets.Josquin,
            StyleSettingsPresets.For(StyleSettingsPresets.FrancoFlemishUmbrella)!.StyleLabel);

    // ── Florid profiles (N7) ─────────────────────────────────────────────────

    [Fact]
    public void Aquitanian_KeepsTheGlobalDraftProfile_NotreDameIsDenser()
    {
        var aquitanian = StyleSettingsPresets.For(StyleSettingsPresets.Aquitanian)!;
        var notreDame = StyleSettingsPresets.For(StyleSettingsPresets.NotreDame)!;

        // Aquitanian IS the style the global draft was written from: its
        // per-style profile must equal the default record value-for-value, so
        // its florid output stays byte-identical to the pre-preset build.
        Assert.Equal(FloridProfile.Default, aquitanian.FloridProfile);

        Assert.NotNull(notreDame.FloridProfile);
        Assert.True(notreDame.FloridProfile!.PeakDensity > aquitanian.FloridProfile!.PeakDensity);
    }

    [Fact]
    public void OnlyTheSustainedTenorStyles_CarryFloridProfiles()
    {
        foreach (var label in StyleSettingsPresets.PresetLabels)
        {
            var preset = StyleSettingsPresets.For(label)!;
            bool floridStyle = FloridStylePolicy.SpeciesFor(label) == SpeciesLevel.Florid;
            Assert.Equal(floridStyle, preset.FloridProfile is not null);
        }
    }

    // ── Deviation semantics on the definition ────────────────────────────────

    private static CounterpointStyleAgentDefinition Agent(
        bool? usesPresets, string? label, Dictionary<string, double> bag) =>
        CounterpointStyleAgentDefinition.CreateNew(
            "test", new List<TextureUnitEntry> { new("organum-a", 1.0) })
        with
        {
            UsesStylePresets = usesPresets,
            StyleLabel = label,
            StyleYear = 1560,
            RuleWeightValues = bag,
        };

    [Fact]
    public void PresetAgent_ResolvesBaselinePlusDeviations()
    {
        var agent = Agent(true, StyleSettingsPresets.RomanSchool,
            new Dictionary<string, double> { [ModalRuleKeys.PassingTone] = 55 });

        var weights = agent.ResolveRuleWeights();
        Assert.Equal(55, weights.WeightFor(ModalRuleKeys.PassingTone));            // the deviation
        Assert.Equal(95, weights.WeightFor(ModalRuleKeys.UnlicensedDissonance));   // the baseline
        Assert.Equal(RuleWeights.DefaultWeight, weights.WeightFor("consonant-downbeat")); // untouched by either
    }

    [Fact]
    public void LegacyAgent_ReadsItsBagVerbatim_WhateverItsLabelSays()
    {
        var agent = Agent(null, StyleSettingsPresets.RomanSchool,
            new Dictionary<string, double> { [ModalRuleKeys.PassingTone] = 55 });

        var weights = agent.ResolveRuleWeights();
        Assert.Equal(55, weights.WeightFor(ModalRuleKeys.PassingTone));
        // NO baseline bleed: the legacy reading is the byte-identity guarantee.
        Assert.Equal(RuleWeights.DefaultWeight, weights.WeightFor(ModalRuleKeys.UnlicensedDissonance));
        Assert.Null(agent.ResolvedStylePreset);
    }

    [Fact]
    public void PresetAgent_WithAPresetlessLabel_FallsBackToItsBag()
    {
        var agent = Agent(true, "Stile antico",
            new Dictionary<string, double> { [ModalRuleKeys.PassingTone] = 55 });
        Assert.Null(agent.ResolvedStylePreset);
        Assert.Equal(55, agent.ResolveRuleWeights().WeightFor(ModalRuleKeys.PassingTone));
    }

    // ── DTO round-trip ───────────────────────────────────────────────────────

    [Fact]
    public void Dto_RoundTripsTheUsesStylePresetsFlag()
    {
        var presetAgent = Agent(true, StyleSettingsPresets.RomanSchool, new Dictionary<string, double>());
        var legacyAgent = Agent(null, null, new Dictionary<string, double>());

        Assert.True(CounterpointStyleAgentDto.FromDefinition(presetAgent).ToDefinition().UsesStylePresets);
        Assert.Null(CounterpointStyleAgentDto.FromDefinition(legacyAgent).ToDefinition().UsesStylePresets);
    }

    // ── End-to-end: the preset reaches deployment ────────────────────────────

    [Fact]
    public void PresetAgent_Deploys_AndItsWeightsChangeTheResult()
    {
        // One composed voice (organum-a, 1 above — the Option B path, which
        // never dead-ends), same seed, same commissioned CF; the only change
        // is the flag. Legacy reads an EMPTY bag; the preset agent reads the
        // Ockeghem baseline — the weights must reach the walker.
        var unit = new List<TextureUnitEntry> { new("organum-a", 1.0) };
        var baseAgent = CounterpointStyleAgentDefinition.CreateNew("preset-e2e", unit) with
        {
            DissonanceMethodId = GrammarParser.Id,
            StyleLabel = StyleSettingsPresets.Ockeghem,
            StyleYear = 1470,
        };

        Services.Composing.CounterpointAgentDeployment.DeploymentResult Deploy(bool? flag) =>
            Services.Composing.CounterpointAgentDeployment.Deploy(
                new Zylafaun.Models.InMemoryBlackboard(),
                baseAgent with { UsesStylePresets = flag },
                seed: 12345, suppliedCantusFirmus: null,
                new Services.Composing.GregorianCantusFirmusCommissioner());

        var legacy = Deploy(null);
        var preset = Deploy(true);

        Assert.True(legacy.Success, legacy.Message);
        Assert.True(preset.Success, preset.Message);

        static List<int> Pitches(Services.Composing.CounterpointAgentDeployment.DeploymentResult r) =>
            r.Piece!.Voices.SelectMany(v => v.Events.Select(e => e.Pitch)).ToList();

        Assert.NotEqual(Pitches(legacy), Pitches(preset));
    }

    // ── Free-voice defaults ──────────────────────────────────────────────────

    [Fact]
    public void FreeVoiceDefaults_MatchTheResearch()
    {
        // The vox organalis sits BELOW the chant [TREATISE]; the fullest
        // texture on the wheel is Gombert–Willaert's five voices.
        var organum = StyleSettingsPresets.For(StyleSettingsPresets.EarlyOrganum)!;
        Assert.Equal(0, organum.FreeVoicesAbove);
        Assert.Equal(1, organum.FreeVoicesBelow);

        var gombert = StyleSettingsPresets.For(StyleSettingsPresets.GombertWillaert)!;
        Assert.Equal(3, gombert.FreeVoicesAbove);
        Assert.Equal(1, gombert.FreeVoicesBelow);
    }

    // ── The historical-rules-corpus audit corrections (2026-08-03, C13) ──────

    [Fact]
    public void OrganumProfiles_PermitParallelPerfects()
    {
        // Corpus II.1.A.7 [T] and the II.1 "do not encode" list: a ban on
        // consecutive fifths/octaves is a later norm that falsifies the early
        // profiles; audit §2.1 [T]: composite organum doubles voices at the
        // octave. A 0 weight is the permission.
        foreach (var label in new[]
        {
            StyleSettingsPresets.Aquitanian,
            StyleSettingsPresets.NotreDame,
        })
        {
            var bag = StyleSettingsPresets.For(label)!.RuleWeightSettings;
            Assert.Equal(0, bag[ModalRuleKeys.NoParallelFifths]);
            Assert.Equal(0, bag[ModalRuleKeys.NoParallelOctaves]);
        }

        var enchiriadis = StyleSettingsPresets.For(StyleSettingsPresets.EarlyOrganum)!.RuleWeightSettings;
        Assert.Equal(0, enchiriadis[ModalRuleKeys.NoParallelFifths]);
        Assert.Equal(0, enchiriadis[ModalRuleKeys.NoParallelOctaves]);
    }

    [Fact]
    public void EscapeAndHiddenPerfectRows_SitInTheBaselines()
    {
        // Corpus II.13.C (escape dearer than passing; near-banned in the
        // Palestrina reading) and II.13.A.6 (hidden perfects) — Baseline R;
        // the medieval melisma prices the escape low (corpus II.2.2).
        var r = StyleSettingsPresets.ReferenceBaselineR;
        Assert.Equal(85, r[ModalRuleKeys.EscapeTone]);
        Assert.Equal(60, r[ModalRuleKeys.HiddenPerfects]);

        var m = StyleSettingsPresets.ReferenceBaselineM;
        Assert.Equal(25, m[ModalRuleKeys.EscapeTone]);
        Assert.False(m.ContainsKey(ModalRuleKeys.HiddenPerfects));
    }

    [Fact]
    public void CloseOnFinalRow_SitsInBothBaselines()
    {
        // Ruling C14.2: the phrase closes on the final; the engine-side rule
        // charges only when a bag names the row.
        Assert.Equal(85, StyleSettingsPresets.ReferenceBaselineR[ModalRuleKeys.CloseOnFinal]);
        Assert.Equal(70, StyleSettingsPresets.ReferenceBaselineM[ModalRuleKeys.CloseOnFinal]);
    }

    [Fact]
    public void CadenceSemitoneArrivalAndCrossRelationRows_SitInBothBaselines()
    {
        // Rulings C18.2 (the priced companion: some voice supplies the
        // rising-semitone close) and C16/C18.4 (the cross-relation price);
        // cross-relation raised to 85 by C25.1 (corpus: non-cadential
        // chromaticism essentially absent).
        var r = StyleSettingsPresets.ReferenceBaselineR;
        Assert.Equal(50, r[ModalRuleKeys.CadenceSemitoneArrival]);
        Assert.Equal(85, r[ModalRuleKeys.CrossRelation]);

        var m = StyleSettingsPresets.ReferenceBaselineM;
        Assert.Equal(40, m[ModalRuleKeys.CadenceSemitoneArrival]);
        Assert.Equal(30, m[ModalRuleKeys.CrossRelation]);
    }
}
