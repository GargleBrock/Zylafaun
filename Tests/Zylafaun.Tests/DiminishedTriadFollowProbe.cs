using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// His question of 2026-11-25, put over the plan's fifth question (shall a diminished triad
/// count as a complete triad; `Design, etc\TEXTURE_PLANNER_AND_TRIAD_LAYER_PLAN.md` §9): "we
/// need to know what follows those diminished triads. How is the tritone handled?" The corpus
/// tool's own measurement (its report §16, `DiminishedTriads.cs`) says how a diminished triad
/// is entered and left and which CLASS of sonority follows; it does not say WHICH sonority
/// follows, nor where each of the two notes a tritone apart goes. This measures both, on the
/// corpus tool's own sonority slices and its own definition of a run (a maximal chain of
/// contiguous slices carrying the same diminished triad).
///
/// The sonority that follows = the first slice after the run, reached through contiguous
/// slices and beginning no later than a minim after the run's end, that is consonant by the
/// tool's classes (a complete triad, two notes a third, sixth, fifth or fourth apart, or one
/// note in unison or octaves) and holds at least one note the diminished triad does not.
/// Every run is read as if its triad were B, D and F (root B), so one table serves every
/// transposition.
///
/// Runs only when DIM_FOLLOW_OUT names the report file; DIM_FOLLOW_CORPUS = the corpus folder.
/// </summary>
public class DiminishedTriadFollowProbe
{
    private static readonly string[] Names =
        { "B", "C", "C sharp", "D", "E flat", "E", "F", "F sharp", "G", "G sharp", "A", "B flat" };

    private sealed record Run(int Voices, string ModeFamily, string Position, string Beat, long Dur, int DegreeAboveFinal,
        string Follows, string FollowsMerged, string Group, bool Immediate, string RootMove, string FifthMove, string LowestMove,
        string Begins, string Ends, string Where = "");

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("DIM_FOLLOW_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("DIM_FOLLOW_CORPUS") ?? "";
        var runs = RunsOf(corpus.Length > 0 ? MeasuredCorpusByMode.Load(corpus) : new List<Movement>());

        var sb = new StringBuilder();
        sb.AppendLine("# What follows a diminished triad (measured 2026-11-25)");
        sb.AppendLine();
        sb.AppendLine("Every diminished triad is read as B, D and F (root B, tritone B against F). \"Follows\" = the first");
        sb.AppendLine("consonant sonority, beginning within a minim of the diminished triad's end, that holds a note the");
        sb.AppendLine("diminished triad does not.");
        sb.AppendLine();
        if (runs.Count > 0)
        {
            Section(sb, "Palestrina, all movements", runs);
            Section(sb, "Palestrina, four-voice movements", runs.Where(r => r.Voices == 4).ToList());
            foreach (string family in runs.Select(r => r.ModeFamily).Distinct().OrderBy(x => x))
                Brief(sb, "Palestrina, four-voice movements, " + family, runs.Where(r => r.Voices == 4 && r.ModeFamily == family).ToList());
        }
        // DIM_FOLLOW_SETS = label=path;label=path: the program's pieces, as SilentFrameProbe's
        // SILENT_FRAME_DUMP writes them (C156 fifth amendment).
        foreach (string part in (Environment.GetEnvironmentVariable("DIM_FOLLOW_SETS") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            var setRuns = RunsOf(TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()));
            Section(sb, "The program's pieces, " + part[..eq].Trim(), setRuns);
            // DIM_FOLLOW_LIST = a file's path (2026-11-26): every diminished triad of the sets,
            // one line each, for reading how the program makes and leaves them.
            if (Environment.GetEnvironmentVariable("DIM_FOLLOW_LIST") is { Length: > 0 } listPath)
                File.AppendAllLines(listPath, setRuns.Select(r =>
                    $"[{part[..eq].Trim()}] {r.Beat,-14} {r.Position,-6} len {r.Dur / (double)NoteValue.Tpq:0.##} | {r.Where} || B {r.RootMove}; F {r.FifthMove}; lowest {r.LowestMove}; then {r.FollowsMerged}"));
        }
        File.WriteAllText(outPath, sb.ToString());
    }

