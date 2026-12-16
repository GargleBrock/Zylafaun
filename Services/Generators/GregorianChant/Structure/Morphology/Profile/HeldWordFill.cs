using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Grammar;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// The outline of one word, drawn before its inner notes (D294 seventy-second to
/// seventy-fifth amendments): the note count, the range in steps, the contour class (the
/// measurement's order: Level, Ascent, Descent, Arch, Trough, Oscillation), the third of
/// the word holding its highest note (null where none is drawn), and the first and last
/// notes. Degrees from the final.
/// </summary>
public sealed record DrawnWordOutline(int NoteCount, int Ambitus, int Contour, int? ApexThird, int Start, int End);

/// <summary>
/// What the held fill needs beyond the tables: the mode, the lowest and highest note it may
/// use (the mode's ambitus, as the walker's pool), whether the word is a recitation word,
/// and the walker's soft weights kept on by the eighty-first amendment (1).
/// </summary>
public sealed record HeldFillContext
{
    public required ModalContract Contract { get; init; }
    public required int LowestNote { get; init; }
    public required int HighestNote { get; init; }
    public bool RecitationWord { get; init; }

    /// <summary>D488 and its first amendment: the word recites (a Tenor or a Flexa word), so an
    /// ornament between two soundings of its recited pitch may lie at most a third from it
    /// (<see cref="Grammar.RecitationOrnament"/>); a fill that breaks this is drawn again.</summary>
    public bool OrnamentsWithinAThird { get; init; }

    /// <summary>D489: the word recites (a Tenor or a Flexa word), so the pitch it recites on
    /// must be the mode's reciting tone or one of <see cref="ParticipatingTones"/>
    /// (<see cref="Grammar.RecitationOrnament.RecitesOffTheTones"/>); a fill that recites
    /// elsewhere is drawn again.</summary>
    public bool RecitesOnTheModesTones { get; init; }

    /// <summary>D489: the participating tones the mode declares (none at start), on which a
    /// recitation word may recite as well as on the reciting tone.</summary>
    public IReadOnlySet<int> ParticipatingTones { get; init; } = new HashSet<int>();

    /// <summary>D512: the move across the join into the word's first note, inside a phrase;
    /// the word's first move is then weighed by how the corpus moves after such a join
    /// (<see cref="Grammar.WordJoinMoves.FirstMoveFactor"/>). Null: no join known.</summary>
    public int? JoinMove { get; init; }

    /// <summary>D294 ninety-eighth amendment: the mode's register, whose moves from each note
    /// weigh every move of the fill (<see cref="WordRegister.MoveFactor"/>). Null: no such weight.</summary>
    public WordRegister? Register { get; init; }
    public WalkerParameters Walker { get; init; } = WalkerParameters.Default;
    public double RepercussionDial { get; init; } = RepercussionParameters.Default;
    public int LevelAmbitusMax { get; init; } = WordMorphologyMeasurementOptions.Default.LevelAmbitusMax;
    public int ContourMinRise { get; init; } = WordMorphologyMeasurementOptions.Default.ContourMinRise;

    /// <summary>The context for a word in <paramref name="mode"/>: the mode's ambitus, the
    /// walker's resolved parameters and the Repercussion slider unless given.</summary>
    public static HeldFillContext For(
        int mode, bool recitationWord, WalkerParameters? walker = null, double? repercussionDial = null)
    {
        var contract = ModalContract.Get(mode);
        return new HeldFillContext
        {
            Contract = contract,
            LowestNote = contract.AmbitusFloor,
            HighestNote = contract.Ambitusceiling,
            RecitationWord = recitationWord,
            Walker = walker ?? WalkerParameters.Current,
            RepercussionDial = repercussionDial ?? RepercussionParameters.Dial,
        };
    }
}

