using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling C200 (2026-12-23): TWO QUAVERS AT THE RESOLUTION OF A CADENCE'S SUSPENSION.
//
// In a cadence the rising voice holds its note over as a dissonance of a minim, steps down,
// and rises again to the goal. Lassus leaves the dissonance after a crotchet at one such
// cadence in four: the resolution's note and the note below it follow as quavers, and the
// resolution is then struck again in its own place. Measured in his four-voice Masses and
// motets: 21 of 91 suspension cadences; Palestrina's four-voice Masses: 6 of 220.
//
// The quavers are written into the finished piece: the voice's notes on the strong places
// stay, so what the piece's counterpoint rests on is as it was composed.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Writes the two quavers at the style's share of the suspension cadences.</summary>
public static class ResolutionQuavers
{
    /// <summary>The voices with the quavers written, and how many cadences have them.
    /// <paramref name="alsoSounding"/>: the lines that sound with them and are not
    /// changed.</summary>
    public static (List<IReadOnlyList<VoiceEvent>> Voices, int Written) Write(
        IReadOnlyList<IReadOnlyList<VoiceEvent>> voices, IReadOnlyList<IReadOnlyList<VoiceEvent>> alsoSounding,
        IReadOnlyCollection<int> modePitchClasses, double share, long seed, long semibreve)
    {
        var made = voices.ToList();
        int written = 0;
        if (share <= 0) return (made, 0);
        long minim = semibreve / 2, crotchet = semibreve / 4, quaver = semibreve / 8;
        for (int v = 0; v < voices.Count; v++)
        {
            var line = voices[v];
            var others = voices.Where((_, o) => o != v).Concat(alsoSounding).ToList();
            List<VoiceEvent>? changed = null;
            for (int i = line.Count - 3; i >= 0; i--)
            {
                VoiceEvent held = line[i], resolution = line[i + 1], goal = line[i + 2];
                long dissonant = resolution.StartChronons - minim;
                if (dissonant % minim != 0 || held.StartChronons >= dissonant
                    || held.StartChronons + held.LengthChronons != resolution.StartChronons
                    || resolution.StartChronons + resolution.LengthChronons != goal.StartChronons
                    || resolution.LengthChronons < minim
                    || goal.Pitch != held.Pitch
                    || held.Pitch - resolution.Pitch is not (1 or 2)) continue;
                if (!Dissonant(others, held.Pitch, dissonant)) continue;
                if (Below(resolution.Pitch, modePitchClasses) is not { } below) continue;
                long leaves = dissonant + crotchet;
                // The other voices stand still from the dissonance to the resolution, and the
                // resolution's note agrees with them.
                if (others.Any(o => o.Any(e => e.StartChronons > dissonant && e.StartChronons < resolution.StartChronons))) continue;
                if (!Agrees(others, resolution.Pitch, leaves)) continue;
                if (share < 1 && Drawn(seed, v, dissonant / minim) >= share) continue;

                changed ??= line.ToList();
                changed[i] = Placed(held, held.Pitch, held.StartChronons, leaves - held.StartChronons, held.Role);
                changed.Insert(i + 1, Placed(resolution, resolution.Pitch, leaves, quaver,
                    CounterpointNoteRole.Make(DissonanceRole.None)));
                changed.Insert(i + 2, Placed(resolution, below, leaves + quaver, quaver,
                    CounterpointNoteRole.Make(Agrees(others, below, leaves) ? DissonanceRole.None : DissonanceRole.NeighborTone)));
                written++;
            }
            if (changed is not null) made[v] = changed;
        }
        return (made, written);
    }

    /// <summary>The scale's note next below, a semitone or a tone; under a raised note a tone.</summary>
    private static int? Below(int pitch, IReadOnlyCollection<int> mode)
    {
        if (mode.Count == 0) return pitch - 2;
        if (!mode.Contains(Mod12(pitch))) return mode.Contains(Mod12(pitch - 2)) ? pitch - 2 : null;
        // A scale that holds a degree in both its forms, B flat and B: under the upper form stands
        // the next degree (A), not the lower form of the same one. Three semitones in a row with
        // nothing under them occur only there.
        if (mode.Contains(Mod12(pitch - 1)) && mode.Contains(Mod12(pitch - 2)) && !mode.Contains(Mod12(pitch - 3))) return pitch - 2;
        return mode.Contains(Mod12(pitch - 1)) ? pitch - 1 : mode.Contains(Mod12(pitch - 2)) ? pitch - 2 : null;
    }

    private static bool Dissonant(IReadOnlyList<IReadOnlyList<VoiceEvent>> others, int pitch, long at)
    {
        // Against a note struck there: a second, a seventh or a ninth, or a fourth over the lowest.
        int lowest = pitch;
        foreach (var o in others) if (Sounding(o, at) is { } e) lowest = Math.Min(lowest, e.Pitch);
        foreach (var o in others)
            if (Sounding(o, at) is { } e && e.StartChronons == at)
            {
                int apart = Mod12(Math.Abs(pitch - e.Pitch));
                if (apart is 1 or 2 or 10 or 11 || (apart is 5 or 6 && e.Pitch == lowest && e.Pitch < pitch)) return true;
            }
        return false;
    }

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

    private static VoiceEvent Placed(VoiceEvent like, int pitch, long start, long length, NoteRoleRecord role) => like with
    {
        Pitch = pitch,
        StartChronons = start,
        LengthChronons = length,
        Role = role,
        Annotation = like.Annotation is not { } record ? null : record with
        {
            GeneratedPitch = pitch,
            GeneratedStartChronons = start,
            GeneratedLengthChronons = length,
        },
    };

    private static double Drawn(long seed, int voice, long minim)
    {
        ulong x = unchecked((ulong)seed * 0x9E3779B97F4A7C15UL + (ulong)minim * 0xBF58476D1CE4E5B9UL + (ulong)(voice + 1) * 0x94D049BB133111EBUL);
        x ^= x >> 30; x = unchecked(x * 0xBF58476D1CE4E5B9UL); x ^= x >> 27; x = unchecked(x * 0x94D049BB133111EBUL); x ^= x >> 31;
        return (x >> 11) / (double)(1UL << 53);
    }

    private static int Mod12(int pitch) => ((pitch % 12) + 12) % 12;
}
