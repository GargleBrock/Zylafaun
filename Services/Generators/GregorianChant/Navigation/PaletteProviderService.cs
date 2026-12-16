using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Default implementation of IPaletteProvider that returns predefined palette items.
/// </summary>
public class PaletteProviderService : IPaletteProvider
{
    /// <summary>
    /// Singleton instance.
    /// </summary>
    public static PaletteProviderService Instance { get; } = new();

    private PaletteProviderService() { }

    /// <inheritdoc />
    public IReadOnlyList<PaletteItem> GetPaletteItems(EditingLevel level) => level switch
    {
        EditingLevel.ChantSuite => PaletteItemCollections.ChantLevelItems.CastArray<PaletteItem>().AsSpan().ToArray(),
        EditingLevel.ChantUnit => PaletteItemCollections.PhraseLevelItems.CastArray<PaletteItem>().AsSpan().ToArray(),
        EditingLevel.Phrase => PaletteItemCollections.ComponentLevelItems.CastArray<PaletteItem>().AsSpan().ToArray(),
        EditingLevel.Component => [],  // Component level shows parameter editors, not palette items
        _ => []
    };

    /// <inheritdoc />
    public IReadOnlyList<PaletteGroup> GetGroupedPaletteItems(EditingLevel level) => level switch
    {
        EditingLevel.ChantSuite => ToGroups(PaletteItemCollections.ChantLevelItemsGrouped),
        EditingLevel.ChantUnit => ToGroups(PaletteItemCollections.PhraseLevelItemsGrouped),
        EditingLevel.Phrase => ToGroups(PaletteItemCollections.ComponentLevelItemsGrouped),
        EditingLevel.Component => [],
        _ => []
    };

    private static IReadOnlyList<PaletteGroup> ToGroups<T>(
        ImmutableArray<(string GroupName, ImmutableArray<T> Items)> source)
        where T : PaletteItem
    {
        return source
            .Select(g => new PaletteGroup(g.GroupName, g.Items.CastArray<PaletteItem>()))
            .ToArray();
    }
}
