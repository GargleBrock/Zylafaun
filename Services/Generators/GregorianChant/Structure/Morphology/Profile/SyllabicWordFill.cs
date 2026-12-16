using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>A word's notes made with its syllables: the degrees, and what each note begins
/// (<see cref="NeumeContext.BeginsSyllable"/>, <see cref="NeumeContext.BeginsNeume"/> inside a
/// syllable, <see cref="NeumeContext.BeginsNothing"/> inside a neume).</summary>
public sealed record SyllabicFill(ImmutableArray<int> Notes, ImmutableArray<int> Begins);

/// <summary>
/// THE HELD FILL WITH SYLLABLES (D462 third and fourth amendments): <see cref="HeldWordFill"/>'s
/// fill, each next note drawn TOGETHER WITH WHAT IT BEGINS — a syllable, a neume inside its
/// syllable, or nothing (it continues a neume) — each step weighed by the word's own move weight
/// times the syllable model's weight for that move and beginning after a note in that context
/// (what the note begins, the move into it and the whole of its neume so far) at its syllable's
/// place from the accent (<see cref="WordSyllableModel.Factor"/>). The counting of the ways of
/// finishing holds the word to everything <see cref="HeldWordFill"/> holds it to and also to its
/// drawn syllable count, so the word ends having begun exactly that many syllables; the accent's
/// place is the plan's. A fixed ending's notes are taken whole as before; what they begin is taken
/// as given where the caller gives it (a Gregorian figure's layout), and otherwise drawn by the
/// model's share of each beginning after that move (<see cref="WordSyllableModel.BeginsGivenMove"/>).
/// The hard rules and the redraws are <see cref="HeldWordFill.Fill"/>'s.
/// </summary>
public static class SyllabicWordFill
{
    private const int Flags = 4;

    /// <summary>A word counted under one syllable plan, ready to be drawn: <see cref="Ways"/> is the
    /// weight of all the ways of making it — how well the plan (its accent's place above all) fits
    /// the outline, by which the caller chooses among plans.</summary>
    public sealed class Counted
    {
        internal Counted(DrawnWordOutline outline, HeldFillContext context, SyllablePlan plan, object bands, double ways)
        {
            Outline = outline;
            Context = context;
            Plan = plan;
            Bands = bands;
            Ways = ways;
        }

        public DrawnWordOutline Outline { get; }
        public HeldFillContext Context { get; }
        public SyllablePlan Plan { get; }
        public double Ways { get; }
        internal object Bands { get; }
    }

    /// <summary>The word counted under <paramref name="plan"/>; null when no line can be filled.</summary>
    public static Counted? Count(
        DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context, WordSyllableModel model,
        SyllablePlan plan, ImmutableArray<int> fixedEnding = default, ImmutableArray<int> fixedBegins = default)
    {
        var bands = Plan(outline, tables, context, model, plan, fixedEnding, fixedBegins);
        return bands is null ? null : new Counted(outline, context, plan, bands, bands.Count == 0 ? 1 : bands.Sum(b => b.Total));
    }

    public static SyllabicFill? Fill(
        DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context, WordSyllableModel model,
        SyllablePlan plan, Random rng, ImmutableArray<int> fixedEnding = default, ImmutableArray<int> fixedBegins = default)
        => Count(outline, tables, context, model, plan, fixedEnding, fixedBegins) is { } counted ? Draw(counted, rng) : null;

    /// <summary>The counted word's notes and what they begin; null when every draw broke a rule
    /// checked on the whole word (<see cref="HeldWordFill.Fill"/>'s).</summary>
    public static SyllabicFill? Draw(Counted counted, Random rng)
    {
        var bands = (List<Band>)counted.Bands;
        var outline = counted.Outline;
        var context = counted.Context;
        for (int attempt = 0; attempt < HeldWordFill.FramedTritoneRedraws; attempt++)
        {
            var fill = Sample(bands, outline, rng);
            var path = fill.Notes;
            if (MelodicGrammarAnalyzer.ContainsFramedTritone(path, context.Contract)) continue;
            if (context.OrnamentsWithinAThird && RecitationOrnament.Breaks(path, context.Contract.TenorDegree)) continue;
            if (context.RecitesOnTheModesTones
                && RecitationOrnament.RecitesOffTheTones(path, context.Contract.TenorDegree, context.ParticipatingTones)) continue;
            return fill;
        }
        return null;
    }

