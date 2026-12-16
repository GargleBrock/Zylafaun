using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using AvalonDock;
using AvalonDock.Controls;
using AvalonDock.Layout;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The right-hand tabbed window of the main window (ruling D474): the docking pane that
    /// stands immediately right of the tab row — in the opening layout the one holding the
    /// Assets, Inspector, Navigator and Blackboard panels. It has no title bar, so its tabs
    /// stand level with the tab row's; a vertical line divides the two and is dragged to
    /// widen or narrow it; and a button at the right end of the tab row collapses it to a
    /// narrow band with a highlighted left edge, and restores it.
    /// <para>
    /// These attached properties carry the state to the docking templates in
    /// <c>Styles/AvalonDockThemeOverride.xaml</c>; <see cref="RightHandWindowCollapse"/>
    /// sets them on the docking library's controls, which the library builds and rebuilds
    /// itself.
    /// </para>
    /// </summary>
    public static class RightHandWindowChrome
    {
        /// <summary>The button at the right end of the tab row runs this command.</summary>
        public static readonly RoutedUICommand ToggleCollapseCommand = new(
            "Collapse or restore the right-hand tabbed window",
            "ToggleRightHandWindowCollapse",
            typeof(RightHandWindowChrome));

        /// <summary>
        /// D557 (his order 2026-11-30: "In the main window, Control-B should restore the right
        /// side panel (where assets are) to its previous open position if it is collapsed, it
        /// should collapse it if it is open"): whether a key press is that key, B with
        /// Control alone.
        /// </summary>
        public static bool IsToggleCollapseKey(Key key, ModifierKeys modifiers)
            => key == Key.B && modifiers == ModifierKeys.Control;

        /// <summary>
        /// True on the right-hand window's pane control: its title bar is not drawn.
        /// </summary>
        public static readonly DependencyProperty IsRightHandWindowProperty =
            DependencyProperty.RegisterAttached("IsRightHandWindow", typeof(bool),
                typeof(RightHandWindowChrome), new FrameworkPropertyMetadata(false));

        public static bool GetIsRightHandWindow(DependencyObject element) =>
            (bool)element.GetValue(IsRightHandWindowProperty);

        public static void SetIsRightHandWindow(DependencyObject element, bool value) =>
            element.SetValue(IsRightHandWindowProperty, value);

        /// <summary>
        /// True while the right-hand window is collapsed, on four elements: its pane control
        /// (shows nothing), the dividing line immediately left of it (drawn as the band, its
        /// left edge highlighted), the document pane carrying the button (its glyph points
        /// left), and the DockingManager (its right edge strip for pinned panels drops its
        /// minimum width, so the band stands against the window's edge).
        /// </summary>
        public static readonly DependencyProperty IsCollapsedProperty =
            DependencyProperty.RegisterAttached("IsCollapsed", typeof(bool),
                typeof(RightHandWindowChrome), new FrameworkPropertyMetadata(false));

        public static bool GetIsCollapsed(DependencyObject element) =>
            (bool)element.GetValue(IsCollapsedProperty);

        public static void SetIsCollapsed(DependencyObject element, bool value) =>
            element.SetValue(IsCollapsedProperty, value);

        /// <summary>
        /// True on the one document pane whose tab row ends against the right-hand window:
        /// it shows the collapse button at the right end of its tab row.
        /// </summary>
        public static readonly DependencyProperty CarriesCollapseButtonProperty =
            DependencyProperty.RegisterAttached("CarriesCollapseButton", typeof(bool),
                typeof(RightHandWindowChrome), new FrameworkPropertyMetadata(false));

        public static bool GetCarriesCollapseButton(DependencyObject element) =>
            (bool)element.GetValue(CarriesCollapseButtonProperty);

        public static void SetCarriesCollapseButton(DependencyObject element, bool value) =>
            element.SetValue(CarriesCollapseButtonProperty, value);

        /// <summary>Raised when the docking library loads one of the controls these
        /// properties mark, so that a newly built control is marked before it is drawn.</summary>
        internal static event EventHandler? DockingControlLoaded;

        static RightHandWindowChrome()
        {
            foreach (var type in new[]
                     {
                         typeof(LayoutAnchorablePaneControl),
                         typeof(LayoutDocumentPaneControl),
                         typeof(LayoutGridResizerControl)
                     })
            {
                EventManager.RegisterClassHandler(type, FrameworkElement.LoadedEvent,
                    new RoutedEventHandler((sender, _) => DockingControlLoaded?.Invoke(sender, EventArgs.Empty)));
            }
        }
    }

    /// <summary>
    /// Finds the main window's right-hand tabbed window, collapses it to a band and restores
    /// it (ruling D474 and its first amendment), and keeps <see cref="RightHandWindowChrome"/>'s
    /// marks on the docking controls true as the layout changes.
    /// <para>
    /// Collapsed, nothing of the window shows but its grab border: the docking library's own
    /// splitter left of it, widened to <see cref="BandWidth"/> and drawn with a highlighted
    /// left edge, while the pane itself is given a width of a tenth of a pixel. The splitter
    /// keeps the library's drag; a drag that leaves the window at least
    /// <see cref="RestoreDragWidth"/> wide restores it at the dragged width, and a shorter
    /// drag puts the band back.
    /// </para>
    /// </summary>
    public sealed class RightHandWindowCollapse
    {
        /// <summary>The band's width in WPF pixels: the whole of what the collapsed window
        /// shows, its grab border.</summary>
        public const double BandWidth = 10.0;

        /// <summary>A drag of the band that leaves the window narrower than this puts the
        /// band back.</summary>
        public const double RestoreDragWidth = 50.0;

        /// <summary>The collapsed pane's own width: the docking library accepts no zero
        /// width, and a tenth of a pixel draws nothing.</summary>
        private const double CollapsedPaneWidth = 0.1;

        /// <summary>The width restored when the open width is not known: the window's
        /// width in the opening layout (MainWindow.xaml).</summary>
        private const double FallbackOpenWidth = 375.0;

        private readonly DockingManager _manager;
        private LayoutRoot? _watchedLayout;
        private LayoutAnchorablePane? _collapsedPane;
        private double _openWidth = FallbackOpenWidth;
        private double _openMinWidth = 25.0;
        private bool _writingWidths;
        private bool _refreshQueued;

        public RightHandWindowCollapse(DockingManager manager)
        {
            _manager = manager ?? throw new ArgumentNullException(nameof(manager));
            _manager.LayoutChanged += (_, __) =>
            {
                WatchLayout();
                QueueRefresh();
            };
            _manager.ActiveContentChanged += (_, __) => RestoreIfPanelBroughtForward();
            RightHandWindowChrome.DockingControlLoaded += (sender, _) =>
            {
                // The event is shared by every docking manager; answer only for controls
                // on this manager's own thread and in its main window.
                if (!_manager.Dispatcher.CheckAccess()) return;
                if (sender is DependencyObject element && IsInMainLayout(element))
                    Refresh();
            };
            // D474 second amendment: a drag of the dividing line that leaves the window
            // narrower than RestoreDragWidth collapses it, remembering the width it had
            // before that drag began. The library's splitter is a Thumb; its drag events
            // bubble here from the main window's docking grid.
            _manager.AddHandler(Thumb.DragStartedEvent,
                new DragStartedEventHandler(Splitter_DragStarted), true);
            _manager.AddHandler(Thumb.DragCompletedEvent,
                new DragCompletedEventHandler(Splitter_DragCompleted), true);
            WatchLayout();
            QueueRefresh();
        }

        /// <summary>True while the right-hand window is drawn as the band.</summary>
        public bool IsCollapsed => _collapsedPane != null;

        /// <summary>The right-hand window's width just before the dividing line beside it
        /// began to be dragged; null when no such drag is under way.</summary>
        private double? _widthBeforeDrag;

        /// <summary>Collapses the right-hand window, or restores it when collapsed.</summary>
        public void Toggle()
        {
            if (IsCollapsed) Restore(null);
            else Collapse();
        }

        /// <summary>
        /// Draws the right-hand window as the band, to be restored at the width it has now.
        /// Does nothing when there is no tool pane immediately right of the tab row.
        /// </summary>
        public void Collapse() => Collapse(null);

        /// <summary>
        /// Draws the right-hand window as the band, to be restored at
        /// <paramref name="openWidth"/>, or at the width it has now when that is null.
        /// </summary>
        private void Collapse(double? openWidth)
        {
            if (IsCollapsed) return;
            var pane = FindRightHandPane(out var tabRowPane);
            if (pane == null) return;

            var control = FindControl<LayoutAnchorablePaneControl>(pane);
            _openWidth = openWidth
                ?? (pane.DockWidth.IsAbsolute
                    ? pane.DockWidth.Value
                    : control is { ActualWidth: > 0 } ? control.ActualWidth : FallbackOpenWidth);
            // A window already narrower than the drag limit is restored at the opening width.
            if (_openWidth < RestoreDragWidth) _openWidth = FallbackOpenWidth;
            _openMinWidth = pane.DockMinWidth;
            _collapsedPane = pane;
            pane.PropertyChanged += CollapsedPane_PropertyChanged;

            // The band shows no panel, so a panel in it that has the keyboard hands it to the
            // tab row's selected tab.
            if (_manager.Layout?.ActiveContent is LayoutAnchorable active
                && ReferenceEquals(active.Parent, pane)
                && tabRowPane?.SelectedContent is LayoutContent shown)
            {
                shown.IsActive = true;
            }

            WriteWidths(pane, CollapsedPaneWidth, 0.0);
            Refresh();
        }

        /// <summary>
        /// Restores the right-hand window at <paramref name="width"/>, or at the width it had
        /// when collapsed.
        /// </summary>
        public void Restore(double? width)
        {
            var pane = _collapsedPane;
            if (pane == null) return;
            pane.PropertyChanged -= CollapsedPane_PropertyChanged;
            _collapsedPane = null;
            WriteWidths(pane, width ?? _openWidth, _openMinWidth);
            SetGrabBorderWidth(pane, _manager.GridSplitterWidth);
            Refresh();
        }

        /// <summary>
        /// Runs <paramref name="save"/> with the right-hand window at its open width, so that a
        /// saved layout always records it open: the collapse is not kept between runs.
        /// </summary>
        public void WithWindowOpenForSaving(Action save)
        {
            var pane = _collapsedPane;
            if (pane == null)
            {
                save();
                return;
            }

            WriteWidths(pane, _openWidth, _openMinWidth);
            try
            {
                save();
            }
            finally
            {
                WriteWidths(pane, CollapsedPaneWidth, 0.0);
            }
        }

        private void WatchLayout()
        {
            var layout = _manager.Layout;
            if (ReferenceEquals(layout, _watchedLayout)) return;
            if (_watchedLayout != null) _watchedLayout.Updated -= Layout_Updated;
            _watchedLayout = layout;
            if (layout != null) layout.Updated += Layout_Updated;
        }

        private void Layout_Updated(object? sender, EventArgs e) => QueueRefresh();

        private void QueueRefresh()
        {
            if (_refreshQueued) return;
            _refreshQueued = true;
            _manager.Dispatcher.BeginInvoke(new Action(() =>
            {
                _refreshQueued = false;
                Refresh();
            }), DispatcherPriority.Loaded);
        }

        /// <summary>A panel of the collapsed window brought forward — from the View menu,
        /// by a choose-an-asset request, by a click on the band — restores the window, so
        /// the panel is seen.</summary>
        private void RestoreIfPanelBroughtForward()
        {
            if (_collapsedPane == null) return;
            if (_manager.Layout?.ActiveContent is LayoutAnchorable active
                && ReferenceEquals(active.Parent, _collapsedPane))
            {
                Restore(null);
            }
        }

        /// <summary>A drag of the dividing line left of the open right-hand window begins:
        /// its width now is the one a collapse by this drag restores.</summary>
        private void Splitter_DragStarted(object sender, DragStartedEventArgs e)
        {
            _widthBeforeDrag = null;
            if (IsCollapsed || e.OriginalSource is not LayoutGridResizerControl splitter) return;
            var pane = FindRightHandPane(out _);
            if (pane == null || FindControl<LayoutAnchorablePaneControl>(pane) is not { } control) return;
            if (!ReferenceEquals(SplitterLeftOf(control), splitter)) return;
            _widthBeforeDrag = control.ActualWidth;
        }

        /// <summary>The drag ends; the library has written the window's new width. Narrower
        /// than <see cref="RestoreDragWidth"/>, the window collapses to the band, to be
        /// restored at the width it had before the drag.</summary>
        private void Splitter_DragCompleted(object sender, DragCompletedEventArgs e)
        {
            if (_widthBeforeDrag is not double before) return;
            _widthBeforeDrag = null;
            _manager.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (IsCollapsed) return;
                var pane = FindRightHandPane(out _);
                if (pane == null) return;
                double width = pane.DockWidth.IsAbsolute
                    ? pane.DockWidth.Value
                    : FindControl<LayoutAnchorablePaneControl>(pane)?.ActualWidth ?? before;
                if (width < RestoreDragWidth) Collapse(before);
            }), DispatcherPriority.Normal);
        }

        private void CollapsedPane_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (_writingWidths || e.PropertyName != nameof(LayoutAnchorablePane.DockWidth)) return;
            if (sender is not LayoutAnchorablePane pane || !ReferenceEquals(pane, _collapsedPane)) return;

            // The band was dragged: the docking splitter writes the new width when the button
            // is released. Answer after it has finished.
            double width = pane.DockWidth.IsAbsolute ? pane.DockWidth.Value : CollapsedPaneWidth;
            if (width <= CollapsedPaneWidth) return; // the main window narrowed; the band stays
            _manager.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!ReferenceEquals(pane, _collapsedPane)) return;
                if (width >= RestoreDragWidth) Restore(width);
                else WriteWidths(pane, CollapsedPaneWidth, 0.0);
            }), DispatcherPriority.Normal);
        }

        /// <summary>
        /// Sets the width of the splitter column left of <paramref name="pane"/>: the band's
        /// width while collapsed, the library's splitter width when open. The library sets
        /// that column from <see cref="DockingManager.GridSplitterWidth"/> whenever it
        /// rebuilds the grid, so <see cref="Refresh"/> sets it again while collapsed.
        /// </summary>
        private void SetGrabBorderWidth(LayoutAnchorablePane pane, double width)
        {
            if (FindControl<LayoutAnchorablePaneControl>(pane) is not { } control) return;
            if (SplitterLeftOf(control) is not { } splitter) return;
            if (System.Windows.Media.VisualTreeHelper.GetParent(splitter) is not Grid grid) return;
            int column = Grid.GetColumn(splitter);
            if (column < grid.ColumnDefinitions.Count
                && grid.ColumnDefinitions[column].Width.Value != width)
            {
                grid.ColumnDefinitions[column].Width = new GridLength(width, GridUnitType.Pixel);
            }
        }

        private void WriteWidths(LayoutAnchorablePane pane, double width, double minWidth)
        {
            _writingWidths = true;
            try
            {
                pane.DockMinWidth = minWidth;
                pane.DockWidth = new GridLength(width, GridUnitType.Pixel);
            }
            finally
            {
                _writingWidths = false;
            }

            // The docking grid reads a pane's minimum width only when it rebuilds its
            // columns, so the column it stands in is given the new minimum here.
            if (FindControl<LayoutAnchorablePaneControl>(pane) is { } control
                && System.Windows.Media.VisualTreeHelper.GetParent(control) is Grid grid)
            {
                int column = Grid.GetColumn(control);
                if (column < grid.ColumnDefinitions.Count)
                    grid.ColumnDefinitions[column].MinWidth = minWidth;
            }
        }

        /// <summary>
        /// Marks the docking controls: the right-hand window's pane (no title bar; the band
        /// while collapsed), the document pane whose tab row ends against it (the button),
        /// and, while collapsed, the dividing line left of the band (highlighted).
        /// </summary>
        private void Refresh()
        {
            var pane = FindRightHandPane(out var tabRowPane);

            if (_collapsedPane != null && !ReferenceEquals(_collapsedPane, pane))
            {
                // The layout changed under the band — a saved layout loaded, or the pane is
                // no longer right of the tab row: the band lets go and the pane keeps its
                // open width wherever it now stands.
                var released = _collapsedPane;
                released.PropertyChanged -= CollapsedPane_PropertyChanged;
                _collapsedPane = null;
                if (ReferenceEquals(released.Root, _manager.Layout))
                    WriteWidths(released, _openWidth, _openMinWidth);
            }

            bool collapsed = _collapsedPane != null;
            SetIfDifferent(_manager, RightHandWindowChrome.IsCollapsedProperty, collapsed);
            LayoutAnchorablePaneControl? bandControl = null;
            var splitters = new List<LayoutGridResizerControl>();

            foreach (var element in MainLayoutControls())
            {
                switch (element)
                {
                    case LayoutAnchorablePaneControl paneControl:
                        bool isRightHand = pane != null && ReferenceEquals(paneControl.Model, pane);
                        SetIfDifferent(paneControl, RightHandWindowChrome.IsRightHandWindowProperty, isRightHand);
                        SetIfDifferent(paneControl, RightHandWindowChrome.IsCollapsedProperty, isRightHand && collapsed);
                        if (isRightHand && collapsed) bandControl = paneControl;
                        break;
                    case LayoutDocumentPaneControl documentPaneControl:
                        bool carries = pane != null && ReferenceEquals(documentPaneControl.Model, tabRowPane);
                        SetIfDifferent(documentPaneControl, RightHandWindowChrome.CarriesCollapseButtonProperty, carries);
                        SetIfDifferent(documentPaneControl, RightHandWindowChrome.IsCollapsedProperty, carries && collapsed);
                        break;
                    case LayoutGridResizerControl splitter:
                        splitters.Add(splitter);
                        break;
                }
            }

            var bandEdge = bandControl == null ? null : SplitterLeftOf(bandControl);
            foreach (var splitter in splitters)
                SetIfDifferent(splitter, RightHandWindowChrome.IsCollapsedProperty, ReferenceEquals(splitter, bandEdge));
            if (_collapsedPane != null && bandEdge != null)
                SetGrabBorderWidth(_collapsedPane, BandWidth);
        }

        private static void SetIfDifferent(DependencyObject element, DependencyProperty property, bool value)
        {
            if ((bool)element.GetValue(property) != value) element.SetValue(property, value);
        }

        /// <summary>The splitter drawn immediately left of <paramref name="control"/> in the
        /// docking grid that holds it.</summary>
        private static LayoutGridResizerControl? SplitterLeftOf(FrameworkElement control)
        {
            if (System.Windows.Media.VisualTreeHelper.GetParent(control) is not Grid grid) return null;
            int column = Grid.GetColumn(control);
            return grid.Children.OfType<LayoutGridResizerControl>()
                .Where(s =>
                {
                    int c = Grid.GetColumn(s);
                    return c < column && c < grid.ColumnDefinitions.Count
                           && grid.ColumnDefinitions[c].Width.Value > 0;
                })
                .OrderByDescending(Grid.GetColumn)
                .FirstOrDefault();
        }

        /// <summary>
        /// The tool pane immediately right of the tab row, and the document pane whose tab
        /// row ends against it; null when anything other than a single tool pane stands
        /// there, or nothing does.
        /// </summary>
        private LayoutAnchorablePane? FindRightHandPane(out LayoutDocumentPane? tabRowPane)
        {
            tabRowPane = null;
            var rootPanel = _manager.Layout?.RootPanel;
            if (rootPanel == null) return null;

            // The tab rows: the outermost document group in the main window, or its single
            // document pane.
            ILayoutElement? tabRows = rootPanel.Descendents().OfType<LayoutDocumentPane>()
                .FirstOrDefault(p => p.IsVisible);
            if (tabRows == null) return null;
            while (tabRows.Parent is LayoutDocumentPaneGroup group) tabRows = group;

            ILayoutElement child = tabRows;
            while (child.Parent is ILayoutContainer parent and not LayoutRoot)
            {
                if (parent is ILayoutOrientableGroup { Orientation: Orientation.Horizontal })
                {
                    var siblings = parent.Children.ToList();
                    var right = siblings.Skip(siblings.IndexOf(child) + 1)
                        .OfType<ILayoutPanelElement>()
                        .FirstOrDefault(e => e.IsVisible);
                    if (right != null)
                    {
                        if (right is not LayoutAnchorablePane pane) return null;
                        tabRowPane = RightmostTopDocumentPane(child);
                        return tabRowPane == null ? null : pane;
                    }
                }
                child = parent;
            }
            return null;
        }

        /// <summary>The document pane at the top right of <paramref name="element"/>: the
        /// one whose tab row ends at that element's right edge.</summary>
        private static LayoutDocumentPane? RightmostTopDocumentPane(ILayoutElement element)
        {
            switch (element)
            {
                case LayoutDocumentPane pane:
                    return pane;
                case ILayoutOrientableGroup group when element is ILayoutContainer container:
                    var visible = container.Children.OfType<ILayoutPanelElement>()
                        .Where(c => c.IsVisible).ToList();
                    if (visible.Count == 0) return null;
                    return RightmostTopDocumentPane(
                        group.Orientation == Orientation.Horizontal ? visible[^1] : visible[0]);
                default:
                    return null;
            }
        }

        /// <summary>The docking controls of the main window — panes, groups and splitters —
        /// without entering the views the panes show.</summary>
        private IEnumerable<DependencyObject> MainLayoutControls()
        {
            var rootPanel = _manager.LayoutRootPanel;
            if (rootPanel == null) yield break;
            var pending = new Stack<DependencyObject>();
            pending.Push(rootPanel);
            while (pending.Count > 0)
            {
                var element = pending.Pop();
                yield return element;
                if (element is Grid grid && element is ILayoutControl)
                {
                    foreach (UIElement child in grid.Children)
                        pending.Push(child);
                }
            }
        }

        private T? FindControl<T>(ILayoutElement model) where T : class, ILayoutControl =>
            MainLayoutControls().OfType<T>().FirstOrDefault(c => ReferenceEquals(c.Model, model));

        private bool IsInMainLayout(DependencyObject element)
        {
            var rootPanel = _manager.LayoutRootPanel;
            for (var current = element; current != null; current = System.Windows.Media.VisualTreeHelper.GetParent(current))
            {
                if (ReferenceEquals(current, rootPanel)) return true;
            }
            return false;
        }
    }
}
