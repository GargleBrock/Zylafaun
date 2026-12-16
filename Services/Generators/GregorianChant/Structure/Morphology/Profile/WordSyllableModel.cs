using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// A unit's text before its notes are made (D462 fourth amendment): its text words in order, each
/// with its syllable count and its accented syllable counted from that word's end (1 the last, 2
/// the second-to-last, 3 the third-to-last). Most units are one text word; the opening and a
/// recitation hold several (<see cref="UnitLayoutRow"/>). Syllables are numbered through the unit
/// from 0.
/// </summary>
public sealed class SyllablePlan
{
    private readonly int[] _place;
    private readonly bool[] _beginsWord;
    private readonly bool[] _accented;

    /// <summary>A unit of one text word.</summary>
    public SyllablePlan(int syllables, int accentFromEnd) : this([syllables], [accentFromEnd]) { }

    public SyllablePlan(ImmutableArray<int> wordSyllables, ImmutableArray<int> wordAccents)
    {
        WordSyllables = wordSyllables.IsDefault ? [] : wordSyllables;
        WordAccents = wordAccents.IsDefault ? [] : wordAccents;
        IsValid = WordSyllables.Length > 0 && WordSyllables.Length == WordAccents.Length;
        for (int w = 0; IsValid && w < WordSyllables.Length; w++)
            IsValid = WordSyllables[w] >= 1 && WordAccents[w] >= 1 && WordAccents[w] <= WordSyllables[w];
        Syllables = IsValid ? WordSyllables.Sum() : 0;
        _place = new int[Syllables];
        _beginsWord = new bool[Syllables];
        _accented = new bool[Syllables];
        int at = 0;
        for (int w = 0; IsValid && w < WordSyllables.Length; w++)
        {
            int count = WordSyllables[w], accent = count - WordAccents[w];
            for (int k = 0; k < count; k++, at++)
            {
                _place[at] = WordSyllableModel.PlaceOf(k, accent, count);
                _beginsWord[at] = k == 0;
                _accented[at] = k == accent;
            }
        }
    }

    public ImmutableArray<int> WordSyllables { get; }
    public ImmutableArray<int> WordAccents { get; }

    /// <summary>False for a plan with no word, a word of no syllable, or an accent outside its word.</summary>
    public bool IsValid { get; }

    /// <summary>The unit's syllables, all its text words together.</summary>
    public int Syllables { get; }

    public int Words => WordSyllables.Length;

    /// <summary>The last text word's syllables and accent (a closing figure lies on the last word).</summary>
    public int LastWordSyllables => WordSyllables[^1];
    public int AccentFromEnd => WordAccents[^1];

    /// <summary>The place of a syllable in its own text word (<see cref="WordSyllableModel.PlaceOf"/>).</summary>
    public int PlaceOf(int syllable) => _place[syllable];

    /// <summary>Whether the syllable begins a text word (the unit's first syllable does).</summary>
    public bool BeginsWord(int syllable) => _beginsWord[syllable];

    /// <summary>Whether the syllable carries its text word's accent.</summary>
    public bool IsAccented(int syllable) => _accented[syllable];

    public override string ToString()
        => string.Join(" ", WordSyllables.Select((s, w) => $"{s}/{WordAccents[w]}"));
}

/// <summary>
/// THE SYLLABLE MODEL of a word library (D462 third and fourth amendments), made once from its
/// <see cref="WordSyllableTables"/>: (1) the syllable plan a word of a kind and note count draws
/// (<see cref="DrawPlan"/>); (2) for every note context (<see cref="NeumeContext"/>) and place from
/// the accent, the weight of each move together with what the next note begins
/// (<see cref="Factor"/>), which the fill multiplies into the word's own move-after-move weight;
/// (3) the layouts a closing figure takes on the last syllables by the word's accent, and how much
/// more or less often the figure closes a word of that accent (<see cref="DrawLayout"/>,
/// <see cref="FigureAccentFactor"/>).
/// <para>Each step's weight is the antiphons' share of that move and that beginning after a note
/// in that context, the context's whole neume so far included, smoothed toward the share after
/// the context's last two moves, then after its line alone (<see cref="Smoothing"/>), times the
/// accent's effect at the place of the note's syllable, measured on the line and what the note
/// begins; divided by the antiphons' share of the move after that line, so that the word's own
/// table keeps its kind and mode.</para>
/// </summary>
public sealed class WordSyllableModel
{
    /// <summary>The weight of a coarser share in each smoothing, in counted steps; [DESIGNER].</summary>
    public const double Smoothing = 10;