    /// <summary>
    /// SYLLABLES LAID ON FINISHED NOTES (D462 fourth amendment): a word whose notes were fixed
    /// before any syllable — a word taken whole from the word store, a word the walker made, a
    /// cell — is given its syllable plan and what each note begins by the same model, its notes
    /// taken as given. Each plan in <paramref name="plans"/> is weighed by its own weight times
    /// the weight of all the ways its syllables can lie on these notes (each step by the
    /// antiphons' share of that move and that beginning after a note in that context at that
    /// place, the word's end included); one plan is drawn, then what each note begins. A word
    /// stored with its syllables (<paramref name="syllableSizes"/>, the notes of each) keeps
    /// them: only its accent, and which of its other notes begin a neume, are drawn. A move wider
    /// than a fifth is counted as a fifth. Null when no plan can lie on the notes.
    /// </summary>
    public static (SyllabicFill Fill, SyllablePlan Plan)? LayOn(
        IReadOnlyList<int> notes, WordSyllableModel model, IReadOnlyList<(SyllablePlan Plan, double Weight)> plans,
        Random rng, IReadOnlyList<int>? syllableSizes = null)
    {
        int n = notes.Count;
        if (n == 0) return null;
        bool[]? starts = null;
        if (syllableSizes is { Count: > 0 } && syllableSizes.Sum() == n && syllableSizes.All(x => x > 0))
        {
            starts = new bool[n];
            int at = 0;
            foreach (int size in syllableSizes) { starts[at] = true; at += size; }
        }
        int nodes = model.NodeCount;
        var laid = new List<(SyllablePlan Plan, double Weight, double[][] Ways)>();
        foreach (var (plan, weight) in plans)
        {
            int S = plan.Syllables;
            if (weight <= 0 || !plan.IsValid || S > n) continue;
            if (starts is not null && starts.Count(x => x) != S) continue;
            var ways = new double[n][];
            for (int t = 0; t < n; t++) ways[t] = new double[nodes * S];
            int lastPlace = plan.PlaceOf(S - 1);
            for (int node = 0; node < nodes; node++) ways[n - 1][node * S + S - 1] = model.EndShare(lastPlace, node);
            for (int t = n - 2; t >= 0; t--)
            {
                int mv = Math.Clamp(notes[t + 1] - notes[t], -HeldWordFill.MaxMove, HeldWordFill.MaxMove);
                for (int node = 0; node < nodes; node++)
                    for (int syl = Math.Max(0, S - 1 - (n - 1 - t)); syl <= Math.Min(S - 1, t); syl++)
                    {
                        int place = plan.PlaceOf(syl);
                        int share = (place * nodes + node) * WordSyllableModel.Outcomes;
                        double sum = 0;
                        for (int next = 0; next < 3; next++)
                        {
                            if (starts is not null && starts[t + 1] != (next == NeumeContext.BeginsSyllable)) continue;
                            int sn = next == NeumeContext.BeginsSyllable ? syl + 1 : syl;
                            if (sn >= S) continue;
                            int o = WordSyllableModel.OutcomeOf(mv, next);
                            if (next == NeumeContext.BeginsSyllable && plan.BeginsWord(sn))
                            {
                                // a text word ends on this note; the next begins after this move
                                sum += model.EndShare(place, node) * model.MoveShare(model.NodeLine[node], mv) * ways[t + 1][model.StartNode * S + sn];
                                continue;
                            }
                            int nn = model.NextNode[node * WordSyllableModel.Outcomes + o];
                            if (nn >= 0) sum += model.Share[share + o] * ways[t + 1][nn * S + sn];
                        }
                        ways[t][node * S + syl] = sum;
                    }
            }
            double total = ways[0][model.StartNode * S];
            if (total > 0) laid.Add((plan, weight * total, ways));
        }
        if (laid.Count == 0) return null;
        double all = laid.Sum(x => x.Weight), u = rng.NextDouble() * all, c = 0;
        var pick = laid[^1];
        foreach (var x in laid)
        {
            c += x.Weight;
            if (u < c) { pick = x; break; }
        }
        {
            var plan = pick.Plan;
            int S = plan.Syllables;
            var begins = new int[n];
            int node = model.StartNode, syl = 0;
            var w = new double[3];
            for (int t = 0; t + 1 < n; t++)
            {
                int mv = Math.Clamp(notes[t + 1] - notes[t], -HeldWordFill.MaxMove, HeldWordFill.MaxMove);
                int place = plan.PlaceOf(syl);
                int share = (place * nodes + node) * WordSyllableModel.Outcomes;
                double sum = 0;
                bool wordStart = syl + 1 < S && plan.BeginsWord(syl + 1);
                for (int next = 0; next < 3; next++)
                {
                    w[next] = 0;
                    if (starts is not null && starts[t + 1] != (next == NeumeContext.BeginsSyllable)) continue;
                    int sn = next == NeumeContext.BeginsSyllable ? syl + 1 : syl;
                    if (sn >= S) continue;
                    int o = WordSyllableModel.OutcomeOf(mv, next);
                    if (next == NeumeContext.BeginsSyllable && wordStart)
                        w[next] = model.EndShare(place, node) * model.MoveShare(model.NodeLine[node], mv) * pick.Ways[t + 1][model.StartNode * S + sn];
                    else
                    {
                        int nn = model.NextNode[node * WordSyllableModel.Outcomes + o];
                        if (nn >= 0) w[next] = model.Share[share + o] * pick.Ways[t + 1][nn * S + sn];
                    }
                    sum += w[next];
                }
                double v = rng.NextDouble() * sum, acc = 0;
                int chosen = 2;
                for (int next = 0; next < 3; next++)
                {
                    acc += w[next];
                    if (w[next] > 0 && v < acc) { chosen = next; break; }
                }
                if (w[chosen] <= 0) chosen = Array.FindLastIndex(w, x => x > 0);
                begins[t + 1] = chosen;
                node = chosen == NeumeContext.BeginsSyllable && wordStart
                    ? model.StartNode
                    : model.NextNode[node * WordSyllableModel.Outcomes + WordSyllableModel.OutcomeOf(mv, chosen)];
                if (chosen == NeumeContext.BeginsSyllable) syl++;
            }
            return (new SyllabicFill([.. notes], [.. begins]), plan);
        }
    }

