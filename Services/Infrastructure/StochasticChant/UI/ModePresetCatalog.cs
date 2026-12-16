using System.Collections.Generic;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Infrastructure.StochasticChant.UI;

public static class ModePresetCatalog
{
    public sealed record ModePresetItem(string Group, string Name, ModeProfile Profile)
    {
        public string DisplayName => $"{Name} - {Group}";

        public override string ToString() => DisplayName;
    }

    public static IReadOnlyList<ModePresetItem> All { get; } =
    [
        new("Authentic", "I: Dorian", ModePresets.Dorian),
        new("Plagal", "II: Hypodorian", ModePresets.Hypodorian),
        new("Authentic", "III: Phrygian", ModePresets.Phrygian),
        new("Plagal", "IV: Hypophrygian", ModePresets.Hypophrygian),
        new("Authentic", "V: Lydian", ModePresets.Lydian),
        new("Plagal", "VI: Hypolydian", ModePresets.Hypolydian),
        new("Authentic", "VII: Mixolydian", ModePresets.Mixolydian),
        new("Plagal", "VIII: Hypomixolydian", ModePresets.Hypomixolydian),
        // Post-Gregorian extension (corpus-less, stochastic-only). Must stay at
        // index 8: recipe reload maps mode number N to All[N - 1].
        new("Authentic", "IX: Aeolian", ModePresets.Aeolian)
    ];
}
