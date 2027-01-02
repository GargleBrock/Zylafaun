using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C204, fourth amendment (2026-12-25): RUNS OF QUICK NOTES IN GESUALDO'S OWN SHAPES, AND
// ANSWERED, at his "give the program's quavers his shapes, and have another voice answer a run
// with the same shape".
//
// A RUN is three or more notes shorter than a crotchet, sung by one voice with no rest between
// them. Its SHAPE is the lengths of its notes and the moves between them, counted in degrees
// of the scale (down, down, down; down a third, up). Measured in his 107 five-voice madrigals:
// 2,398 runs, 8.6 in 100 crotchets of music; 52 in 100 hold a leap, mostly a third; 51 in 100
// have the same shape in another voice begun within eight crotchets. Such a shape goes through
// two voices or more; the next statement begins most often two crotchets after the one before
// (33 in 100), or together with it a third apart (30 in 100). Every run ends where a crotchet's
// place begins, on a longer note.
//
// The runs are written into the finished piece, before the smaller groups of QuaverWriting,
// and only in its quick stretches. A run TAKES THE PLACE of the notes the voice was composed
// with between its first note and the note it leads to. That is the difference from the smaller
// groups, which keep every composed note: one of his shapes seldom fits between two notes that
// stand already, and the same shape almost never fits twice.
//
// What a run may not replace: a note of a cadence's plan, a note with a dissonance role, a note
// of an imitation's entry, a note outside the mode, a note of a semibreve or longer as it will
// sound. No run is written while another voice sings a suspension.
//
// The counterpoint of a run: a note on a crotchet's place, and a note reached or left by leap,
// agrees with every voice that sounds; a note off it, reached and left by step, may be dissonant
// with a note another voice holds. Refused: a dissonance with a note struck with it, fifths or
// octaves in one direction with another voice (from note to note, and from one crotchet's place
// to the next), a crossing the composed notes did not have, a leap of a tritone or a seventh, a
// tritone between the two ends of a movement in one direction, a note beside another voice's
// altered form of it, and a note outside the range the voice was composed in.
//
// Four notes in a row back and forth between two pitches (G, A, G, A) are sung as often as Gesualdo has
// them (fifth and sixth amendments): inside a run where its shape holds them (6 in 100 runs), at the weights
// of those shapes; and made by a run together with the notes straight before it or after it (9 in 100), at a
// weight of their own. A run that holds the figure is not carried on with it by the notes beside it (4 of
// Gesualdo's 137).
//
// A note, its neighbour, the note again and then a leap (A, B, A, F) is sung only where a run's shape holds all
// four notes, never made by a run together with the notes beside it, and is seldom reached by a leap (eleventh
// amendment): so the figure is a little rarer than Gesualdo has it.
//
// Leaps that turn back (fourteenth amendment, 2026-12-27, his "too jagged to fit musically within the context"):
// four notes on two pitches a third or more apart (A, F, A, F) are never made by a run together with the notes
// beside it; and three leaps in a row, each turning back on the one before (A, F, A, C), counted with the notes
// beside the run, are sung only in a passage of quick notes longer than six crotchets. In Gesualdo's shorter
// passages, which stand alone among longer notes, 2 in 100 runs have them, and in those of three crotchets or
// less none of 109; in his longer passages 5 in 100.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>What the runs of a piece are to be.</summary>
/// <param name="Per100Crotchets">The runs of quick notes in 100 crotchets of the piece, all voices together; 0: no run is written.</param>
/// <param name="AnsweredShare">Of the runs, the share that another voice answers with the same shape, or that answer one.</param>
/// <param name="TogetherShare">Of the statements after a shape's first, how often a place struck together with the one before is looked for first.</param>
/// <param name="AnswerCountWeights">For an answered run, the weights of one answer, of two, and so on.</param>
/// <param name="AnswerDelayWeights">The weights of an answer one crotchet after the statement before it, two crotchets, and so on.</param>
/// <param name="BackAndForthBesideRunWeight">How a place is weighed where the run makes four notes back and forth between two pitches (G, A, G, A) together with the notes straight before it or after it, against a place where it does not (1: alike; 0: refused).</param>
/// <param name="Shapes">The shapes by name (<see cref="RunShape"/>), each with its weight.</param>
public sealed record QuaverRunShares(double Per100Crotchets, double AnsweredShare, double TogetherShare,
    IReadOnlyList<double> AnswerCountWeights, IReadOnlyList<double> AnswerDelayWeights, IReadOnlyDictionary<string, double> Shapes,
    double BackAndForthBesideRunWeight = 0)
{
    public bool Any => Per100Crotchets > 0 && Shapes.Values.Any(w => w > 0);
}

/// <summary>The shape of a run: the lengths of its notes in semiquavers and the moves between
/// them in degrees of the scale (1 = a step up, -2 = a third down, 0 = the same note).</summary>
public sealed record RunShape(string Name, int[] Lengths, int[] Moves)
{
    /// <summary>The move into the note the run leads to; null where any move will do. A figure of the user's says it.</summary>
    public int? LastMove { get; init; }

    private static readonly string[] Intervals = { "a third", "a fourth", "a fifth", "a sixth", "a seventh", "an octave" };

