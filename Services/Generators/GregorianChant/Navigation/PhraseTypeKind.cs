namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Unified enumeration of all functionally distinct phrase types.
/// Each member represents a unique tripartite identity: (entry constraint, melodic behavior, exit constraint).
/// Organized by functional category, not genre. Use <see cref="PhraseTypeRegistry"/> to query
/// which types apply to a specific genre.
/// </summary>
public enum PhraseTypeKind
{
    // ═══════════════════════════════════════════════════════════════════════════
    // INITIAL PHRASES (9 types) - Establish modal environment
    // ═══════════════════════════════════════════════════════════════════════════

    #region Initial

    /// <summary>
    /// Intonation: SubFinalis -> Ascent -> Tenor.
    /// Standard opening that defines the mode's scale by ascending from finalis area to tenor.
    /// </summary>
    Intonation,

    /// <summary>
    /// Direct Recitation: Tenor -> Recitation -> Tenor.
    /// Starts directly on tenor, reserving melodic energy for later phrases.
    /// </summary>
    DirectRecitation,

    /// <summary>
    /// Exclamatory: UpperAmbitus -> Descent -> Tenor.
    /// Emphatic opening beginning at top of ambitus, descending toward tenor.
    /// </summary>
    Exclamatory,

    /// <summary>
    /// Metric Head: SubFinalis -> Metric -> Tenor.
    /// Metrically governed opening establishing rhythm and rhyme scheme.
    /// </summary>
    MetricHead,

    /// <summary>
    /// Melismatic Intonation: SubFinalis -> Melismatic -> Tenor.
    /// Ornate opening with melismatic elaboration ascending to tenor.
    /// </summary>
    MelismaticIntonation,

    /// <summary>
    /// Finalis Intonation: Finalis -> Ascent -> Tenor.
    /// Opens precisely on finalis and ascends to tenor.
    /// </summary>
    FinalisIntonation,

    /// <summary>
    /// Deep Intonation: (-2,3) -> Ascent -> Tenor.
    /// Opens from below the finalis (extended low range) ascending to tenor.
    /// </summary>
    DeepIntonation,

    /// <summary>
    /// Formulaic Initium: Finalis -> Formulaic -> Tenor.
    /// Stock-formula opening from finalis to tenor, recurring across verses.
    /// </summary>
    FormulaicInitium,

    /// <summary>
    /// Metric Opening: Finalis -> Metric -> Tenor.
    /// Metrically governed opening from finalis to tenor.
    /// </summary>
    MetricOpening,

    #endregion

    // ═══════════════════════════════════════════════════════════════════════════
    // MEDIAL PHRASES (11 types) - Core melodic development
    // ═══════════════════════════════════════════════════════════════════════════

    #region Medial

    /// <summary>
    /// Stable Recitation: Tenor -> Recitation -> NonFinalis.
    /// Maintains tenor with minor fluctuations for bulk text delivery.
    /// </summary>
    StableRecitation,

    /// <summary>
    /// Progressive: Tenor -> Progressive -> Confinalis.
    /// Shifts melodic focus from tenor toward confinalis or related dominant.
    /// </summary>
    Progressive,

    /// <summary>
    /// Elaborative: Tenor -> Melismatic -> NonFinalis.
    /// Higher note concentration per syllable for melodic variety.
    /// </summary>
    Elaborative,

    /// <summary>
    /// Parenthetical: (3,7) -> Formulaic -> (3,7).
    /// Short formulaic insertion for minor syntactic units. Restricted range.
    /// </summary>
    Parenthetical,

    /// <summary>
    /// Ascending Medial: Tenor -> Ascent -> UpperAmbitus.
    /// Moves to higher portion of ambitus for contrast.
    /// </summary>
    AscendingMedial,

    /// <summary>
    /// Formulaic Medial: Tenor -> Formulaic -> Confinalis.
    /// Stock-formula medial phrase moving from tenor toward confinalis.
    /// </summary>
    FormulaicMedial,

    /// <summary>
    /// High Progressive: Tenor -> Progressive -> UpperAmbitus.
    /// Drives melodic focus upward toward the top of the ambitus.
    /// </summary>
    HighProgressive,

    /// <summary>
    /// Formulaic Recitation: Tenor -> Formulaic -> Tenor.
    /// Formulaic phrase that returns to tenor. Used for psalm-tone-like passages.
    /// </summary>
    FormulaicRecitation,

    /// <summary>
    /// Metric Recitation: Tenor -> Metric -> NonFinalis.
    /// Metrically governed medial phrase with open ending.
    /// </summary>
    MetricRecitation,

    /// <summary>
    /// Iterative Extension: Tenor -> Iterative -> NonFinalis.
    /// Repeats or varies preceding melodic idea, extending duration.
    /// </summary>
    IterativeExtension,

    /// <summary>
    /// Open Melisma: ModalAmbitus -> Melismatic -> NonFinalis.
    /// Melismatic phrase spanning the modal range with open ending.
    /// </summary>
    OpenMelisma,

    #endregion

    // ═══════════════════════════════════════════════════════════════════════════
    // TERMINAL PHRASES (12 types) - Modal closure
    // ═══════════════════════════════════════════════════════════════════════════

    #region Terminal

