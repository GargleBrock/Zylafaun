using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling D232 (2026-08-24): Phase 4 of the morphology phrase-structure engine
// sources its template rows by MEASURING the embedded Cantus corpus. His
// accepted design (same day): hybrid phrase segmentation (cadence-detected cuts
// with a note-count fallback), one measured row per corpus genre with mode kept
// as a reported statistic, and a measured row REPLACES the hand-authored row
// covering the same ground. Aggregate numbers only (D220): no melody material
// enters a row — only dimension values, phrase-kind names, and counts.
//
// EVERY number in this file is a [DESIGNER] value (his 2026-08-13 order:
// hard-coded weights are knob candidates, name them). Each is surfaced in the
// measurement report (CorpusTemplateRowMeasurementService.RenderMarkdown) for
// his review BEFORE any measured row is written into PhraseStructureLibrary.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// The knobs of the corpus morphology measurement pipeline (D232). One record,
/// so a report can print exactly the values that produced it.
/// </summary>
public sealed record CorpusMeasurementOptions
{
    public static CorpusMeasurementOptions Default { get; } = new();

    // ── Entries the source left without a mode (mode 0) ─────────────────────
    //
    // 1,018 of the 2,132 corpus entries carry mode 0. Among FULL melodies the
    // mode-0 population is 748, dominated by the 527 Alleluias ("msch" ids),
    // which carry no mode at all. (The Kyrie/Sanctus/Agnus/Gloria entries are a
    // separate matter: ALL of them are single-dash "mmel"/"mtha" incipit tokens
    // of ~10 notes, not full melodies, so they never reach measurement
    // whatever this knob says.) CantusHeuristicModeInferenceService was
    // evaluated for this pipeline on 2026-08-25 and REJECTED: calibrated
    // against the 655 known-mode full melodies it is 40% exact at confidence
    // ≥0.25 (n=276) and 64% at ≥0.35 (n=48) — and at the corpus builder's 0.70
    // threshold it assigns nothing at all (its softmax confidences top out
    // near 0.5). Measured rows will not stand on mode labels of that quality.
    // Instead a mode-0 melody is measured under two [DESIGNER] assumptions,
    // both his to rule on:
    //   • FINAL = LAST NOTE: its degrees are re-based to its own final pitch
    //     (in this repertory a melody ends on its final; degrees stored for a
    //     mode-0 entry were computed against a default final and do not read
    //     as degrees-from-final).
    //   • EMPIRICAL RECITATION AXIS: where the modal tenor would be consulted
    //     (recitation share, tenor-cadence cuts, span classification), the
    //     melody's most frequent degree ABOVE the final stands in for it.
    // Consequence stated plainly: for a mode-0 melody the Cadence dimension is
    // the assumption (last note = final), not a measurement.

    /// <summary>
    /// [DESIGNER] Whether mode-0 full melodies are measured under the two
    /// assumptions above (true), or excluded — which forfeits Alleluia and
    /// Kyrie rows entirely (false). Default true.
    /// </summary>
    public bool IncludeModeZeroMelodies { get; init; } = true;

    // ── Segmentation (the hybrid rule, his choice 1b(c)) ────────────────────

    /// <summary>
    /// [DESIGNER] Fewest notes a phrase span must hold before a cadence match may
    /// cut it. Guards against cutting on an incidental two-note figure. Default 6.
    /// </summary>
    public int CadenceCutMinSpanNotes { get; init; } = 6;

    /// <summary>
    /// [DESIGNER] Ceiling: a span reaching this many notes is cut at the next
    /// syllable boundary even without a cadence match (the note-count fallback).
    /// Default 20.
    /// </summary>
    public int MaxSpanNotes { get; init; } = 20;

    /// <summary>
    /// [DESIGNER] A final span shorter than this fraction of
    /// <see cref="MaxSpanNotes"/> folds into its predecessor (the same tail rule
    /// the D221 cantus-firmus supply uses, restated against the ceiling).
    /// Default 0.25 (5 notes at the default ceiling).
    /// </summary>
    public double TailFoldFraction { get; init; } = 0.25;

    // ── Span classification (span → phrase-kind, the [DESIGNER] table) ──────

    /// <summary>
    /// [DESIGNER] A span whose mean notes-per-syllable reaches this value is
    /// classified Melismatic. Default 4.0.
    /// </summary>
    public double MelismaticNotesPerSyllable { get; init; } = 4.0;

    /// <summary>
    /// [DESIGNER] A span with at least this share of its notes on the modal
    /// tenor is classified Recitational. Default 0.5.
    /// </summary>
    public double RecitationalTenorShare { get; init; } = 0.5;

    /// <summary>
    /// [DESIGNER] A span is Iterative when its degree sequence matches the
    /// previous span's at this share of aligned positions (over the shorter
    /// length) and the lengths differ by no more than
    /// <see cref="IterativeLengthTolerance"/>. Default 0.7.
    /// </summary>
    public double IterativeMatchShare { get; init; } = 0.7;

