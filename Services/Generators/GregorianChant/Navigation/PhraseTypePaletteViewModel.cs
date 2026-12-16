using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// View model for a phrase type palette item.
/// Provides bindable properties for display and interaction.
/// </summary>
public sealed class PhraseTypePaletteItemViewModel : INotifyPropertyChanged
{
    private static readonly SolidColorBrush NormalBorderBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush HighlightedBorderBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush DimmedTextBrush = new(Color.FromRgb(0x50, 0x50, 0x50));
    private static readonly SolidColorBrush NormalTextBrush = Brushes.White;

    // Background colors for applicability
    private static readonly SolidColorBrush ApplicableBackgroundBrush = Brushes.Black;
    private static readonly SolidColorBrush NonApplicableBackgroundBrush = new(Color.FromRgb(0x28, 0x28, 0x28)); // Darker gray

    // Category colors
    private static readonly SolidColorBrush InitialCategoryBrush = new(Color.FromRgb(0x8B, 0xC3, 0x4A));    // Green
    private static readonly SolidColorBrush MedialCategoryBrush = new(Color.FromRgb(0x42, 0xA5, 0xF5));     // Blue
    private static readonly SolidColorBrush TerminalCategoryBrush = new(Color.FromRgb(0xFF, 0xA7, 0x26));   // Orange
    private static readonly SolidColorBrush ConnectiveCategoryBrush = new(Color.FromRgb(0xAB, 0x47, 0xBC)); // Purple
    private static readonly SolidColorBrush SpecialCategoryBrush = new(Color.FromRgb(0xFF, 0xD7, 0x00));    // Gold

    static PhraseTypePaletteItemViewModel()
    {
        NormalBorderBrush.Freeze();
        HighlightedBorderBrush.Freeze();
        DimmedTextBrush.Freeze();
        NonApplicableBackgroundBrush.Freeze();
        InitialCategoryBrush.Freeze();
        MedialCategoryBrush.Freeze();
        TerminalCategoryBrush.Freeze();
        ConnectiveCategoryBrush.Freeze();
        SpecialCategoryBrush.Freeze();
    }

    private bool _isApplicableToCurrentGenre;
    private bool _isButtonHovered;
    private bool _isCategoryHighlighted;

    public PhraseTypePaletteItemViewModel(PhraseTypeKind kind)
    {
        Kind = kind;
        var metadata = PhraseTypeRegistry.GetMetadata(kind);
        DisplayName = metadata.DisplayName;
        Abbreviation = metadata.Abbreviation;
        Category = metadata.Category;

        // Build tooltip with genre suffix
        var genreNames = string.Join(", ", metadata.ApplicableGenres.Select(g => g.DisplayName()));
        ToolTip = $"{metadata.ToolTip} [Used by: {genreNames}]";
    }

    /// <summary>
    /// The phrase type this item represents.
    /// </summary>
    public PhraseTypeKind Kind { get; }

    /// <summary>
    /// Human-readable name for display.
    /// </summary>
    public string DisplayName { get; }

    /// <summary>
    /// Two-letter abbreviation for compact display.
    /// </summary>
    public string Abbreviation { get; }

    /// <summary>
    /// Functional category of this phrase type.
    /// </summary>
    public PhraseCategory Category { get; }

    /// <summary>
    /// Explanatory tooltip text.
    /// </summary>
    public string ToolTip { get; }

