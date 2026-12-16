using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

/// <summary>
/// One phrase span inferred inside a corpus melody: a contiguous run of whole
/// syllables. Holds the degree indices (into the melody's <c>RelativeSteps</c>)
/// and the syllable count, plus how the span's end was decided.
/// </summary>
public sealed record CorpusPhraseSpan(
    ImmutableArray<int> NoteIndices,
    int SyllableCount,
    CorpusPhraseCutKind CutKind);

/// <summary>How a span's right edge was decided by the hybrid rule.</summary>
public enum CorpusPhraseCutKind
{
    /// <summary>A cadence-table pattern matched at a syllable end (the grounded cut).</summary>
    CadenceMatch,
    /// <summary>The note-count ceiling forced a cut at a syllable end (the fallback).</summary>
    NoteCountCeiling,
    /// <summary>The melody ended.</summary>
    MelodyEnd
}

/// <summary>
/// The hybrid phrase segmentation of D232 (his choice 1b(c)): the corpus carries
/// syllable and word boundaries but NO phrase marks, so phrases are inferred —
/// cut after a SYLLABLE whose ending matches a final- or tenor-cadence pattern
/// from <see cref="CadenceDetectionTable.CreateDefault"/> (once the span holds at
/// least <c>CadenceCutMinSpanNotes</c> notes), with a note-count ceiling as the
/// fallback where no pattern fires. A short final tail folds into its
/// predecessor. Cuts land on syllable boundaries (a word boundary is also a
/// syllable boundary) because the corpus encodes its melismatic genres as one
/// giant word — see <see cref="CorpusSyllableTokenizer"/>.
/// </summary>
public static class MorphologyCorpusPhraseSegmenter
{
    /// <summary>
    /// Segments one full corpus melody into phrase spans. Deterministic: same
    /// melody, options, and cadence table give the same spans.
    /// </summary>
    public static IReadOnlyList<CorpusPhraseSpan> Segment(
        CantusChantRecord melody,
        CorpusMeasurementOptions options,
        CadenceDetectionTable cadenceTable)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (options is null) throw new ArgumentNullException(nameof(options));
        if (cadenceTable is null) throw new ArgumentNullException(nameof(cadenceTable));

        var syllables = CorpusSyllableTokenizer.SyllablesOf(melody);
        var degrees = melody.DegreesFromFinal;
        int tenor = MeasurementReferenceDegrees.RecitationAxisOf(melody);

        var spans = new List<CorpusPhraseSpan>();
        var currentNotes = new List<int>();
        int currentSyllables = 0;

        for (int w = 0; w < syllables.Count; w++)
        {
            currentNotes.AddRange(syllables[w]);
            currentSyllables++;
            bool lastSyllable = w == syllables.Count - 1;

            CorpusPhraseCutKind? cut = null;
            if (lastSyllable)
            {
                cut = CorpusPhraseCutKind.MelodyEnd;
            }
            else if (currentNotes.Count >= options.CadenceCutMinSpanNotes
                && EndsWithCadence(degrees, currentNotes, tenor, cadenceTable))
            {
                cut = CorpusPhraseCutKind.CadenceMatch;
            }
            else if (currentNotes.Count >= options.MaxSpanNotes)
            {
                cut = CorpusPhraseCutKind.NoteCountCeiling;
            }

            if (cut is { } kind)
            {
                spans.Add(new CorpusPhraseSpan([.. currentNotes], currentSyllables, kind));
                currentNotes = [];
                currentSyllables = 0;
            }
        }

        // Fold a short tail into its predecessor.
        int tailFloor = (int)Math.Round(options.MaxSpanNotes * options.TailFoldFraction);
        if (spans.Count >= 2 && spans[^1].NoteIndices.Length < tailFloor)
        {
            var tail = spans[^1];
            var prev = spans[^2];
            spans.RemoveAt(spans.Count - 1);
            spans[^1] = new CorpusPhraseSpan(
                prev.NoteIndices.AddRange(tail.NoteIndices),
                prev.SyllableCount + tail.SyllableCount,
                tail.CutKind);
        }

        return spans;
    }

    /// <summary>
    /// True when the degrees at the current span's end equal a final-cadence
    /// pattern (target degree 0) or a tenor-cadence pattern (target the mode's
    /// tenor degree). A plain suffix match on the pattern's degree sequence;
    /// ornament-prefix allowances are not consulted (they only widen detector
    /// scans and would not change where a syllable-end cut lands).
    /// </summary>
    private static bool EndsWithCadence(
        ImmutableArray<int> degrees,
        List<int> spanNoteIndices,
        int tenorDegree,
        CadenceDetectionTable table)
    {
        foreach (var p in table.FinalCadences)
        {
            if (MatchesSuffix(degrees, spanNoteIndices, p.DegreeSequence, 0)) return true;
        }
        foreach (var p in table.TenorCadences)
        {
            if (MatchesSuffix(degrees, spanNoteIndices, p.DegreeSequence, tenorDegree)) return true;
        }
        return false;
    }

    private static bool MatchesSuffix(
        ImmutableArray<int> degrees,
        List<int> spanNoteIndices,
        IReadOnlyList<int> pattern,
        int targetBase)
    {
        int n = pattern.Count;
        if (n == 0 || spanNoteIndices.Count < n) return false;
        for (int i = 0; i < n; i++)
        {
            int degree = degrees[spanNoteIndices[spanNoteIndices.Count - n + i]];
            if (degree != pattern[i] + targetBase) return false;
        }
        return true;
    }
}
