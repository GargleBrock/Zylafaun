using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A word from the profile (D294 seventy-second to eighty-first amendments): the drawn
    /// outline is kept exactly — note count, range, contour, apex third, first and last note —
    /// the hard rules hold, and a seed gives the same word.
    /// </summary>
    public class ProfileWordGeneratorTests
    {
        private static readonly string[] FilledKinds =
        [
            "Body", "WideBody", "Initium", "HighOpening", "Tenor", "Mediatio", "InternalTermination",
            "Termination", "Cauda", "InternalMelisma", "ChainedMelisma", "SoftDescentClosure",
        ];

        private static WordMorphologyLibrary Library()
        {
            var read = WordMorphologyLibraryStore.Read(WordMorphologyLibraryStore.NewestVersion()!.Value);
            Assert.Null(read.Problem);
            return read.Library!;
        }

        private static ProfileWordRequest Request(WordMorphologyLibrary lib, string kind, int mode,
            int? previous = null, int? noteCount = null, int? endNote = null)
        {
            var contract = ModalContract.Get(mode);
            var tables = WordMorphologyTables.Resolve(lib, kind, mode, contract.TenorDegree)!;
            return new ProfileWordRequest
            {
                Tables = tables,
                Context = HeldFillContext.For(mode, recitationWord: kind == "Tenor"),
                PreviousNote = previous,
                NoteCount = noteCount,
                EndNote = endNote,
            };
        }

        [Fact]
        public void ACadenceWord_EndsWithAGregorianFigure_AtItsCorpusRate()
        {
            // Ninety-third amendment: the figure first, drawn by its corpus count. Mode 1's
            // chant-ending Termination: the doubled final (1,0,0) is its commonest figure.
            var lib = Library();
            var row = lib.Rows.First(r => r.Kind == "Termination" && r.Mode == 1);
            double doubled = row.Figures.Where(f => f.Degrees.SequenceEqual([1, 0, 0])).Sum(f => f.Weight)
                / row.Figures.Sum(f => f.Weight);
            var rng = new Random(93);
            int long3 = 0, endsDoubled = 0;
            for (int i = 0; i < 1500; i++)
            {
                var w = ProfileWordGenerator.Generate(Request(lib, "Termination", 1), rng);
                Assert.NotNull(w);
                Assert.False(w!.FigureFromUserCells);
                var d = w.Degrees.ToArray();
                Assert.Equal(0, d[^1]);
                if (d.Length < 3) continue;
                long3++;
                Assert.Contains(row.Figures, f => f.Degrees.SequenceEqual(d[^3..]));
                Assert.Equal(w.ClosingFigure.ToArray(), d[^3..]);
                if (d[^3..].SequenceEqual([1, 0, 0])) endsDoubled++;
            }
            Assert.InRange((double)endsDoubled / long3, doubled - 0.06, doubled + 0.06);
        }

        [Fact]
        public void TheSlider_DrawsTheUsersCells_WithItsChance()
        {
            var lib = Library();
            var userSet = new FunctionalCellSet
            {
                Id = "test-user-cells", Mode = 1, Function = CellFunction.PhraseFinal, Provenance = "user",
                Cells = [new SyllableCell { FinalRelative = [3, 1, 0] }],
            };
            var systemSet = new FunctionalCellSet
            {
                Id = "M1_test", Mode = 1, Function = CellFunction.PhraseFinal, Provenance = "system",
                Cells = [new SyllableCell { FinalRelative = [2, 1, 0] }],
            };
            var cells = ClosingFigures.UserCellsFor("Termination", 1, [userSet, systemSet]);
            Assert.Equal([3, 1, 0], Assert.Single(cells).Degrees.ToArray());
            Assert.Empty(ClosingFigures.UserCellsFor("Mediatio", 1, [userSet]));

            foreach (double p in new[] { 0.0, 0.5, 1.0 })
            {
                var knobs = new WordKindKnobs { UserCellProbability = p };
                var tables = WordMorphologyTables.Resolve(lib, "Termination", 1, ModalContract.Get(1).TenorDegree, knobs)!;
                Assert.Equal(p, tables.UserCellProbability);
                var rng = new Random(7);
                int fromUser = 0, eligible = 0;
                for (int i = 0; i < 800; i++)
                {
                    var w = ProfileWordGenerator.Generate(new ProfileWordRequest
                    {
                        Tables = tables,
                        Context = HeldFillContext.For(1, recitationWord: false),
                        UserCells = cells,
                    }, rng);
                    Assert.NotNull(w);
                    if (w!.Degrees.Length < 3) { Assert.False(w.FigureFromUserCells); continue; }  // the cell is longer than the word
                    eligible++;
                    if (!w.FigureFromUserCells) continue;
                    fromUser++;
                    Assert.Equal([3, 1, 0], w.Degrees.ToArray()[^3..]);
                }
                Assert.InRange((double)fromUser / eligible, p - 0.06, p + 0.06);
            }
        }

        [Fact]
        public void AFigureThatBreaksAHardRule_IsNeverDrawn()
        {
            // Ninety-fourth amendment: the hard rules hold inside the closing figure. Mode 3:
            // the user's only cells hold a tritone between neighbours and a leap of a sixth.
            var lib = Library();
            var contract = ModalContract.Get(3);
            var (a, b) = Enumerable.Range(-3, 12).SelectMany(x => Enumerable.Range(x - 4, 9).Select(y => (x, y)))
                .First(p => p.x != p.y && Math.Abs(p.x - p.y) <= HeldWordFill.MaxMove && contract.IsTritone(p.x, p.y)
                    && p.x >= contract.AmbitusFloor && p.y >= contract.AmbitusFloor
                    && p.x <= contract.Ambitusceiling && p.y <= contract.Ambitusceiling);
            var set = new FunctionalCellSet
            {
                Id = "test-faulty-cells", Mode = 3, Function = CellFunction.PhraseFinal, Provenance = "user",
                Cells = [new SyllableCell { FinalRelative = [a, b] }, new SyllableCell { FinalRelative = [5, 0] }],
            };
            var cells = ClosingFigures.UserCellsFor("Termination", 3, [set]);
            Assert.Equal(2, cells.Length);
            Assert.True(HeldWordFill.BreaksNeighbourRule([a, b], contract));
            Assert.True(HeldWordFill.BreaksNeighbourRule([5, 0], contract));

            var tables = WordMorphologyTables.Resolve(lib, "Termination", 3, contract.TenorDegree,
                new WordKindKnobs { UserCellProbability = 1.0 })!;
            var rng = new Random(94);
            for (int i = 0; i < 300; i++)
            {
                var w = ProfileWordGenerator.Generate(new ProfileWordRequest
                {
                    Tables = tables, Context = HeldFillContext.For(3, recitationWord: false), UserCells = cells,
                }, rng);
                Assert.NotNull(w);
                Assert.False(w!.FigureFromUserCells);
                Assert.False(HeldWordFill.BreaksNeighbourRule(w.Degrees, contract));
            }
        }

        [Fact]
        public void EveryWord_KeepsItsOutline_AndTheHardRules()
        {
            var lib = Library();
            var opt = WordMorphologyMeasurementOptions.Default;
            var rng = new Random(20261102);
            int made = 0, missed = 0, missedInThinRows = 0;
            var misses = new List<string>();
            foreach (var kind in FilledKinds)
                for (int mode = 1; mode <= 8; mode++)
                {
                    var contract = ModalContract.Get(mode);
                    // D465: read correctly, some rows rest on one or two chants (the mode-5
                    // chained melisma on one); their entry and exit cannot meet every previous
                    // note, and such a word is made by the walker (D294 ninety-fifth
                    // amendment). Every word must still keep its outline and the hard rules;
                    // the share made is counted over rows of three chants or more.
                    bool thin = (lib.Rows.FirstOrDefault(r => r.Kind == kind && r.Mode == mode)?.Units ?? 0) < 3;
                    for (int i = 0; i < 25; i++)
                    {
                        int? prev = i % 3 == 0 ? null : rng.Next(-2, 6);
                        var word = ProfileWordGenerator.Generate(Request(lib, kind, mode, prev), rng);
                        if (word is null)
                        {
                            if (thin) { missedInThinRows++; continue; }
                            missed++; misses.Add($"{kind} m{mode} prev {prev?.ToString() ?? "none"}");
                            continue;
                        }
                        made++;
                        var d = word.Degrees.ToArray();
                        var o = word.Outline;
                        string at = $"{kind} mode {mode} [{string.Join(",", d)}]";
                        Assert.True(d.Length == o.NoteCount, at);
                        Assert.True(d[0] == o.Start && d[^1] == o.End, at);
                        Assert.True(d.Max() - d.Min() == o.Ambitus, at);
                        Assert.True(WordMorphologyMeasurementService.ClassifyContour(d, opt) == o.Contour, at);
                        if (o.ApexThird is int a)
                            Assert.True(WordMorphologyMeasurementService.ApexThirdOf(d, opt) == a, at);
                        Assert.All(d, x => Assert.InRange(x, contract.AmbitusFloor, contract.Ambitusceiling));
                        for (int k = 1; k < d.Length; k++)
                        {
                            Assert.True(Math.Abs(d[k] - d[k - 1]) <= HeldWordFill.MaxMove, at);
                            Assert.False(contract.IsTritone(d[k - 1], d[k]), at);
                        }
                        Assert.False(MelodicGrammarAnalyzer.ContainsFramedTritone(d, contract), at);
                        if (prev is int p)
                        {
                            Assert.True(Math.Abs(d[0] - p) <= HeldWordFill.MaxMove, at);
                            Assert.False(contract.IsTritone(p, d[0]), at);
                        }
                    }
                }
            Assert.True(missed * 100 < made, $"{missed} words of {made + missed} could not be made: {string.Join("; ", misses)}");
            Assert.True(missedInThinRows <= 4 * 25, $"{missedInThinRows} words of rows resting on fewer than three chants could not be made");
        }

        [Fact]
        public void TheSameSeed_GivesTheSameWord()
        {
            var lib = Library();
            var a = ProfileWordGenerator.Generate(Request(lib, "Body", 1, previous: 2), new Random(7));
            var b = ProfileWordGenerator.Generate(Request(lib, "Body", 1, previous: 2), new Random(7));
            Assert.NotNull(a);
            Assert.Equal(a!.Degrees.ToArray(), b!.Degrees.ToArray());
            Assert.Equal(a.Outline, b.Outline);
        }

        [Fact]
        public void AGivenNoteCount_AndAGivenLastNote_AreKept()
        {
            var lib = Library();
            var rng = new Random(11);
            for (int i = 0; i < 40; i++)
            {
                int count = 2 + i % 9;
                var word = ProfileWordGenerator.Generate(Request(lib, "Body", 8, previous: 3, noteCount: count, endNote: 3), rng);
                Assert.NotNull(word);
                Assert.Equal(count, word!.Degrees.Length);
                Assert.Equal(3, word.Degrees[^1]);
            }
        }

        [Fact]
        public void ARecitationWord_SitsOnTheRecitingTone()
        {
            var lib = Library();
            var rng = new Random(5);
            int tenor = ModalContract.Get(8).TenorDegree;
            double inner = 0, onTenor = 0;
            for (int i = 0; i < 200; i++)
            {
                var word = ProfileWordGenerator.Generate(Request(lib, "Tenor", 8, previous: tenor), rng);
                if (word is null) continue;
                for (int k = 1; k < word.Degrees.Length - 1; k++)
                {
                    inner++;
                    if (word.Degrees[k] == tenor) onTenor++;
                }
            }
            Assert.True(inner > 0);
            Assert.True(onTenor / inner > 0.4, $"{onTenor / inner:P1} of a recitation word's inner notes on the reciting tone");
        }
    }
}
