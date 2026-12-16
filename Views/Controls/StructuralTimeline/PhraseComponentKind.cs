namespace Zylafaun.Views.Controls.StructuralTimeline;

using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Represents functional phrase types in the Gregorian antiphon repertoire.
/// These define structural roles and modal behaviors that can be treated as
/// functional modules with specific entry and exit constraints.
/// </summary>
/// <remarks>
/// Categories:
/// - Initial (Protasis): Establish modal environment and starting pitch
/// - Medial (Mediatio): Core melodic development, functionally "open"
/// - Terminal (Apodosis): Modal closure and psalm tone preparation
/// - Connective: Transitions in complex/irregular antiphons
/// </remarks>
public enum PhraseComponentKind
{
    // ═══════════════════════════════════════════════════════════════
    // INITIAL PHRASES (Protasis) - Establish modal environment
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Intonation Phrase: The most common initial type.
    /// Moves from the finalis or lower neighbor up to the tenor (reciting tone).
    /// Functions to define the "scale" of the mode.
    /// </summary>
    Intonation,

    /// <summary>
    /// Direct Recitation Phrase: Starts directly on the tenor.
    /// Used for longer texts where melodic energy is reserved for later clauses.
    /// </summary>
    DirectRecitation,

    /// <summary>
    /// Exclamatory Phrase: Begins at the top of the ambitus and descends toward the tenor.
    /// Functionally rare, used for emphasis on specific keywords (e.g., "Ecce," "Hodie").
    /// </summary>
    Exclamatory,

    // ═══════════════════════════════════════════════════════════════
    // MEDIAL PHRASES (Mediatio) - Core melodic development
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Stable Recitation Phrase: Maintains the tenor throughout with minor fluctuations.
    /// Processes bulk text without shifting the modal center.
    /// </summary>
    StableRecitation,

    /// <summary>
    /// Progressive Medial Phrase: Moves melodic focus from tenor to a different
    /// structural pitch (confinalis or dominant of related plagal/authentic mode).
    /// </summary>
    Progressive,

    /// <summary>
    /// Elaborative (Melismatic) Phrase: Higher concentration of notes per syllable.
    /// Usually occurs in the third phrase of a four-phrase structure for melodic variety.
    /// </summary>
    Elaborative,

    /// <summary>
    /// Parenthetical Phrase: Short, formulaic insertions for minor syntactic units
    /// (e.g., "dicit Dominus"). Often uses simplified, restricted range.
    /// </summary>
    Parenthetical,

    // ═══════════════════════════════════════════════════════════════
    // TERMINAL PHRASES (Apodosis) - Modal closure
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Cadential Phrase (Finalis): The standard conclusion.
    /// Descends or moves stepwise to the modal finalis.
    /// </summary>
    Cadential,

    /// <summary>
    /// Transitional Phrase (Differentia-focused): Terminal phrase shaped to lead
    /// into a particular Psalm Tone ending (differentia). Final notes governed by
    /// connection requirements rather than internal modal symmetry.
    /// </summary>
    Transitional,

    /// <summary>
    /// Melismatic Summary: Ornate terminal summarizing the melodic content of preceding phrases.
    /// </summary>
    MelismaticSummary,

    // ═══════════════════════════════════════════════════════════════
    // CONNECTIVE PHRASES - Complex/irregular antiphons
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Bridge Phrase: Short transitional unit between medial phrases.
    /// Lacks clear recitation tone; functions solely to reset pitch for subsequent phrase.
    /// </summary>
    Bridge,

    /// <summary>
    /// Iterative Phrase: Repeats melodic contour of a preceding phrase with different text.
    /// Creates a "strophic" effect within a single antiphon.
    /// </summary>
    Iterative,

    // ═══════════════════════════════════════════════════════════════
    // SPECIAL TERMINAL MARKER
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Cauda: Special terminal marker with distinct modal profile.
    /// Always positioned last in the timeline; only one allowed per antiphon.
    /// Does not function as a cadence - has its own unique modal behavior.
    /// </summary>
    Cauda
}

/// <summary>
/// Functional category grouping for phrase types.
/// </summary>
public enum PhraseCategory
{
    /// <summary>Initial phrases (Protasis): Establish modal environment.</summary>
    Initial,

    /// <summary>Medial phrases (Mediatio): Core melodic development, open endings.</summary>
    Medial,

    /// <summary>Terminal phrases (Apodosis): Modal closure and psalm tone prep.</summary>
    Terminal,

    /// <summary>Connective phrases: Transitions in complex antiphons.</summary>
    Connective
}

