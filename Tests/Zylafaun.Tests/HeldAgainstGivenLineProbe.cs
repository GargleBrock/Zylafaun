using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (2026-11-29, counterpoint thread, his question "is it worthwhile
/// looking into creating such plans?", meaning plans of the voices made ahead against the known
/// cantus firmus): WHAT A GIVEN LINE ALLOWS TO BE HELD AGAINST IT, whatever the search or a plan
/// does. One voice is taken as the given line. At every point of the minim grid where it sounds,
/// for a note held a minim and for a note held a semibreve from that point: which pitch classes
/// could be held against it. A pitch class can be held where it is consonant with the line's note
/// sounding at the start and with every note the line strikes under the hold, except a note the
/// chant-passing rule licenses (a crotchet or shorter struck off the minim grid, reached and left
/// by step, as a passing note or a lower neighbour). Consonant = not a second, a seventh or a
/// tritone, by pitch class (a fourth counts as consonant: it is one between upper voices). The
/// suspension licence is not counted (a held note made a suspension by the line's strike, which
/// must then step down), so the shares are somewhat below what the rules allow in full.
/// In Palestrina's movements every voice is the given line in turn; in the program's pieces the
/// given line is the voice named "Cantus voice". The pitch classes tried are those that make at
/// least 3% of the movement's notes. HELD_AGAINST_OUT = the report (the probe runs only when it
/// is set); HELD_AGAINST_CORPUS = the corpus folder (four-voice movements); HELD_AGAINST_SETS =
/// label=path;label=path, pieces as SilentFrameProbe's SILENT_FRAME_DUMP writes them.
/// </summary>
public class HeldAgainstGivenLineProbe
{
    private const long S = NoteValue.Semibreve;
    private const long M = NoteValue.Minim;
    private const long C = NoteValue.Semiminim;
    private const string Chant = "Cantus voice";

    private static int Pc(int v) => ((v % 12) + 12) % 12;
    private static bool Clash(int a, int b) => Pc(a - b) is 1 or 2 or 6 or 10 or 11;

    [Fact]
    public void Measure()
    {
        string outPath = Environment.GetEnvironmentVariable("HELD_AGAINST_OUT") ?? "";
        if (outPath.Length == 0) return;
        string corpus = Environment.GetEnvironmentVariable("HELD_AGAINST_CORPUS") ?? "";
        string sets = Environment.GetEnvironmentVariable("HELD_AGAINST_SETS") ?? "";

        var columns = new List<(string Label, CadentialTritoneProbe.Column Figures)>();
        if (corpus.Length > 0)
        {
            var his = MeasuredCorpusByMode.Load(corpus)
                .Where(m => m.Voices.Count(v => v.Notes.Count > 0) == 4).ToList();
            columns.Add(("Palestrina, each voice in turn", Figures(his, everyVoice: true)));
        }
        foreach (string part in sets.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            int eq = part.IndexOf('=');
            columns.Add((part[..eq].Trim(), Figures(TextureAndTriadMeasureProbe.ReadSet(part[(eq + 1)..].Trim()), everyVoice: false)));
        }
        const string heading =
            "# What a given line allows to be held against it: Palestrina's voices and the program's chants\n\n"
            + "Written by `HeldAgainstGivenLineProbe`. One voice is the given line (in Palestrina's movements\n"
            + "every voice in turn; in the program's pieces the cantus firmus). A place is a point of the\n"
            + "minim grid where the given line sounds. A pitch class CAN BE HELD from a place for a length\n"
            + "where it is consonant with the line's note at the start and with every note the line strikes\n"
            + "under the hold, except a crotchet struck off the minim grid that comes and goes by step as a\n"
            + "passing note or a lower neighbour. The suspension licence is not counted. Each deviation is\n"
            + "the column's figure against the first column's, in percent of the first column's.";
        File.WriteAllText(outPath, CadentialTritoneProbe.Report(columns, heading));
    }

    private static CadentialTritoneProbe.Column Figures(List<Movement> movements, bool everyVoice)
    {
        int lines = 0;
        long notes = 0, crotchets = 0, crotchetsOnGrid = 0, crotchetsByStep = 0, crotchetsLicensable = 0, moves = 0, leaps = 0;
        long noteTime = 0;
        // [0] a minim, [1] a semibreve
        var places = new long[2]; var some = new long[2]; var pair = new long[2]; var triad = new long[2]; var held = new long[2];
        var ownHeld = new long[2];

        foreach (var mov in movements)
        {
            var voices = mov.Voices.Where(v => v.Notes.Count > 0).ToList();
            if (voices.Count == 0) continue;
            // The pitch classes tried: those making at least 3% of the movement's notes.
            var byPc = new int[12];
            int all = 0;
            foreach (var v in voices) foreach (var n in v.Notes) { byPc[Pc(n.Pitch)]++; all++; }
            var tried = Enumerable.Range(0, 12).Where(pc => byPc[pc] * 100 >= all * 3).ToArray();

            foreach (var line in voices)
            {
                if (!everyVoice && line.Name != Chant) continue;
                lines++;
                var ln = line.Notes;
                for (int i = 0; i < ln.Count; i++)
                {
                    var n = ln[i];
                    notes++; noteTime += n.Dur;
                    bool fromBefore = i > 0 && ln[i - 1].OffTick == n.OnTick;
                    if (fromBefore)
                    {
                        moves++;
                        if (Math.Abs(n.Pitch - ln[i - 1].Pitch) > 2) leaps++;
                    }
                    if (n.Dur > C) continue;
                    crotchets++;
                    if (n.OnTick % M == 0) crotchetsOnGrid++;
                    bool byStep = fromBefore && i + 1 < ln.Count && ln[i + 1].OnTick == n.OffTick
                        && Math.Abs(n.Pitch - ln[i - 1].Pitch) is 1 or 2 && Math.Abs(ln[i + 1].Pitch - n.Pitch) is 1 or 2;
                    if (byStep) crotchetsByStep++;
                    if (Licensable(ln, i)) crotchetsLicensable++;
                }

                long first = ln[0].OnTick, last = ln[^1].OffTick;
                for (long t = first - first % M + (first % M == 0 ? 0 : M); t < last; t += M)
                {
                    int at = CadentialTritoneProbe.IndexAt(line, t);
                    if (at < 0) continue;
                    for (int k = 0; k < 2; k++)
                    {
                        long end = t + (k == 0 ? M : S);
                        var can = new List<int>(7);
                        foreach (int pc in tried)
                        {
                            if (Clash(pc, ln[at].Pitch)) continue;
                            bool ok = true;
                            for (int j = at + 1; j < ln.Count && ln[j].OnTick < end && ok; j++)
                                if (Clash(pc, ln[j].Pitch) && !Licensable(ln, j)) ok = false;
                            if (ok) can.Add(pc);
                        }
                        places[k]++;
                        held[k] += can.Count;
                        if (can.Count > 0) some[k]++;
                        if (can.Contains(Pc(ln[at].Pitch))) ownHeld[k]++;
                        bool anyPair = false, anyTriad = false;
                        for (int a = 0; a < can.Count && !anyPair; a++)
                            for (int b = a + 1; b < can.Count && !anyPair; b++)
                                if (!Clash(can[a], can[b])) anyPair = true;
                        foreach (int root in can)
                            if (can.Contains((root + 7) % 12) && (can.Contains((root + 3) % 12) || can.Contains((root + 4) % 12)))
                            { anyTriad = true; break; }
                        if (anyPair) pair[k]++;
                        if (anyTriad) triad[k]++;
                    }
                }
            }
        }

        static double Share(long part, long whole) => whole == 0 ? double.NaN : 100.0 * part / whole;
        var c = new CadentialTritoneProbe.Column();
        const string s1 = "The given lines";
        c.Set(s1, "Given lines read", lines, "");
        c.Set(s1, "Notes of a crotchet or shorter, share of the line's notes", Share(crotchets, notes), "%");
        c.Set(s1, "Of those, struck on the minim grid", Share(crotchetsOnGrid, crotchets), "%");
        c.Set(s1, "Of those, reached and left by step", Share(crotchetsByStep, crotchets), "%");
        c.Set(s1, "Of those, such that a dissonance against a held note is licensed (off the grid, a passing note or a lower neighbour)", Share(crotchetsLicensable, crotchets), "%");
        c.Set(s1, "Moves from note to note that are leaps (a third or more)", Share(leaps, moves), "%");
        c.Set(s1, "Mean length of a note in crotchets", notes == 0 ? double.NaN : noteTime / (double)notes / C, "");
        string[] names = { "a minim", "a semibreve" };
        for (int k = 0; k < 2; k++)
        {
            string s = $"A note held {names[k]} from a place of the minim grid";
            c.Set(s, "Places read", places[k], "");
            c.Set(s, "Some pitch class can be held", Share(some[k], places[k]), "%");
            c.Set(s, "Two different pitch classes, consonant with each other, can both be held", Share(pair[k], places[k]), "%");
            c.Set(s, "A complete major or minor triad can be held", Share(triad[k], places[k]), "%");
            c.Set(s, "The line's own pitch class at the start can be held (an octave or unison with it)", Share(ownHeld[k], places[k]), "%");
            c.Set(s, "Pitch classes that can be held, mean", places[k] == 0 ? double.NaN : held[k] / (double)places[k], "");
        }
        return c;
    }

    /// <summary>The chant-passing rule's licence for the line's note <paramref name="i"/> struck
    /// dissonant under a held note: a crotchet or shorter, off the minim grid, reached from the
    /// note before and left to the note after without a rest, both by step, as a passing note
    /// (the same direction) or a lower neighbour (down, then up).</summary>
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
