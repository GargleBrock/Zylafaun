using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Library of differentiae (psalm-tone endings) used to bridge a psalm tone's
/// termination back into the antiphon's opening pitch.
///
/// <para>Entries are organised per mode I–VIII. Tonus peregrinus is not
/// modelled here — no other code path in the repo references it, so adding
/// it would be speculative.</para>
///
/// <para>Pitches are written in scientific notation (letter + octave digit,
/// e.g. <c>"D4"</c>, <c>"A3"</c>). <see cref="PitchNameToOrdinal"/> maps a
/// pitch name to an absolute diatonic ordinal (one step per ordinal,
/// C-based). The generator uses the difference between an ending ordinal
/// and the modal-finalis ordinal to obtain the scale-degree delta consumed
/// by <c>ChantWordProjector.DifferentiaTargetDegree</c>.</para>
/// </summary>
internal static class DifferentiaLibrary
{
    // Diatonic letter → 0..6 (C-based so that ordinal differences equal
    // diatonic-step distances regardless of mode).
    private static readonly Dictionary<char, int> s_letterIndex = new()
    {
        ['C'] = 0, ['D'] = 1, ['E'] = 2, ['F'] = 3,
        ['G'] = 4, ['A'] = 5, ['B'] = 6,
    };

    private static readonly char[] s_indexLetter =
        ['C', 'D', 'E', 'F', 'G', 'A', 'B'];

    /// <summary>
    /// Pitch name of the modal finalis at the octave used by
    /// <c>ChantMelodyGenerator.DefaultFinalisMidi</c>.
    /// </summary>
    private static readonly Dictionary<int, string> s_finalisPitch = new()
    {
        [1] = "D4", // Dorian
        [2] = "D4", // Hypodorian
        [3] = "E4", // Phrygian
        [4] = "E4", // Hypophrygian
        [5] = "F3", // Lydian
        [6] = "F4", // Hypolydian
        [7] = "G3", // Mixolydian
        [8] = "G4", // Hypomixolydian
    };

    /// <summary>
    /// Standard differentiae per mode. Octave placement matches the
    /// finalis octave used by the generator so ending↔finalis ordinal
    /// arithmetic produces the intended scale-degree delta.
    /// </summary>
    private static readonly ImmutableArray<DifferentiaEntry> s_entries =
    [
        // Mode I — Dorian (finalis D4); endings clustered around tenor A4
        new("I.a",  1, "A4"),
        new("I.g",  1, "G4"),
        new("I.f",  1, "F4"),
        new("I.e",  1, "E4"),
        new("I.D",  1, "D4"),

        // Mode II — Hypodorian (finalis D4)
        new("II.f", 2, "F4"),
        new("II.D", 2, "D4"),

        // Mode III — Phrygian (finalis E4)
        new("III.a", 3, "A4"),
        new("III.g", 3, "G4"),
        new("III.E", 3, "E4"),

        // Mode IV — Hypophrygian (finalis E4)
        new("IV.a", 4, "A4"),
        new("IV.g", 4, "G4"),
        new("IV.E", 4, "E4"),

        // Mode V — Lydian (finalis F3)
        new("V.a", 5, "A3"),
        new("V.F", 5, "F3"),

        // Mode VI — Hypolydian (finalis F4)
        new("VI.f", 6, "F4"),
        new("VI.a", 6, "A4"),

        // Mode VII — Mixolydian (finalis G3); endings span the upper tetrachord
        new("VII.a", 7, "A3"),
        new("VII.b", 7, "B3"),
        new("VII.c", 7, "C4"),
        new("VII.d", 7, "D4"),

        // Mode VIII — Hypomixolydian (finalis G4)
        new("VIII.G", 8, "G4"),
        new("VIII.a", 8, "A4"),
        new("VIII.c", 8, "C5"),
    ];

    private static readonly Dictionary<string, DifferentiaEntry> s_byId =
        s_entries.ToDictionary(e => e.Id, StringComparer.Ordinal);

