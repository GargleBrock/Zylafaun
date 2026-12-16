using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Bridge between the legacy liturgical-genre identity types
/// (<see cref="ChantLevelKind"/>) and the new <see cref="MelodicMorphologyProfile"/>
/// model. Used during the phased migration so consumers can be moved one at a
/// time while the build stays green. Will be deleted along with the legacy
/// types in the final cleanup step.
/// </summary>
internal static class ChantLevelKindMorphologyBridge
{
    /// <summary>
    /// Maps a legacy <see cref="ChantLevelKind"/> value to the morphology preset
    /// that best approximates its behavior.
    /// </summary>
    public static MorphologyPresetKind ToPreset(this ChantLevelKind kind) => kind switch
    {
        // Recitational repertories ─ tenor-dominated, narrow, formulaic boundaries.
        ChantLevelKind.PsalmTone => MorphologyPresetKind.RecitationalAxis,
        ChantLevelKind.GloriaPatri => MorphologyPresetKind.RecitationalAxis,
        ChantLevelKind.Litany => MorphologyPresetKind.RecitationalAxis,

        // Extended through-composed formula chain ─ denser/longer than recitation.
        ChantLevelKind.Tract => MorphologyPresetKind.ExtendedFormulaChain,

        // Compact-arch repertories ─ short, clear final–tenor polarity.
        ChantLevelKind.Antiphon => MorphologyPresetKind.CompactModal,
        ChantLevelKind.Communion => MorphologyPresetKind.CompactModal,
        ChantLevelKind.BenedicamusDomino => MorphologyPresetKind.CompactModal,
        ChantLevelKind.Introit => MorphologyPresetKind.CompactModal,

        // Paired / repeated acclamatory repertories.
        ChantLevelKind.Kyrie => MorphologyPresetKind.PairedAcclamation,
        ChantLevelKind.Sanctus => MorphologyPresetKind.PairedAcclamation,
        ChantLevelKind.AgnusDei => MorphologyPresetKind.PairedAcclamation,

        // Ornate soloistic through-chain ─ dense, formula-heavy, formula-specific cadences.
        ChantLevelKind.Gradual => MorphologyPresetKind.OrnateFormulaChain,
        ChantLevelKind.Offertory => MorphologyPresetKind.OrnateFormulaChain,

        // Refrain-and-return repertories.
        ChantLevelKind.Responsory => MorphologyPresetKind.ResponsorialRefrain,
        ChantLevelKind.Alleluia => MorphologyPresetKind.MelismaticRefrain,

        // Long linear continuity ─ long span, even surface, frequent moderate cadences.
        ChantLevelKind.GloriaInExcelsis => MorphologyPresetKind.LongLinearContinuity,
        ChantLevelKind.Credo => MorphologyPresetKind.LongLinearContinuity,

        // Patterned repetition ─ strophic / paired contour units.
        ChantLevelKind.Hymn => MorphologyPresetKind.PatternedRepetition,
        ChantLevelKind.Sequence => MorphologyPresetKind.PatternedRepetition,

        ChantLevelKind.UndefinedChant => MorphologyPresetKind.Free,
        _ => MorphologyPresetKind.Free
    };

    /// <summary>
    /// Returns the <see cref="MelodicMorphologyProfile"/> preset corresponding
    /// to the legacy chant-level kind.
    /// </summary>
    public static MelodicMorphologyProfile ToProfile(this ChantLevelKind kind) =>
        MorphologyPresetRegistry.Get(kind.ToPreset());

    /// <summary>
    /// One-to-one map from <see cref="ChantLevelKind"/> to the internal
    /// <see cref="CorpusGenreTag"/> the corpus-fitter uses. The legacy kind
    /// values were the right vocabulary for corpus search; only their use as
    /// a user-facing identity needed to be removed.
    /// </summary>
    public static CorpusGenreTag ToCorpusTag(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Antiphon => CorpusGenreTag.Antiphon,
        ChantLevelKind.Hymn => CorpusGenreTag.Hymn,
        ChantLevelKind.Responsory => CorpusGenreTag.Responsory,
        ChantLevelKind.Alleluia => CorpusGenreTag.Alleluia,
        ChantLevelKind.BenedicamusDomino => CorpusGenreTag.BenedicamusDomino,
        ChantLevelKind.Introit => CorpusGenreTag.Introit,
        ChantLevelKind.Gradual => CorpusGenreTag.Gradual,
        ChantLevelKind.Tract => CorpusGenreTag.Tract,
        ChantLevelKind.Offertory => CorpusGenreTag.Offertory,
        ChantLevelKind.Sequence => CorpusGenreTag.Sequence,
        ChantLevelKind.PsalmTone => CorpusGenreTag.PsalmTone,
        ChantLevelKind.GloriaPatri => CorpusGenreTag.GloriaPatri,
        ChantLevelKind.Kyrie => CorpusGenreTag.Kyrie,
        ChantLevelKind.GloriaInExcelsis => CorpusGenreTag.GloriaInExcelsis,
        ChantLevelKind.Credo => CorpusGenreTag.Credo,
        ChantLevelKind.Sanctus => CorpusGenreTag.Sanctus,
        ChantLevelKind.AgnusDei => CorpusGenreTag.AgnusDei,
        ChantLevelKind.Communion => CorpusGenreTag.Communion,
        ChantLevelKind.Litany => CorpusGenreTag.Litany,
        ChantLevelKind.UndefinedChant => CorpusGenreTag.Undefined,
        _ => CorpusGenreTag.Undefined
    };

    /// <summary>
    /// Reverse lookup used during the migration when a transitional surface
    /// still expects a <see cref="ChantLevelKind"/> but the source of truth is
    /// already a morphology profile. Reads the profile's hidden corpus tag.
    /// </summary>
    public static ChantLevelKind ToLegacyKind(this MelodicMorphologyProfile profile) =>
        profile.CorpusGenre switch
        {
            CorpusGenreTag.Antiphon => ChantLevelKind.Antiphon,
            CorpusGenreTag.Hymn => ChantLevelKind.Hymn,
            CorpusGenreTag.Responsory => ChantLevelKind.Responsory,
            CorpusGenreTag.Alleluia => ChantLevelKind.Alleluia,
            CorpusGenreTag.BenedicamusDomino => ChantLevelKind.BenedicamusDomino,
            CorpusGenreTag.Introit => ChantLevelKind.Introit,
            CorpusGenreTag.Gradual => ChantLevelKind.Gradual,
            CorpusGenreTag.Tract => ChantLevelKind.Tract,
            CorpusGenreTag.Offertory => ChantLevelKind.Offertory,
            CorpusGenreTag.Sequence => ChantLevelKind.Sequence,
            CorpusGenreTag.PsalmTone => ChantLevelKind.PsalmTone,
            CorpusGenreTag.GloriaPatri => ChantLevelKind.GloriaPatri,
            CorpusGenreTag.Kyrie => ChantLevelKind.Kyrie,
            CorpusGenreTag.GloriaInExcelsis => ChantLevelKind.GloriaInExcelsis,
            CorpusGenreTag.Credo => ChantLevelKind.Credo,
            CorpusGenreTag.Sanctus => ChantLevelKind.Sanctus,
            CorpusGenreTag.AgnusDei => ChantLevelKind.AgnusDei,
            CorpusGenreTag.Communion => ChantLevelKind.Communion,
            CorpusGenreTag.Litany => ChantLevelKind.Litany,
            CorpusGenreTag.Undefined => ChantLevelKind.UndefinedChant,
            _ => ChantLevelKind.UndefinedChant
        };
}
