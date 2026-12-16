using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D512 (2026-11-15). ACROSS A WORD JOIN INSIDE A PHRASE, THE LINE MOVES AS THE CORPUS MOVES,
/// GIVEN THE MOVE INTO THE NOTE BEFORE. The move from a word's last note to the next word's first
/// note is drawn from this table, by the move that led into that last note (a repeat, a step, a
/// third, or a fourth or wider, up or down; thirds apart from wider leaps, since after a third the
/// corpus turns back by a third far more often than after a fourth or fifth).
/// <para>MEASURED: the Cantus Database folder, every genre, psalm-tone ductus left out, phrases
/// between the marks written between notes (mostly the manuscript's staff-line ends, the digit 7:
/// D295 first amendment; a join across one is not counted, so the table did not change when the
/// 7 stopped ending a word), words by the Volpiano's word divisions, the Euouae
/// written after a chant cut off (D517 first amendment; a record whose Euouae cannot be cut off is
/// left out) — 515,879 joins. For example, after a third down the next word starts a third up 26.8%
/// of the time, after a third up a third down 12.3%, against 10.3% and 6.6% after any move. Joins
/// wider than a fifth (0.1%) are not kept. <c>WordJoinMovesTests</c> measures the table again when
/// the corpus folder is present.</para>
/// <para>Before this ruling the three word makers did not follow it: the old walker started every
/// word on the note the previous word ended on (ISS-040's join smoothing: a repeated note at every
/// join), the word store took a stored word starting within a step of the previous note whenever one
/// fitted, and the profile weighed its first note by its entry table times its join table, which
/// fell a fourth or a fifth at 13% of its joins (the corpus 2%).</para>
/// </summary>
public static class WordJoinMoves
{
    /// <summary>The widest join kept, in diatonic steps (a fifth).</summary>
    public const int MaxMove = 4;

    /// <summary>The lines of the table: the move into the note before the join.</summary>
    public static readonly string[] LineNames =
        ["none (the phrase's first note)", "repeat", "step up", "step down", "third up", "third down", "fourth or wider up", "fourth or wider down"];

    /// <summary>The line of a move into the note before a join; null (no move: the note
    /// before is the phrase's first) is line 0.</summary>
    public static int LineOf(int? moveBefore) => moveBefore switch
    {
        null => 0,
        0 => 1,
        1 => 2,
        -1 => 3,
        2 => 4,
        -2 => 5,
        > 2 => 6,
        _ => 7,
    };

    /// <summary>Counts of each join move (-4 to +4 diatonic steps, columns) after each move
    /// before (lines, <see cref="LineNames"/> order), from the corpus as described above.</summary>
    internal static readonly long[,] CorpusCounts =
    {
        { 69, 238, 902, 3003, 9917, 4527, 2641, 420, 151 },              // none
        { 859, 2115, 5337, 18219, 73294, 15148, 8204, 2528, 1562 },      // repeat
        { 980, 1925, 12492, 19880, 30031, 15807, 9028, 280, 190 },       // step up
        { 859, 899, 10407, 46332, 54776, 53502, 19783, 10288, 1928 },    // step down
        { 146, 2006, 3456, 4537, 12030, 3427, 2524, 30, 17 },            // third up
        { 39, 67, 712, 5010, 9320, 9325, 9533, 1248, 210 },              // third down
        { 54, 179, 516, 1283, 3770, 1805, 154, 30, 2 },                  // fourth or wider up
        { 2, 6, 76, 557, 1472, 2238, 1644, 878, 144 },                   // fourth or wider down
    };

    /// <summary>Counts of the first move inside the next word (-4 to +4, columns) after each join
    /// move (lines, by <see cref="LineOf"/> of the join move; line 0 unused), from the same corpus
    /// (words of two notes or more). After a join of a third up the word's first move is a third
    /// down 9.7% of the time, after a third down a third up 21.4%.</summary>
    internal static readonly long[,] FirstMoveCounts =
    {
        { 0, 0, 0, 0, 0, 0, 0, 0, 0 },                                   // (none)
        { 304, 1166, 7262, 44078, 46666, 39685, 13820, 3232, 1818 },     // join a repeat
        { 116, 803, 6529, 27529, 8377, 36498, 13035, 216, 26 },          // join a step up
        { 6, 109, 1986, 25873, 13118, 35049, 7453, 1247, 531 },          // join a step down
        { 46, 640, 4532, 12429, 9774, 15710, 3444, 81, 1 },              // join a third up
        { 0, 12, 464, 6523, 4666, 9890, 6054, 609, 71 },                 // join a third down
        { 73, 386, 914, 4120, 4309, 6061, 718, 18, 2 },                  // join a fourth or wider up
        { 0, 0, 93, 909, 1419, 3767, 1327, 788, 337 },                   // join a fourth or wider down
    };

