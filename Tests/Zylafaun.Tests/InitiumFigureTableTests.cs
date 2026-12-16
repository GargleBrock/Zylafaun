using System;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Stochastic.CorpusDefaults;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The D248 corpus initium figure tables and their wiring into the walker's
    /// opening mechanism (his 1b(i): figure table sampled by seed, walker
    /// fallback for the uncovered mass and thin modes).
    /// </summary>
    [Collection("WalkerGolden")] // reads the ambient dials — keep out of parallel mutation
    public class InitiumFigureTableTests
    {
        private static readonly WalkerOpeningParameters Opening = WalkerParameters.Default.Opening;

        [Fact]
        public void Tables_ExistForEveryMode_AndCumulateCoherently()
        {
            for (int mode = 1; mode <= 8; mode++)
            {
                var table = InitiumFigureTables.TableFor(
                    mode, Opening.InitiumFigureLength,
                    Opening.InitiumFigureMinCount, Opening.InitiumFigureMinMelodiesPerMode);
                if (table.IsEmpty) return; // corpus absent in this build — nothing to assert

                Assert.True(table.EligibleMelodies > 0);
                int previous = 0;
                foreach (var (degrees, cumulative) in table.Figures)
                {
                    Assert.Equal(Opening.InitiumFigureLength, degrees.Length);
                    Assert.True(cumulative > previous);
                    previous = cumulative;
                }
                // The table mass never exceeds the eligible population.
                Assert.True(previous <= table.EligibleMelodies);
            }
        }

        [Fact]
        public void ThinMode_UsesTheGlobalTable()
        {
            // Mode 6 has 15 known-mode melodies — under the 30 floor, so its
            // table must be the global one (his 3b).
            var mode6 = InitiumFigureTables.TableFor(6, 3, 3, 30);
            var mode0 = InitiumFigureTables.TableFor(0, 3, 3, 30); // no such mode → global
            if (mode6.IsEmpty) return;

            Assert.Equal(mode0.EligibleMelodies, mode6.EligibleMelodies);
            Assert.Equal(
                mode0.Figures.Select(f => string.Join(",", f.Degrees)),
                mode6.Figures.Select(f => string.Join(",", f.Degrees)));
        }

        [Fact]
        public void TryDraw_IsSeedDeterministic()
        {
            var a = InitiumFigureTables.TryDraw(1, Opening, new Random(42));
            var b = InitiumFigureTables.TryDraw(1, Opening, new Random(42));
            Assert.Equal(a is null, b is null);
            if (a is { } fa && b is { } fb)
                Assert.Equal(fa, fb);
        }

        [Fact]
        public void OpeningWalks_BeginWithTableFigures_ForACorpusShareOfSeeds()
        {
            var table = InitiumFigureTables.TableFor(
                1, Opening.InitiumFigureLength,
                Opening.InitiumFigureMinCount, Opening.InitiumFigureMinMelodiesPerMode);
            if (table.IsEmpty) return;

            var figureSet = table.Figures
                .Select(f => string.Join(",", f.Degrees))
                .ToHashSet();

            int figureOpenings = 0;
            const int Seeds = 200;
            for (int seed = 0; seed < Seeds; seed++)
            {
                var word = StochasticWordGenerator.Generate(
                    1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 8, new Random(seed));
                Assert.False(word.IsDefaultOrEmpty);
                if (word.Length >= 3 && figureSet.Contains(string.Join(",", word.Take(3))))
                    figureOpenings++;
            }

            // The mode-1 table covers ~81% of corpus openings; the walk keeps a
            // drawn figure verbatim (pool-clamped), so well over a third of the
            // seeds must open with a table figure. A loose floor keeps this
            // robust to knob tuning while still failing if the wiring dies.
            Assert.True(figureOpenings >= Seeds * 0.35,
                $"only {figureOpenings} of {Seeds} openings began with a table figure");
        }

        [Fact]
        public void OpeningWalk_IsSeedReproducible_WithFiguresOn()
        {
            var a = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate, null, 8, new Random(7));
            var b = StochasticWordGenerator.Generate(
                1, MelodicSegmentKind.Initium, TextureState.SemiOrnate, null, 8, new Random(7));
            // ImmutableArray's IEquatable is reference equality — compare by sequence.
            Assert.True(a.SequenceEqual(b), $"[{string.Join(",", a)}] vs [{string.Join(",", b)}]");
        }
    }
}
