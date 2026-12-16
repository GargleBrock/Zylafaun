namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Represents the current editing level in the Russian Doll UI pattern.
/// Each level corresponds to a structural level in the chant ontology.
/// </summary>
/// <remarks>
/// From GENERATOR_OVERHAUL_HANDOFF.md:
/// | Level | Unit Type        | Palette Items                          | Double-Click    |
/// |-------|------------------|----------------------------------------|-----------------|
/// | 3     | Chant-Level      | Antiphon, Responsory, Hymn, Alleluia   | Opens Level 2   |
/// | 2     | Phrase-Level     | Opening, Medial, Closing (+ presets)   | Opens Level 1   |
/// | 1     | Component-Level  | Initium, Recitative, Mediatio, etc.    | Edit params     |
/// | 0     | Chant Suite      | Full chant suites / chant units        | Opens Level 3   |
/// </remarks>
public enum EditingLevel
{
    /// <summary>
    /// Chant suite level (Level 0): Managing multiple chant units.
    /// Palette shows complete chant types. Double-click opens a chant at Level 3.
    /// </summary>
    ChantSuite = 0,

    /// <summary>
    /// Component level (Level 1): Editing phrase components.
    /// Palette shows Initium, Recitative, Mediatio, Differentia, Flexa, Cauda.
    /// Double-click edits component parameters.
    /// </summary>
    Component = 1,

    /// <summary>
    /// Phrase level (Level 2): Editing phrase-level units.
    /// Palette shows Opening, Medial, Closing phrases plus formal module presets.
    /// Double-click opens a phrase at Level 1.
    /// </summary>
    Phrase = 2,

    /// <summary>
    /// Chant unit level (Level 3): Editing within a single chant.
    /// Palette shows formal modules and phrase types.
    /// Double-click opens a phrase section at Level 2.
    /// </summary>
    ChantUnit = 3,

    /// <summary>
    /// Composition root level (Level -1): The top-level composition object.
    /// Contains the Chant Suite.
    /// </summary>
    CompositionRoot = 4
}

/// <summary>
/// Extension methods for EditingLevel.
/// </summary>
public static class EditingLevelExtensions
{
    /// <summary>
    /// Returns the display name for this editing level.
    /// </summary>
    public static string DisplayName(this EditingLevel level) => level switch
    {
        EditingLevel.CompositionRoot => "Composition Root",
        EditingLevel.ChantSuite => "Chant Suite",
        EditingLevel.ChantUnit => "Chant",
        EditingLevel.Phrase => "Phrase",
        EditingLevel.Component => "Component",
        _ => level.ToString()
    };

    /// <summary>
    /// Returns a brief description of this editing level.
    /// </summary>
    public static string Description(this EditingLevel level) => level switch
    {
        EditingLevel.CompositionRoot => "Manage the composition root",
        EditingLevel.ChantSuite => "Manage chant units in the suite",
        EditingLevel.ChantUnit => "Edit phrases within a chant",
        EditingLevel.Phrase => "Edit components within a phrase",
        EditingLevel.Component => "Edit component parameters",
        _ => ""
    };

    /// <summary>
    /// Returns the level to navigate to when drilling down (double-click).
    /// Returns null if already at the deepest level.
    /// </summary>
    public static EditingLevel? DrillDownLevel(this EditingLevel level) => level switch
    {
        EditingLevel.CompositionRoot => EditingLevel.ChantSuite,
        EditingLevel.ChantSuite => EditingLevel.ChantUnit,
        EditingLevel.ChantUnit => EditingLevel.Phrase,
        EditingLevel.Phrase => EditingLevel.Component,
        EditingLevel.Component => null,  // Deepest level - edit params instead
        _ => null
    };

    /// <summary>
    /// Returns the level to navigate to when drilling up (breadcrumb click).
    /// Returns null if already at the top level.
    /// </summary>
    public static EditingLevel? DrillUpLevel(this EditingLevel level) => level switch
    {
        EditingLevel.Component => EditingLevel.Phrase,
        EditingLevel.Phrase => EditingLevel.ChantUnit,
        EditingLevel.ChantUnit => EditingLevel.ChantSuite,
        EditingLevel.ChantSuite => EditingLevel.CompositionRoot,
        EditingLevel.CompositionRoot => null,  // Top level
        _ => null
    };

    /// <summary>
    /// Returns true if drill-down navigation is available from this level.
    /// </summary>
    public static bool CanDrillDown(this EditingLevel level) => level.DrillDownLevel().HasValue;

    /// <summary>
    /// Returns true if drill-up navigation is available from this level.
    /// </summary>
    public static bool CanDrillUp(this EditingLevel level) => level.DrillUpLevel().HasValue;

    /// <summary>
    /// Returns the corresponding ontology level number.
    /// Root = 0 (CompositionRoot), increasing toward leaves.
    /// </summary>
    public static int OntologyLevel(this EditingLevel level) => level switch
    {
        EditingLevel.CompositionRoot => 0,
        EditingLevel.ChantSuite => 1,
        EditingLevel.ChantUnit => 2,
        EditingLevel.Phrase => 3,
        EditingLevel.Component => 4,
        _ => -1
    };
}