    /// <summary>
    /// D512: how much more (above 1) or less (below 1) often the corpus makes the first move
    /// <paramref name="firstMove"/> inside a word after the join move <paramref name="joinMove"/>
    /// than after any join: its share on the join's line over its share over every join, each
    /// count raised by one so a move the corpus never made there is rare rather than refused.
    /// </summary>
    public static double FirstMoveFactor(int joinMove, int firstMove)
    {
        if (Math.Abs(firstMove) > MaxMove) return 1;
        int line = LineOf(joinMove), col = firstMove + MaxMove, width = 2 * MaxMove + 1;
        double lineTotal = 0, colAll = 0, all = 0;
        for (int c = 0; c < width; c++) lineTotal += FirstMoveCounts[line, c] + 1;
        for (int l = 1; l < FirstMoveCounts.GetLength(0); l++)
            for (int c = 0; c < width; c++)
            {
                all += FirstMoveCounts[l, c] + 1;
                if (c == col) colAll += FirstMoveCounts[l, c] + 1;
            }
        double onLine = (FirstMoveCounts[line, col] + 1) / lineTotal;
        double overall = colAll / all;
        return overall > 0 ? onLine / overall : 1;
    }

    /// <summary>The share of the join move <paramref name="move"/> after the move before
    /// <paramref name="moveBefore"/>; 0 outside a fifth.</summary>
    public static double Share(int? moveBefore, int move)
    {
        if (Math.Abs(move) > MaxMove) return 0;
        int line = LineOf(moveBefore);
        long total = 0;
        for (int c = 0; c <= 2 * MaxMove; c++) total += CorpusCounts[line, c];
        return total == 0 ? 0 : (double)CorpusCounts[line, move + MaxMove] / total;
    }

    /// <summary>The share of the join move <paramref name="move"/> over every join, whatever
    /// the move before.</summary>
    public static double ShareOverall(int move)
    {
        if (Math.Abs(move) > MaxMove) return 0;
        long total = 0, at = 0;
        for (int l = 0; l < CorpusCounts.GetLength(0); l++)
            for (int c = 0; c <= 2 * MaxMove; c++)
            {
                total += CorpusCounts[l, c];
                if (c == move + MaxMove) at += CorpusCounts[l, c];
            }
        return total == 0 ? 0 : (double)at / total;
    }

    /// <summary>
    /// Draws one join move among <paramref name="allowed"/> moves, each weighted by
    /// <paramref name="weight"/> (by default the table's share after <paramref name="moveBefore"/>).
    /// Null when no allowed move carries weight. The moves are taken in ascending order, so a seed
    /// draws the same move however the list was built.
    /// </summary>
    public static int? Draw(IEnumerable<int> allowed, int? moveBefore, Random rng, Func<int, double>? weight = null)
    {
        var moves = new List<int>();
        var weights = new List<double>();
        foreach (int m in allowed)
        {
            if (moves.Contains(m)) continue;
            double w = weight is null ? Share(moveBefore, m) : weight(m);
            if (w > 0) { moves.Add(m); weights.Add(w); }
        }
        if (moves.Count == 0) return null;
        var order = new int[moves.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;
        Array.Sort(order, (a, b) => moves[a].CompareTo(moves[b]));
        double total = 0;
        foreach (var w in weights) total += w;
        double u = rng.NextDouble() * total, cum = 0;
        foreach (int i in order)
        {
            cum += weights[i];
            if (u < cum) return moves[i];
        }
        return moves[order[^1]];
    }

    /// <summary>
    /// The move into the last of <paramref name="sounded"/> (the notes sounded so far in the
    /// phrase, as they sound), when that last note is <paramref name="previousNote"/>; null when
    /// fewer than two notes have sounded or the last is another note.
    /// </summary>
    public static int? MoveInto(IReadOnlyList<int>? sounded, int? previousNote)
    {
        if (sounded is null || sounded.Count < 2 || previousNote is not int p || sounded[^1] != p) return null;
        return sounded[^1] - sounded[^2];
    }
}
