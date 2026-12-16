using System.Collections.Immutable;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// Represents a single item in the navigation breadcrumb trail.
/// </summary>
/// <param name="Level">The editing level this breadcrumb represents.</param>
/// <param name="DisplayName">The display name shown in the breadcrumb.</param>
/// <param name="ItemId">Optional identifier for the specific item (e.g., chant ID, phrase index).</param>
public readonly record struct BreadcrumbItem(
    EditingLevel Level,
    string DisplayName,
    string? ItemId = null)
{
    public override string ToString() => DisplayName;
}

/// <summary>
/// Manages navigation state for the Russian Doll editing pattern.
/// Tracks current editing level and maintains breadcrumb trail for drill-up navigation.
/// </summary>
/// <remarks>
/// Usage:
/// - Double-click on an item calls DrillDown() to navigate deeper
/// - Clicking a breadcrumb calls NavigateTo() to return to that level
/// - Context provides current palette items and available actions
/// </remarks>
public class EditingContext : INotifyPropertyChanged
{
    private EditingLevel _currentLevel = EditingLevel.ChantSuite;
    private ImmutableList<BreadcrumbItem> _breadcrumbs = [];
    private string? _currentChantId;
    private int? _currentPhraseIndex;
    private int? _currentComponentIndex;

    /// <summary>
    /// Creates a new editing context starting at the CompositionRoot level.
    /// </summary>
    public EditingContext()
    {
        _breadcrumbs = [new BreadcrumbItem(EditingLevel.CompositionRoot, "ChantSuite")];
        _currentLevel = EditingLevel.CompositionRoot;
    }

