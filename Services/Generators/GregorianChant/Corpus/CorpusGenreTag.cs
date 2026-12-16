namespace Zylafaun.Services.Generators.GregorianChant.Corpus;

/// <summary>
/// Internal-only repertory tag used by the corpus-fitting / centonization subsystem
/// to filter Volpiano corpus material by mode + genre when a chant unit asks for a fit.
/// </summary>
/// <remarks>
/// THIS ENUM IS NEVER SURFACED IN ANY UI.
/// It is not user-editable and has no display-name or letter extension. The user
/// describes a chant unit through its <c>MelodicMorphologyProfile</c>; this tag is
/// attached only as a hidden default per preset so the corpus-fitter knows where
/// to look in the source material. No liturgical implication is intended at the
/// user-facing level — the tag exists purely as a corpus-search key.
/// </remarks>
public enum CorpusGenreTag
{
    /// <summary>No genre filter applied to corpus search.</summary>
    Undefined,

    Antiphon,
    Hymn,
    Responsory,
    Alleluia,
    BenedicamusDomino,
    Introit,
    Gradual,
    Tract,
    Offertory,
    Sequence,
    PsalmTone,
    GloriaPatri,
    Kyrie,
    GloriaInExcelsis,
    Credo,
    Sanctus,
    AgnusDei,
    Communion,
    Litany
}

/// <summary>
/// Internal helpers for converting <see cref="CorpusGenreTag"/> values into the
/// Cantus Index search keys consumed by <c>ChantCorpusHydrator.QueryCorpusMelodies</c>.
/// </summary>
/// <remarks>
/// They mirror the legacy <c>ChantLevelKind.CantusGenreCode()</c> mapping so the
/// two paths produce identical queries. Like the enum itself, this layer is
/// internal to corpus search and never reaches the UI. (Its corpus-fitting
/// eligibility test went with corpus fitting: D375, D288.)
/// </remarks>
public static class CorpusGenreTagExtensions
{
    /// <summary>
    /// Cantus Index single-letter genre code, or null when no filter applies
    /// (the corpus query then searches all genres within the given mode).
    /// </summary>
    public static string? CantusGenreCode(this CorpusGenreTag tag) => tag switch
    {
        CorpusGenreTag.Antiphon => "a",
        CorpusGenreTag.Hymn => "H",
        CorpusGenreTag.Responsory => "R",
        CorpusGenreTag.Alleluia => "a",   // Cantus codes alleluias as antiphons
        CorpusGenreTag.Introit => "I",
        CorpusGenreTag.Gradual => "R",    // Graduals share responsory structure
        CorpusGenreTag.Offertory => "O",
        CorpusGenreTag.Communion => "a",  // Communions are antiphon-structured
        CorpusGenreTag.Sequence => "H",   // Sequences share hymnic structure
        _ => null,
    };
}
