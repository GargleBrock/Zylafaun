using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Words;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The word store (D288 first to fourth amendments, D374) and the Realization Vector's
    /// Centonization end drawing from it (D375, built 2026-11-09 at his "fix that").
    /// </summary>
    public class WordStoreTests
    {
        private static CantusChantCorpus Catalogue()
            => CantusChantCorpus.FromCatalogue(CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus()!);

        private static readonly Lazy<WordStore> Fresh = new(() => WordStoreBuilder.Build(Catalogue()));

        /// <summary>
        /// The shipped store is what the builder gives today. When this fails the corpus or a
        /// rule has changed: rebuild the file with the development run
        /// (ZYLAFAUN_WORD_STORE = the path of Resources\WordStore\word-store.json).
        /// </summary>
        [Fact]
        public void TheShippedStore_MatchesAFreshBuild_AndADevelopmentRunWritesIt()
        {
            string? path = Environment.GetEnvironmentVariable(WordStoreBuilder.OutputPathVariable);
            if (!string.IsNullOrEmpty(path))
            {
                File.WriteAllText(path, WordStoreBuilder.Serialize(Fresh.Value));
                var summary = Fresh.Value.Entries
                    .GroupBy(e => (e.Mode, e.Position))
                    .OrderBy(g => g.Key.Mode).ThenBy(g => g.Key.Position)
                    .Select(g => $"mode {g.Key.Mode} {g.Key.Position}: {g.Count()} words, {g.Sum(e => e.Count)} occurrences");
                File.WriteAllLines(path + ".summary.txt", summary);
                return;
            }

            string shipped = Path.Combine(WordStore.DefaultFolder, WordStore.FileName);
            Assert.True(File.Exists(shipped), $"the word store is not shipped at {shipped}");
            Assert.Equal(WordStoreBuilder.Serialize(Fresh.Value), File.ReadAllText(shipped));
        }

        [Fact]
        public void Every_stored_word_is_loose_merged_and_whole()
        {
            var store = Fresh.Value;
            Assert.NotEmpty(store.Entries);
            Assert.Equal(WordStoreBuilder.DefaultMaxSharePercent, store.MaxSharePercent);

            // Identical words are one entry with a count (D288 first amendment).
            Assert.Equal(store.Entries.Length, store.Entries
                .Select(e => (e.Position, e.Mode, string.Join(",", e.Degrees), string.Join(",", e.Syllables)))
                .Distinct().Count());
            Assert.All(store.Entries, e =>
            {
                Assert.Equal(e.Degrees.Length, e.Syllables.Sum());
                Assert.InRange(e.Mode, 1, 8);
                Assert.True(e.Count >= e.Chants && e.Chants >= 1);
            });
            // A chant's last word ends on its final.
            Assert.All(store.Entries.Where(e => e.Position == WordStorePosition.Cadence),
                e => Assert.Equal(0, e.Degrees[^1]));
            // Every mode has words to open, to go on with, and to close.
            for (int mode = 1; mode <= 8; mode++)
                foreach (var p in new[] { WordStorePosition.Initium, WordStorePosition.Internal, WordStorePosition.Cadence })
                    Assert.NotEmpty(store.Lookup(p, mode));
        }

        [Fact]
        public void The_quarter_rule_leaves_out_words_that_are_most_of_their_chant()
        {
            // D288 fourth amendment: a word of a quarter or more of its chant's notes is not
            // stored. With the rule loosened to the whole chant, more words come in.
            var loose = WordStoreBuilder.Build(Catalogue(), maxSharePercent: 101);
            Assert.True(loose.Entries.Length > Fresh.Value.Entries.Length);
        }

        [Fact]
        public void The_frequency_floor_is_off_by_default_and_narrows_the_pool_when_on()
        {
            var store = Fresh.Value;
            Assert.False(WordStore.FrequencyFloorOn);
            int all = store.Lookup(WordStorePosition.Internal, 1).Count;
            try
            {
                WordStore.FrequencyFloorOn = true;
                var floored = store.Lookup(WordStorePosition.Internal, 1);
                Assert.True(floored.Count < all);
                Assert.All(floored, e => Assert.True(e.Chants >= WordStore.FrequencyFloorChants));
            }
            finally { WordStore.FrequencyFloorOn = false; }
        }

        private static int StoreWords(ChantSuiteNode root, int seeds, Func<ChantSuiteNode, ChantUnitNode>? unit = null)
        {
            int count = 0;
            for (int seed = 0; seed < seeds; seed++)
            {
                root.Children.Clear();
                root.Children.Add(unit?.Invoke(root) ?? ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
                foreach (var u in ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed)))
                    count += u.Words.Count(w => w.Schematic.SupplyRoute == Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusWordQuery);
            }
            return count;
        }

        [Fact]
        public void The_Centonization_end_draws_words_from_the_store_and_the_Stochastic_end_none()
        {
            var centonization = new ChantSuiteNode { RealizationAlpha = 0.0, RealizationBeta = 1.0 };
            var stochastic = new ChantSuiteNode { RealizationAlpha = 1.0, RealizationBeta = 0.0 };
            int drawn = StoreWords(centonization, 10);
            Assert.True(drawn >= 45, $"only {drawn} of 90 words came from the store at the Centonization end");
            Assert.Equal(0, StoreWords(stochastic, 10));
        }

        [Fact]
        public void A_stored_Tenor_word_recites_and_a_stored_Body_word_does_not()
        {
            // D288 second amendment item 1: the finer kind is read from the word's notes at use.
            var root = new ChantSuiteNode { RealizationAlpha = 0.0, RealizationBeta = 1.0 };
            int tenor = Services.Generators.GregorianChant.Modal.ModalContract.Get(1).TenorDegree;
            int tenorWords = 0;
            for (int seed = 0; seed < 10; seed++)
            {
                root.Children.Clear();
                root.Children.Add(ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1));
                foreach (var w in ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed))[0].Words)
                {
                    if (w.Schematic.SupplyRoute != Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusWordQuery) continue;
                    if (w.Segment != Views.Controls.StructuralTimeline.MelodicSegmentKind.Tenor) continue;
                    tenorWords++;
                    var d = w.Schematic.Degrees;
                    Assert.True(d.Count(x => x == tenor) * 10 >= d.Length * 6, $"stored Tenor word {string.Join(",", d)} does not recite");
                }
            }
            Assert.True(tenorWords > 0, "no Tenor word came from the store");
        }

        [Fact]
        public void The_most_specific_slider_wins()
        {
            // The suite at Stochastic; one word at Centonization: only that word is drawn.
            var root = new ChantSuiteNode { RealizationAlpha = 1.0, RealizationBeta = 0.0 };
            WordNode? marked = null;
            int markedFromStore = 0, othersFromStore = 0;
            for (int seed = 0; seed < 10; seed++)
            {
                root.Children.Clear();
                var unit = ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1);
                marked = unit.Children.OfType<PhraseNode>().First().Children.OfType<WordNode>().ElementAt(1);
                marked.RealizationAlpha = 0.0;
                marked.RealizationBeta = 1.0;
                root.Children.Add(unit);
                var words = ChantMelodyGenerator.GenerateMelodies(root, rng: new Random(seed))[0].Words;
                for (int i = 0; i < words.Count; i++)
                {
                    bool fromStore = words[i].Schematic.SupplyRoute == Services.Generators.GregorianChant.NoteRoles.ChantNoteOrigin.CorpusWordQuery;
                    if (i == 1) { if (fromStore) markedFromStore++; }
                    else if (fromStore) othersFromStore++;
                }
            }
            Assert.True(markedFromStore >= 5, $"the marked word came from the store in {markedFromStore} of 10 seeds");
            Assert.Equal(0, othersFromStore);
        }

        [Fact]
        public void The_unit_slider_reaches_the_standard_generator()
        {
            var root = new ChantSuiteNode { RealizationAlpha = 1.0, RealizationBeta = 0.0 };
            int drawn = StoreWords(root, 10, _ =>
            {
                var unit = ChantTestTrees.MultiPhraseUnit(ChantLevelKind.Antiphon, mode: 1);
                unit.RealizationAlpha = 0.0;
                unit.RealizationBeta = 1.0;
                return unit;
            });
            Assert.True(drawn >= 45, $"only {drawn} of 90 words came from the store with the unit at Centonization");
        }
    }
}
