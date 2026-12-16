using System.Collections.Frozen;
using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Metadata describing a phrase type's display characteristics and genre applicability.
/// </summary>
/// <param name="Kind">The phrase type identifier.</param>
/// <param name="DisplayName">Human-readable name for UI display.</param>
/// <param name="Abbreviation">Two-letter code for compact palette display.</param>
/// <param name="Category">Functional category (Initial, Medial, Terminal, Connective, Special).</param>
/// <param name="ApplicableGenres">Genres where this phrase type is valid.</param>
/// <param name="ToolTip">Explanatory text for UI tooltip.</param>
/// <param name="PitchProfile">Entry/exit pitch constraints and internal behavior.</param>
public sealed record PhraseTypeMetadata(
    PhraseTypeKind Kind,
    string DisplayName,
    string Abbreviation,
    PhraseCategory Category,
    ImmutableHashSet<ChantLevelKind> ApplicableGenres,
    string ToolTip,
    PhrasePitchProfile PitchProfile)
{
    /// <summary>
    /// Returns true if this phrase type is applicable to the specified genre.
    /// </summary>
    public bool IsApplicableTo(ChantLevelKind genre) => ApplicableGenres.Contains(genre);

    /// <summary>
    /// Returns true if this phrase type is applicable to any of the specified genres.
    /// </summary>
    public bool IsApplicableToAny(IEnumerable<ChantLevelKind> genres) =>
        genres.Any(ApplicableGenres.Contains);
}

/// <summary>
/// Central registry of all phrase type metadata.
/// Provides lookup by phrase type and filtering by genre.
/// </summary>
public static class PhraseTypeRegistry
{
    private static readonly FrozenDictionary<PhraseTypeKind, PhraseTypeMetadata> _metadata;
    private static readonly FrozenDictionary<ChantLevelKind, ImmutableArray<PhraseTypeKind>> _byGenre;
    private static readonly ImmutableArray<PhraseTypeKind> _allTypes;

    static PhraseTypeRegistry()
    {
        var metadata = BuildMetadata();
        _metadata = metadata.ToFrozenDictionary(m => m.Kind);
        _allTypes = [.. metadata.Select(m => m.Kind)];

        // Build genre-to-types index
        var byGenre = new Dictionary<ChantLevelKind, List<PhraseTypeKind>>();
        foreach (ChantLevelKind genre in Enum.GetValues<ChantLevelKind>())
        {
            byGenre[genre] = [];
        }

        foreach (var m in metadata)
        {
            foreach (var genre in m.ApplicableGenres)
            {
                byGenre[genre].Add(m.Kind);
            }
        }

        _byGenre = byGenre.ToFrozenDictionary(
            kvp => kvp.Key,
            kvp => kvp.Value.ToImmutableArray());
    }

    /// <summary>
    /// Gets all registered phrase types.
    /// </summary>
    public static ImmutableArray<PhraseTypeKind> AllTypes => _allTypes;

    /// <summary>
    /// Gets metadata for a specific phrase type.
    /// </summary>
    public static PhraseTypeMetadata GetMetadata(PhraseTypeKind kind) =>
        _metadata.TryGetValue(kind, out var m) ? m : throw new ArgumentException($"Unknown phrase type: {kind}");

    /// <summary>
    /// Gets all phrase types applicable to the specified genre.
    /// </summary>
    public static ImmutableArray<PhraseTypeKind> GetTypesForGenre(ChantLevelKind genre) =>
        _byGenre.TryGetValue(genre, out var types) ? types : [];

    /// <summary>
    /// Returns true if the phrase type is applicable to the specified genre.
    /// </summary>
    public static bool IsApplicable(PhraseTypeKind kind, ChantLevelKind genre) =>
        _metadata.TryGetValue(kind, out var m) && m.IsApplicableTo(genre);

    /// <summary>
    /// Gets the display name for a phrase type.
    /// </summary>
    public static string GetDisplayName(PhraseTypeKind kind) =>
        _metadata.TryGetValue(kind, out var m) ? m.DisplayName : kind.ToString();

