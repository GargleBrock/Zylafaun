using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// The one UNBIASED interior-landing observable the corpus offers (the C6
/// evidence): the ISS-228 melodies carry TRUE interior division marks (digits
/// in the raw Volpiano), and the pitch standing immediately before each
/// interior mark is a phrase landing chosen by the source, not by any cadence
/// table of ours. This scanner walks the RAW string of a known-mode truncated
/// melody directly — the stored degrees end at the first mark — and emits
/// every interior landing as a degree relative to the modal final.
///
/// <para>D295 first amendment (2026-11-30): nearly all such marks are the digit 7, the
/// manuscript's staff-line end, not a phrase landing chosen by the source; this scan still takes
/// every mark, so its count stands until what a phrase is has been settled. It feeds the word
/// library's report only; nothing is drawn from it.</para>
/// <para>Aggregate analysis only (D288/D220): landings are pooled counts,
/// never a melody. Liquescents (uppercase) map to their pitch; accidental
/// characters carry no pitch and are skipped; degree arithmetic is diatonic,
/// so B♭ does not move a degree. The clef strip mirrors
/// <c>CantusMelodyParser.Preprocess</c>.</para>
/// </summary>
public static class InteriorMarkLandingScanner
{
    public sealed record ScanResult(
        ImmutableArray<int> InteriorLandingDegrees,
        int? TerminalDegree);

    /// <summary>
    /// Scans one known-mode melody's raw string. Returns null for a melody
    /// with no interior mark (nothing to read) or an unknown mode (no final
    /// to anchor degrees).
    /// </summary>
    public static ScanResult? Scan(CantusChantRecord melody)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (melody.Mode is < 1 or > 8) return null;

        string s = (melody.Volpiano ?? string.Empty).Trim();
        if (s.StartsWith("1", StringComparison.Ordinal))
        {
            int i = 1;
            while (i < s.Length && s[i] is 'i' or 'y' or 'z') i++;
            while (i < s.Length && s[i] is '-' or '.') i++;
            s = s.Substring(i);
        }

        int finalPitchIndex = melody.Mode switch
        {
            1 or 2 => 3,
            3 or 4 => 4,
            5 or 6 => 5,
            _ => 6
        };

        var landings = new List<int>();
        int? lastPitch = null;
        int? terminal = null;
        bool sawInteriorMark = false;

        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c >= '0' && c <= '7')
            {
                // A division mark. It is interior when pitch content follows.
                bool contentAfter = false;
                for (int j = i + 1; j < s.Length; j++)
                {
                    if (IsPitchChar(s[j])) { contentAfter = true; break; }
                }
                if (contentAfter && lastPitch.HasValue)
                {
                    landings.Add(lastPitch.Value - finalPitchIndex);
                    sawInteriorMark = true;
                }
                continue;
            }
            int? pitch = MapPitch(c);
            if (pitch.HasValue) lastPitch = pitch;
        }

        if (!sawInteriorMark) return null;
        if (lastPitch.HasValue) terminal = lastPitch.Value - finalPitchIndex;
        return new ScanResult([.. landings], terminal);
    }

    private static bool IsPitchChar(char c)
    {
        char l = char.ToLowerInvariant(c);
        return (l >= 'a' && l <= 'h') || (l >= 'j' && l <= 's') || l == '8' || l == '9';
    }

    /// <summary>Volpiano letter → pitch index (the parser's mapping; liquescent uppercase folds to its pitch).</summary>
    private static int? MapPitch(char c)
    {
        char l = char.ToLowerInvariant(c);
        if (l == '8') return -2;
        if (l == '9') return -1;
        if (l >= 'a' && l <= 'h') return l - 'a';
        if (l >= 'j' && l <= 's') return l - 'a' - 1;
        return null;
    }
}
