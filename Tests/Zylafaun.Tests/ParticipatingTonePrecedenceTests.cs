using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

// These tests declare participating tones, which every chant generated meanwhile would read;
// they run alone.
[CollectionDefinition("ParticipatingTones", DisableParallelization = true)]
public class ParticipatingTonesCollection { }

/// <summary>
/// D489 first amendment. His words: "what I meant by that was that the normal dominant
/// reciting tone always has precedence and should occur more often" — a chant recites on the
/// reciting tone first and more often than on a participating tone; and "The generator
/// version always carries all its data, including the participating tone" — Save Asset's
/// recipe carries every mode's participating tones, restored whole.
/// </summary>
[Collection("ParticipatingTones")]
public class ParticipatingTonePrecedenceTests
{
    [Fact]
    public void The_tally_offers_a_participating_tone_only_while_the_reciting_tone_stays_ahead()
    {
        var declared = new HashSet<int> { 3 };
        var tally = new RecitationTally();
        Assert.Empty(tally.Allowed(declared));             // none yet: the reciting tone first
        tally.Record([4, 4, 4], 4, declared);
        Assert.Empty(tally.Allowed(declared));             // 1 to 1 would be a tie
        tally.Record([4, 5, 4], 4, declared);
        Assert.Equal(declared, tally.Allowed(declared));   // 2 to 1 keeps it ahead
        tally.Record([3, 3, 2, 3], 4, declared);
        Assert.Equal(1, tally.OnParticipatingTone);
        Assert.Empty(tally.Allowed(declared));
        tally.Record([2, 2, 2], 4, declared);              // elsewhere: not counted
        Assert.Equal((2, 1), (tally.OnRecitingTone, tally.OnParticipatingTone));
    }

    [Theory]
    [InlineData(1.0, 0.0)]   // the Stochastic end: the profile
    [InlineData(0.0, 1.0)]   // the Centonization end: the word store
    public void A_chant_recites_on_the_reciting_tone_first_and_more_often(double alpha, double beta)
    {
        // A tone a step below the reciting tone, declared in every mode: unchecked, it was
        // recited on as often or more in 153 of 240 chants at the Centonization end.
        for (int m = 1; m <= 8; m++) ModeParticipatingTones.Set(m, [ModalContract.Get(m).TenorDegree - 1]);
        try
        {
            int onParticipating = 0;
            for (int mode = 1; mode <= 8; mode++)
                for (int seed = 1; seed <= 12; seed++)
                {
                    var root = new ChantSuiteNode { WordMaker = ChantWordMaker.Profile, NodeSeed = seed * 31 + mode };
                    var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = mode, RealizationAlpha = alpha, RealizationBeta = beta };
                    foreach (var kinds in new[]
                    {
                        new[] { MelodicSegmentKind.Initium, MelodicSegmentKind.Tenor, MelodicSegmentKind.Tenor, MelodicSegmentKind.Mediatio },
                        new[] { MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination },
                        new[] { MelodicSegmentKind.Body, MelodicSegmentKind.Tenor, MelodicSegmentKind.Termination },
                    })
                    {
                        var phrase = new PhraseNode(PhraseComponentKind.Intonation);
                        foreach (var k in kinds) phrase.Children.Add(new WordNode(k));
                        unit.Children.Add(phrase);
                    }
                    root.Children.Add(unit);
                    int tenor = ModalContract.Get(mode).TenorDegree;
                    int rt = 0, pt = 0;
                    foreach (var w in ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed * 31 + mode)).SelectMany(r => r.Words))
                    {
                        if (w.IsRest || w.Schematic.SegmentKind != MelodicSegmentKind.Tenor || w.Schematic.Degrees.IsDefaultOrEmpty) continue;
                        int? recited = RecitationOrnament.RecitedDegree(w.Schematic.Degrees, tenor);
                        if (recited == tenor) rt++;
                        else if (recited == tenor - 1) pt++;
                        if (pt > 0) Assert.True(pt < rt, $"mode {mode} seed {seed}: {pt} on the participating tone, {rt} on the reciting tone");
                    }
                    onParticipating += pt;
                }
            // The participating tone is still recited on, within the reciting tone's lead.
            Assert.True(onParticipating > 20, $"{onParticipating} recitations on the participating tone");
        }
        finally
        {
            for (int m = 1; m <= 9; m++) ModeParticipatingTones.Set(m, []);
        }
    }

    [Fact]
    public void Save_Asset_carries_every_modes_participating_tones_and_a_reload_restores_them_whole()
    {
        try
        {
            ModeParticipatingTones.Set(4, [2]);
            ModeParticipatingTones.Set(3, [4]);
            var recipe = ChantGenerationRecipeService.Build(
                new ChantSuiteNode(), seed: 5, RhythmApproach.PseudoMetric, "System", "Test", null, null);
            var reloaded = JsonSerializer.Deserialize<ChantGenerationRecipe>(JsonSerializer.Serialize(recipe))!;
            Assert.Equal(new[] { 3, 4 }, reloaded.ParticipatingTones!.Keys.Order().ToArray());
            Assert.Equal(new[] { 2 }, reloaded.ParticipatingTones[4]);

            // A tone declared after the save is gone once the generator version is reloaded.
            ModeParticipatingTones.Set(1, [3]);
            ModeParticipatingTones.Restore(reloaded.ParticipatingTones);
            Assert.Empty(ModeParticipatingTones.For(1));
            Assert.Equal(new[] { 2 }, ModeParticipatingTones.For(4).ToArray());
            Assert.Equal(new[] { 2 }, Zylafaun.Services.Infrastructure.StochasticChant.UI.ModePresetCatalog.All[3].Profile.ParticipatingTones.ToArray());

            // A recipe saved before the field: none at all.
            ModeParticipatingTones.Restore(null);
            Assert.All(Enumerable.Range(1, 9), m => Assert.Empty(ModeParticipatingTones.For(m)));
            Assert.Null(ChantGenerationRecipeService.Build(
                new ChantSuiteNode(), seed: 5, RhythmApproach.PseudoMetric, "System", "Test", null, null).ParticipatingTones);
        }
        finally
        {
            ModeParticipatingTones.Restore(null);
        }
    }
}
