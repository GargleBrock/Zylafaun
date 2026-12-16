using System;
using System.Collections.Generic;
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

/// <summary>D435 second amendment: the antiphon's opening word takes its note count from the
/// corpus's opening words of its mode, and a two-note opening its first note from the corpus's
/// two-note openings of the mode that end on its drawn last note.</summary>
public class OpeningWordNoteCountsTests
{
    [Fact]
    public void Every_mode_draws_a_count_of_one_to_ten()
    {
        var rng = new Random(3);
        foreach (int mode in Enumerable.Range(1, 8))
            for (int i = 0; i < 200; i++)
                Assert.InRange(OpeningWordNoteCounts.Draw(mode, rng)!.Value, 1, OpeningWordNoteCounts.MaxNotes);
        Assert.Null(OpeningWordNoteCounts.Draw(9, rng));
    }

    [Fact]
    public void The_table_holds_every_two_note_opening_once()
    {
        // The two-note openings of a mode are the table's two-note column.
        for (int m = 1; m <= 8; m++)
            Assert.Equal(OpeningWordNoteCounts.ByMode[m - 1][1],
                OpeningWordNoteCounts.TwoNoteOpenings.Where(e => e.Mode == m).Sum(e => e.Count));
        Assert.Equal(OpeningWordNoteCounts.TwoNoteOpenings.Length,
            OpeningWordNoteCounts.TwoNoteOpenings.Select(e => (e.Mode, e.First, e.Last)).Distinct().Count());
    }

