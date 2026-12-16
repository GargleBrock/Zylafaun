using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

/// <summary>
/// Everything measured from ONE corpus melody: the raw numbers, the ten
/// dimension enums the threshold tables assign from them, and the inferred
/// phrase-kind sequence. Aggregation (rows out of groups) happens in
/// <c>CorpusTemplateRowMeasurementService</c>; nothing here holds melody
/// pitch material beyond the counts (D220).
/// </summary>
public sealed record CorpusMelodyMeasurement
{
    public required string MelodyId { get; init; }
    public required int Mode { get; init; }
    public required CantusGenre Genre { get; init; }

    // Raw numbers.
    public required int NoteCount { get; init; }
    public required int SyllableCount { get; init; }
    public required int PhraseCount { get; init; }
    public required double MeanNotesPerSyllable { get; init; }
    public required int MaxSyllableMelisma { get; init; }
    public required int AmbitusSpan { get; init; }
    public required double TenorShare { get; init; }
    public required double FinalShare { get; init; }
    public required double FormulaEndingShare { get; init; }
    public required double RepeatedFourGramShare { get; init; }
    public required double ApexPositionFraction { get; init; }

    // Modal color (ISS-190, computed from a fresh parse of Raw so pitch
    // identity survives the mode-0 degree re-basing): B notes at any octave,
    // the transcriber-marked flats among them, and — among the UNMARKED B's —
    // those the D233-consumable inference class (Strong) flags.
    public required int BNoteCount { get; init; }
    public required int MarkedFlatCount { get; init; }
    public required int InferredFlatCount { get; init; }

    // The ten dimensions as the threshold tables read them.
    public required MelodicDensity Density { get; init; }
    public required AmbitusClass Ambitus { get; init; }
    public required ContourClass Contour { get; init; }
    public required RecitationDependence Recitation { get; init; }
    public required CadentialGoal Cadence { get; init; }
    public required OrnamentLoad Ornament { get; init; }
    public required FormulaDependence Formula { get; init; }
    public required BoundaryScale Boundary { get; init; }
    public required RepetitionBehavior Repetition { get; init; }
    public required ModeBehavior ModeBehavior { get; init; }

    /// <summary>The inferred phrase-kind sequence (one kind per phrase span).</summary>
    public required ImmutableArray<PhraseTypeKind> PhraseKinds { get; init; }
}

