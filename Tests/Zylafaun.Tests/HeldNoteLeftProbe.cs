using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (2026-11-30, counterpoint thread, ruling C162: what a held note
/// owes when another voice moves under it). In Palestrina's four-voice movements, for every
/// note of a minim or longer (THE HELD NOTE) and every other voice (THE MOVING VOICE) that
/// strikes at least one note while it sounds: what the moving voice struck against it, and how
/// the held note's voice goes on when the held note ends.
/// <para>A struck note is DISSONANT with the held note where the two make a second, a seventh
/// or a tritone, or a fourth whose lower note is the lowest note sounding. The held note is
/// put in ONE class by the dissonant notes the moving voice strikes under it, the first of
/// these that applies: one on the bar's start (a semibreve bar); one on the bar's middle; one
/// that is neither of those and is not a passing note or lower neighbour; only passing notes
/// and lower neighbours (a crotchet or shorter, off the minim grid, reached and left by step);
/// none. HELD_LEFT_OUT = the report (the probe runs only when it is set); HELD_LEFT_CORPUS =
/// the corpus folder.</para>
/// </summary>
public class HeldNoteLeftProbe
{
    private const long S = NoteValue.Semibreve;
    private const long M = NoteValue.Minim;
    private const long C = NoteValue.Semiminim;

    private static int Pc(int v) => ((v % 12) + 12) % 12;
    private static bool Clash(int a, int b) => Pc(a - b) is 1 or 2 or 6 or 10 or 11;

    private static readonly string[] Classes =
    {
        "The moving voice strikes a dissonance under it on the bar's start",
        "The moving voice strikes a dissonance under it on the bar's middle",
        "The moving voice strikes another dissonance under it that is no passing note or lower neighbour",
        "The moving voice's only dissonances under it are passing notes and lower neighbours",
        "The moving voice strikes no dissonance under it",
    };

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("HELD_LEFT_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("HELD_LEFT_CORPUS") ?? "";
        // 2026-12-01: HELD_LEFT_MOVER=given-line reads only his movements with a given line
        // (CantusFirmusVoiceProbe.GivenLineOf) and only the given line as the moving voice;
        // HELD_LEFT_VOICES=any takes movements of any number of voices (four only otherwise).
        bool givenLineOnly = Environment.GetEnvironmentVariable("HELD_LEFT_MOVER") == "given-line";
        bool anyVoices = Environment.GetEnvironmentVariable("HELD_LEFT_VOICES") == "any";
        var movements = MeasuredCorpusByMode.Load(corpus)
            .Where(m => anyVoices || m.Voices.Count(v => v.Notes.Count > 0) == 4)
            .Where(m => !givenLineOnly || CantusFirmusVoiceProbe.GivenLineOf(m) is not null).ToList();

        // HELD_LEFT_SETS = label=path;label=path (2026-12-01), pieces as SilentFrameProbe's
        // SILENT_FRAME_DUMP writes them: a column for each set, the chant (the voice named
        // "Cantus voice") the moving voice; a piece where no chant sounds is not read.
        var columns = new List<(string, CadentialTritoneProbe.Column)>
        {
            ("Palestrina", Figures(movements, givenLineOnly ? CantusFirmusVoiceProbe.GivenLineOf : null)),
        };
        foreach (string part in (Environment.GetEnvironmentVariable("HELD_LEFT_SETS") ?? "")
                     .Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            var pieces = TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim())
                .Where(m => m.Voices.Any(v => v.Name == "Cantus voice" && v.Notes.Count > 0)).ToList();
            columns.Add(($"{part[..eq].Trim()} ({pieces.Count} pieces)",
                Figures(pieces, m => m.Voices.First(v => v.Name == "Cantus voice"))));
        }
        string heading =
            "# How a voice leaves a note that another voice has moved under: Palestrina's "
            + (anyVoices ? "movements of any number of voices" : "four-voice movements")
            + (givenLineOnly ? $", only those with a given line ({movements.Count}), the given line the moving voice" : "") + "\n\n"
            + "Written by `HeldNoteLeftProbe`. The held note is a note of a minim or longer; the moving voice\n"
            + "is another voice that strikes at least one note while it sounds. A struck note is dissonant\n"
            + "with the held note where the two make a second, a seventh or a tritone, or a fourth whose\n"
            + "lower note is the lowest note sounding. A passing note or lower neighbour is a crotchet or\n"
            + "shorter, off the minim grid, reached and left by step. A bar is a semibreve. In the program's\n"
            + "columns the moving voice is the chant. Each deviation is the column's figure against the\n"
            + "first column's, in percent of the first column's.";
        File.WriteAllText(outPath, CadentialTritoneProbe.Report(columns, heading));
    }

    /// <summary>The figures of one column. <paramref name="moverOf"/> names the one voice read
    /// as the moving voice in each movement; null = every voice in turn.</summary>
    private static CadentialTritoneProbe.Column Figures(List<Movement> movements, Func<Movement, VoicePart?>? moverOf)
    {
        var exits = new Dictionary<string, int>[Classes.Length];
        var held = new int[Classes.Length];
        var dissonanceLasts = new Dictionary<string, int>[Classes.Length];
        for (int i = 0; i < Classes.Length; i++) { exits[i] = new(); dissonanceLasts[i] = new(); }
        var middleHeld = new int[MiddleShapes.Length];
        var middleExits = new Dictionary<string, int>[MiddleShapes.Length];
        for (int i = 0; i < MiddleShapes.Length; i++) middleExits[i] = new();
        var whenHeld = new int[MiddleWhen.Length];
        var whenExits = new Dictionary<string, int>[MiddleWhen.Length];
        for (int i = 0; i < MiddleWhen.Length; i++) whenExits[i] = new();

        foreach (var mov in movements)
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            var givenLine = moverOf?.Invoke(mov);
            if (moverOf is not null && givenLine is null) continue;
            foreach (var holder in voices)
                for (int i = 0; i < holder.Notes.Count; i++)
                {
                    var n = holder.Notes[i];
                    if (n.Dur < M) continue;
                    string exit = i + 1 >= holder.Notes.Count || holder.Notes[i + 1].OnTick != n.OffTick
                        ? "rests"
                        : (holder.Notes[i + 1].Pitch - n.Pitch) switch
                        {
                            0 => "repeats the note",
                            -1 or -2 => "steps down",
                            1 or 2 => "steps up",
                            -3 or -4 => "falls a third",
                            3 or 4 => "rises a third",
                            < 0 => "leaps down by more",
                            _ => "leaps up by more",
                        };
                    foreach (var mover in voices)
                    {
                        if (ReferenceEquals(mover, holder)) continue;
                        if (givenLine is not null && !ReferenceEquals(mover, givenLine)) continue;
                        int cls = -1;
                        long lastDissonantOn = -1;
                        int firstMiddle = -1;
                        var mn = mover.Notes;
                        for (int j = 0; j < mn.Count && mn[j].OnTick < n.OffTick; j++)
                        {
                            var s = mn[j];
                            if (s.OnTick <= n.OnTick) continue;
                            if (cls < 0) cls = 4;
                            int lowest = Math.Min(n.Pitch, s.Pitch);
                            foreach (var other in voices)
                            {
                                int at = CadentialTritoneProbe.IndexAt(other, s.OnTick);
                                if (at >= 0) lowest = Math.Min(lowest, other.Notes[at].Pitch);
                            }
                            int hi = Math.Max(n.Pitch, s.Pitch), lo = Math.Min(n.Pitch, s.Pitch);
                            if (!(Clash(n.Pitch, s.Pitch) || ((hi - lo) % 12 == 5 && lo == lowest))) continue;
                            int kind = s.OnTick % S == 0 ? 0 : s.OnTick % S == M ? 1 : Licensable(mn, j) ? 3 : 2;
                            if (kind == 1 && firstMiddle < 0) firstMiddle = j;
                            if (kind < cls) { cls = kind; lastDissonantOn = s.OnTick; }
                            else if (kind == cls) lastDissonantOn = s.OnTick;
                        }
                        if (cls < 0) continue;   // the moving voice strikes nothing under the held note
                        held[cls]++;
                        exits[cls][exit] = exits[cls].GetValueOrDefault(exit) + 1;
                        if (cls == 1)
                        {
                            // 2026-11-30 later evening: the bar's middle, split by what the
                            // moving voice's first dissonant note there is, and by when the
                            // held note ends against it.
                            var d = mn[firstMiddle];
                            int shape = MiddleShape(mn, firstMiddle);
                            middleHeld[shape]++;
                            middleExits[shape][exit] = middleExits[shape].GetValueOrDefault(exit) + 1;
                            int when = n.OffTick < d.OffTick ? 0 : n.OffTick == d.OffTick ? 1 : 2;
                            whenHeld[when]++;
                            whenExits[when][exit] = whenExits[when].GetValueOrDefault(exit) + 1;
                        }
                        if (cls <= 1)
                        {
                            long left = n.OffTick - lastDissonantOn;
                            string lasts = left <= C ? "a crotchet or less" : left <= M ? "up to a minim"
                                : left <= S ? "up to a semibreve" : "longer";
                            dissonanceLasts[cls][lasts] = dissonanceLasts[cls].GetValueOrDefault(lasts) + 1;
                        }
                    }
                }
        }

        var c = new CadentialTritoneProbe.Column();
        const string s0 = "Held notes (a minim or longer) under which another voice strikes, by what that voice strikes";
        int all = held.Sum();
        c.Set(s0, "Held notes read, each with each voice that strikes under it", all, "");
        for (int i = 0; i < Classes.Length; i++)
            c.Set(s0, Classes[i], all == 0 ? double.NaN : 100.0 * held[i] / all, "%");
        for (int i = 0; i < Classes.Length; i++)
        {
            string s = "How the held note's voice goes on. " + Classes[i];
            c.Set(s, "Held notes", held[i], "");
            c.Shares(s, exits[i], held[i]);
        }
        for (int i = 0; i <= 1; i++)
        {
            string s = "How long the held note sounds on from the dissonance. " + Classes[i];
            c.Shares(s, dissonanceLasts[i], held[i]);
        }
        const string m0 = "On the bar's middle: what the moving voice's first dissonant note there is";
        for (int i = 0; i < MiddleShapes.Length; i++)
            c.Set(m0, MiddleShapes[i], held[1] == 0 ? double.NaN : 100.0 * middleHeld[i] / held[1], "%");
        for (int i = 0; i < MiddleShapes.Length; i++)
        {
            string s = "On the bar's middle, how the held note's voice goes on, where the moving voice's note is " + MiddleShapes[i];
            c.Set(s, "Held notes", middleHeld[i], "");
            c.Shares(s, middleExits[i], middleHeld[i]);
        }
        const string w0 = "On the bar's middle: when the held note ends against that dissonant note";
        for (int i = 0; i < MiddleWhen.Length; i++)
            c.Set(w0, MiddleWhen[i], held[1] == 0 ? double.NaN : 100.0 * whenHeld[i] / held[1], "%");
        for (int i = 0; i < MiddleWhen.Length; i++)
        {
            string s = "On the bar's middle, how the held note's voice goes on, where " + MiddleWhen[i];
            c.Set(s, "Held notes", whenHeld[i], "");
            c.Shares(s, whenExits[i], whenHeld[i]);
        }
        return c;
    }

    private static readonly string[] MiddleShapes =
    {
        "a minim passing note (reached and left by step, one way)",
        "a minim neighbour (reached and left by step, turning back)",
        "shorter than a minim, passing downward",
        "shorter than a minim, passing upward",
        "shorter than a minim, a neighbour",
        "longer than a minim, reached and left by step",
        "longer than a minim, reached or left otherwise",
        "a minim or shorter, reached or left by leap, or after a rest",
    };

    private static readonly string[] MiddleWhen =
    {
        "the held note ends while the dissonant note still sounds",
        "the held note ends with the dissonant note",
        "the held note sounds on after the dissonant note",
    };

    private static int MiddleShape(List<CorpusNote> ln, int j)
    {
        var s = ln[j];
        bool joinedBefore = j > 0 && ln[j - 1].OffTick == s.OnTick;
        bool joinedAfter = j + 1 < ln.Count && ln[j + 1].OnTick == s.OffTick;
        int entry = joinedBefore ? s.Pitch - ln[j - 1].Pitch : 0;
        int exit = joinedAfter ? ln[j + 1].Pitch - s.Pitch : 0;
        bool steps = Math.Abs(entry) is 1 or 2 && Math.Abs(exit) is 1 or 2;
        bool passing = steps && Math.Sign(entry) == Math.Sign(exit);
        if (s.Dur > M) return steps ? 5 : 6;
        if (!steps) return 7;
        if (s.Dur == M) return passing ? 0 : 1;
        return passing ? (entry < 0 ? 2 : 3) : 4;
    }

    private static bool Licensable(List<CorpusNote> ln, int i)
    {
        var n = ln[i];
        if (n.Dur > C || n.OnTick % M == 0) return false;
        if (i == 0 || ln[i - 1].OffTick != n.OnTick) return false;
        if (i + 1 >= ln.Count || ln[i + 1].OnTick != n.OffTick) return false;
        int entry = n.Pitch - ln[i - 1].Pitch, exit = ln[i + 1].Pitch - n.Pitch;
        if (Math.Abs(entry) is not (1 or 2) || Math.Abs(exit) is not (1 or 2)) return false;
        return Math.Sign(entry) == Math.Sign(exit) || (entry < 0 && exit > 0);
    }
}