/// <summary>
/// Extension methods for phrase component categorization.
/// </summary>
public static class PhraseComponentExtensions
{
    /// <summary>
    /// Gets the full display name for this phrase component (matches palette button text).
    /// </summary>
    public static string GetDisplayName(this PhraseComponentKind kind) => kind switch
    {
        PhraseComponentKind.Intonation => "Intonation",
        PhraseComponentKind.DirectRecitation => "Direct Recitation",
        PhraseComponentKind.Exclamatory => "Exclamatory",

        PhraseComponentKind.StableRecitation => "Stable Recitation",
        PhraseComponentKind.Progressive => "Progressive",
        PhraseComponentKind.Elaborative => "Elaborative",
        PhraseComponentKind.Parenthetical => "Parenthetical",

        PhraseComponentKind.Cadential => "Cadential",
        PhraseComponentKind.Transitional => "Transitional",
        PhraseComponentKind.MelismaticSummary => "Melismatic Summary",

        PhraseComponentKind.Bridge => "Bridge",
        PhraseComponentKind.Iterative => "Iterative",

        PhraseComponentKind.Cauda => "Cauda",

        _ => kind.ToString()
    };
    /// <summary>
    /// Gets the functional category for a phrase component kind.
    /// </summary>
    public static PhraseCategory GetCategory(this PhraseComponentKind kind) => kind switch
    {
        PhraseComponentKind.Intonation => PhraseCategory.Initial,
        PhraseComponentKind.DirectRecitation => PhraseCategory.Initial,
        PhraseComponentKind.Exclamatory => PhraseCategory.Initial,

        PhraseComponentKind.StableRecitation => PhraseCategory.Medial,
        PhraseComponentKind.Progressive => PhraseCategory.Medial,
        PhraseComponentKind.Elaborative => PhraseCategory.Medial,
        PhraseComponentKind.Parenthetical => PhraseCategory.Medial,

        PhraseComponentKind.Cadential => PhraseCategory.Terminal,
        PhraseComponentKind.Transitional => PhraseCategory.Terminal,
        PhraseComponentKind.MelismaticSummary => PhraseCategory.Terminal,

        PhraseComponentKind.Bridge => PhraseCategory.Connective,
        PhraseComponentKind.Iterative => PhraseCategory.Connective,

        // Cauda is special - categorized as Terminal but has unique handling
        PhraseComponentKind.Cauda => PhraseCategory.Terminal,

        _ => PhraseCategory.Medial
    };

    /// <summary>
    /// Gets the two-letter abbreviation for display in palette items.
    /// </summary>
    public static string GetAbbreviation(this PhraseComponentKind kind) => kind switch
    {
        PhraseComponentKind.Intonation => "In",
        PhraseComponentKind.DirectRecitation => "DR",
        PhraseComponentKind.Exclamatory => "Ex",

        PhraseComponentKind.StableRecitation => "SR",
        PhraseComponentKind.Progressive => "Pr",
        PhraseComponentKind.Elaborative => "El",
        PhraseComponentKind.Parenthetical => "Pa",

        PhraseComponentKind.Cadential => "Ca",
        PhraseComponentKind.Transitional => "Tr",
        PhraseComponentKind.MelismaticSummary => "MS",

        PhraseComponentKind.Bridge => "Br",
        PhraseComponentKind.Iterative => "It",

        PhraseComponentKind.Cauda => "Cd",

        _ => "??"
    };

    /// <summary>
    /// Gets the pitch profile for this phrase type in the specified genre context.
    /// </summary>
    /// <param name="kind">The phrase component kind.</param>
    /// <param name="genre">The chant genre for context-specific constraints.</param>
    /// <returns>The pitch profile with entry/exit constraints and behavior.</returns>
    public static PhrasePitchProfile GetPitchProfile(this PhraseComponentKind kind, ChantLevelKind genre)
        => PhrasePitchProfileRegistry.GetProfile(genre, kind);

    /// <summary>
    /// Gets the entry pitch constraint for this phrase type in the specified genre.
    /// </summary>
    public static PitchConstraint GetEntryConstraint(this PhraseComponentKind kind, ChantLevelKind genre)
        => PhrasePitchProfileRegistry.GetEntryConstraint(genre, kind);

    /// <summary>
    /// Gets the exit pitch constraint for this phrase type in the specified genre.
    /// </summary>
    public static PitchConstraint GetExitConstraint(this PhraseComponentKind kind, ChantLevelKind genre)
        => PhrasePitchProfileRegistry.GetExitConstraint(genre, kind);

    /// <summary>
    /// Gets the internal melodic behavior for this phrase type in the specified genre.
    /// </summary>
    public static PhraseBehavior GetBehavior(this PhraseComponentKind kind, ChantLevelKind genre)
        => PhrasePitchProfileRegistry.GetBehavior(genre, kind);

    /// <summary>
    /// Returns true if this phrase type can melodically connect to the target phrase type.
    /// </summary>
    public static bool CanConnectTo(this PhraseComponentKind kind, PhraseComponentKind target, ChantLevelKind genre)
        => PhrasePitchProfileRegistry.CanConnect(genre, kind, target);

    /// <summary>
    /// Computes a connectivity score (0.0-1.0) between this phrase and a target phrase.
    /// Higher scores indicate better melodic continuity.
    /// </summary>
    public static double ConnectivityScore(this PhraseComponentKind kind, PhraseComponentKind target, ChantLevelKind genre)
        => PhrasePitchProfileRegistry.ConnectivityScore(genre, kind, target);
}
