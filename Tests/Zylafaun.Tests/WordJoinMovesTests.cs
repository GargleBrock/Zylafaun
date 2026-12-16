using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D512: the move across a word join inside a phrase follows the corpus's join table, by the
/// move into the note before; the profile word's first move follows the join into it.
/// </summary>
[Collection("WalkerGolden")] // the walker reads the ambient dials
public class WordJoinMovesTests
{
    [Fact]
    public void After_a_third_the_table_turns_back_by_a_third_more_often_than_after_any_move()
    {
        Assert.True(WordJoinMoves.Share(-2, +2) > 2 * WordJoinMoves.ShareOverall(+2));
        Assert.True(WordJoinMoves.Share(+2, -2) > 1.5 * WordJoinMoves.ShareOverall(-2));
        // thirds and wider leaps are separate lines: after a fourth up a third down is rarer
        Assert.True(WordJoinMoves.Share(+3, -2) < WordJoinMoves.Share(+2, -2));
        for (int line = 0; line < 8; line++)
        {
            int? before = line switch { 0 => null, 1 => 0, 2 => 1, 3 => -1, 4 => 2, 5 => -2, 6 => 3, _ => -3 };
            double sum = Enumerable.Range(-4, 9).Sum(m => WordJoinMoves.Share(before, m));
            Assert.Equal(1.0, sum, 9);
        }
        Assert.Equal(0, WordJoinMoves.Share(0, 5));
    }

    [Fact]
    public void The_first_move_after_a_join_of_a_third_turns_back_more_often()
    {
        Assert.True(WordJoinMoves.FirstMoveFactor(-2, +2) > 1.5);
        Assert.True(WordJoinMoves.FirstMoveFactor(+2, -2) > 1.0);
        Assert.True(WordJoinMoves.FirstMoveFactor(-4, -4) > 0); // never refused outright
    }

    [Fact]
    public void Draw_takes_only_allowed_moves_and_none_when_nothing_is_allowed()
    {
        var rng = new Random(3);
        for (int i = 0; i < 200; i++)
        {
            int? m = WordJoinMoves.Draw([-1, 2], -2, rng);
            Assert.True(m is -1 or 2);
        }
        Assert.Null(WordJoinMoves.Draw([5, -6], null, rng));
        Assert.Null(WordJoinMoves.Draw([], null, rng));
    }

    [Fact]
    public void The_move_into_the_note_before_is_read_from_the_sounded_notes()
    {
        Assert.Equal(-2, WordJoinMoves.MoveInto([4, 6, 4], 4));
        Assert.Equal(0, WordJoinMoves.MoveInto([4, 4], 4));
        Assert.Null(WordJoinMoves.MoveInto([4], 4));
        Assert.Null(WordJoinMoves.MoveInto([4, 2], 3));
        Assert.Null(WordJoinMoves.MoveInto(null, 3));
    }

    [Fact]
    public void The_walker_no_longer_starts_every_word_on_the_previous_note()
    {
        var contract = ModalContract.Get(1);
        const int tail = 4; // A in mode 1
        var starts = new Dictionary<int, int>();
        for (int seed = 0; seed < 300; seed++)
        {
            var word = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                null, 5, new Random(seed), previousTailDegree: tail, previousTailMove: -2, joinFromCorpus: true);
            Assert.False(word.IsDefaultOrEmpty);
            int move = word[0] - tail;
            Assert.True(Math.Abs(move) <= WordJoinMoves.MaxMove, $"join {move}");
            Assert.False(contract.IsTritone(tail, word[0]));
            starts[move] = starts.GetValueOrDefault(move) + 1;
        }
        // after a third down the corpus starts the next word a third up 26.8% of the time
        Assert.True(starts.GetValueOrDefault(0) < 200, $"repeats {starts.GetValueOrDefault(0)} of 300");
        Assert.True(starts.GetValueOrDefault(2) > 40, $"a third up {starts.GetValueOrDefault(2)} of 300");

