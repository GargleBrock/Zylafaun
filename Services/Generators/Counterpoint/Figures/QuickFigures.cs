using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

/// <summary>What the points of imitation on a quick figure are to be (ruling C204, twentieth amendment).</summary>
/// <param name="PointsPer100Crotchets">The points in 100 crotchets of the piece as it sounds; 0: none is written.</param>
/// <param name="StatementCountWeights">How many times a point's figure is sung: the weights of two times, three, and so on.</param>
/// <param name="DelayWeights">How long after one statement the next begins: the weights of one crotchet, two, and so on.</param>
/// <param name="TogetherShare">Of the statements, the share that a second voice sings along with, a third, a sixth or a tenth away.</param>
/// <param name="AfterRestShare">Of the statements, the share before which the voice rests.</param>
/// <param name="ReturnShare">Of the points after the first, the share that take a figure the piece has already.</param>
/// <param name="RhythmWeights">The weight of each kind of rhythm (<see cref="QuickFigures.Rhythms"/>).</param>
/// <param name="NoteCountWeights">How many notes the figure has: the weights of four, five, and so on.</param>
/// <param name="MelodyWeights">The weight of each kind of melody (<see cref="QuickFigures.Melodies"/>).</param>
/// <param name="IntervalWeights">The weight of each distance in pitch between a statement and the one before it (<see cref="QuickFigures.Intervals"/>).</param>
public sealed record QuickFigureShares(double PointsPer100Crotchets, IReadOnlyList<double> StatementCountWeights, IReadOnlyList<double> DelayWeights,
    double TogetherShare, double AfterRestShare, double ReturnShare, IReadOnlyDictionary<string, double> RhythmWeights,
    IReadOnlyList<double> NoteCountWeights, IReadOnlyDictionary<string, double> MelodyWeights, IReadOnlyDictionary<string, double> IntervalWeights)
{
    /// <summary>The user's own figures with their weights (ruling C204, twenty-second amendment): the points take these, and none is drawn by the weights above. Null: the style's.</summary>
    public IReadOnlyList<(QuickFigure Figure, double Weight)>? Entered { get; init; }

    /// <summary>The same way of imitating with the user's own figures. A list of this style that stands at 0 throughout counts all its rows alike.</summary>
    public QuickFigureShares With(IReadOnlyList<(QuickFigure Figure, double Weight)> entered, double pointsPer100Crotchets) => this with
    {
        PointsPer100Crotchets = pointsPer100Crotchets, Entered = entered, ReturnShare = 0,
        StatementCountWeights = OrAlike(StatementCountWeights), DelayWeights = OrAlike(DelayWeights),
        IntervalWeights = IntervalWeights.Values.Any(w => w > 0) ? IntervalWeights : IntervalWeights.ToDictionary(w => w.Key, w => w.Key == QuickFigures.Intervals[0] ? 1.0 : 2.0, StringComparer.Ordinal),
    };

    private static IReadOnlyList<double> OrAlike(IReadOnlyList<double> weights) => weights.Any(w => w > 0) ? weights : weights.Select(_ => 1.0).ToArray();

    public bool Any => Entered is not null ? PointsPer100Crotchets > 0 && Entered.Any(f => f.Weight > 0) : PointsPer100Crotchets > 0 && StatementCountWeights.Any(w => w > 0) && DelayWeights.Any(w => w > 0)
        && RhythmWeights.Values.Any(w => w > 0) && NoteCountWeights.Any(w => w > 0) && MelodyWeights.Values.Any(w => w > 0) && IntervalWeights.Values.Any(w => w > 0);
}