/// <summary>
/// Measures one corpus melody: segments it (the D232 hybrid rule), computes the
/// raw numbers, and assigns the ten dimension enums by the [DESIGNER] threshold
/// tables in <see cref="CorpusMeasurementOptions"/>. Deterministic throughout —
/// no randomness anywhere in the pipeline.
/// </summary>
public static class CorpusMelodyMorphologyMeasurer
{
    public static CorpusMelodyMeasurement Measure(
        CantusChantRecord melody,
        CorpusMeasurementOptions options,
        CadenceDetectionTable cadenceTable)
    {
        if (melody is null) throw new ArgumentNullException(nameof(melody));
        if (options is null) throw new ArgumentNullException(nameof(options));

        var degrees = melody.DegreesFromFinal;
        int tenor = MeasurementReferenceDegrees.RecitationAxisOf(melody);
        var syllables = CorpusSyllableTokenizer.SyllablesOf(melody);
        var spans = MorphologyCorpusPhraseSegmenter.Segment(melody, options, cadenceTable);
        var kinds = CorpusSpanClassifier.ClassifySpans(spans, degrees, tenor, options);

        int n = degrees.Length;
        double meanNotesPerSyllable = syllables.Count > 0 ? (double)n / syllables.Count : n;

        int maxMelisma = 0;
        foreach (var syllable in syllables)
        {
            if (syllable.Count > maxMelisma) maxMelisma = syllable.Count;
        }

        int min = int.MaxValue, max = int.MinValue, apexIndex = 0;
        int onTenor = 0, onFinal = 0;
        for (int i = 0; i < n; i++)
        {
            int d = degrees[i];
            if (d < min) min = d;
            if (d > max) { max = d; apexIndex = i; }
            if (d == tenor) onTenor++;
            if (d == 0) onFinal++;
        }
        int ambitusSpan = n > 0 ? max - min : 0;
        double tenorShare = n > 0 ? (double)onTenor / n : 0;
        double finalShare = n > 0 ? (double)onFinal / n : 0;
        double apexFraction = n > 1 ? (double)apexIndex / (n - 1) : 0.5;

        int cadenceEndings = 0;
        foreach (var span in spans)
        {
            if (span.CutKind == CorpusPhraseCutKind.CadenceMatch) cadenceEndings++;
        }
        // The melody's own ending counts as formulaic when it matches a pattern:
        // re-testing the last span with the segmenter's matcher would re-run the
        // table, so read it off the span kind instead (Cadential/ExtendedMelisma/
        // DirectCadence all imply a measured arrival; keep the simple count).
        double formulaEndingShare = spans.Count > 0 ? (double)cadenceEndings / spans.Count : 0;

        double fourGramShare = RepeatedFourGramShare(degrees);

        var contour = ClassifyContour(degrees, min, max, apexFraction, tenorShare, options);
        var repetition = ClassifyRepetition(melody.Genre, fourGramShare, kinds, options);
        var modeBehavior = ClassifyModeBehavior(tenorShare, finalShare, options);
        var (bNotes, markedFlats, inferredFlats) = MeasureModalColor(melody);

        return new CorpusMelodyMeasurement
        {
            MelodyId = melody.ChantId,
            Mode = melody.Mode,
            Genre = CantusGenreLookup.Parse(melody.Genre),
            NoteCount = n,
            SyllableCount = syllables.Count,
            PhraseCount = spans.Count,
            MeanNotesPerSyllable = meanNotesPerSyllable,
            MaxSyllableMelisma = maxMelisma,
            AmbitusSpan = ambitusSpan,
            TenorShare = tenorShare,
            FinalShare = finalShare,
            FormulaEndingShare = formulaEndingShare,
            RepeatedFourGramShare = fourGramShare,
            ApexPositionFraction = apexFraction,
            BNoteCount = bNotes,
            MarkedFlatCount = markedFlats,
            InferredFlatCount = inferredFlats,

            Density = Band(meanNotesPerSyllable, options.DensityNotesPerSyllableBounds,
                MelodicDensity.Sparse, MelodicDensity.Moderate, MelodicDensity.Dense, MelodicDensity.HighlyOrnate),
            Ambitus = ambitusSpan <= options.AmbitusSpanBounds[0] ? AmbitusClass.Narrow
                : ambitusSpan <= options.AmbitusSpanBounds[1] ? AmbitusClass.Moderate
                : AmbitusClass.Wide,
            Contour = contour,
            Recitation = Band(tenorShare, options.RecitationTenorShareBounds,
                RecitationDependence.None, RecitationDependence.Light,
                RecitationDependence.Strong, RecitationDependence.Dominant),
            Cadence = n > 0 && degrees[n - 1] == 0 ? CadentialGoal.Final
                : n > 0 && degrees[n - 1] == tenor ? CadentialGoal.Tenor
                : n > 0 && degrees[n - 1] == -1 ? CadentialGoal.Subfinal
                : CadentialGoal.Participant,
            Ornament = maxMelisma <= options.OrnamentMaxMelismaBounds[0] ? OrnamentLoad.Low
                : maxMelisma <= options.OrnamentMaxMelismaBounds[1] ? OrnamentLoad.Moderate
                : maxMelisma <= options.OrnamentMaxMelismaBounds[2] ? OrnamentLoad.High
                : OrnamentLoad.Saturated,
            Formula = formulaEndingShare < options.FormulaEndingShareBounds[0] ? FormulaDependence.Free
                : formulaEndingShare < options.FormulaEndingShareBounds[1] ? FormulaDependence.BoundaryFormulas
                : FormulaDependence.Pervasive,
            Boundary = BoundaryScale.Phrase,
            Repetition = repetition,
            ModeBehavior = modeBehavior,
            PhraseKinds = kinds
        };
    }

    private static T Band<T>(double value, ImmutableArray<double> bounds, T a, T b, T c, T d) =>
        value < bounds[0] ? a : value < bounds[1] ? b : value < bounds[2] ? c : d;