    /// <summary>
    /// The current editing level.
    /// </summary>
    public EditingLevel CurrentLevel
    {
        get => _currentLevel;
        private set
        {
            if (_currentLevel != value)
            {
                _currentLevel = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanDrillDown));
                OnPropertyChanged(nameof(CanDrillUp));
                OnPropertyChanged(nameof(CurrentLevelDisplayName));
            }
        }
    }

    /// <summary>
    /// The breadcrumb trail for navigation.
    /// </summary>
    public ImmutableList<BreadcrumbItem> Breadcrumbs
    {
        get => _breadcrumbs;
        private set
        {
            if (!ReferenceEquals(_breadcrumbs, value))
            {
                _breadcrumbs = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(BreadcrumbPath));
            }
        }
    }

    /// <summary>
    /// The ID of the currently edited chant (when at ChantUnit level or below).
    /// </summary>
    public string? CurrentChantId
    {
        get => _currentChantId;
        private set { _currentChantId = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// The index of the currently edited phrase (when at Phrase level or below).
    /// </summary>
    public int? CurrentPhraseIndex
    {
        get => _currentPhraseIndex;
        private set { _currentPhraseIndex = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// The index of the currently edited component (when at Component level).
    /// </summary>
    public int? CurrentComponentIndex
    {
        get => _currentComponentIndex;
        private set { _currentComponentIndex = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// Returns true if drill-down navigation is available.
    /// </summary>
    public bool CanDrillDown => CurrentLevel.CanDrillDown();

    /// <summary>
    /// Returns true if drill-up navigation is available.
    /// </summary>
    public bool CanDrillUp => CurrentLevel.CanDrillUp();

    /// <summary>
    /// Display name for the current editing level.
    /// </summary>
    public string CurrentLevelDisplayName => CurrentLevel.DisplayName();

    /// <summary>
    /// The breadcrumb path as a formatted string (e.g., "Composition > Antiphon > Opening Phrase").
    /// </summary>
    public string BreadcrumbPath => string.Join(" > ", Breadcrumbs.Select(b => b.DisplayName));

    // ═══════════════════════════════════════════════════════════════════════════
    // Navigation Methods
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Updates the display name of the breadcrumb at the specified level.
    /// Used to refresh the breadcrumb text when a title changes (e.g., after properties dialog).
    /// </summary>
    public void UpdateBreadcrumbDisplayName(EditingLevel level, string newDisplayName)
    {
        int index = Breadcrumbs.FindIndex(b => b.Level == level);
        if (index < 0) return;

        var old = Breadcrumbs[index];
        Breadcrumbs = Breadcrumbs.SetItem(index, new BreadcrumbItem(old.Level, newDisplayName, old.ItemId));
    }

    /// <summary>
    /// Drills down into a cycle (from CompositionRoot to ChantCycle level).
    /// </summary>
    /// <param name="suiteName">Display name for the breadcrumb.</param>
    public void DrillDownToSuite(string suiteName = "Chant Suite")
    {
        if (CurrentLevel != EditingLevel.CompositionRoot)
            throw new InvalidOperationException($"Cannot drill down to cycle from {CurrentLevel} level");

        Breadcrumbs = Breadcrumbs.Add(new BreadcrumbItem(EditingLevel.ChantSuite, suiteName));
        CurrentLevel = EditingLevel.ChantSuite;

        OnNavigated(new NavigationEventArgs(EditingLevel.CompositionRoot, EditingLevel.ChantSuite));
    }

    /// <summary>
    /// Drills down into a chant unit (from ChantCycle to ChantUnit level).
    /// </summary>
    /// <param name="chantId">The ID of the chant to edit.</param>
    /// <param name="chantName">Display name for the breadcrumb.</param>
    public void DrillDownToChant(string chantId, string chantName)
    {
        if (CurrentLevel != EditingLevel.ChantSuite)
            throw new InvalidOperationException($"Cannot drill down to chant from {CurrentLevel} level");

        CurrentChantId = chantId;
        Breadcrumbs = Breadcrumbs.Add(new BreadcrumbItem(EditingLevel.ChantUnit, chantName, chantId));
        CurrentLevel = EditingLevel.ChantUnit;

        OnNavigated(new NavigationEventArgs(EditingLevel.ChantSuite, EditingLevel.ChantUnit));
    }

    /// <summary>
    /// Drills down into a phrase (from ChantUnit to Phrase level).
    /// </summary>
    /// <param name="phraseIndex">The index of the phrase to edit.</param>
    /// <param name="phraseName">Display name for the breadcrumb.</param>
    public void DrillDownToPhrase(int phraseIndex, string phraseName)
    {
        if (CurrentLevel != EditingLevel.ChantUnit)
            throw new InvalidOperationException($"Cannot drill down to phrase from {CurrentLevel} level");

        CurrentPhraseIndex = phraseIndex;
        Breadcrumbs = Breadcrumbs.Add(new BreadcrumbItem(EditingLevel.Phrase, phraseName, phraseIndex.ToString()));
        CurrentLevel = EditingLevel.Phrase;

        OnNavigated(new NavigationEventArgs(EditingLevel.ChantUnit, EditingLevel.Phrase));
    }

    /// <summary>
    /// Drills down into a component (from Phrase to Component level).
    /// </summary>
    /// <param name="componentIndex">The index of the component to edit.</param>
    /// <param name="componentName">Display name for the breadcrumb.</param>
    public void DrillDownToComponent(int componentIndex, string componentName)
    {
        if (CurrentLevel != EditingLevel.Phrase)
            throw new InvalidOperationException($"Cannot drill down to component from {CurrentLevel} level");

        CurrentComponentIndex = componentIndex;
        Breadcrumbs = Breadcrumbs.Add(new BreadcrumbItem(EditingLevel.Component, componentName, componentIndex.ToString()));
        CurrentLevel = EditingLevel.Component;

        OnNavigated(new NavigationEventArgs(EditingLevel.Phrase, EditingLevel.Component));
    }

    /// <summary>
    /// Navigates to a specific breadcrumb level (drill-up).
    /// </summary>
    /// <param name="targetLevel">The level to navigate to.</param>
    public void NavigateTo(EditingLevel targetLevel)
    {
        if (targetLevel == CurrentLevel)
            return;

        // Use OntologyLevel to determine hierarchy: Root=0..Leaves=N
        // NavigateTo only allows going UP (to shallower/parent levels, i.e., smaller ontology number)
        if (targetLevel.OntologyLevel() > CurrentLevel.OntologyLevel())
            throw new InvalidOperationException($"Cannot navigate forward (drill down) from {CurrentLevel} to {targetLevel}");

        var previousLevel = CurrentLevel;

        // Find the index of the target level in breadcrumbs
        int targetIndex = Breadcrumbs.FindIndex(b => b.Level == targetLevel);
        if (targetIndex < 0)
        {
            // Target level not found in breadcrumbs - this shouldn't happen in normal use
            // Fall back to reset behavior
            Reset();
            return;
        }

        // Remove breadcrumbs below the target level
        int removeCount = Breadcrumbs.Count - targetIndex - 1;
        if (removeCount > 0)
        {
            Breadcrumbs = Breadcrumbs.RemoveRange(targetIndex + 1, removeCount);
        }

        // Clear context below the target level
        switch (targetLevel)
        {
            case EditingLevel.ChantSuite:
                CurrentChantId = null;
                CurrentPhraseIndex = null;
                CurrentComponentIndex = null;
                break;
            case EditingLevel.ChantUnit:
                CurrentPhraseIndex = null;
                CurrentComponentIndex = null;
                break;
            case EditingLevel.Phrase:
                CurrentComponentIndex = null;
                break;
        }

        CurrentLevel = targetLevel;
        OnNavigated(new NavigationEventArgs(previousLevel, targetLevel));
    }

    /// <summary>
    /// Navigates up one level (same as clicking the parent breadcrumb).
    /// </summary>
    public void DrillUp()
    {
        var parentLevel = CurrentLevel.DrillUpLevel();
        if (parentLevel.HasValue)
            NavigateTo(parentLevel.Value);
    }

    /// <summary>
    /// Resets the context to the CompositionRoot level.
    /// </summary>
    public void Reset()
    {
        var previousLevel = CurrentLevel;
        CurrentChantId = null;
        CurrentPhraseIndex = null;
        CurrentComponentIndex = null;
        Breadcrumbs = [new BreadcrumbItem(EditingLevel.CompositionRoot, "ChantSuite")];
        CurrentLevel = EditingLevel.CompositionRoot;

        if (previousLevel != EditingLevel.CompositionRoot)
            OnNavigated(new NavigationEventArgs(previousLevel, EditingLevel.CompositionRoot));
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Events
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Raised when navigation occurs between levels.
    /// </summary>
    public event EventHandler<NavigationEventArgs>? Navigated;

    /// <summary>
    /// Raised when a property changes.
    /// </summary>
    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnNavigated(NavigationEventArgs e) => Navigated?.Invoke(this, e);

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

/// <summary>
/// Event arguments for navigation between editing levels.
/// </summary>
public class NavigationEventArgs : EventArgs
{
    /// <summary>
    /// The level navigated from.
    /// </summary>
    public EditingLevel FromLevel { get; }

    /// <summary>
    /// The level navigated to.
    /// </summary>
    public EditingLevel ToLevel { get; }

    /// <summary>
    /// Returns true if this is a drill-down navigation (going deeper into the hierarchy).
    /// Uses OntologyLevel where Root=0 and values increase toward leaves.
    /// Drill-down means going from lower OntologyLevel to higher OntologyLevel.
    /// </summary>
    public bool IsDrillDown => ToLevel.OntologyLevel() > FromLevel.OntologyLevel();

    /// <summary>
    /// Returns true if this is a drill-up navigation (going shallower in the hierarchy).
    /// Uses OntologyLevel where Root=0 and values increase toward leaves.
    /// Drill-up means going from higher OntologyLevel to lower OntologyLevel.
    /// </summary>
    public bool IsDrillUp => ToLevel.OntologyLevel() < FromLevel.OntologyLevel();

    public NavigationEventArgs(EditingLevel fromLevel, EditingLevel toLevel)
    {
        FromLevel = fromLevel;
        ToLevel = toLevel;
    }
}
