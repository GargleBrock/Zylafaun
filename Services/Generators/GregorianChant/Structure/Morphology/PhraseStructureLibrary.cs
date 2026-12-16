using System;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

/// <summary>
/// One idiomatic phrase-structure template: a base phrase sequence plus the
/// morphology fingerprint (<see cref="Baseline"/>) it represents, a genre-relative
/// phrase-count band, and any signature phrases protected from dimension-driven removal.
///
/// <para>The matcher (<c>PhraseStructureMatcher</c>) picks the row whose
/// <see cref="Baseline"/> dimensions are nearest a unit's profile; the transform
/// (<c>PhraseStructureTransform</c>) then applies the residual dimension delta
/// (unit.dimensions − row.Baseline.dimensions). This is the morphology-driven phrase-structure
/// model that replaces the collapsed-kind lookup in
/// <c>GenrePhraseConfiguration</c>. See ISSUES.md.</para>
/// </summary>
public sealed record TemplateRow
{
    /// <summary>The idiomatic base phrase sequence before dimension-driven inflection.</summary>
    public required ImmutableArray<PhraseTypeKind> PhraseSequence { get; init; }

    /// <summary>
    /// The morphology dimension vector this template represents. The transform applies
    /// only the delta between a unit's dimensions and this baseline, so a unit whose dimensions
    /// equal the baseline yields the sequence unchanged.
    /// </summary>
    public required MelodicMorphologyProfile Baseline { get; init; }

    /// <summary>Genre-relative minimum phrase count after inflection (≥ 2).</summary>
    public required int MinPhrases { get; init; }

    /// <summary>Genre-relative maximum phrase count after inflection.</summary>
    public required int MaxPhrases { get; init; }

    /// <summary>
    /// Phrases that define this genre's identity and are protected from dimension-driven
    /// removal (in addition to the inferred first-Initial / last-Terminal anchors).
    /// Empty by default; populated only where matching proves insufficient to keep
    /// idiom. See the anchor decision in ISSUES.md.
    /// </summary>
    public ImmutableArray<PhraseTypeKind> SignaturePhrases { get; init; } = ImmutableArray<PhraseTypeKind>.Empty;
}

/// <summary>
/// Registry of <see cref="TemplateRow"/> templates the matcher chooses from.
/// Phase 0 seeds the six live rows (one per morphology preset), reproducing the
/// sequences the current collapsed-kind lookup yields so Δ=0 output stays
/// equivalent. Later phases expand this to the full corrected set with distinct
/// per-row baseline dimension vectors.
/// </summary>
public static class PhraseStructureLibrary
{
    /// <summary>All template rows the matcher can select from.</summary>
    public static ImmutableArray<TemplateRow> Rows { get; } = BuildRows();

    /// <summary>
    /// Genre-relative default count band: shrink by one (floor 2), grow by half
    /// the base count (rounded up). Per-row overridable in <see cref="BuildRows"/>.
    /// </summary>
    private static (int Min, int Max) DefaultBand(int baseCount) =>
        (Math.Max(2, baseCount - 1), baseCount + (baseCount + 1) / 2);

    private static TemplateRow Row(MorphologyPresetKind preset, params PhraseTypeKind[] sequence)
    {
        var (min, max) = DefaultBand(sequence.Length);
        return new TemplateRow
        {
            PhraseSequence = [.. sequence],
            Baseline = MorphologyPresetRegistry.Get(preset),
            MinPhrases = min,
            MaxPhrases = max
        };
    }

    /// <summary>
    /// A CORPUS-MEASURED row (D232, approved 2026-08-25): the sequence is the
    /// preset's measured default sequence, the band is the measured P10–P90
    /// phrase-count band, and the anchors are the measured signature kinds. The
    /// numbers come from "Design, etc/MORPHOLOGY_CORPUS_ROWS.md"; the
    /// <c>CorpusMeasuredRows</c> test re-runs the pipeline and fails if the
    /// library drifts from what the corpus measures.
    /// </summary>
    private static TemplateRow MeasuredRow(
        MorphologyPresetKind preset, int minPhrases, int maxPhrases,
        params PhraseTypeKind[] anchors)
    {
        var baseline = MorphologyPresetRegistry.Get(preset);
        return new TemplateRow
        {
            PhraseSequence = baseline.DefaultPhraseSequence,
            Baseline = baseline,
            MinPhrases = minPhrases,
            MaxPhrases = maxPhrases,
            SignaturePhrases = [.. anchors]
        };
    }