        // outside the phrase pipeline the old join stands: the walk starts on the tail
        for (int seed = 0; seed < 20; seed++)
        {
            var word = StochasticWordGenerator.Generate(1, MelodicSegmentKind.Body, TextureState.SemiOrnate,
                null, 5, new Random(seed), previousTailDegree: tail);
            Assert.Equal(tail, word[0]);
        }
    }

    [Fact]
    public void The_profile_join_weight_is_the_rows_join_reweighted_by_the_move_before()
    {
        var empty = ImmutableDictionary<int, double>.Empty;
        var row = new Dictionary<int, double> { [-2] = 0.1, [0] = 0.5, [2] = 0.4 }.ToImmutableDictionary();
        WordMorphologyRowTables Tables(ImmutableDictionary<int, double> join) => new()
        {
            Kind = "Body", Mode = 1, EntryAnchor = "final", ExitAnchor = "final",
            NoteCount = empty, Entry = empty, Exit = empty,
            AmbitusByLengthBand = [], ContourByRangeGroup = [], ApexByContour = [],
            MoveAfterMove = [], InnerNotes = empty, Join = join, InnerNotesStrength = 0,
        };
        double expected = 0.4 * WordJoinMoves.Share(-2, 2) / WordJoinMoves.ShareOverall(2);
        Assert.Equal(expected, ProfileWordGenerator.JoinWeight(Tables(row), -2, 2), 12);
        Assert.Equal(0, ProfileWordGenerator.JoinWeight(Tables(row), -2, 1));
        Assert.Equal(WordJoinMoves.Share(-2, 1), ProfileWordGenerator.JoinWeight(Tables(empty), -2, 1), 12);
    }

    /// <summary>The shipped tables are the corpus's: measured again from the Cantus Database
    /// folder (skipped when it is absent), phrases between division marks, words by the Volpiano.</summary>
    [Fact]
    public void The_shipped_tables_match_the_corpus()
    {
        var corpus = CantusDatabaseCorpusFolder.TryLoad();
        if (corpus is null) return;
        var join = new long[8, 9];
        var first = new long[8, 9];
        foreach (var record in corpus.Records)
        {
            if (!record.HasMelody || record.IsDuctus() || string.IsNullOrWhiteSpace(record.Volpiano)) continue;
            // D517 first amendment: the Euouae written after a chant is not part of it
            if (Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement
                    .ConjunctiveClosureMeasurementService.WithoutEuouae(record) is not { } r) continue;
            var raw = r.Volpiano;
            var pitches = CantusMelodyParser.PitchIndices(raw);
            var spans = CantusMelodyParser.PitchCharSpans(raw);
            if (pitches.Count < 3 || spans.Length != pitches.Count) continue;
            var words = CantusMelodyParser.WordIndexPerNote(raw);
            if (words.Length != pitches.Count) continue;
            int start = 0;
            for (int i = 1; i <= pitches.Count; i++)
            {
                bool mark = false;
                if (i < pitches.Count)
                {
                    int from = spans[i - 1].CharEnd, to = spans[i].CharEnd - 1;
                    for (int k = from; k < to && k < raw.Length; k++) if (raw[k] >= '0' && raw[k] <= '7') { mark = true; break; }
                }
                if (i < pitches.Count && !mark) continue;
                if (i - start >= 3)
                    for (int j = start; j + 1 < i; j++)
                    {
                        if (words[j] == words[j + 1]) continue;
                        int d = pitches[j + 1] - pitches[j];
                        int? before = j > start ? pitches[j] - pitches[j - 1] : null;
                        if (Math.Abs(d) <= 4) join[WordJoinMoves.LineOf(before), d + 4]++;
                        if (j + 2 < i && words[j + 1] == words[j + 2])
                        {
                            int f = pitches[j + 2] - pitches[j + 1];
                            if (Math.Abs(f) <= 4) first[WordJoinMoves.LineOf(d), f + 4]++;
                        }
                    }
                start = i;
            }
        }
        // D517 second amendment (2026-12-01): the tables are printed as the source writes them,
        // so they can be put in when the corpus reading changes (line 0 of "first" is unused).
        static string Lines(long[,] t, bool zeroFirstLine) => string.Join("\n", Enumerable.Range(0, t.GetLength(0))
            .Select(l => "        { " + string.Join(", ", Enumerable.Range(0, t.GetLength(1)).Select(c => zeroFirstLine && l == 0 ? 0 : t[l, c])) + " },"));
        string all = "MEASURED:\njoin:\n" + Lines(join, false) + "\nfirst:\n" + Lines(first, true);
        for (int l = 0; l < 8; l++)
            for (int c = 0; c < 9; c++)
            {
                Assert.True(WordJoinMoves.CorpusCounts[l, c] == join[l, c], all);
                if (l > 0) Assert.True(WordJoinMoves.FirstMoveCounts[l, c] == first[l, c], all);
            }
    }
}