    /// <summary>A small count every outcome after a line starts with, so no move a word's own
    /// table allows is ruled out by its never having been counted; [DESIGNER].</summary>
    public const double Floor = 0.5;

    public const int Moves = 2 * HeldWordFill.MaxMove + 1;

    /// <summary>The outcomes after a note: each move with each of the three things the next note
    /// may begin, and the word's end (<see cref="End"/>).</summary>
    public const int Outcomes = Moves * 3 + 1;
    public const int End = Moves * 3;

    /// <summary>The places of a note's syllable: its place from the accented syllable (−2 … 2), and
    /// then the same again for a syllable that is the word's last.</summary>
    public const int Places = 10;

    /// <summary>The note contexts that occur, numbered from 0.</summary>
    public int NodeCount { get; }
    internal readonly int[] NodeBegins;
    internal readonly int[] NodeLine;
    internal readonly int[] NodePrefix;

    /// <summary>The node a word starts on: the first note, beginning the word's first syllable.</summary>
    public int StartNode { get; }

    /// <summary>[node × Outcomes + outcome] → the next note's node; −1 where none (and for the end).</summary>
    internal readonly int[] NextNode;

    private readonly int[][] _nodesAtStep;
    private readonly int[][] _nodesAtStepWithStart;

    /// <summary>The nodes a note <paramref name="step"/> steps after the word's first can stand on.</summary>
    internal int[] NodesAt(int step) => _nodesAtStep[Math.Min(step, _nodesAtStep.Length - 1)];

    /// <summary>The same for a unit of several text words: a later text word's first note stands on
    /// the start node too.</summary>
    internal int[] NodesAt(int step, bool severalWords)
        => severalWords ? _nodesAtStepWithStart[Math.Min(step, _nodesAtStepWithStart.Length - 1)] : NodesAt(step);

    /// <summary>[(place × NodeCount + node) × Outcomes + outcome]: the antiphons' share of the
    /// outcome after a note in that context at that place, smoothed; the outcomes of one context
    /// and place sum to 1.</summary>
    internal readonly double[] Share;

    /// <summary>The same index: the step's weight in the fill, to multiply into the word's own
    /// move weight — <see cref="Share"/> over the antiphons' share of the move after that line
    /// among the steps that do not end the word. Not defined for <see cref="End"/>.</summary>
    internal readonly double[] Factor;

    /// <summary>The same index: the share of what the next note begins, the move given (for the
    /// notes of a fixed ending, whose moves are taken whole).</summary>
    internal readonly double[] BeginsGivenMove;

    private readonly Dictionary<(string Kind, int Notes), Dictionary<string, (ImmutableArray<int> Words, double Count)>> _unitLayouts = new();
    private readonly Dictionary<int, Dictionary<string, (ImmutableArray<int> Words, double Count)>> _unitLayoutsAnyKind = new();
    private readonly Dictionary<(string Kind, int Syllables), Dictionary<int, double>> _accents = new();
    private readonly Dictionary<int, Dictionary<int, double>> _accentsAnyKind = new();
    private double[][] _moveShare = [];
    private readonly List<FigureLayoutRow> _layouts;
    private readonly Dictionary<int, double> _closingAccentShare = new();

    public static int OutcomeOf(int move, int nextBegins)
        => nextBegins == NeumeContext.EndsWord ? End : (move + HeldWordFill.MaxMove) * 3 + nextBegins;