    /// <summary>
    /// Gets the abbreviation for a phrase type.
    /// </summary>
    public static string GetAbbreviation(PhraseTypeKind kind) =>
        _metadata.TryGetValue(kind, out var m) ? m.Abbreviation : "??";

    /// <summary>
    /// Gets the category for a phrase type.
    /// </summary>
    public static PhraseCategory GetCategory(PhraseTypeKind kind) =>
        _metadata.TryGetValue(kind, out var m) ? m.Category : PhraseCategory.Medial;

    /// <summary>
    /// Gets the tooltip for a phrase type.
    /// </summary>
    public static string GetToolTip(PhraseTypeKind kind) =>
        _metadata.TryGetValue(kind, out var m) ? m.ToolTip : "";

    /// <summary>
    /// Gets the pitch profile for a phrase type.
    /// </summary>
    public static PhrasePitchProfile GetPitchProfile(PhraseTypeKind kind) =>
        _metadata.TryGetValue(kind, out var m) ? m.PitchProfile : PhrasePitchProfile.Default;

    // ═══════════════════════════════════════════════════════════════════════════
    // Metadata Definitions
    // ═══════════════════════════════════════════════════════════════════════════

    private static List<PhraseTypeMetadata> BuildMetadata()
    {
        // All phrase types are purely musical — available to all chant units regardless of style.
        var all = ImmutableHashSet.Create(Enum.GetValues<ChantLevelKind>());

        return
        [
            // ═══════════════════════════════════════════════════════════════
            // INITIAL PHRASES (9 types)
            // ═══════════════════════════════════════════════════════════════

            new(PhraseTypeKind.Intonation, "Intonation", "In", PhraseCategory.Initial, all,
                "Moves from sub-finalis area up to tenor. Defines the mode's scale.",
                new(PitchConstraint.SubFinalis, PhraseBehavior.Ascent, PitchConstraint.Tenor)),

            new(PhraseTypeKind.DirectRecitation, "Direct Recitation", "DR", PhraseCategory.Initial, all,
                "Starts directly on tenor. Reserves melodic energy for later phrases.",
                new(PitchConstraint.Tenor, PhraseBehavior.Recitation, PitchConstraint.Tenor)),

            new(PhraseTypeKind.Exclamatory, "Exclamatory", "Ex", PhraseCategory.Initial, all,
                "Begins at upper ambitus, descends toward tenor. Emphatic opening.",
                new(PitchConstraint.UpperAmbitus, PhraseBehavior.Descent, PitchConstraint.Tenor)),

            new(PhraseTypeKind.MetricHead, "Metric Head", "MH", PhraseCategory.Initial, all,
                "Metrically governed opening establishing rhythm and rhyme scheme.",
                new(PitchConstraint.SubFinalis, PhraseBehavior.Metric, PitchConstraint.Tenor)),

            new(PhraseTypeKind.MelismaticIntonation, "Melismatic Intonation", "MI", PhraseCategory.Initial, all,
                "Ornate opening with melismatic elaboration ascending to tenor.",
                new(PitchConstraint.SubFinalis, PhraseBehavior.Melismatic, PitchConstraint.Tenor)),

            new(PhraseTypeKind.FinalisIntonation, "Finalis Intonation", "FN", PhraseCategory.Initial, all,
                "Opens precisely on finalis and ascends to tenor.",
                new(PitchConstraint.Finalis, PhraseBehavior.Ascent, PitchConstraint.Tenor)),

            new(PhraseTypeKind.DeepIntonation, "Deep Intonation", "DI", PhraseCategory.Initial, all,
                "Opens from below the finalis (extended low range) ascending to tenor.",
                new(new PitchConstraint(-1, 1), PhraseBehavior.Ascent, PitchConstraint.Tenor)), // Entry: sub-finalis..one-above-finalis. "Deep" intonations open from below the finalis and only briefly touch around it before climbing to tenor; reaching confinalis on entry would already be most of the way up and would not feel "deep".

            new(PhraseTypeKind.FormulaicInitium, "Formulaic Initium", "FI", PhraseCategory.Initial, all,
                "Stock-formula opening from finalis to tenor, recurring across verses.",
                new(PitchConstraint.Finalis, PhraseBehavior.Formulaic, PitchConstraint.Tenor)),

            new(PhraseTypeKind.MetricOpening, "Metric Opening", "MO", PhraseCategory.Initial, all,
                "Metrically governed opening from finalis to tenor.",
                new(PitchConstraint.Finalis, PhraseBehavior.Metric, PitchConstraint.Tenor)),

            // ═══════════════════════════════════════════════════════════════
            // MEDIAL PHRASES (11 types)
            // ═══════════════════════════════════════════════════════════════

            new(PhraseTypeKind.StableRecitation, "Stable Recitation", "SR", PhraseCategory.Medial, all,
                "Maintains tenor with minor fluctuations for bulk text delivery.",
                new(PitchConstraint.Tenor, PhraseBehavior.Recitation, PitchConstraint.NonFinalis)),

            new(PhraseTypeKind.Progressive, "Progressive", "Pr", PhraseCategory.Medial, all,
                "Shifts melodic focus from tenor toward confinalis.",
                new(PitchConstraint.Tenor, PhraseBehavior.Progressive, PitchConstraint.Confinalis)),

            new(PhraseTypeKind.Elaborative, "Elaborative", "El", PhraseCategory.Medial, all,
                "Higher note concentration per syllable for melodic variety.",
                new(PitchConstraint.Tenor, PhraseBehavior.Melismatic, PitchConstraint.NonFinalis)),

            new(PhraseTypeKind.Parenthetical, "Parenthetical", "Pa", PhraseCategory.Medial, all,
                "Short formulaic insertion for minor syntactic units. Restricted range.",
                // Entry and exit are intentionally the same window: confinalis..tenor (degrees 2..4).
                // A Parenthetical is a brief formulaic interjection (e.g. "dicit Dominus") inserted
                // mid-text; it sits squarely on the upper plateau of the mode and must not dip to
                // finalis or rise above tenor on either side. If you ever widen one bound, widen
                // both — the symmetry IS the "restricted range" contract, not a copy-paste slip.
                new(new PitchConstraint(2, 4), PhraseBehavior.Formulaic, new PitchConstraint(2, 4))),

            new(PhraseTypeKind.AscendingMedial, "Ascending Medial", "AM", PhraseCategory.Medial, all,
                "Moves to higher portion of ambitus for contrast.",
                new(PitchConstraint.Tenor, PhraseBehavior.Ascent, PitchConstraint.UpperAmbitus)),

            new(PhraseTypeKind.FormulaicMedial, "Formulaic Medial", "FM", PhraseCategory.Medial, all,
                "Stock-formula medial moving from tenor toward confinalis.",
                new(PitchConstraint.Tenor, PhraseBehavior.Formulaic, PitchConstraint.Confinalis)),

            new(PhraseTypeKind.HighProgressive, "High Progressive", "HP", PhraseCategory.Medial, all,
                "Drives melodic focus upward toward the top of the ambitus.",
                new(PitchConstraint.Tenor, PhraseBehavior.Progressive, PitchConstraint.UpperAmbitus)),

            new(PhraseTypeKind.FormulaicRecitation, "Formulaic Recitation", "FR", PhraseCategory.Medial, all,
                "Formulaic phrase that returns to tenor. Psalm-tone-like passages.",
                new(PitchConstraint.Tenor, PhraseBehavior.Formulaic, PitchConstraint.Tenor)),

            new(PhraseTypeKind.MetricRecitation, "Metric Recitation", "MR", PhraseCategory.Medial, all,
                "Metrically governed medial phrase with open ending.",
                new(PitchConstraint.Tenor, PhraseBehavior.Metric, PitchConstraint.NonFinalis)),

            new(PhraseTypeKind.IterativeExtension, "Iterative Extension", "IE", PhraseCategory.Medial, all,
                "Repeats or varies preceding melodic idea, extending duration.",
                new(PitchConstraint.Tenor, PhraseBehavior.Iterative, PitchConstraint.NonFinalis)),

            new(PhraseTypeKind.OpenMelisma, "Open Melisma", "OM", PhraseCategory.Medial, all,
                "Melismatic phrase spanning the modal range with open ending.",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Melismatic, PitchConstraint.NonFinalis)),

            // ═══════════════════════════════════════════════════════════════
            // TERMINAL PHRASES (12 types)
            // ═══════════════════════════════════════════════════════════════

            new(PhraseTypeKind.Cadential, "Cadential", "Ca", PhraseCategory.Terminal, all,
                "Standard conclusion descending or moving stepwise to modal finalis.",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Cadential, PitchConstraint.Finalis)),