    /// <summary>
    /// Converts a scale degree (0 = finalis) to a scientific-notation pitch
    /// name for the given mode, using diatonic letter steps from the modal
    /// finalis. Returns <c>null</c> for unknown modes.
    /// </summary>
    public static string? DegreeToPitchName(int degree, int mode)
    {
        if (!s_finalisPitch.TryGetValue(mode, out var finalis))
            return null;

        int finalisOrdinal = PitchNameToOrdinal(finalis);
        if (finalisOrdinal < 0)
            return null;

        return OrdinalToPitchName(finalisOrdinal + degree);
    }

    /// <summary>
    /// Selects the differentia for the given mode whose ending pitch lies
    /// closest (in diatonic steps) to the antiphon's opening pitch. Ties
    /// prefer the entry whose ending sits at-or-above the opening so the
    /// psalm tone descends into the antiphon rather than leaping up.
    /// </summary>
    public static DifferentiaEntry? SelectForConjunction(int mode, string openingPitchName)
    {
        int openingOrdinal = PitchNameToOrdinal(openingPitchName);
        if (openingOrdinal < 0)
            return null;

        DifferentiaEntry? best = null;
        int bestDistance = int.MaxValue;
        int bestSignedPreference = int.MaxValue;

        foreach (var entry in s_entries)
        {
            if (entry.Mode != mode || entry.EndingPitch is null)
                continue;

            int endingOrdinal = PitchNameToOrdinal(entry.EndingPitch);
            if (endingOrdinal < 0)
                continue;

            int distance = Math.Abs(endingOrdinal - openingOrdinal);
            // Prefer endings at or above the opening on ties (penalise
            // below-opening endings so they only win when strictly closer).
            int signedPreference = endingOrdinal >= openingOrdinal
                ? endingOrdinal - openingOrdinal
                : (openingOrdinal - endingOrdinal) + 100;

            if (distance < bestDistance
                || (distance == bestDistance && signedPreference < bestSignedPreference))
            {
                best = entry;
                bestDistance = distance;
                bestSignedPreference = signedPreference;
            }
        }

        return best;
    }

    /// <summary>
    /// Retrieves a differentia entry by its unique identifier.
    /// </summary>
    public static DifferentiaEntry? GetById(string id) =>
        id is not null && s_byId.TryGetValue(id, out var entry) ? entry : null;

    /// <summary>
    /// Converts a scientific-notation pitch name (e.g. <c>"D4"</c>,
    /// <c>"A3"</c>) to an absolute diatonic ordinal where one ordinal step
    /// equals one diatonic step. Letter-only inputs default to octave 4.
    /// Returns <c>-1</c> when the input cannot be parsed.
    /// </summary>
    public static int PitchNameToOrdinal(string? pitchName)
    {
        if (string.IsNullOrWhiteSpace(pitchName))
            return -1;

        char letter = char.ToUpperInvariant(pitchName[0]);
        if (!s_letterIndex.TryGetValue(letter, out int letterIdx))
            return -1;

        int i = 1;
        // Skip an accidental (♭/♯/b/#) — accidentals don't change diatonic ordinal.
        if (i < pitchName.Length
            && (pitchName[i] == '#' || pitchName[i] == 'b'
                || pitchName[i] == '♯' || pitchName[i] == '♭'))
        {
            i++;
        }

        int octave = 4;
        if (i < pitchName.Length)
        {
            int sign = 1;
            if (pitchName[i] == '-')
            {
                sign = -1;
                i++;
            }

            if (i >= pitchName.Length
                || !int.TryParse(pitchName.AsSpan(i), out int parsedOctave))
            {
                return -1;
            }

            octave = sign * parsedOctave;
        }

        return octave * 7 + letterIdx;
    }

    private static string OrdinalToPitchName(int ordinal)
    {
        int letterIdx = ((ordinal % 7) + 7) % 7;
        int octave = (ordinal - letterIdx) / 7;
        return $"{s_indexLetter[letterIdx]}{octave}";
    }
}

/// <summary>
/// A single differentia entry describing a psalm-tone ending.
/// </summary>
/// <param name="Id">Stable identifier (mode-roman + ending letter).</param>
/// <param name="Mode">Mode 1–8 the differentia belongs to.</param>
/// <param name="EndingPitch">Final pitch of the differentia in scientific notation.</param>
internal sealed record DifferentiaEntry(string Id, int Mode, string? EndingPitch);
