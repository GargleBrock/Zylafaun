using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Configuration for phrase types within a specific chant genre.
/// Defines the default structure and applicable phrase types for each genre.
/// </summary>
/// <remarks>
/// Each genre has its own set of applicable phrase types from the unified PhraseTypeKind enum.
/// Genre-specific behavior is encoded in:
/// - DefaultPhraseSequence: Initial structure when creating a new chant
/// - ApplicablePhraseTypes: Types valid for this genre (highlighted in palette)
/// </remarks>
public sealed record GenrePhraseConfiguration
{
    /// <summary>
    /// The chant genre this configuration applies to.
    /// </summary>
    public required ChantLevelKind Genre { get; init; }

    /// <summary>
    /// The default sequence of phrase types for a new chant of this genre.
    /// Used to populate the initial structure when the genre is first created.
    /// </summary>
    public required ImmutableArray<PhraseTypeKind> DefaultPhraseSequence { get; init; }

    /// <summary>
    /// All phrase types applicable to this genre.
    /// These are highlighted in the unified palette when cursor enters.
    /// </summary>
    /// <remarks>
    /// The unified palette shows ALL phrase types across all genres.
    /// When a genre is active, only its applicable types are highlighted.
    /// </remarks>
    public ImmutableArray<PhraseTypeKind> ApplicablePhraseTypes =>
        PhraseTypeRegistry.GetTypesForGenre(Genre);

    /// <summary>
    /// Display name for the genre (for UI purposes).
    /// </summary>
    public string DisplayName => Genre.DisplayName();

    /// <summary>
    /// Returns true if the specified phrase type is applicable to this genre.
    /// </summary>
    public bool IsApplicable(PhraseTypeKind phraseType) =>
        PhraseTypeRegistry.IsApplicable(phraseType, Genre);

    /// <summary>
    /// Creates a configuration using the registry's default sequence for the genre.
    /// </summary>
    public static GenrePhraseConfiguration ForGenre(ChantLevelKind genre) => new()
    {
        Genre = genre,
        DefaultPhraseSequence = GetDefaultSequenceForGenre(genre)
    };

    /// <summary>
    /// Gets the default phrase sequence for a genre.
    /// </summary>
    private static ImmutableArray<PhraseTypeKind> GetDefaultSequenceForGenre(ChantLevelKind genre) => genre switch
    {
        // Office Antiphon (3-Phrase): Intonation -> Stable Recitation -> Cadential
        ChantLevelKind.Antiphon => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential
        ],

        // Hymn (Strophic ABCD, loops for each stanza)
        ChantLevelKind.Hymn => [
            PhraseTypeKind.MetricHead,
            PhraseTypeKind.AscendingMedial,
            PhraseTypeKind.MetricRecitation,
            PhraseTypeKind.StrophicRepeat
        ],

        // Great Responsory (Centonized/Responsorial call-and-response loop)
        ChantLevelKind.Responsory => [
            PhraseTypeKind.MelismaticIntonation,
            PhraseTypeKind.FormulaicMedial,
            PhraseTypeKind.ExtendedMelisma,
            PhraseTypeKind.FormulaicRecitation,
            PhraseTypeKind.Iterative,
            PhraseTypeKind.ExtendedMelisma
        ],

        // Alleluia (ABA' structural symmetry)
        ChantLevelKind.Alleluia => [
            PhraseTypeKind.MelismaticSummary,
            PhraseTypeKind.ExtendedMelisma,
            PhraseTypeKind.Exclamatory,
            PhraseTypeKind.HighProgressive,
            PhraseTypeKind.DescentMelisma,
            PhraseTypeKind.ExtendedMelisma
        ],

        // Introit (Antiphonal frame with psalm verse)
        ChantLevelKind.Introit => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential,
            PhraseTypeKind.FormulaicRecitation,
            PhraseTypeKind.FormulaClosure
        ],

        // Gradual (Virtuosic/Centonized - ascent toward soloistic climax)
        ChantLevelKind.Gradual => [
            PhraseTypeKind.DeepIntonation,
            PhraseTypeKind.FormulaicCadence,
            PhraseTypeKind.Climactic,
            PhraseTypeKind.MelismaticBridge,
            PhraseTypeKind.Climactic,
            PhraseTypeKind.FormulaicCadence
        ],

        // Tract (Direct/Formulaic - linear chain, no refrains)
        ChantLevelKind.Tract => [
            PhraseTypeKind.FormulaicInitium,
            PhraseTypeKind.FormulaicRecitation,
            PhraseTypeKind.HalfCadence,
            PhraseTypeKind.Cauda
        ],

        // Offertory (elaborate, with historically massive caudas)
        ChantLevelKind.Offertory => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.IterativeExtension,
            PhraseTypeKind.Cadential,
            PhraseTypeKind.Cauda
        ],

        // Sequence (Parallel couplets: A BB CC DD E)
        ChantLevelKind.Sequence => [
            PhraseTypeKind.MetricOpening,
            PhraseTypeKind.MetricRecitation,
            PhraseTypeKind.MetricRecitation,
            PhraseTypeKind.Progressive,
            PhraseTypeKind.StrophicRepeat
        ],

        // Benedictus Domino (Solemn Canticle - repeats for all 12 verses)
        ChantLevelKind.BenedicamusDomino => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.FormulaicRecitation,
            PhraseTypeKind.DirectCadence
        ],

        // Undefined Chant (user-defined, all genres available)
        ChantLevelKind.UndefinedChant => [
            PhraseTypeKind.Inventio,
            PhraseTypeKind.MediatioInventa,
            PhraseTypeKind.Terminatio
        ],

        // Psalm Tone (Intonation -> Tenor/Mediant -> Termination)
        ChantLevelKind.PsalmTone => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.FormulaicRecitation,
            PhraseTypeKind.DirectCadence
        ],

        // Gloria Patri (Doxology - abbreviated psalm tone)
        ChantLevelKind.GloriaPatri => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.DirectCadence
        ],

        // Kyrie (threefold litanic structure)
        ChantLevelKind.Kyrie => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential
        ],

        // Gloria in Excelsis (extended syllabic/neumatic)
        ChantLevelKind.GloriaInExcelsis => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Progressive,
            PhraseTypeKind.Cadential
        ],

        // Credo (longest Ordinary text, typically syllabic)
        ChantLevelKind.Credo => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential
        ],

        // Sanctus (includes Benedictus section)
        ChantLevelKind.Sanctus => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential
        ],

        // Agnus Dei (threefold invocation with closing variant)
        ChantLevelKind.AgnusDei => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential
        ],

        // Communion (antiphonal structure similar to Introit)
        ChantLevelKind.Communion => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.StableRecitation,
            PhraseTypeKind.Cadential
        ],

        // Litany (invocation-response pair)
        ChantLevelKind.Litany => [
            PhraseTypeKind.Intonation,
            PhraseTypeKind.Cadential
        ],

        _ => [PhraseTypeKind.Inventio, PhraseTypeKind.Terminatio]
    };
}