    private static SyllabicFill Sample(List<Band> bands, DrawnWordOutline outline, Random rng)
    {
        if (bands.Count == 0) return new SyllabicFill([outline.Start], [NeumeContext.BeginsSyllable]);
        double total = bands.Sum(b => b.Total), u = rng.NextDouble() * total, c = 0;
        var band = bands[^1];
        foreach (var b in bands)
        {
            c += b.Total;
            if (u < c) { band = b; break; }
        }
        return band.Sample(rng);
    }

    private static List<Band>? Plan(DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context,
        WordSyllableModel model, SyllablePlan plan, ImmutableArray<int> fixedEnding, ImmutableArray<int> fixedBegins)
    {
        int n = outline.NoteCount, s = outline.Start, e = outline.End, r = outline.Ambitus;
        if (n < 1 || r < 0 || !plan.IsValid || plan.Syllables > n)
            return null;
        var ending = fixedEnding.IsDefaultOrEmpty ? ImmutableArray<int>.Empty : fixedEnding;
        var endingBegins = fixedBegins.IsDefaultOrEmpty || fixedBegins.Length != ending.Length ? ImmutableArray<int>.Empty : fixedBegins;
        if (ending.Length > 0 && (ending.Length > n || ending[^1] != e || (ending.Length == n && ending[0] != s)
            || HeldWordFill.BreaksNeighbourRule(ending, context.Contract)))
            return null;
        if (endingBegins.Length > 0 && ending.Length == n && endingBegins[0] != NeumeContext.BeginsSyllable) return null;
        if (n == 1)
        {
            return s == e && r == 0 && s >= context.LowestNote && s <= context.HighestNote && outline.Contour == 0 && plan.Syllables == 1
                ? []
                : null;
        }

        var bands = new List<Band>();
        for (int m = Math.Max(s, e) - r; m <= Math.Min(s, e); m++)
        {
            if (m < context.LowestNote || m + r > context.HighestNote) continue;
            if (ending.Length > 0 && (ending.Min() < m || ending.Max() > m + r)) continue;
            if (HeldWordFill.ContourOf(s, e, m, r, context.LevelAmbitusMax, context.ContourMinRise) != outline.Contour) continue;
            var band = new Band(m, outline, tables, context, model, plan, ending, endingBegins);
            if (band.Total > 0) bands.Add(band);
        }
        return bands.Count == 0 ? null : bands;
    }

    private sealed class Band
    {
        public readonly double Total;
        private readonly int _lowest;
        private readonly DrawnWordOutline _o;
        private readonly WordSyllableModel _model;
        private readonly SyllablePlan _plan;
        private readonly int _runs, _width, _syllables, _nodes;
        private readonly ImmutableArray<int> _ending, _endingBegins;
        private readonly int _endingFrom;
        private readonly double[] _moveWeights;
        private readonly double[]? _firstMoveFactor;
        private readonly double[][] _ways;
        private const int MoveSpan = WordSyllableModel.Moves;