/// <summary>A figure: the place of its first note after a crotchet's place and the lengths of all its notes but the last, in
/// semiquavers, and the moves between its notes in degrees of the scale. The last note of a style's figure stands on a crotchet's place and lasts a crotchet or
/// longer; that of a figure of the user's may stand elsewhere (ruling C204, thirty-fifth amendment), and then lasts to the end of its crotchet at the least.</summary>
public sealed record QuickFigure(int Offset, int[] Lengths, int[] Moves)
{
    public int NoteCount => Lengths.Length + 1;
    /// <summary>The length of the last note, in semiquavers, where the figure says it: that note ends with a crotchet, and the voice strikes its next note, or
    /// rests, at the crotchet after it. Null: the composing code's.</summary>
    public int? LastLength { get; init; }
    /// <summary>The crotchets from the one the figure begins in to the one its last note stands on, or ends with where the figure says its length, that one counted.</summary>
    public int Crotchets => (Offset + Lengths.Sum() + (LastLength ?? 1) - 1) / 4 + 1;
    /// <summary>The lengths of the notes before the beat the figure leads to: the last note is one of them where it does not stand on that beat.</summary>
    public int[] BeforeTheBeat => LastLength is { } last ? Lengths.Append(last).ToArray()
        : (Offset + Lengths.Sum()) % 4 is > 0 and var into ? Lengths.Append(4 - into).ToArray() : Lengths;
}

/// <summary>
/// The figures with quick notes that Gesualdo's voices take from one another, counted in the 44 madrigals of Books V and VI
/// (2026-12-29): four notes or more, one of them at least shorter than a crotchet, that repeat the steps and the lengths of a statement
/// begun in the 32 crotchets before; 1,751 statements. THE RHYTHMS stand here as he has them, those found in three madrigals or more (of seven notes and more, in two) whose
/// last note stands on a crotchet's place, each with its count. THE MELODIES are not his: a melody of one madrigal is that
/// madrigal's own. Each is drawn move by move, as often a step, a third, a turn or a note sung again as his figures have them.
/// The research folder holds the study: "Gesualdo measurements\results\s quick figures 2026-12-29".
/// </summary>
public static class QuickFigures
{
    /// <summary>The kinds of rhythm, and Gesualdo's shares in 100.</summary>
    public static readonly string[] Rhythms = { "Quavers alone", "Quavers and longer notes", "With semiquavers", "Dotted notes" };
    /// <summary>The kinds of melody, and Gesualdo's shares in 100.</summary>
    public static readonly string[] Melodies = { "Falling scale", "Rising scale", "Steps that turn", "One leap", "Several leaps", "Repeated notes" };
    /// <summary>The distances in pitch between a statement and the one before it.</summary>
    public static readonly string[] Intervals = { "Same note or octave", "Fourth or fifth", "Third or sixth", "Second or seventh" };

    /// <summary>The fewest notes a figure has: the first of the weights of the number of notes.</summary>
    public const int FewestNotes = 4;

    public static IReadOnlyDictionary<string, double> Table(string[] names, params double[] weights)
        => names.Select((name, i) => (name, weight: weights[i])).ToDictionary(p => p.name, p => p.weight, StringComparer.Ordinal);

    // The place after the crotchet, the lengths, the count.
    private static readonly (int Offset, string Lengths, int Count)[] Counted =
    {
        (2, "222", 170), (0, "2222", 136), (0, "422", 92), (0, "1111", 88), (0, "211", 59), (0, "224", 55), (0, "42222", 45), (0, "228", 39),
        (0, "221111", 37), (0, "822", 28), (0, "222222", 25), (0, "41111", 25), (0, "4221111", 23), (2, "2224", 21), (1, "111", 20), (0, "462", 20),
        (0, "611", 16), (0, "22224", 15), (0, "4224", 14), (2, "22222", 14), (0, "11114", 13), (2, "114", 13), (0, "22211", 12), (0, "11118", 11),
        (0, "441111", 11), (0, "4222222", 10), (0, "6244", 10), (0, "2244", 10), (2, "118", 9), (2, "21111", 8), (0, "81111", 7), (2, "244", 7),
        (2, "2228", 7), (0, "8228", 7), (0, "422224", 6), (0, "442222", 6), (0, "624", 6), (0, "42244", 5), (0, "44422", 5), (0, "622222", 5),
        (2, "2211", 5), (0, "46244", 5), (0, "4628", 4), (2, "111111", 4), (0, "44221111", 4), (0, "4624", 4), (0, "4611", 3), (0, "22228", 3),
        (2, "222211", 3), (0, "2111111", 8), (0, "4422224", 3), (0, "462448", 2), (0, "481111", 2),
    };

