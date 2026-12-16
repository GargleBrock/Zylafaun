using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using W = Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologyReweighting;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The word-morphology profile's settings and tables (D294 seventy-first to eighty-seventh
    /// amendments): the nearest setting wins, the knobs re-weight without adding values, an
    /// untouched knob leaves its table as counted, and every table read from the shipped
    /// library sums to one.
    /// </summary>
    public class WordMorphologyProfileTests
    {
        private static WordMorphologyLibrary Library()
        {
            var read = WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value);
            Assert.Null(read.Problem);
            return read.Library!;
        }

        // ── the nearest setting wins (eighty-seventh amendment) ──

        [Fact]
        public void Resolve_PhraseOverUnitOverSuite_AndTheKindOverAllKinds()
        {
            var suite = new WordMorphologySettings
            {
                AllKinds = new WordKindKnobs { MoveRepeat = 1, MoveUpDown = 2, ApexEarlyLate = 3 },
                ByKind = ImmutableDictionary<string, WordKindKnobs>.Empty.Add("Body", new WordKindKnobs { MoveUpDown = -2 }),
            };
            var unit = new WordMorphologySettings { AllKinds = new WordKindKnobs { MoveRepeat = 5 } };
            var phrase = new WordMorphologySettings
            {
                ByKind = ImmutableDictionary<string, WordKindKnobs>.Empty.Add("Body", new WordKindKnobs { ApexEarlyLate = -1 }),
            };

            var body = WordMorphologySettingsResolver.Resolve("Body", phrase, unit, suite);
            Assert.Equal(5, body.MoveRepeat);        // the unit's "all kinds" over the suite's
            Assert.Equal(-2, body.MoveUpDown);       // the suite's Body over the suite's "all kinds"
            Assert.Equal(-1, body.ApexEarlyLate);    // the phrase's Body over everything below

            var initium = WordMorphologySettingsResolver.Resolve("Initium", phrase, unit, suite);
            Assert.Equal(5, initium.MoveRepeat);
            Assert.Equal(2, initium.MoveUpDown);
            Assert.Equal(3, initium.ApexEarlyLate);
            Assert.Null(initium.InnerHighLow);       // set nowhere: as counted
        }

        [Fact]
        public void Resolve_CountedKnobs_AreTakenKnobByKnob_AndSlidersCellByCell()
        {
            var suite = new WordMorphologySettings
            {
                AllKinds = new WordKindKnobs
                {
                    NoteCount = new CountedFieldKnobs { Low = 2, High = 20 },
                    MoveCells = [new MoveCellSetting(0, 1, 2.0), new MoveCellSetting(0, -1, 3.0)],
                },
            };
            var unit = new WordMorphologySettings
            {
                AllKinds = new WordKindKnobs
                {
                    NoteCount = new CountedFieldKnobs { High = 12 },
                    MoveCells = [new MoveCellSetting(0, 1, 0.5)],
                },
            };

            var k = WordMorphologySettingsResolver.Resolve("Body", null, unit, suite);
            Assert.Equal(2, k.NoteCount!.Low);
            Assert.Null(k.NoteCount.Typical);
            Assert.Equal(12, k.NoteCount.High);
            var cells = k.MoveCells!.Value.ToDictionary(c => (c.Line, c.Move), c => c.Multiplier);
            Assert.Equal(0.5, cells[(0, 1)]);
            Assert.Equal(3.0, cells[(0, -1)]);
        }

        /// <summary>D294 ninety-eighth amendment: the inner-notes table starts at none (one half
        /// before), the moves from each note carrying which notes a word lands on.</summary>
        [Fact]
        public void InnerNotesStrength_StartsAtNone_AndIsTheSuites()
        {
            Assert.Equal(0.0, WordMorphologySettingsResolver.InnerNotesStrength(null));
            Assert.Equal(0.5, WordMorphologySettingsResolver.InnerNotesStrength(new WordMorphologySettings { InnerNotesStrength = 0.5 }));
            Assert.Equal(0.8, WordMorphologySettingsResolver.InnerNotesStrength(new WordMorphologySettings { InnerNotesStrength = 0.8 }));
            Assert.Equal(1.0, WordMorphologySettingsResolver.InnerNotesStrength(new WordMorphologySettings { InnerNotesStrength = 4 }));
        }

        // ── the arithmetic ──

        private static ImmutableDictionary<int, double> Table(params (int V, double S)[] cells)
            => W.SharesOf(cells.Select(c => new WeightedCount(c.V, c.S)));

        [Fact]
        public void Blend_ThirtyOwnWords_AreHalfTheirOwn()
        {
            var prior = new Dictionary<int, double> { [1] = 1.0 };
            var b = W.Blend([new WeightedCount(2, 30)], prior);
            Assert.Equal(0.5, b[1], 9);
            Assert.Equal(0.5, b[2], 9);
            Assert.Equal(1.0, W.Blend(Array.Empty<WeightedCount>(), prior)[1], 9);
        }

        [Fact]
        public void ReweightCounted_LeavesTheTableAsCounted_UntilAKnobMoves()
        {
            var t = Table((1, 5), (2, 20), (3, 40), (4, 20), (6, 15));
            Assert.Equal(t, W.ReweightCounted(t, null));
            Assert.Equal(t, W.ReweightCounted(t, new CountedFieldKnobs()));
            var measured = new CountedFieldKnobs { Low = W.Percentile(t, 10), Typical = W.Percentile(t, 50), High = W.Percentile(t, 90) };
            Assert.Equal(t, W.ReweightCounted(t, measured));
        }

        [Fact]
        public void ReweightCounted_GivesTheRegionsTenFortyFortyTen_AndAddsNoValueSaveAtAnEmptyRegion()
        {
            var t = Table((1, 5), (2, 20), (3, 40), (4, 20), (6, 15));
            var r = W.ReweightCounted(t, new CountedFieldKnobs { Low = 2, Typical = 4, High = 4 });
            Assert.Equal(0.10, r[1], 9);                    // below low
            Assert.Equal(0.40, r[2] + r[3], 9);             // low to typical
            Assert.Equal(0.40, r[4], 9);                    // typical to high
            Assert.Equal(0.10, r[6], 9);                    // above high
            Assert.Equal(20.0 / 60.0 * 0.4, r[2], 9);       // values keep their shares within a region
            Assert.Equal(t.Keys.Order(), r.Keys.Order());   // no value added

            var empty = W.ReweightCounted(t, new CountedFieldKnobs { Low = 0, Typical = 3, High = 7 });
            Assert.Equal(0.10, empty[0], 9);                // nothing below 0: its share on the low knob's value
            Assert.Equal(0.10, empty[7], 9);                // nothing above 7: its share on the high knob's value
            Assert.Equal(1.0, empty.Values.Sum(), 9);
        }

        [Fact]
        public void NamedKnobs_AtZeroChangeNothing_MoveTheirSide_AndNeverFillAnEmptyShare()
        {
            IReadOnlyList<double> contour = [0, 0.4, 0.3, 0.2, 0.1, 0];   // Level and Oscillation empty
            var same = W.Reweight(contour, null, [(0.0, W.RisingFalling), (0.0, W.ArchedStraight)]);
            Assert.Equal(contour, same);

            var rising = W.Reweight(contour, null, [(1.0, W.RisingFalling)]);
            Assert.True(rising[1] + rising[3] > 0.6);
            Assert.Equal(0, rising[0]);
            Assert.Equal(0, rising[5]);
            Assert.Equal(1.0, rising.Sum(), 9);

            var halfAscent = W.Reweight(contour, [1, 0.5, 1, 1, 1, 1], []);
            Assert.Equal(0.2 / 0.8, halfAscent[1], 9);
        }

        [Fact]
        public void TheMoveFeatures_AreAsRuled()
        {
            Assert.Equal(0, W.LeapWidth(1));
            Assert.Equal(1, W.LeapWidth(-2));
            Assert.Equal(3, W.LeapWidth(4));
            Assert.Equal(1, W.TurnBackCarryOn(2, -1));    // after a step up, a step down turns back
            Assert.Equal(-1, W.TurnBackCarryOn(2, 1));    // after a step up, a step up carries on
            Assert.Equal(0, W.TurnBackCarryOn(0, -1));    // the first move has no previous direction
            Assert.Equal(0, W.TurnBackAfterLeap(2, -1));  // only after a third or more
            Assert.Equal(1, W.TurnBackAfterLeap(5, 1));   // after a third or more down, up turns back
            Assert.Equal(1, W.TowardFinal(-7));
            Assert.Equal(0, W.TowardFinal(4));
        }

        // ── the tables read from the shipped library ──

        [Fact]
        public void EveryKindInEveryMode_ReadsTablesThatSumToOne()
        {
            var lib = Library();
            foreach (string kind in lib.Rows.Select(r => r.Kind).Distinct())
            {
                for (int mode = 1; mode <= 8; mode++)
                {
                    var t = WordMorphologyTables.Resolve(lib, kind, mode, recitingTone: 4);
                    Assert.NotNull(t);
                    AssertSumsToOne(t!.NoteCount, $"{kind} m{mode} note count");
                    AssertSumsToOne(t.Entry, $"{kind} m{mode} entry");
                    foreach (var band in t.AmbitusByLengthBand.Where(b => b.Count > 0)) AssertSumsToOne(band, $"{kind} m{mode} ambitus");
                    foreach (var line in t.MoveAfterMove.Where(l => l.Count > 0)) AssertSumsToOne(line, $"{kind} m{mode} moves");
                    if (t.InnerNotes.Count > 0) AssertSumsToOne(t.InnerNotes, $"{kind} m{mode} inner notes");
                    foreach (var g in t.ContourByRangeGroup.Where(g => g.Sum() > 0)) Assert.Equal(1.0, g.Sum(), 6);
                }
            }
        }

        [Fact]
        public void AWellPopulatedRow_WithNoKnob_IsItsOwnCount()
        {
            var lib = Library();
            var row = lib.Rows.First(r => r.Kind == "Body" && r.Mode == 1);
            var t = WordMorphologyTables.Resolve(lib, "Body", 1, recitingTone: 4)!;
            Assert.Equal(W.SharesOf(row.NoteCount).OrderBy(kv => kv.Key), t.NoteCount.OrderBy(kv => kv.Key));
        }

        [Fact]
        public void AThinRow_TakesItsFirstAndLastNotes_FromTheModesOwnWords()
        {
            // Ninety-second amendment: Mediatio in modes 2, 3, 4 and 6 has under 30 words; its
            // landing is the mode's own reciting tone, not the all-modes table's degree 4.
            var lib = Library();
            var all = lib.Rows.First(r => r.Kind == "Mediatio" && r.Mode == 0);
            foreach (int mode in new[] { 2, 3, 4, 6 })
            {
                var row = lib.Rows.First(r => r.Kind == "Mediatio" && r.Mode == mode);
                Assert.True(row.Units < 30, $"mode {mode} has {row.Units} words");
                int tenor = ModalContract.Get(mode).TenorDegree;
                var t = WordMorphologyTables.Resolve(lib, "Mediatio", mode, tenor)!;
                Assert.Equal(W.SharesOf(row.Entry).OrderBy(kv => kv.Key), t.Entry.OrderBy(kv => kv.Key));
                Assert.Equal(W.SharesOf(row.Exit).OrderBy(kv => kv.Key), t.Exit.OrderBy(kv => kv.Key));
                Assert.Equal(tenor, t.Exit.MaxBy(kv => kv.Value).Key);
                // the note count still switches to the all-modes row
                Assert.Equal(W.SharesOf(all.NoteCount).OrderBy(kv => kv.Key), t.NoteCount.OrderBy(kv => kv.Key));
            }
        }

        [Fact]
        public void TheClosingKinds_ReadTheirNearestKindBeneath_AndTheAmenTakesItsJoin()
        {
            var lib = Library();
            var amen = WordMorphologyTables.Resolve(lib, "EmphaticFinalisLandingClosure", 1, recitingTone: 4)!;
            var termination = WordMorphologyTables.Resolve(lib, "Termination", 1, recitingTone: 4)!;
            Assert.NotEmpty(amen.Join);
            Assert.Equal(termination.Join.OrderBy(kv => kv.Key), amen.Join.OrderBy(kv => kv.Key));

            // A tract asked in mode 1 (its rows are modes 2 and 8): the pooled row, read without fail.
            var tract = WordMorphologyTables.Resolve(lib, "FinalisLandingClosure", 1, recitingTone: 4);
            Assert.NotNull(tract);
            Assert.Equal("own landing", tract!.EntryAnchor);
        }

        [Fact]
        public void AKnobOnTheSuite_ReachesTheTablesRead()
        {
            var lib = Library();
            var plain = WordMorphologyTables.Resolve(lib, "Body", 1, recitingTone: 4)!;
            var knobs = WordMorphologySettingsResolver.Resolve("Body",
                new WordMorphologySettings { AllKinds = new WordKindKnobs { MoveRepeat = 1.0 } });
            var more = WordMorphologyTables.Resolve(lib, "Body", 1, recitingTone: 4, knobs)!;
            Assert.True(more.MoveAfterMove[0].GetValueOrDefault(0) > plain.MoveAfterMove[0].GetValueOrDefault(0));
            Assert.Equal(plain.MoveAfterMove[0].Keys.Order(), more.MoveAfterMove[0].Keys.Order());
        }

        private static void AssertSumsToOne(IReadOnlyDictionary<int, double> table, string what)
            => Assert.True(Math.Abs(table.Values.Sum() - 1.0) < 1e-6, $"{what} sums to {table.Values.Sum()}");
    }
}