    private static List<Run> RunsOf(List<Movement> movements)
    {
        var runs = new List<Run>();
        foreach (var mov in movements)
        {
            MeasuredCorpusByMode.SetFinal(mov);
            mov.AssignVoicePositions();
            var slices = SonorityAnalyzer.BuildSlices(mov);
            int voices = mov.Voices.Count(v => v.Notes.Count > 0);
            int i = 0;
            while (i < slices.Count)
            {
                if (!(slices[i].IsTriad && slices[i].Quality == "dim")) { i++; continue; }
                int j = i;
                while (j + 1 < slices.Count && slices[j].ContiguousWith(slices[j + 1])
                       && slices[j + 1].IsTriad && slices[j + 1].Quality == "dim"
                       && slices[j + 1].RootPc == slices[i].RootPc) j++;
                runs.Add(Build(mov, voices, slices, i, j));
                i = j + 1;
            }
        }
        return runs;
    }

    private static Run Build(Movement mov, int voices, List<Slice> slices, int i, int j)
    {
        var first = slices[i];
        var last = slices[j];
        int root = first.RootPc;
        int Rel(int pitch) => ((pitch - root) % 12 + 12) % 12;
        long end = last.End;
        var own = new HashSet<int> { root, (root + 3) % 12, (root + 6) % 12 };

        Slice? follows = null;
        bool immediate = false;
        string none = "nothing consonant within a minim";
        for (int k = j + 1; k < slices.Count; k++)
        {
            if (!slices[k - 1].ContiguousWith(slices[k])) { none = "a silence"; break; }
            var s = slices[k];
            if (s.Start > end + NoteValue.Minim) break;
            bool consonant = s.Class is "T" or "D-imperfect" or "D-open" or "U";
            if (consonant && s.Pcs.Any(pc => !own.Contains(pc))) { follows = s; immediate = k == j + 1; break; }
        }
        if (follows is null && j + 1 >= slices.Count) none = "the movement's end";

        string name = none, merged = none, group = none, rootMove = "-", fifthMove = "-", lowestMove = "-";
        if (follows is not null)
        {
            if (follows.IsTriad)
            {
                string quality = follows.Quality switch { "maj" => "major", "min" => "minor", "dim" => "diminished", _ => "augmented" };
                string position = follows.Inversion switch { "root" => "root position", "first" => "first inversion", _ => "six-four" };
                merged = $"{Names[Rel(follows.RootPc)]} {quality} triad";
                name = $"{merged}, {position}";
                group = follows.Quality is "maj" or "min" ? "a complete major or minor triad" : "another diminished (or an augmented) triad";
            }
            else
            {
                var rel = follows.Pcs.Select(Rel).Distinct().ToList();
                int low = Rel(follows.Pitches[0]);
                name = merged = rel.Count == 1
                    ? $"{Names[rel[0]]} alone, in unison or octaves"
                    : $"{Names[low]} with {Names[rel.First(x => x != low)]} above it, two notes";
                group = follows.Class switch
                {
                    "D-imperfect" => "two notes a third or a sixth apart",
                    "D-open" => "two notes a fifth or a fourth apart",
                    _ => "one note, in unison or octaves",
                };
            }
            long tick = end - 1;
            rootMove = Move(mov, tick, root, follows.Start, 0);
            fifthMove = Move(mov, tick, (root + 6) % 12, follows.Start, 6);
            int lowestFrom = last.Pitches[0];
            lowestMove = Named(follows.Pitches[0] - lowestFrom, Rel(lowestFrom));
        }
        return new Run(voices, mov.ModeFamily, first.Inversion, mov.BeatStrengthAt(first.Start), end - first.Start,
            ((root - mov.FinalPc) % 12 + 12) % 12, name, merged, group, immediate, rootMove, fifthMove, lowestMove,
            Parts(mov, first.Start, n => n.OnTick == first.Start, "struck", "held", Rel),
            Parts(mov, end - 1, n => n.OffTick == end, "ends", "sounds on", Rel),
            $"{mov.Name}, crotchet {first.Start / (double)NoteValue.Tpq:0.##}: " + string.Join(" | ", mov.Voices.Select(v =>
            {
                // Each voice: the note before, the note sounding where the triad begins (* = struck
                // there), the note after it; in the triad's own letters where it belongs to it.
                if (v.NoteAt(first.Start) is not { } n) return "rest";
                string Letter(int pitch) => Rel(pitch) switch { 0 => "B", 3 => "D", 6 => "F", _ => "x" } + pitch;
                var before = v.NoteAt(n.OnTick - 1);
                var after = v.NoteAt(n.OffTick);
                return (before is null ? "-" : (n.Pitch - before.Pitch).ToString("+0;-0;0")) + " " + Letter(n.Pitch)
                    + (n.OnTick == first.Start ? "*" : "") + $"({(n.OffTick - first.Start) / (double)NoteValue.Tpq:0.##})"
                    + " " + (after is null ? "-" : (after.Pitch - n.Pitch).ToString("+0;-0;0"));
            })));
    }

