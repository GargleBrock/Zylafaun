using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Zylafaun.Services.Generators.GregorianChant.Navigation;

/// <summary>
/// ViewModel for breadcrumb navigation in the Russian Doll UI pattern.
/// Binds to the breadcrumb UI control and coordinates with EditingContext.
/// </summary>
public class BreadcrumbNavigationViewModel : INotifyPropertyChanged
{
    private readonly EditingContext _context;
    private ObservableCollection<BreadcrumbItemViewModel> _items = [];

    /// <summary>
    /// Creates a new breadcrumb navigation ViewModel.
    /// </summary>
    /// <param name="context">The editing context to bind to.</param>
    public BreadcrumbNavigationViewModel(EditingContext context)
    {
        _context = context;
        _context.PropertyChanged += OnContextPropertyChanged;
        _context.Navigated += OnContextNavigated;

        NavigateCommand = new RelayCommand<BreadcrumbItemViewModel>(ExecuteNavigate, CanExecuteNavigate);
        DrillUpCommand = new RelayCommand(ExecuteDrillUp, () => _context.CanDrillUp);

        RefreshItems();
    }

    /// <summary>
    /// The breadcrumb items for display.
    /// </summary>
    public ObservableCollection<BreadcrumbItemViewModel> Items
    {
        get => _items;
        private set
        {
            _items = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Command to navigate to a specific breadcrumb.
    /// </summary>
    public ICommand NavigateCommand { get; }

    /// <summary>
    /// Command to drill up one level.
    /// </summary>
    public ICommand DrillUpCommand { get; }

    /// <summary>
    /// The current editing level display name.
    /// </summary>
    public string CurrentLevelName => _context.CurrentLevelDisplayName;

    /// <summary>
    /// The full breadcrumb path as a string.
    /// </summary>
    public string BreadcrumbPath => _context.BreadcrumbPath;

    private void RefreshItems()
    {
        Items.Clear();
        foreach (var crumb in _context.Breadcrumbs)
        {
            var isLast = crumb.Level == _context.CurrentLevel;
            Items.Add(new BreadcrumbItemViewModel(crumb, isLast, this));
        }
    }

    private void ExecuteNavigate(BreadcrumbItemViewModel? item)
    {
        if (item != null && !item.IsCurrentLevel)
        {
            _context.NavigateTo(item.Item.Level);
        }
    }

    private bool CanExecuteNavigate(BreadcrumbItemViewModel? item)
        => item != null && !item.IsCurrentLevel;

    private void ExecuteDrillUp()
    {
        _context.DrillUp();
    }

    private void OnContextPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(EditingContext.Breadcrumbs) or nameof(EditingContext.CurrentLevel))
        {
            RefreshItems();
            OnPropertyChanged(nameof(CurrentLevelName));
            OnPropertyChanged(nameof(BreadcrumbPath));
        }
    }

    private void OnContextNavigated(object? sender, NavigationEventArgs e)
    {
        // Refresh command can-execute states
        CommandManager.InvalidateRequerySuggested();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

/// <summary>
/// ViewModel for a single breadcrumb item.
/// </summary>
public class BreadcrumbItemViewModel : INotifyPropertyChanged
{
    private readonly BreadcrumbNavigationViewModel _parent;

    public BreadcrumbItemViewModel(BreadcrumbItem item, bool isCurrentLevel, BreadcrumbNavigationViewModel parent)
    {
        Item = item;
        IsCurrentLevel = isCurrentLevel;
        _parent = parent;
    }

    /// <summary>
    /// The underlying breadcrumb item.
    /// </summary>
    public BreadcrumbItem Item { get; }

    /// <summary>
    /// Display name for the breadcrumb.
    /// </summary>
    public string DisplayName => Item.DisplayName;

    /// <summary>
    /// Returns true if this is the current (last) breadcrumb.
    /// </summary>
    public bool IsCurrentLevel { get; }

    /// <summary>
    /// Returns true if this breadcrumb is navigable (not the current level).
    /// </summary>
    public bool IsNavigable => !IsCurrentLevel;

    /// <summary>
    /// The editing level this breadcrumb represents.
    /// </summary>
    public EditingLevel Level => Item.Level;

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>
/// Simple relay command implementation for MVVM.
/// </summary>
internal class RelayCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => _execute();

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }
}

/// <summary>
/// Generic relay command implementation for MVVM.
/// </summary>
internal class RelayCommand<T> : ICommand
{
    private readonly Action<T?> _execute;
    private readonly Func<T?, bool>? _canExecute;

    public RelayCommand(Action<T?> execute, Func<T?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke((T?)parameter) ?? true;
    public void Execute(object? parameter) => _execute((T?)parameter);

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }
}
