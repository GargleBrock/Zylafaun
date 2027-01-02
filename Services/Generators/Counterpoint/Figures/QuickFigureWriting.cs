using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, twentieth amendment (2026-12-29): POINTS OF IMITATION ON A QUICK FIGURE, at his "shall I go on to the quick
// notes, so that those figures also come back as often as in Gesualdo? Yes, but give us parameters to control the frequency
// and character of those figures."
//
// Measured in Books V and VI: 12.5 in 100 of the sung time lies in a figure with quick notes that was heard in the 32 crotchets
// before; in the program's pieces 4.3. (Figures of crotchets and longer notes: 9.4 and 9.5.) The runs alone (QuaverRunWriting) cannot give the
// rest: his figures are longer than a run, they hold the longer notes before and after it, and the whole figure comes back in voice after
// voice, mostly in the middle of a phrase. In a finished piece such a figure fits almost nowhere.
//
// So a passage of a quick section is COMPOSED ANEW: the voices sing the figure one after another, and every other note of the
// passage is chosen with them, crotchet by crotchet, so that all sounds together. The music before and after stays as it was, and so do
// the notes of an imitation's entry inside the passage. A passage never holds a cadence, a suspension, or a note outside the mode.
//
// The counterpoint: on a crotchet's place every note agrees with every other; off it a note may be dissonant with a held one where it
// is reached and left by step. Refused: a dissonance between two notes struck together, fifths or octaves in one direction (from note to
// note, and from one crotchet's place to the next), a fourth over the lowest voice, a leap of a tritone, a sixth down or a seventh, a voice above the one
// over it (where the composed notes did not cross), a note beside another voice's altered form of it, a note outside the voice's range.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Writes points of imitation on a quick figure into a finished piece.</summary>
public static class QuickFigureWriting
{
    /// <summary>The voices with the points written, and every statement: its voice, the place of its first note and of its last,
    /// its rhythm and moves, and which point it belongs to. <paramref name="soundingCrotchets"/>: the length of the piece as it will sound.
    /// <paramref name="before"/>: the statements of figures written into these voices already, which stay.
    /// <paramref name="then"/>: the stretches taken for the points that find no place in the first ones (ruling C204, thirty-seventh amendment).</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, List<WrittenRun> Statements) Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, QuickFigureShares shares, long seed, IReadOnlyList<QuickStretch> stretches,
        double soundingCrotchets, IReadOnlyList<WrittenRun>? before = null, IReadOnlyList<QuickStretch>? then = null)
    {
        var statements = new List<WrittenRun>();
        var grounds = new[] { stretches, then ?? Array.Empty<QuickStretch>() }.Select(QuaverRunWriting.Joined).Where(g => g.Count > 0).ToList();
        if (!shares.Any || modePitchClasses.Count == 0 || grounds.Count == 0 || voices.Count(v => v.Count > 0) < 2) return (voices.ToList(), statements);
        var writer = new Writer(voices, alsoSounding, modePitchClasses, shares, seed);
        foreach (var s in before ?? Array.Empty<WrittenRun>()) writer.Keep(s, 2 * grounds[0].FirstOrDefault(t => s.Start < t.End).Quaver);
        // The number of points: the whole ones, and one more at the share that is left.
        double wanted = shares.PointsPer100Crotchets * soundingCrotchets / 100;
        int points = (int)wanted + (writer.Draw() < wanted - (int)wanted ? 1 : 0);
        var figures = new List<QuickFigure>();
        int point = 0;
        foreach (var ground in grounds)
            for (int turn = 0; point < points && turn < 2 * points; turn++)
            {
                QuickFigure? again = figures.Count > 0 && writer.Draw() < shares.ReturnShare ? figures[^1] : null;
                if (writer.Point(ground, again) is not { } written) continue;
                figures.Add(written.Figure);
                int[] lengths = written.Figure.BeforeTheBeat;
                var shape = new RunShape("", lengths, written.Figure.Moves[..(lengths.Length - 1)]);
                int of = point++;
                statements.AddRange(written.Sung.Select(s => new WrittenRun(s.Voice, s.Start, s.End, shape, of) { LastNoteEnds = written.Figure.LastLength is not null }));
            }
        return (writer.Lines, statements);
    }

    private const double HeldOn = 0.7;
    private static readonly int[] LeadsIn = { 2, 1, 3, 0 };
    private const int PlacesTried = 40, FiguresTried = 6, PlansCompared = 30, StatesKept = 32, WaysTried = 800;

    /// <summary>What one voice sings in one crotchet, by its four semiquavers: the pitches (0: it rests), which of them are struck there, which of those may
    /// be dissonant (reached and left by step, off the crotchet's place), and whether the notes are the composed ones.</summary>
    private readonly record struct Cell(int P0, int P1, int P2, int P3, int Struck, int Passing, bool Composed)
    {
        public int this[int k] => k switch { 0 => P0, 1 => P1, 2 => P2, _ => P3 };
        public bool StruckAt(int k) => (Struck >> k & 1) != 0;
        public bool PassingAt(int k) => (Passing >> k & 1) != 0;
        public static Cell Held(int pitch, bool struck) => new(pitch, pitch, pitch, pitch, struck && pitch > 0 ? 1 : 0, 0, false);
    }

    private sealed class State
    {
        public State? Before; public Cell[] Cells = null!; public double Score;
        public int[] Moves = null!, Held = null!;   // each voice's last move, and the crotchets its note has lasted
    }

    /// <summary>A statement of the plan of a point: its voice, the crotchet it begins in, its first note, the statement it is sung together with (-1: none), the crotchets of rest before it.</summary>
    private readonly record struct Planned(int Voice, int At, int Pitch, int Together, int Rest);

    internal sealed record WrittenPoint(QuickFigure Figure, List<(int Voice, long Start, long End)> Sung);

    private sealed class Writer
    {
        public List<IReadOnlyList<VoiceEvent>> Lines { get; private set; }
        private readonly IReadOnlyList<IReadOnlyList<VoiceEvent>> _composed, _also;
        private readonly QuickFigureShares _shares;
        private readonly HashSet<int> _mode;
        private readonly HashSet<int>[] _scales;
        private readonly (int Low, int High)[] _ranges;
        private readonly List<(int Voice, long Start, long End)> _stated = new();   // the statements written, their last notes with them
        private readonly HashSet<(int Voice, long At)> _ends = new();   // where the last note of a statement ends and is not held on
        private readonly int _flat, _voices;
        private readonly int[] _rank, _order;   // the voices from the highest: each one's place, and the voice at each place
        private readonly bool[] _inside;   // the voices past the first crotchet of a statement
        private readonly bool[] _ended;    // those whose last note of a statement has just ended, and is not held on
        private ulong _state;
        private (int Pitch, int Away)[] _goals = Array.Empty<(int, int)>();   // of the crotchet in hand
        private int _leaves;   // the ways tried to go on from one beginning of a passage

        public Writer(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> also, IReadOnlyCollection<int> mode, QuickFigureShares shares, long seed)
        {
            Lines = voices.ToList(); _composed = voices; _also = also; _shares = shares; _voices = voices.Count; _inside = new bool[voices.Count]; _ended = new bool[voices.Count];
            _mode = mode.Select(Mod12).ToHashSet();
            // A scale that holds a degree in both its forms (B flat and B) is two scales here: a point keeps to one form.
            _flat = _mode.Where(p => _mode.Contains(Mod12(p + 1)) && _mode.Contains(Mod12(p - 1)) && _mode.Contains(Mod12(p + 2))).DefaultIfEmpty(-1).First();
            _scales = _flat < 0 ? new[] { _mode } : new[] { _mode.Where(p => p != _flat + 1).ToHashSet(), _mode.Where(p => p != _flat).ToHashSet() };
            _rank = Enumerable.Range(0, _voices).Select(v => voices.Count(o => Middle(o) > Middle(voices[v]) || Middle(o) == Middle(voices[v]) && Place(voices, o) < v)).ToArray();
            _order = Enumerable.Range(0, _voices).OrderBy(v => _rank[v]).ToArray();
            static double Middle(IReadOnlyList<VoiceEvent> line) => line.Count == 0 ? 0 : line.Average(e => e.Pitch);
            static int Place(IReadOnlyList<IReadOnlyList<VoiceEvent>> of, IReadOnlyList<VoiceEvent> line) { for (int i = 0; i < of.Count; i++) if (ReferenceEquals(of[i], line)) return i; return -1; }
            _ranges = voices.Select(v => v.Count == 0 ? (0, 0) : (v.Min(e => e.Pitch), v.Max(e => e.Pitch))).ToArray();
            _state = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + 0x20420UL);
            // The notes of the piece count too: two pieces of one seed, in two modes, have figures of their own.
            foreach (var line in voices) foreach (var e in line) _state = unchecked((_state ^ (ulong)(e.StartChronons + e.Pitch)) * 0x100000001B3UL);
        }

        /// <summary>A statement written before stays as it is, with the first crotchet of the note it leads to.</summary>
        public void Keep(WrittenRun statement, long crotchet)
        {
            _stated.Add((statement.Voice, statement.Start, statement.End + crotchet));
            if (statement.LastNoteEnds) _ends.Add((statement.Voice, statement.End));
        }

        public double Draw()
        {
            _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
            ulong x = _state;
            x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL); x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL); x ^= x >> 31;
            return (x >> 11) / (double)(1UL << 53);
        }

        private int Drawn(IReadOnlyList<double> weights)
        {
            double at = Draw() * weights.Sum(w => Math.Max(0, w));
            for (int i = 0; i < weights.Count; i++) if (weights[i] > 0 && (at -= weights[i]) < 0) return i;
            return Math.Max(0, weights.Count - 1);
        }

        /// <summary>One point of imitation, written into one of the stretches; null where no place was found.
        /// <paramref name="again"/>: the figure it is to have (null: a new one).</summary>
        public WrittenPoint? Point(IReadOnlyList<QuickStretch> stretches, QuickFigure? again)
        {
            (int Statements, State End, QuickStretch Stretch, long From, int Crotchets, List<Planned> Plan, QuickFigure Figure)? best = null;
            var grounds = stretches.Select(GroundOf).ToList();
            int statements = 2 + Drawn(_shares.StatementCountWeights);
            double along = Draw();   // how many of the statements a second voice is to sing along with, drawn once for the point
            QuickFigure? before = null;
            for (int drawn = 0; drawn < FiguresTried && best is null; drawn++)
            {
                // Where a figure finds no place, others of its kind are tried before one of another kind.
                var figure = drawn == 0 && again is not null ? again : QuickFigures.Draw(_shares, Draw, drawn < FiguresTried - 1 ? before : null);
                before = figure;
                if (figure is null) return null;
                // Every place where a voice can sing the figure beside the notes that stay, for each form of the scale.
                var places = grounds.SelectMany(g => _scales.Select(scale => (Ground: g, Scale: scale, Starts: StartsOf(g, figure, scale)))).Where(p => p.Starts.Select(s => s.Voice).Distinct().Count() > 1)
                    .Select(p => (p.Ground, p.Scale, p.Starts, ByCrotchet: p.Starts.ToLookup(s => s.At))).ToList();
                if (places.Count == 0) continue;
                for (int tried = 0; tried < PlacesTried; tried++)
                {
                    var (ground, scale, starts, byCrotchet) = places[Drawn(places.Select(p => (double)p.Starts.Count).ToArray())];
                    List<Planned>? plan = null;
                    for (int k = 0; k < PlansCompared && (plan is null || plan.Count < statements); k++)
                        if (Plan(ground, starts, byCrotchet, statements) is { } one && (plan is null || one.Count > plan.Count)) plan = one;
                    if (plan is null) continue;
                    int sung = plan.Count;
                    if (best is { } b && b.Statements >= sung) continue;
                    int wanted = (int)(_shares.TogetherShare * sung + along);
                    if (WithCompanions(plan, wanted, ground, byCrotchet) < Math.Min(1, wanted) && tried < PlacesTried * 3 / 4) continue;
                    WithRests(plan, ground, figure);
                    long crotchet = 2 * ground.Stretch.Quaver;
                    while (sung >= 2 && (best is null || best.Value.Statements < sung))
                    {
                        // The passage: from up to three crotchets before the first note of the plan to its last note, or a crotchet or two more
                        // where the composed notes cannot be cut there.
                        int first = plan.Min(p => p.At - p.Rest), last = plan.Max(p => p.At) + figure.Crotchets;
                        Composed? passage = null; int from = 0, crotchets = 0;
                        for (int more = 0; more < 3 * LeadsIn.Length && passage is null; more++)
                        {
                            from = first - LeadsIn[more / 3]; crotchets = last + more % 3 - from;
                            if (from >= 0 && from + crotchets <= ground.Closed.Length) passage = Passage(ground.Stretch, ground.Stretch.Start + from * crotchet, crotchets);
                        }
                        if (passage is null) break;
                        var here = plan.Select(p => p with { At = p.At - from }).ToList();
                        if (Compose(figure, here, passage, scale, out int stuck) is { } end)
                        {
                            best = (sung, end, ground.Stretch, ground.Stretch.Start + from * crotchet, crotchets, here, figure);
                            break;
                        }
                        // Again with the statements that end before the crotchet where no way on was found.
                        int lastBegins = plan.Max(p => p.At);
                        plan = plan.Where(p => p.At < lastBegins && p.At - from + figure.Crotchets <= stuck).ToList();
                        sung = plan.Count(p => p.Together < 0);
                    }
                    if (best?.Statements >= statements) break;
                }
            }
            return best is { } chosen ? Written(chosen.End, chosen.Stretch, chosen.From, chosen.Crotchets, chosen.Plan, chosen.Figure) : null;
        }

        /// <summary>A stretch, crotchet by crotchet: where a note outside the mode sounds, where each voice has a note that stays, and the notes as they are.</summary>
        private sealed record Ground(QuickStretch Stretch, bool[] Closed, bool[][] Stays, Cell[][] Cells);

        private Ground GroundOf(QuickStretch stretch)
        {
            long crotchet = 2 * stretch.Quaver; int count = (int)((stretch.End - stretch.Start) / crotchet);
            var closed = new bool[count]; var stays = Lines.Select(l => Enumerable.Repeat(l.Count == 0, count).ToArray()).ToArray(); var cells = new Cell[count][];
            for (int c = 0; c < count; c++)
            {
                long at = stretch.Start + c * crotchet;
                cells[c] = new Cell[_voices];
                for (int v = 0; v < _voices; v++)
                {
                    cells[c][v] = Read(Lines[v], at, stretch.Quaver / 2);
                    for (int i = First(Lines[v], at); i < Lines[v].Count && Lines[v][i].StartChronons < at + crotchet; i++)
                    {
                        var e = Lines[v][i];
                        closed[c] |= !_mode.Contains(Mod12(e.Pitch));
                        if (!Stays(v, e)) continue;
                        stays[v][c] = true;
                        // No statement is planned over the note a suspension that stays is dissonant with: the passage keeps it.
                        foreach (int w in KeptWith(v, e, at)) stays[w][c] = true;
                    }
                }
            }
            return new Ground(stretch, closed, stays, cells);
        }

        /// <summary>A note that stays as it is: one of a cadence, of an imitation's entry, or of a statement written before.</summary>
        private bool Stays(int voice, VoiceEvent e)
            => CounterpointNoteRole.Read(e.Role) is { } role && (role.Cadence is not null || role.Entry is { Ordinal: >= 0, State: ImitationEntryState.Realized })
               || _stated.Any(s => s.Voice == voice && e.StartChronons < s.End && s.Start < e.StartChronons + e.LengthChronons);

        /// <summary>The voices whose notes at that time stay because of this note of a voice: where it is a suspension, or another dissonance
        /// with a treatment of its own, the notes it is dissonant with.</summary>
        private IEnumerable<int> KeptWith(int voice, VoiceEvent e, long at)
            => CounterpointNoteRole.Read(e.Role) is not { } role || role.Dissonance is DissonanceRole.None or DissonanceRole.PassingTone or DissonanceRole.NeighborTone
                ? Enumerable.Empty<int>()
                : Enumerable.Range(0, _voices).Where(w => w != voice && Sounding(Lines[w], at) is { } against && Mod12(Math.Abs(against.Pitch - e.Pitch)) is 1 or 2 or 5 or 6 or 10 or 11);

        /// <summary>A place where a voice can sing the figure: the crotchet it begins in, its first note, its notes crotchet by crotchet, and
        /// that note's place in the scale.</summary>
        private sealed record Start(int Voice, int At, int Pitch, Cell[] Cells, int Degree);

        private List<Start> StartsOf(Ground ground, QuickFigure figure, HashSet<int> scale)
        {
            var starts = new List<Start>(); int length = figure.Crotchets, count = ground.Closed.Length;
            for (int v = 0; v < _voices; v++)
                foreach (int pitch in Enumerable.Range(_ranges[v].Low, _ranges[v].High - _ranges[v].Low + 1).Where(p => scale.Contains(Mod12(p)) && InRange(figure, p, v, scale)))
                {
                    var cells = Enumerable.Range(0, length).Select(c => OfTheFigure(figure, pitch, c, 0, scale)!.Value).ToArray();
                    int degree = DegreesBetween(0, pitch, scale);
                    for (int at = 1; at + length <= count; at++)
                    {
                        bool free = true;
                        for (int c = at; c < at + length && free; c++)
                        {
                            free = !ground.Closed[c] && !ground.Stays[v][c];
                            for (int w = 0; w < _voices && free; w++)
                                if (w != v && ground.Stays[w][c])
                                    free = Agree(cells[c - at], c > at ? cells[c - at - 1] : default, ground.Cells[c][w], ground.Stays[w][c - 1] ? ground.Cells[c - 1][w] : default, v, w, ground.Cells[c]);
                        }
                        if (free) starts.Add(new Start(v, at, pitch, cells, degree));
                    }
                }
            return starts;
        }

        /// <summary>Whether two statements, each begun at its own crotchet, go together.</summary>
        private bool Together(Start one, Start two, Ground ground)
        {
            for (int c = Math.Max(one.At, two.At); c < Math.Min(one.At + one.Cells.Length, two.At + two.Cells.Length); c++)
                if (!Agree(one.Cells[c - one.At], c > one.At ? one.Cells[c - one.At - 1] : default, two.Cells[c - two.At], c > two.At ? two.Cells[c - two.At - 1] : default, one.Voice, two.Voice, ground.Cells[c])) return false;
            return true;
        }

        private static bool Overlap(Planned one, Start two) => one.Voice == two.Voice && one.At < two.At + two.Cells.Length && two.At < one.At + two.Cells.Length;

        /// <summary>The statements of a point, each in another voice than the one before it and those voices first that have sung the figure least;
        /// the distances in time and in pitch by their weights. As many as asked for or as go together, two or more; else null.</summary>
        private List<Planned>? Plan(Ground ground, List<Start> starts, ILookup<int, Start> byCrotchet, int statements)
        {
            var sung = new List<Start> { starts[(int)(Draw() * starts.Count)] };
            while (sung.Count < statements)
            {
                var last = sung[^1]; Start? next = null;
                // The distances in the order drawn, until one finds a voice.
                foreach (int delay in Enumerable.Range(1, _shares.DelayWeights.Count).Where(d => _shares.DelayWeights[d - 1] > 0).OrderBy(d => -Math.Log(1 - Draw()) / _shares.DelayWeights[d - 1]))
                {
                    int at = last.At + delay;
                    if (at >= ground.Closed.Length || Enumerable.Range(last.At, delay).Any(c => ground.Closed[c])) continue;
                    double most = double.NegativeInfinity;
                    foreach (var s in byCrotchet[at])
                    {
                        if (s.Voice == last.Voice || sung.Any(o => o.Voice == s.Voice && s.At < o.At + o.Cells.Length)) continue;
                        double weight = IntervalScore(last, s);
                        if (double.IsNegativeInfinity(weight)) continue;
                        weight += Noise() - 1.5 * sung.Count(o => o.Voice == s.Voice);
                        if (weight <= most || sung.Any(o => s.At < o.At + o.Cells.Length && !Together(o, s, ground))) continue;
                        (most, next) = (weight, s);
                    }
                    if (next is not null) break;
                }
                if (next is null) break;
                sung.Add(next);
            }
            return sung.Count < 2 ? null : sung.Select(s => new Planned(s.Voice, s.At, s.Pitch, -1, 0)).ToList();
        }

        /// <summary>A second voice beside so many of the statements, a third, a sixth or a tenth away; how many found one.</summary>
        private int WithCompanions(List<Planned> plan, int wanted, Ground ground, ILookup<int, Start> byCrotchet)
        {
            if (wanted == 0) return 0;
            Start Of(Planned p) => byCrotchet[p.At].First(s => s.Voice == p.Voice && s.Pitch == p.Pitch);
            int alone = plan.Count;
            foreach (int i in Enumerable.Range(0, alone).OrderBy(_ => Draw()).ToList())
            {
                if (plan.Count - alone >= wanted) break;
                var able = byCrotchet[plan[i].At].Where(s => Math.Abs(s.Pitch - plan[i].Pitch) is 3 or 4 or 8 or 9 or 15 or 16 && !plan.Any(p => Overlap(p, s)) && plan.All(p => Together(Of(p), s, ground))).ToList();
                if (able.Count == 0) continue;
                var with = able[(int)(Draw() * able.Count)];
                plan.Add(new Planned(with.Voice, with.At, with.Pitch, i, 0));
            }
            return plan.Count - alone;
        }

        /// <summary>At its share, a rest before a statement, a crotchet or two.</summary>
        private void WithRests(List<Planned> plan, Ground ground, QuickFigure figure)
        {
            for (int i = 0; i < plan.Count; i++)
            {
                if (Draw() >= _shares.AfterRestShare) continue;
                var (voice, at) = (plan[i].Voice, plan[i].At); int most = 0;
                while (most < 2 && at - most > 2 && !ground.Stays[voice][at - most - 1] && !ground.Closed[at - most - 1] && !plan.Any(p => p.Voice == voice && p.At < at && at - most - 1 < p.At + figure.Crotchets)) most++;
                if (most > 0) plan[i] = plan[i] with { Rest = 1 + (int)(Draw() * most) };
            }
        }

        private double Noise() => -Math.Log(-Math.Log(Math.Clamp(Draw(), 1e-12, 1 - 1e-12)));

        /// <summary>The weight of the distance in pitch between a statement and the one after it.</summary>
        private double IntervalScore(Start one, Start two)
        {
            int steps = Math.Abs(two.Degree - one.Degree) % 7;
            string kind = QuickFigures.Intervals[steps switch { 0 => 0, 3 or 4 => 1, 2 or 5 => 2, _ => 3 }];
            // Two degrees of the seven stand for each kind but the first.
            return _shares.IntervalWeights.TryGetValue(kind, out double w) && w > 0 ? Math.Log(steps == 0 ? w : w / 2) : double.NegativeInfinity;
        }

        /// <summary>A passage as it was composed: for every crotchet from the one before the passage to the one after it, each voice's
        /// notes; which of them must stay; and where the last note of a statement has just ended and is not held on.</summary>
        private sealed record Composed(Cell[][] Cells, bool[][] Stays, Cell[][] Also, int Crotchets, int[] ReachedBy, bool[][] Ended);

        // How a voice goes from the passage into the composed note after it: any way that is sung, by step (into a passing note), or by holding its note (into a suspension).
        private const int AnyWay = 0, ByStep = 1, Held = 2;

        private Composed? Passage(QuickStretch stretch, long from, int crotchets)
        {
            long crotchet = 2 * stretch.Quaver;
            var cells = new Cell[crotchets + 2][]; var stays = new bool[crotchets + 2][]; var also = new Cell[crotchets + 2][]; var ended = new bool[crotchets + 2][]; var reached = new int[_voices];
            long to = from + crotchets * crotchet;
            for (int c = 0; c < crotchets + 2; c++)
            {
                long at = from + (c - 1) * crotchet;
                cells[c] = new Cell[_voices]; stays[c] = new bool[_voices];
                for (int v = 0; v < _voices; v++)
                {
                    for (int i = Math.Max(0, First(Lines[v], at)); i < Lines[v].Count && Lines[v][i].StartChronons < at + crotchet; i++)
                    {
                        var e = Lines[v][i];
                        if (!_mode.Contains(Mod12(e.Pitch)) && c is > 0 && c <= crotchets) return null;
                        if (CounterpointNoteRole.Read(e.Role) is not { } role) { stays[c][v] |= Stays(v, e); continue; }
                        bool stated = Stays(v, e);
                        // A dissonance with its own treatment goes whole, with the notes it was made with, or stands outside.
                        if (role.Dissonance is not (DissonanceRole.None or DissonanceRole.PassingTone or DissonanceRole.NeighborTone) && c > 0 && c <= crotchets
                            && !stated && (e.StartChronons < from || e.StartChronons + e.LengthChronons > to && !Suspended(role.Dissonance))) return null;
                        // The crotchet after the passage may begin with a note that must be reached as it was composed.
                        if (c == crotchets + 1 && role.Dissonance != DissonanceRole.None && e.StartChronons <= at)
                        {
                            if (e.StartChronons == at && role.Dissonance is DissonanceRole.PassingTone or DissonanceRole.NeighborTone) reached[v] = ByStep;
                            else if (e.StartChronons < at && Suspended(role.Dissonance)) reached[v] = Held;
                            else return null;
                        }
                        stays[c][v] |= stated;
                        // A suspension that stays, and the note it is dissonant with, stay together.
                        if (stated) foreach (int w in KeptWith(v, e, at)) stays[c][w] = true;
                    }
                    cells[c][v] = Read(Lines[v], at, stretch.Quaver / 2);
                }
                also[c] = _also.Select(l => Read(l, at, stretch.Quaver / 2)).ToArray();
                ended[c] = Enumerable.Range(0, _voices).Select(v => _ends.Contains((v, at))).ToArray();
            }
            // No note that stays is cut by the passage's edges, and none that is cut there is left shorter than a crotchet.
            for (int v = 0; v < _voices; v++)
                foreach (long edge in new[] { from, from + crotchets * crotchet })
                    if (Sounding(Lines[v], edge) is { } e && e.StartChronons < edge && (edge == from ? edge - e.StartChronons : e.StartChronons + e.LengthChronons - edge) < crotchet) return null;
            return new Composed(cells, stays, also, crotchets, reached, ended);
        }

        private static bool Suspended(DissonanceRole role) => role is DissonanceRole.Suspension76 or DissonanceRole.Suspension43 or DissonanceRole.Suspension23 or DissonanceRole.Suspension98;

        private static Cell Read(IReadOnlyList<VoiceEvent> line, long at, long semiquaver)
        {
            int[] p = new int[4]; int struck = 0, passing = 0;
            for (int k = 0; k < 4; k++)
            {
                int i = IndexAt(line, at + k * semiquaver);
                if (i < 0) continue;
                var e = line[i]; p[k] = e.Pitch;
                if (e.StartChronons != at + k * semiquaver) continue;
                struck |= 1 << k;
                if (k > 0 && i > 0 && i + 1 < line.Count && Math.Abs(e.Pitch - line[i - 1].Pitch) is 1 or 2 && Math.Abs(line[i + 1].Pitch - e.Pitch) is 1 or 2) passing |= 1 << k;
            }
            return new Cell(p[0], p[1], p[2], p[3], struck, passing, true);
        }

        /// <summary>The passage composed, crotchet by crotchet, a number of best beginnings kept at each; its last crotchet, or null.</summary>
        private State? Compose(QuickFigure figure, List<Planned> plan, Composed passage, HashSet<int> scale, out int stuck)
        {
            stuck = 0;
                var pitches = Enumerable.Range(0, _voices).Select(v => Enumerable.Range(_ranges[v].Low, _ranges[v].High - _ranges[v].Low + 1).Where(p => scale.Contains(Mod12(p))).ToArray()).ToArray();
                // A composed note in the other form of the degree stands beside the passage or stays in it: this form is not for it.
                if (_flat >= 0 && passage.Cells.Where((_, c) => c == 0 || c == passage.Crotchets + 1).Concat(passage.Cells.Select((row, c) => row.Where((_, v) => passage.Stays[c][v]).ToArray()))
                    .SelectMany(r => r).Any(c => Enumerable.Range(0, 4).Any(k => c[k] > 0 && !scale.Contains(Mod12(c[k]))))) return null;
                var kept = new List<State> { new()
                {
                    Cells = passage.Cells[0], Moves = new int[_voices],
                    Held = passage.Cells[0].Select(c => c.P3 > 0 ? 1 : 0).ToArray(),
                } };
                // The note each voice must reach next, a statement's first or a composed one that stays, and how many crotchets away it is.
                var goals = new (int Pitch, int Away)[passage.Crotchets + 1][];
                for (int c = passage.Crotchets; c >= 0; c--)
                {
                    goals[c] = new (int, int)[_voices];
                    for (int v = 0; v < _voices && c < passage.Crotchets; v++)
                    {
                        int begun = plan.FindIndex(p => p.Voice == v && p.At - p.Rest == c + 1);
                        bool stays = c + 1 == passage.Crotchets || passage.Stays[c + 2][v] || passage.Cells[c + 2][v].P0 == 0;
                        goals[c][v] = begun >= 0 ? (plan[begun].Rest > 0 ? 0 : plan[begun].Pitch, 1) : stays ? (passage.Cells[c + 2][v].P0, 1) : (goals[c + 1][v].Pitch, goals[c + 1][v].Away + 1);
                    }
                }
                for (int c = 0; c <= passage.Crotchets && kept.Count > 0; c++)
                {
                    _goals = goals[c];
                    var next = new PriorityQueue<State, double>();
                    foreach (var state in kept) { _leaves = 0; Extend(state, c, figure, plan, passage, pitches, scale, next); }
                    kept.Clear();
                    while (next.TryDequeue(out var state, out _)) kept.Add(state);   // the best last
                    kept.Reverse();
                    stuck = c;
                }
                return kept.Count > 0 ? kept[0] : null;
        }

        private void Extend(State state, int c, QuickFigure figure, List<Planned> plan, Composed passage, int[][] pitches, HashSet<int> scale, PriorityQueue<State, double> next)
        {
            bool after = c == passage.Crotchets;   // the composed crotchet after the passage
                var cells = new Cell[_voices]; var free = new List<int>();
                bool possible = true; int there = 0;
                Array.Clear(_inside);
                for (int v = 0; v < _voices && possible; v++)
                {
                    var composed = passage.Cells[c + 1][v];
                    int held = state.Cells[v].P3;
                    _ended[v] = passage.Ended[c + 1][v] || figure.LastLength is not null && plan.Any(p => p.Voice == v && c == p.At + figure.Crotchets);
                    int stated = plan.FindIndex(p => p.Voice == v && c >= p.At && c < p.At + figure.Crotchets);
                    // A statement is sung whole or not at all: never half of it with a composed note that stays in the place of the rest.
                    if (stated >= 0 && !after && passage.Stays[c + 1][v]) { possible = false; break; }
                    if (after || passage.Stays[c + 1][v])
                    {
                        if (after && (passage.ReachedBy[v] == ByStep && Math.Abs(composed.P0 - held) is not (1 or 2) || passage.ReachedBy[v] == Held && (composed.P0 != held || _ended[v]))) { possible = false; break; }
                        // The composed notes: struck here where the note before them is another one now.
                        if (composed.P0 > 0 && !composed.StruckAt(0) && (held != composed.P0 || _ended[v])) composed = composed with { Struck = composed.Struck | 1 };
                        cells[v] = composed;
                    }
                    else if (stated >= 0)
                    {
                        if (OfTheFigure(figure, plan[stated].Pitch, c - plan[stated].At, plan[stated].Rest > 0 || _ended[v] ? 0 : held, scale) is not { } sung) { possible = false; break; }
                        cells[v] = sung;
                        _inside[v] = c > plan[stated].At;
                    }
                    else if (composed.P0 == 0 || plan.Any(p => p.Voice == v && c < p.At && c >= p.At - p.Rest))
                        cells[v] = default;
                    else { free.Add(v); continue; }
                    possible = Agrees(cells, state, v, there, passage, c);
                    there |= 1 << v;
                }
                if (possible) Fill(cells, free, 0, there, state, c, passage, pitches, next);
        }

        /// <summary>The voices that sing no statement here, one after another, each on the notes that agree with those already there.</summary>
        private void Fill(Cell[] cells, List<int> free, int at, int there, State state, int c, Composed passage, int[][] pitches, PriorityQueue<State, double> next)
        {
            if (_leaves >= WaysTried) return;
            if (at == free.Count)
            {
                _leaves++;
                if (Judged(cells, state, passage, c) is not { } sound) return;
                double line = 0;
                for (int v = 0; v < _voices; v++)
                {
                    int left = state.Cells[v].P3, now = cells[v].P0;
                    if (cells[v].Composed && state.Cells[v].Composed) continue;
                    if (left > 0 && now > 0 && cells[v].StruckAt(0))
                    {
                        if (!Sung(left, now)) return;
                        if (!_inside[v]) line += MoveScore(now - left, state.Moves[v]);
                    }
                    // The voices that sing no statement hold their notes for a minim or longer, as his harmony does under his figures.
                    if (!cells[v].Composed && cells[v].P3 > 0 && _goals[v].Pitch > 0)
                    {
                        int far = Math.Abs(_goals[v].Pitch - cells[v].P3);
                        if (_goals[v].Away == 1 ? !Sung(cells[v].P3, _goals[v].Pitch) : far > 12 * (_goals[v].Away - 1)) return;
                        line -= 0.1 * Math.Max(0, far - 4) / _goals[v].Away;
                    }
                    if (cells[v].P3 > 0 && cells[v].Struck == 0) line += state.Held[v] < 4 ? HeldOn : -0.5;
                }
                double score = state.Score + sound + line + 0.25 * Draw();
                if (next.Count >= StatesKept && next.TryPeek(out _, out double least) && score <= least) return;
                var moves = new int[_voices]; var held = new int[_voices];
                for (int v = 0; v < _voices; v++)
                {
                    int left = state.Cells[v].P3, now = cells[v].P0;
                    moves[v] = cells[v].P3 == 0 ? 0 : cells[v].P3 != now ? cells[v].P3 - now : left > 0 && cells[v].StruckAt(0) ? now - left : state.Moves[v];
                    held[v] = cells[v].P3 == 0 ? 0 : cells[v].Struck == 0 ? state.Held[v] + 1 : 1;
                }
                next.Enqueue(new State { Before = state, Cells = cells.ToArray(), Moves = moves, Held = held, Score = score }, score);
                if (next.Count > StatesKept) next.Dequeue();
                return;
            }
            int voice = free[at], held0 = state.Cells[voice].P3, composedHere = passage.Cells[c + 1][voice].P0;
            foreach (int pitch in pitches[voice].Where(p => held0 == 0 ? Math.Abs(p - (composedHere > 0 ? composedHere : (_ranges[voice].Low + _ranges[voice].High) / 2)) <= 7 : Sung(held0, p))
                .OrderBy(p => Math.Abs(p - (held0 > 0 ? held0 : composedHere)) - (p == composedHere ? 3 : 0)))
            {
                if (_goals[voice] is { Pitch: > 0, Away: 1 } goal && !Sung(pitch, goal.Pitch)) continue;
                cells[voice] = Cell.Held(pitch, pitch != held0 || passage.Stays[c][voice] || _ended[voice]);   // a note that stays is not made longer
                if (!Agrees(cells, state, voice, there, passage, c)) continue;
                Fill(cells, free, at + 1, there | 1 << voice, state, c, passage, pitches, next);
            }
            cells[voice] = default;
        }

        /// <summary>Whether a voice agrees with the others named: dissonances, movement in fifths and octaves, crossings, altered forms.</summary>
        private bool Agrees(Cell[] cells, State state, int v, int with, Composed passage, int c)
        {
            for (int w = 0; w < _voices; w++) if ((with >> w & 1) != 0 && !Agree(cells[v], state.Cells[v], cells[w], state.Cells[w], v, w, passage.Cells[c + 1])) return false;
            for (int a = 0; a < _also.Count; a++) if (!Agree(cells[v], state.Cells[v], passage.Also[c + 1][a], passage.Also[c][a], -1, -1, passage.Cells[c + 1])) return false;
            return true;
        }

        private bool Agree(in Cell one, in Cell oneBefore, in Cell two, in Cell twoBefore, int v, int w, Cell[] composed)
        {
            bool asComposed = one.Composed && two.Composed;
            for (int k = 0; k < 4; k++)
            {
                int a = one[k], b = two[k];
                if (a == 0 || b == 0) continue;
                bool sa = one.StruckAt(k), sb = two.StruckAt(k);
                if (k > 0 && !sa && !sb) continue;
                if (!asComposed)
                {
                    if (Mod12(Math.Abs(a - b)) is 1 or 2 or 6 or 10 or 11 && !(sa && !sb && one.PassingAt(k)) && !(sb && !sa && two.PassingAt(k))) return false;
                    if (v >= 0 && Math.Sign(_rank[w] - _rank[v]) * (a - b) < 0)
                    {
                        // The voices cross: only where the composed notes did.
                        int x = composed[v][k], y = composed[w][k];
                        if (x == 0 || y == 0 || Math.Sign(_rank[w] - _rank[v]) * (x - y) >= 0) return false;
                    }
                    // A fourth over the lowest voice, which no other can go under (Judged refuses it over any note that is the lowest).
                    if (v >= 0 && (_rank[v] == _voices - 1 && Mod12(b - a) == 5 || _rank[w] == _voices - 1 && Mod12(a - b) == 5)
                        && !(sa && !sb && one.PassingAt(k)) && !(sb && !sa && two.PassingAt(k))) return false;
                    if (TwoForms(a, b)) return false;
                }
                int fa = k == 0 ? oneBefore.P3 : one[k - 1], fb = k == 0 ? twoBefore.P3 : two[k - 1];
                if (asComposed && oneBefore.Composed && twoBefore.Composed) continue;
                if (fa > 0 && fb > 0 && Parallel(fa, fb, a, b)) return false;
                if (k == 0 && oneBefore.P0 > 0 && twoBefore.P0 > 0 && Parallel(oneBefore.P0, twoBefore.P0, a, b)) return false;
            }
            if (!asComposed && _flat >= 0)
                for (int k = 0; k < 4; k++)
                    if (one[k] > 0 && twoBefore[k] > 0 && TwoForms(one[k], twoBefore[k]) || two[k] > 0 && oneBefore[k] > 0 && TwoForms(two[k], oneBefore[k])) return false;
            return true;
        }

        /// <summary>The sound of all voices in one crotchet: null where a fourth stands over the lowest, or else how full and how clear it is.</summary>
        private double? Judged(Cell[] cells, State state, Composed passage, int c)
        {
            double score = 0; bool asComposed = cells.All(x => x.Composed);
            for (int k = 0; k < 4 && !asComposed; k++)
            {
                if (k > 0 && !cells.Any(x => x.StruckAt(k))) continue;
                int lowest = int.MaxValue, at = -1;
                for (int v = 0; v < cells.Length; v++) if (cells[v][k] > 0 && cells[v][k] < lowest) { lowest = cells[v][k]; at = v; }
                foreach (var also in passage.Also[c + 1]) if (also[k] > 0 && also[k] < lowest) { lowest = also[k]; at = -1; }
                if (lowest == int.MaxValue) continue;
                int tones = 0, sounding = 0;
                for (int v = 0; v < cells.Length; v++)
                {
                    int p = cells[v][k]; if (p == 0) continue;
                    tones |= 1 << Mod12(p); sounding++;
                    if (v == at || Mod12(p - lowest) != 5) continue;
                    bool upper = cells[v].StruckAt(k) && cells[v].PassingAt(k) && (at < 0 || !cells[at].StruckAt(k));
                    bool lower = at >= 0 && cells[at].StruckAt(k) && cells[at].PassingAt(k) && !cells[v].StruckAt(k);
                    if (!upper && !lower) return null;
                }
                if (k > 0) continue;
                if (sounding >= 3) score += CompleteTriad(tones) ? 0.8 : ThirdMissing(tones) ? -1.2 : 0;
                else if (sounding == 2 && ThirdMissing(tones)) score -= 0.4;
                for (int v = 0; v < cells.Length; v++) for (int w = v + 1; w < cells.Length; w++) if (cells[v].P0 > 0 && cells[v].P0 == cells[w].P0) score -= 0.5;
                for (int v = 0; v + 1 < cells.Length; v++)
                    if (cells[_order[v]].P0 is > 0 and var upper && cells[_order[v + 1]].P0 is > 0 and var under && upper - under > (v + 2 == cells.Length ? 19 : 12)) score -= 0.4;
                // The composed notes where they serve as well: the harmony of the piece goes on under the figure.
                for (int v = 0; v < cells.Length; v++) if (!cells[v].Composed && cells[v].P0 > 0 && cells[v].P0 == passage.Cells[c + 1][v].P0) score += 0.12;
            }
            return score;
        }

        private static int DegreesBetween(int from, int to, HashSet<int> scale)
        {
            int count = 0, way = Math.Sign(to - from);
            for (int p = from; p != to;) { p += way; if (scale.Contains(Mod12(p))) count += way; }
            return count;
        }

        private static int Moved(int pitch, int degrees, HashSet<int> scale)
        {
            for (int way = Math.Sign(degrees), n = Math.Abs(degrees); n > 0; n--) do pitch += way; while (!scale.Contains(Mod12(pitch)));
            return pitch;
        }

        private bool InRange(QuickFigure figure, int first, int voice, HashSet<int> scale)
        {
            int pitch = first, from = first, way = 0;
            foreach (int move in figure.Moves)
            {
                int next = Moved(pitch, move, scale);
                if (next < _ranges[voice].Low || next > _ranges[voice].High || !Sung(pitch, next)) return false;
                // No tritone between the ends of a movement in one direction.
                if (Math.Sign(next - pitch) != way) { from = pitch; way = Math.Sign(next - pitch); }
                if (Math.Abs(next - from) == 6) return false;
                pitch = next;
            }
            return true;
        }

        /// <summary>One crotchet of a statement: the figure's notes there, and before its first note the note the voice held (0: it rests).</summary>
        private static Cell? OfTheFigure(QuickFigure figure, int first, int crotchet, int held, HashSet<int> scale)
        {
            int[] p = { held, held, held, held }; int struck = 0, passing = 0;
            if (crotchet > 0 || figure.Offset == 0) Array.Clear(p);
            int at = figure.Offset, pitch = first, before = crotchet == 0 ? held : 0;
            for (int i = 0; i < figure.NoteCount; i++)
            {
                int next = i < figure.Moves.Length ? Moved(pitch, figure.Moves[i], scale) : pitch, length = i < figure.Lengths.Length ? figure.Lengths[i] : 4;
                int start = at - 4 * crotchet;
                if (start is >= 0 and < 4)
                {
                    if (i == 0 && held > 0 && figure.Offset > 0 && !Sung(held, pitch)) return null;
                    struck |= 1 << start;
                    if (start > 0 && i > 0 && i < figure.Moves.Length && Math.Abs(pitch - before) is 1 or 2 && Math.Abs(next - pitch) is 1 or 2) passing |= 1 << start;
                }
                for (int k = Math.Max(0, start); k < 4 && k < start + length; k++) p[k] = pitch;
                before = pitch; pitch = next; at += length;
            }
            return new Cell(p[0], p[1], p[2], p[3], struck, passing, false);
        }

        // How a voice moves from one note to the next: by step before all, and not twice by leap the same way.
        private static double MoveScore(int move, int before)
        {
            int size = Math.Abs(move);
            double score = size switch { 0 => -0.3, 1 or 2 => 0.15, 3 or 4 => -0.35, 5 => -0.6, 7 => -0.8, 12 => -1.2, _ => -2 };
            if (size > 2 && Math.Abs(before) > 2) score -= Math.Sign(move) == Math.Sign(before) ? 1 : 0.4;
            return score;
        }

        /// <summary>A move a voice may sing: up to a fifth, a minor sixth up, an octave.</summary>
        private static bool Sung(int from, int to) => Math.Abs(to - from) is 0 or 1 or 2 or 3 or 4 or 5 or 7 or 12 || to - from == 8;

        private bool TwoForms(int a, int b) => _flat >= 0 && (Mod12(a), Mod12(b)) is var p && (p == (_flat, _flat + 1) || p == (_flat + 1, _flat));

        /// <summary>The passage put into the lines.</summary>
        private WrittenPoint Written(State end, QuickStretch stretch, long from, int crotchets, List<Planned> plan, QuickFigure figure)
        {
            long crotchet = 2 * stretch.Quaver, semiquaver = stretch.Quaver / 2, to = from + crotchets * crotchet;
            var states = new List<State>();
            for (var s = end; s is not null; s = s.Before) states.Insert(0, s);
            var made = Lines.ToList();
            for (int v = 0; v < _voices; v++)
            {
                var line = Lines[v];
                if (line.Count == 0) continue;
                var written = new List<VoiceEvent>(line.Count + 16);
                foreach (var e in line)
                {
                    if (e.StartChronons >= from) break;
                    written.Add(e.StartChronons + e.LengthChronons <= from ? e : QuaverWriting.Placed(e, e.Pitch, e.StartChronons, from - e.StartChronons, e.Role));
                }
                for (int c = 0; c < crotchets; c++)
                {
                    var cell = states[c + 1].Cells[v];
                    for (int k = 0; k < 4; k++)
                    {
                        long at = from + c * crotchet + k * semiquaver;
                        if (cell[k] == 0) continue;
                        if (!cell.StruckAt(k) && written.Count > 0) { var last = written[^1]; written[^1] = QuaverWriting.Placed(last, last.Pitch, last.StartChronons, at + semiquaver - last.StartChronons, last.Role); continue; }
                        var like = Sounding(line, at) ?? line[Math.Clamp(First(line, at), 0, line.Count - 1)];
                        bool stays = cell.Composed;
                        bool dissonant = !stays && cell.PassingAt(k) && states[c + 1].Cells.Any(o => o[k] > 0 && Mod12(Math.Abs(o[k] - cell[k])) is 1 or 2 or 6 or 10 or 11);
                        written.Add(QuaverWriting.Placed(like, cell[k], at, semiquaver, stays ? like.Role : CounterpointNoteRole.Make(dissonant ? DissonanceRole.PassingTone : DissonanceRole.None)));
                    }
                }
                foreach (var e in line)
                {
                    long ends = e.StartChronons + e.LengthChronons;
                    if (ends <= to) continue;
                    if (e.StartChronons >= to) { written.Add(e); continue; }
                    if (written.Count > 0 && written[^1] is var last && last.StartChronons + last.LengthChronons == to && !states[crotchets + 1].Cells[v].StruckAt(0))
                        written[^1] = QuaverWriting.Placed(last, last.Pitch, last.StartChronons, ends - last.StartChronons, CounterpointNoteRole.Read(e.Role) is { } role && Suspended(role.Dissonance) ? e.Role : last.Role);
                    else written.Add(QuaverWriting.Placed(e, e.Pitch, to, ends - to, e.Role));
                }
                made[v] = written;
            }
            Lines = made;
            long length = figure.BeforeTheBeat.Sum() * semiquaver;
            var sung = plan.Select(p => (p.Voice, Start: from + p.At * crotchet + figure.Offset * semiquaver, End: from + p.At * crotchet + figure.Offset * semiquaver + length)).ToList();
            _stated.AddRange(sung.Select(s => (s.Voice, s.Start, s.End + crotchet)));
            if (figure.LastLength is not null) _ends.UnionWith(sung.Select(s => (s.Voice, s.End)));
            return new WrittenPoint(figure, sung);
        }
    }

    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;

    private static bool Parallel(int from, int otherFrom, int to, int otherTo)
        => from != to && otherFrom != otherTo && Math.Sign(to - from) == Math.Sign(otherTo - otherFrom)
           && Math.Abs(from - otherFrom) % 12 == Math.Abs(to - otherTo) % 12 && Math.Abs(to - otherTo) % 12 is 0 or 7;

    private static bool CompleteTriad(int tones)
    {
        for (int root = 0; root < 12; root++)
            if (tones == ((1 << root) | (1 << (root + 4) % 12) | (1 << (root + 7) % 12)) || tones == ((1 << root) | (1 << (root + 3) % 12) | (1 << (root + 7) % 12))) return true;
        return false;
    }

    private static bool ThirdMissing(int tones)
    {
        for (int root = 0; root < 12; root++) if (tones == ((1 << root) | (1 << (root + 7) % 12)) || tones == 1 << root) return true;
        return false;
    }

    /// <summary>The first note that ends after that time.</summary>
    private static int First(IReadOnlyList<VoiceEvent> line, long at)
    {
        int low = 0, high = line.Count;
        while (low < high) { int middle = (low + high) / 2; if (line[middle].StartChronons + line[middle].LengthChronons <= at) low = middle + 1; else high = middle; }
        return low;
    }

    /// <summary>The note that sounds at that time; -1 where the line rests.</summary>
    private static int IndexAt(IReadOnlyList<VoiceEvent> line, long at) => First(line, at) is var i && i < line.Count && line[i].StartChronons <= at ? i : -1;

    private static VoiceEvent? Sounding(IReadOnlyList<VoiceEvent> line, long at) => IndexAt(line, at) is var i && i >= 0 ? line[i] : null;
}