        public Band(int lowest, DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context,
            WordSyllableModel model, SyllablePlan plan, ImmutableArray<int> ending, ImmutableArray<int> endingBegins)
        {
            _lowest = lowest;
            _o = outline;
            _model = model;
            _plan = plan;
            _ending = ending;
            _endingBegins = endingBegins;
            _endingFrom = outline.NoteCount - ending.Length;
            _runs = context.RecitationWord ? Math.Max(1, context.Walker.Recitation.RunMax) : 1;
            _width = outline.Ambitus + 1;
            _syllables = plan.Syllables;
            _nodes = model.NodeCount;
            int n = outline.NoteCount;

            _moveWeights = new double[2 * 6 * _width * _runs * MoveSpan];
            for (int inner = 0; inner < 2; inner++)
                for (int line = 0; line < 6; line++)
                    for (int v = 0; v < _width; v++)
                        for (int run = 0; run < _runs; run++)
                            for (int mv = -HeldWordFill.MaxMove; mv <= HeldWordFill.MaxMove; mv++)
                                _moveWeights[WeightIndex(inner == 1, line, v, run, mv)] =
                                    HeldWordFill.MoveWeight(tables, context, line, lowest + v, run, mv, inner == 1);
            if (context.JoinMove is int join)
            {
                _firstMoveFactor = new double[MoveSpan];
                for (int mv = -HeldWordFill.MaxMove; mv <= HeldWordFill.MaxMove; mv++)
                    _firstMoveFactor[mv + HeldWordFill.MaxMove] = WordJoinMoves.FirstMoveFactor(join, mv);
            }

            int states = _width * Flags * _nodes * _syllables * _runs;
            _ways = new double[n][];
            for (int t = 0; t < n; t++) _ways[t] = new double[states];
            // the word ends on its last note, in its last syllable: weighed by the antiphons' share of
            // words ending after a note in that context there
            int endV = outline.End - lowest;
            int lastPlace = plan.PlaceOf(_syllables - 1);
            foreach (int node in model.NodesAt(n - 1, plan.Words > 1))
                for (int run = 0; run < _runs; run++)
                    _ways[n - 1][Index(endV, 3, node, _syllables - 1, run)] = model.EndShare(lastPlace, node);

            var buffer = new Step[WordSyllableModel.Outcomes];
            for (int t = n - 2; t >= 0; t--)
            {
                // the syllables begun by note t lie between these
                int sLow = Math.Max(0, _syllables - 1 - (n - 1 - t)), sHigh = Math.Min(_syllables - 1, t);
                for (int v = 0; v < _width; v++)
                    for (int f = 0; f < Flags; f++)
                    {
                        // a note on the lowest or highest line has touched it
                        if ((v == 0 && (f & 1) == 0) || (v == outline.Ambitus && (f & 2) == 0)) continue;
                        foreach (int node in model.NodesAt(t, plan.Words > 1))
                        {
                            for (int syl = sLow; syl <= sHigh; syl++)
                                for (int run = 0; run < _runs; run++)
                                {
                                    int count = Steps(t, v, f, node, syl, run, buffer);
                                    double sum = 0;
                                    for (int k = 0; k < count; k++) sum += buffer[k].Weight;
                                    _ways[t][Index(v, f, node, syl, run)] = sum;
                                }
                        }
                    }
            }

            int startV = outline.Start - lowest;
            bool apexBreached = outline.ApexThird is int a && startV == outline.Ambitus && HeldWordFill.ThirdOf(0, n) != a;
            Total = apexBreached ? 0 : _ways[0][Index(startV, StartFlags(), model.StartNode, 0, 0)];
        }

        private int StartFlags()
        {
            int startV = _o.Start - _lowest;
            return (startV == 0 ? 1 : 0) | (startV == _o.Ambitus ? 2 : 0);
        }

        private int Index(int v, int f, int node, int syl, int run) => (((v * Flags + f) * _nodes + node) * _syllables + syl) * _runs + run;

        private int WeightIndex(bool inner, int line, int v, int run, int move)
            => ((((inner ? 1 : 0) * 6 + line) * _width + v) * _runs + run) * MoveSpan + move + HeldWordFill.MaxMove;

        private readonly record struct Step(int Move, int Next, int NextFlags, int NextNode, double Weight);