    /// <summary>The ISS-190 modal-color counts — see <see cref="FlatColorMeasurement"/>.</summary>
    private static (int BNotes, int Marked, int Inferred) MeasureModalColor(
        CantusChantRecord melody) => FlatColorMeasurement.Measure(melody.ToCatalogueEntry());

    /// <summary>Share of the melody's degree 4-grams that occur more than once.</summary>
    private static double RepeatedFourGramShare(ImmutableArray<int> degrees)
    {
        int grams = degrees.Length - 3;
        if (grams < 2) return 0;
        var counts = new Dictionary<(int, int, int, int), int>();
        for (int i = 0; i < grams; i++)
        {
            var key = (degrees[i], degrees[i + 1], degrees[i + 2], degrees[i + 3]);
            counts[key] = counts.TryGetValue(key, out int c) ? c + 1 : 1;
        }
        int repeated = 0;
        for (int i = 0; i < grams; i++)
        {
            var key = (degrees[i], degrees[i + 1], degrees[i + 2], degrees[i + 3]);
            if (counts[key] > 1) repeated++;
        }
        return (double)repeated / grams;
    }

    private static ContourClass ClassifyContour(
        ImmutableArray<int> degrees, int min, int max, double apexFraction,
        double tenorShare, CorpusMeasurementOptions options)
    {
        if (degrees.Length < 2) return ContourClass.Circling;

        // Tenor oscillation outranks shape: a melody living on the tenor is
        // recitation whatever its apex placement.
        if (tenorShare >= options.RecitationTenorShareBounds[2])
            return ContourClass.TenorOscillation;

        double lo = (1 - options.ArchApexCentralFraction) / 2;
        double hi = 1 - lo;
        int first = degrees[0], last = degrees[^1];
        bool apexCentral = apexFraction >= lo && apexFraction <= hi;
        bool risesBoth = max - first >= options.ContourMinRise && max - last >= options.ContourMinRise;
        if (apexCentral && risesBoth) return ContourClass.Arch;

        int net = last - first;
        if (net <= -options.ContourMinRise) return ContourClass.Descent;
        if (net >= options.ContourMinRise) return ContourClass.Ascent;
        if (last == 0) return ContourClass.FinalDirected;
        return ContourClass.Circling;
    }

    private static RepetitionBehavior ClassifyRepetition(
        string genreCode, double fourGramShare, ImmutableArray<PhraseTypeKind> kinds,
        CorpusMeasurementOptions options)
    {
        bool hasIterative = false;
        foreach (var k in kinds)
        {
            if (k == PhraseTypeKind.Iterative || k == PhraseTypeKind.StrophicRepeat)
            {
                hasIterative = true;
                break;
            }
        }

        if (fourGramShare >= options.RepetitionFourGramShareBounds[1])
        {
            // Strongly repetitive: strophic where the genre repeats whole
            // stanzas (Hymn), paired where it repeats acclamations (Kyrie,
            // Agnus), responsorial where a refrain returns — but genre is only
            // consulted to pick AMONG repetitive kinds, never to assert
            // repetition the numbers did not show.
            var genre = CantusGenreLookup.Parse(genreCode);
            return genre switch
            {
                CantusGenre.Hymn => RepetitionBehavior.Strophic,
                CantusGenre.Kyrie or CantusGenre.AgnusDei or CantusGenre.Sanctus
                    => RepetitionBehavior.Paired,
                CantusGenre.Alleluia => RepetitionBehavior.Responsorial,
                _ => RepetitionBehavior.Reprise
            };
        }
        if (fourGramShare >= options.RepetitionFourGramShareBounds[0] || hasIterative)
            return RepetitionBehavior.Reprise;
        return RepetitionBehavior.Through;
    }

    private static ModeBehavior ClassifyModeBehavior(
        double tenorShare, double finalShare, CorpusMeasurementOptions options)
    {
        if (tenorShare + finalShare < options.ModeBehaviorPolarizedShare)
            return ModeBehavior.Weak;
        if (tenorShare - finalShare >= options.ModeBehaviorTenorLead)
            return ModeBehavior.TenorDominant;
        if (finalShare - tenorShare >= options.ModeBehaviorTenorLead)
            return ModeBehavior.FinalDominant;
        return ModeBehavior.Polarized;
    }
}