    /// <summary>
    /// Cadential: ModalAmbitus -> Cadential -> Finalis.
    /// Standard conclusion descending or moving stepwise to modal finalis.
    /// </summary>
    Cadential,

    /// <summary>
    /// Transitional: ModalAmbitus -> Cadential -> (0,7).
    /// Terminal shaped for connection to subsequent material (e.g., psalm tone differentia).
    /// </summary>
    Transitional,

    /// <summary>
    /// Melismatic Summary: Finalis -> Melismatic -> Finalis.
    /// Ornate terminal that summarizes the melodic content of preceding phrases.
    /// </summary>
    MelismaticSummary,

    /// <summary>
    /// Cauda: Tenor -> Melismatic -> Finalis.
    /// Brief melismatic tail descending from tenor to finalis (5-15 notes).
    /// </summary>
    Cauda,

    /// <summary>
    /// Direct Cadence: Tenor -> Cadential -> Finalis.
    /// Simple cadence directly from tenor to finalis.
    /// </summary>
    DirectCadence,

    /// <summary>
    /// Formula Closure: Finalis -> Formulaic -> Finalis.
    /// Formulaic terminal that begins and ends on finalis.
    /// </summary>
    FormulaClosure,

    /// <summary>
    /// Formulaic Cadence: Tenor -> Formulaic -> Finalis.
    /// Stock-formula terminal moving from tenor to finalis.
    /// </summary>
    FormulaicCadence,

    /// <summary>
    /// Formulaic Terminal: ModalAmbitus -> Formulaic -> Finalis.
    /// Formulaic terminal spanning the modal range to finalis.
    /// </summary>
    FormulaicTerminal,

    /// <summary>
    /// Extended Melisma: ModalAmbitus -> Melismatic -> Finalis.
    /// Long melismatic terminal spanning the full modal range to finalis.
    /// A defining structural feature in elaborate genres.
    /// </summary>
    ExtendedMelisma,

    /// <summary>
    /// Descent Melisma: UpperAmbitus -> Melismatic -> Finalis.
    /// Melismatic terminal descending from upper ambitus to finalis.
    /// </summary>
    DescentMelisma,

    /// <summary>
    /// Half Cadence: Tenor -> Cadential -> Confinalis.
    /// Open cadence resolving to confinalis rather than finalis.
    /// </summary>
    HalfCadence,

    /// <summary>
    /// Strophic Repeat: Finalis -> Iterative -> Finalis.
    /// Iterative terminal that loops back for subsequent strophes.
    /// </summary>
    StrophicRepeat,

    #endregion

    // ═══════════════════════════════════════════════════════════════════════════
    // CONNECTIVE PHRASES (5 types) - Transitions between sections
    // ═══════════════════════════════════════════════════════════════════════════

    #region Connective

    /// <summary>
    /// Bridge: ModalAmbitus -> Formulaic -> Tenor.
    /// Short transitional unit resetting pitch for subsequent phrase.
    /// </summary>
    Bridge,

    /// <summary>
    /// Iterative: ModalAmbitus -> Iterative -> ModalAmbitus.
    /// Repeats melodic contour of preceding phrase with different text.
    /// </summary>
    Iterative,

    /// <summary>
    /// Progressive Bridge: Tenor -> Progressive -> ModalAmbitus.
    /// Transitional phrase driving melodic focus outward across the modal range.
    /// </summary>
    ProgressiveBridge,

    /// <summary>
    /// Free Melisma: Tenor -> Melismatic -> ModalAmbitus.
    /// Melismatic connective passage from tenor expanding across modal range.
    /// </summary>
    FreeMelisma,

    /// <summary>
    /// Melismatic Bridge: ModalAmbitus -> Melismatic -> ModalAmbitus.
    /// Melismatic transition between tonal centers spanning the full modal range.
    /// </summary>
    MelismaticBridge,

    #endregion

    // ═══════════════════════════════════════════════════════════════════════════
    // SPECIAL PHRASE (1 type) - Unique structural role
    // ═══════════════════════════════════════════════════════════════════════════

    #region Special

    /// <summary>
    /// Climactic: UpperAmbitus -> Virtuosic -> UpperAmbitus.
    /// Virtuosic passage at the top of the modal range. The acme of melodic intensity.
    /// </summary>
    Climactic,

    #endregion

    // ═══════════════════════════════════════════════════════════════════════════
    // FREE COMPOSITION (4 types) - User-defined structure
    // ═══════════════════════════════════════════════════════════════════════════

    #region Free Composition

    /// <summary>
    /// Inventio: User-defined opening phrase (free initial).
    /// </summary>
    Inventio,

    /// <summary>
    /// Mediatio Inventa: User-defined middle phrase (free medial).
    /// </summary>
    MediatioInventa,

    /// <summary>
    /// Terminatio: User-defined closing phrase (free terminal).
    /// </summary>
    Terminatio,

    /// <summary>
    /// Transitus: User-defined transitional phrase (free connective).
    /// </summary>
    Transitus

    #endregion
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

    /// <summary>Terminal phrases (Apodosis): Modal closure.</summary>
    Terminal,

    /// <summary>Connective phrases: Transitions between sections.</summary>
    Connective,

    /// <summary>Special phrases: Unique structural roles.</summary>
    Special
}
