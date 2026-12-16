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

/// <summary>D532: an ordinary (Body) word's last note is drawn from the corpus's Body words
/// before the same kind of word as the one that follows it.</summary>
public class BodyWordLastNotesByNextTests
{
    private static double TenorShare(long[][] table)
    {
        long all = 0, onTenor = 0;
        for (int m = 1; m <= 8; m++)
        {
            int tenor = ModalContract.Get(m).TenorDegree;
            var line = table[m - 1];
            all += line.Sum();
            int col = tenor - BodyWordLastNotes.MinDegree;
            if (col >= 0 && col < line.Length) onTenor += line[col];
        }
        return (double)onTenor / all;
    }

    [Fact]
    public void Before_a_closing_word_the_reciting_tone_is_rarest()
    {
        // The corpus's own split (the classifier's axis is the mode's tenor): 5.7% before a
        // closing word, 17.3% before a medial cadence word, 11.1% before any other word.
        double closing = TenorShare(BodyWordLastNotes.BeforeClosingWord);
        double medial = TenorShare(BodyWordLastNotes.BeforeMedialCadenceWord);
        double other = TenorShare(BodyWordLastNotes.BeforeOtherWord);
        Assert.True(closing < other && other < medial, $"{closing:P1} / {other:P1} / {medial:P1}");
    }

    [Fact]
    public void A_walked_ordinary_word_ends_by_the_kind_of_word_after_it()
    {
        long closingAll = 0, closingTenor = 0, medialAll = 0, medialTenor = 0;
        for (int mode = 1; mode <= 8; mode++)
        {
            int tenor = ModalContract.Get(mode).TenorDegree;
            for (int seed = 0; seed < 300; seed++)
            {
                var beforeClosing = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 4, new Random(seed * 31 + mode), nextWordKind: MelodicSegmentKind.Termination);
                var beforeMedial = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 4, new Random(seed * 31 + mode), nextWordKind: MelodicSegmentKind.Mediatio);
                closingAll++; if (beforeClosing[^1] == tenor) closingTenor++;
                medialAll++; if (beforeMedial[^1] == tenor) medialTenor++;
            }
        }
        double closing = (double)closingTenor / closingAll, medial = (double)medialTenor / medialAll;
        Assert.True(closing < medial, $"before a closing word {closing:P1}, before a medial one {medial:P1}");
        Assert.InRange(closing, 0.0, 0.10);
    }

    /// <summary>The shipped tables are the corpus's, measured again from the Cantus Database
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
        var closing = Enumerable.Range(0, 8).Select(_ => new long[width]).ToArray();
        var medial = Enumerable.Range(0, 8).Select(_ => new long[width]).ToArray();
        var other = Enumerable.Range(0, 8).Select(_ => new long[width]).ToArray();

        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var raw = melody.Volpiano;
            var spans = CantusMelodyParser.PitchCharSpans(raw);
            if (spans.Length != degrees.Length) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            // As measured (with the plan's tables): antiphons holding two phrases or more.
            bool divided = false;
            for (int i = 1; i < degrees.Length && !divided; i++)
                for (int k = spans[i - 1].CharEnd; k < spans[i].CharEnd - 1 && k < raw.Length; k++)
                    if (raw[k] >= '0' && raw[k] <= '7') { divided = true; break; }
            if (!divided) continue;
            var words = c.Units.Where(u => u.ChainPosition is null).OrderBy(u => u.NoteIndices[0]).ToList();
            for (int wi = 0; wi + 1 < words.Count; wi++)
            {
                if (words[wi].Kind != MelodicSegmentKind.Body) continue;
                int last = degrees[words[wi].NoteIndices[^1]];
                if (last < BodyWordLastNotes.MinDegree || last > BodyWordLastNotes.MaxDegree) continue;
                var table = words[wi + 1].Kind switch
                {
                    MelodicSegmentKind.Termination => closing,
                    MelodicSegmentKind.Mediatio => medial,
                    _ => other,
                };
                table[r.Mode - 1][last - BodyWordLastNotes.MinDegree]++;
            }
        }
        static string Lines(long[][] t) => string.Join("\n", t.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}"));
        string measured = "closing:\n" + Lines(closing) + "\nmedial:\n" + Lines(medial) + "\nother:\n" + Lines(other);
        for (int m = 0; m < 8; m++)
        {
            Assert.True(BodyWordLastNotes.BeforeClosingWord[m].SequenceEqual(closing[m]), "MEASURED:\n" + measured);
            Assert.True(BodyWordLastNotes.BeforeMedialCadenceWord[m].SequenceEqual(medial[m]), "MEASURED:\n" + measured);
            Assert.True(BodyWordLastNotes.BeforeOtherWord[m].SequenceEqual(other[m]), "MEASURED:\n" + measured);
        }
    }
}