            new(PhraseTypeKind.Transitional, "Transitional", "Tr", PhraseCategory.Terminal, all,
                "Terminal shaped for connection to subsequent material.",
                // Exit window is intentionally wide (finalis..tenor, degrees 0..4) so the phrase
                // can hand off cleanly into whatever follows — most often the differentia of a
                // psalm tone, which can begin on any structural degree from finalis up to tenor.
                // This is NOT a structural cadence (hence PhraseBehavior.Progressive, not
                // Cadential); it's a connector. Do not "tighten" the exit unless you are
                // deliberately restricting which followers this phrase can lead into.
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Progressive, new PitchConstraint(0, 4))),

            new(PhraseTypeKind.MelismaticSummary, "Melismatic Summary", "MS", PhraseCategory.Terminal, all,
                "Ornate terminal summarizing the melodic content of preceding phrases.",
                new(PitchConstraint.Finalis, PhraseBehavior.Melismatic, PitchConstraint.Finalis)),

            new(PhraseTypeKind.Cauda, "Cauda", "Cd", PhraseCategory.Terminal, all,
                "Brief melismatic tail descending from tenor to finalis (5-15 notes).",
                new(PitchConstraint.Tenor, PhraseBehavior.Melismatic, PitchConstraint.Finalis)),

            new(PhraseTypeKind.DirectCadence, "Direct Cadence", "DC", PhraseCategory.Terminal, all,
                "Simple cadence directly from tenor to finalis.",
                new(PitchConstraint.Tenor, PhraseBehavior.Cadential, PitchConstraint.Finalis)),

            new(PhraseTypeKind.FormulaClosure, "Formula Closure", "FC", PhraseCategory.Terminal, all,
                "Formulaic terminal that begins and ends on finalis.",
                new(PitchConstraint.Finalis, PhraseBehavior.Formulaic, PitchConstraint.Finalis)),

            new(PhraseTypeKind.FormulaicCadence, "Formulaic Cadence", "FK", PhraseCategory.Terminal, all,
                "Stock-formula terminal moving from tenor to finalis.",
                new(PitchConstraint.Tenor, PhraseBehavior.Formulaic, PitchConstraint.Finalis)),

            new(PhraseTypeKind.FormulaicTerminal, "Formulaic Terminal", "FT", PhraseCategory.Terminal, all,
                "Formulaic terminal spanning the modal range to finalis.",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Formulaic, PitchConstraint.Finalis)),

            new(PhraseTypeKind.ExtendedMelisma, "Extended Melisma", "EM", PhraseCategory.Terminal, all,
                "Long melismatic terminal spanning the full modal range to finalis.",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Melismatic, PitchConstraint.Finalis)),

            new(PhraseTypeKind.DescentMelisma, "Descent Melisma", "DM", PhraseCategory.Terminal, all,
                "Melismatic terminal descending from upper ambitus to finalis.",
                new(PitchConstraint.UpperAmbitus, PhraseBehavior.Melismatic, PitchConstraint.Finalis)),

            new(PhraseTypeKind.HalfCadence, "Half Cadence", "HC", PhraseCategory.Terminal, all,
                "Open cadence resolving to confinalis rather than finalis.",
                new(PitchConstraint.Tenor, PhraseBehavior.HalfCadence, PitchConstraint.Confinalis)),

            new(PhraseTypeKind.StrophicRepeat, "Strophic Repeat", "SR", PhraseCategory.Terminal, all,
                "Iterative terminal that loops back for subsequent strophes.",
                new(PitchConstraint.Finalis, PhraseBehavior.Iterative, PitchConstraint.Finalis)),

            // ═══════════════════════════════════════════════════════════════
            // CONNECTIVE PHRASES (5 types)
            // ═══════════════════════════════════════════════════════════════

            new(PhraseTypeKind.Bridge, "Bridge", "Br", PhraseCategory.Connective, all,
                "Short transitional unit resetting pitch for subsequent phrase.",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Formulaic, PitchConstraint.Tenor)),

            new(PhraseTypeKind.Iterative, "Iterative", "It", PhraseCategory.Connective, all,
                "Repeats melodic contour of preceding phrase with different text.",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Iterative, PitchConstraint.ModalAmbitus)),

            new(PhraseTypeKind.ProgressiveBridge, "Progressive Bridge", "PB", PhraseCategory.Connective, all,
                "Transitional phrase driving melodic focus outward across the modal range.",
                new(PitchConstraint.Tenor, PhraseBehavior.Progressive, PitchConstraint.ModalAmbitus)),

            new(PhraseTypeKind.FreeMelisma, "Free Melisma", "FL", PhraseCategory.Connective, all,
                "Melismatic connective from tenor expanding across modal range.",
                new(PitchConstraint.Tenor, PhraseBehavior.Melismatic, PitchConstraint.ModalAmbitus)),

            new(PhraseTypeKind.MelismaticBridge, "Melismatic Bridge", "MB", PhraseCategory.Connective, all,
                "Melismatic transition between tonal centers spanning the full modal range.",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Melismatic, PitchConstraint.ModalAmbitus)),

            // ═══════════════════════════════════════════════════════════════
            // SPECIAL (1 type)
            // ═══════════════════════════════════════════════════════════════

            new(PhraseTypeKind.Climactic, "Climactic", "Cl", PhraseCategory.Special, all,
                "Virtuosic passage at the top of the modal range. The acme of melodic intensity.",
                new(PitchConstraint.UpperAmbitus, PhraseBehavior.Virtuosic, PitchConstraint.UpperAmbitus)),

            // ═══════════════════════════════════════════════════════════════
            // FREE COMPOSITION (4 types)
            // ═══════════════════════════════════════════════════════════════

            new(PhraseTypeKind.Inventio, "Initium Ficta", "IF", PhraseCategory.Initial, all,
                "User-defined opening phrase (free initial).",
                new(PitchConstraint.SubFinalis, PhraseBehavior.Ascent, PitchConstraint.Tenor)),

            new(PhraseTypeKind.MediatioInventa, "Mediatium Ficta", "MF", PhraseCategory.Medial, all,
                "User-defined middle phrase (free medial).",
                new(PitchConstraint.Tenor, PhraseBehavior.Recitation, PitchConstraint.NonFinalis)),

            new(PhraseTypeKind.Terminatio, "Finalis Ficta", "FF", PhraseCategory.Terminal, all,
                "User-defined closing phrase (free terminal).",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Cadential, PitchConstraint.Finalis)),

            new(PhraseTypeKind.Transitus, "Transitus Ficta", "TF", PhraseCategory.Connective, all,
                "User-defined transitional phrase (free connective).",
                new(PitchConstraint.ModalAmbitus, PhraseBehavior.Progressive, PitchConstraint.ModalAmbitus)),
        ];
    }
}