    /// <summary>The place of syllable <paramref name="syllable"/> (0 the first) in a word of
    /// <paramref name="syllables"/> accented on <paramref name="accentIndex"/>.</summary>
    public static int PlaceOf(int syllable, int accentIndex, int syllables)
        => Math.Clamp(syllable - accentIndex, -2, 2) + 2 + (syllable == syllables - 1 ? 5 : 0);

    /// <summary>The weight of the word ending after a note in this context at this place.</summary>
    internal double EndShare(int place, int node) => Share[(place * NodeCount + node) * Outcomes + End];

    public WordSyllableModel(WordSyllableTables tables)
    {
        ArgumentNullException.ThrowIfNull(tables);

        // the nodes
        var begins = new List<int>();
        var lines = new List<int>();
        var prefixes = new List<int>();
        var nodeOf = new Dictionary<int, int>();
        for (int b = 0; b < 3; b++)
            for (int line = 0; line < 6; line++)
                for (int p = 0; p < NeumeContext.Prefixes; p++)
                {
                    if (!NeumeContext.IsNode(b, line, p)) continue;
                    nodeOf[NeumeContext.Index(b, line, p)] = begins.Count;
                    begins.Add(b);
                    lines.Add(line);
                    prefixes.Add(p);
                }
        NodeCount = begins.Count;
        NodeBegins = [.. begins];
        NodeLine = [.. lines];
        NodePrefix = [.. prefixes];
        StartNode = nodeOf[NeumeContext.Index(NeumeContext.BeginsSyllable, 0, 0)];
        NextNode = new int[NodeCount * Outcomes];
        for (int node = 0; node < NodeCount; node++)
        {
            NextNode[node * Outcomes + End] = -1;
            for (int mv = -HeldWordFill.MaxMove; mv <= HeldWordFill.MaxMove; mv++)
                for (int next = 0; next < 3; next++)
                {
                    int line = WordShapeTableAccumulator.PreviousMoveLineOf(mv);
                    int prefix = next == NeumeContext.BeginsNothing
                        ? NeumeContext.Append(NodeBegins[node] == NeumeContext.BeginsNothing ? NodePrefix[node] : 0, NeumeContext.DirectionOf(mv))
                        : 0;
                    NextNode[node * Outcomes + OutcomeOf(mv, next)] =
                        nodeOf.TryGetValue(NeumeContext.Index(next, line, prefix), out int n) ? n : -1;
                }
        }

        // the nodes a note can stand on after t steps from the word's first note
        var steps = new List<int[]>();
        var reached = new bool[NodeCount];
        reached[StartNode] = true;
        for (int t = 0; t < 12; t++)
        {
            steps.Add([.. Enumerable.Range(0, NodeCount).Where(k => reached[k])]);
            var after = new bool[NodeCount];
            for (int node = 0; node < NodeCount; node++)
            {
                if (!reached[node]) continue;
                for (int o = 0; o < End; o++)
                    if (NextNode[node * Outcomes + o] is >= 0 and int nn) after[nn] = true;
            }
            reached = after;
        }
        _nodesAtStep = [.. steps];
        _nodesAtStepWithStart = [.. steps.Select(a => a.Contains(StartNode) ? a : a.Append(StartNode).Order().ToArray())];

        // the step counts at each level
        var byLine = new double[6, Outcomes];
        var byBegins = new Dictionary<(int, int), double[]>();
        var byLastTwo = new Dictionary<(int, int, int), double[]>();
        var byNode = new Dictionary<int, double[]>();
        var knownByBegins = new Dictionary<(int, int), double[]>();
        var byPlace = new Dictionary<(int, int, int), double[]>();
        static double[] At<TKey>(Dictionary<TKey, double[]> d, TKey key) where TKey : notnull
        {
            if (!d.TryGetValue(key, out var a)) d[key] = a = new double[Outcomes];
            return a;
        }
        for (int line = 0; line < 6; line++)
            for (int o = 0; o < Outcomes; o++) byLine[line, o] = Floor;
        foreach (var r in tables.NoteSteps)
        {
            int p = NeumeContext.Parse(r.Neume);
            if (!nodeOf.TryGetValue(NeumeContext.Index(r.Begins, r.Line, p), out int node)) continue;
            int o = OutcomeOf(r.Move, r.NextBegins);
            byLine[r.Line, o] += r.Count;
            At(byBegins, (r.Begins, r.Line))[o] += r.Count;
            if (r.Begins == NeumeContext.BeginsNothing) At(byLastTwo, (r.Begins, r.Line, NeumeContext.LastTwo(p)))[o] += r.Count;
            At(byNode, node)[o] += r.Count;
            if (r.AccentPlace is int place)
            {
                At(knownByBegins, (r.Begins, r.Line))[o] += r.Count;
                At(byPlace, (r.Begins, r.Line, place + 2 + (r.LastSyllable ? 5 : 0)))[o] += r.Count;
            }
        }

        static double[] Smooth(double[]? counts, double[] coarser)
        {
            var s = new double[Outcomes];
            double total = counts?.Sum() ?? 0;
            for (int o = 0; o < Outcomes; o++) s[o] = ((counts?[o] ?? 0) + Smoothing * coarser[o]) / (total + Smoothing);
            return s;
        }
        var lineShare = new double[6][];
        var moveShare = new double[6][];
        for (int line = 0; line < 6; line++)
        {
            double total = 0;
            for (int o = 0; o < Outcomes; o++) total += byLine[line, o];
            lineShare[line] = new double[Outcomes];
            moveShare[line] = new double[Moves];
            for (int o = 0; o < Outcomes; o++) lineShare[line][o] = byLine[line, o] / total;
            // the move's share among the steps that do not end the word
            double going = 1 - lineShare[line][End];
            for (int o = 0; o < End; o++) moveShare[line][o / 3] += lineShare[line][o] / going;
        }

        Share = new double[Places * NodeCount * Outcomes];
        Factor = new double[Places * NodeCount * Outcomes];
        BeginsGivenMove = new double[Places * NodeCount * Outcomes];
        for (int node = 0; node < NodeCount; node++)
        {
            int b = NodeBegins[node], line = NodeLine[node], p = NodePrefix[node];
            var shareB = Smooth(byBegins.GetValueOrDefault((b, line)), lineShare[line]);
            var shareTwo = b == NeumeContext.BeginsNothing
                ? Smooth(byLastTwo.GetValueOrDefault((b, line, NeumeContext.LastTwo(p))), shareB)
                : shareB;
            var share = Smooth(byNode.GetValueOrDefault(node), shareTwo);
            var known = Smooth(knownByBegins.GetValueOrDefault((b, line)), lineShare[line]);
            for (int place = 0; place < Places; place++)
            {
                var atPlace = Smooth(byPlace.GetValueOrDefault((b, line, place)), known);
                var w = new double[Outcomes];
                double sum = 0;
                for (int o = 0; o < Outcomes; o++)
                {
                    bool reachable = o == End || NextNode[node * Outcomes + o] >= 0;
                    w[o] = known[o] > 0 && reachable ? share[o] * atPlace[o] / known[o] : 0;
                    sum += w[o];
                }
                int at = (place * NodeCount + node) * Outcomes;
                Share[at + End] = sum > 0 ? w[End] / sum : 0;
                for (int mvi = 0; mvi < Moves; mvi++)
                {
                    double moveTotal = 0;
                    for (int next = 0; next < 3; next++) moveTotal += w[mvi * 3 + next];
                    for (int next = 0; next < 3; next++)
                    {
                        int o = mvi * 3 + next;
                        Share[at + o] = sum > 0 ? w[o] / sum : 0;
                        Factor[at + o] = moveShare[line][mvi] > 0 ? Share[at + o] / moveShare[line][mvi] : 0;
                        BeginsGivenMove[at + o] = moveTotal > 0 ? w[o] / moveTotal : 0;
                    }
                }
            }
        }

        _moveShare = moveShare;

        // the units' text layouts, and the words' accents
        foreach (var r in tables.UnitLayouts)
        {
            string key = string.Join(" ", r.WordSyllables);
            if (!_unitLayouts.TryGetValue((r.Kind, r.Notes), out var own)) _unitLayouts[(r.Kind, r.Notes)] = own = new(StringComparer.Ordinal);
            own[key] = (r.WordSyllables, own.GetValueOrDefault(key).Count + r.Count);
            if (!_unitLayoutsAnyKind.TryGetValue(r.Notes, out var any)) _unitLayoutsAnyKind[r.Notes] = any = new(StringComparer.Ordinal);
            any[key] = (r.WordSyllables, any.GetValueOrDefault(key).Count + r.Count);
        }
        foreach (var r in tables.WordAccents)
        {
            if (r.Syllables < 3 || r.AccentFromEnd < 1 || r.AccentFromEnd > r.Syllables) continue;
            var ak = (r.Kind, r.Syllables);
            if (!_accents.TryGetValue(ak, out var byA)) _accents[ak] = byA = new();
            byA[r.AccentFromEnd] = byA.GetValueOrDefault(r.AccentFromEnd) + r.Count;
            if (!_accentsAnyKind.TryGetValue(r.Syllables, out var anyA)) _accentsAnyKind[r.Syllables] = anyA = new();
            anyA[r.AccentFromEnd] = anyA.GetValueOrDefault(r.AccentFromEnd) + r.Count;
        }

        _layouts = [.. tables.FigureLayouts];
        foreach (var r in _layouts.Where(r => r.Syllables >= 3 && r.AccentFromEnd is not null))
            _closingAccentShare[r.AccentFromEnd!.Value] = _closingAccentShare.GetValueOrDefault(r.AccentFromEnd!.Value) + r.Count;
        double closingTotal = _closingAccentShare.Values.Sum();
        foreach (var k in _closingAccentShare.Keys.ToList()) _closingAccentShare[k] /= Math.Max(1, closingTotal);
    }

