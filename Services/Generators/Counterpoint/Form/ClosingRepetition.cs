using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Form;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C200 (2026-12-23): THE CLOSING PASSAGE SUNG AGAIN.
//
// Scholars: "a close is often broadened by repetitions" (Just, in Orlando di Lasso in der
// Musikgeschichte, Munich 1996, p. 122; also pp. 128-129). Measured in Lassus's four-voice
// pieces: 8 of 21 motets and songs repeat a passage of 3.5 to 23 semibreves in their second
// half, note for note, in the same voices, at the same pitch. In five and more voices he
// exchanges equal voices at the repetition; in four voices he does not.
//
// The finished piece's last passage is composed once and stands twice. Nothing in it is
// composed anew, so its counterpoint is as it was; only the join is judged here: from the
// last sonority to the first notes of the passage.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Finds the passage at the end of a finished piece that can be sung again, and
/// writes it a second time after the first.</summary>
public static class ClosingRepetition
{
    /// <summary>The shortest and the longest passage repeated, in semibreves.</summary>
    public const int LeastSemibreves = 3, MostSemibreves = 12;

    /// <summary>The passage from <paramref name="From"/> to the end stands again from
    /// <paramref name="Again"/>; the first time its last sonority ends at
    /// <paramref name="Again"/>. All in chronons.</summary>
    public readonly record struct Passage(long From, long Again)
    {
        /// <summary>How much later the second statement stands, and how much longer the
        /// piece grows.</summary>
        public long Later => Again - From;
    }

    /// <summary>Whether this seed's piece has its closing passage sung again, at the
    /// style's share.</summary>
    public static bool DrawnFor(long seed, double share)
        => share > 0 && (share >= 1 || new Random(unchecked((int)(seed ^ (seed >> 32)) ^ 0x4C20)).NextDouble() < share);

    /// <summary>The best place to begin the passage; null where no place fits. A passage
    /// begins where no voice holds a note over from before, and best where the voices
    /// breathe or a phrase of the plan begins.</summary>
    public static Passage? Find(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<long> phraseStarts,
        IReadOnlyCollection<int> modePitchClasses, long semibreve)
    {
        var sung = voices.Where(v => v.Count > 0).ToList();
        if (sung.Count < 2) return null;
        long end = sung.Max(v => v.Max(e => e.StartChronons + e.LengthChronons));
        // The last sonority: from where the last voice reaches its last note.
        long last = sung.Max(v => v[^1].StartChronons);
        if (sung.Any(v => v[^1].StartChronons + v[^1].LengthChronons < end)) return null;
        long minim = semibreve / 2;

        Passage? best = null;
        double bestScore = double.NegativeInfinity;
        for (long from = (last - MostSemibreves * semibreve + minim - 1) / minim * minim;
             from <= last - LeastSemibreves * semibreve; from += minim)
        {
            if (from <= 0) continue;
            if (sung.Any(v => v.Any(e => e.StartChronons < from && e.StartChronons + e.LengthChronons > from))) continue;
            var first = sung.Select(v => Starting(v, from)).ToList();
            if (first.Count(f => f is not null) < 2) continue;

            long again = from;
            while (again < last + minim) again += semibreve;
            if (!Joins(sung, first, modePitchClasses)) continue;

            double breath = sung.Average(v => BreathBefore(v, from, semibreve));
            double length = (last - from) / (double)semibreve;
            double score = breath - 0.08 * Math.Abs(length - 6)
                + (from % semibreve == 0 ? 0.15 : 0)
                + (phraseStarts.Any(p => Math.Abs(p - from) <= minim) ? 0.3 : 0);
            if (score > bestScore) { bestScore = score; best = new Passage(from, again); }
        }
        return best;
    }

