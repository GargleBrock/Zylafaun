using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.ChantStudio;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Phase 1 of ISS-033 (seed tree + parental-reprogramming locks): the per-node
/// seed-derivation contract and the recipe round-trip / legacy migration of the
/// new <c>NodeSeed</c> and <c>IsLocked</c> fields. Per-word RNG isolation is
/// verified separately once the RNG threading is converted.
/// </summary>
public class SeedTreeAndLockTests
{
    [Fact]
    public void DeriveChildSeed_IsDeterministic_ForStructuralIndex()
    {
        // Cross-build reproducibility now depends only on (parentSeed, childIndex) --
        // no Guid, no runtime hash-randomization dependency. Pin the exact derivation
        // so any change to the mixing constants is a deliberate, golden-breaking choice.
        int expected = unchecked(1000 * 397 ^ (int)((uint)(2 + 1) * 2654435761u));
        Assert.Equal(expected, ChantSeedDerivation.DeriveChildSeed(1000, childIndex: 2));

        // Pure function: same inputs produce the same output.
        Assert.Equal(
            ChantSeedDerivation.DeriveChildSeed(1000, 2),
            ChantSeedDerivation.DeriveChildSeed(1000, 2));
    }

    [Fact]
    public void DeriveChildSeed_DistinguishesSiblingsByIndex()
    {
        // Different positions under the same parent get independent (well-separated)
        // seeds, so neighbouring children do not accidentally "rhyme".
        Assert.NotEqual(
            ChantSeedDerivation.DeriveChildSeed(500, 0),
            ChantSeedDerivation.DeriveChildSeed(500, 1));

        // The same (parent, index) is stable -- this is the property that lets two
        // independently built suites with identical structure reproduce.
        Assert.Equal(
            ChantSeedDerivation.DeriveChildSeed(500, 1),
            ChantSeedDerivation.DeriveChildSeed(500, 1));
    }

    [Fact]
    public void EffectiveSeedForChild_PrefersStoredNodeSeed_ElseDerivesByIndex()
    {
        var phrase = new PhraseNode(PhraseComponentKind.Intonation, 1.0);
        var w0 = new WordNode(MelodicSegmentKind.Initium, 1.0);
        var w1 = new WordNode(MelodicSegmentKind.Tenor, 1.0);
        phrase.Children.Add(w0);
        phrase.Children.Add(w1);

        // No stored seed -> derives from the parent's effective seed + the child's index
        // (its position in the parent's child list), NOT the child's random Guid.
        Assert.Equal(ChantSeedDerivation.DeriveChildSeed(77, 0), phrase.EffectiveSeedForChild(77, w0));
        Assert.Equal(ChantSeedDerivation.DeriveChildSeed(77, 1), phrase.EffectiveSeedForChild(77, w1));

        // Stored seed wins and ignores the parent + index.
        w1.NodeSeed = 999;
        Assert.Equal(999, phrase.EffectiveSeedForChild(77, w1));
    }