    /// <summary>The kind whose antiphon words a library row's words are counted with: the row's
    /// own kind; the interior close as the closing word; the wide ordinary word as the ordinary
    /// word; the high opening as the opening word.</summary>
    public static string KindOfRow(string row) => row switch
    {
        WordProfileRow.InteriorCloseRow => nameof(MelodicSegmentKind.Termination),
        "WideBody" => nameof(MelodicSegmentKind.Body),
        "HighOpening" => nameof(MelodicSegmentKind.Initium),
        _ => row,
    };

    /// <summary>The antiphons' share of the move <paramref name="move"/> after a move on
    /// <paramref name="line"/>, among the steps that do not end a word.</summary>
    internal double MoveShare(int line, int move) => _moveShare[line][move + HeldWordFill.MaxMove];

    /// <summary>
    /// The text layouts (the syllables of each text word) a unit of the row's kind and
    /// <paramref name="notes"/> notes may take, with their weights: as the antiphons' units of
    /// that kind and note count have them, smoothed toward all kinds' units of that note count; a
    /// note count no antiphon unit has takes the longest counted below it. A unit of one note is
    /// one word of one syllable.
    /// </summary>
    public IReadOnlyList<(ImmutableArray<int> WordSyllables, double Weight)> LayoutsFor(string row, int notes)
    {
        string kind = KindOfRow(row);
        var result = new List<(ImmutableArray<int>, double)>();
        if (notes < 1) return result;
        if (notes == 1) { result.Add(([1], 1)); return result; }
        int n = notes;
        Dictionary<string, (ImmutableArray<int> Words, double Count)>? any = null;
        while (n >= 1 && !_unitLayoutsAnyKind.TryGetValue(n, out any)) n--;
        if (any is null) { result.Add(([Math.Max(1, (notes + 1) / 2)], 1)); return result; }
        var own = _unitLayouts.GetValueOrDefault((kind, n));
        double ownTotal = own?.Values.Sum(x => x.Count) ?? 0, anyTotal = any.Values.Sum(x => x.Count);
        foreach (var (key, (words, count)) in any.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (words.Sum() > notes) continue;
            double share = ((own?.GetValueOrDefault(key).Count ?? 0) + Smoothing * count / anyTotal) / (ownTotal + Smoothing);
            if (share > 0) result.Add((words, share));
        }
        return result;
    }

