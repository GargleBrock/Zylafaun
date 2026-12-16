using System;
using System.Collections.Generic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D512 SECOND AMENDMENT (2026-12-03). A WORD OPENING A PHRASE AFTER A CADENCE WORD IS JOINED TO THE
/// NOTE BEFORE IT AS THE ANTIPHONS' WORDS ARE AFTER THAT KIND OF CADENCE WORD, FROM THAT NOTE. Beside
/// the word-to-word table (<see cref="WordJoinMoves"/>), whose joins are counted inside the stretches
/// between the transcriptions' marks, this table counts only the joins out of a cadence word: a
/// closing word inside the antiphon (Termination, before its last word) or a medial cadence word
/// (Mediatio), to the word after it.
/// <para>MEASURED: the Cantus Database folder's antiphons as the word register reads them
/// (<c>WordRegisterMeasurement.Antiphons</c>: modes 1-8, whole melodies, not transposed, the
/// psalm-tone ending cut off), ending on the final, classed word by word by the word library's
/// classifier (<c>CorpusMorphemeKindClassifier</c>); every join from a closing or medial cadence
/// word to the next word (the next note the next word's first), in diatonic steps from the final,
/// by mode, kind of the cadence word and the note it ends on; joins wider than a fifth are not
/// kept. 10,289 joins after a closing word (the next word repeats the final 32.3%, moves a step
/// 44.6%) and 9,103 after a medial cadence word (repeats the reciting tone 34.1%, a step 34.5%); by
/// mode the repeat after a closing word runs from 13.1% (mode 3) to 42.1% (mode 6). As the
/// classifier classes them every closing word ends on the final and every medial cadence word on
/// the mode's reciting tone, so the table holds one line a mode and kind.
/// <c>CadenceWordJoinMovesTests</c> counts the table again when the folder is present.</para>
/// <para>WEIGHED (<see cref="Weight"/>): the share of a move from that note after that kind in that
/// mode, smoothed by <see cref="Smoothing"/> joins toward the mode's joins after that kind from
/// every note, and those toward the kind's joins over every mode (and those toward an even share
/// of the nine moves). Trialled 2026-12-02 (the trial's "kind" arm): a phrase's first word repeats
/// the note before it 30.4% of the time, the antiphons 31.5%, the first amendment 42.1%.</para>
/// </summary>
public static class CadenceWordJoinMoves
{
    /// <summary>The widest join kept, in diatonic steps (a fifth).</summary>
    public const int MaxMove = WordJoinMoves.MaxMove;

    /// <summary>How many joins a note's (or a mode's) own counts weigh against the wider counts
    /// they lean on. Ten, as trialled.</summary>
    public const double Smoothing = 10;

    /// <summary>Joins after a CLOSING word inside the antiphon: (mode, the note the closing word
    /// ends on in steps from the final, the counts of each join move -4 to +4).</summary>
    internal static readonly (int Mode, int Note, long[] Moves)[] AfterClosingWord =
    [
        (1, 0, [0, 4, 2, 268, 651, 242, 907, 88, 55]),
        (2, 0, [0, 19, 2, 163, 345, 168, 370, 16, 4]),
        (3, 0, [0, 0, 2, 61, 21, 50, 24, 1, 1]),
        (4, 0, [2, 1, 44, 429, 216, 261, 71, 10, 13]),
        (5, 0, [0, 0, 3, 4, 107, 177, 67, 3, 17]),
        (6, 0, [0, 9, 27, 11, 222, 218, 28, 8, 4]),
        (7, 0, [0, 1, 2, 83, 125, 324, 20, 68, 15]),
        (8, 0, [12, 22, 107, 827, 1639, 1298, 143, 170, 17]),
    ];

    /// <summary>Joins after a MEDIAL CADENCE word: (mode, the note it ends on, the counts of each
    /// join move -4 to +4).</summary>
    internal static readonly (int Mode, int Note, long[] Moves)[] AfterMedialCadenceWord =
    [
        (1, 4, [53, 73, 601, 528, 965, 28, 116, 11, 0]),
        (2, 2, [0, 6, 100, 45, 162, 209, 9, 1, 1]),
        (3, 5, [0, 7, 87, 33, 60, 176, 1, 0, 0]),
        (4, 3, [16, 17, 71, 284, 248, 71, 26, 2, 0]),
        (5, 4, [22, 4, 52, 58, 368, 171, 8, 16, 0]),
        (6, 2, [4, 68, 158, 117, 205, 70, 26, 0, 0]),
        (7, 4, [21, 85, 133, 582, 587, 338, 70, 3, 0]),
        (8, 3, [0, 31, 940, 57, 506, 376, 18, 2, 0]),
    ];

    private sealed class Rows
    {
        public readonly double[] Pooled = new double[2 * MaxMove + 1];
        public readonly Dictionary<int, double[]> ByMode = [];
        public readonly Dictionary<(int Mode, int Note), double[]> ByNote = [];

        public Rows((int Mode, int Note, long[] Moves)[] lines)
        {
            foreach (var (mode, note, moves) in lines)
            {
                if (!ByMode.TryGetValue(mode, out var m)) ByMode[mode] = m = new double[2 * MaxMove + 1];
                if (!ByNote.TryGetValue((mode, note), out var n)) ByNote[(mode, note)] = n = new double[2 * MaxMove + 1];
                for (int c = 0; c < moves.Length && c <= 2 * MaxMove; c++)
                {
                    Pooled[c] += moves[c];
                    m[c] += moves[c];
                    n[c] += moves[c];
                }
            }
        }
    }

    private static readonly Lazy<Rows> Closing = new(() => new Rows(AfterClosingWord));
    private static readonly Lazy<Rows> Medial = new(() => new Rows(AfterMedialCadenceWord));

    /// <summary>The weight of the join move <paramref name="move"/> from <paramref name="from"/>
    /// (steps from the final) into a word opening a phrase of <paramref name="mode"/> after a word of
    /// <paramref name="kindBefore"/>; 0 outside a fifth; null when the word before is no cadence
    /// word (then the word-to-word table joins it). The weights of the nine moves add up to 1.</summary>
    public static double? Weight(int mode, MelodicSegmentKind? kindBefore, int from, int move)
    {
        var rows = kindBefore switch
        {
            MelodicSegmentKind.Termination => Closing.Value,
            MelodicSegmentKind.Mediatio => Medial.Value,
            _ => null,
        };
        if (rows is null) return null;
        if (Math.Abs(move) > MaxMove) return 0;
        int col = move + MaxMove;
        double p0 = Share(rows.Pooled, col, 1.0 / (2 * MaxMove + 1));
        double p1 = Share(rows.ByMode.GetValueOrDefault(mode), col, p0);
        return Share(rows.ByNote.GetValueOrDefault((mode, from)), col, p1);
    }

    /// <summary>The share of column <paramref name="col"/> in <paramref name="row"/>, smoothed by
    /// <see cref="Smoothing"/> toward <paramref name="prior"/>; the prior itself where the row holds
    /// no join.</summary>
    private static double Share(double[]? row, int col, double prior)
    {
        if (row is null) return prior;
        double n = 0;
        foreach (double c in row) n += c;
        if (n <= 0) return prior;
        return (row[col] + Smoothing * prior) / (n + Smoothing);
    }
}
