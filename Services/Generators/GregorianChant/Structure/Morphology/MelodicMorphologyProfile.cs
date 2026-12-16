using System.Collections.Frozen;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Navigation;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

/// <summary>
/// Identifies one of the pre-baked morphology presets the user can choose from
/// the chant unit palette. The user sees only the descriptive name; the
/// associated <see cref="MelodicMorphologyProfile"/> carries the actual dimension
/// values plus an internal <see cref="CorpusGenreTag"/> default.
/// </summary>
public enum MorphologyPresetKind
{
    /// <summary>Free / undefined unit; user-chosen dimensions, no preset bias.</summary>
    Free,

    /// <summary>Short, clear final–tenor polarity, moderate ornament density.</summary>
    CompactModal,

    /// <summary>Tenor-dominated, narrow ambitus, formulaic openings and endings.</summary>
    RecitationalAxis,

    /// <summary>High formula dependence, dense surface, formula-specific cadences.</summary>
    OrnateFormulaChain,

    /// <summary>Long linear continuity with frequent moderate cadences.</summary>
    LongLinearContinuity,

    /// <summary>Repeated or paired contour units, reusable melodic skeleton.</summary>
    PatternedRepetition,

    /// <summary>
    /// Through-composed chain built pervasively from reusable formulas over a
    /// large span — denser and longer than bare recitation, but not soloistic.
    /// </summary>
    ExtendedFormulaChain,

    /// <summary>
    /// Ornate material organized as a refrain-and-return (responsorial) form.
    /// </summary>
    ResponsorialRefrain,

    /// <summary>
    /// Refrain form crowned by a signature terminal melisma (a jubilus-type
    /// closing flourish); the most ornate of the refrain categories.
    /// </summary>
    MelismaticRefrain,

    /// <summary>
    /// Moderate acclamatory material whose identity is paired / repeated
    /// contour units rather than through-motion.
    /// </summary>
    PairedAcclamation
}

/// <summary>
/// Extension helpers for <see cref="MorphologyPresetKind"/>.
/// </summary>
public static class MorphologyPresetKindExtensions
{
    /// <summary>
    /// A short, purely-musical abbreviation for timeline display. Describes the
    /// melodic shape / form — never a liturgical genre. User-built (Free)
    /// profiles show "Free".
    /// </summary>
    public static string Abbreviation(this MorphologyPresetKind preset) => preset switch
    {
        MorphologyPresetKind.CompactModal => "Arch",
        MorphologyPresetKind.RecitationalAxis => "Recit",
        MorphologyPresetKind.ExtendedFormulaChain => "ExFml",
        MorphologyPresetKind.OrnateFormulaChain => "Solo",
        MorphologyPresetKind.LongLinearContinuity => "Linr",
        MorphologyPresetKind.ResponsorialRefrain => "Resp",
        MorphologyPresetKind.MelismaticRefrain => "Jubil",
        MorphologyPresetKind.PatternedRepetition => "Strph",
        MorphologyPresetKind.PairedAcclamation => "Pair",
        MorphologyPresetKind.Free => "Free",
        _ => "?"
    };
}

/// <summary>
/// Describes a chant unit (Level 1) purely in melodic-morphological terms.
/// Replaces the previous liturgical-genre identity. The user edits the dimensions
/// directly; the <see cref="CorpusGenre"/> tag is set by the chosen preset and
/// used only by the centonization / corpus-fitting subsystem to filter source
/// material — it is never displayed.
/// </summary>
public sealed record MelodicMorphologyProfile
{
    /// <summary>
    /// The preset this profile was instantiated from. <see cref="MorphologyPresetKind.Free"/>
    /// when the user constructed the profile from scratch.
    /// </summary>
    public required MorphologyPresetKind Preset { get; init; }

    /// <summary>Human-readable name shown to the user (preset name or user override).</summary>
    public required string DisplayName { get; init; }

    /// <summary>Brief description shown in tooltips and the properties dialog.</summary>
    public required string Description { get; init; }