    /// <summary>The accents a text word of <paramref name="syllables"/> syllables in a unit of the
    /// row's kind may take, counted from its end, their weights summing to 1: a word of one
    /// syllable accented on it, of two on the first, of three or more as the antiphons' words of
    /// that kind and syllable count with a known accent have it, smoothed toward all kinds' (a
    /// count no antiphon word has takes the longest counted below it).</summary>
    public IReadOnlyList<(int AccentFromEnd, double Weight)> AccentsOf(string row, int syllables)
    {
        string kind = KindOfRow(row);
        int s = syllables;
        var result = new List<(int, double)>();
        if (s < 1) return result;
        if (s <= 2) { result.Add((s, 1)); return result; }
        var accentsAny = _accentsAnyKind.GetValueOrDefault(s) ?? _accentsAnyKind.GetValueOrDefault(_accentsAnyKind.Keys.Where(k => k < s).DefaultIfEmpty(3).Max());
        var accentsOwn = _accents.GetValueOrDefault((kind, s));
        double ownTotal = accentsOwn?.Values.Sum() ?? 0, anyTotal = accentsAny?.Values.Sum() ?? 0;
        foreach (int a in new[] { 1, 2, 3 })
        {
            double prior = anyTotal > 0 ? accentsAny!.GetValueOrDefault(a) / anyTotal : a == 1 ? 0 : 0.5;
            double share = ((accentsOwn?.GetValueOrDefault(a) ?? 0) + Smoothing * prior) / (ownTotal + Smoothing);
            if (share > 0) result.Add((a, share));
        }
        double total = result.Sum(x => x.Item2);
        return [.. result.Select(x => (x.Item1, x.Item2 / total))];
    }

