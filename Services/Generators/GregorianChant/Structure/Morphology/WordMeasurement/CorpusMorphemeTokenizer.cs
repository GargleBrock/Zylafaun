using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// One corpus MORPHEME with its syllable substructure: each inner array holds
/// indices into <c>RelativeSteps</c>, one array per syllable, in order.
/// A MORPHEME (D296) is a note group bounded by the Volpiano word-boundary
/// marks of the source chant's text underlay — the corpus's sub-word unit,
/// from which the studio's words (its <c>MelodicSegmentKind</c> units) are
/// assembled. "Word" is reserved for the studio unit.
/// </summary>
public sealed record CorpusMorphemeSpan(ImmutableArray<ImmutableArray<int>> Syllables)
{
    /// <summary>All note indices of the morpheme, in order.</summary>
    public IEnumerable<int> NoteIndices => Syllables.SelectMany(s => s);

    public int NoteCount => Syllables.Sum(s => s.Length);

    public int FirstNoteIndex => Syllables[0][0];

    public int LastNoteIndex => Syllables[^1][^1];
}

/// <summary>
/// The melody's notes grouped into MORPHEMES carrying SYLLABLE substructure, by the
/// melody parser's own walk (D465, his order 2026-11-07, closing ISS-249's question):
/// a run of three or more dashes before a note, or an interior division mark, begins a
/// new morpheme (<see cref="CantusMelodyParser.WordIndexPerNote"/>); two or more a new
/// syllable (<see cref="CantusMelodyParser.SyllableIndexPerNote"/>). It is the same walk
/// that emits the melody's notes, so the division always covers every note.
/// <para>Until D465 the division was read from the Volpiano span map
/// (<c>VolpianoIndexMapService</c>), which stops at the first character 0–7: a string
/// beginning "1.." (the catalogue's hymns) was mapped not at all, and one with an interior
/// barline only up to it; the notes it could not place became one syllable, so a syllabic
/// hymn of 82 notes was counted as an 82-note final melisma.</para>
/// <para>A melody whose walk does not cover its stored notes (none in the catalogue on
/// 2026-11-07) gives no morphemes, and no unit.</para>
/// </summary>
public static class CorpusMorphemeTokenizer
{
    public static IReadOnlyList<CorpusMorphemeSpan> MorphemesOf(CantusChantRecord melody)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        int n = melody.DegreesFromFinal.Length;
        var morphemes = new List<CorpusMorphemeSpan>();
        if (n == 0) return morphemes;

        string raw = melody.Volpiano ?? string.Empty;
        var wordOf = CantusMelodyParser.WordIndexPerNote(raw);
        var syllableOf = CantusMelodyParser.SyllableIndexPerNote(raw);
        if (wordOf.Length != n || syllableOf.Length != n)
            return morphemes;

        var syllables = new List<ImmutableArray<int>>();
        var currentSyllable = new List<int>();

        void CloseSyllable()
        {
            if (currentSyllable.Count > 0)
            {
                syllables.Add([.. currentSyllable]);
                currentSyllable = [];
            }
        }

        void CloseMorpheme()
        {
            CloseSyllable();
            if (syllables.Count > 0)
            {
                morphemes.Add(new CorpusMorphemeSpan([.. syllables]));
                syllables = [];
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (i > 0 && wordOf[i] != wordOf[i - 1]) CloseMorpheme();
            else if (i > 0 && syllableOf[i] != syllableOf[i - 1]) CloseSyllable();
            currentSyllable.Add(i);
        }
        CloseMorpheme();
        return morphemes;
    }
}

/// <summary>
/// Detects a stored entry whose degree snapshot is INCOMPLETE against the
/// current parser: a fresh parse of its Raw at its stored mode yields more
/// notes than the stored <c>RelativeSteps</c>. Before the D295 repair this
/// finds the ISS-228 truncation population (interior division marks discarded
/// the rest of the melody); after the corpus regeneration it finds nothing —
/// the check verifies its own obsolescence rather than encoding the defect.
/// </summary>
public static class CorpusTruncationScan
{
    public static bool IsTruncated(CantusChantRecord melody)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (string.IsNullOrWhiteSpace(melody.Volpiano)) return false;
        try
        {
            var fresh = CantusMelodyParser.Parse(
                melody.ChantId, melody.Mode, melody.Volpiano, melody.Genre);
            return fresh.RelativeSteps.Length > melody.DegreesFromFinal.Length;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// A catalogue incipit cut at the end of its fixed-width field (D294
    /// thirty-fifth amendment): the melody's id starts with
    /// <paramref name="idPrefix"/> and its raw string ends in fewer than
    /// <paramref name="minTrailingPadding"/> dashes, so the field was filled
    /// and the string may stop inside the melody. A padded string (the melody
    /// ended before the field did) is complete.
    /// </summary>
    public static bool IsCutIncipit(CantusChantRecord melody, string idPrefix, int minTrailingPadding)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (string.IsNullOrEmpty(idPrefix) || string.IsNullOrEmpty(melody.Volpiano)) return false;
        if (!melody.ChantId.StartsWith(idPrefix, StringComparison.OrdinalIgnoreCase)) return false;

        int trailing = 0;
        for (int i = melody.Volpiano.Length - 1; i >= 0 && melody.Volpiano[i] == '-'; i--)
            trailing++;
        return trailing < minTrailingPadding;
    }
}
