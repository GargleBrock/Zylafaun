namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Defines the liturgical assemblage template used to populate Level 1 children
/// of the Chant Suite. Each template prescribes a historically-informed sequence
/// of <see cref="ChantLevelKind"/> units.
/// </summary>
/// <remarks>
/// These are DEFAULT CUSTOMARY structures, not mandates.
/// Users retain full creative control to modify after creation.
/// </remarks>
public enum AssemblageKind
{
    /// <summary>
    /// Antiphonal (Standard): Antiphon → Psalm Tone → Gloria Patri → Antiphon Repeat.
    /// Primary constraint: Psalm Tone must match Antiphon mode.
    /// </summary>
    Antiphonal,

    /// <summary>
    /// Responsorial (Prolix / Great Responsory): Respond → Verse → Repetenda (Partial Respond).
    /// Primary constraint: Verse must match Respond mode.
    /// </summary>
    ResponsorialProlix,

    /// <summary>
    /// Responsorial (Short): Respond → Verse → Respond Repeat.
    /// Primary constraint: Verse must match Respond mode.
    /// </summary>
    ResponsorialShort,

    /// <summary>
    /// Mass Ordinary (Cyclic): Kyrie → Gloria → Credo → Sanctus → Agnus Dei.
    /// No modal constraint required; melodic density should be consistent.
    /// </summary>
    MassOrdinary,

    /// <summary>
    /// Mass Proper (Variable): Introit → Gradual → Alleluia → Offertory → Communion.
    /// Modal variety preferred; melodic density should be high (melismatic).
    /// </summary>
    MassProper,

    /// <summary>
    /// Strophic (Hymnal): Stanza → Stanza → Stanza → Amen.
    /// All stanzas share the same melody.
    /// </summary>
    Strophic,

    /// <summary>
    /// Directum (Tract): Verse 1 → Verse 2 → Verse 3 → Verse n.
    /// Linear chain with no refrains; formulaic psalm-tone-based.
    /// </summary>
    Directum,

    /// <summary>
    /// Litany (Iterative): Invocation → Response → Invocation → Response.
    /// Repeated formula with varying petitions.
    /// </summary>
    LitanyIterative
}

/// <summary>
/// Extension methods for <see cref="AssemblageKind"/>.
/// </summary>
public static class AssemblageKindExtensions
{
    /// <summary>
    /// Returns the display name for this assemblage kind.
    /// </summary>
    public static string DisplayName(this AssemblageKind kind) => kind switch
    {
        AssemblageKind.Antiphonal => "Antiphonal (Standard)",
        AssemblageKind.ResponsorialProlix => "Responsorial (Prolix)",
        AssemblageKind.ResponsorialShort => "Responsorial (Short)",
        AssemblageKind.MassOrdinary => "Mass Ordinary (Cyclic)",
        AssemblageKind.MassProper => "Mass Proper (Variable)",
        AssemblageKind.Strophic => "Strophic (Hymnal)",
        AssemblageKind.Directum => "Directum (Tract)",
        AssemblageKind.LitanyIterative => "Litany (Iterative)",
        _ => kind.ToString()
    };

    /// <summary>
    /// Returns a brief description of the assemblage template.
    /// </summary>
    public static string Description(this AssemblageKind kind) => kind switch
    {
        AssemblageKind.Antiphonal => "Antiphon \u2192 Psalm Tone \u2192 Gloria Patri \u2192 Antiphon Repeat",
        AssemblageKind.ResponsorialProlix => "Respond \u2192 Verse \u2192 Repetenda (Partial Respond)",
        AssemblageKind.ResponsorialShort => "Respond \u2192 Verse \u2192 Respond Repeat",
        AssemblageKind.MassOrdinary => "Kyrie \u2192 Gloria \u2192 Credo \u2192 Sanctus \u2192 Agnus Dei",
        AssemblageKind.MassProper => "Introit \u2192 Gradual \u2192 Alleluia \u2192 Offertory \u2192 Communion",
        AssemblageKind.Strophic => "Stanza \u2192 Stanza \u2192 Stanza \u2192 Amen",
        AssemblageKind.Directum => "Verse 1 \u2192 Verse 2 \u2192 Verse 3 \u2192 Verse n",
        AssemblageKind.LitanyIterative => "Invocation \u2192 Response \u2192 Invocation \u2192 Response",
        _ => ""
    };
}