    [Fact]
    public void Recipe_RoundTrips_NodeSeed_And_IsLocked_OnEveryNode()
    {
        var suite = new ChantSuiteNode { NodeSeed = 1000 };
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon, PhraseComponentKind.Intonation, 1.0)
        {
            NodeSeed = 2000,
            IsLocked = true
        };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation, 1.0) { NodeSeed = 3000 };
        var word = new WordNode(MelodicSegmentKind.Initium, 1.0) { NodeSeed = 4000, IsLocked = true };

        phrase.Children.Add(word);
        unit.Children.Add(phrase);
        suite.Children.Add(unit);

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 42, RhythmApproach.PseudoMetric, "System", "Test", null, null);

        // Seed field tracks the root of the seed tree.
        Assert.Equal(1000, recipe.Seed);

        // Round-trip through JSON the same way the asset persists the recipe.
        string json = JsonSerializer.Serialize(recipe);
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>(json)!;

        var freshRoot = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(freshRoot, restored);

        Assert.Equal(1000, freshRoot.NodeSeed);

        var rUnit = Assert.IsType<ChantUnitNode>(freshRoot.Children.Single());
        Assert.Equal(2000, rUnit.NodeSeed);
        Assert.True(rUnit.IsLocked);

        var rPhrase = Assert.IsType<PhraseNode>(rUnit.Children.Single());
        Assert.Equal(3000, rPhrase.NodeSeed);
        Assert.False(rPhrase.IsLocked);

        var rWord = Assert.IsType<WordNode>(rPhrase.Children.Single());
        Assert.Equal(4000, rWord.NodeSeed);
        Assert.True(rWord.IsLocked);
    }

    [Fact]
    public void Recipe_RoundTrips_CustomMorphologyDimensions_OnUnit()
    {
        // A hand-tuned unit: start from Compact Modal, change two dimensions, mark Custom.
        // The full dimension set must survive save/load rather than collapsing back to a
        // preset (the gap that blocked the per-dimension editor).
        var basis = MorphologyPresetRegistry.Get(MorphologyPresetKind.CompactModal);
        // Mirror exactly what the dialog produces for a hand-tuned unit:
        // Free preset, Custom name, corpus key reset to Undefined, edited dimensions.
        var custom = basis with
        {
            Preset = MorphologyPresetKind.Free,
            DisplayName = "Custom",
            CorpusGenre = CorpusGenreTag.Undefined,
            Ambitus = AmbitusClass.Wide,
            Ornament = OrnamentLoad.Saturated
        };

        var suite = new ChantSuiteNode { NodeSeed = 1 };
        suite.Children.Add(new ChantUnitNode(custom, PhraseComponentKind.Cadential, 1.0));

        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 1, RhythmApproach.PseudoMetric, "System", "Test", null, null);

        // Round-trip through JSON exactly as the asset persists the recipe.
        string json = JsonSerializer.Serialize(recipe);
        var restored = JsonSerializer.Deserialize<ChantGenerationRecipe>(json)!;

        var freshRoot = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(freshRoot, restored);

        var rUnit = Assert.IsType<ChantUnitNode>(freshRoot.Children.Single());
        var p = rUnit.MorphologyProfile;
        Assert.Equal(MorphologyPresetKind.Free, p.Preset);
        // Edited dimensions survived.
        Assert.Equal(AmbitusClass.Wide, p.Ambitus);
        Assert.Equal(OrnamentLoad.Saturated, p.Ornament);
        // Untouched dimensions preserved from the Compact Modal basis.
        Assert.Equal(basis.Mode, p.Mode);
        Assert.Equal(basis.Cadence, p.Cadence);
        // Custom = Free semantics: the corpus key resets to Undefined (no genre
        // bias) rather than inheriting the template's genre.
        Assert.Equal(CorpusGenreTag.Undefined, p.CorpusGenre);
    }

    [Fact]
    public void ApplyToSuite_LegacyRecipe_AnchorsRootSeedToRecipeSeed()
    {
        // Simulate a legacy recipe: a node tree with no per-node seeds, only the
        // single recipe.Seed.
        var suite = new ChantSuiteNode();
        var recipe = ChantGenerationRecipeService.Build(
            suite, seed: 777, RhythmApproach.PseudoMetric, "System", "Test", null, null);
        recipe.Suite.NodeSeed = null; // legacy: root carried no stored seed
        recipe.Seed = 777;

        var freshRoot = new ChantSuiteNode();
        ChantGenerationRecipeService.ApplyToSuite(freshRoot, recipe);

        // The legacy single seed becomes the seed-tree root.
        Assert.Equal(777, freshRoot.NodeSeed);
    }

    [Fact]
    public void MintNewSeed_AdvancesState()
    {
        // Minting must produce (with overwhelming probability) a new value each call,
        // so regeneration advances to a NEW deterministic point rather than
        // reproducing the identical melody.
        var seeds = Enumerable.Range(0, 16).Select(_ => ChantSeedDerivation.MintNewSeed()).ToList();
        Assert.True(seeds.Distinct().Count() > 1);
    }

    // ── Seed-tree authoritative-path tests (GenerateMelodies) ────────────────

    private static Guid Id(int n) => new Guid(n, 0, 0, new byte[8]);

    /// <summary>
    /// Builds a two-unit suite with fully pinned node identities and a stored root
    /// seed, so the seed tree drives generation deterministically (no reliance on
    /// fresh Guids). Returns the root.
    /// </summary>
    private static ChantSuiteNode BuildTwoUnitSuite(int rootSeed)
    {
        var root = new ChantSuiteNode { NodeSeed = rootSeed };
        root.RestoreId(Id(1));
        root.Children.Add(BuildUnit(baseId: 10));
        root.Children.Add(BuildUnit(baseId: 20));
        return root;
    }

    private static ChantUnitNode BuildUnit(int baseId)
    {
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        unit.RestoreId(Id(baseId));
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);
        phrase.RestoreId(Id(baseId + 1));
        // D288: the words carry real note budgets (3 and 4 notes). At the old
        // default duration both words realized as fully constrained 2-note
        // lines (Opening = final->tenor, Tenor = two tenor soundings), so with
        // corpus quotation retired NO seed could change them and the reseed
        // test below lost its subject. The walker needs freedom to show seed
        // sensitivity; the corpus word query used to supply it by sampling.
        var w0 = new WordNode(MelodicSegmentKind.Initium, duration: 3.0);
        w0.RestoreId(Id(baseId + 2));
        var w1 = new WordNode(MelodicSegmentKind.Tenor, duration: 4.0);
        w1.RestoreId(Id(baseId + 3));
        phrase.Children.Add(w0);
        phrase.Children.Add(w1);
        unit.Children.Add(phrase);
        return unit;
    }

    private static List<List<int>> CaptureUnitWordDegrees(IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> results)
        => results.Select(u => u.Words.SelectMany(w => w.Schematic.Degrees).ToList()).ToList();

    /// <summary>
    /// Builds the same two-unit suite as <see cref="BuildTwoUnitSuite"/> but WITHOUT
    /// pinning node ids, so every node carries a fresh random Guid. Models the real
    /// "type the same seed into a new suite" workflow.
    /// </summary>
    private static ChantSuiteNode BuildFreshTwoUnitSuite(int rootSeed)
    {
        var root = new ChantSuiteNode { NodeSeed = rootSeed };
        root.Children.Add(BuildFreshUnit());
        root.Children.Add(BuildFreshUnit());
        return root;
    }

    private static ChantUnitNode BuildFreshUnit()
    {
        var unit = new ChantUnitNode(ChantLevelKind.Antiphon) { Mode = 1 };
        var phrase = new PhraseNode(PhraseComponentKind.Intonation);
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Initium));
        phrase.Children.Add(new WordNode(MelodicSegmentKind.Tenor));
        unit.Children.Add(phrase);
        return unit;
    }

    [Fact]
    public void GenerateMelodies_SeedTree_FreshGuids_SameSeed_Reproduces()
    {
        // Regression guard for the seed-reproducibility invariant: two suites built
        // INDEPENDENTLY (fresh random node Guids) from the same root seed + identical
        // structure must produce identical melodies. Before structural-index keying the
        // derivation hashed each node's random Guid, so this diverged.
        var a = ChantMelodyGenerator.GenerateMelodies(BuildFreshTwoUnitSuite(9001), rng: new Random(0));
        var b = ChantMelodyGenerator.GenerateMelodies(BuildFreshTwoUnitSuite(9001), rng: new Random(0));

        var da = CaptureUnitWordDegrees(a);
        var db = CaptureUnitWordDegrees(b);

        Assert.Equal(da.Count, db.Count);
        for (int i = 0; i < da.Count; i++)
            Assert.True(da[i].SequenceEqual(db[i]),
                $"Unit {i} diverged between two fresh-Guid builds with the same seed.");
    }

    [Fact]
    public void GenerateMelodies_SeedTree_SameSeedAndIds_Reproduces()
    {
        var a = ChantMelodyGenerator.GenerateMelodies(BuildTwoUnitSuite(9001), rng: new Random(0));
        var b = ChantMelodyGenerator.GenerateMelodies(BuildTwoUnitSuite(9001), rng: new Random(0));

        var da = CaptureUnitWordDegrees(a);
        var db = CaptureUnitWordDegrees(b);

        Assert.Equal(da.Count, db.Count);
        for (int i = 0; i < da.Count; i++)
            Assert.True(da[i].SequenceEqual(db[i]), $"Unit {i} degrees diverged under identical seed tree + ids.");
    }

    [Fact]
    public void GenerateMelodies_SeedTree_MintingNewWordSeed_ChangesOutput()
    {
        // The reported bug was that "regenerate" did nothing. With the seed tree,
        // minting a new seed on a word must actually change the generated content.
        // D288 note: with corpus quotation retired, a very short word can be
        // fully constrained (no draw decides anything), so a minted seed can
        // legitimately leave it unchanged — BuildUnit therefore gives the words
        // real note budgets. Several minted seeds are tried so a residual
        // single-draw collision cannot fail the contract; if every one leaves
        // the output unchanged, the reseed wiring is genuinely dead and the
        // test stays red.
        var root1 = BuildTwoUnitSuite(9001);
        var before = CaptureUnitWordDegrees(
            ChantMelodyGenerator.GenerateMelodies(root1, rng: new Random(0)));

        bool anyChange = false;
        foreach (int minted in new[] { 123456, 777001, 31415926, 271828, 999331 })
        {
            // Mint a new seed on a word in unit 0 (the "regenerate" action), on an
            // otherwise-identical tree.
            var root2 = BuildTwoUnitSuite(9001);
            var targetWord = root2.Children.OfType<ChantUnitNode>().First()
                .Children.OfType<PhraseNode>().First()
                .Children.OfType<WordNode>().First();
            targetWord.NodeSeed = unchecked(9001 + minted);
            var after = CaptureUnitWordDegrees(
                ChantMelodyGenerator.GenerateMelodies(root2, rng: new Random(0)));

            anyChange = before.Count != after.Count
                || Enumerable.Range(0, before.Count).Any(i => !before[i].SequenceEqual(after[i]));
            if (anyChange) break;
        }

        Assert.True(anyChange,
            "Minting a new word seed must change the generated output for at least one of several minted seeds.");
    }

    [Fact]
    public void GenerateMelodies_LockedWord_KeepsSchematic_AcrossReseed()
    {
        // A locked word must keep its content even when its own seed is re-minted
        // (regeneration). The only way to re-roll it is to unlock it first.
        var root = BuildTwoUnitSuite(9001);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        var word0 = root.Children.OfType<ChantUnitNode>().First()
            .Children.OfType<PhraseNode>().First()
            .Children.OfType<WordNode>().First();
        Assert.NotNull(word0.LastSchematic);
        var locked = word0.LastSchematic!.Degrees.ToList();

        // Lock it, then mint a brand-new seed on it and regenerate.
        word0.IsLocked = true;
        word0.NodeSeed = unchecked(9001 + 987654);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        Assert.True(word0.LastSchematic!.Degrees.SequenceEqual(locked),
            "A locked word's schematic must survive regeneration (even with a new seed).");
    }

    [Fact]
    public void GenerateMelodies_UnlockedWord_Reseeded_DoesChange()
    {
        // Control for the lock test: the SAME reseed on an UNLOCKED word does change
        // its content, so the lock test above is meaningful (not a trivial pass).
        var root = BuildTwoUnitSuite(9001);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        var word0 = root.Children.OfType<ChantUnitNode>().First()
            .Children.OfType<PhraseNode>().First()
            .Children.OfType<WordNode>().First();
        var before = word0.LastSchematic!.Degrees.ToList();

        word0.NodeSeed = unchecked(9001 + 987654); // same new seed, but NOT locked
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        Assert.False(word0.LastSchematic!.Degrees.SequenceEqual(before),
            "An unlocked word reseeded should re-roll to different content.");
    }

    // ── Spine-lock enforcement (ISS-034) ────────────────────────────────────
    // An explicit lock on a node freezes its WHOLE subtree's content down to the
    // surface; upward it protects only the path (not the ancestors' other children).

    [Fact]
    public void GenerateMelodies_LockedPhrase_PreservesAllItsWords_AcrossReseed()
    {
        // Locking a PHRASE (not its words) must preserve every word in that phrase
        // even when the words are individually re-seeded — the words are on the
        // locked phrase's downward spine.
        var root = BuildTwoUnitSuite(9001);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        var phrase = root.Children.OfType<ChantUnitNode>().First()
            .Children.OfType<PhraseNode>().First();
        var words = phrase.Children.OfType<WordNode>().ToList();
        var before = words.Select(w => w.LastSchematic!.Degrees.ToList()).ToList();

        // Lock the phrase, then mint new seeds on each word and regenerate.
        phrase.IsLocked = true;
        for (int i = 0; i < words.Count; i++)
            words[i].NodeSeed = unchecked(9001 + 11000 + i);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        for (int i = 0; i < words.Count; i++)
            Assert.True(words[i].LastSchematic!.Degrees.SequenceEqual(before[i]),
                $"Word {i} under a locked phrase must survive reseed (locked downward spine).");
    }

    [Fact]
    public void GenerateMelodies_LockedSuiteRoot_PreservesEverything_AcrossReseed()
    {
        // Locking the suite root freezes the whole tree: a reseeded word anywhere
        // must still reproduce its prior content.
        //
        // THREE antiphon units, deliberately: with exactly TWO non-reprise units of
        // one kind, DefaultRepriseResolver.DetectAndStamp marks the last a bookend
        // reprise of the first, and a reprise unit's WordNodes carry no
        // LastSchematic of their own (its content is copied from the source at the
        // results level) — probing a reprise word dereferenced null here. Three
        // units of a kind are deliberately NOT bookend-stamped, so the last unit
        // really generates and its words really carry schematics.
        var root = new ChantSuiteNode { NodeSeed = 9001 };
        root.RestoreId(Id(1));
        root.Children.Add(BuildUnit(baseId: 10));
        root.Children.Add(BuildUnit(baseId: 20));
        root.Children.Add(BuildUnit(baseId: 30));
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        var word = root.Children.OfType<ChantUnitNode>().Last()
            .Children.OfType<PhraseNode>().First()
            .Children.OfType<WordNode>().First();
        Assert.NotNull(word.LastSchematic); // a non-reprise unit stamps its words
        var before = word.LastSchematic!.Degrees.ToList();

        root.IsLocked = true;
        word.NodeSeed = unchecked(9001 + 55555);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        Assert.True(word.LastSchematic!.Degrees.SequenceEqual(before),
            "A locked suite root must preserve every descendant word across reseed.");
    }

    [Fact]
    public void GenerateMelodies_LockedWord_DoesNotFreezeSibling()
    {
        // The "but not other paths" property: locking one word must NOT preserve its
        // sibling. The sibling shares the (unlocked) phrase but is off the locked
        // word's spine, so a reseed must re-roll it.
        //
        // We lock the SECOND word and reseed the FIRST (phrase-opening) sibling. The
        // opening has no predecessor, so its re-roll is independent of the seam-heal
        // (ISS-077 #2) that couples a LATER word's opening to its previous tail — with
        // word0 locked, word1's single-note recitation would be seam-pinned to it, which
        // is correct behaviour but would mask the lock-spine property this test isolates.
        var root = BuildTwoUnitSuite(9001);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        var words = root.Children.OfType<ChantUnitNode>().First()
            .Children.OfType<PhraseNode>().First()
            .Children.OfType<WordNode>().ToList();
        var word0 = words[0];
        var word1 = words[1];
        var sibBefore = word0.LastSchematic!.Degrees.ToList();

        // Lock word1 only; reseed its sibling word0 (the phrase opening).
        word1.IsLocked = true;
        word0.NodeSeed = unchecked(9001 + 77777);
        ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(0));

        Assert.False(word0.LastSchematic!.Degrees.SequenceEqual(sibBefore),
            "Locking a word must not freeze its sibling — siblings are off the locked spine.");
    }

    [Fact]
    public void GenerateMelodies_SeedTree_UnchangedSeedTree_RegeneratesIdentically()
    {
        // Reproducibility under regeneration: re-running with the SAME seed tree (no
        // new seed minted) reproduces byte-identical content. This is the contract
        // that lets a saved recipe (which persists the seed tree + node ids) reproduce.
        var before = CaptureUnitWordDegrees(
            ChantMelodyGenerator.GenerateMelodies(BuildTwoUnitSuite(4242), rng: new Random(7)));
        var after = CaptureUnitWordDegrees(
            ChantMelodyGenerator.GenerateMelodies(BuildTwoUnitSuite(4242), rng: new Random(7)));

        Assert.Equal(before.Count, after.Count);
        for (int i = 0; i < before.Count; i++)
            Assert.True(before[i].SequenceEqual(after[i]), $"Unit {i} not reproducible under identical seed tree.");
    }
}
