using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests.Tools;

/// <summary>
/// Operator harness, NOT a test of the codebase (2026-06-10, ISS-040 analysis
/// support): batch-generates melody assets headlessly so defect-class listening
/// sweeps don't require clicking Save Asset N times in the studio.
///
/// <para>It replays the studio's Save Asset pipeline exactly via the shared
/// <see cref="HeadlessChantAssetPipeline"/> (the single transcription of
/// <c>DiatonicModalMonophonyStudioWindow.RunMelodyPipeline</c>: GenerateMelodies →
/// ProcessAndEmitAll under the recipe's bar width → emission merge → dynamics
/// bake) and Registers each result, sourcing every setting from an EXISTING
/// saved asset's recipe and minting a fresh root seed per copy — same settings,
/// new melodies.
/// Per-node seeds from the source recipe are cleared so each copy derives its
/// whole seed tree from its own root (ISS-033/037); each saved asset carries its
/// own recipe, so any batch member is individually reproducible in the studio.</para>
///
/// <para><b>Gated:</b> no-ops unless the <c>ZYLAFAUN_BATCH_GEN</c> environment
/// variable is set to <c>sourceAssetName|count|namePrefix</c> (e.g.
/// <c>2|12|Analysis</c>), because it writes to the REAL user asset store
/// (%LOCALAPPDATA%\Zylafaun\MelodyAssets\GlobalMelodyAssets.json). Do not run
/// while the app is saving assets — the app's in-memory registry would
/// overwrite this batch on its next save.</para>
///
/// <para>An optional fourth spec part <c>|versify</c> (2026-06-11, user
/// approval after the "no Mediatio word" discussion) applies a structural
/// transform before generating: each unit's mid-point FormulaicCadence phrase
/// — a full final-landing cadence at the unit's mediation point, melodically
/// identical to the unit's closing phrase — is recast as a FormulaicMedial
/// phrase (Tenor → Mediatio), putting an EXPLICIT Mediatio word at the
/// structural midpoint so the mediation is declared rather than inferred via
/// promotion. The unit's LAST FormulaicCadence is preserved (a unit with only
/// one full cadence keeps it). Durations are preserved: the recitation word
/// keeps the old Tenor's share, the Mediatio absorbs the rest. The transformed
/// tree is captured into each saved asset's recipe, so Verse assets reproduce
/// and regenerate in the studio with the explicit structure.</para>
/// </summary>
public class BatchMelodyAssetGenerationHarness
{
    [Fact]
    public void GenerateAnalysisBatch()
    {
        string? spec = Environment.GetEnvironmentVariable("ZYLAFAUN_BATCH_GEN");
        if (string.IsNullOrWhiteSpace(spec))
            return; // normal suite run — inert

        string[] parts = spec.Split('|');
        Assert.True(parts.Length is 3 or 4,
            "ZYLAFAUN_BATCH_GEN must be 'sourceAssetName|count|namePrefix[|versify]'.");
        string sourceName = parts[0];
        int count = int.Parse(parts[1]);
        string prefix = parts[2];
        bool versify = parts.Length == 4
            && string.Equals(parts[3], "versify", StringComparison.OrdinalIgnoreCase);

        var manager = MelodyAssetManager.Instance;
        var source = manager.Get(sourceName);
        Assert.True(source is not null, $"Source asset '{sourceName}' not found in the registry.");
        var recipe = source!.Recipe;
        Assert.True(recipe is not null, $"Source asset '{sourceName}' carries no recipe.");

        // The generation itself (statics restore, tree rehydration, seed anchoring,
        // generate → emit → merge → dynamics bake) lives in the shared
        // HeadlessChantAssetPipeline — one transcription of the studio pipeline,
        // used by this harness AND the app-side cantus-firmus commissioner.
        for (int i = 1; i <= count; i++)
        {
            string title = $"{prefix} {i:00}";
            int seed = ChantSeedDerivation.MintNewSeed();

            var asset = HeadlessChantAssetPipeline.Generate(
                recipe!, seed, title,
                transformTree: versify ? ConvertMidUnitCadenceToFormulaicMedial : null);
            Assert.True(asset is not null, $"{title}: pipeline produced no asset.");
            manager.Register(asset!);
        }
    }

    /// <summary>
    /// The "versify" transform: each unit's FIRST FormulaicCadence phrase —
    /// when a later one exists to carry the unit's real close — becomes a
    /// FormulaicMedial phrase (Tenor → Mediatio) of the same total duration,
    /// so the unit's structural midpoint articulates on the tenor via an
    /// explicit, declared Mediatio instead of a second full final-landing
    /// cadence (the premature mid-unit closure discussed against asset
    /// "Analysis 03"). Mode and texture carry over from the replaced phrase.
    /// </summary>
    private static void ConvertMidUnitCadenceToFormulaicMedial(ChantSuiteNode root)
    {
        foreach (var unit in root.Children.OfType<ChantUnitNode>())
        {
            var cadencePhrases = unit.Children.OfType<PhraseNode>()
                .Where(p => p.PhraseTypeKind == PhraseTypeKind.FormulaicCadence)
                .ToList();
            if (cadencePhrases.Count < 2)
                continue; // a unit with one full cadence keeps it

            var target = cadencePhrases[0];
            int index = unit.Children.IndexOf(target);
            if (index < 0)
                continue;

            // FormulaicMedial's official component mapping is StableRecitation
            // (see StructuralTimelineViewModel's phrase-type → component map).
            var medial = new PhraseNode(
                PhraseTypeKind.FormulaicMedial,
                PhraseComponentKind.StableRecitation,
                target.Duration);
            medial.Mode = target.Mode;
            medial.TextureState = target.TextureState;

            // Preserve the phrase's total duration: the recitation keeps the
            // old Tenor word's share; the Mediatio absorbs the rest (the old
            // Preparatio + Termination shares).
            var oldWords = target.Children.OfType<WordNode>().ToList();
            double total = oldWords.Sum(w => w.Duration);
            double tenorShare = oldWords.Count > 0 ? oldWords[0].Duration : total * 0.55;
            double mediatioShare = Math.Max(total - tenorShare, 0.0);

            foreach (var (kind, share) in new[]
            {
                (MelodicSegmentKind.Tenor, tenorShare),
                (MelodicSegmentKind.Mediatio, mediatioShare),
            })
            {
                var word = new WordNode(kind, share)
                {
                    Mode = target.Mode,
                    TextureState = target.TextureState,
                };
                medial.Children.Add(word);
            }

            unit.Children[index] = medial;
        }
    }

}
