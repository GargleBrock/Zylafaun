using System.Windows.Media;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Base class for palette items in the context-aware palette.
/// </summary>
public abstract class PaletteItem
{
    private static readonly SolidColorBrush DefaultTextBrush = Brushes.White;
    private static readonly SolidColorBrush DefaultBackgroundBrush = Brushes.Black;

    static PaletteItem()
    {
        // Brushes.White and Brushes.Black are already frozen
    }

    /// <summary>
    /// Display name shown in the palette.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Display name for data binding (same as Name).
    /// </summary>
    public string DisplayName => Name;

    /// <summary>
    /// Optional description shown as tooltip.
    /// </summary>
    public string? Description { get; }

    /// <summary>
    /// Tooltip text for the palette item (returns Description).
    /// </summary>
    public string? ToolTip => Description;

    /// <summary>
    /// Icon or glyph for the palette item (optional).
    /// </summary>
    public string? IconGlyph { get; init; }

    /// <summary>
    /// Background color for the palette item (optional).
    /// </summary>
    public Color? BackgroundColor { get; init; }

    /// <summary>
    /// The editing level this palette item belongs to.
    /// </summary>
    public abstract EditingLevel Level { get; }

    /// <summary>
    /// Short abbreviation shown on the palette button.
    /// Defaults to Name; override for compact display.
    /// </summary>
    public virtual string Abbreviation => Name;

    /// <summary>
    /// Text brush for data binding. Returns white by default.
    /// </summary>
    public virtual Brush TextBrush => DefaultTextBrush;

    /// <summary>
    /// Background brush for data binding. Returns black by default.
    /// </summary>
    public virtual Brush BackgroundBrush => DefaultBackgroundBrush;

    /// <summary>
    /// Opacity for data binding. Returns 1.0 by default.
    /// </summary>
    public virtual double Opacity => 1.0;

    protected PaletteItem(string name, string? description = null)
    {
        Name = name;
        Description = description;
    }

    public override string ToString() => Name;
}

/// <summary>
/// Palette item for chant-level units (Level 3 / Composition level palette).
/// </summary>
public sealed class ChantLevelPaletteItem : PaletteItem
{
    /// <summary>
    /// The chant kind this palette item creates.
    /// </summary>
    public ChantLevelKind ChantKind { get; }

    /// <summary>
    /// The morphology profile this palette item creates. Source of truth going
    /// forward; <see cref="ChantKind"/> is the bridge view for transitional callers.
    /// </summary>
    public MelodicMorphologyProfile MorphologyProfile { get; }

    public override EditingLevel Level => EditingLevel.ChantSuite;

    /// <summary>
    /// Musical abbreviation for the palette button (e.g. "Arch", "Recit", "Jubil").
    /// Derived from the morphology category — never a liturgical-genre letter.
    /// </summary>
    public override string Abbreviation => MorphologyProfile.Preset.Abbreviation();

    public ChantLevelPaletteItem(ChantLevelKind kind)
        : base(kind.DisplayName(), kind.Description())
    {
        ChantKind = kind;
        MorphologyProfile = kind.ToProfile();
    }

    /// <summary>
    /// Constructs a palette item directly from a morphology preset. The user-facing
    /// Name and Description come from the profile (descriptive, no liturgical strings).
    /// </summary>
    public ChantLevelPaletteItem(MelodicMorphologyProfile profile)
        : base(profile.DisplayName, profile.Description)
    {
        MorphologyProfile = profile;
        ChantKind = profile.ToLegacyKind();
    }
}

/// <summary>
/// Palette item for a liturgical assemblage template (Chant Suite level).
/// Selecting it expands the template's prescribed chant-unit sequence into the
/// suite. The assemblage chooser previously lived in the Suite Properties
/// dialog; it now lives in the timeline palette (ISS-005).
/// </summary>
public sealed class AssemblagePaletteItem : PaletteItem
{
    /// <summary>The assemblage template this item expands.</summary>
    public AssemblageKind Assemblage { get; }

    public override EditingLevel Level => EditingLevel.ChantSuite;

    public AssemblagePaletteItem(AssemblageKind kind)
        : base(kind.DisplayName(), kind.Description())
    {
        Assemblage = kind;
    }
}

/// <summary>
/// Palette item for an "inventio" — a user-defined chant unit added directly to
/// the suite (<see cref="ChantLevelKind.UndefinedChant"/>). Placeholder for the
/// future ability to name and register custom inventio units in the palette.
/// </summary>
public sealed class InventioPaletteItem : PaletteItem
{
    public override EditingLevel Level => EditingLevel.ChantSuite;

    public InventioPaletteItem()
        : base("Inventio", "User-defined chant unit (you shape its structure)")
    {
    }
}

/// <summary>
/// Palette item for phrase kinds (Level 2 / ChantUnit level palette).
/// Uses the unified PhraseTypeKind for functional phrase types.
/// </summary>
public sealed class PhraseLevelPaletteItem : PaletteItem
{
    /// <summary>
    /// The functional phrase type this palette item creates.
    /// </summary>
    public PhraseTypeKind PhraseType { get; }

