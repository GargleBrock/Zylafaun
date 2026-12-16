using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// Counts the PHASE 2 shape tables of one measured row (<see cref="WordShapeTables"/>):
/// the ambitus per length band, the contour per range group, the apex third per contour
/// class, the move-after-move table, the inner notes and the join (D294 seventy-second to
/// seventy-ninth amendments). Every word adds with a weight — one for an ordinary count,
/// the ISS-247 balancing weight for the Amen (sixty-ninth amendment).
/// </summary>
public sealed class WordShapeTableAccumulator
{
    /// <summary>A next move wider than this many degrees is counted at this width.</summary>
    public const int MoveClamp = 8;

    /// <summary>The widest ambitus of the middle range group, two or three steps
    /// (seventy-fourth amendment); the first group ends at the contour rule's Level edge.</summary>
    public const int RangeGroupMiddleMax = 3;

    public static readonly ImmutableArray<string> LengthBandLabels = ["1-3 notes", "4-8 notes", "9+ notes"];
    public static readonly ImmutableArray<string> RangeGroupLabels = ["a step or less", "two or three steps", "four or more steps"];
    public static readonly ImmutableArray<string> PreviousMoveLabels =
        ["none", "repeat", "step up", "step down", "third or more up", "third or more down"];

    private const int Contours = 6;
    private const int ApexThirds = 3;

    private readonly Dictionary<int, double>[] _ambitusByBand = [new(), new(), new()];
    private readonly double[,] _contourByRange = new double[3, Contours];
    private readonly double[,] _apexByContour = new double[Contours, ApexThirds];
    private readonly Dictionary<int, double>[] _moves = [new(), new(), new(), new(), new(), new()];
    private readonly Dictionary<int, double> _inner = [];
    private readonly Dictionary<int, double> _join = [];

    /// <summary>0 for 1–3 notes, 1 for 4–8, 2 for 9 or more (seventy-second amendment).</summary>
    public static int LengthBandOf(int notes) => notes <= 3 ? 0 : notes <= 8 ? 1 : 2;

    /// <summary>0 for a step or less (the contour rule's Level edge), 1 for two or three
    /// steps, 2 for four or more (seventy-fourth amendment).</summary>
    public static int RangeGroupOf(int ambitus, int levelAmbitusMax)
        => ambitus <= levelAmbitusMax ? 0 : ambitus <= RangeGroupMiddleMax ? 1 : 2;

    /// <summary>The move-after-move line of a previous move: 0 none (the word's first move),
    /// 1 repeat, 2 step up, 3 step down, 4 a third or more up, 5 a third or more down.</summary>
    public static int PreviousMoveLineOf(int? previousMove)
        => previousMove is not int m ? 0 : m == 0 ? 1 : m == 1 ? 2 : m == -1 ? 3 : m > 0 ? 4 : 5;

    /// <summary>
    /// Adds one word. <paramref name="degrees"/> are from the final when
    /// <paramref name="finalKnown"/>, else from some other fixed note (only the frame-free
    /// tables then take the word); <paramref name="contour"/> is the measurement's contour
    /// class, <paramref name="apexThird"/> its apex third or null where none is counted;
    /// <paramref name="previousNote"/> is the note just before the word in its melody, in the
    /// same frame, or null.
    /// </summary>
    public void Add(
        IReadOnlyList<int> degrees, int contour, int? apexThird, int? previousNote,
        bool finalKnown, double weight, int levelAmbitusMax)
    {
        int n = degrees.Count;
        if (n == 0) return;
        int ambitus = degrees.Max() - degrees.Min();
        AddTo(_ambitusByBand[LengthBandOf(n)], ambitus, weight);
        _contourByRange[RangeGroupOf(ambitus, levelAmbitusMax), contour] += weight;
        if (apexThird is int apex) _apexByContour[contour, apex] += weight;
        for (int i = 1; i < n; i++)
        {
            int? before = i == 1 ? null : degrees[i - 1] - degrees[i - 2];
            int move = Math.Clamp(degrees[i] - degrees[i - 1], -MoveClamp, MoveClamp);
            AddTo(_moves[PreviousMoveLineOf(before)], move, weight);
        }
        if (finalKnown)
        {
            for (int i = 1; i < n - 1; i++) AddTo(_inner, degrees[i], weight);
        }
        if (previousNote is int prev) AddTo(_join, degrees[0] - prev, weight);
    }

    public void MergeFrom(WordShapeTableAccumulator other)
    {
        for (int b = 0; b < 3; b++) Merge(_ambitusByBand[b], other._ambitusByBand[b]);
        for (int g = 0; g < 3; g++)
            for (int c = 0; c < Contours; c++) _contourByRange[g, c] += other._contourByRange[g, c];
        for (int c = 0; c < Contours; c++)
            for (int a = 0; a < ApexThirds; a++) _apexByContour[c, a] += other._apexByContour[c, a];
        for (int l = 0; l < _moves.Length; l++) Merge(_moves[l], other._moves[l]);
        Merge(_inner, other._inner);
        Merge(_join, other._join);
    }

    public WordShapeTables Reduce() => new()
    {
        AmbitusByLengthBand = [.. _ambitusByBand.Select(Histogram)],
        ContourByRangeGroup = [.. Enumerable.Range(0, 3).Select(g => Row(_contourByRange, g, Contours))],
        ApexByContour = [.. Enumerable.Range(0, Contours).Select(c => Row(_apexByContour, c, ApexThirds))],
        MoveAfterMove = [.. _moves.Select(Histogram)],
        InnerNotes = Histogram(_inner),
        Join = Histogram(_join),
    };

    private static void AddTo(Dictionary<int, double> d, int value, double weight)
        => d[value] = d.GetValueOrDefault(value) + weight;

    private static void Merge(Dictionary<int, double> into, Dictionary<int, double> from)
    {
        foreach (var (k, v) in from) AddTo(into, k, v);
    }

    private static ImmutableArray<WeightedCount> Histogram(Dictionary<int, double> d)
        => [.. d.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key).Select(kv => new WeightedCount(kv.Key, kv.Value))];

    private static ImmutableArray<double> Row(double[,] table, int row, int width)
        => [.. Enumerable.Range(0, width).Select(c => table[row, c])];
}