/// <summary>
/// THE HELD FILL (D294 seventy-seventh to eighty-first amendments): the notes between a
/// word's drawn first and last notes, chosen one at a time, each next note weighed by the
/// move-after-move table's line for the move just made, times how the antiphons' words move on
/// from the note it leaves (ninety-eighth), times the inner-notes table at its strength
/// (seventy-ninth, eighty-fifth; none at start since the ninety-eighth), times the recitation
/// words' reciting-tone weights and the mutable-B weight (eighty-first (1)). Before each note every way of finishing the
/// word is counted — ending on the drawn last note, keeping the drawn range and touching
/// both its top and its bottom, keeping the contour class, reaching the top first in the
/// drawn third — and the next note is drawn in proportion to its own weight times the
/// weight of all the ways of finishing from it, so no word slips its outline.
/// <para>Hard: nothing wider than a fifth (seventy-eighth); no tritone between neighbouring
/// notes, and no framed tritone (eightieth (3), its choice (a)) — the framed tritone needs
/// the line's low point since its last peak, so a filled word that frames one is refused
/// whole and drawn again. Every other walker rule is a dial, off at start, and is not
/// applied here.</para>
/// </summary>
public static class HeldWordFill
{
    /// <summary>Nothing wider than a fifth, in steps (seventy-eighth amendment).</summary>
    public const int MaxMove = 4;

    /// <summary>How many times a word that frames a tritone is drawn again before the
    /// outline is given up; [DESIGNER].</summary>
    public const int FramedTritoneRedraws = 20;

    private const int Flags = 4;
    private const int Lines = 6;

    /// <summary>The contour class of a word with these ends, lowest note and range — the
    /// measurement's rule (<c>ClassifyContour</c>), which these four numbers decide.</summary>
    public static int ContourOf(int start, int end, int lowest, int ambitus, int levelAmbitusMax, int minRise)
    {
        if (ambitus <= levelAmbitusMax) return 0;
        int top = lowest + ambitus;
        if (top - start >= minRise && top - end >= minRise) return 3;
        if (start - lowest >= minRise && end - lowest >= minRise) return 4;
        return end > start ? 1 : end < start ? 2 : 5;
    }

    /// <summary>The third of a word of <paramref name="noteCount"/> notes that note
    /// <paramref name="index"/> falls in — the measurement's apex rule.</summary>
    public static int ThirdOf(int index, int noteCount)
    {
        double frac = (double)index / (noteCount - 1);
        return frac < 1.0 / 3.0 ? 0 : frac > 2.0 / 3.0 ? 2 : 1;
    }

    /// <summary>Whether any line can be filled under <paramref name="outline"/>.</summary>
    public static bool CanFill(DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context,
        ImmutableArray<int> fixedEnding = default)
        => Plan(outline, tables, context, fixedEnding) is not null;

    /// <summary>The word's notes under <paramref name="outline"/>; null when no line can be
    /// filled under it, or every draw framed a tritone.</summary>
    /// <param name="fixedEnding">The word's last notes, given whole — a cadence word's closing
    /// figure (ninety-third amendment); its last note is the outline's. The move into its
    /// first note is drawn as any move; its own moves are taken as given, and an ending that
    /// breaks a hard rule — a move wider than a fifth, a tritone between neighbours — is
    /// refused whole (ninety-fourth amendment); the framed tritone is checked on the whole
    /// word. Empty: no fixed ending.</param>
    public static ImmutableArray<int>? Fill(
        DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context, Random rng,
        ImmutableArray<int> fixedEnding = default)
    {
        var plan = Plan(outline, tables, context, fixedEnding);
        if (plan is null) return null;
        for (int attempt = 0; attempt < FramedTritoneRedraws; attempt++)
        {
            var path = plan.Sample(rng);
            if (MelodicGrammarAnalyzer.ContainsFramedTritone(path, context.Contract)) continue;
            // D488 first amendment: a recitation's ornaments stay within a third of the recited pitch.
            if (context.OrnamentsWithinAThird && RecitationOrnament.Breaks(path, context.Contract.TenorDegree)) continue;
            // D489: a recitation recites on the reciting tone, or on a participating tone.
            if (context.RecitesOnTheModesTones
                && RecitationOrnament.RecitesOffTheTones(path, context.Contract.TenorDegree, context.ParticipatingTones)) continue;
            return path;
        }
        return null;
    }

