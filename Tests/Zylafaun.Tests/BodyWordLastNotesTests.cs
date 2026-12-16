using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D518 first amendment: the walker aims a Body word at a last note drawn from the
/// corpus's Body words of its mode.</summary>
public class BodyWordLastNotesTests
{
    [Fact]
    public void A_draw_is_a_last_note_the_mode_holds()
    {
        for (int mode = 1; mode <= 8; mode++)
        {
            var line = BodyWordLastNotes.CorpusCounts[mode - 1];
            Assert.Equal(BodyWordLastNotes.MaxDegree - BodyWordLastNotes.MinDegree + 1, line.Length);
            var rng = new Random(mode);
            for (int i = 0; i < 2000; i++)
            {
                int d = BodyWordLastNotes.Draw(mode, rng)!.Value;
                Assert.InRange(d, BodyWordLastNotes.MinDegree, BodyWordLastNotes.MaxDegree);
                Assert.True(line[d - BodyWordLastNotes.MinDegree] > 0, $"mode {mode}: {d} drawn, never counted");
            }
        }
        Assert.Null(BodyWordLastNotes.Draw(9, new Random(1)));
    }

    /// <summary>The walker's Body words no longer end on the reciting tone more than a real
    /// antiphon's do by much: the corpus 10.6%, the walker before this amendment 28.7%.</summary>
    [Fact]
    public void Walked_Body_words_seldom_end_on_the_reciting_tone()
    {
        int words = 0, onTenor = 0;
        for (int mode = 1; mode <= 8; mode++)
        {
            int tenor = ModalContract.Get(mode).TenorDegree;
            for (int seed = 0; seed < 400; seed++)
            {
                var degrees = StochasticWordGenerator.Generate(
                    mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, null, 0, new Random(seed * 31 + mode));
                if (degrees.Length < 2) continue;
                words++;
                if (degrees[^1] == tenor) onTenor++;
            }
        }
        Assert.InRange((double)onTenor / words, 0.0, 0.22);
    }

    /// <summary>The shipped counts are the corpus's, measured again from the Cantus Database
    /// folder (skipped when it is absent).</summary>
    [Fact]
    public void The_shipped_counts_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();
        int width = BodyWordLastNotes.MaxDegree - BodyWordLastNotes.MinDegree + 1;
        var counts = Enumerable.Range(0, 8).Select(_ => new long[width]).ToArray();
        long outside = 0;

        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            foreach (var w in c.Units.Where(u => u.ChainPosition is null && u.Kind == MelodicSegmentKind.Body))
            {
                int last = degrees[w.NoteIndices[^1]];
                if (last < BodyWordLastNotes.MinDegree || last > BodyWordLastNotes.MaxDegree) { outside++; continue; }
                counts[r.Mode - 1][last - BodyWordLastNotes.MinDegree]++;
            }
        }
        string measured = string.Join("\n", counts.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}")) + $"\n// outside {outside}";
        for (int m = 0; m < 8; m++)
            Assert.True(BodyWordLastNotes.CorpusCounts[m].SequenceEqual(counts[m]), "MEASURED:\n" + measured);
    }
}