    private static string KindOf(int[] lengths)
        => lengths.Any(l => l == 1) ? Rhythms[2] : lengths.Contains(6) ? Rhythms[3] : lengths.All(l => l == 2) ? Rhythms[0] : Rhythms[1];

    private static readonly (int Offset, int[] Lengths, int Count, string Kind)[] All = Counted
        .Select(c => (c.Offset, c.Lengths.Select(l => l - '0').ToArray(), c.Count)).Select(c => (c.Offset, c.Item2, c.Count, KindOf(c.Item2))).ToArray();

    // His moves, in 100, by the notes they stand between (longer or quick): the same note, a step, a third, a fourth, a fifth.
    private static readonly double[] LongToLong = { 27, 38, 20, 8, 6 }, LongToQuick = { 19, 57, 19, 3, 1 }, QuickToLong = { 9, 67, 14, 6, 5 }, QuickToQuick = { 9.5, 79.4, 7.2, 2.1, 1.8 };

    /// <summary>A figure drawn by the weights; null where they admit none. <paramref name="like"/>: another one of the same kind of rhythm,
    /// the same number of notes and the same kind of melody.</summary>
    public static QuickFigure? Draw(QuickFigureShares shares, Func<double> draw, QuickFigure? like = null)
    {
        // The user's figures: another one where the last found no place, where there is another.
        if (shares.Entered is { } entered)
            return (entered.Any(f => f.Weight > 0 && f.Figure != like) ? Pick(entered, f => f.Figure == like ? 0 : Math.Max(0, f.Weight), draw) : Pick(entered, f => Math.Max(0, f.Weight), draw)).Figure;
        double Weight((int Offset, int[] Lengths, int Count, string Kind) r)
            => r.Lengths.Length + 1 - FewestNotes is var n && n < shares.NoteCountWeights.Count ? Math.Max(0, shares.NoteCountWeights[n]) * r.Count / CountOf[(r.Kind, r.Lengths.Length)] * CellShare(shares, r.Kind, r.Lengths.Length) : 0;
        var rhythm = like is null ? Pick(All, Weight, draw) : Pick(All, r => r.Lengths.Length == like.Lengths.Length && r.Kind == KindOf(like.Lengths) ? r.Count : 0, draw);
        string? melody = like is not null ? MelodyOf(like.Moves) : Pick(Melodies.Where(m => shares.MelodyWeights.TryGetValue(m, out double w) && w > 0).ToArray(), m => shares.MelodyWeights[m], draw);
        if (rhythm.Lengths is null || melody is null) return null;
        for (int tried = 0; tried < 400; tried++)
        {
            var moves = MovesFor(rhythm.Lengths, melody, draw);
            if (MelodyOf(moves) == melody && Sings(rhythm.Lengths, moves)) return new QuickFigure(rhythm.Offset, rhythm.Lengths, moves);
        }
        return null;
    }

    private static readonly Dictionary<(string, int), double> CountOf = All.GroupBy(r => (r.Kind, r.Lengths.Length)).ToDictionary(g => g.Key, g => g.Sum(r => (double)r.Count));

    // The kind of rhythm by its weight, shared out among the numbers of notes that kind is found with.
    private static double CellShare(QuickFigureShares shares, string kind, int lengths)
    {
        double here = CountOf[(kind, lengths)], ofTheKind = 0;
        foreach (var ((k, l), count) in CountOf)
            if (k == kind && l + 1 - FewestNotes < shares.NoteCountWeights.Count) ofTheKind += Math.Max(0, shares.NoteCountWeights[l + 1 - FewestNotes]) * count;
        return ofTheKind > 0 && shares.RhythmWeights.TryGetValue(kind, out double weight) ? Math.Max(0, weight) * here / ofTheKind : 0;
    }

    private static T? Pick<T>(IReadOnlyList<T> of, Func<T, double> weight, Func<double> draw)
    {
        var weights = of.Select(weight).ToArray(); double at = draw() * weights.Sum();
        for (int i = 0; i < weights.Length; i++) if (weights[i] > 0 && (at -= weights[i]) < 0) return of[i];
        return default;
    }

