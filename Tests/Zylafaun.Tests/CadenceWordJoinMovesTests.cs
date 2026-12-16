using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// D512 second amendment (his "1, build it." 2026-12-03): a word opening a phrase after a cadence
/// word is joined as the antiphons' words are after that kind of cadence word, from that note.
/// </summary>
public class CadenceWordJoinMovesTests
{
    [Fact]
    public void The_weights_of_the_nine_moves_add_up_to_one_after_either_kind_of_cadence_word()
    {
        foreach (var kind in new[] { MelodicSegmentKind.Termination, MelodicSegmentKind.Mediatio })
            for (int mode = 0; mode <= 9; mode++) // 0 and 9 hold no joins: the kind over every mode
                for (int from = -6; from <= 12; from++)
                {
                    double sum = 0;
                    for (int move = -CadenceWordJoinMoves.MaxMove; move <= CadenceWordJoinMoves.MaxMove; move++)
                    {
                        double w = CadenceWordJoinMoves.Weight(mode, kind, from, move)!.Value;
                        Assert.True(w > 0, $"{kind}, mode {mode}, from {from}, move {move}: {w}");
                        sum += w;
                    }
                    Assert.Equal(1.0, sum, 9);
                    Assert.Equal(0, CadenceWordJoinMoves.Weight(mode, kind, from, 5));
                }
    }

    [Fact]
    public void After_any_other_word_the_table_does_not_act()
    {
        Assert.Null(CadenceWordJoinMoves.Weight(1, MelodicSegmentKind.Body, 4, 0));
        Assert.Null(CadenceWordJoinMoves.Weight(1, MelodicSegmentKind.Initium, 4, 0));
        Assert.Null(CadenceWordJoinMoves.Weight(1, null, 4, 0));
    }

    [Fact]
    public void The_table_holds_joins_after_both_kinds_in_every_mode()
    {
        for (int mode = 1; mode <= 8; mode++)
        {
            Assert.True(CadenceWordJoinMoves.AfterClosingWord.Where(l => l.Mode == mode).Sum(l => l.Moves.Sum()) > 100, $"mode {mode} closing");
            Assert.True(CadenceWordJoinMoves.AfterMedialCadenceWord.Where(l => l.Mode == mode).Sum(l => l.Moves.Sum()) > 30, $"mode {mode} medial");
        }
        foreach (var line in CadenceWordJoinMoves.AfterClosingWord.Concat(CadenceWordJoinMoves.AfterMedialCadenceWord))
            Assert.Equal(2 * CadenceWordJoinMoves.MaxMove + 1, line.Moves.Length);
    }

    /// <summary>The shipped table is the antiphons': counted again from the Cantus Database folder
    /// (skipped when it is absent), the antiphons as the word register reads them, words as the
    /// word library's classifier classes them. On a mismatch the message holds the table as
    /// counted, in the source's form.</summary>
    [Fact]
    public void The_shipped_table_matches_the_antiphons()
    {
        var folder = CantusDatabaseCorpusFolder.TryLoad();
        if (folder is null) return;
        var opt = WordMorphologyMeasurementOptions.Default;
        var seg = CorpusMeasurementOptions.Default;
        var cad = CadenceDetectionTable.CreateDefault();
        int cap = CadenceWordJoinMoves.MaxMove;
        var closing = new SortedDictionary<(int Mode, int Note), long[]>();
        var medial = new SortedDictionary<(int Mode, int Note), long[]>();
        foreach (var melody in WordRegisterMeasurement.Antiphons(folder))
        {
            var degrees = melody.DegreesFromFinal;
            if (degrees.Length < 3 || degrees[^1] != 0) continue;
            var c = CorpusMorphemeKindClassifier.Classify(melody, opt, seg, cad);
            if (!c.PositionallyClassified) continue;
            var words = c.Units
                .Where(u => u.ChainPosition is null && u.NoteIndices.Length > 0 && u.Kind is MelodicSegmentKind.Initium
                    or MelodicSegmentKind.Tenor or MelodicSegmentKind.Body or MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination)
                .OrderBy(u => u.NoteIndices[0]).ToList();
            for (int i = 0; i + 1 < words.Count; i++)
            {
                var table = words[i].Kind switch
                {
                    MelodicSegmentKind.Termination => closing,
                    MelodicSegmentKind.Mediatio => medial,
                    _ => null,
                };
                if (table is null) continue;
                int a = words[i].NoteIndices[^1], b = words[i + 1].NoteIndices[0];
                if (b != a + 1 || b >= degrees.Length) continue;
                int move = degrees[b] - degrees[a];
                if (Math.Abs(move) > cap) continue;
                var key = (melody.Mode, degrees[a]);
                if (!table.TryGetValue(key, out var row)) table[key] = row = new long[2 * cap + 1];
                row[move + cap]++;
            }
        }
        static string Lines(SortedDictionary<(int Mode, int Note), long[]> t) => string.Join("\n",
            t.Select(kv => $"        ({kv.Key.Mode}, {kv.Key.Note}, [{string.Join(", ", kv.Value)}]),"));
        string measured = "MEASURED:\nclosing:\n" + Lines(closing) + "\nmedial:\n" + Lines(medial);
        static bool Same((int Mode, int Note, long[] Moves)[] shipped, SortedDictionary<(int Mode, int Note), long[]> counted)
            => shipped.Length == counted.Count
               && shipped.All(l => counted.TryGetValue((l.Mode, l.Note), out var row) && row.SequenceEqual(l.Moves));
        Assert.True(Same(CadenceWordJoinMoves.AfterClosingWord, closing), measured);
        Assert.True(Same(CadenceWordJoinMoves.AfterMedialCadenceWord, medial), measured);
    }
}