    public required ModeBehavior Mode { get; init; }
    public required MelodicDensity Density { get; init; }
    public required AmbitusClass Ambitus { get; init; }
    public required ContourClass Contour { get; init; }
    public required RecitationDependence Recitation { get; init; }
    public required CadentialGoal Cadence { get; init; }
    public required OrnamentLoad Ornament { get; init; }
    public required FormulaDependence Formula { get; init; }
    public required BoundaryScale Boundary { get; init; }
    public required RepetitionBehavior Repetition { get; init; }

    /// <summary>
    /// Default phrase sequence used when materializing the unit into phrase nodes.
    /// Salvaged from the previous per-genre defaults so existing behavior is preserved.
    /// </summary>
    public required ImmutableArray<PhraseTypeKind> DefaultPhraseSequence { get; init; }

    /// <summary>
    /// Internal corpus-search tag. Read only by the corpus-fitting subsystem.
    /// Never surfaced in the UI. Defaults to <see cref="CorpusGenreTag.Undefined"/>
    /// for user-built profiles.
    /// </summary>
    public required CorpusGenreTag CorpusGenre { get; init; }

    /// <summary>
    /// True when all ten morphology dimensions match <paramref name="other"/>, ignoring
    /// the identity fields (Preset, DisplayName, Description, CorpusGenre,
    /// DefaultPhraseSequence). Used to decide whether a unit's dimensions still equal a
    /// preset/baseline — e.g. to show a Custom-vs-Default state.
    /// </summary>
    public bool HasSameDimensions(MelodicMorphologyProfile? other) =>
        other is not null
        && Mode == other.Mode && Density == other.Density && Ambitus == other.Ambitus
        && Contour == other.Contour && Recitation == other.Recitation && Cadence == other.Cadence
        && Ornament == other.Ornament && Formula == other.Formula && Boundary == other.Boundary
        && Repetition == other.Repetition;
}

/// <summary>
/// Registry of pre-baked morphology presets the user can pick from the palette.
/// Each preset bakes in a default <see cref="CorpusGenreTag"/> so the corpus-fitter
/// has a search key without the user ever seeing it.
/// </summary>
public static class MorphologyPresetRegistry
{
    private static readonly FrozenDictionary<MorphologyPresetKind, MelodicMorphologyProfile> _presets =
        BuildPresets();

    /// <summary>All presets in palette order.</summary>
    public static IReadOnlyList<MelodicMorphologyProfile> All { get; } =
        _presets.Values.ToImmutableArray();

