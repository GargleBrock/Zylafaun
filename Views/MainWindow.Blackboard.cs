using System.Windows;
using AvalonDock.Layout;
using Zylafaun.Diagnostics;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views
{
    /// <summary>
    /// The Blackboard (D482, 2026-11-10): no longer a tab of the right-hand tabbed window;
    /// View ▸ Blackboard opens it in a window of our own (<see cref="BlackboardWindow"/>), and,
    /// like the Notation (D415 second to fifth amendments), that window switches to a docking
    /// window and back (D482 first amendment): its dock button hands the Blackboard to the
    /// docking system as a floating docking window, dockable anywhere; the return button beside
    /// that window's X, or a Ctrl+press on its title bar or tab, turns it back into our window.
    /// The change happens in one step, under a still picture, the Blackboard on the same spot.
    /// The one Blackboard view is MOVED between the two, never rebuilt, so what it holds stays.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>
        /// The Blackboard view (D482): ONE for the whole run, built with this window and wired
        /// to the board at once, so the goal-stack audit trail it gathers is all there however
        /// late it is first shown. Shown in <see cref="_blackboardWindow"/> or in the docking
        /// Blackboard (<see cref="FindBlackboardDocking"/>), never in both.
        /// </summary>
        private readonly BlackboardInspector blackboardInspector = new();

        /// <summary>The Blackboard's window of our own while it stands open, else null.</summary>
        private BlackboardWindow? _blackboardWindow;

        /// <summary>Where the Blackboard's window stood, and its size, when it last closed in
        /// this run; View ▸ Blackboard opens it there again. Null until it has closed once.</summary>
        private Rect? _blackboardWindowBounds;

        /// <summary>The docking Blackboard's ContentId. Left out of every saved layout before
        /// the docking library reads it (<see cref="OnDemandDocumentContentIds"/>), so it is
        /// never restored at a launch.</summary>
        internal const string BlackboardDockingContentId = "blackboardView";

        /// <summary>True while the Blackboard is being moved between its window and the docking
        /// system: a second press is ignored, and a floating docking window created in that
        /// time gets no Windows opening animation.</summary>
        private bool _blackboardSwapping;

        /// <summary>The space the docking Blackboard's window and the Blackboard window put
        /// around the view, measured on the last change between them in this run, so the next
        /// change places the new window with the view on the same spot at once (as for the
        /// Notation, D415 fifth amendment). Null until measured.</summary>
        private static Thickness? _dockingBlackboardChrome, _houseBlackboardChrome;

        /// <summary>View ▸ Blackboard (D482).</summary>
        private void ViewBlackboard_Click(object sender, RoutedEventArgs e) => OpenBlackboard();

        /// <summary>
        /// View ▸ Blackboard: brings the Blackboard forward wherever it stands — its window, or
        /// the docking Blackboard, docked or floating — and when it stands nowhere, opens it in
        /// its window (D482 first amendment).
        /// </summary>
        internal void OpenBlackboard()
        {
            try
            {
                if (_blackboardWindow != null)
                {
                    if (_blackboardWindow.WindowState == WindowState.Minimized)
                        _blackboardWindow.WindowState = WindowState.Normal;
                    _blackboardWindow.Activate();
                    return;
                }

                if (FindBlackboardDocking() is { } docking)
                {
                    docking.IsSelected = true;
                    docking.IsActive = true;
                    FloatingWindowHolding(docking)?.Activate();
                    return;
                }

                var window = new BlackboardWindow(blackboardInspector) { Owner = this };
                PlaceBlackboardWindow(window);
                ShowBlackboardWindow(window);
                TraceLogger.LogInspectorEvent("Blackboard", "Blackboard window opened.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Blackboard", "Failed to open the Blackboard: " + ex);
            }
        }

        /// <summary>
        /// The Blackboard window's place when View ▸ Blackboard opens it, or when the docking
        /// Blackboard comes back from a docked place: where it stood when it last closed in this
        /// run, at that size; the first time, centred over this window at seventy percent of its
        /// width and sixty percent of its height, never smaller than the window's least size.
        /// Over this window on whatever monitor it is on, not on another monitor as the Notation
        /// window is: the other monitor holds the editor.
        /// </summary>
        private void PlaceBlackboardWindow(Window window)
        {
            if (_blackboardWindowBounds is Rect last)
            {
                window.Left = last.Left;
                window.Top = last.Top;
                window.Width = Math.Max(window.MinWidth, last.Width);
                window.Height = Math.Max(window.MinHeight, last.Height);
                return;
            }

            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget == null || ActualWidth <= 0 || ActualHeight <= 0) return;

            // Screen pixels to WPF units: a window's Left and Top are in WPF units.
            var topLeft = source.CompositionTarget.TransformFromDevice
                .Transform(PointToScreen(new Point(0, 0)));
            window.Width = Math.Max(window.MinWidth, ActualWidth * 0.7);
            window.Height = Math.Max(window.MinHeight, ActualHeight * 0.6);
            window.Left = topLeft.X + (ActualWidth - window.Width) / 2;
            window.Top = topLeft.Y + (ActualHeight - window.Height) / 2;
        }

        /// <summary>
        /// Shows a Blackboard window, already placed, as THE Blackboard window: its close
        /// remembers where it stood, its dock button hands it to the docking system.
        /// </summary>
        private void ShowBlackboardWindow(BlackboardWindow window)
        {
            DockingActionTrace.Watch(window);
            window.Closing += (_, _) =>
            {
                if (window.WindowState == WindowState.Normal && window.ActualWidth > 0)
                    _blackboardWindowBounds = new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
            };
            window.Closed += (_, _) =>
            {
                if (ReferenceEquals(_blackboardWindow, window)) _blackboardWindow = null;
            };
            window.MakeDockableRequested += (_, _) => MakeBlackboardWindowDockable(window);
            _blackboardWindow = window;
            window.Show();
        }

        /// <summary>
        /// Makes <paramref name="tool"/> the docking Blackboard and returns its content: the
        /// one Blackboard view in a plain frame (the docking manager keeps whatever it is given
        /// as its own child and never lets go, and the view must be free to go back into a
        /// window — the Notation's way, D415 fourth amendment). Its X closes it, never merely
        /// hides it; closing, the view leaves the frame, kept for the next View ▸ Blackboard.
        /// Used by the dock button and by a layout that docks the Blackboard (D482 fourth
        /// amendment).
        /// </summary>
        private System.Windows.Controls.Border AttachBlackboardDocking(LayoutAnchorable tool)
        {
            var view = blackboardInspector;
            var frame = new System.Windows.Controls.Border { Child = view };
            tool.Title = "Blackboard";
            tool.CanClose = true;
            tool.CanHide = true;
            tool.CanFloat = true;
            tool.Hiding += (_, e) =>
            {
                e.Cancel = true;
                Dispatcher.BeginInvoke(new Action(() => tool.Close()));
            };
            tool.Closed += (_, _) =>
            {
                if (!ReferenceEquals(frame.Child, view)) return;
                frame.Child = null;
                TraceLogger.LogInspectorEvent("Blackboard", "Docking Blackboard closed.");
            };
            return frame;
        }

        /// <summary>True when the Blackboard view stands in no window and no docking frame.</summary>
        private bool BlackboardViewIsFree()
            => System.Windows.Media.VisualTreeHelper.GetParent(blackboardInspector) == null
               && LogicalTreeHelper.GetParent(blackboardInspector) == null;

        /// <summary>Where the Blackboard stands now, for a layout being saved (D482 fourth
        /// amendment): our window and its place, the docking Blackboard, or neither.</summary>
        private BlackboardPlace CurrentBlackboardPlace()
        {
            if (_blackboardWindow is { } window)
            {
                var bounds = window.WindowState == WindowState.Normal
                    ? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight)
                    : window.RestoreBounds;
                return new BlackboardPlace(BlackboardForm.Window,
                    bounds.IsEmpty || bounds.Width <= 0 ? null : bounds);
            }
            return FindBlackboardDocking() != null
                ? new BlackboardPlace(BlackboardForm.Docking)
                : new BlackboardPlace(BlackboardForm.Closed);
        }

        /// <summary>
        /// Takes the Blackboard off the screen before a layout is put on it (D482 fourth
        /// amendment): our window closes (its place remembered), the docking Blackboard lets go
        /// of the view and closes, so the layout's own Blackboard — or our window opened
        /// afterwards — can take the view. Returns whether it stood open.
        /// </summary>
        private bool TakeBlackboardOffForLayout()
        {
            bool wasOpen = false;
            if (_blackboardWindow is { } window)
            {
                wasOpen = true;
                ToolTipDismissal.DismissAll();
                window.ReleaseView();
                WindowSwapCover.DisableTransitions(window);
                window.Close();
            }
            if (FindBlackboardDocking() is { } docking)
            {
                wasOpen = true;
                ToolTipDismissal.DismissAll();
                if (docking.Content is System.Windows.Controls.Border frame) frame.Child = null;
                else docking.Content = null;
                docking.Close();
            }
            return wasOpen;
        }

        /// <summary>
        /// Puts the Blackboard where a layout just put on the screen records it (D482 fourth
        /// amendment): our window at its place; docked, the layout has done it; closed,
        /// nothing. A layout saved before the record existed says nothing: a Blackboard that
        /// stood open before the layout came opens again in our window, where it last stood.
        /// </summary>
        private void PutBlackboardWhereLayoutSays(BlackboardPlace? place, bool wasOpen)
        {
            var form = place?.Form ?? (wasOpen ? BlackboardForm.Window : BlackboardForm.Closed);
            if (form == BlackboardForm.Docking && FindBlackboardDocking() == null)
                form = BlackboardForm.Window;   // the layout lost its docking entry: our window instead
            if (form != BlackboardForm.Window) return;

            if (place?.Bounds is Rect bounds) _blackboardWindowBounds = bounds;
            OpenBlackboard();
        }

        /// <summary>The docking Blackboard while it stands, docked or floating; else null.</summary>
        private LayoutContent? FindBlackboardDocking()
            => _dockingManager?.Layout?.Descendents()
                .OfType<LayoutContent>()
                .FirstOrDefault(c => ReferenceEquals(BlackboardIn(c), blackboardInspector));

        /// <summary>The Blackboard view a docking content holds in its frame; else null.</summary>
        private static BlackboardInspector? BlackboardIn(LayoutContent content)
            => content.Content as BlackboardInspector
               ?? (content.Content as System.Windows.Controls.Border)?.Child as BlackboardInspector;

        /// <summary>
        /// The Blackboard window's dock button: the view, with what it holds, is moved into a
        /// floating docking window standing where the window stood, the view on the same spot,
        /// and the window closes. A docking TOOL window, as the Notation's is, so it docks at
        /// the main window's edges, among the side panels or in the tab row.
        /// </summary>
        private void MakeBlackboardWindowDockable(BlackboardWindow window)
        {
            DockingActionTrace.Log($"Blackboard dock button pressed{(_blackboardSwapping ? " (ignored: a change is under way)" : "")}");
            if (_blackboardSwapping || _notationSwapping || _dockingManager?.Layout == null
                || !ReferenceEquals(_blackboardWindow, window)) return;

            var houseRect = WindowScreenRect(window)
                            ?? new Rect(window.Left, window.Top, window.ActualWidth, window.ActualHeight);
            Rect? viewRect = ScreenRectOf(window.View);
            if (viewRect is Rect seen && window.WindowState == WindowState.Normal)
                _houseBlackboardChrome = ChromeAround(houseRect, seen);
            Rect target = KeepTitleBarOnScreen(
                viewRect is Rect want && _dockingBlackboardChrome is Thickness chrome
                    ? AroundView(want, chrome)
                    : houseRect,
                MonitorWorkArea.For(window), window.MinHeight);

            _blackboardSwapping = true;
            var cover = WindowSwapCover.Show(ToScreenPixels(Rect.Union(houseRect, target), SwapCoverMargin));
            if (cover != null)
                cover.WhenShown(() => DockBlackboardWindow(window, cover, viewRect, target));
            else
                DockBlackboardWindow(window, null, viewRect, target);
        }

        /// <summary>The dock button's change itself, run once the still picture is on the
        /// screen.</summary>
        private void DockBlackboardWindow(BlackboardWindow window, WindowSwapCover? cover, Rect? viewRect, Rect target)
        {
            try
            {
                if (_dockingManager?.Layout == null || !ReferenceEquals(_blackboardWindow, window) || !window.IsVisible)
                {
                    _blackboardSwapping = false;
                    cover?.Remove();
                    return;
                }

                // No tooltip of the view may stay open across the move (see ToolTipDismissal:
                // the crash met in a test copy the first time this ran).
                ToolTipDismissal.DismissAll();
                var view = window.ReleaseView();
                WindowSwapCover.DisableTransitions(window);
                window.Close();

                var tool = new LayoutAnchorable
                {
                    ContentId = BlackboardDockingContentId,
                    FloatingLeft = target.Left,
                    FloatingTop = target.Top,
                    FloatingWidth = target.Width,
                    FloatingHeight = target.Height
                };
                tool.Content = AttachBlackboardDocking(tool);

                // Into the layout inside a floating-window record of its own, never through a
                // pane of the main window, which would have the main window take every pane off
                // the screen and put it back (the Notation's record under D415 fifth amendment).
                var holding = new LayoutAnchorableFloatingWindow
                {
                    RootPanel = new LayoutAnchorablePaneGroup(new LayoutAnchorablePane(tool))
                };
                _dockingManager.Layout.FloatingWindows.Add(holding);
                tool.Float();

                var floatWindow = FloatingWindowHolding(tool);
                var swapCover = cover;
                cover = null;
                if (swapCover != null)
                    swapCover.RemoveWhenDrawn(() =>
                    {
                        _blackboardSwapping = false;
                        if (floatWindow != null && viewRect is Rect wanted)
                            _dockingBlackboardChrome = AlignViewTo(floatWindow, view, wanted) ?? _dockingBlackboardChrome;
                    });
                else
                    _blackboardSwapping = false;

                TraceLogger.LogInspectorEvent("Blackboard", "Blackboard window made a docking window.");
            }
            catch (Exception ex)
            {
                _blackboardSwapping = false;
                cover?.Remove();
                TraceLogger.LogInspectorEvent("Blackboard", "Failed to make the Blackboard window dockable: " + ex);
            }
        }

        /// <summary>
        /// The docking Blackboard turned back into the Blackboard window — by the return button
        /// beside its X (<see cref="BlackboardReturnButton_Click"/>) or by a Ctrl+press on its
        /// title bar or tab. Floating, the window opens with the view on the same spot; docked,
        /// where View ▸ Blackboard opens it. With <paramref name="pointerOnScreen"/> (screen
        /// pixels; the Ctrl+drag) it opens under the pointer, on its title bar, and is dragged
        /// on from there.
        /// </summary>
        private void ReturnBlackboardToHouseWindow(LayoutContent content, Point? pointerOnScreen)
        {
            DockingActionTrace.Log($"return to the Blackboard window {(pointerOnScreen == null ? "by the return button" : "by Ctrl+press")}{(_blackboardSwapping ? " (ignored: a change is under way)" : "")}");
            if (_blackboardSwapping || _notationSwapping || _dockingManager == null
                || BlackboardIn(content) is not BlackboardInspector view) return;

            var floatWindow = FloatingWindowHolding(content);
            Rect? floatPlace = floatWindow == null
                ? null
                : WindowScreenRect(floatWindow)
                  ?? new Rect(floatWindow.Left, floatWindow.Top, floatWindow.ActualWidth, floatWindow.ActualHeight);
            Rect? viewRect = ScreenRectOf(view);
            if (floatPlace is Rect fp && viewRect is Rect seen && floatWindow!.WindowState == WindowState.Normal)
                _dockingBlackboardChrome = ChromeAround(fp, seen);

            // The still picture over the change; not for the Ctrl+drag, whose new window must
            // follow the pointer at once.
            WindowSwapCover? cover = null;
            if (pointerOnScreen == null)
            {
                Rect? area = floatPlace is Rect over
                    ? over
                    : (Content as FrameworkElement) is { } client ? ScreenRectOf(client) : null;
                if (area is Rect a)
                    cover = WindowSwapCover.Show(ToScreenPixels(a, floatPlace != null ? SwapCoverMargin : 0));
            }
            if (cover != null)
            {
                _blackboardSwapping = true;
                cover.WhenShown(() => ReturnBlackboardNow(content, view, floatWindow, floatPlace, viewRect, null, cover));
            }
            else
                ReturnBlackboardNow(content, view, floatWindow, floatPlace, viewRect, pointerOnScreen, null);
        }

        /// <summary>The change itself of <see cref="ReturnBlackboardToHouseWindow"/>.</summary>
        private void ReturnBlackboardNow(LayoutContent content, BlackboardInspector view,
            AvalonDock.Controls.LayoutFloatingWindowControl? floatWindow, Rect? floatPlace, Rect? viewRect,
            Point? pointerOnScreen, WindowSwapCover? cover)
        {
            try
            {
                if (_dockingManager == null || !ReferenceEquals(BlackboardIn(content), view) || content.Root == null)
                {
                    _blackboardSwapping = false;
                    cover?.Remove();
                    return;
                }
                if (floatWindow != null) WindowSwapCover.DisableTransitions(floatWindow);
                ToolTipDismissal.DismissAll();

                // Lift the view out of its frame; a window cannot take a view that still has a
                // parent. Should it hold on, the Blackboard stays where it is.
                var frame = content.Content as System.Windows.Controls.Border;
                if (frame != null) frame.Child = null;
                else content.Content = null;
                if (System.Windows.Media.VisualTreeHelper.GetParent(view) != null || LogicalTreeHelper.GetParent(view) != null)
                {
                    if (frame != null) frame.Child = view;
                    else content.Content = view;
                    _blackboardSwapping = false;
                    cover?.Remove();
                    TraceLogger.LogInspectorEvent("Blackboard",
                        "The docking Blackboard could not be released to the Blackboard window; it stays where it is.");
                    return;
                }

                content.Close();

                var window = new BlackboardWindow(view) { Owner = this, AppearsAtOnce = true };
                if (floatPlace is Rect r)
                {
                    var place = KeepTitleBarOnScreen(
                        viewRect is Rect want && _houseBlackboardChrome is Thickness chrome && pointerOnScreen == null
                            ? AroundView(want, chrome)
                            : r,
                        floatWindow != null ? MonitorWorkArea.For(floatWindow) : MonitorWorkArea.For(this),
                        window.MinHeight);
                    window.Width = Math.Max(window.MinWidth, place.Width);
                    window.Height = Math.Max(window.MinHeight, place.Height);
                    window.Left = place.Left;
                    window.Top = place.Top;
                }
                else
                    PlaceBlackboardWindow(window);

                var source = PresentationSource.FromVisual(this);
                if (pointerOnScreen is Point px && source?.CompositionTarget != null)
                {
                    var p = source.CompositionTarget.TransformFromDevice.Transform(px);
                    double fromLeft = floatPlace is Rect fr ? p.X - fr.Left : 120;
                    fromLeft = Math.Clamp(fromLeft, 60, Math.Max(60, window.Width - 60));
                    window.Left = p.X - fromLeft;
                    window.Top = p.Y - 9;
                }

                WindowSwapCover.DisableTransitions(window);
                ShowBlackboardWindow(window);
                TraceLogger.LogInspectorEvent("Blackboard", "Docking Blackboard made the Blackboard window again.");

                var swapCover = cover;
                cover = null;
                if (swapCover != null)
                    swapCover.RemoveWhenDrawn(() =>
                    {
                        _blackboardSwapping = false;
                        if (floatPlace != null && viewRect is Rect wanted)
                            _houseBlackboardChrome = AlignViewTo(window, view, wanted) ?? _houseBlackboardChrome;
                    });
                else
                    _blackboardSwapping = false;

                if (pointerOnScreen != null
                    && System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
                {
                    System.Windows.Input.Mouse.Capture(null);
                    try { window.DragMove(); }
                    catch (InvalidOperationException) { }
                }
            }
            catch (Exception ex)
            {
                _blackboardSwapping = false;
                cover?.Remove();
                TraceLogger.LogInspectorEvent("Blackboard", "Failed to make the docking Blackboard a window: " + ex);
                StartupLogger.Log("ReturnBlackboardToHouseWindow failed: " + ex);
            }
        }

        /// <summary>The return button in the docking Blackboard's title bar. Deferred, since
        /// the click arrives inside the docking window the move closes.</summary>
        private void BlackboardReturnButton_Click(object sender, RoutedEventArgs e)
        {
            var content = FindBlackboardDocking();
            if (content == null) return;
            Dispatcher.BeginInvoke(new Action(() => ReturnBlackboardToHouseWindow(content, null)));
        }
    }
}