    /// <summary>The plans of a unit that is one text word of <paramref name="syllables"/>
    /// syllables, one for each accent it may take (<see cref="AccentsOf"/>).</summary>
    public IReadOnlyList<(SyllablePlan Plan, double Weight)> AccentsFor(string row, int syllables)
        => [.. AccentsOf(row, syllables).Select(a => (new SyllablePlan(syllables, a.AccentFromEnd), a.Weight))];

    /// <summary>A unit's plan with these text words, each word's accent drawn by its weights
    /// (<see cref="AccentsOf"/>).</summary>
    public SyllablePlan DrawAccents(string row, ImmutableArray<int> wordSyllables, Random rng)
    {
        var accents = new int[wordSyllables.Length];
        for (int w = 0; w < accents.Length; w++)
        {
            var options = AccentsOf(row, wordSyllables[w]);
            double u = rng.NextDouble() * options.Sum(o => o.Weight), c = 0;
            accents[w] = options[^1].AccentFromEnd;
            foreach (var o in options)
            {
                c += o.Weight;
                if (u < c) { accents[w] = o.AccentFromEnd; break; }
            }
        }
        return new SyllablePlan(wordSyllables, [.. accents]);
    }

    /// <summary>
    /// The plans a unit of the row's kind and <paramref name="notes"/> notes may take, with their
    /// weights: each text layout (<see cref="LayoutsFor"/>) — a layout of one text word as one plan
    /// for each accent it may take, a layout of several text words as one plan, each word's accent
    /// drawn (<see cref="DrawAccents"/>).
    /// </summary>
    public IReadOnlyList<(SyllablePlan Plan, double Weight)> PlansFor(string row, int notes, Random rng)
    {
        var result = new List<(SyllablePlan, double)>();
        foreach (var (words, weight) in LayoutsFor(row, notes))
        {
            if (words.Length == 1)
                foreach (var (plan, share) in AccentsFor(row, words[0])) result.Add((plan, weight * share));
            else
                result.Add((DrawAccents(row, words, rng), weight));
        }
        return result;
    }

