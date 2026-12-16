using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Provides context-aware palette items based on the current editing level.
/// </summary>
public interface IPaletteProvider
{
    /// <summary>
    /// Gets palette items for the specified editing level.
    /// </summary>
    /// <param name="level">The current editing level.</param>
    /// <returns>Collection of palette items appropriate for the level.</returns>
    IReadOnlyList<PaletteItem> GetPaletteItems(EditingLevel level);

    /// <summary>
    /// Gets grouped palette items for the specified editing level.
    /// </summary>
    /// <param name="level">The current editing level.</param>
    /// <returns>Groups of palette items with group names.</returns>
    IReadOnlyList<PaletteGroup> GetGroupedPaletteItems(EditingLevel level);
}

/// <summary>
/// Represents a group of palette items with a display name.
/// </summary>
/// <param name="Name">The group display name.</param>
/// <param name="Items">The palette items in this group.</param>
public readonly record struct PaletteGroup(string Name, ImmutableArray<PaletteItem> Items)
{
    /// <summary>
    /// Returns true if the group is empty.
    /// </summary>
    public bool IsEmpty => Items.IsDefaultOrEmpty;

    /// <summary>
    /// Returns the count of items in the group.
    /// </summary>
    public int Count => Items.IsDefault ? 0 : Items.Length;
}