    /// <summary>2026-11-26: which of the triad's notes (read as B, D and F) are struck where it
    /// begins and which are held into it; which end where it ends and which sound on.</summary>
    private static string Parts(Movement mov, long tick, Func<CorpusNote, bool> first, string firstWord, string otherWord, Func<int, int> rel)
    {
        var a = new SortedSet<string>(StringComparer.Ordinal);
        var b = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var v in mov.Voices)
        {
            if (v.NoteAt(tick) is not { } n) continue;
            string note = rel(n.Pitch) switch { 0 => "B", 3 => "D", _ => "F" };
            (first(n) ? a : b).Add(note);
        }
        return (a.Count > 0 ? $"{string.Join(", ", a)} {firstWord}" : $"none {firstWord}")
            + (b.Count > 0 ? $"; {string.Join(", ", b)} {otherWord}" : "");
    }

    /// <summary>Where the lowest voice carrying this pitch class at the run's end stands when
    /// the following sonority begins.</summary>
    private static string Move(Movement mov, long tick, int pc, long at, int relFrom)
    {
        VoicePart? voice = null;
        CorpusNote? note = null;
        foreach (var v in mov.Voices)
        {
            var n = v.NoteAt(tick);
            if (n == null || ((n.Pitch % 12) + 12) % 12 != pc) continue;
            if (note == null || n.Pitch < note.Pitch) { voice = v; note = n; }
        }
        if (voice is null || note is null) return "-";
        var then = voice.NoteAt(at);
        return then is null ? "rests" : Named(then.Pitch - note.Pitch, relFrom);
    }

    private static string Named(int semitones, int relFrom)
    {
        if (semitones == 0) return $"stays on {Names[relFrom]}";
        string size = Math.Abs(semitones) switch { 1 => "a semitone", 2 => "a tone", 3 or 4 => "a third", _ => "by leap" };
        return $"{(semitones > 0 ? "up" : "down")} {size} to {Names[((relFrom + semitones) % 12 + 12) % 12]}";
    }

    private static void Section(StringBuilder sb, string label, List<Run> runs)
    {
        sb.AppendLine($"## {label}: {runs.Count} diminished triads");
        sb.AppendLine();
        if (runs.Count == 0) return;
        Tally(sb, "Position of the diminished triad", runs, r => Position(r.Position), 5);
        Tally(sb, "What kind of sonority follows", runs, r => r.Group, 8);
        sb.AppendLine($"The following sonority begins at once (no dissonance between): {Pct(runs.Count(r => r.Immediate), runs.Count)}");
        sb.AppendLine();
        Tally(sb, "Which sonority follows (positions merged)", runs, r => r.FollowsMerged, 16);
        Tally(sb, "Which sonority follows (with position)", runs, r => r.Follows, 16);
        var arrived = runs.Where(r => r.RootMove != "-").ToList();
        Tally(sb, "Where the B goes (the triad's root)", arrived, r => r.RootMove, 8);
        Tally(sb, "Where the F goes (the triad's fifth)", arrived, r => r.FifthMove, 8);
        Tally(sb, "The two together: B / F", arrived, r => r.RootMove + " / " + r.FifthMove, 12);
        Tally(sb, "Where the lowest sounding note goes", arrived, r => r.LowestMove, 8);
        Tally(sb, "How it begins: its notes struck there, its notes held into it", runs, r => r.Begins, 12);
        Tally(sb, "How it ends: its notes that end there, its notes that sound on", runs, r => r.Ends, 12);
        Tally(sb, "On which minim it begins", runs, r => r.Beat switch { "strong-quarter" => "a strong minim", "weak-quarter" => "a weak minim", _ => "between minims" }, 3);
        foreach (string position in new[] { "first", "root", "second" })
        {
            var part = runs.Where(r => r.Position == position).ToList();
            if (part.Count == 0) continue;
            var lengths = part.Select(r => r.Dur / (double)NoteValue.Tpq).OrderBy(x => x).ToList();
            sb.AppendLine($"### {Position(position)}: {part.Count} ({Pct(part.Count, runs.Count)})");
            sb.AppendLine();
            sb.AppendLine($"Median length {lengths[lengths.Count / 2]:0.##} crotchets; begins on a strong minim {Pct(part.Count(r => r.Beat == "strong-quarter"), part.Count)}, "
                + $"on a weak minim {Pct(part.Count(r => r.Beat == "weak-quarter"), part.Count)}, between minims {Pct(part.Count(r => r.Beat == "off-quarter"), part.Count)}.");
            sb.AppendLine();
            Tally(sb, "Which sonority follows", part, r => r.Follows, 8);
            var partArrived = part.Where(r => r.RootMove != "-").ToList();
            Tally(sb, "The two together: B / F", partArrived, r => r.RootMove + " / " + r.FifthMove, 8);
            Tally(sb, "Where the lowest sounding note goes", partArrived, r => r.LowestMove, 6);
        }
        foreach (var degree in runs.GroupBy(r => r.DegreeAboveFinal).Where(g => g.Count() * 20 >= runs.Count).OrderByDescending(g => g.Count()))
        {
            sb.AppendLine($"### Root {degree.Key} semitones above the movement's final: {degree.Count()} ({Pct(degree.Count(), runs.Count)})");
            sb.AppendLine();
            Tally(sb, "Which sonority follows (positions merged)", degree.ToList(), r => r.FollowsMerged, 6);
        }
    }

    private static void Brief(StringBuilder sb, string label, List<Run> runs)
    {
        sb.AppendLine($"## {label}: {runs.Count} diminished triads");
        sb.AppendLine();
        if (runs.Count == 0) return;
        Tally(sb, "Which sonority follows (positions merged)", runs, r => r.FollowsMerged, 8);
        Tally(sb, "The two together: B / F", runs.Where(r => r.RootMove != "-").ToList(), r => r.RootMove + " / " + r.FifthMove, 6);
    }

    private static string Position(string inversion)
        => inversion switch { "first" => "first inversion (D lowest)", "root" => "root position (B lowest)", _ => "six-four (F lowest)" };

    private static string Pct(int part, int whole) => whole == 0 ? "n/a" : $"{100.0 * part / whole:0.0}%";

    private static void Tally(StringBuilder sb, string title, List<Run> runs, Func<Run, string> key, int rows)
    {
        sb.AppendLine($"**{title}** (of {runs.Count})");
        sb.AppendLine();
        sb.AppendLine("| | Count | Share |");
        sb.AppendLine("|---|---|---|");
        var groups = runs.GroupBy(key).OrderByDescending(g => g.Count()).ToList();
        foreach (var g in groups.Take(rows))
            sb.AppendLine($"| {g.Key} | {g.Count()} | {Pct(g.Count(), runs.Count)} |");
        int rest = groups.Skip(rows).Sum(g => g.Count());
        if (rest > 0) sb.AppendLine($"| every other ({groups.Count - rows} kinds) | {rest} | {Pct(rest, runs.Count)} |");
        sb.AppendLine();
    }
}