    /// <summary>
    /// Whether this phrase type is applicable to the currently selected genre.
    /// </summary>
    public bool IsApplicableToCurrentGenre
    {
        get => _isApplicableToCurrentGenre;
        set
        {
            if (_isApplicableToCurrentGenre != value)
            {
                _isApplicableToCurrentGenre = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(BorderBrush));
                OnPropertyChanged(nameof(TextBrush));
                OnPropertyChanged(nameof(BackgroundBrush));
                OnPropertyChanged(nameof(Opacity));
            }
        }
    }

    /// <summary>
    /// Whether this specific button is being hovered over by the mouse.
    /// </summary>
    public bool IsButtonHovered
    {
        get => _isButtonHovered;
        set
        {
            if (_isButtonHovered != value)
            {
                _isButtonHovered = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TextBrush));
            }
        }
    }

    /// <summary>
    /// Whether this item's category is highlighted because an applicable button
    /// of the same category is being hovered.
    /// </summary>
    public bool IsCategoryHighlighted
    {
        get => _isCategoryHighlighted;
        set
        {
            if (_isCategoryHighlighted != value)
            {
                _isCategoryHighlighted = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TextBrush));
            }
        }
    }

    /// <summary>
    /// Border brush based on applicability and hover state.
    /// </summary>
    public SolidColorBrush BorderBrush =>
        IsButtonHovered ? HighlightedBorderBrush : NormalBorderBrush;

    /// <summary>
    /// Background brush based on applicability.
    /// Applicable items: black; Non-applicable items: dark gray.
    /// </summary>
    public SolidColorBrush BackgroundBrush =>
        IsApplicableToCurrentGenre ? ApplicableBackgroundBrush : NonApplicableBackgroundBrush;

    /// <summary>
    /// Text brush based on applicability, button hover, and category highlight state.
    /// - Applicable items always show category color.
    /// - Non-applicable items show category color only when this specific button is hovered
    ///   or when the category is highlighted (because an applicable sibling is hovered).
    /// - Otherwise, text is white.
    /// </summary>
    public SolidColorBrush TextBrush
    {
        get
        {
            // Applicable items always show their category color.
            if (IsApplicableToCurrentGenre)
            {
                return GetCategoryBrush();
            }

            // Non-applicable item hovered directly: highlight just this button.
            if (IsButtonHovered)
            {
                return GetCategoryBrush();
            }

            // Category highlighted (an applicable sibling of the same category is hovered):
            // highlight all items of that category.
            if (IsCategoryHighlighted)
            {
                return GetCategoryBrush();
            }

            return NormalTextBrush;
        }
    }

    private SolidColorBrush GetCategoryBrush()
    {
        return Category switch
        {
            PhraseCategory.Initial => InitialCategoryBrush,
            PhraseCategory.Medial => MedialCategoryBrush,
            PhraseCategory.Terminal => TerminalCategoryBrush,
            PhraseCategory.Connective => ConnectiveCategoryBrush,
            PhraseCategory.Special => SpecialCategoryBrush,
            _ => NormalTextBrush
        };
    }

    /// <summary>
    /// Opacity - always fully visible (no dimming for non-applicable items).
    /// </summary>
    public double Opacity => 1.0;

    /// <summary>
    /// Updates the applicability state for a new genre.
    /// </summary>
    public void UpdateForGenre(ChantLevelKind? genre)
    {
        IsApplicableToCurrentGenre = genre.HasValue && PhraseTypeRegistry.IsApplicable(Kind, genre.Value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// Collection of all phrase type palette items for binding.
/// </summary>
public sealed class PhraseTypePaletteViewModel : INotifyPropertyChanged
{
    private ChantLevelKind? _currentGenre;

    public PhraseTypePaletteViewModel()
    {
        // Create view models for all phrase types (ordered by genre as defined in enum)
        Items = PhraseTypeRegistry.AllTypes
            .Select(kind => new PhraseTypePaletteItemViewModel(kind))
            .ToList();
    }

    /// <summary>
    /// All phrase type palette items.
    /// </summary>
    public List<PhraseTypePaletteItemViewModel> Items { get; }

    /// <summary>
    /// The currently selected genre (affects highlighting).
    /// </summary>
    public ChantLevelKind? CurrentGenre
    {
        get => _currentGenre;
        set
        {
            if (_currentGenre != value)
            {
                _currentGenre = value;
                UpdateAllApplicability();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// Notifies the palette that a specific item is being hovered.
    /// If the hovered item is applicable to the current genre, highlights all items
    /// of the same category. Otherwise, only that item is highlighted.
    /// </summary>
    public void NotifyButtonHovered(PhraseTypePaletteItemViewModel hoveredItem)
    {
        hoveredItem.IsButtonHovered = true;

        if (hoveredItem.IsApplicableToCurrentGenre)
        {
            // Highlight all items of the same category
            foreach (var item in Items)
            {
                if (item.Category == hoveredItem.Category)
                {
                    item.IsCategoryHighlighted = true;
                }
            }
        }
    }

    /// <summary>
    /// Clears the hover state from a specific item and any category highlighting it caused.
    /// </summary>
    public void ClearButtonHover(PhraseTypePaletteItemViewModel hoveredItem)
    {
        hoveredItem.IsButtonHovered = false;

        // Clear category highlighting for this item's category
        foreach (var item in Items)
        {
            if (item.Category == hoveredItem.Category)
            {
                item.IsCategoryHighlighted = false;
            }
        }
    }

    private void UpdateAllApplicability()
    {
        foreach (var item in Items)
        {
            item.UpdateForGenre(_currentGenre);
        }
    }

    /// <summary>
    /// Gets only the palette items applicable to the specified genre.
    /// Returns all items if no genre is specified.
    /// </summary>
    public IReadOnlyList<PhraseTypePaletteItemViewModel> GetItemsForGenre(ChantLevelKind? genre)
    {
        if (!genre.HasValue)
            return Items;

        var applicableTypes = PhraseTypeRegistry.GetTypesForGenre(genre.Value);
        return Items.Where(item => applicableTypes.Contains(item.Kind)).ToList();
    }

    /// <summary>
    /// Gets palette items grouped by genre.
    /// Returns groups of (GenreName, Items) for display in a grouped palette.
    /// Only includes genres that have at least one phrase type defined.
    /// </summary>
    public IReadOnlyList<PhraseTypePaletteGroup> GetGroupedByGenre()
    {
        var groups = new List<PhraseTypePaletteGroup>();

        foreach (ChantLevelKind genre in Enum.GetValues<ChantLevelKind>())
        {
            var applicableTypes = PhraseTypeRegistry.GetTypesForGenre(genre);
            if (applicableTypes.Length == 0)
                continue;

            var genreItems = Items
                .Where(item => applicableTypes.Contains(item.Kind))
                .ToList();

            if (genreItems.Count > 0)
            {
                groups.Add(new PhraseTypePaletteGroup(genre.DisplayName(), genreItems, genre));
            }
        }

        return groups;
    }

    /// <summary>
    /// Gets palette items grouped by category (Initial, Medial, Terminal, etc.)
    /// for the specified genre. If no genre is specified, groups all items by category.
    /// </summary>
    public IReadOnlyList<PhraseTypePaletteGroup> GetGroupedByCategoryForGenre(ChantLevelKind? genre)
    {
        var itemsForGenre = GetItemsForGenre(genre);

        var categoryGroups = itemsForGenre
            .GroupBy(item => item.Category)
            .OrderBy(g => GetCategoryOrder(g.Key))
            .Select(g => new PhraseTypePaletteGroup(
                GetCategoryDisplayName(g.Key),
                g.ToList(),
                null))
            .ToList();

        return categoryGroups;
    }

    private static int GetCategoryOrder(PhraseCategory category) => category switch
    {
        PhraseCategory.Initial => 0,
        PhraseCategory.Medial => 1,
        PhraseCategory.Terminal => 2,
        PhraseCategory.Connective => 3,
        PhraseCategory.Special => 4,
        _ => 99
    };

    private static string GetCategoryDisplayName(PhraseCategory category) => category switch
    {
        PhraseCategory.Initial => "Initial (Protasis)",
        PhraseCategory.Medial => "Medial (Mediatio)",
        PhraseCategory.Terminal => "Terminal (Apodosis)",
        PhraseCategory.Connective => "Connective",
        PhraseCategory.Special => "Special",
        _ => category.ToString()
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// Represents a group of phrase type palette items for grouped display.
/// </summary>
public sealed class PhraseTypePaletteGroup
{
    public PhraseTypePaletteGroup(string groupName, IReadOnlyList<PhraseTypePaletteItemViewModel> items, ChantLevelKind? genre)
    {
        GroupName = groupName;
        Items = items;
        Genre = genre;
    }

    /// <summary>
    /// Display name of the group (e.g., "Antiphon", "Hymn", or "Initial (Protasis)").
    /// </summary>
    public string GroupName { get; }

    /// <summary>
    /// The phrase type palette items in this group.
    /// </summary>
    public IReadOnlyList<PhraseTypePaletteItemViewModel> Items { get; }

    /// <summary>
    /// The genre this group represents (null for category-based groups).
    /// </summary>
    public ChantLevelKind? Genre { get; }
}