    private static ImmutableArray<TemplateRow> BuildRows() =>
    [
        // Compact Modal ← Antiphon: CORPUS-MEASURED (D232; 86 melodies, band
        // P10–P90 = 3–10, signature anchor Cadential).
        MeasuredRow(MorphologyPresetKind.CompactModal, 3, 10,
            PhraseTypeKind.Cadential),

        // Recitational Axis ← Psalm Tone: intonation, recitation, termination.
        Row(MorphologyPresetKind.RecitationalAxis,
            PhraseTypeKind.Intonation,
            PhraseTypeKind.FormulaicRecitation,
            PhraseTypeKind.DirectCadence),

        // Ornate Formula Chain ← Gradual: centonized ascent to a soloistic climax.
        Row(MorphologyPresetKind.OrnateFormulaChain,
            PhraseTypeKind.DeepIntonation,
            PhraseTypeKind.FormulaicCadence,
            PhraseTypeKind.Climactic,
            PhraseTypeKind.MelismaticBridge,
            PhraseTypeKind.Climactic,
            PhraseTypeKind.FormulaicCadence),

        // Long Linear Continuity ← Credo: long, even, frequent moderate cadences.
        Row(MorphologyPresetKind.LongLinearContinuity,
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential),

        // Patterned Repetition ← Hymn: CORPUS-MEASURED (D232; 326 melodies,
        // band P10–P90 = 3–6, no anchor reached the share bound).
        MeasuredRow(MorphologyPresetKind.PatternedRepetition, 3, 6),

        // Extended Formula Chain ← Tract: long through-composed formulaic verse-chain.
        Row(MorphologyPresetKind.ExtendedFormulaChain,
            PhraseTypeKind.FormulaicInitium,
            PhraseTypeKind.FormulaicRecitation,
            PhraseTypeKind.FormulaicMedial,
            PhraseTypeKind.FormulaicCadence),

        // Responsorial Refrain ← Responsory: ornate refrain-and-return.
        Row(MorphologyPresetKind.ResponsorialRefrain,
            PhraseTypeKind.MelismaticIntonation,
            PhraseTypeKind.FormulaicMedial,
            PhraseTypeKind.OpenMelisma,
            PhraseTypeKind.FormulaicCadence),

        // Melismatic Refrain ← Alleluia: CORPUS-MEASURED (D232; 526 melodies,
        // band P10–P90 = 2–2, no anchor reached the share bound).
        MeasuredRow(MorphologyPresetKind.MelismaticRefrain, 2, 2),

        // Paired Acclamation ← Kyrie: paired/repeated acclamatory contour units.
        Row(MorphologyPresetKind.PairedAcclamation,
            PhraseTypeKind.MetricHead,
            PhraseTypeKind.Progressive,
            PhraseTypeKind.Cadential,
            PhraseTypeKind.Iterative),

        // Free ← Inventio: user-defined / unbiased.
        Row(MorphologyPresetKind.Free,
            PhraseTypeKind.Inventio,
            PhraseTypeKind.MediatioInventa,
            PhraseTypeKind.Terminatio),

        // Benedicamus Domino: a NEW corpus-measured row (D232; 318 melodies).
        // No morphology preset corresponds — the baseline is its own profile,
        // reachable by dimension distance only; the corpus tag serves the
        // corpus-fitting subsystem. RE-LANDED 2026-09-07 under D295: the
        // ISS-228 repair restored these melodies' second statements, and the
        // re-measured row moved on Density, Ambitus, Ornament, and the base
        // sequence. The measured median is now TWO phrases and the band 2–3 is
        // measured directly (P10–P90), agreeing with his 2026-08-25 floor-of-2
        // ruling instead of needing its clamp. RE-LANDED 2026-11-08 under D465's
        // first amendment (ISS-253 Step 1): the syllables are read by the melody
        // parser's walk; the old span map stopped at the first interior barline, so
        // 78 of these melodies had been read as one long melisma. The row moved on
        // Density (HighlyOrnate → Dense), Formula (Free → BoundaryFormulas), the
        // base sequence (… → ExtendedMelisma became … → Cadential) and the band
        // (2–3 became 2–4).
        new TemplateRow
        {
            PhraseSequence =
            [
                PhraseTypeKind.FinalisIntonation,
                PhraseTypeKind.Cadential
            ],
            Baseline = new MelodicMorphologyProfile
            {
                Preset = MorphologyPresetKind.Free,
                DisplayName = "Benedicamus Domino",
                Description = "Corpus-measured short dismissal chant: moderate ambitus, dense, through-composed, closing on the final.",
                Mode = ModeBehavior.Polarized,                // measured, 51%
                Density = MelodicDensity.Dense,               // measured, 45% (2.75 notes/syllable)
                Ambitus = AmbitusClass.Moderate,              // measured, 57% (6 degrees)
                Contour = ContourClass.Arch,                  // measured, 53%
                Recitation = RecitationDependence.Light,      // measured, 55% (tenor share 21%)
                Cadence = CadentialGoal.Final,                // measured, 96%
                Ornament = OrnamentLoad.Saturated,            // measured, 35% (longest melisma 9)
                Formula = FormulaDependence.BoundaryFormulas, // measured, 59% (matched endings 50%)
                Boundary = BoundaryScale.Phrase,              // pipeline value (unmeasured dimension)
                Repetition = RepetitionBehavior.Through,      // measured, 64% (repeated 4-grams 15%)
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.FinalisIntonation,
                    PhraseTypeKind.Cadential
                ],
                CorpusGenre = CorpusGenreTag.BenedicamusDomino
            },
            MinPhrases = 2,
            MaxPhrases = 4
        },
    ];
}