    /// <summary>The least weight an accent a user's cell names takes among a word's accents, so
    /// that an accent the antiphons' words of that length seldom or never have can still be laid
    /// as the cell's author wrote it; [DESIGNER].</summary>
    public const double SaidAccentFloor = 0.02;

    /// <summary>
    /// D462 fifth amendment (his "yes, 3F"): the plans a closing word of the row's kind and
    /// <paramref name="notes"/> notes may take when it ends with a user's cell of
    /// <paramref name="cellNotes"/> notes that says its syllables. The word is one text word; the
    /// cell's syllables are its last, so a word that is the cell whole has exactly the cell's
    /// syllables, and a longer word at least one more, no more than one for each note before the
    /// cell. The accent is where the cell says: on its named syllable; on an earlier syllable of
    /// the word than the cell's (0); or, where the cell does not say, any accent the word may take
    /// (<see cref="AccentsOf"/>). Each plan is weighed by the antiphons' share of words of that
    /// kind and note count with that many syllables (<see cref="LayoutsFor"/>) times the accent's
    /// weight; where the antiphons have no such word of a syllable count the cell allows, the
    /// fewest syllables the cell allows are taken. Empty when the word cannot hold the cell as
    /// written (an accent before a cell that is the whole word).
    /// </summary>
    public IReadOnlyList<(SyllablePlan Plan, double Weight)> PlansForCell(string row, int notes, int cellNotes, CellSyllables cell)
    {
        ArgumentNullException.ThrowIfNull(cell);
        var result = new List<(SyllablePlan, double)>();
        int g = cell.Groups, before = notes - cellNotes;
        if (g < 1 || before < 0 || cellNotes < g) return result;
        int from = before == 0 ? g : g + 1, to = before == 0 ? g : g + before;

        bool Add(int syllables, double layoutWeight)
        {
            int added = result.Count;
            var accents = AccentsOf(row, syllables);
            if (cell.AccentedGroup is int k && k >= 1)
            {
                int a = g - k + 1;
                if (a >= 1 && a <= syllables)
                    result.Add((new SyllablePlan(syllables, a),
                        layoutWeight * Math.Max(SaidAccentFloor, accents.FirstOrDefault(x => x.AccentFromEnd == a).Weight)));
            }
            else
            {
                foreach (var (a, w) in accents)
                    if (a <= syllables && (cell.AccentedGroup is null || a > g))
                        result.Add((new SyllablePlan(syllables, a), layoutWeight * w));
            }
            return result.Count > added;
        }

        foreach (var (words, weight) in LayoutsFor(row, notes))
            if (words.Length == 1 && words[0] >= from && words[0] <= to && weight > 0)
                Add(words[0], weight);
        for (int s = from; result.Count == 0 && s <= to; s++)
            Add(s, 1);
        return result;
    }

    /// <summary>One plan drawn from <paramref name="plans"/> in proportion to their weights; null
    /// when none has a weight.</summary>
    public static SyllablePlan? Draw(IReadOnlyList<(SyllablePlan Plan, double Weight)> plans, Random rng)
    {
        var list = plans.Where(p => p.Weight > 0).ToList();
        if (list.Count == 0) return null;
        double total = list.Sum(p => p.Weight), u = rng.NextDouble() * total, c = 0;
        foreach (var p in list)
        {
            c += p.Weight;
            if (u < c) return p.Plan;
        }
        return list[^1].Plan;
    }