    private static double[] LengthShares(WalkerParameters parameters, int mode)
    {
        var shares = new double[5]; // 1, 2, 3, 4+ notes, and the walks that came back empty
        int n = 600;
        for (int seed = 0; seed < n; seed++)
        {
            var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 0, new Random(seed), parameters: parameters, nextWordKind: MelodicSegmentKind.Body);
            shares[d.Length == 0 ? 4 : Math.Min(d.Length, 4) - 1] += 1.0 / n;
        }
        return shares;
    }

    /// <summary>D435 eighth amendment: at the start the opening word before an ordinary word is as
    /// long as the corpus's opening words before any other word; with "Length by the next word" off,
    /// as the second amendment's table (every next kind, ten notes and more counted as ten).</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_drawn_opening_word_is_as_long_as_the_corpus_opening_words(bool byNextWord)
    {
        var parameters = WalkerParameters.Default with
        {
            Opening = WalkerParameters.Default.Opening with { LengthByNextWord = byNextWord }
        };
        foreach (int mode in new[] { 1, 2, 3, 6, 8 })
        {
            var line = byNextWord
                ? OpeningWordNoteCounts.ByModeAndNextKind[mode - 1][OpeningWordNoteCounts.NextKindLine(MelodicSegmentKind.Body)]
                : OpeningWordNoteCounts.ByMode[mode - 1];
            double total = line.Sum();
            double corpusFourOrMore = line.Skip(3).Sum() / total;
            var shares = LengthShares(parameters, mode);
            Assert.True(Math.Abs(shares[3] - corpusFourOrMore) < 0.06,
                $"mode {mode}: four notes or more {shares[3]:P1}, corpus {corpusFourOrMore:P1}");
            Assert.True(Math.Abs(shares[2] - line[2] / total) < 0.05,
                $"mode {mode}: three notes {shares[2]:P1}, corpus {line[2] / total:P1}");
        }
    }

    [Fact]
    public void With_the_knob_off_the_opening_word_has_two_to_four_notes()
    {
        var before = WalkerParameters.Default with
        {
            Opening = WalkerParameters.Default.Opening with { NoteCountFromCorpus = false }
        };
        var shares = LengthShares(before, 1);
        Assert.Equal(0.0, shares[0]);
        Assert.True(shares[3] < 0.7, $"four notes {shares[3]:P1}");
    }

    [Fact]
    public void A_two_note_opening_is_a_corpus_two_note_opening_ending_on_its_drawn_note()
    {
        long onTenor = 0, fromCorpus = 0, all = 0;
        var corpus = OpeningWordNoteCounts.TwoNoteOpenings.Select(e => (e.Mode, e.First, e.Last)).ToHashSet();
        for (int mode = 1; mode <= 8; mode++)
        {
            var modal = ModalContract.Get(mode);
            for (int seed = 0; seed < 150; seed++)
            {
                var d = StochasticWordGenerator.Generate(mode, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                    null, 2, new Random(seed * 17 + mode), nextWordKind: MelodicSegmentKind.Termination);
                Assert.Equal(2, d.Length);
                all++;
                if (d[1] == modal.TenorDegree) onTenor++;
                bool real = corpus.Contains((mode, d[0], d[1]));
                if (real) fromCorpus++;
                // Where no corpus pair fits, the old intonation from the final (to the reciting
                // tone where it lies within a fifth).
                Assert.True(real || d[0] == 0,
                    $"mode {mode} seed {seed}: [{string.Join(",", d)}]");
            }
        }
        // Before a closing word the corpus's opening words end on the reciting tone 7.6% of the
        // time; under D435 every two-note opening did.
        Assert.True((double)onTenor / all < 0.5, $"two-note openings ending on the reciting tone {(double)onTenor / all:P1}");
        Assert.True((double)fromCorpus / all > 0.6, $"two-note openings written as in the corpus {(double)fromCorpus / all:P1}");
    }

    [Fact]
    public void A_one_note_opening_is_its_drawn_last_note()
    {
        var notes = new HashSet<int>();
        for (int seed = 0; seed < 200; seed++)
        {
            var d = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Initium, TextureState.SemiOrnate,
                null, 1, new Random(seed), nextWordKind: MelodicSegmentKind.Body);
            Assert.Single(d);
            notes.Add(d[0]);
        }
        Assert.True(notes.Count >= 3, $"one-note openings: {string.Join(",", notes)}");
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
        var counts = Enumerable.Range(0, 8).Select(_ => new long[OpeningWordNoteCounts.MaxNotes]).ToArray();
        var pairs = new Dictionary<(int Mode, int First, int Last), long>();
        // D435 eighth amendment: whole lengths, no upper limit, by mode and the next word's kind.
        var byNext = Enumerable.Range(0, 8).Select(_ => Enumerable.Range(0, 3).Select(_ => new Dictionary<int, long>()).ToArray()).ToArray();

        foreach (var r in corpus.Records)
        {
            if (r.Genre != "A" || !r.HasMelody || !r.IsFullMelody() || r.HasMissingMusicMarker()
                || r.Mode is < 1 or > 8 || r.Transposed) continue;
            if (ConjunctiveClosureMeasurementService.WithoutEuouae(r) is not { } melody) continue;
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!c.PositionallyClassified) continue;
            var words = c.Units.Where(u => u.ChainPosition is null).OrderBy(u => u.NoteIndices[0]).ToList();
            if (words.Count == 0 || words[0].Kind != MelodicSegmentKind.Initium) continue;
            var notes = words[0].NoteIndices.Select(i => degrees[i]).ToList();
            counts[r.Mode - 1][Math.Min(notes.Count, OpeningWordNoteCounts.MaxNotes) - 1]++;
            var nextLine = byNext[r.Mode - 1][OpeningWordNoteCounts.NextKindLine(words.Count > 1 ? words[1].Kind : null)];
            nextLine[notes.Count] = nextLine.GetValueOrDefault(notes.Count) + 1;
            if (notes.Count == 2)
                pairs[(r.Mode, notes[0], notes[1])] = pairs.GetValueOrDefault((r.Mode, notes[0], notes[1])) + 1;
        }
        long[] Line(Dictionary<int, long> d) => d.Count == 0 ? [] : Enumerable.Range(1, d.Keys.Max()).Select(n => d.GetValueOrDefault(n)).ToArray();
        string[] nextNames = ["before a closing word", "before a medial cadence word", "before any other word"];
        string measured = string.Join("\n", counts.Select((l, m) => $"        [{string.Join(", ", l)}], // mode {m + 1}"))
            + "\n" + string.Join("\n", pairs.OrderBy(kv => kv.Key).Select(kv => $"        ({kv.Key.Mode}, {kv.Key.First}, {kv.Key.Last}, {kv.Value}),"))
            + "\nby next kind:\n" + string.Join("\n", byNext.Select((lines, m) => $"        [ // mode {m + 1}\n"
                + string.Join("\n", lines.Select((d, k) => $"            [{string.Join(", ", Line(d))}], // {nextNames[k]}"))
                + "\n        ],"));
        Assert.True(OpeningWordNoteCounts.ByModeAndNextKind.Length == 8, "MEASURED:\n" + measured);
        for (int m = 0; m < 8; m++)
            for (int k = 0; k < 3; k++)
                Assert.True(OpeningWordNoteCounts.ByModeAndNextKind[m][k].SequenceEqual(Line(byNext[m][k])), $"mode {m + 1}, line {k}\nMEASURED:\n" + measured);
        for (int m = 0; m < 8; m++)
            Assert.True(OpeningWordNoteCounts.ByMode[m].SequenceEqual(counts[m]), "MEASURED:\n" + measured);
        Assert.True(OpeningWordNoteCounts.TwoNoteOpenings.Length == pairs.Count, "MEASURED:\n" + measured);
        foreach (var (mode, first, last, count) in OpeningWordNoteCounts.TwoNoteOpenings)
            Assert.True(pairs.GetValueOrDefault((mode, first, last)) == count, $"({mode}, {first}, {last})\nMEASURED:\n" + measured);
    }
}
