using System.Collections.Generic;

namespace Zylafaun.Services.Generators.ByzantineChant;

/// <summary>
/// A chant of the Byzantine chant studio as it is saved with its melody asset: the form, the
/// settings, and every phrase with the formulas it holds, by the library's names for them. The
/// formulas are named, not copied: opening the chant again reads them from the library
/// (<see cref="ByzantineFormulaLibraryFolder"/>), which is private and never saved anywhere.
/// </summary>
public sealed class ByzantineChantRecipe
{
    /// <summary>The form, by the library's <c>profileId</c> (<see cref="ByzantineModeForm.ProfileId"/>).</summary>
    public string ProfileId { get; set; } = string.Empty;
    public int Seed { get; set; }
    /// <summary>Beats (chronoi) a minute.</summary>
    public int BeatsPerMinute { get; set; } = ByzantineChantDraft.DefaultBeatsPerMinute;
    /// <summary>Beats of silence between two phrases.</summary>
    public int RestBeatsBetweenPhrases { get; set; } = 1;
    public int MaxFormulasPerPhrase { get; set; } = 3;
    public bool StrictAccents { get; set; } = true;
    public bool ReciteLeadingSyllables { get; set; } = true;
    public int RepeatDistance { get; set; } = 8;
    /// <summary>The formulas the user has ruled out, by <c>variantId</c>.</summary>
    public List<string> ExcludedFormulas { get; set; } = new();
    public List<ByzantineRecipePhrase> Phrases { get; set; } = new();
}

/// <summary>One phrase of a <see cref="ByzantineChantRecipe"/>.</summary>
public sealed class ByzantineRecipePhrase
{
    /// <summary>The cadence pitch asked for, in steps from the final; null = free.</summary>
    public int? CadenceDegree { get; set; }
    /// <summary>The accent pattern asked for; null = none.</summary>
    public string? AccentPattern { get; set; }
    public bool IsLocked { get; set; }
    /// <summary>The pitch the phrase follows, in steps from the final.</summary>
    public int StartDegree { get; set; }
    public int RecitedSyllables { get; set; }
    /// <summary>The accent pattern of the phrase as built.</summary>
    public string BuiltAccentPattern { get; set; } = string.Empty;
    /// <summary>The phrase's formulas in order, by <c>variantId</c>; empty = not built.</summary>
    public List<string> Formulas { get; set; } = new();
}