    /// <summary>Reads a shape's name: "4 quavers: down, down, down a third"; "1 quaver and 2
    /// semiquavers: up, up". Throws <see cref="ArgumentException"/> when it is not one.</summary>
    public static RunShape Read(string name)
    {
        string[] halves = name.Split(": ");
        if (halves.Length != 2) throw new ArgumentException($"\"{name}\" is not the name of a run's shape.");
        var lengths = new List<int>();
        foreach (string part in halves[0].Split(" and "))
        {
            string[] words = part.Split(' ');
            int length = words.Length != 2 ? 0 : words[1] is "quaver" or "quavers" ? 2 : words[1] is "semiquaver" or "semiquavers" ? 1 : 0;
            if (length == 0 || !int.TryParse(words[0], NumberStyles.None, CultureInfo.InvariantCulture, out int count))
                throw new ArgumentException($"\"{name}\": \"{part}\" is not a number of quavers or semiquavers.");
            lengths.AddRange(Enumerable.Repeat(length, count));
        }
        var moves = halves[1].Split(", ").Select(move =>
        {
            if (move == "same") return 0;
            int way = move.StartsWith("up", StringComparison.Ordinal) ? 1 : move.StartsWith("down", StringComparison.Ordinal) ? -1 : 0;
            string rest = way == 0 ? "" : move[(way > 0 ? 2 : 4)..];
            int size = rest.Length == 0 ? 1 : Array.IndexOf(Intervals, rest.TrimStart()) + 2;
            if (way == 0 || size < 1 || (rest.Length > 0 && size == 1)) throw new ArgumentException($"\"{name}\": \"{move}\" is not a move.");
            return way * size;
        }).ToArray();
        if (lengths.Count < 3 || moves.Length != lengths.Count - 1)
            throw new ArgumentException($"\"{name}\": {lengths.Count} notes and {moves.Length} moves are not a run.");
        return new RunShape(name, lengths.ToArray(), moves);
    }
}

/// <summary>A part of the piece in which runs are written, and the length there of a note that
/// will sound as a quaver (a composed crotchet where the note values will be halved).</summary>
public readonly record struct QuickStretch(long Start, long End, long Quaver);

/// <summary>A run as written: the voice, the place of its first note and of the note it leads
/// to, its shape, and which passing of the shape from voice to voice it belongs to.</summary>
public sealed record WrittenRun(int Voice, long Start, long End, RunShape Shape, int Passing)
{
    /// <summary>The last note ends at <see cref="End"/> and is not held on (<see cref="QuickFigure.LastLength"/>).</summary>
    public bool LastNoteEnds { get; init; }
}

