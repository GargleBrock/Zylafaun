using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D525: an ordinary (Body) word that opens a phrase starts on a note drawn from the
/// corpus's phrase-opening Body words of its mode, and the phrase type's opening window does not
/// move it.</summary>
public class BodyWordOpeningNotesTests
{
    [Fact]
    public void A_draw_is_a_first_note_the_mode_holds()
    {
        for (int mode = 1; mode <= 8; mode++)
        {
            var line = BodyWordOpeningNotes.CorpusCounts[mode - 1];
            Assert.Equal(BodyWordOpeningNotes.MaxDegree - BodyWordOpeningNotes.MinDegree + 1, line.Length);
            var rng = new Random(mode);
            for (int i = 0; i < 2000; i++)
            {
                int d = BodyWordOpeningNotes.Draw(mode, rng)!.Value;
                Assert.True(line[d - BodyWordOpeningNotes.MinDegree] > 0, $"mode {mode}: {d} drawn, never counted");
            }
        }
        Assert.Null(BodyWordOpeningNotes.Draw(9, new Random(1)));
    }

    /// <summary>A walked Body word with no word before it starts on many notes, on the reciting
    /// tone about as often as the corpus's phrase openings (17.2%); with the knob off it starts on
    /// the mediant every time, as before D525.</summary>
    [Fact]
    public void A_phrase_opening_Body_word_starts_where_the_corpus_openings_do()
    {
        var off = WalkerParameters.Default with
        {
            OrdinaryWords = WalkerParameters.Default.OrdinaryWords with { OpeningNoteFromCorpus = false }
        };
        long words = 0, onTenor = 0;
        for (int mode = 1; mode <= 8; mode++)
        {
            var contract = ModalContract.Get(mode);
            var firsts = new HashSet<int>();
            for (int seed = 0; seed < 300; seed++)
            {
                var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 4, new Random(seed * 31 + mode));
                firsts.Add(d[0]);
                words++;
                if (d[0] == contract.TenorDegree) onTenor++;

                var old = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                    null, 4, new Random(seed * 31 + mode), parameters: off);
                Assert.Equal(contract.MediantDegree, old[0]);
            }
            Assert.True(firsts.Count >= 5, $"mode {mode}: only {firsts.Count} first notes");
        }
        Assert.InRange((double)onTenor / words, 0.08, 0.30);
    }

    /// <summary>The phrase type's opening window does not move a walked Body word that opens a
    /// Progressive phrase (window: the reciting tone and the step above), so most of them start
    /// below it; an Initium opening an Intonation phrase is still held to its window.</summary>
    [Fact]
    public void The_opening_window_leaves_a_walked_Body_opening_alone()
    {
        const int mode = 1;
        var modal = ModalContract.Get(mode);
        var behavior = new DefaultMelodicSegmentBehavior(MelodicSegmentKind.Body);
        int below = 0, n = 0;
        for (int seed = 0; seed < 200; seed++)
        {
            var request = new MelodicSegmentRequest
            {
                SegmentKind = MelodicSegmentKind.Body,
                Behavior = MelodicSegmentBehaviorRegistry.ForKind(MelodicSegmentKind.Body),
                Mode = mode,
                FinalisMidi = 62,
                Texture = TextureState.SemiOrnate,
                Hint = RealizationHint.Stochastic,
                TargetDegreeCount = 4,
                Rng = new Random(seed),
                PhraseContract = PhraseRealizationContract.For(PhraseTypeKind.Progressive, modal, PhraseWordPosition.First)
            };
            var result = behavior.Generate(request);
            if (result.Degrees.IsDefaultOrEmpty) continue;
            n++;
            if (result.Degrees[0] < modal.TenorDegree) below++;
        }
        Assert.True(n > 150);
        Assert.InRange((double)below / n, 0.5, 1.0);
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
        int width = BodyWordOpeningNotes.MaxDegree - BodyWordOpeningNotes.MinDegree + 1;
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
            var phraseStarts = MorphologyCorpusPhraseSegmenter.Segment(melody, segOptions, cadenceTable)
                .Where(sp => !sp.NoteIndices.IsDefaultOrEmpty).Select(sp => sp.NoteIndices[0]).Where(i => i > 0).ToHashSet();
            foreach (var w in c.Units.Where(u => u.ChainPosition is null && u.Kind == MelodicSegmentKind.Body
                && phraseStarts.Contains(u.NoteIndices[0])))
            {
                int first = degrees[w.NoteIndices[0]];
                if (first < BodyWordOpeningNotes.MinDegree || first > BodyWordOpeningNotes.MaxDegree) { outside++; continue; }
                counts[r.Mode - 1][first - BodyWordOpeningNotes.MinDegree]++;
            }
        }
        string measured = string.Join("\n", counts.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}")) + $"\n// outside {outside}";
        for (int m = 0; m < 8; m++)
            Assert.True(BodyWordOpeningNotes.CorpusCounts[m].SequenceEqual(counts[m]), "MEASURED:\n" + measured);
    }
}
