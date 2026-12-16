using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs;

public partial class TransportDialogLite : DialogLiteWindow
{
    /// <summary>
    /// The PianoRollView that owns this transport. Handlers forward to it.
    /// </summary>
    public PianoRollView? OwnerView { get; set; }

    /// <summary>Single-instance: it carries a corner minus button and parks in the lane.</summary>
    protected override bool IsSingleInstance => true;

    public TransportDialogLite()
    {
        InitializeComponent();
        // D511 third amendment: a transport made again in the same run shows the pin as it stands.
        ShowPin();
        // His ruling 2026-08-08: the transport may not be pushed off the screen, not
        // even partly. It went missing once because he had dragged it nearly off the
        // edge without noticing, and a window that can be moved a little at a time to
        // somewhere invisible is a window that can be lost.
        ConfineToScreen = true;
        SourceInitialized += (_, _) => RestorePosition();
        LocationChanged += (_, _) => KeepPlaceIfHisDrag();
        // D511: each time it comes on screen (the roll shown again, or brought back from the
        // lane) it is placed again from the main window as it then stands, once the main
        // window has finished laying itself out.
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true) PlaceSoon();
        };
        // His drags are kept as they happen (LocationChanged); closing is not a move.
        Closed += (_, _) => MinimizedDialogManager.Forget(this);
    }

    /// <summary>Minimize: hide the transport and add a rotated label to the piano roll's lane.</summary>
    protected override void OnMinusClicked()
    {
        base.OnMinusClicked();
    }

    private void RewindToStart_Click(object sender, RoutedEventArgs e)
        => OwnerView?.Transport_RewindToStart();

    private void RewindPrevious_Click(object sender, RoutedEventArgs e)
        => OwnerView?.Transport_RewindPrevious();

    private void AdvanceNext_Click(object sender, RoutedEventArgs e)
        => OwnerView?.Transport_AdvanceNext();

    // Relabel the ⏩ button on hover so it reflects the current chant-aware mode
    // ("Advance to next rest" for a-metric Gregorian material, otherwise the
    // standard "+8 bars / next marker"). Queried fresh each open so focus or
    // channel-layering changes are picked up without any push from the owner.
    private void AdvanceNextButton_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        if (sender is FrameworkElement element && OwnerView != null)
            element.ToolTip = OwnerView.GetAdvanceNextTooltip();
    }

    // Mirror of the ⏩ relabel for the ⏪ button: "Rewind to previous rest" for
    // a Gregorian, otherwise the standard "-8 bars / previous marker".
    private void RewindPreviousButton_ToolTipOpening(object sender, ToolTipEventArgs e)
    {
        if (sender is FrameworkElement element && OwnerView != null)
            element.ToolTip = OwnerView.GetRewindPreviousTooltip();
    }

    private void AdvanceToEnd_Click(object sender, RoutedEventArgs e)
        => OwnerView?.Transport_AdvanceToEnd();

    private void ToggleRunStop_Checked(object sender, RoutedEventArgs e)
        => OwnerView?.Transport_ToggleRunStopChecked();

    private void ToggleRunStop_Unchecked(object sender, RoutedEventArgs e)
        => OwnerView?.Transport_ToggleRunStopUnchecked();

    /// <summary>Exposed so PianoRollView can update the play/stop toggle state.</summary>
    public ToggleButton ToggleButton => ToggleRunStopButton;

    /// <summary>The running-time read-out at the left end: minutes:seconds|frames since playback started.</summary>
    public void SetRunningTime(string text) => PlaybackTimeText.Text = text;

    /// <summary>The measure-and-beat read-out at the right end (D500 first amendment).</summary>
    public void SetMeasureBeat(string text) => MeasureBeatText.Text = text;

    /// <summary>The measure-and-beat read-out's text as it stands (for tests).</summary>
    internal string MeasureBeatShown => MeasureBeatText.Text;

    private bool _controlsEnabled = true;

    /// <summary>
    /// D500 (his order 2026-11-13): the controls are dead while the roll holds nothing to play —
    /// every button greyed — but the window can still be dragged by its title bar. The two
    /// read-outs are not controls and stay as they are, so their help cards still show (D500
    /// first amendment).
    /// </summary>
    public void SetControlsEnabled(bool enabled)
    {
        if (_controlsEnabled == enabled) return;
        _controlsEnabled = enabled;
        foreach (var child in ControlsPanel.Children)
            if (child is ButtonBase button) button.IsEnabled = enabled;
        if (!enabled) ToggleRunStopButton.IsChecked = false;
    }

    /// <summary>
    /// D500, third amendment: the place the transport takes when no place of his is kept — its
    /// top even with the very top of the main window, 50 units right of the last top-level menu item.
    /// Never taken as a place of his. False when the main window or its menu cannot be read yet
    /// (D511: it is then tried again the next time the transport is placed).
    /// </summary>
    public bool PlaceAtDefault()
    {
        try
        {
            if (Owner?.FindName("mainMenuBar") is not Menu menu || menu.Items.Count == 0) return false;
            if (!menu.IsLoaded || menu.ActualWidth <= 0) return false;
            if (PresentationSource.FromVisual(menu) is not { CompositionTarget: { } target }) return false;
            var last = menu.Items[menu.Items.Count - 1] as FrameworkElement
                       ?? menu.ItemContainerGenerator.ContainerFromIndex(menu.Items.Count - 1) as FrameworkElement;
            if (last == null || last.ActualWidth <= 0) return false;
            var toDip = target.TransformFromDevice;
            var right = toDip.Transform(last.PointToScreen(new Point(last.ActualWidth, 0)));
            // D500 third amendment: its top stands even with the very top of the main window
            // (the title-bar row), no longer level with the menu bar one row lower.
            // That is the top of the window's title bar: the window's content, which D511's
            // distances are measured from, begins one title bar lower, at the menu bar.
            if (MonitorWorkArea.VisibleTopOf(Owner) is not { } windowTop) return false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            _placing = true;
            double left = right.X + 50;
            // As for a place of his (D511): in a main window too narrow for that, but wide
            // enough to hold the transport, it is pulled in to the window's right edge.
            double width = OwnWidth;
            if (OwnerArea(Owner) is { } area && width > 0 && area.Width >= width)
                left = Math.Max(area.Left, Math.Min(left, area.Right - width));
            try { Left = left; Top = windowTop; }
            finally { _placing = false; }
            // No distances are taken from the default place (2026-11-16, his report: "It loses
            // its place if I reduce the window size to something it won't fit in and then
            // restore it"). The default is read afresh from the menu and the window's top at
            // every placing; distances taken once, against the main window as it happened to
            // stand at that moment, put it elsewhere after the window changed size.
            return true;
        }
        catch { return false; }
    }

    // ---- D511: the transport keeps its place relative to the main window ----
    //
    // His words 2026-11-15: "The transport doesn't always open in the proper position when the
    // piano roll first shows. It should also correct its position on resizing to keep its
    // place." Its place is held as distances from the main window: from the window's top edge,
    // and from its left edge or its right edge, whichever the transport stood nearer when it
    // was placed. Whenever the main window moves, is resized, maximized or restored, or goes to
    // another screen, the transport is put back at those distances; it follows while the main
    // window is dragged, and once more when the main window has stood still a quarter of a
    // second. Only his own drag of the transport changes the distances. This replaces D500 (5),
    // under which a move within one screen left it behind.
    //
    // D511 third amendment (his words 2026-12-15: "A pinned location on the transport should be
    // removed when the app is closed, and when the app is reopened, the transport only begins in
    // its default position"): its place, pinned or not, and the pin itself are kept for the run
    // only, in the program's memory, and never in the settings. Every start opens it unpinned at
    // the default place beside the main menu.

    private readonly record struct Anchor(double FromSide, bool FromRight, double FromTop);

    // The place kept for this run: his distances from the main window (D511), the pin (D513)
    // and, while pinned, its place on the screen. Kept by the class, not by one window, so a
    // transport made again later in the run opens where the last one stood.
    private static Anchor? s_anchor;
    private static bool s_pinned;
    private static Point? s_pinnedPlace;

    /// <summary>Forgets the place and the pin kept for this run, as a new start does (tests).</summary>
    internal static void ForgetPlaceOfThisRun()
    {
        s_anchor = null;
        s_pinned = false;
        s_pinnedPlace = null;
    }

    private bool _placing;
    private bool _placeQueued;
    // True once this window has been put at the pinned place on the screen; after that a
    // pinned transport stands wherever it was left (D513).
    private bool _pinnedPlaceApplied;

    /// <summary>The main window's area as it stands on screen, in WPF units (a maximized
    /// window's Left and Top keep its restored place, so they are not read).</summary>
    private static Rect? OwnerArea(Window w)
    {
        try
        {
            if (w.ActualWidth <= 0 || w.ActualHeight <= 0) return null;
            if (PresentationSource.FromVisual(w) is not { CompositionTarget: { } target }) return null;
            var toDip = target.TransformFromDevice;
            var topLeft = toDip.Transform(w.PointToScreen(new Point(0, 0)));
            var bottomRight = toDip.Transform(w.PointToScreen(new Point(w.ActualWidth, w.ActualHeight)));
            return new Rect(topLeft, bottomRight);
        }
        catch { return null; }
    }

    private static Rect Desktop => new(
        SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
        SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);

    private double OwnWidth =>ActualWidth > 0 ? ActualWidth : (double.IsNaN(Width) ? 0 : Width);

    private Anchor? AnchorFromCurrentPlace()
    {
        if (Owner == null || double.IsNaN(Left) || double.IsNaN(Top)) return null;
        if (OwnerArea(Owner) is not { } area) return null;
        double width = OwnWidth;
        bool fromRight = Left + width / 2 > area.Left + area.Width / 2;
        double fromSide = fromRight ? area.Right - (Left + width) : Left - area.Left;
        return new Anchor(fromSide, fromRight, Top - WindowTop(area));
    }

    /// <summary>
    /// D511 first amendment (2026-11-16): the height the transport's distance from the top is
    /// measured from — the top of the main window's title bar as it shows on the screen. The
    /// top of the window's content (the menu bar) was used before; a title bar is taller on a
    /// window that is not maximized, so a transport standing in the title-bar row sat 6 units
    /// lower there than on the maximized window.
    /// </summary>
    private double WindowTop(Rect area) => Owner != null && MonitorWorkArea.VisibleTopOf(Owner) is { } top ? top : area.Top;

    private bool PlaceByAnchor(Anchor anchor)
    {
        if (Owner == null || OwnerArea(Owner) is not { } area) return false;
        double windowTop = WindowTop(area);
        double width = OwnWidth;
        double left = anchor.FromRight ? area.Right - anchor.FromSide - width : area.Left + anchor.FromSide;
        // A main window made too narrow for the distance kept: the transport is pulled in so
        // it does not stand out past the window's far edge (nor past its near one).
        if (width > 0 && area.Width >= width)
            left = Math.Max(area.Left, Math.Min(left, area.Right - width));
        double top = windowTop + anchor.FromTop;
        if (!double.IsNaN(Left) && Math.Abs(Left - left) < 0.5 && Math.Abs(Top - top) < 0.5) return true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        _placing = true;
        try { Left = left; Top = top; }
        finally { _placing = false; }
        return true;
    }

    /// <summary>
    /// D511: puts the transport where it belongs relative to the main window as it now stands —
    /// pinned, at its place on the screen (D513); else at his distances kept this run; else at
    /// the default place beside the main menu. Nothing is done while the main window is minimized.
    /// </summary>
    internal void PlaceNow()
    {
        if (Owner == null || Owner.WindowState == WindowState.Minimized) return;

        if (s_pinned)
        {
            // Put at the pinned place on the screen the first time only; after that it stands
            // wherever it was left (D513).
            if (!_pinnedPlaceApplied && s_pinnedPlace is { } place)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                _placing = true;
                try { Left = place.X; Top = place.Y; }
                finally { _placing = false; }
                _pinnedPlaceApplied = true;
            }
            else if (double.IsNaN(Left) || double.IsNaN(Top))
            {
                PlaceAtDefault();
            }
            return;
        }

        if (s_anchor is { } anchor)
        {
            PlaceByAnchor(anchor);
            return;
        }
        PlaceAtDefault();
    }

    // ---- D511 second and third amendments: back to the default place ----

    protected override bool TakesTitleBarClick => true;

    protected override void OnTitleBarClicked() => ReturnToDefaultPlace();

    /// <summary>
    /// D511 second amendment (his words 2026-12-12: "The transport's auto-positioning should
    /// respond to a double-click on the title bar by returning to its default position in the
    /// main menu"), made a single click by the third amendment (his words 2026-12-15: "rather
    /// than a double-click to move it back to the default position, make a single click on the
    /// title bar to move it back"): the place he dragged it to is forgotten, and the transport
    /// goes to the default place beside the main menu and follows the main window there, as if
    /// it had never been dragged. A pinned transport is unpinned: the default place belongs to
    /// the main window, and the pin would hold it to the screen.
    /// </summary>
    internal void ReturnToDefaultPlace()
    {
        s_anchor = null;
        s_pinned = false;
        s_pinnedPlace = null;
        ShowPin();
        try { PlaceNow(); } catch { }
        try
        {
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Transport",
                $"title bar clicked: back at its default place beside the main menu ({Left:0.##}, {Top:0.##})");
        }
        catch { }
    }

    // ---- D513: the pin ----
    private bool _loadingPin;

    /// <summary>True while the transport is pinned to its place on the screen (D513).</summary>
    internal bool IsPinned => s_pinned;

    /// <summary>
    /// D513 (his words 2026-11-15: "give the transport a little pin button so that it's only
    /// ever not following the window when it's pinned"). Pinning keeps the transport where it
    /// stands on the screen. D513 first amendment (his words 2026-11-17: "When I pin the
    /// transport, then move the window, and then unpin the transport, the transport should
    /// immediately return to its default position"): unpinning puts it back at once at its
    /// place against the main window — the distances it kept before it was pinned, which the
    /// pin and any drag made while pinned leave untouched; with none of his kept, the default
    /// place at the top of the main window. Before, unpinning took new distances from wherever
    /// it then stood, so after the main window had moved under a pinned transport it followed
    /// the window from that chance place and its own place was lost. D511 third amendment: the
    /// pin and the pinned place last until the program is closed; the next start opens it
    /// unpinned at the default place.
    /// </summary>
    private void PinButton_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingPin) return;
        SetPinned(PinButton.IsChecked == true);
    }

    // The pin button drawn as the pin stands, without its answering as if he had pressed it.
    private void ShowPin()
    {
        if (PinButton.IsChecked == s_pinned) return;
        _loadingPin = true;
        try { PinButton.IsChecked = s_pinned; }
        finally { _loadingPin = false; }
    }

    /// <summary>Pins or unpins the transport (D513 and its first amendment), for this run.</summary>
    internal void SetPinned(bool pinned)
    {
        s_pinned = pinned;
        s_pinnedPlace = pinned && !double.IsNaN(Left) && !double.IsNaN(Top) ? new Point(Left, Top) : null;
        _pinnedPlaceApplied = true;
        ShowPin();
        // Unpinned: back to its place against the main window as that window now stands.
        if (!pinned)
        {
            try { PlaceNow(); } catch { }
        }
        try
        {
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Transport",
                pinned ? $"pinned at ({Left:0.##}, {Top:0.##})" : $"unpinned: back at its place against the main window ({Left:0.##}, {Top:0.##})");
        }
        catch { }
    }

    /// <summary>Places the transport once the main window has finished its present layout;
    /// several asks in a row are one placing.</summary>
    private void PlaceSoon()
    {
        if (_placeQueued) return;
        _placeQueued = true;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            _placeQueued = false;
            PlaceNow();
        }), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    // The main window's moves and resizes are read from its own window messages. While it is
    // dragged or resized by its frame (between WM_ENTERSIZEMOVE and WM_EXITSIZEMOVE) the
    // transport follows step by step; every change is read once more when the main window has
    // stood still a quarter of a second, so a drag that ends in a snap to maximized, or a
    // maximize that lays the window out in stages, ends with the transport in its place.
    private const int WM_MOVE = 0x0003, WM_SIZE = 0x0005, WM_WINDOWPOSCHANGED = 0x0047,
        WM_EXITSIZEMOVE = 0x0232;

    private System.Windows.Interop.HwndSource? _ownerSource;
    private System.Windows.Threading.DispatcherTimer? _ownerSettleTimer;

    private void HookOwner()
    {
        if (Owner == null || _ownerSource != null) return;
        var handle = new System.Windows.Interop.WindowInteropHelper(Owner).Handle;
        if (handle == IntPtr.Zero)
        {
            // The main window has no handle yet: hook it the moment it has one.
            var owner = Owner;
            owner.SourceInitialized += OwnerSourceInitialized;
            void OwnerSourceInitialized(object? s, EventArgs e)
            {
                owner.SourceInitialized -= OwnerSourceInitialized;
                HookOwner();
                PlaceSoon();
            }
            return;
        }
        _ownerSource = System.Windows.Interop.HwndSource.FromHwnd(handle);
        if (_ownerSource == null) return;
        _ownerSource.AddHook(OwnerMessageHook);
        _ownerSettleTimer = new System.Windows.Threading.DispatcherTimer(
            System.Windows.Threading.DispatcherPriority.Background, Dispatcher)
        { Interval = TimeSpan.FromMilliseconds(250) };
        _ownerSettleTimer.Tick += (_, _) =>
        {
            _ownerSettleTimer?.Stop();
            OwnerSettled();
        };
        Closed += (_, _) => UnhookOwner();
    }

    private void UnhookOwner()
    {
        _ownerSettleTimer?.Stop();
        _ownerSettleTimer = null;
        _ownerSource?.RemoveHook(OwnerMessageHook);
        _ownerSource = null;
    }

    private IntPtr OwnerMessageHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WM_MOVE:
            case WM_SIZE:
            case WM_WINDOWPOSCHANGED:
            case WM_EXITSIZEMOVE:
                PlaceSoon();
                RestartOwnerSettleTimer();
                break;
        }
        return IntPtr.Zero;
    }

    private void RestartOwnerSettleTimer()
    {
        if (_ownerSettleTimer == null) return;
        _ownerSettleTimer.Stop();
        _ownerSettleTimer.Start();
    }

    /// <summary>
    /// D511: the main window has stood still after a move or a change of size; the transport
    /// is put at its distances from it (on whichever screen the main window now stands).
    /// </summary>
    internal void OwnerSettled()
    {
        var before = new Point(Left, Top);
        PlaceNow();
        if (Math.Abs(before.X - Left) < 0.5 && Math.Abs(before.Y - Top) < 0.5) return;
        try
        {
            Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Transport",
                $"kept its place against the main window: now at ({Left:0.##}, {Top:0.##})" +
                (s_anchor is { } a ? $", {a.FromSide:0.##} from its {(a.FromRight ? "right" : "left")} edge and {a.FromTop:0.##} below its top" : ""));
        }
        catch { }
    }

    private void RestorePosition()
    {
        HookOwner();
        try { PlaceNow(); } catch { }
    }

    /// <summary>
    /// Keeps the place for the rest of the run when the move was his own drag of the transport.
    /// A place the program gave it (the default, a placing against the main window) is not kept.
    /// 2026-11-16 (his "no." after the default's repair; his copy's settings showed distances
    /// re-taken at moments he was not dragging the transport): only his own drag counts as a
    /// place of his. Any other change of its place — Windows moving it, the screen confinement,
    /// a placing that reports late — is not.
    /// </summary>
    private void KeepPlaceIfHisDrag()
    {
        if (_placing || !IsBeingDraggedByUser) return;
        TakeCurrentPlaceAsHis();
    }

    /// <summary>
    /// Takes the place the transport stands at as his, for this run (D511 third amendment):
    /// pinned, as its place on the screen, the distances from the main window kept from before
    /// the pin (D513 first amendment); unpinned, as its distances from the main window. Never
    /// taken against a main window that is not on the screen: a window parked off the desktop
    /// (as the tests park theirs) would give distances that mean nothing.
    /// </summary>
    internal void TakeCurrentPlaceAsHis()
    {
        try
        {
            if (double.IsNaN(Left) || double.IsNaN(Top)) return;
            if (Owner == null || OwnerArea(Owner) is not { } area || !area.IntersectsWith(Desktop)) return;
            if (s_pinned)
            {
                s_pinnedPlace = new Point(Left, Top);
                _pinnedPlaceApplied = true;
                return;
            }
            if (AnchorFromCurrentPlace() is { } taken) s_anchor = taken;
        }
        catch { }
    }
}