    // How often he goes on the same way from step to step, by the lengths of the first two notes and whether a quick one follows.
    private static double SameWay(int first, int middle, bool toQuick)
        => middle >= 4 ? 0.55 : middle == 1 ? 0.7 : first >= 4 ? 0.84 : first == 2 && !toQuick ? 0.89 : 0.82;

    private static int[] MovesFor(int[] lengths, string melody, Func<double> draw)
    {
        int count = lengths.Length;
        if (melody == Melodies[0] || melody == Melodies[1]) return Enumerable.Repeat(melody == Melodies[0] ? -1 : 1, count).ToArray();
        var moves = new int[count];
        for (int i = 0; i < count; i++)
        {
            bool fromQuick = lengths[i] < 4, toQuick = i + 1 < count && lengths[i + 1] < 4;
            var weights = (fromQuick ? toQuick ? QuickToQuick : QuickToLong : toQuick ? LongToQuick : LongToLong).ToArray();
            if (melody == Melodies[5]) weights[0] *= 8;
            else if (melody == Melodies[2]) for (int k = 2; k < 5; k++) weights[k] = 0;
            else if (melody == Melodies[4]) for (int k = 2; k < 5; k++) weights[k] *= 3;
            int size = Pick(new[] { 0, 1, 2, 3, 4 }, k => weights[k], draw);
            int before = i == 0 ? 0 : moves[i - 1];
            // After a step he goes on the same way, before all from two quavers into a longer note; after a leap he turns back three times out of four.
            double on = before == 0 ? 0.5 : Math.Abs(before) == 1 && size == 1 ? SameWay(lengths[i - 1], lengths[i], toQuick) : Math.Abs(before) == 1 ? 0.16 : size == 1 ? 0.31 : 0.1;
            int way = before == 0 ? draw() < 0.5 ? 1 : -1 : draw() < on ? Math.Sign(before) : -Math.Sign(before);
            moves[i] = size * way;
        }
        return moves;
    }

    /// <summary>Which kind of melody these moves are.</summary>
    public static string MelodyOf(int[] moves)
    {
        int same = moves.Count(m => m == 0), leaps = moves.Count(m => Math.Abs(m) > 1);
        return same * 2 >= moves.Length ? Melodies[5] : moves.All(m => m == -1) ? Melodies[0] : moves.All(m => m == 1) ? Melodies[1]
            : leaps == 0 ? Melodies[2] : leaps == 1 ? Melodies[3] : Melodies[4];
    }

    /// <summary>Whether a melody is one a voice sings with ease: within an octave, not all one note; no four notes back and forth
    /// between two pitches, no three leaps in a row that turn back, no note with its neighbour, the note again and a leap; and semiquavers go by step.</summary>
    private static bool Sings(int[] lengths, int[] moves)
    {
        if (moves.All(m => m == 0)) return false;
        int at = 0, low = 0, high = 0;
        for (int i = 0; i < moves.Length; i++)
        {
            at += moves[i]; low = Math.Min(low, at); high = Math.Max(high, at);
            if (lengths[i] == 1 && Math.Abs(moves[i]) > (i == moves.Length - 1 ? 2 : 1)) return false;
            if (i < 1) continue;
            bool leap = Math.Abs(moves[i]) > 1, leapBefore = Math.Abs(moves[i - 1]) > 1;
            if (leap && leapBefore && Math.Sign(moves[i]) == Math.Sign(moves[i - 1]) && Math.Abs(moves[i] + moves[i - 1]) is not (4 or 7)) return false;
            if (i < 2) continue;
            if (moves[i] == -moves[i - 1] && moves[i - 1] == -moves[i - 2] && moves[i] != 0) return false;
            if (leap && leapBefore && Math.Abs(moves[i - 2]) > 1 && Math.Sign(moves[i]) != Math.Sign(moves[i - 1]) && Math.Sign(moves[i - 1]) != Math.Sign(moves[i - 2])) return false;
            if (leap && Math.Abs(moves[i - 1]) == 1 && moves[i - 1] == -moves[i - 2]) return false;
        }
        return high - low <= 7;
    }
}