        private int Steps(int t, int v, int f, int node, int syl, int run, Step[] buffer)
        {
            int count = 0;
            int n = _o.NoteCount, r = _o.Ambitus;
            int? given = t + 1 >= _endingFrom ? _ending[t + 1 - _endingFrom] - _lowest : null;
            int? givenBegins = t + 1 >= _endingFrom && _endingBegins.Length > 0 ? _endingBegins[t + 1 - _endingFrom] : null;
            bool takenWhole = t + 1 > _endingFrom;
            int from = given is int g0 && takenWhole ? g0 - v : -HeldWordFill.MaxMove;
            int to = given is int g1 && takenWhole ? g1 - v : HeldWordFill.MaxMove;
            int place = _plan.PlaceOf(syl);
            int at = (place * _nodes + node) * WordSyllableModel.Outcomes;
            int line = _model.NodeLine[node];
            for (int mv = from; mv <= to; mv++)
            {
                int vn = v + mv;
                if (given is int g && vn != g) continue;
                if (mv < -HeldWordFill.MaxMove || mv > HeldWordFill.MaxMove) continue;
                if (vn < 0 || vn > r) continue;
                if (_o.ApexThird is int a && (f & 2) == 0 && vn == r && HeldWordFill.ThirdOf(t + 1, n) != a) continue;
                int fn = f | (vn == 0 ? 1 : 0) | (vn == r ? 2 : 0);
                double moveW;
                if (takenWhole) moveW = 1.0;
                else
                {
                    moveW = _moveWeights[WeightIndex(t + 1 < n - 1, line, v, run, mv)];
                    if (t == 0 && _firstMoveFactor is not null) moveW *= _firstMoveFactor[mv + HeldWordFill.MaxMove];
                }
                if (moveW <= 0) continue;
                int nextRun = mv == 0 ? Math.Min(run + 1, _runs - 1) : 0;
                for (int next = 0; next < 3; next++)
                {
                    // a given beginning is taken as given; a note given only as inside its
                    // syllable begins a neume there or continues one, drawn
                    bool insideGiven = givenBegins == NeumeContext.InsideSyllable;
                    if (insideGiven ? next == NeumeContext.BeginsSyllable : givenBegins is int gb && next != gb) continue;
                    int sn = next == NeumeContext.BeginsSyllable ? syl + 1 : syl;
                    if (sn >= _syllables) continue;
                    int o = WordSyllableModel.OutcomeOf(mv, next);
                    int nn;
                    double w;
                    if (next == NeumeContext.BeginsSyllable && _plan.BeginsWord(sn))
                    {
                        // a text word of the unit ends on this note and the next begins: the
                        // antiphons' share of words ending after a note in this context, and the
                        // next note stands as a word's first
                        nn = _model.StartNode;
                        w = moveW * _model.EndShare(place, node);
                    }
                    else
                    {
                        nn = _model.NextNode[node * WordSyllableModel.Outcomes + o];
                        if (nn < 0) continue;
                        w = moveW * (takenWhole
                            ? (givenBegins is not null && !insideGiven ? 1.0 : _model.BeginsGivenMove[at + o])
                            : _model.Factor[at + o]);
                    }
                    if (w <= 0) continue;
                    double ways = _ways[t + 1][Index(vn, fn, nn, sn, nextRun)];
                    if (ways <= 0) continue;
                    buffer[count++] = new Step(mv, next, fn, nn, w * ways);
                }
            }
            return count;
        }

        public SyllabicFill Sample(Random rng)
        {
            int n = _o.NoteCount;
            var path = new int[n];
            var begins = new int[n];
            path[0] = _o.Start;
            begins[0] = NeumeContext.BeginsSyllable;
            int v = _o.Start - _lowest, f = StartFlags(), node = _model.StartNode, syl = 0, run = 0;
            var options = new Step[WordSyllableModel.Outcomes];
            for (int t = 0; t < n - 1; t++)
            {
                int count = Steps(t, v, f, node, syl, run, options);
                double total = 0;
                for (int k = 0; k < count; k++) total += options[k].Weight;
                double u = rng.NextDouble() * total, c = 0;
                var pick = options[count - 1];
                for (int k = 0; k < count; k++)
                {
                    c += options[k].Weight;
                    if (u < c) { pick = options[k]; break; }
                }
                run = pick.Move == 0 ? Math.Min(run + 1, _runs - 1) : 0;
                v += pick.Move;
                f = pick.NextFlags;
                node = pick.NextNode;
                if (pick.Next == NeumeContext.BeginsSyllable) syl++;
                path[t + 1] = _lowest + v;
                begins[t + 1] = pick.Next;
            }
            return new SyllabicFill([.. path], [.. begins]);
        }
    }
}
