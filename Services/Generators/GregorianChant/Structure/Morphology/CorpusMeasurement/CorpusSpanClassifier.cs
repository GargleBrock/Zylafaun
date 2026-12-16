using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Navigation;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

/// <summary>Where a span sits in its melody.</summary>
public enum SpanPosition { First, Medial, Last }

/// <summary>The span's dominant melodic character, decided by the option thresholds.</summary>
public enum SpanCharacter
{
    /// <summary>Mean notes-per-syllable at or above the melismatic threshold.</summary>
    Melismatic,
    /// <summary>Tenor share at or above the recitational threshold.</summary>
    Recitational,
    /// <summary>Degree sequence repeats the previous span's (within tolerance).</summary>
    Iterative,
    /// <summary>None of the above.</summary>
    Plain
}

/// <summary>Which structural degree the span's last note lands on.</summary>
public enum SpanEnding { Final, Tenor, Other }

/// <summary>
/// Maps an inferred corpus phrase span to a <see cref="PhraseTypeKind"/> by a
/// fixed (position, character, ending) table — the [DESIGNER] classification
/// table of D232, printed in the measurement report for his correction. The
/// table deliberately reaches only a SUBSET of the phrase-kind vocabulary: a
/// coarse measured span cannot honestly distinguish, say, FormulaicMedial from
/// Progressive, so each cell names the least-specific kind consistent with what
/// was actually measured.
/// </summary>
public static class CorpusSpanClassifier
{
    /// <summary>
    /// Classifies every span of one melody. <paramref name="degrees"/> are the
    /// melody's degrees relative to the final; <paramref name="tenor"/> the
    /// mode's tenor degree.
    /// </summary>
    public static ImmutableArray<PhraseTypeKind> ClassifySpans(
        IReadOnlyList<CorpusPhraseSpan> spans,
        ImmutableArray<int> degrees,
        int tenor,
        CorpusMeasurementOptions options)
    {
        if (spans is null) throw new ArgumentNullException(nameof(spans));
        if (options is null) throw new ArgumentNullException(nameof(options));

        var kinds = ImmutableArray.CreateBuilder<PhraseTypeKind>(spans.Count);
        for (int i = 0; i < spans.Count; i++)
        {
            var position = i == 0 ? SpanPosition.First
                : i == spans.Count - 1 ? SpanPosition.Last
                : SpanPosition.Medial;
            var character = CharacterOf(spans[i], i > 0 ? spans[i - 1] : null, degrees, tenor, options);
            var ending = EndingOf(spans[i], degrees, tenor);
            kinds.Add(Map(position, character, ending, spans[i], degrees, tenor));
        }
        return kinds.MoveToImmutable();
    }

    private static SpanCharacter CharacterOf(
        CorpusPhraseSpan span,
        CorpusPhraseSpan? previous,
        ImmutableArray<int> degrees,
        int tenor,
        CorpusMeasurementOptions options)
    {
        if (previous is not null && IsIterativeOf(span, previous, degrees, options))
            return SpanCharacter.Iterative;

        double notesPerSyllable = span.SyllableCount > 0
            ? (double)span.NoteIndices.Length / span.SyllableCount
            : span.NoteIndices.Length;
        if (notesPerSyllable >= options.MelismaticNotesPerSyllable)
            return SpanCharacter.Melismatic;

        int onTenor = 0;
        foreach (int idx in span.NoteIndices)
        {
            if (degrees[idx] == tenor) onTenor++;
        }
        if (span.NoteIndices.Length > 0
            && (double)onTenor / span.NoteIndices.Length >= options.RecitationalTenorShare)
            return SpanCharacter.Recitational;

        return SpanCharacter.Plain;
    }

    private static bool IsIterativeOf(
        CorpusPhraseSpan span,
        CorpusPhraseSpan previous,
        ImmutableArray<int> degrees,
        CorpusMeasurementOptions options)
    {
        int a = span.NoteIndices.Length, b = previous.NoteIndices.Length;
        if (a == 0 || b == 0) return false;
        int longer = Math.Max(a, b), shorter = Math.Min(a, b);
        if ((double)(longer - shorter) / longer > options.IterativeLengthTolerance) return false;

        int matches = 0;
        for (int i = 0; i < shorter; i++)
        {
            if (degrees[span.NoteIndices[i]] == degrees[previous.NoteIndices[i]]) matches++;
        }
        return (double)matches / shorter >= options.IterativeMatchShare;
    }

    private static SpanEnding EndingOf(CorpusPhraseSpan span, ImmutableArray<int> degrees, int tenor)
    {
        if (span.NoteIndices.Length == 0) return SpanEnding.Other;
        int last = degrees[span.NoteIndices[^1]];
        if (last == 0) return SpanEnding.Final;
        if (last == tenor) return SpanEnding.Tenor;
        return SpanEnding.Other;
    }

    /// <summary>
    /// The [DESIGNER] mapping table. Kept as one readable switch so the report
    /// can restate it cell by cell and he can order any cell changed.
    /// </summary>
    private static PhraseTypeKind Map(
        SpanPosition position,
        SpanCharacter character,
        SpanEnding ending,
        CorpusPhraseSpan span,
        ImmutableArray<int> degrees,
        int tenor)
    {
        int first = span.NoteIndices.Length > 0 ? degrees[span.NoteIndices[0]] : 0;

        return (position, character) switch
        {
            (SpanPosition.First, SpanCharacter.Melismatic) => PhraseTypeKind.MelismaticIntonation,
            (SpanPosition.First, SpanCharacter.Recitational) => PhraseTypeKind.DirectRecitation,
            (SpanPosition.First, _) when first >= tenor => PhraseTypeKind.Exclamatory,
            (SpanPosition.First, _) when first < 0 => PhraseTypeKind.Intonation,
            (SpanPosition.First, _) when first == 0 => PhraseTypeKind.FinalisIntonation,
            (SpanPosition.First, _) => PhraseTypeKind.Intonation,

            (SpanPosition.Medial, SpanCharacter.Iterative) => PhraseTypeKind.Iterative,
            (SpanPosition.Medial, SpanCharacter.Melismatic) => PhraseTypeKind.OpenMelisma,
            (SpanPosition.Medial, SpanCharacter.Recitational) => PhraseTypeKind.StableRecitation,
            (SpanPosition.Medial, _) when ending == SpanEnding.Final => PhraseTypeKind.Cadential,
            (SpanPosition.Medial, _) when ending == SpanEnding.Tenor => PhraseTypeKind.Bridge,
            (SpanPosition.Medial, _) => PhraseTypeKind.Progressive,

            (SpanPosition.Last, SpanCharacter.Iterative) => PhraseTypeKind.StrophicRepeat,
            (SpanPosition.Last, SpanCharacter.Melismatic) when ending == SpanEnding.Final
                => PhraseTypeKind.ExtendedMelisma,
            (SpanPosition.Last, SpanCharacter.Melismatic) => PhraseTypeKind.Transitional,
            (SpanPosition.Last, SpanCharacter.Recitational) => PhraseTypeKind.DirectCadence,
            (SpanPosition.Last, _) when ending == SpanEnding.Final => PhraseTypeKind.Cadential,
            (SpanPosition.Last, _) => PhraseTypeKind.Transitional,
        };
    }
}