    private static bool SameShape(FigureLayoutRow r, ImmutableArray<int> shape) => r.Shape.SequenceEqual(shape);

    /// <summary>A closing figure's notes from its last note.</summary>
    public static ImmutableArray<int> ShapeOf(ImmutableArray<int> ending) => [.. ending.Select(d => d - ending[^1])];

    /// <summary>
    /// D462 fourth amendment: how much more (above 1) or less often the antiphons close a word of
    /// three syllables or more accented as <paramref name="plan"/> with a figure of this shape
    /// (its last three notes, or a shorter word's notes) than with figures in general, smoothed
    /// toward 1; 1 for a word of one or two syllables, or a shape never counted.
    /// </summary>
    public double FigureAccentFactor(ImmutableArray<int> ending, SyllablePlan plan)
    {
        if (plan.LastWordSyllables < 3 || ending.IsDefaultOrEmpty) return 1;
        var shape = ShapeOf(ending.Length > 3 ? ending[^3..] : ending);
        double withA = 0, all = 0;
        foreach (var r in _layouts)
        {
            if (r.Syllables < 3 || r.AccentFromEnd is null || !SameShape(r, shape)) continue;
            all += r.Count;
            if (r.AccentFromEnd == plan.AccentFromEnd) withA += r.Count;
        }
        double p = _closingAccentShare.GetValueOrDefault(plan.AccentFromEnd);
        if (p <= 0) return 1;
        return (withA + Smoothing * p) / (all + Smoothing) / p;
    }

    /// <summary>
    /// D462 fourth amendment: what each of a closing figure's notes in the word begins, drawn as
    /// the antiphons' closing words of that shape lie on their syllables for a word of that many
    /// syllables (three or more together) and accent, smoothed toward the same shape whatever the
    /// accent; only layouts the word can hold (a figure that is the whole word begins its first
    /// syllable; the syllables the figure spans no more than the word's). Null where the shape was
    /// never counted: the fill then draws them with the notes.
    /// </summary>
    public ImmutableArray<int>? DrawLayout(ImmutableArray<int> ending, int wordNotes, SyllablePlan plan, Random rng)
    {
        // a figure lies on one text word: a unit of several is left to the fill
        if (ending.IsDefaultOrEmpty || ending.Length > 3 || plan.Words != 1) return null;
        var shape = ShapeOf(ending);
        int sylCap = Math.Min(3, plan.Syllables);
        var options = new Dictionary<string, (ImmutableArray<int> Begins, double Exact, double Any)>(StringComparer.Ordinal);
        foreach (var r in _layouts)
        {
            if (r.Syllables != sylCap || !SameShape(r, shape) || r.Begins.Length != ending.Length) continue;
            int spanned = r.Begins.Count(b => b == NeumeContext.BeginsSyllable) + (r.Begins[0] == NeumeContext.BeginsSyllable ? 0 : 1);
            bool whole = ending.Length == wordNotes;
            if (spanned > plan.Syllables || (whole && (r.Begins[0] != NeumeContext.BeginsSyllable || spanned != plan.Syllables))) continue;
            string key = string.Join(",", r.Begins);
            var cur = options.GetValueOrDefault(key, (r.Begins, 0, 0));
            options[key] = (r.Begins, cur.Exact + (r.AccentFromEnd == plan.AccentFromEnd ? r.Count : 0), cur.Any + r.Count);
        }
        if (options.Count == 0) return null;
        double exactTotal = options.Values.Sum(o => o.Exact), anyTotal = options.Values.Sum(o => o.Any);
        var list = options.OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => (kv.Value.Begins, W: (kv.Value.Exact + Smoothing * kv.Value.Any / anyTotal) / (exactTotal + Smoothing)))
            .Where(x => x.W > 0).ToList();
        double total = list.Sum(x => x.W), u = rng.NextDouble() * total, c = 0;
        foreach (var x in list)
        {
            c += x.W;
            if (u < c) return x.Begins;
        }
        return list[^1].Begins;
    }
}
