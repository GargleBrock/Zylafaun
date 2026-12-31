using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Texture;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C205 second amendment (2026-12-30): THE FIRST NOTE OF A VOICE THAT ENTERS, AND THE LAST
// NOTE OF A VOICE THAT ENDS.
//
// Counted at 13,918 entries and 12,983 endings of Palestrina's four-voice movements in duple
// metre (two or more other voices sounding), and at 3,012 and 2,887 of the program's:
//   the entering voice's first note is a semibreve or longer in 49.5 of 100 (the program 13),
//     a minim at the start of a bar in 0.2 (11.4);
//   the ending voice's last note before a rest is longer than a semibreve in 22.5 of 100 (0),
//     a minim or shorter in 2.6 (27.7).
// Around such entries and endings the program's voices moved in one common rhythm far more
// than his; away from them, as often as his.
//
// Both are written into the finished piece, at the style's shares, and only where the longer
// note agrees with every note the other voices sound beside it:
//   an entering voice whose first note is a minim begins a minim earlier (its note a semibreve);
//   a voice whose last note before a rest is a minim or shorter, ending with its bar, holds it
//     one bar longer.
// Every other note stays where it was composed, so the plan, the cadences and the imitation
// are as they were.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>The style's shares for <see cref="EntryAndEndingLengths"/>; all 0 = nothing is written.</summary>
public readonly record struct EntryAndEndingShares(double EntryAtBarStart, double EntryAtBarMiddle, double ShortLastNote)
{
    public bool Any => EntryAtBarStart > 0 || EntryAtBarMiddle > 0 || ShortLastNote > 0;
}

/// <summary>Lengthens first notes of entering voices and last notes of ending voices.</summary>
public static class EntryAndEndingLengths
{
    /// <summary>The voices with the notes lengthened, and how many entries and endings were.
    /// <paramref name="alsoSounding"/>: the lines that sound with them and are not changed.</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, int Entries, int Endings) Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        EntryAndEndingShares shares, long seed, long semibreve)
    {
        var made = voices.Select(v => (IReadOnlyList<VoiceEvent>)v.OrderBy(e => e.StartChronons).ToList()).ToList();
        int entries = 0, endings = 0;
        if (!shares.Any) return (voices.ToList(), 0, 0);
        long minim = semibreve / 2;
        long pieceEnd = made.Concat(alsoSounding).Where(l => l.Count > 0).Select(l => l.Max(e => e.StartChronons + e.LengthChronons)).DefaultIfEmpty(0).Max();

        for (int v = 0; v < made.Count; v++)
        {
            var line = made[v].ToList();
            List<IReadOnlyList<VoiceEvent>> Others() => made.Where((_, o) => o != v).Concat(alsoSounding).ToList();

            // ── The first note of an entry: a minim that begins a minim earlier ──
            for (int i = 0; i < line.Count; i++)
            {
                var note = line[i];
                long start = note.StartChronons;
                long restBefore = i == 0 ? start : start - (line[i - 1].StartChronons + line[i - 1].LengthChronons);
                if (restBefore < semibreve || note.LengthChronons != minim || start % minim != 0) continue;
                double share = start % semibreve == 0 ? shares.EntryAtBarStart : shares.EntryAtBarMiddle;
                if (share <= 0) continue;
                var others = Others();
                if (!AgreesThrough(others, note.Pitch, start - minim, start + 1)) continue;
                if (share < 1 && Drawn(seed, v, start / minim, 0x205A) >= share) continue;
                line[i] = Placed(note, start - minim, note.LengthChronons + minim);
                entries++;
            }

            // ── The last note before a rest: a short one, ending with its bar, held a bar longer ──
            if (shares.ShortLastNote > 0)
                for (int i = 0; i < line.Count; i++)
                {
                    var note = line[i];
                    long end = note.StartChronons + note.LengthChronons;
                    long restAfter = (i == line.Count - 1 ? pieceEnd : line[i + 1].StartChronons) - end;
                    if (restAfter < semibreve + minim || note.LengthChronons > minim || end % semibreve != 0) continue;
                    var others = Others();
                    if (!AgreesThrough(others, note.Pitch, end, end + semibreve)) continue;
                    if (shares.ShortLastNote < 1 && Drawn(seed, v, end / minim, 0x205B) >= shares.ShortLastNote) continue;
                    line[i] = Placed(note, note.StartChronons, note.LengthChronons + semibreve);
                    endings++;
                }

            made[v] = line;
        }
        return (made, entries, endings);
    }

    /// <summary>Whether the pitch agrees with what the other lines sound at <paramref name="from"/> and at every
    /// moment before <paramref name="until"/> at which one of them begins a note.</summary>
    private static bool AgreesThrough(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, int pitch, long from, long until)
    {
        if (!Agrees(others, pitch, from)) return false;
        foreach (var o in others)
            foreach (var e in o)
            {
                if (e.StartChronons >= until) break;
                if (e.StartChronons > from && !Agrees(others, pitch, e.StartChronons)) return false;
            }
        return true;
    }

    /// <summary>No second, seventh or ninth with a sounding note, and no fourth or tritone over the lowest.</summary>
    private static bool Agrees(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, int pitch, long at)
    {
        int lowest = pitch;
        foreach (var o in others) if (Sounding(o, at) is { } e) lowest = Math.Min(lowest, e.Pitch);
        foreach (var o in others)
            if (Sounding(o, at) is { } e)
            {
                int apart = Mod12(Math.Abs(pitch - e.Pitch));
                if (apart is 1 or 2 or 10 or 11 || (apart is 5 or 6 && Math.Min(e.Pitch, pitch) == lowest)) return false;
            }
        return true;
    }

    private static VoiceEvent? Sounding(IReadOnlyList<VoiceEvent> line, long at)
    {
        foreach (var e in line)
        {
            if (e.StartChronons > at) break;
            if (e.StartChronons + e.LengthChronons > at) return e;
        }
        return null;
    }

    private static VoiceEvent Placed(VoiceEvent like, long start, long length) => like with
    {
        StartChronons = start,
        LengthChronons = length,
        Annotation = like.Annotation is not { } record ? null : record with
        {
            GeneratedStartChronons = start,
            GeneratedLengthChronons = length,
        },
    };

    private static double Drawn(long seed, int voice, long minim, ulong salt)
    {
        ulong x = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)minim * 0xBF58476D1CE4E5B9UL + (ulong)(voice + 1) * 0x94D049BB133111EBUL + salt);
        x ^= x >> 30; x = unchecked(x * 0xBF58476D1CE4E5B9UL); x ^= x >> 27; x = unchecked(x * 0x94D049BB133111EBUL); x ^= x >> 31;
        return (x >> 11) / (double)(1UL << 53);
    }

    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;
}