    /// <summary>[DESIGNER] See <see cref="IterativeMatchShare"/>. Default 0.3 (30%).</summary>
    public double IterativeLengthTolerance { get; init; } = 0.3;

    // ── Dimension thresholds (numbers → enum values, the [DESIGNER] tables) ─

    /// <summary>
    /// [DESIGNER] Melody-level mean notes-per-syllable bounds for
    /// <c>MelodicDensity</c>: below the first = Sparse, below the second =
    /// Moderate, below the third = Dense, else HighlyOrnate — the traditional
    /// syllabic / neumatic / melismatic bands, with a top split.
    /// Defaults 1.5 / 2.5 / 4.5.
    /// </summary>
    public ImmutableArray<double> DensityNotesPerSyllableBounds { get; init; } = [1.5, 2.5, 4.5];

    /// <summary>
    /// [DESIGNER] Ambitus span (highest − lowest degree) bounds for
    /// <c>AmbitusClass</c>: at most the first = Narrow, at most the second =
    /// Moderate, else Wide. Defaults 5 / 8.
    /// </summary>
    public ImmutableArray<int> AmbitusSpanBounds { get; init; } = [5, 8];

    /// <summary>
    /// [DESIGNER] Melody-level tenor-share bounds for <c>RecitationDependence</c>:
    /// below the first = None, below the second = Light, below the third =
    /// Strong, else Dominant. Defaults 0.10 / 0.25 / 0.45.
    /// </summary>
    public ImmutableArray<double> RecitationTenorShareBounds { get; init; } = [0.10, 0.25, 0.45];

    /// <summary>
    /// [DESIGNER] Melody-level ornament bounds on the longest single-syllable
    /// melisma for <c>OrnamentLoad</c>: at most the first = Low, at most the
    /// second = Moderate, at most the third = High, else Saturated.
    /// Defaults 3 / 6 / 12.
    /// </summary>
    public ImmutableArray<int> OrnamentMaxMelismaBounds { get; init; } = [3, 6, 12];

    /// <summary>
    /// [DESIGNER] Share of phrase-span endings matching a cadence-table pattern,
    /// bounds for <c>FormulaDependence</c>: below the first = Free, below the
    /// second = BoundaryFormulas, else Pervasive. Defaults 0.35 / 0.75.
    /// </summary>
    public ImmutableArray<double> FormulaEndingShareBounds { get; init; } = [0.35, 0.75];

    /// <summary>
    /// [DESIGNER] Share of degree 4-grams that recur within the melody, bounds
    /// for repetition strength: a melody at or above the second bound is
    /// structurally repetitive (Strophic/Paired by genre shape), at or above the
    /// first shows partial return (Reprise), else Through.
    /// Defaults 0.25 / 0.5.
    /// </summary>
    public ImmutableArray<double> RepetitionFourGramShareBounds { get; init; } = [0.25, 0.5];

    /// <summary>
    /// [DESIGNER] Contour classification: the melody is an Arch when its apex
    /// lies inside this central fraction of its length (e.g. 0.2–0.8 at the
    /// default 0.6) and both ends sit below the apex by at least
    /// <see cref="ContourMinRise"/> degrees. Default 0.6.
    /// </summary>
    public double ArchApexCentralFraction { get; init; } = 0.6;

    /// <summary>[DESIGNER] Minimum rise (degrees) either side of the apex for an Arch. Default 3.</summary>
    public int ContourMinRise { get; init; } = 3;

    /// <summary>
    /// [DESIGNER] Mode-behavior polarization: final-plus-tenor share at or above
    /// this = the poles organize the melody. With tenor share at least
    /// <see cref="ModeBehaviorTenorLead"/> more than final share, TenorDominant;
    /// with the reverse lead, FinalDominant; otherwise Polarized. Below the
    /// combined bound = Weak. Defaults 0.35 and 0.15.
    /// </summary>
    public double ModeBehaviorPolarizedShare { get; init; } = 0.35;

    /// <summary>[DESIGNER] See <see cref="ModeBehaviorPolarizedShare"/>. Default 0.15.</summary>
    public double ModeBehaviorTenorLead { get; init; } = 0.15;

    // ── Aggregation (rows out of groups) ────────────────────────────────────

    /// <summary>
    /// [DESIGNER] Fewest melodies a genre group needs before a measured row is
    /// proposed from it. Default 60 (admits Antiphon at 86; excludes Gloria at
    /// 42 and the singleton Responsory/Communion entries).
    /// </summary>
    public int MinMelodiesPerRow { get; init; } = 60;

    /// <summary>[DESIGNER] Lower percentile of phrase counts for the count band. Default 10.</summary>
    public int CountBandLowPercentile { get; init; } = 10;

    /// <summary>[DESIGNER] Upper percentile of phrase counts for the count band. Default 90.</summary>
    public int CountBandHighPercentile { get; init; } = 90;

    /// <summary>
    /// [DESIGNER] A non-boundary phrase kind present in at least this share of a
    /// group's melodies is proposed as a signature anchor. Default 0.8.
    /// </summary>
    public double SignatureAnchorShare { get; init; } = 0.8;
}