/// <summary>Writes runs of quick notes into a finished piece, each shape answered by other
/// voices at the share asked for.</summary>
public static class QuaverRunWriting
{
    /// <summary>The voices with the runs written, and the runs. <paramref name="alsoSounding"/>:
    /// the lines that sound with them and are not changed. <paramref name="soundingCrotchets"/>:
    /// the length of the piece as it will sound. <paramref name="figures"/>: the statements of the quick figures
    /// (<see cref="QuickFigureWriting"/>), which stay as they are; the runs in them count, as answered ones.</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, List<WrittenRun> Runs) Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, QuaverRunShares shares, long seed,
        IReadOnlyList<QuickStretch> stretches, double soundingCrotchets, IReadOnlyList<WrittenRun>? figures = null)
    {
        var runs = new List<WrittenRun>();
        if (!shares.Any || modePitchClasses.Count == 0 || stretches.Count == 0) return (voices.ToList(), runs);
        var writer = new Writer(voices, alsoSounding, modePitchClasses, shares, seed, runs, stretches, figures ?? Array.Empty<WrittenRun>());
        foreach (var stretch in stretches) writer.JoinRepeatedNotes(stretch);
        double wanted = shares.Per100Crotchets * soundingCrotchets / 100;
        var shapes = shares.Shapes.Where(s => s.Value > 0).Select(s => (Shape: RunShape.Read(s.Key), Weight: s.Value)).ToList();
        var sungThere = stretches.Select(_ => new List<RunShape>()).ToList();
        // Every stretch is gone through in turn, the order drawn, until the piece has the runs
        // it is to have or no stretch takes another. The runs the piece was composed with count.
        var order = Enumerable.Range(0, stretches.Count).OrderBy(_ => writer.Draw()).ToList();
        int passing = 0, inFigures = stretches.Sum(s => writer.RunsInFigures(s));
        for (int round = 0; round < 6; round++)
        {
            bool any = false;
            writer.PassedOver = false;
            foreach (int at in order)
            {
                int composed = stretches.Sum(s => writer.ComposedRuns(s, runs));
                if (runs.Count + composed >= wanted) return (writer.Lines, runs);
                int inPassings = inFigures + runs.GroupBy(r => r.Passing).Where(g => g.Count() > 1).Sum(g => g.Count());
                bool answered = inPassings <= shares.AnsweredShare * (runs.Count + composed);
                // A stretch keeps to the shapes it has: his longer shapes are one madrigal's own
                // motif. Then the others, drawn by their weights.
                var tried = sungThere[at].Concat(shapes.OrderBy(s => -Math.Log(1 - writer.Draw()) / s.Weight).Select(s => s.Shape))
                    .Distinct().Take(ShapesTried).ToList();
                int statements = answered ? 2 + writer.Drawn(shares.AnswerCountWeights) : 1;
                if (writer.Pass(stretches[at], tried, statements, passing) is not { } written) continue;
                passing++; any = true;
                runs.AddRange(written);
                if (!sungThere[at].Contains(written[0].Shape)) sungThere[at].Add(written[0].Shape);
            }
            if (!any && !writer.PassedOver) break;
        }
        return (writer.Lines, runs);
    }

    /// <summary>
    /// The user's own figures written as ornaments (ruling C204, twenty-second amendment): each in one voice, in the place of the
    /// notes it was composed with there, by the same counterpoint as a run; the other voices stay. A figure is sung as it was entered, the
    /// move into its last note with it: what is fitted to Gesualdo's runs (their turns back and forth, their leaps, the ways into them) does
    /// not hold here. The voices with the ornaments written, and the ornaments.
    /// </summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, List<WrittenRun> Ornaments) WriteOrnaments(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, IReadOnlyList<(EnteredFigure Figure, double Weight)> ornaments, double per100Crotchets, long seed,
        IReadOnlyList<QuickStretch> stretches, double soundingCrotchets, IReadOnlyList<WrittenRun> figures, IReadOnlyList<QuickStretch>? then = null)
    {
        var written = new List<WrittenRun>();
        then ??= Array.Empty<QuickStretch>();
        var shapes = ornaments.Where(o => o.Weight > 0 && o.Figure.CanBeAnOrnament).Select(o => (Shape: o.Figure.AsRunShape(), o.Weight)).ToList();
        if (shapes.Count == 0 || per100Crotchets <= 0 || modePitchClasses.Count == 0 || stretches.Count + then.Count == 0) return (voices.ToList(), written);
        var writer = new Writer(voices, alsoSounding, modePitchClasses, OneVoiceAlone, unchecked(seed + 0x0E47), written, then.Count == 0 ? stretches : stretches.Concat(then).OrderBy(s => s.Start).ToList(), figures) { AsEntered = true };
        double share = per100Crotchets * soundingCrotchets / 100;
        int wanted = (int)share + (writer.Draw() < share - (int)share ? 1 : 0);
        // Every stretch in turn, in an order drawn, one ornament each, until the piece has them all or no stretch takes another; then the other stretches so.
        foreach (var ground in new[] { stretches, then })
        {
            var order = Enumerable.Range(0, ground.Count).OrderBy(_ => writer.Draw()).ToList();
            for (bool any = true; any && written.Count < wanted;)
            {
                any = false;
                foreach (int at in order)
                {
                    if (written.Count >= wanted) break;
                    var tried = shapes.OrderBy(s => -Math.Log(1 - writer.Draw()) / s.Weight).Select(s => s.Shape).ToList();
                    if (writer.Pass(ground[at], tried, 1, written.Count) is not { } one) continue;
                    written.AddRange(one); any = true;
                }
            }
        }
        return (writer.Lines, written);
    }

    private static readonly QuaverRunShares OneVoiceAlone = new(0, 0, 0, new double[] { 1 }, new double[] { 1 }, new Dictionary<string, double>(), 1);

    /// <summary>The parts of the piece in which runs are written: the halved ones, where a composed crotchet
    /// will sound as a quaver, and the quick sections at the composed values.
    /// <paramref name="otherwise"/>: every part whose notes will sound at other lengths, a halved one, quick or not, or a full stop; the
    /// quick sections are given without the time they share with one.</summary>
    public static List<QuickStretch> Stretches(IReadOnlyList<(long Start, long End)> halved, IReadOnlyList<(long Start, long End)> quick, long semibreve,
        IReadOnlyList<(long Start, long End)>? otherwise = null)
        => halved.Select(h => new QuickStretch(h.Start, h.End, semibreve / 4))
            .Concat(quick.SelectMany(q => Without(q, otherwise)).Select(q => new QuickStretch(q.Start, q.End, semibreve / 8)))
            .OrderBy(s => s.Start).ToList();

    private static List<(long Start, long End)> Without((long Start, long End) part, IReadOnlyList<(long Start, long End)>? others)
    {
        var left = new List<(long Start, long End)> { part };
        foreach (var o in others ?? Array.Empty<(long Start, long End)>())
            left = left.SelectMany(p => new[] { (p.Start, End: Math.Min(p.End, o.Start)), (Start: Math.Max(p.Start, o.End), p.End) }).Where(p => p.Start < p.End).ToList();
        return left;
    }

    /// <summary>The same with those that follow one another at once, at one pace, as one.</summary>
    internal static List<QuickStretch> Joined(IReadOnlyList<QuickStretch> stretches)
    {
        var joined = new List<QuickStretch>();
        foreach (var s in stretches)
        {
            if (joined.Count > 0 && joined[^1].End == s.Start && joined[^1].Quaver == s.Quaver) joined[^1] = joined[^1] with { End = s.End };
            else joined.Add(s);
        }
        return joined;
    }

    private const int ShapesTried = 24, FirstStatementsTried = 6, AnswerableShapesCompared = 5;

    /// <summary>One place for a run: the pitches, the note before it (none after a rest) and where
    /// that note now ends, the note it leads to and whether that note is struck anew there.</summary>
    private sealed record Placed(int Voice, long Start, long End, int[] Pitches, long BeforeEnds, bool StruckAnew, double Score);

    private sealed class Writer
    {
        public List<IReadOnlyList<VoiceEvent>> Lines { get; private set; }
        private readonly IReadOnlyList<IReadOnlyList<VoiceEvent>> _composed, _also;
        private readonly QuaverRunShares _shares;
        private readonly List<WrittenRun> _runs;
        private readonly IReadOnlyList<WrittenRun> _figures;
        private readonly HashSet<int> _mode;
        private readonly HashSet<int>[] _scales;
        private readonly (int Low, int High)[] _ranges;
        private readonly int _flat;
        private readonly List<QuickStretch> _halved;   // those whose notes will sound at half their length
        private ulong _state;

        /// <summary>The shapes are figures of the user's, sung as they were entered.</summary>
        public bool AsEntered { get; init; }

        public Writer(IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> also,
            IReadOnlyCollection<int> mode, QuaverRunShares shares, long seed, List<WrittenRun> runs, IReadOnlyList<QuickStretch> stretches, IReadOnlyList<WrittenRun> figures)
        {
            _figures = figures;
            _halved = stretches.Where(s => s.Quaver > TrueQuaver).ToList();
            _runs = runs;
            Lines = voices.ToList(); _composed = voices; _also = also; _shares = shares;
            _mode = mode.Select(Mod12).ToHashSet();
            // A scale that holds a degree in both its forms (B flat and B) is two scales here: a
            // run keeps to one form.
            _flat = _mode.Where(p => _mode.Contains(Mod12(p + 1)) && _mode.Contains(Mod12(p - 1)) && _mode.Contains(Mod12(p + 2))).DefaultIfEmpty(-1).First();
            _scales = _flat < 0 ? new[] { _mode } : new[] { _mode.Where(p => p != _flat + 1).ToHashSet(), _mode.Where(p => p != _flat).ToHashSet() };
            _ranges = voices.Select(v => v.Count == 0 ? (0, 0) : (v.Min(e => e.Pitch), v.Max(e => e.Pitch))).ToArray();
            _state = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + 0x204D4UL);
        }

        public double Draw()
        {
            _state = unchecked(_state + 0x9E3779B97F4A7C15UL);
            ulong x = _state;
            x = unchecked((x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL); x = unchecked((x ^ (x >> 27)) * 0x94D049BB133111EBUL); x ^= x >> 31;
            return (x >> 11) / (double)(1UL << 53);
        }

        public int Drawn(IReadOnlyList<double> weights)
        {
            double at = Draw() * weights.Sum();
            for (int i = 0; i < weights.Count; i++) if ((at -= weights[i]) < 0) return i;
            return Math.Max(0, weights.Count - 1);
        }

        /// <summary>In the runs the piece was composed with, a note sung twice, the first time on a
        /// crotchet's place, is sung once and held. The search sings many crotchets on one
        /// pitch; where they will sound as quavers they made steps with a repeated note a third
        /// of the program's runs (Gesualdo's 8 in 100). The same pitches sound together as before.</summary>
        public void JoinRepeatedNotes(QuickStretch s)
        {
            long crotchet = 2 * s.Quaver;
            for (int v = 0; v < Lines.Count; v++)
            {
                var line = Lines[v];
                bool Quick(int k) => k >= 0 && k < line.Count && !InAFigure(v, line[k].StartChronons) && line[k].LengthChronons < crotchet && line[k].StartChronons >= s.Start && End(line[k]) <= s.End;
                bool Joined(int k) => Quick(k) && Quick(k + 1) && End(line[k]) == line[k + 1].StartChronons;
                var made = new List<VoiceEvent>(line.Count);
                for (int i = 0; i < line.Count; i++)
                {
                    VoiceEvent e = line[i];
                    if (Joined(i) && (Joined(i - 1) || Joined(i + 1)) && line[i + 1].Pitch == e.Pitch && e.StartChronons % crotchet == 0
                        && e.LengthChronons == s.Quaver && line[i + 1].LengthChronons == s.Quaver && Free(e, s.Quaver) && Free(line[i + 1], s.Quaver))
                    {
                        made.Add(QuaverWriting.Placed(e, e.Pitch, e.StartChronons, crotchet, e.Role));
                        i++;
                    }
                    else made.Add(e);
                }
                if (made.Count < line.Count) Lines[v] = made;
            }
        }

        private bool InAFigure(int voice, long at) => _figures.Any(f => f.Voice == voice && at >= f.Start && at < f.End);

        /// <summary>The runs of a stretch that stand in the statements of a quick figure.</summary>
        public int RunsInFigures(QuickStretch s) => _figures.Count == 0 ? 0 : ComposedRuns(s, new()) - ComposedRuns(s, new(), notInFigures: true);

        /// <summary>The runs a stretch holds that were not written here.</summary>
        public int ComposedRuns(QuickStretch s, List<WrittenRun> written, bool notInFigures = false)
        {
            int count = 0;
            for (int v = 0; v < Lines.Count; v++)
            {
                int length = 0; long end = -1, from = 0;
                void Close() { if (length >= 3 && !written.Any(r => r.Voice == v && r.Start == from) && !(notInFigures && InAFigure(v, from))) count++; length = 0; }
                foreach (var e in Lines[v])
                {
                    if (e.StartChronons < s.Start || e.StartChronons >= s.End) continue;
                    if (e.LengthChronons >= 2 * s.Quaver) { Close(); continue; }
                    if (length > 0 && e.StartChronons != end) Close();
                    if (length++ == 0) from = e.StartChronons;
                    end = e.StartChronons + e.LengthChronons;
                }
                Close();
            }
            return count;
        }

        /// <summary>The first of the shapes that can be sung <paramref name="statements"/> times,
        /// or else the one sung most often of the first few that can be answered, written; null
        /// where none can be sung as often as a single run or an answered one needs.</summary>
        public List<WrittenRun>? Pass(QuickStretch stretch, IReadOnlyList<RunShape> shapes, int statements, int passing)
        {
            int least = Math.Min(2, statements), answerable = 0;
            (List<IReadOnlyList<VoiceEvent>> Lines, List<Placed> Sung, RunShape Shape)? most = null;
            foreach (var shape in shapes)
            {
                var firsts = Places(stretch, shape, Lines, null, stretch.Start, stretch.End)
                    .OrderByDescending(p => p.Score + Noise()).Take(FirstStatementsTried).ToList();
                (List<IReadOnlyList<VoiceEvent>> Lines, List<Placed> Sung)? best = null;
                foreach (var first in firsts)
                {
                    var lines = With(Lines, first, shape, stretch.Quaver);
                    var sung = new List<Placed> { first };
                    while (sung.Count < statements && Answer(stretch, shape, lines, sung, statements) is { } next)
                    {
                        lines = With(lines, next, shape, stretch.Quaver);
                        sung.Add(next);
                    }
                    if (!AsEntered && TooManyLeapsForAShortPassage(lines, sung)) continue;
                    if (best is null || sung.Count > best.Value.Sung.Count) best = (lines, sung);
                    if (sung.Count >= statements) break;
                }
                if (best is not { } done || done.Sung.Count < least) continue;
                // Answered: a statement that begins later, and not only one struck with the first.
                if (least > 1 && done.Sung.All(p => p.Start == done.Sung[0].Start)) continue;
                if (most is null || done.Sung.Count > most.Value.Sung.Count) most = (done.Lines, done.Sung, shape);
                if (done.Sung.Count >= statements || ++answerable >= AnswerableShapesCompared) break;
            }
            if (most is not { } chosen) return null;
            Lines = chosen.Lines;
            return chosen.Sung.Select(p => new WrittenRun(p.Voice, p.Start, p.End, chosen.Shape, passing)).ToList();
        }

        /// <summary>A place was passed over by the draw below: another round may take it.</summary>
        public bool PassedOver { get; set; }

        /// <summary>Whether these statements leap too much for the passage of quick notes they stand in, one
        /// of six crotchets or less, all voices counted: three leaps in a row or more, each turning back
        /// on the one before, the notes beside the run counted, are refused there; and a share of the runs
        /// with any leap is passed over.</summary>
        private bool TooManyLeapsForAShortPassage(List<IReadOnlyList<VoiceEvent>> lines, List<Placed> sung)
        {
            var jagged = sung.Where(p => LeapsTurningBack(lines[p.Voice], p.Start, p.End) >= LeapsTurningBackInALongPassageOnly).ToList();
            if (jagged.Count == 0)
            {
                if (!sung.Any(p => LeapsTurningBack(lines[p.Voice], p.Start, p.End) > 0) || Draw() >= LeapInAShortPassagePassedOver) return false;
                PassedOver = true;
                jagged = sung;
            }
            var quick = lines.Concat(_also).SelectMany(l => l).Select(e => (Start: Heard(e.StartChronons), End: Heard(End(e))))
                .Where(n => n.End - n.Start < 0.99).OrderBy(n => n.Start).ToList();
            var passages = new List<(double Start, double End)>();
            foreach (var note in quick)
                if (passages.Count > 0 && note.Start - passages[^1].End < CrotchetsBetweenPassages) passages[^1] = (passages[^1].Start, Math.Max(passages[^1].End, note.End));
                else passages.Add(note);
            return jagged.Any(p => passages.Any(q => q.Start <= Heard(p.Start) + 0.01 && Heard(p.Start) < q.End && q.End - q.Start <= ShortPassage + 0.01));
        }

        // Fitted: his short passages have 23 leaps in 100 moves of a run; without it the program's had 28.
        private const double LeapInAShortPassagePassedOver = 0.75;
        private const int LeapsTurningBackInALongPassageOnly = 3;
        private const double ShortPassage = 6, CrotchetsBetweenPassages = 3;   // in crotchets as they sound
        private const long TrueQuaver = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE / 8;

        /// <summary>A place in the composed piece as it will sound, in crotchets.</summary>
        private double Heard(long at)
        {
            double heard = at;
            foreach (var s in _halved) heard -= Math.Clamp(at - s.Start, 0, s.End - s.Start) * (1 - TrueQuaver / (double)s.Quaver);
            return heard / (2 * TrueQuaver);
        }

        /// <summary>The most leaps in a row, each in the other direction than the one before, that hold a
        /// note of the line between the two places.</summary>
        private static int LeapsTurningBack(IReadOnlyList<VoiceEvent> line, long from, long to)
        {
            int most = 0, row = 0, before = 0; bool within = false;
            for (int k = 1; k < line.Count; k++)
            {
                int move = End(line[k - 1]) == line[k].StartChronons ? line[k].Pitch - line[k - 1].Pitch : 0;
                bool leap = Math.Abs(move) > 2;
                if (!leap || row == 0 || Math.Sign(move) == Math.Sign(before)) { row = 0; within = false; }
                if (leap) { row++; within |= End(line[k]) > from && line[k - 1].StartChronons < to; }
                if (within) most = Math.Max(most, row);
                else if (line[k].StartChronons >= to) break;
                before = move;
            }
            return most;
        }

        /// <summary>The next statement of a shape: in another voice than the one before it, struck
        /// with it or begun one to eight crotchets later, by the shares.</summary>
        private Placed? Answer(QuickStretch stretch, RunShape shape, List<IReadOnlyList<VoiceEvent>> lines, List<Placed> sung, int statements)
        {
            var last = sung[^1];
            long crotchet = 2 * stretch.Quaver;
            // The last statement comes later than the first where none has yet: two voices that
            // only sing the shape together do not answer one another.
            bool mustBeLater = sung.Count == statements - 1 && sung.All(p => p.Start == last.Start);
            bool together = Draw() < _shares.TogetherShare && !mustBeLater && sung.Count(p => p.Start == last.Start) < 2;
            for (int turn = 0; turn < 2; turn++, together = !together)
            {
                if (together && (mustBeLater || sung.Count(p => p.Start == last.Start) >= 2)) continue;
                long from = together ? last.Start : last.Start + 1;
                long to = together ? last.Start : last.Start + _shares.AnswerDelayWeights.Count * crotchet;
                var places = Places(stretch, shape, lines, last.Voice, from, to)
                    .Where(p => !sung.Any(s => s.Voice == p.Voice && s.Start < p.End && p.Start < s.End))
                    .Select(p => (Place: p, Score: p.Score + Noise() + (together
                        // Together: a third, or a third and an octave, apart (270 of his 307).
                        ? (Math.Abs(p.Pitches[0] - last.Pitches[0]) % 12 is 3 or 4 ? 2 : 0)
                        : Log(_shares.AnswerDelayWeights[(int)Math.Min(_shares.AnswerDelayWeights.Count - 1, Math.Max(0, (p.Start - last.Start) / crotchet - 1))]))))
                    .Where(p => !double.IsNegativeInfinity(p.Score)).ToList();
                if (places.Count > 0) return places.MaxBy(p => p.Score).Place;
            }
            return null;
        }

        private double Noise() => -Math.Log(-Math.Log(Math.Clamp(Draw(), 1e-12, 1 - 1e-12)));
        private static double Log(double weight) => weight > 0 ? Math.Log(weight) : double.NegativeInfinity;

        /// <summary>Every place in the stretch where a voice can sing the shape, begun from
        /// <paramref name="from"/> to <paramref name="to"/>, by any voice but <paramref name="notBy"/>.</summary>
        private List<Placed> Places(QuickStretch stretch, RunShape shape, List<IReadOnlyList<VoiceEvent>> lines, int? notBy, long from, long to)
        {
            var found = new List<Placed>();
            long quaver = stretch.Quaver, crotchet = 2 * quaver, length = shape.Lengths.Sum() * quaver / 2;
            for (int v = 0; v < lines.Count; v++)
            {
                if (v == notBy || lines[v].Count == 0) continue;
                long first = Math.Max(stretch.Start, from) + length;
                for (long end = (first + crotchet - 1) / crotchet * crotchet; end <= stretch.End && end - length <= to; end += crotchet)
                    Add(found, stretch, shape, lines, v, end - length, end);
            }
            return found;
        }

        private void Add(List<Placed> found, QuickStretch stretch, RunShape shape, List<IReadOnlyList<VoiceEvent>> lines, int v, long start, long end)
        {
            var line = lines[v];
            long quaver = stretch.Quaver, crotchet = 2 * quaver;

            // The note the run leads to: a crotchet or longer as it will sound.
            int i = IndexAt(line, end);
            if (i < 0) return;
            VoiceEvent next = line[i];
            bool struckAnew = next.StartChronons < end;
            if (End(next) - end < crotchet) return;
            if (struckAnew ? !Free(next, quaver) : !ReachedFreely(next)) return;
            if (_runs.Any(r => r.Voice == v && r.Start < end && start < r.End) || _figures.Any(r => r.Voice == v && r.Start < end && start < r.End)) return;   // no run takes the place of another

            // The composed notes it takes the place of, back to the note before it.
            int j = struckAnew ? i : i - 1;
            long covered = end; int quick = 0;
            while (j >= 0 && End(line[j]) > start)
            {
                if (End(line[j]) < covered || !Free(line[j], quaver)) return;   // a rest inside, or a note that stays
                if (line[j].LengthChronons < crotchet) quick++;
                covered = line[j].StartChronons;
                if (covered <= start) break;
                j--;
            }
            VoiceEvent? before = null; long beforeEnds = 0; int beforeAt = -1;
            if (covered < start)
            {
                // The note before is shortened: a crotchet or more is left of it. Where only its
                // quaver would be left, the voice rests for that quaver.
                long left = start - covered;
                if (left >= crotchet) { before = line[beforeAt = j]; beforeEnds = start; }
                else if (left == quaver && j > 0 && (End(line[j - 1]) < covered || line[j - 1].LengthChronons >= crotchet)) { beforeEnds = covered; beforeAt = j - 1; }
                else return;
            }
            else if (covered == start)
            {
                if (j > 0 && End(line[j - 1]) == start)
                {
                    if (line[j - 1].LengthChronons < crotchet) return;   // it would lengthen a run or a group
                    before = line[beforeAt = j - 1]; beforeEnds = start;
                }
                else beforeEnds = start;
            }
            else
            {
                // The voice rests here: the run leads out of the rest into its next note, but not
                // into the first note of an imitation's entry, and a rest stays before it.
                if (covered != end || struckAnew || CounterpointNoteRole.Read(next.Role) is { Entry: not null }) return;
                if (j >= 0 && End(line[j]) > start - quaver) return;
                beforeEnds = start;
            }

            var others = new List<IReadOnlyList<VoiceEvent>>(lines.Count + _also.Count);
            for (int o = 0; o < lines.Count + _also.Count; o++)
            {
                if (o == v) continue;
                var near = Near(o < lines.Count ? lines[o] : _also[o - lines.Count], start - 2 * crotchet, end + crotchet);
                foreach (var e in near)
                {
                    if (e.StartChronons >= end || End(e) <= start) continue;
                    if (CounterpointNoteRole.Read(e.Role) is { } role && !Passing(role.Dissonance)) return;
                    // No run over a note outside the mode that lasts a crotchet or longer (QuaverWriting says why).
                    if (e.LengthChronons >= crotchet && !_mode.Contains(Mod12(e.Pitch))) return;
                }
                others.Add(near);
            }

            // Up to three notes sung before the run, straight before it or a quaver's rest apart, and
            // three from the note it leads to on.
            var lead = new List<int>(); var follow = new List<int> { next.Pitch };
            for (int k = beforeAt; k >= 0 && lead.Count < 3 && (k == beforeAt ? End(line[k]) >= start - quaver : End(line[k]) == line[k + 1].StartChronons); k--) lead.Insert(0, line[k].Pitch);
            for (int k = i + 1; k < line.Count && follow.Count < 3 && End(line[k - 1]) == line[k].StartChronons; k++) follow.Add(line[k].Pitch);

            foreach (var scale in _scales)
                for (int pitch = _ranges[v].Low; pitch <= _ranges[v].High; pitch++)
                {
                    if (!scale.Contains(Mod12(pitch))) continue;
                    if (before is { } b && (!Sung(b.Pitch, pitch) || TwoForms(Mod12(b.Pitch), Mod12(pitch)))) continue;
                    var pitches = Sung(shape, pitch, scale, _ranges[v]);
                    if (pitches is null || (shape.LastMove is { } last && Moved(pitches[^1], last, scale) != next.Pitch) || !Sung(pitches[^1], next.Pitch) || TwoForms(Mod12(next.Pitch), Mod12(pitches[^1]))) continue;
                    if (TritoneOutlined(before?.Pitch, pitches, next.Pitch)) continue;
                    // G, A, G, A made with the notes beside the run: at its weight; never where the run holds the figure already.
                    var around = lead.Concat(pitches).Concat(follow).ToList();
                    if (!AsEntered && QuaverWriting.BackAndForthByLeap(around)) continue;
                    double beside = AsEntered || !QuaverWriting.BackAndForth(around, lead.Count, pitches.Length) ? 0
                        : QuaverWriting.BackAndForth(pitches) ? double.NegativeInfinity : Log(_shares.BackAndForthBesideRunWeight);
                    if (double.IsNegativeInfinity(beside)) continue;
                    // A, B, A and then a leap: only where the shape itself holds all four, and seldom reached by a leap.
                    bool madeWithTheNotesBeside = false;
                    for (int n = lead.Count; n < lead.Count + pitches.Length && !AsEntered; n++)
                    {
                        if (!QuaverWriting.NeighbourThenLeap(around, n) || (n == lead.Count && before is null)) continue;
                        if (n - 1 < lead.Count || n + 2 >= lead.Count + pitches.Length) { madeWithTheNotesBeside = true; break; }
                        bool sungOnInto = n - 1 > lead.Count || before is not null;   // no rest before the first of them
                        if (sungOnInto && Math.Abs(around[n - 1] - around[n - 2]) > 2) beside += Log(NeighbourReachedByLeapWeight);
                    }
                    if (madeWithTheNotesBeside) continue;
                    if (Judged(others, line, v, shape, pitches, before?.Pitch, next.Pitch, struckAnew, start, end, quaver) is not { } sound) continue;
                    double score = sound + beside + 0.5 * quick + (before is { } p ? Into(pitch - p.Pitch) : Log(24)) + OutOf(next.Pitch - pitches[^1]);
                    found.Add(new Placed(v, start, end, pitches, beforeEnds, struckAnew, score));
                }
        }

        // How his runs are entered and left, in 100: after a rest 24; a step down 25, a leap down
        // 15, a step up 13, a leap up 12, the same note 11; left by a step up 47, a step down 21,
        // a leap up 19, a leap down 10, the same note 3. The weights of the ways in were fitted (eleventh
        // amendment): a leap finds many more places than a step does, and weighed by those counts the
        // program's runs were reached by a leap in 35 of 100, his in 27.
        private static double Into(int move) => Log(move == 0 ? 0.5 : move < -2 ? 2 : move < 0 ? 400 : move > 2 ? 1 : 100);
        private static double OutOf(int move) => Log(move == 0 ? 3 : move < -2 ? 10 : move < 0 ? 21 : move > 2 ? 19 : 47);

        // A note, its neighbour, the note again and a leap (A, B, A, F) is reached by a leap in 26 of his 100.
        // Fitted with the ways in above; without it the program's were, in 32 of 100.
        private const double NeighbourReachedByLeapWeight = 0.01;

        private int[]? Sung(RunShape shape, int first, HashSet<int> scale, (int Low, int High) range)
        {
            var pitches = new int[shape.Lengths.Length];
            pitches[0] = first;
            for (int k = 0; k < shape.Moves.Length; k++)
            {
                int pitch = Moved(pitches[k], shape.Moves[k], scale);
                if (pitch < range.Low || pitch > range.High || !Sung(pitches[k], pitch)) return null;
                pitches[k + 1] = pitch;
            }
            return pitches;
        }

        /// <summary>The pitch so many degrees of the scale from this one.</summary>
        private static int Moved(int pitch, int degrees, HashSet<int> scale)
        {
            int way = Math.Sign(degrees);
            for (int n = Math.Abs(degrees); n > 0; n--)
            {
                pitch += way;
                for (int guard = 0; guard < 4 && !scale.Contains(Mod12(pitch)); guard++) pitch += way;
            }
            return pitch;
        }

        /// <summary>A move a voice may sing: up to a fifth, a sixth or an octave; no tritone, no seventh.</summary>
        private static bool Sung(int from, int to) => Math.Abs(to - from) is 0 or 1 or 2 or 3 or 4 or 5 or 7 or 8 or 9 or 12;

        /// <summary>A tritone between the two ends of a movement in one direction.</summary>
        private static bool TritoneOutlined(int? before, int[] pitches, int after)
        {
            var all = new List<int>(pitches.Length + 2);
            if (before is { } b) all.Add(b);
            all.AddRange(pitches); all.Add(after);
            int from = 0;
            for (int k = 1; k < all.Count; k++)
            {
                bool turns = k == all.Count - 1 || Math.Sign(all[k + 1] - all[k]) != Math.Sign(all[k] - all[k - 1]);
                if (!turns) continue;
                if (Math.Abs(all[k] - all[from]) == 6) return true;
                from = k;
            }
            return false;
        }

        /// <summary>The run beside the other voices: null where it is refused, or else how well
        /// it sounds (complete triads on the crotchets' places).</summary>
        private double? Judged(List<IReadOnlyList<VoiceEvent>> others, IReadOnlyList<VoiceEvent> line, int voice, RunShape shape, int[] pitches,
            int? before, int after, bool struckAnew, long start, long end, long quaver)
        {
            long crotchet = 2 * quaver, at = start; double score = 0;
            for (int k = 0; k <= pitches.Length; k++)
            {
                bool arrival = k == pitches.Length;
                int pitch = arrival ? after : pitches[k];
                int? was = k == 0 ? before : pitches[k - 1];
                long length = arrival ? 0 : shape.Lengths[k] * quaver / 2;
                bool onTheCrotchet = at % crotchet == 0;

                if (!arrival || struckAnew)
                {
                    int next = arrival ? pitch : k + 1 < pitches.Length ? pitches[k + 1] : after;
                    bool byStep = !arrival && !onTheCrotchet && was is { } w && Math.Abs(pitch - w) is 1 or 2 && Math.Abs(next - pitch) is 1 or 2;
                    int lowest = pitch, tones = 1 << Mod12(pitch), sounding = 1;
                    foreach (var o in others) if (Sounding(o, at) is { } e) { lowest = Math.Min(lowest, e.Pitch); tones |= 1 << Mod12(e.Pitch); sounding++; }
                    int composedHere = SoundingPitch(_composed[voice], at) ?? after;
                    foreach (var o in others)
                    {
                        foreach (var e in o)
                        {
                            if (e.StartChronons >= at + Math.Max(1, length)) break;
                            if (End(e) <= at) continue;
                            // No crossing that the composed notes did not have.
                            if (e.StartChronons <= at && composedHere != e.Pitch && pitch != e.Pitch
                                && Math.Sign(e.Pitch - composedHere) != Math.Sign(e.Pitch - pitch)) return null;
                            if (Clash(pitch, e.Pitch, Math.Min(lowest, e.Pitch)) && !(byStep && e.StartChronons < at)) return null;
                            if (e.Pitch == pitch && onTheCrotchet) score -= 0.5;
                        }
                        // Another voice's altered form of this note, sounding within a crotchet of it.
                        foreach (var e in o)
                            if (e.StartChronons < at + length + crotchet && End(e) > at - crotchet && TwoForms(Mod12(e.Pitch), Mod12(pitch))) return null;
                    }
                    if (onTheCrotchet && sounding >= 3) score += CompleteTriad(tones) ? 0.3 : ThirdMissing(tones) ? -0.3 : 0;
                }

                // Fifths or octaves in one direction, from note to note and from one crotchet's
                // place to the next.
                if (was is { } left && left != pitch)
                    foreach (var o in others)
                        if (Sounding(o, at) is { } now && now.StartChronons == at && Sounding(o, at - 1) is { } then && Parallel(left, then.Pitch, pitch, now.Pitch)) return null;
                if (onTheCrotchet && Own(line, start, shape, pitches, quaver, at - crotchet) is { } beatBefore)
                    foreach (var o in others)
                        if (Sounding(o, at) is { } now && Sounding(o, at - crotchet) is { } then && Parallel(beatBefore, then.Pitch, pitch, now.Pitch)) return null;
                at += length;
            }
            return score;
        }

        /// <summary>The pitch this voice sings at that time with the run in place.</summary>
        private static int? Own(IReadOnlyList<VoiceEvent> line, long start, RunShape shape, int[] pitches, long quaver, long at)
        {
            if (at < start) return SoundingPitch(line, at);
            long from = start;
            for (int k = 0; k < pitches.Length; k++) if (at < (from += shape.Lengths[k] * quaver / 2)) return pitches[k];
            return null;
        }

        /// <summary>Two forms of one degree: C sharp and C, F sharp and F, G sharp and G, E flat and
        /// E, B flat and B.</summary>
        private bool TwoForms(int other, int pitch)
        {
            if (_mode.Contains(other)) return _flat >= 0 && (other, pitch) is var p && (p == (_flat, _flat + 1) || p == (_flat + 1, _flat));
            return pitch == other switch { 1 => 0, 6 => 5, 8 => 7, 3 => 4, 4 => 3, 10 => 11, 11 => 10, _ => -1 };
        }

        private bool Free(VoiceEvent note, long quaver)
            => note.LengthChronons < 8 * quaver && _mode.Contains(Mod12(note.Pitch))
               && (CounterpointNoteRole.Read(note.Role) is not { } role
                   || (role.Dissonance == DissonanceRole.None && role.Cadence is null && role.Entry is null));

        /// <summary>A note that may be reached from another note than the one composed before it:
        /// consonant where it is struck.</summary>
        private static bool ReachedFreely(VoiceEvent note)
            => CounterpointNoteRole.Read(note.Role) is not { } role
               || role.Dissonance is DissonanceRole.None or DissonanceRole.Suspension76 or DissonanceRole.Suspension43 or DissonanceRole.Suspension23 or DissonanceRole.Suspension98;

        private static bool Passing(DissonanceRole role)
            => role is DissonanceRole.None or DissonanceRole.PassingTone or DissonanceRole.NeighborTone or DissonanceRole.Anticipation
                or DissonanceRole.Cambiata or DissonanceRole.EscapeTone;

        /// <summary>The lines with that run in its place.</summary>
        private List<IReadOnlyList<VoiceEvent>> With(List<IReadOnlyList<VoiceEvent>> lines, Placed run, RunShape shape, long quaver)
        {
            var line = lines[run.Voice];
            var others = lines.Where((_, o) => o != run.Voice).Concat(_also).ToList();
            var written = new List<VoiceEvent>(line.Count + run.Pitches.Length);
            foreach (var e in line)
            {
                if (End(e) <= run.Start && e.StartChronons < run.BeforeEnds) { written.Add(e); continue; }
                if (e.StartChronons >= run.BeforeEnds) break;
                written.Add(QuaverWriting.Placed(e, e.Pitch, e.StartChronons, run.BeforeEnds - e.StartChronons, e.Role));
            }
            long at = run.Start;
            for (int k = 0; k < run.Pitches.Length; k++)
            {
                long length = shape.Lengths[k] * quaver / 2;
                VoiceEvent like = Sounding(line, at) ?? line[IndexAt(line, run.End)];
                bool agrees = true; int lowest = run.Pitches[k];
                foreach (var o in others) if (Sounding(o, at) is { } e) lowest = Math.Min(lowest, e.Pitch);
                foreach (var o in others) if (Sounding(o, at) is { } e && Clash(run.Pitches[k], e.Pitch, lowest)) agrees = false;
                int left = k > 0 ? run.Pitches[k - 1] : run.Pitches[k], goes = k + 1 < run.Pitches.Length ? run.Pitches[k + 1] : run.Pitches[k];
                written.Add(QuaverWriting.Placed(like, run.Pitches[k], at, length, CounterpointNoteRole.Make(
                    agrees ? DissonanceRole.None : left == goes && k > 0 ? DissonanceRole.NeighborTone : DissonanceRole.PassingTone)));
                at += length;
            }
            foreach (var e in line)
            {
                if (End(e) <= run.End) continue;
                written.Add(e.StartChronons >= run.End ? e : QuaverWriting.Placed(e, e.Pitch, run.End, End(e) - run.End, e.Role));
            }
            var made = lines.ToList();
            made[run.Voice] = written;
            return made;
        }
    }

    // ── Shared small readings ────────────────────────────────────────────────────

    private static long End(VoiceEvent e) => e.StartChronons + e.LengthChronons;
    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;

    private static bool Clash(int a, int b, int lowest)
    {
        int apart = Mod12(Math.Abs(a - b));
        return apart is 1 or 2 or 6 or 10 or 11 || (apart == 5 && Math.Min(a, b) == lowest);
    }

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

    /// <summary>The note that sounds at that time; -1 where the line rests.</summary>
    private static int IndexAt(IReadOnlyList<VoiceEvent> line, long at)
    {
        int low = 0, high = line.Count - 1;
        while (low <= high)
        {
            int middle = (low + high) / 2;
            if (line[middle].StartChronons > at) high = middle - 1;
            else if (End(line[middle]) <= at) low = middle + 1;
            else return middle;
        }
        return -1;
    }

    private static VoiceEvent? Sounding(IReadOnlyList<VoiceEvent> line, long at) => IndexAt(line, at) is var i && i >= 0 ? line[i] : null;
    private static int? SoundingPitch(IReadOnlyList<VoiceEvent> line, long at) => Sounding(line, at)?.Pitch;

    private static IReadOnlyList<VoiceEvent> Near(IReadOnlyList<VoiceEvent> line, long from, long to)
    {
        int low = 0, high = line.Count;
        while (low < high) { int middle = (low + high) / 2; if (End(line[middle]) <= from) low = middle + 1; else high = middle; }
        var near = new List<VoiceEvent>();
        for (int i = low; i < line.Count && line[i].StartChronons < to; i++) near.Add(line[i]);
        return near;
    }
}