    /// <summary>
    /// The functional category of this phrase type.
    /// </summary>
    public Zylafaun.Services.Generators.GregorianChant.Navigation.PhraseCategory Category => PhraseTypeRegistry.GetCategory(PhraseType);

    /// <summary>
    /// Whether this phrase type is frequently used in the current genre.
    /// Set by the palette provider based on genre configuration.
    /// </summary>
    public bool IsFrequent { get; set; }

    public override EditingLevel Level => EditingLevel.ChantUnit;

    /// <summary>
    /// Two-letter abbreviation for compact display.
    /// </summary>
    public override string Abbreviation => PhraseTypeRegistry.GetAbbreviation(PhraseType);

    public PhraseLevelPaletteItem(PhraseTypeKind phraseType, string? description = null)
        : base(PhraseTypeRegistry.GetDisplayName(phraseType), description ?? PhraseTypeRegistry.GetToolTip(phraseType))
    {
        PhraseType = phraseType;
    }
}

/// <summary>
/// Palette item for phrase components (Level 1 / Phrase level palette).
/// </summary>
public sealed class ComponentLevelPaletteItem : PaletteItem
{
    /// <summary>
    /// The phrase component kind this palette item creates.
    /// </summary>
    public PhraseComponentKind ComponentKind { get; }

    public override EditingLevel Level => EditingLevel.Phrase;

    public ComponentLevelPaletteItem(PhraseComponentKind kind, string? description = null)
        : base(GetDisplayName(kind), description ?? GetDescription(kind))
    {
        ComponentKind = kind;
    }

    private static string GetDisplayName(PhraseComponentKind kind) => kind switch
    {
        // Initial phrases
        PhraseComponentKind.Intonation => "Intonation",
        PhraseComponentKind.DirectRecitation => "Direct Recitation",
        PhraseComponentKind.Exclamatory => "Exclamatory",

        // Medial phrases
        PhraseComponentKind.StableRecitation => "Stable Recitation",
        PhraseComponentKind.Progressive => "Progressive",
        PhraseComponentKind.Elaborative => "Elaborative",
        PhraseComponentKind.Parenthetical => "Parenthetical",

        // Terminal phrases
        PhraseComponentKind.Cadential => "Cadential",
        PhraseComponentKind.Transitional => "Transitional",
        PhraseComponentKind.MelismaticSummary => "Melismatic Summary",

        // Connective phrases
        PhraseComponentKind.Bridge => "Bridge",
        PhraseComponentKind.Iterative => "Iterative",

        // Special terminal
        PhraseComponentKind.Cauda => "Cauda",

        _ => kind.ToString()
    };

    private static string GetDescription(PhraseComponentKind kind) => kind switch
    {
        // Initial phrases
        PhraseComponentKind.Intonation => "Moves from finalis up to tenor, defining the mode's scale",
        PhraseComponentKind.DirectRecitation => "Starts directly on tenor for longer texts",
        PhraseComponentKind.Exclamatory => "Begins at top of ambitus, descends to tenor (rare, emphatic)",

        // Medial phrases
        PhraseComponentKind.StableRecitation => "Maintains tenor with minor fluctuations",
        PhraseComponentKind.Progressive => "Moves melodic focus from tenor to confinalis",
        PhraseComponentKind.Elaborative => "Melismatic phrase for melodic variety",
        PhraseComponentKind.Parenthetical => "Short formulaic insertion (e.g., 'dicit Dominus')",

        // Terminal phrases
        PhraseComponentKind.Cadential => "Standard conclusion descending to finalis",
        PhraseComponentKind.Transitional => "Shaped to lead into Psalm Tone differentia",
        PhraseComponentKind.MelismaticSummary => "Ornate terminal summarizing the melodic content of preceding phrases",

                // Connective phrases
                PhraseComponentKind.Bridge => "Short transition resetting pitch between phrases",
                PhraseComponentKind.Iterative => "Repeats preceding melodic contour with new text",

                // Special terminal
                PhraseComponentKind.Cauda => "Special terminal marker with distinct modal profile",

                _ => ""
            };
        }

/// <summary>
/// Palette item for melodic segments (Level 1 / Phrase level palette).
/// Uses historically-grounded chant terminology (Initium, Tuba, Mediatio, etc.).
/// </summary>
public sealed class MelodicSegmentPaletteItem : PaletteItem
{
    /// <summary>
    /// The melodic segment kind this palette item creates.
    /// </summary>
    public MelodicSegmentKind SegmentKind { get; }

    /// <summary>
    /// The functional category of this melodic segment.
    /// </summary>
    public MelodicSegmentCategory Category => SegmentKind.GetCategory();

    public override EditingLevel Level => EditingLevel.Phrase;

    /// <summary>
    /// Two-letter abbreviation for compact display.
    /// </summary>
    public override string Abbreviation => SegmentKind.GetAbbreviation();

    public MelodicSegmentPaletteItem(MelodicSegmentKind kind, string? description = null)
        : base(kind.GetDisplayName(), description ?? kind.GetDescription())
    {
        SegmentKind = kind;
    }
}
