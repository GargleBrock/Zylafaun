using System;
using System.Collections.Generic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

/// <summary>
/// The melody's notes grouped into SYLLABLES by the Volpiano scansion: a dash
/// run of two or more before a note begins a new syllable ("--" syllable break,
/// "---" and longer word break — a word boundary is also a syllable boundary).
/// Each inner list holds indices into <c>RelativeSteps</c>.
///
/// <para>The syllable, not the morpheme, is the measurement unit of D232: the
/// corpus encodes its melismatic genres (all 527 Alleluias, most Benedicamus
/// Domino melodies) as one or two giant morphemes whose only separators are
/// syllable breaks, so morpheme-level tokenization reads a whole alleluia as a
/// single unit and starves the phrase segmentation. Notes-per-syllable is also
/// the standard measure of melisma. (The D221 cantus-firmus supply, retired
/// 2026-11-08 by its first amendment, divided melodies by morpheme instead.)</para>
///
/// <para>Read by the melody parser's own walk (<see cref="CantusMelodyParser.SyllableIndexPerNote"/>;
/// D465 first amendment, his "yes" of 2026-11-08 to Step 1 of the ISS-253 plan), the same
/// walk that emits the notes, as D465 did for the word reader. Until then the division came
/// from the Volpiano span map, which maps no note of a string beginning "1.." or "1i", stops
/// at the first interior barline and loses a dash run standing before a flat sign or a dot:
/// 228 of the catalogue's 2,132 melodies were divided wrongly, a hymn or a Benedicamus
/// becoming one long syllable with no phrase found inside it.</para>
/// </summary>
public static class CorpusSyllableTokenizer
{
    /// <summary>A melody whose walk does not cover its stored notes (none in either corpus on
    /// 2026-11-08) gives no syllables, as D465's word reader gives no words.</summary>
    public static IReadOnlyList<IReadOnlyList<int>> SyllablesOf(CantusChantRecord melody)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        int n = melody.DegreesFromFinal.Length;
        var syllables = new List<IReadOnlyList<int>>();
        if (n == 0) return syllables;

        var syllableOf = CantusMelodyParser.SyllableIndexPerNote(melody.Volpiano ?? string.Empty);
        if (syllableOf.Length != n)
            return syllables;

        var current = new List<int>();
        for (int i = 0; i < n; i++)
        {
            if (i > 0 && syllableOf[i] != syllableOf[i - 1])
            {
                syllables.Add(current);
                current = new List<int>();
            }
            current.Add(i);
        }
        syllables.Add(current);
        return syllables;
    }
}
