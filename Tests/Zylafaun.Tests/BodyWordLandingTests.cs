using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D526: a walked ordinary (Body) word ends on the last note it drew from the corpus
/// (D518 first amendment), not merely near it.</summary>
public class BodyWordLandingTests
{
    private static readonly WalkerParameters AimOnly = WalkerParameters.Default with
    {
        OrdinaryWords = WalkerParameters.Default.OrdinaryWords with { LandOnDrawnLastNote = false }
    };

    /// <summary>Mode by mode, the walked words of two notes or more end on the reciting tone about
    /// as often as the corpus's Body last notes do (the table they are drawn from); aiming alone put
    /// more of them there.</summary>
    [Fact]
    public void Walked_Body_words_end_where_the_drawn_notes_put_them()
    {
        double landedGap = 0, aimedGap = 0;
        for (int mode = 1; mode <= 8; mode++)
        {
            int tenor = ModalContract.Get(mode).TenorDegree;
            var line = BodyWordLastNotes.CorpusCounts[mode - 1];
            double table = (double)line[tenor - BodyWordLastNotes.MinDegree] / line.Sum();
            int words = 0, landed = 0, aimed = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 4, new Random(seed * 31 + mode), previousTailDegree: tenor - 2, joinFromCorpus: true);
                var a = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 4, new Random(seed * 31 + mode), previousTailDegree: tenor - 2, joinFromCorpus: true,
                    parameters: AimOnly);
                words++;
                if (d[^1] == tenor) landed++;
                if (a[^1] == tenor) aimed++;
            }
            landedGap += Math.Abs((double)landed / words - table) / 8;
            aimedGap += Math.Abs((double)aimed / words - table) / 8;
        }
        Assert.InRange(landedGap, 0.0, 0.035);
        Assert.True(landedGap < aimedGap, $"landed {landedGap:0.000} not nearer the table than aimed {aimedGap:0.000}");
    }

    /// <summary>The landing never buys an illegal move: every step of a walked Body word stays
    /// within a fifth and is never a tritone.</summary>
    [Fact]
    public void Landing_keeps_every_move_legal()
    {
        for (int mode = 1; mode <= 8; mode++)
        {
            var contract = ModalContract.Get(mode);
            for (int seed = 0; seed < 400; seed++)
            {
                var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 0, new Random(seed * 7 + mode));
                for (int i = 1; i < d.Length; i++)
                {
                    Assert.True(Math.Abs(d[i] - d[i - 1]) <= 4, $"mode {mode} seed {seed}: [{string.Join(",", d)}]");
                    Assert.False(contract.IsTritone(d[i - 1], d[i]), $"mode {mode} seed {seed}: [{string.Join(",", d)}]");
                }
            }
        }
    }
}