    private static FillPlan? Plan(DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context,
        ImmutableArray<int> fixedEnding)
    {
        int n = outline.NoteCount, s = outline.Start, e = outline.End, r = outline.Ambitus;
        if (n < 1 || r < 0) return null;
        var ending = fixedEnding.IsDefaultOrEmpty ? ImmutableArray<int>.Empty : fixedEnding;
        if (ending.Length > 0 && (ending.Length > n || ending[^1] != e || (ending.Length == n && ending[0] != s)
            || BreaksNeighbourRule(ending, context.Contract)))
            return null;
        if (n == 1)
        {
            return s == e && r == 0 && s >= context.LowestNote && s <= context.HighestNote
                && outline.Contour == 0
                ? new FillPlan(outline, [])
                : null;
        }

        var bands = new List<Band>();
        for (int m = Math.Max(s, e) - r; m <= Math.Min(s, e); m++)
        {
            if (m < context.LowestNote || m + r > context.HighestNote) continue;
            if (ending.Length > 0 && (ending.Min() < m || ending.Max() > m + r)) continue;
            if (ContourOf(s, e, m, r, context.LevelAmbitusMax, context.ContourMinRise) != outline.Contour) continue;
            var band = new Band(m, outline, tables, context, ending);
            if (band.Total > 0) bands.Add(band);
        }
        return bands.Count == 0 ? null : new FillPlan(outline, bands);
    }

    /// <summary>Whether a run of notes holds a move wider than a fifth or a tritone between
    /// neighbouring notes — the hard rules between neighbours (seventy-eighth, eightieth).</summary>
    public static bool BreaksNeighbourRule(IReadOnlyList<int> notes, ModalContract contract)
    {
        for (int i = 1; i < notes.Count; i++)
            if (Math.Abs(notes[i] - notes[i - 1]) > MaxMove || contract.IsTritone(notes[i - 1], notes[i])) return true;
        return false;
    }

    /// <summary>
    /// The weight of moving <paramref name="move"/> steps from <paramref name="current"/>, on
    /// the table's <paramref name="line"/>, with the current note sounded
    /// <paramref name="runIndex"/> + 1 times in a row; zero where a hard rule refuses it.
    /// </summary>
    internal static double MoveWeight(
        WordMorphologyRowTables tables, HeldFillContext context,
        int line, int current, int runIndex, int move, bool landsOnInnerNote)
    {
        int d = current + move;
        if (Math.Abs(move) > MaxMove) return 0;
        if (d < context.LowestNote || d > context.HighestNote) return 0;
        var contract = context.Contract;
        if (contract.IsTritone(current, d)) return 0;

        double x = tables.MoveAfterMove[line].GetValueOrDefault(move);
        if (x <= 0) return 0;
        // D294 ninety-eighth amendment: the move as the antiphons' words move on from this note.
        if (context.Register is { } register) x *= register.MoveFactor(current, move);
        if (landsOnInnerNote && tables.InnerNotesStrength > 0)
        {
            double share = tables.InnerNotes.GetValueOrDefault(d);
            if (share <= 0) return 0;
            x *= Math.Pow(share, tables.InnerNotesStrength);
        }

        int tenor = contract.TenorDegree;
        if (context.RecitationWord)
        {
            var rec = context.Walker.Recitation;
            if (move == 0 && d == tenor && runIndex + 1 < rec.RunMax)
                x *= rec.WeightScale * (rec.WeightBase + rec.WeightDialScale * context.RepercussionDial);
            if (current == tenor && move > 0)
                x *= move == 1 ? rec.OrnamentDepartStepWeight
                   : move == 2 ? rec.OrnamentDepartThirdWeight
                   : rec.OrnamentDepartWideWeight;
            if (current > tenor)
                x *= d == tenor ? rec.OrnamentReturnToTenorWeight
                   : d > tenor ? rec.OrnamentStayAboveWeight
                   : rec.OrnamentBelowTenorWeight;
        }
        if (contract.MutableStepMod7 is int mutable && (((d % 7) + 7) % 7) == mutable)
            x *= context.Walker.Register.MutableDegreeScarcityFactor;
        return x;
    }

