using System;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>D524: the Walker's ordinary (Body) words take their note count from the corpus's Body
/// words of their mode, and may repeat a note at the corpus's rate.</summary>
public class BodyWordNoteCountsTests
{
    private static ImmutableArray<int> Walk(int mode, int seed, MelodicSegmentKind kind = MelodicSegmentKind.Body,
        WalkerParameters? parameters = null, int count = 0) =>
        StochasticWordGenerator.Generate(mode, kind, TextureState.SemiOrnate, null, count,
            new Random(seed * 31 + mode), parameters: parameters);

    [Fact]
    public void A_draw_is_a_note_count_the_mode_holds()
    {
        for (int mode = 1; mode <= 8; mode++)
        {
            var line = BodyWordNoteCounts.CorpusCounts[mode - 1];
            Assert.Equal(BodyWordNoteCounts.MaxNotes, line.Length);
            var rng = new Random(mode);
            for (int i = 0; i < 2000; i++)
                Assert.InRange(BodyWordNoteCounts.Draw(mode, rng)!.Value, 1, BodyWordNoteCounts.MaxNotes);
        }
        Assert.Null(BodyWordNoteCounts.Draw(9, new Random(1)));
    }

    /// <summary>The walked Body words are as long as the corpus's (3.31 notes, one in five a single
    /// note), where the even three-to-six draw gave 4.5 and never one note.</summary>
    [Fact]
    public void Walked_Body_words_are_as_long_as_the_corpus_words()
    {
        long words = 0, notes = 0, single = 0;
        for (int mode = 1; mode <= 8; mode++)
            for (int seed = 0; seed < 400; seed++)
            {
                var d = Walk(mode, seed);
                words++; notes += d.Length;
                if (d.Length == 1) single++;
            }
        Assert.InRange((double)notes / words, 3.0, 3.6);
        Assert.InRange((double)single / words, 0.15, 0.25);
    }

    private static (long Notes, long Repeats) CountRepeats(ImmutableArray<int> d)
    {
        long r = 0;
        for (int i = 1; i < d.Length; i++) if (d[i] == d[i - 1]) r++;
        return (d.Length, r);
    }

    /// <summary>A walked Body word repeats notes (the corpus: 12.4% of its notes); with both repeat
    /// weights at 0 it all but never does, as before D524 (the walk's last resort, when every other
    /// note is refused, is still to repeat the note before); and a raised weight stops at the run
    /// cap, which only that last resort can pass.</summary>
    [Fact]
    public void Body_words_repeat_notes_by_their_weights_and_run_cap()
    {
        var refused = WalkerParameters.Default with
        {
            OrdinaryWords = new WalkerOrdinaryWordParameters { RepeatWeight = 0, LastNoteRepeatWeight = 0 }
        };
        var capped = WalkerParameters.Default with
        {
            OrdinaryWords = new WalkerOrdinaryWordParameters { RepeatWeight = 4, LastNoteRepeatWeight = 8, RepeatRunMax = 2 }
        };
        long notes = 0, repeats = 0, noneNotes = 0, noneRepeats = 0, cappedRuns = 0, cappedWords = 0;
        for (int mode = 1; mode <= 8; mode++)
            for (int seed = 0; seed < 300; seed++)
            {
                var (n, r) = CountRepeats(Walk(mode, seed, count: 6));
                notes += n; repeats += r;
                var (nn, nr) = CountRepeats(Walk(mode, seed, parameters: refused, count: 6));
                noneNotes += nn; noneRepeats += nr;

                var c = Walk(mode, seed, parameters: capped, count: 8);
                cappedWords++;
                for (int i = 2; i < c.Length; i++)
                    if (c[i] == c[i - 1] && c[i - 1] == c[i - 2]) { cappedRuns++; break; }
            }
        Assert.InRange((double)repeats / notes, 0.06, 0.25);
        Assert.InRange((double)noneRepeats / noneNotes, 0.0, 0.01);
        Assert.InRange((double)cappedRuns / cappedWords, 0.0, 0.02);
    }

    /// <summary>The other kinds keep the ban on a repeated note (the recitation's licence apart;
    /// the walk's last resort repeats a note there too, rarely). An Initium is walked with the
    /// corpus opening figures off: those figures are copied from the corpus as they stand, repeats
    /// and all (D248).</summary>
    [Fact]
    public void Other_kinds_still_almost_never_repeat_a_note()
    {
        var noFigures = WalkerParameters.Default with
        {
            Opening = WalkerParameters.Default.Opening with { UseCorpusInitiumFigures = false }
        };
        // The opening word (Initium) may repeat a note since the D435 fifth amendment
        // (OpeningWordReachTests.A_long_opening_word_may_repeat_a_note); the cadence words still not.
        foreach (var kind in new[] { MelodicSegmentKind.Mediatio, MelodicSegmentKind.Termination })
        {
            long notes = 0, repeats = 0;
            for (int mode = 1; mode <= 8; mode++)
                for (int seed = 0; seed < 200; seed++)
                {
                    var (n, r) = CountRepeats(Walk(mode, seed, kind, noFigures, count: 5));
                    notes += n; repeats += r;
                }
            Assert.InRange((double)repeats / notes, 0.0, 0.01);
        }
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
        var counts = Enumerable.Range(0, 8).Select(_ => new long[BodyWordNoteCounts.MaxNotes]).ToArray();
        long longer = 0;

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
                int n = w.NoteIndices.Length;
                if (n > BodyWordNoteCounts.MaxNotes) { longer++; continue; }
                counts[r.Mode - 1][n - 1]++;
            }
        }
        string measured = string.Join("\n", counts.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}")) + $"\n// longer {longer}";
        for (int m = 0; m < 8; m++)
            Assert.True(BodyWordNoteCounts.CorpusCounts[m].SequenceEqual(counts[m]), "MEASURED:\n" + measured);
    }
}
