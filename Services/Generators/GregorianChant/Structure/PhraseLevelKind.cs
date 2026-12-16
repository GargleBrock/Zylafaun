namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Represents Level 1 phrase-level units in the chant ontology.
/// Teleological musical units that generate and/or discharge obligation.
/// </summary>
/// <remarks>
/// From chant_ontology.md:
/// - A phrase must contain a Cadence to qualify as a phrase.
/// - A Cauda may follow a cadence but is not part of the phrase core.
/// </remarks>
public enum PhraseLevelKind
{
    /// <summary>
    /// Opening phrase: Initiates the musical structure.
    /// Typically begins with Intonation or Opening Gesture, generates strong obligation.
    /// </summary>
    Opening,

    /// <summary>
    /// Medial phrase: Continues the musical structure.
    /// Maintains or builds obligation, typically ends with weak cadence.
    /// </summary>
    Medial,

    /// <summary>
    /// Closing phrase: Concludes the musical structure.
    /// Discharges accumulated obligation, ends with strong cadence.
    /// </summary>
    Closing
}

/// <summary>
/// Extension methods for PhraseLevelKind.
/// </summary>
public static class PhraseLevelKindExtensions
{
    /// <summary>
    /// Returns the typical cadence strength for this phrase level.
    /// </summary>
    public static double TypicalCadenceStrength(this PhraseLevelKind kind) => kind switch
    {
        PhraseLevelKind.Opening => 0.4,   // Weak cadence (allows continuation)
        PhraseLevelKind.Medial => 0.4,    // Weak cadence
        PhraseLevelKind.Closing => 1.0,   // Strong cadence (full closure)
        _ => 0.4
    };

    /// <summary>
    /// Returns true if this phrase level typically initiates with an intonation.
    /// </summary>
    public static bool TypicallyHasIntonation(this PhraseLevelKind kind)
        => kind == PhraseLevelKind.Opening;

    /// <summary>
    /// Returns the display name for this phrase level.
    /// </summary>
    public static string DisplayName(this PhraseLevelKind kind) => kind switch
    {
        PhraseLevelKind.Opening => "Prime Colon",
        PhraseLevelKind.Medial => "Medial Phrase",
        PhraseLevelKind.Closing => "Closing Phrase",
        _ => kind.ToString()
    };
}