    /// <summary>Returns the preset profile for the given kind.</summary>
    public static MelodicMorphologyProfile Get(MorphologyPresetKind kind) =>
        _presets.TryGetValue(kind, out var profile)
            ? profile
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, $"No preset registered for {kind}");

    /// <summary>The default profile used when nothing has been chosen.</summary>
    public static MelodicMorphologyProfile Default => Get(MorphologyPresetKind.CompactModal);

    private static FrozenDictionary<MorphologyPresetKind, MelodicMorphologyProfile> BuildPresets()
    {
        var dict = new Dictionary<MorphologyPresetKind, MelodicMorphologyProfile>
        {
            // Free: user-built, no bias. Corpus search is unfiltered.
            [MorphologyPresetKind.Free] = new()
            {
                Preset = MorphologyPresetKind.Free,
                DisplayName = "Free",
                Description = "User-defined morphology with no preset bias.",
                Mode = ModeBehavior.Weak,
                Density = MelodicDensity.Moderate,
                Ambitus = AmbitusClass.Moderate,
                Contour = ContourClass.Arch,
                Recitation = RecitationDependence.Light,
                Cadence = CadentialGoal.Final,
                Ornament = OrnamentLoad.Moderate,
                Formula = FormulaDependence.Free,
                Boundary = BoundaryScale.Phrase,
                Repetition = RepetitionBehavior.Through,
                DefaultPhraseSequence = ImmutableArray<PhraseTypeKind>.Empty,
                CorpusGenre = CorpusGenreTag.Undefined
            },

            // Compact modal: short, clear final–tenor polarity, moderate ornament.
            // Corpus tag: Antiphon — the canonical short, mode-declaring repertory.
            // D232 (2026-08-25): dimensions and default sequence are CORPUS-MEASURED
            // over the 86 full antiphon melodies — the approved report is
            // "Design, etc/MORPHOLOGY_CORPUS_ROWS.md". Boundary is NOT measured
            // (the pipeline pins it), so it keeps its hand value.
            [MorphologyPresetKind.CompactModal] = new()
            {
                Preset = MorphologyPresetKind.CompactModal,
                DisplayName = "Compact Arch",
                Description = "Short fragment with clear final–tenor polarity and moderate ornament density.",
                Mode = ModeBehavior.Weak,                     // measured, 34%
                Density = MelodicDensity.Moderate,            // measured, 51% (1.5 notes/syllable)
                Ambitus = AmbitusClass.Moderate,              // measured, 72% (6 degrees)
                Contour = ContourClass.Arch,                  // measured, 67%
                Recitation = RecitationDependence.Light,      // measured, 60% (tenor share 14%)
                Cadence = CadentialGoal.Final,                // measured, 99%
                Ornament = OrnamentLoad.Moderate,             // measured, 45% (longest melisma 4)
                Formula = FormulaDependence.Pervasive,        // measured, 63% (matched endings 75%)
                Boundary = BoundaryScale.Phrase,              // hand value (unmeasured)
                Repetition = RepetitionBehavior.Reprise,      // measured, 59% (repeated 4-grams 28%)
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.Intonation,
                    PhraseTypeKind.Cadential,
                    PhraseTypeKind.Cadential,
                    PhraseTypeKind.Cadential,
                    PhraseTypeKind.Cadential
                ],
                CorpusGenre = CorpusGenreTag.Antiphon
            },

            // Recitational axis: tenor-dominated, narrow ambitus, formulaic boundaries.
            // Corpus tag: PsalmTone — the canonical recitation repertory.
            [MorphologyPresetKind.RecitationalAxis] = new()
            {
                Preset = MorphologyPresetKind.RecitationalAxis,
                DisplayName = "Tenor Recitation",
                Description = "Tenor-dominated, narrow ambitus, formulaic openings and endings.",
                Mode = ModeBehavior.TenorDominant,
                Density = MelodicDensity.Sparse,
                Ambitus = AmbitusClass.Narrow,
                Contour = ContourClass.TenorOscillation,
                Recitation = RecitationDependence.Dominant,
                Cadence = CadentialGoal.Tenor,
                Ornament = OrnamentLoad.Low,
                Formula = FormulaDependence.BoundaryFormulas,
                Boundary = BoundaryScale.Phrase,
                Repetition = RepetitionBehavior.Through,
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.Intonation,
                    PhraseTypeKind.StableRecitation,
                    PhraseTypeKind.FormulaicRecitation,
                    PhraseTypeKind.DirectCadence
                ],
                CorpusGenre = CorpusGenreTag.PsalmTone
            },

            // Ornate formula chain: high formula dependence, dense surface.
            // Corpus tag: Gradual — the canonical highly-formulaic ornate repertory.
            [MorphologyPresetKind.OrnateFormulaChain] = new()
            {
                Preset = MorphologyPresetKind.OrnateFormulaChain,
                DisplayName = "Ornate Soloistic",
                Description = "Dense, soloistic, through-composed melisma chain with formula-specific cadences.",
                Mode = ModeBehavior.FormulaSubordinated,
                Density = MelodicDensity.HighlyOrnate,
                Ambitus = AmbitusClass.Wide,
                Contour = ContourClass.FormulaChain,
                Recitation = RecitationDependence.Light,
                Cadence = CadentialGoal.FormulaSpecific,
                Ornament = OrnamentLoad.High,
                Formula = FormulaDependence.Pervasive,
                Boundary = BoundaryScale.LargerSpan,
                Repetition = RepetitionBehavior.Through,
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.MelismaticIntonation,
                    PhraseTypeKind.FormulaicMedial,
                    PhraseTypeKind.OpenMelisma,
                    PhraseTypeKind.FormulaicRecitation,
                    PhraseTypeKind.FormulaicCadence
                ],
                CorpusGenre = CorpusGenreTag.Gradual
            },

            // Long linear continuity: long span, even surface, frequent moderate cadences.
            // Corpus tag: Credo — the canonical long-span, evenly-paced repertory.
            [MorphologyPresetKind.LongLinearContinuity] = new()
            {
                Preset = MorphologyPresetKind.LongLinearContinuity,
                DisplayName = "Linear Continuity",
                Description = "Long linear motion with frequent moderate cadences and even surface activity.",
                Mode = ModeBehavior.Polarized,
                Density = MelodicDensity.Moderate,
                Ambitus = AmbitusClass.Moderate,
                Contour = ContourClass.Arch,
                Recitation = RecitationDependence.Strong,
                Cadence = CadentialGoal.Mediant,
                Ornament = OrnamentLoad.Low,
                Formula = FormulaDependence.BoundaryFormulas,
                Boundary = BoundaryScale.LargerSpan,
                Repetition = RepetitionBehavior.Through,
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.Intonation,
                    PhraseTypeKind.StableRecitation,
                    PhraseTypeKind.MetricRecitation,
                    PhraseTypeKind.DirectCadence
                ],
                CorpusGenre = CorpusGenreTag.Credo
            },

            // Patterned repetition: paired contour units, reusable melodic skeleton.
            // Corpus tag: Hymn — the canonical strophic, reusable-skeleton repertory.
            // D232 (2026-08-25): dimensions and default sequence are CORPUS-MEASURED
            // over the 326 full hymn melodies — the approved report is
            // "Design, etc/MORPHOLOGY_CORPUS_ROWS.md". Boundary is NOT measured
            // (the pipeline pins it), so it keeps its hand value. Note: the
            // measured Repetition winner is Reprise (48%), not Strophic — the
            // DisplayName keeps its hand wording until he renames it.
            [MorphologyPresetKind.PatternedRepetition] = new()
            {
                Preset = MorphologyPresetKind.PatternedRepetition,
                DisplayName = "Strophic Skeleton",
                Description = "Repeated or paired contour units with a reusable melodic skeleton.",
                Mode = ModeBehavior.Weak,                     // measured, 56%
                Density = MelodicDensity.Sparse,              // measured, 63% (1.42 notes/syllable)
                Ambitus = AmbitusClass.Moderate,              // measured, 73% (7 degrees)
                Contour = ContourClass.Arch,                  // measured, 72%
                Recitation = RecitationDependence.Light,      // measured, 50% (tenor share 12%)
                Cadence = CadentialGoal.Final,                // measured, 88%
                Ornament = OrnamentLoad.Low,                  // measured, 56% (longest melisma 3)
                Formula = FormulaDependence.Pervasive,        // measured, 69% (matched endings 75%)
                Boundary = BoundaryScale.Phrase,              // hand value (unmeasured)
                Repetition = RepetitionBehavior.Reprise,      // measured, 48% (repeated 4-grams 31%)
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.FinalisIntonation,
                    PhraseTypeKind.Cadential,
                    PhraseTypeKind.Cadential,
                    PhraseTypeKind.Cadential,
                    PhraseTypeKind.Cadential
                ],
                CorpusGenre = CorpusGenreTag.Hymn
            },

            // Extended formula chain: long through-composed chain built pervasively
            // from formulas — denser/longer than bare recitation but not soloistic.
            // Corpus tag: Tract — the canonical extended formulaic verse-chain.
            [MorphologyPresetKind.ExtendedFormulaChain] = new()
            {
                Preset = MorphologyPresetKind.ExtendedFormulaChain,
                DisplayName = "Extended Formula Chain",
                Description = "Long through-composed chain built pervasively from formulas; denser and longer than bare recitation, but not soloistic.",
                Mode = ModeBehavior.FormulaSubordinated,
                Density = MelodicDensity.Dense,
                Ambitus = AmbitusClass.Moderate,
                Contour = ContourClass.FormulaChain,
                Recitation = RecitationDependence.Strong,
                Cadence = CadentialGoal.FormulaSpecific,
                Ornament = OrnamentLoad.Moderate,
                Formula = FormulaDependence.Pervasive,
                Boundary = BoundaryScale.LargerSpan,
                Repetition = RepetitionBehavior.Through,
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.FormulaicInitium,
                    PhraseTypeKind.FormulaicRecitation,
                    PhraseTypeKind.FormulaicMedial,
                    PhraseTypeKind.FormulaicCadence
                ],
                CorpusGenre = CorpusGenreTag.Tract
            },

            // Responsorial refrain: ornate material organized as a refrain-and-return.
            // Corpus tag: Responsory — the canonical responsorial repertory.
            [MorphologyPresetKind.ResponsorialRefrain] = new()
            {
                Preset = MorphologyPresetKind.ResponsorialRefrain,
                DisplayName = "Responsorial Refrain",
                Description = "Ornate material organized as a refrain-and-return (responsorial) form.",
                Mode = ModeBehavior.FormulaSubordinated,
                Density = MelodicDensity.Dense,
                Ambitus = AmbitusClass.Wide,
                Contour = ContourClass.FormulaChain,
                Recitation = RecitationDependence.Light,
                Cadence = CadentialGoal.FormulaSpecific,
                Ornament = OrnamentLoad.High,
                Formula = FormulaDependence.Pervasive,
                Boundary = BoundaryScale.LargerSpan,
                Repetition = RepetitionBehavior.Responsorial,
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.MelismaticIntonation,
                    PhraseTypeKind.FormulaicMedial,
                    PhraseTypeKind.OpenMelisma,
                    PhraseTypeKind.FormulaicCadence
                ],
                CorpusGenre = CorpusGenreTag.Responsory
            },

            // Melismatic refrain: refrain form crowned by a signature terminal melisma
            // (a jubilus-type closing flourish); the most ornate refrain category.
            // Corpus tag: Alleluia — the canonical jubilus repertory.
            // D232 (2026-08-25): dimensions and default sequence are CORPUS-MEASURED
            // over the 526 full alleluia melodies (all measured under the mode-0
            // assumptions — the source gives them no mode) — the approved report is
            // "Design, etc/MORPHOLOGY_CORPUS_ROWS.md". Boundary is NOT measured
            // (the pipeline pins it), so it keeps its hand value.
            [MorphologyPresetKind.MelismaticRefrain] = new()
            {
                Preset = MorphologyPresetKind.MelismaticRefrain,
                DisplayName = "Melismatic Refrain",
                Description = "Refrain form crowned by a signature terminal melisma; the most ornate of the refrain categories.",
                Mode = ModeBehavior.Polarized,                // measured, 57%
                Density = MelodicDensity.HighlyOrnate,        // measured, 100% (9 notes/syllable)
                Ambitus = AmbitusClass.Moderate,              // measured, 59% (6 degrees)
                Contour = ContourClass.Arch,                  // measured, 58%
                Recitation = RecitationDependence.Light,      // measured, 44% (tenor share 24%)
                Cadence = CadentialGoal.Final,                // measured, 100%
                Ornament = OrnamentLoad.Saturated,            // measured, 100% (longest melisma 22)
                Formula = FormulaDependence.Free,             // measured, 55% (matched endings 0%)
                Boundary = BoundaryScale.LargerSpan,          // hand value (unmeasured)
                Repetition = RepetitionBehavior.Through,      // measured, 55% (repeated 4-grams 21%)
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.MelismaticIntonation,
                    PhraseTypeKind.ExtendedMelisma
                ],
                CorpusGenre = CorpusGenreTag.Alleluia
            },

            // Paired acclamation: moderate acclamatory material whose identity is
            // paired / repeated contour units rather than through-motion.
            // Corpus tag: Kyrie — the canonical paired/threefold acclamation.
            [MorphologyPresetKind.PairedAcclamation] = new()
            {
                Preset = MorphologyPresetKind.PairedAcclamation,
                DisplayName = "Paired Acclamation",
                Description = "Moderate acclamatory material built from paired or repeated contour units.",
                Mode = ModeBehavior.Polarized,
                Density = MelodicDensity.Moderate,
                Ambitus = AmbitusClass.Moderate,
                Contour = ContourClass.Arch,
                Recitation = RecitationDependence.Light,
                Cadence = CadentialGoal.Final,
                Ornament = OrnamentLoad.Moderate,
                Formula = FormulaDependence.BoundaryFormulas,
                Boundary = BoundaryScale.Phrase,
                Repetition = RepetitionBehavior.Paired,
                DefaultPhraseSequence =
                [
                    PhraseTypeKind.MetricHead,
                    PhraseTypeKind.Progressive,
                    PhraseTypeKind.Cadential,
                    PhraseTypeKind.Iterative
                ],
                CorpusGenre = CorpusGenreTag.Kyrie
            }
        };

        return dict.ToFrozenDictionary();
    }
}
