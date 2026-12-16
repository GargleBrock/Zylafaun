using System;
using System.Windows.Controls;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Shared population/read logic for the node-level "Texture" combo boxes. Texture
/// is an inherited+overrideable parameter (see <see cref="ViewModels.ChantStudio.ChantTimelineNode.TextureState"/>):
/// the combo offers an explicit "(Inherit)" entry mapping to <c>null</c> plus the
/// concrete <see cref="TextureState"/> values, mirroring how the Mode combo offers
/// "(inherit)". Used by the Chant Unit, Phrase, and Word dialogs so all three
/// present the same inherit/override choice.
/// </summary>
internal static class TextureComboHelper
{
    public const string InheritLabel = "(Inherit)";

    /// <summary>Fills the combo with the inherit sentinel followed by every texture value.</summary>
    public static void Populate(ComboBox combo)
    {
        combo.Items.Clear();
        combo.Items.Add(InheritLabel);
        foreach (var t in Enum.GetValues<TextureState>())
            combo.Items.Add(t);
    }

    /// <summary>Selects the inherit sentinel when <paramref name="value"/> is null, else the matching value.</summary>
    public static void Select(ComboBox combo, TextureState? value)
        => combo.SelectedItem = (object?)value ?? InheritLabel;

    /// <summary>Returns the selected override, or null when "(Inherit)" is selected.</summary>
    public static TextureState? Read(ComboBox combo)
        => combo.SelectedItem as TextureState?;
}