    private static int RunStates(HeldFillContext context)
        => context.RecitationWord ? Math.Max(1, context.Walker.Recitation.RunMax) : 1;

    /// <summary>One lowest note of the word: the count, for every position and state, of the
    /// weighted ways of finishing the word from there.</summary>
    private sealed class Band
    {
        public readonly int Lowest;
        public readonly double Total;
        private readonly double[][] _ways;
        private readonly DrawnWordOutline _o;
        private readonly int _runs;

        // the fixed ending and the index of its first note (the note count when none)
        private readonly ImmutableArray<int> _ending;
        private readonly int _endingFrom;

        // the move weights, read once: [lands on an inner note][line][note][run][move]
        private readonly double[] _moveWeights;
        private const int MoveSpan = 2 * MaxMove + 1;

        // D512: the first move's factor after the join into the word; null where none is known
        private readonly double[]? _firstMoveFactor;

        public Band(int lowest, DrawnWordOutline outline, WordMorphologyRowTables tables, HeldFillContext context,
            ImmutableArray<int> ending)
        {
            Lowest = lowest;
            _o = outline;
            _ending = ending;
            _endingFrom = outline.NoteCount - ending.Length;
            _runs = RunStates(context);
            int n = outline.NoteCount, width = outline.Ambitus + 1;
            int states = width * Flags * Lines * _runs;

            _moveWeights = new double[2 * Lines * width * _runs * MoveSpan];
            for (int inner = 0; inner < 2; inner++)
                for (int line = 0; line < Lines; line++)
                    for (int v = 0; v < width; v++)
                        for (int run = 0; run < _runs; run++)
                            for (int mv = -MaxMove; mv <= MaxMove; mv++)
                                _moveWeights[WeightIndex(inner == 1, line, v, run, mv)] =
                                    MoveWeight(tables, context, line, lowest + v, run, mv, inner == 1);
            if (context.JoinMove is int join)
            {
                _firstMoveFactor = new double[MoveSpan];
                for (int mv = -MaxMove; mv <= MaxMove; mv++)
                    _firstMoveFactor[mv + MaxMove] = WordJoinMoves.FirstMoveFactor(join, mv);
            }
            _ways = new double[n][];
            for (int t = 0; t < n; t++) _ways[t] = new double[states];

            int endV = outline.End - lowest;
            for (int line = 0; line < Lines; line++)
                for (int run = 0; run < _runs; run++)
                    _ways[n - 1][Index(endV, 3, line, run)] = 1;

            for (int t = n - 2; t >= 0; t--)
                for (int v = 0; v < width; v++)
                    for (int f = 0; f < Flags; f++)
                        for (int line = 0; line < Lines; line++)
                            for (int run = 0; run < _runs; run++)
                            {
                                double sum = 0;
                                foreach (var (_, _, _, w) in Moves(t, v, f, line, run))
                                    sum += w;
                                _ways[t][Index(v, f, line, run)] = sum;
                            }

            int startV = outline.Start - lowest;
            int f0 = StartFlags();
            bool apexBreached = outline.ApexThird is int a && startV == outline.Ambitus && ThirdOf(0, n) != a;
            Total = apexBreached ? 0 : _ways[0][Index(startV, f0, 0, 0)];
        }