    /// <summary>A line of the piece with the passage standing twice: the notes up to the
    /// second statement (those of the last sonority shortened to end there), then the
    /// passage's notes again. <paramref name="phraseAgain"/> is the number the second
    /// statement's phrase has among the piece's phrases, from 1.</summary>
    public static List<VoiceEvent> Repeat(IReadOnlyList<VoiceEvent> line, Passage passage, int phraseAgain = 0)
    {
        var made = new List<VoiceEvent>(line.Count + 32);
        foreach (var e in line)
        {
            if (e.StartChronons >= passage.Again) continue;
            long end = Math.Min(e.StartChronons + e.LengthChronons, passage.Again);
            made.Add(Placed(e, e.StartChronons, end - e.StartChronons, 0));
        }
        foreach (var e in line)
        {
            long end = e.StartChronons + e.LengthChronons;
            if (end <= passage.From) continue;
            long start = Math.Max(e.StartChronons, passage.From);
            made.Add(Placed(e, start + passage.Later, end - start, phraseAgain));
        }
        return made;
    }

    private static VoiceEvent Placed(VoiceEvent e, long start, long length, int phrase)
    {
        if (start == e.StartChronons && length == e.LengthChronons && phrase == 0) return e;
        return e with
        {
            StartChronons = start,
            LengthChronons = length,
            Annotation = e.Annotation is not { } record ? null : record with
            {
                GeneratedStartChronons = start,
                GeneratedLengthChronons = length,
                Phrase = phrase > 0 && record.Phrase > 0 ? phrase : record.Phrase,
            },
        };
    }

    private static int? Starting(IReadOnlyList<VoiceEvent> voice, long at)
    {
        foreach (var e in voice) if (e.StartChronons == at) return e.Pitch;
        return null;
    }

    /// <summary>1 where the voice rests before the place, less where it holds a long note.</summary>
    private static double BreathBefore(IReadOnlyList<VoiceEvent> voice, long at, long semibreve)
    {
        VoiceEvent? before = null;
        foreach (var e in voice) { if (e.StartChronons >= at) break; before = e; }
        if (before is not { } b || b.StartChronons + b.LengthChronons < at) return 1;
        return b.LengthChronons >= semibreve ? 0.7 : b.LengthChronons >= semibreve / 2 ? 0.4 : 0;
    }

    /// <summary>The join: each voice moves by an interval it may sing, no two voices move in
    /// parallel fifths, octaves or unisons, the outer voices do not leap in one direction
    /// into one, and no raised note of the last sonority meets its natural note.</summary>
    private static bool Joins(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<int?> first, IReadOnlyCollection<int> mode)
    {
        int n = voices.Count;
        var closing = voices.Select(v => v[^1].Pitch).ToArray();
        for (int i = 0; i < n; i++)
        {
            if (first[i] is not { } to) continue;
            int move = Math.Abs(to - closing[i]);
            if (move is 6 or 9 or 10 or 11 || move > 12) return false;
        }
        foreach (int tone in closing)
        {
            int pc = Mod12(tone);
            if (mode.Count == 0 || mode.Contains(pc)) continue;
            int natural = pc is 1 or 6 or 8 ? pc - 1 : pc + 1;
            if (first.Any(f => f is { } to && Mod12(to) == natural)) return false;
        }
        int lowest = 0, highest = 0;
        for (int i = 1; i < n; i++)
        {
            if (closing[i] < closing[lowest]) lowest = i;
            if (closing[i] > closing[highest]) highest = i;
        }
        for (int i = 0; i < n; i++)
            for (int j = i + 1; j < n; j++)
            {
                if (first[i] is not { } a || first[j] is not { } b) continue;
                int moveA = a - closing[i], moveB = b - closing[j];
                if (moveA == 0 || moveB == 0) continue;
                int now = Mod12(Math.Abs(a - b)), before = Mod12(Math.Abs(closing[i] - closing[j]));
                if (now is not (0 or 7)) continue;
                if (now == before) return false;
                bool outer = (i == lowest && j == highest) || (i == highest && j == lowest);
                if (outer && Math.Sign(moveA) == Math.Sign(moveB) && Math.Abs(i == highest ? moveA : moveB) > 2) return false;
            }
        return true;
    }

    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;
}