        public int StartFlags()
        {
            int startV = _o.Start - Lowest;
            return (startV == 0 ? 1 : 0) | (startV == _o.Ambitus ? 2 : 0);
        }

        private int Index(int v, int f, int line, int run) => ((v * Flags + f) * Lines + line) * _runs + run;

        private int WeightIndex(bool inner, int line, int v, int run, int move)
            => ((((inner ? 1 : 0) * Lines + line) * (_o.Ambitus + 1) + v) * _runs + run) * MoveSpan + move + MaxMove;

        /// <summary>The moves from a state at position <paramref name="t"/>, each with the
        /// next state and its weight times the ways of finishing from there.</summary>
        public IEnumerable<(int Move, int NextFlags, int NextLine, double Weight)> Moves(
            int t, int v, int f, int line, int run)
        {
            int n = _o.NoteCount, r = _o.Ambitus;
            // inside the fixed ending the next note is given: the move into its first note is
            // weighed as any move, its own moves are taken whole
            int? given = t + 1 >= _endingFrom ? _ending[t + 1 - _endingFrom] - Lowest : null;
            bool takenWhole = t + 1 > _endingFrom;
            int from = given is int g0 && takenWhole ? g0 - v : -MaxMove;
            int to = given is int g1 && takenWhole ? g1 - v : MaxMove;
            for (int mv = from; mv <= to; mv++)
            {
                int vn = v + mv;
                if (given is int g && vn != g) continue;
                if (vn < 0 || vn > r) continue;
                if (_o.ApexThird is int a && (f & 2) == 0 && vn == r && ThirdOf(t + 1, n) != a) continue;
                int fn = f | (vn == 0 ? 1 : 0) | (vn == r ? 2 : 0);
                double w = takenWhole ? 1.0 : _moveWeights[WeightIndex(t + 1 < n - 1, line, v, run, mv)];
                if (t == 0 && !takenWhole && _firstMoveFactor is not null) w *= _firstMoveFactor[mv + MaxMove];
                if (w <= 0) continue;
                int nextLine = WordShapeTableAccumulator.PreviousMoveLineOf(mv);
                int nextRun = mv == 0 ? Math.Min(run + 1, _runs - 1) : 0;
                double ways = _ways[t + 1][Index(vn, fn, nextLine, nextRun)];
                if (ways <= 0) continue;
                yield return (mv, fn, nextLine, w * ways);
            }
        }

        public ImmutableArray<int> Sample(Random rng)
        {
            int n = _o.NoteCount;
            var path = new int[n];
            path[0] = _o.Start;
            int v = _o.Start - Lowest, f = StartFlags(), line = 0, run = 0;
            for (int t = 0; t < n - 1; t++)
            {
                var options = new List<(int Move, int NextFlags, int NextLine, double Weight)>(Moves(t, v, f, line, run));
                double total = 0;
                foreach (var o in options) total += o.Weight;
                double u = rng.NextDouble() * total, c = 0;
                var pick = options[^1];
                foreach (var o in options)
                {
                    c += o.Weight;
                    if (u < c) { pick = o; break; }
                }
                run = pick.Move == 0 ? Math.Min(run + 1, _runs - 1) : 0;
                v += pick.Move;
                f = pick.NextFlags;
                line = pick.NextLine;
                path[t + 1] = Lowest + v;
            }
            return [.. path];
        }
    }

    private sealed class FillPlan(DrawnWordOutline outline, List<Band> bands)
    {
        public ImmutableArray<int> Sample(Random rng)
        {
            if (bands.Count == 0) return [outline.Start];
            double total = 0;
            foreach (var b in bands) total += b.Total;
            double u = rng.NextDouble() * total, c = 0;
            var band = bands[^1];
            foreach (var b in bands)
            {
                c += b.Total;
                if (u < c) { band = b; break; }
            }
            return band.Sample(rng);
        }
    }
}
