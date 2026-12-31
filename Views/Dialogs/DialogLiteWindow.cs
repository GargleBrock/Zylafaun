using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Dialogs;

public enum DialogLiteCornerButtons
{
    /// <summary>Standard accept (green check) and cancel (red X) buttons.</summary>
    AcceptCancel,
    /// <summary>Single green-minus button.</summary>
    Minus,
    /// <summary>Green-minus button plus red close/X button.</summary>
    MinusClose,
    /// <summary>Single red close/X button (no accept/check).</summary>
    Close
}

public class DialogLiteWindow : Window, Zylafaun.Views.Help.HelpCard.IHelpCardHost
{
    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(
            nameof(AccentBrush),
            typeof(Brush),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(Brushes.Teal));

    private readonly ContextMenu _contextMenu;

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public static readonly DependencyProperty DialogTitleProperty =
        DependencyProperty.Register(
            nameof(DialogTitle),
            typeof(string),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(string.Empty));

    public string DialogTitle
    {
        get => (string)GetValue(DialogTitleProperty);
        set => SetValue(DialogTitleProperty, value);
    }

    public static readonly DependencyProperty ContentMarginProperty =
        DependencyProperty.Register(
            nameof(ContentMargin),
            typeof(Thickness),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(new Thickness(8)));

    /// <summary>
    /// Margin the chrome places around the window's content. Defaults to the
    /// standard 8. Windows whose content runs edge-to-edge (e.g. full-bleed
    /// DropdownBar drawers) set this to 0 and manage their own inner margins.
    /// </summary>
    public Thickness ContentMargin
    {
        get => (Thickness)GetValue(ContentMarginProperty);
        set => SetValue(ContentMarginProperty, value);
    }

    public static readonly RoutedCommand AcceptCommand = new();
    public static readonly RoutedCommand CancelCommand = new();
    public static readonly RoutedCommand MinusCommand = new();

    public static readonly DependencyProperty CornerButtonModeProperty =
        DependencyProperty.Register(
            nameof(CornerButtonMode),
            typeof(DialogLiteCornerButtons),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(DialogLiteCornerButtons.AcceptCancel));

    /// <summary>
    /// Selects which corner buttons appear in the top-right of the dialog chrome.
    /// </summary>
    public DialogLiteCornerButtons CornerButtonMode
    {
        get => (DialogLiteCornerButtons)GetValue(CornerButtonModeProperty);
        set => SetValue(CornerButtonModeProperty, value);
    }

    public static readonly DependencyProperty TitleBarButtonsProperty =
        DependencyProperty.Register(
            nameof(TitleBarButtons),
            typeof(object),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(null));

    /// <summary>
    /// Further buttons of this window's own, shown in the title bar immediately left of
    /// the top-right corner buttons. Empty by default, taking no width. The Notation
    /// window's dock button is the first (D415 second amendment, 2026-10-29).
    /// </summary>
    public object? TitleBarButtons
    {
        get => GetValue(TitleBarButtonsProperty);
        set => SetValue(TitleBarButtonsProperty, value);
    }

    public static readonly DependencyProperty ShowHelpButtonProperty =
        DependencyProperty.Register(
            nameof(ShowHelpButton),
            typeof(bool),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(true));

    /// <summary>
    /// Controls visibility of the top-left help ("?") glyph button in the dialog chrome.
    /// Default is <c>true</c> for backwards compatibility.
    /// </summary>
    public bool ShowHelpButton
    {
        get => (bool)GetValue(ShowHelpButtonProperty);
        set => SetValue(ShowHelpButtonProperty, value);
    }

    public static readonly DependencyProperty ShowTitleBarProperty =
        DependencyProperty.Register(
            nameof(ShowTitleBar),
            typeof(bool),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(true));

    /// <summary>
    /// False for a box with NO TITLE BAR: the strip, its title, the help buttons and the
    /// corner buttons all go, and the content starts right under the accent line. Such a
    /// box has nothing to drag by, to minimize by or to close by — it closes itself. The
    /// Motivic Row Studio's span box is the first (ruling D453, 2026-11-06). Default true.
    /// </summary>
    public bool ShowTitleBar
    {
        get => (bool)GetValue(ShowTitleBarProperty);
        set => SetValue(ShowTitleBarProperty, value);
    }

    public static readonly DependencyProperty CornerButtonsOnlyTitleBarProperty =
        DependencyProperty.Register(
            nameof(CornerButtonsOnlyTitleBar),
            typeof(bool),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(false));

    /// <summary>
    /// True for a title bar that holds the top-right corner buttons and nothing else: the
    /// title text and both top-left buttons ("?" and the help-cards switch) go, and the strip
    /// closes to the corner buttons' own height (16 units, against 18), the buttons keeping
    /// their size. The transport is the first (D500 first amendment, 2026-11-13: "The
    /// transport actually needs nothing in the title bar except the minus sign"). Default false.
    /// </summary>
    public bool CornerButtonsOnlyTitleBar
    {
        get => (bool)GetValue(CornerButtonsOnlyTitleBarProperty);
        set => SetValue(CornerButtonsOnlyTitleBarProperty, value);
    }

    /// <summary>
    /// The standard explanation shown as the tooltip on every dialog's "?" help button.
    /// The "?" buttons are distributed across the dialogs so that each gives an overview of
    /// that dialog's function; further "?" buttons inside a dialog explain individual
    /// portions in more detail.
    /// </summary>
    public const string HelpButtonTooltip =
        "The “?” buttons distributed across the dialogs each give an overview of that " +
        "dialog’s function. Other “?” buttons inside a dialog explain individual " +
        "parts in more detail.";

    public static readonly DependencyProperty HelpButtonToolTipTextProperty =
        DependencyProperty.Register(
            nameof(HelpButtonToolTipText),
            typeof(string),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(HelpButtonTooltip));

    /// <summary>
    /// Tooltip text for the chrome "?" help button. Defaults to <see cref="HelpButtonTooltip"/>.
    /// </summary>
    public string HelpButtonToolTipText
    {
        get => (string)GetValue(HelpButtonToolTipTextProperty);
        set => SetValue(HelpButtonToolTipTextProperty, value);
    }

    /// <summary>
    /// Raised when the chrome "?" help button is clicked. Subclasses can subscribe, or override
    /// <see cref="OnHelpRequested"/>, to present an overview of the dialog's function.
    /// </summary>
    public event EventHandler? HelpRequested;

    /// <summary>
    /// The ⊝ button's tooltip while this dialog's cards are SHOWING — it names what a
    /// click would do, not the state the button is in (his words, 2026-08-08). Worded
    /// "Turn off Help cards" since D428 (2026-11-02); it read "Disable toolhelp cards".
    /// Every surface's ⊝ takes its words from here; the keypad's ⊝, which turns off
    /// ordinary tooltips too, has its own (KeypadControl.TurnOffTooltipsText).
    /// </summary>
    public const string DisableHelpCardsTooltip = "Turn off Help cards";

    /// <summary>
    /// The same button's tooltip once this dialog's cards are turned off: "Turn on Help
    /// cards" since D428, "Enable toolhelp cards" before. No full stop on either, so the
    /// pair match on screen.
    /// </summary>
    public const string EnableHelpCardsTooltip = "Turn on Help cards";

    public static readonly DependencyProperty HelpCardsHiddenProperty =
        DependencyProperty.Register(
            nameof(HelpCardsHidden),
            typeof(bool),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(false, OnHelpCardsHiddenChanged));

    /// <summary>
    /// Whether THIS dialog's help cards are turned off (ruling D123,
    /// 2026-08-08). Per dialog, not one switch for the program: it silences the cards
    /// on this dialog's own controls and on the controls in its drawers, and reaches
    /// nothing else — not another dialog, not the main window, and not the help window
    /// the "?" beside this button opens.
    ///
    /// The initial value is read from
    /// <see cref="Services.Settings.HelpCardVisibility"/>, keyed by this window's type,
    /// and written back on every change, so each dialog opens the way it was last
    /// left. A dialog the user has never spoken about opens with its cards showing.
    /// </summary>
    public bool HelpCardsHidden
    {
        get => (bool)GetValue(HelpCardsHiddenProperty);
        set => SetValue(HelpCardsHiddenProperty, value);
    }

    /// <summary>
    /// The name this dialog's help-card choice is remembered under. The window's own
    /// type, so each kind of dialog carries its own answer.
    /// </summary>
    protected virtual string HelpCardSettingKey => GetType().FullName ?? GetType().Name;

    private static void OnHelpCardsHiddenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DialogLiteWindow win || win._loadingHelpCardSetting) return;

        bool hidden = (bool)e.NewValue;
        Services.Settings.HelpCardVisibility.SetHiddenFor(win.HelpCardSettingKey, hidden);
        win.ApplyHelpCardsButtonToolTip();
        if (hidden) Help.HelpCard.CloseCardsFor(win);

        TraceLogger.LogInspectorEvent("HelpCard",
            $"{win.HelpCardSettingKey}: help cards {(hidden ? "hidden" : "shown")}");
    }

    private bool _loadingHelpCardSetting;
    private Button? _helpCardsButton;

    /// <summary>
    /// Puts the tooltip that names what a CLICK would do on the ⊝ button: "Turn off
    /// Help cards" while this dialog's cards are showing, "Turn on Help cards"
    /// once they are off. Called when the button is found in the template and again on
    /// every change of state, so the words never disagree with the glyph beside them.
    /// </summary>
    private void ApplyHelpCardsButtonToolTip()
    {
        if (_helpCardsButton == null) return;
        _helpCardsButton.ToolTip = HelpCardsHidden ? EnableHelpCardsTooltip : DisableHelpCardsTooltip;
    }

    /// <summary>Reads this dialog's remembered choice without writing it straight back.</summary>
    private void LoadHelpCardSetting()
    {
        _loadingHelpCardSetting = true;
        try { HelpCardsHidden = Services.Settings.HelpCardVisibility.IsHiddenFor(HelpCardSettingKey); }
        finally { _loadingHelpCardSetting = false; }
    }

    private void OnHelpCardsButtonClick(object sender, RoutedEventArgs e) => ToggleHelpCards();

    /// <summary>Turns this dialog's help cards off or on: the ⊝ button's click, and Z over it (D603).</summary>
    public void ToggleHelpCards() => HelpCardsHidden = !HelpCardsHidden;

    /// <summary>
    /// Invoked when the chrome "?" help button is clicked. The default raises
    /// <see cref="HelpRequested"/>. Override to present the dialog's overview help directly.
    /// </summary>
    protected virtual void OnHelpRequested()
    {
        HelpRequested?.Invoke(this, EventArgs.Empty);
    }

    public static readonly DependencyProperty ContentBackgroundProperty =
        DependencyProperty.Register(
            nameof(ContentBackground),
            typeof(Brush),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x2D, 0x2D, 0x30))));

    /// <summary>
    /// Background brush for the dialog's content area (inside the accent border chrome).
    /// </summary>
    public Brush ContentBackground
    {
        get => (Brush)GetValue(ContentBackgroundProperty);
        set => SetValue(ContentBackgroundProperty, value);
    }

    public static readonly DependencyProperty TitleBarBackgroundProperty =
        DependencyProperty.Register(
            nameof(TitleBarBackground),
            typeof(Brush),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E))));

    /// <summary>
    /// Background brush for the strip under the accent line where the title text and corner buttons sit.
    /// </summary>
    public Brush TitleBarBackground
    {
        get => (Brush)GetValue(TitleBarBackgroundProperty);
        set => SetValue(TitleBarBackgroundProperty, value);
    }

    public static readonly DependencyProperty AutoFitContentHeightProperty =
        DependencyProperty.Register(
            nameof(AutoFitContentHeight),
            typeof(bool),
            typeof(DialogLiteWindow),
            new FrameworkPropertyMetadata(false, OnAutoFitContentHeightChanged));

    /// <summary>
    /// When true, the dialog auto-sizes its height to its content
    /// (<see cref="Window.SizeToContent"/> = <see cref="SizeToContent.Height"/>),
    /// any explicit <see cref="FrameworkElement.Height"/> is cleared, and
    /// <see cref="FrameworkElement.MaxHeight"/> is clamped to the current
    /// working area so the dialog can never grow past the screen. Setting
    /// it back to false restores <see cref="SizeToContent.Manual"/> and
    /// clears the imposed MaxHeight. Toggle this at runtime to switch the
    /// behavior on or off from any subclass.
    /// </summary>
    public bool AutoFitContentHeight
    {
        get => (bool)GetValue(AutoFitContentHeightProperty);
        set => SetValue(AutoFitContentHeightProperty, value);
    }

    private static void OnAutoFitContentHeightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DialogLiteWindow win)
            win.ApplyAutoFitContentHeight((bool)e.NewValue);
    }

    private void ApplyAutoFitContentHeight(bool enabled)
    {
        if (enabled)
        {
            // Drop any caller-set explicit Height so SizeToContent.Height
            // can take over; clamp MaxHeight to the work area so the
            // dialog can never grow past the visible screen.
            ClearValue(HeightProperty);
            MaxHeight = System.Math.Max(200, SystemParameters.WorkArea.Height - 20);
            SizeToContent = SizeToContent.Height;
            // Listen for size growth so the dialog can be nudged back
            // on-screen if expanding content would push its bottom edge
            // below the work area. Re-subscribing is harmless because we
            // unsubscribe first.
            SizeChanged -= OnAutoFitSizeChanged;
            SizeChanged += OnAutoFitSizeChanged;
            ClampPositionToWorkArea();
        }
        else
        {
            SizeChanged -= OnAutoFitSizeChanged;
            SizeToContent = SizeToContent.Manual;
            ClearValue(MaxHeightProperty);
        }
    }

    private void OnAutoFitSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.HeightChanged)
            ClampPositionToWorkArea();
    }

    // Every DialogLite — message boxes included — is pulled fully onto its
    // monitor whenever its SIZE settles or changes (D293, his report of message
    // boxes originating with major portions cropped by the screen). Size
    // changes only: a drag is a LocationChanged, so moving a dialog partly
    // off-screen by hand stays possible (ConfineToScreen below is the separate,
    // deliberately narrower feature that forbids it, on for the transport only).
    private void OnAnySizeSettled(object sender, SizeChangedEventArgs e)
        => ClampPositionToWorkArea();

    /// <summary>
    /// Ensures the dialog fits inside its own monitor's working area — the
    /// monitor the window is actually on, not the primary (the earlier form
    /// read <c>SystemParameters.WorkArea</c>, which is the PRIMARY monitor
    /// only, so on any other monitor it relocated the dialog toward the
    /// primary's coordinates — cropping it — and it clamped vertically only).
    /// An overhanging edge shifts the window back; a window larger than the
    /// area pins to its top-left corner.
    /// </summary>
    private void ClampPositionToWorkArea()
    {
        if (WindowState != WindowState.Normal) return;
        Rect wa = MonitorWorkArea.For(this);
        if (wa.Width <= 0 || wa.Height <= 0) return;

        double height = ActualHeight > 0 ? ActualHeight : Height;
        double width = ActualWidth > 0 ? ActualWidth : Width;
        if (double.IsNaN(height) || height <= 0 || double.IsNaN(width) || width <= 0)
            return;

        double top = Top;
        double left = Left;
        if (double.IsNaN(top) || double.IsNaN(left))
            return;

        if (top + height > wa.Bottom) top = wa.Bottom - height;
        if (top < wa.Top) top = wa.Top;
        if (left + width > wa.Right) left = wa.Right - width;
        if (left < wa.Left) left = wa.Left;

        if (top != Top) Top = top;
        if (left != Left) Left = left;
    }

    /// <summary>
    /// When true, no part of this window may be dragged off the display it is on: a
    /// drag that would carry an edge past the working area stops at that edge instead.
    ///
    /// His ruling of 2026-08-08, after the transport went missing and turned out to
    /// have been pushed nearly off the screen without his noticing: "We need to
    /// preclude that possibility. If you try to push part of it off the screen, it
    /// refuses to go." A window that can be moved a pixel at a time to somewhere
    /// invisible is a window that can be lost, and a lost window is indistinguishable
    /// from a broken one.
    ///
    /// Off by default, on for the transport. Every DialogLite could take it; that is a
    /// wider decision than the one he made, so it is not taken here.
    /// </summary>
    protected bool ConfineToScreen { get; set; }

    private bool _confining;

    /// <summary>
    /// Pulls the window back inside its monitor's working area. Runs on every
    /// LocationChanged, which fires continuously while a drag is in progress, so the
    /// window stops dead at the edge rather than being snapped back after the fact.
    ///
    /// The working area, not the whole monitor: the taskbar covers part of the screen
    /// and a window under it is as lost as one past the edge. The monitor is whichever
    /// one the window currently sits on, so a multi-monitor desktop is unaffected — the
    /// window moves freely from one display to the next and is confined to whichever it
    /// has reached.
    ///
    /// A window taller or wider than the working area is pinned to the top-left corner
    /// rather than being pulled two ways at once.
    /// </summary>
    private void ConfineToScreenIfRequested()
    {
        if (!ConfineToScreen || _confining) return;
        if (WindowState != WindowState.Normal) return;
        if (double.IsNaN(Left) || double.IsNaN(Top)) return;

        Rect area = MonitorWorkArea.For(this);
        if (area.Width <= 0 || area.Height <= 0) return;

        double w = ActualWidth > 0 ? ActualWidth : Width;
        double h = ActualHeight > 0 ? ActualHeight : Height;
        if (double.IsNaN(w) || double.IsNaN(h) || w <= 0 || h <= 0) return;

        double left = Math.Min(Math.Max(Left, area.Left), Math.Max(area.Left, area.Right - w));
        double top = Math.Min(Math.Max(Top, area.Top), Math.Max(area.Top, area.Bottom - h));

        if (Math.Abs(left - Left) < 0.5 && Math.Abs(top - Top) < 0.5) return;

        _confining = true;
        try { Left = left; Top = top; }
        finally { _confining = false; }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ConfineToScreenIfRequested();
        // Re-apply once the window handle exists so the initial Show()
        // honors AutoFitContentHeight even if it was set declaratively.
        if (AutoFitContentHeight)
            ApplyAutoFitContentHeight(true);
        // The universal at-origination clamp (D293): once the window has a
        // handle, every settle of its size pulls it fully onto its monitor.
        SizeChanged -= OnAnySizeSettled;
        SizeChanged += OnAnySizeSettled;
        ClampPositionToWorkArea();

        // A DialogLite made an ordinary window (AllowsTransparency off in its own XAML,
        // 2026-12-08: the Transport) keeps the see-through window's square, unframed edge,
        // and starts invisible so that its fade-in begins from nothing.
        if (!AllowsTransparency)
        {
            Zylafaun.Views.BorderlessWindowCorners.KeepSquareWithoutBorder(this);
            if (FadesInOnShow)
                Zylafaun.Views.OrdinaryWindowFade.MakeInvisible(this);
        }
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();

        // Wire the chrome "?" help button: route its click to OnHelpRequested and
        // give it the standard tooltip explaining what the distributed "?" buttons do.
        if (GetTemplateChild("HelpButton") is Button helpButton)
        {
            helpButton.Click -= OnHelpButtonClick;
            helpButton.Click += OnHelpButtonClick;
            helpButton.ToolTip = HelpButtonToolTipText;
        }

        // The ⊝ button immediately right of the "?" — help cards on or off.
        if (GetTemplateChild("HelpCardsButton") is Button helpCardsButton)
        {
            helpCardsButton.Click -= OnHelpCardsButtonClick;
            helpCardsButton.Click += OnHelpCardsButtonClick;
            _helpCardsButton = helpCardsButton;
            ApplyHelpCardsButtonToolTip();
        }
    }

    private void OnHelpButtonClick(object sender, RoutedEventArgs e) => OnHelpRequested();

    static DialogLiteWindow()
    {
        DefaultStyleKeyProperty.OverrideMetadata(typeof(DialogLiteWindow), new FrameworkPropertyMetadata(typeof(DialogLiteWindow)));
    }

    // ── Single-instance dialogs (his order 2026-08-21) ──
    // Every dialog carrying a corner minus button can be parked in the piano roll's
    // right-side MinimizedDialogsLane. Those dialog types are single-instance: at most
    // ONE window of the type exists at a time, so the lane can never hold two labels
    // naming the same dialog and the user can never be editing the same thing in two
    // windows. Enforcement is by type: constructing a second window of a single-instance
    // type closes the first one, whether that first one was on screen or parked in the
    // lane. Callers that retarget an existing dialog (the phrase, word and event editors
    // do) never reach construction, so their reuse path is unaffected.
    private static readonly Dictionary<Type, DialogLiteWindow> _singleInstances = new();

    /// <summary>
    /// Override and return true for a dialog type of which only one window may exist
    /// at a time. Read once, during construction of the base window, so it must return
    /// a constant — do not make it depend on instance state.
    /// </summary>
    protected virtual bool IsSingleInstance => false;

    /// <summary>
    /// The live window of a single-instance dialog type, or null when none exists.
    /// The window may be on screen or parked (hidden) in the MinimizedDialogsLane —
    /// both count as live. Callers use this to ask the user what to do before
    /// building a second one, rather than have the second one close the first
    /// silently.
    /// </summary>
    public static T? LiveSingleInstance<T>() where T : DialogLiteWindow
        => _singleInstances.TryGetValue(typeof(T), out var window) ? window as T : null;

    private void ClaimSingleInstanceSlot()
    {
        var type = GetType();
        if (_singleInstances.TryGetValue(type, out var existing) && !ReferenceEquals(existing, this))
        {
            // Drop the entry first: closing the old window runs its OnClosed, which
            // calls ReleaseSingleInstanceSlot, and must not clear the slot we are
            // about to claim.
            _singleInstances.Remove(type);
            try { existing.Close(); } catch { }
        }
        _singleInstances[type] = this;
    }

    private void ReleaseSingleInstanceSlot()
    {
        var type = GetType();
        if (_singleInstances.TryGetValue(type, out var existing) && ReferenceEquals(existing, this))
            _singleInstances.Remove(type);
    }

    public DialogLiteWindow()
    {
        if (IsSingleInstance)
            ClaimSingleInstanceSlot();

        // CanAccept greys the corner check button and the context menu's OK while it
        // answers false (D586: the Composition Initialization window until an idiom with
        // its style is installed); every other dialog answers true.
        CommandBindings.Add(new CommandBinding(AcceptCommand, (_, _) => Accept(),
            (_, e) => e.CanExecute = CanAccept()));
        CommandBindings.Add(new CommandBinding(CancelCommand, (_, _) => Cancel()));
        CommandBindings.Add(new CommandBinding(MinusCommand, (_, _) => OnMinusClicked()));

        PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
        PreviewMouseRightButtonUp += OnPreviewMouseRightButtonUp;
        IsVisibleChanged += OnDialogLiteIsVisibleChanged;
        LocationChanged += (_, _) => ConfineToScreenIfRequested();

        LoadHelpCardSetting();

        _contextMenu = BuildContextMenu();
    }

    /// <summary>
    /// Override to customize behavior of the corner minus button. The default behavior
    /// minimizes the dialog into the MinimizedDialogManager, which causes the dialog to
    /// hide and a rotated label to appear in the piano roll's MinimizedDialogsLane.
    /// Subclasses overriding this should call <c>base.OnMinusClicked()</c> to keep that
    /// behavior, or omit the call to suppress it entirely.
    /// </summary>
    protected virtual void OnMinusClicked()
    {
        MinimizedDialogManager.Minimize(this, DialogTitle ?? string.Empty);
    }

    /// <summary>
    /// Whether the dialog may be accepted now. False greys the corner check button and
    /// the context menu's OK (WPF asks again after input, or after
    /// <see cref="CommandManager.InvalidateRequerySuggested"/>). True unless a dialog says
    /// otherwise.
    /// </summary>
    protected virtual bool CanAccept() => true;

    protected virtual void Accept()
    {
        if (IsVisible)
        {
            TrySetDialogResult(true);
            Close();
        }
    }

    /// <summary>
    /// Sets <see cref="Window.DialogResult"/>, swallowing the
    /// <see cref="InvalidOperationException"/> WPF throws when the window was
    /// shown modelessly (<see cref="Window.Show"/>) rather than as a dialog
    /// (<see cref="Window.ShowDialog"/>). Modeless DialogLiteWindows — e.g. the
    /// phrase and suite properties editors — can still reach
    /// <see cref="Accept"/>/<see cref="Cancel"/> via the corner chrome buttons
    /// and the right-click context menu; without this guard that assignment
    /// would throw and crash the app on close.
    /// </summary>
    protected void TrySetDialogResult(bool result)
    {
        try { DialogResult = result; }
        catch (InvalidOperationException) { }
    }

    protected override void OnClosed(EventArgs e)
    {
        // If this dialog was parked in the MinimizedDialogsLane when closed,
        // ensure its lane entry is removed so it doesn't linger as an orphan.
        MinimizedDialogManager.Forget(this);
        ReleaseSingleInstanceSlot();
        base.OnClosed(e);

        ReactivateOwnerAfterModelessDismissal();
    }

    private void OnDialogLiteIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            BeginFadeIn();
            return;
        }

        // An ordinary window hidden (to the lane of hidden windows) is made invisible now,
        // so that when it is shown again it fades in from nothing.
        if (!AllowsTransparency && FadesInOnShow)
            Zylafaun.Views.OrdinaryWindowFade.MakeInvisible(this);

        if (!IsLoaded)
            return;

        ReactivateOwnerAfterModelessDismissal();
    }

    /// <summary>
    /// How long a DialogLite window takes to fade from fully transparent to fully
    /// opaque. Ruling D52, shortened from 0.7 to 0.5 seconds on 2026-07-29.
    /// </summary>
    private const double FadeInSeconds = 0.5;

    /// <summary>
    /// Whether this window fades in when it becomes visible. True for every
    /// DialogLite by ruling D52; a subclass overrides it to false to appear at
    /// once instead. <see cref="MessageBoxLite"/> is the one that does, by his
    /// ruling of 2026-08-29 — a message box interrupts what he is doing and has
    /// to be readable the instant it arrives, so it must not fade in.
    /// </summary>
    protected virtual bool FadesInOnShow => true;

    /// <summary>
    /// Fades the window in over <see cref="FadeInSeconds"/> each time it becomes
    /// visible — on first open and on re-show after a hide (e.g. restore from the
    /// minimized-dialogs lane) — so no dialog appears with a sudden jolt (ruling
    /// D52). The animation is released on completion so later code can still set
    /// Opacity directly.
    /// <para>
    /// A window whose <see cref="FadesInOnShow"/> is false is shown at full
    /// opacity at once. Any animation still running from an earlier show is
    /// released first, so a re-shown window cannot be left part-way through a
    /// fade with its Opacity pinned by a stale animation.
    /// </para>
    /// </summary>
    private void BeginFadeIn()
    {
        if (!FadesInOnShow)
        {
            BeginAnimation(OpacityProperty, null);
            Opacity = 1.0;
            return;
        }

        // An ordinary (not see-through) window cannot be faded by its Opacity, which would
        // only darken its content: Windows fades the whole window instead, and the window
        // is ordinary again once the fade is over (2026-12-08, the Transport). A see-through
        // window is copied back from the graphics card at every change, which halved the
        // piano roll's playback frame rate while the Transport's running time changed.
        if (!AllowsTransparency)
        {
            BeginAnimation(OpacityProperty, null);
            Opacity = 1.0;
            Zylafaun.Views.OrdinaryWindowFade.FadeIn(this, FadeInSeconds);
            return;
        }

        var fade = new DoubleAnimation(0.0, 1.0, new Duration(TimeSpan.FromSeconds(FadeInSeconds)));
        fade.Completed += (_, _) => BeginAnimation(OpacityProperty, null);
        BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>
    /// How long a DialogLite window that fades out takes to go from fully opaque
    /// to fully transparent as it closes. The same 0.5 seconds as
    /// <see cref="FadeInSeconds"/>, so the two halves match; this is the one
    /// place the number lives.
    /// </summary>
    private const double FadeOutSeconds = 0.5;

    /// <summary>
    /// Whether this window fades out as it closes instead of vanishing at once.
    /// False for every DialogLite by default. <see cref="MessageBoxLite"/>
    /// overrides it to true (his ruling 2026-08-29, D52 second amendment): a
    /// message box appears immediately and fades out. The Notation window does too
    /// (<see cref="NotationFloatingWindow"/>, his order 2026-12-13).
    /// </summary>
    protected virtual bool FadesOutOnClose => false;

    /// <summary>True once the closing fade has started, so the second close
    /// that the fade itself asks for is allowed straight through.</summary>
    private bool _fadingOutToClose;

    /// <summary>
    /// Runs the closing fade for a window whose <see cref="FadesOutOnClose"/> is
    /// true: the first close is held back, the window fades over
    /// <see cref="FadeOutSeconds"/>, and the completed animation closes it for
    /// real. A DialogResult already assigned by the button that asked to close
    /// survives the hold, so a modal caller still gets the answer it was given.
    /// The window stops taking clicks while it fades, so a button cannot be
    /// pressed a second time on the way out.
    /// </summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);

        // An ordinary (not see-through) window closes at once: its Opacity cannot fade it.
        if (e.Cancel || !FadesOutOnClose || _fadingOutToClose || !AllowsTransparency)
            return;

        _fadingOutToClose = true;
        e.Cancel = true;
        IsHitTestVisible = false;

        var fade = new DoubleAnimation(Opacity, 0.0, new Duration(TimeSpan.FromSeconds(FadeOutSeconds)));
        // A window whose owner closed during the fade is gone already.
        fade.Completed += (_, _) => { if (PresentationSource.FromVisual(this) != null) Close(); };
        BeginAnimation(OpacityProperty, fade);
    }

    private void ReactivateOwnerAfterModelessDismissal()
    {
        if (Owner == null)
            return;

        if (IsLoaded && IsVisible)
            return;

        Dispatcher.BeginInvoke(new Action(() =>
        {
            try
            {
                // His report 2026-11-12: the main window would not minimize while a house
                // dialog (the transport, or any other) stood open. Windows hides a window's
                // owned windows when it minimizes; this dialog took that for its own dismissal
                // and restored its owner, undoing the minimize. A minimized owner is left as
                // it is — the dialog was hidden WITH it and comes back with it, or it closed
                // while the program sat minimized, which is no reason to bring it back up.
                if (Owner == null || Owner.WindowState == WindowState.Minimized)
                    return;

                Owner.Activate();
                Owner.Focus();
            }
            catch { }
        }), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    private void OnPreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Right) return;
        if (e.OriginalSource is DependencyObject src && IsInteractiveDescendant(src))
            return;

        var point = e.GetPosition(this);
        _contextMenu.PlacementTarget = this;
        _contextMenu.Placement = PlacementMode.RelativePoint;
        _contextMenu.HorizontalOffset = point.X;
        _contextMenu.VerticalOffset = point.Y;
        _contextMenu.IsOpen = true;
        e.Handled = true;
    }

    protected virtual void Cancel()
    {
        if (IsVisible)
        {
            TrySetDialogResult(false);
            Close();
        }
    }

    private void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        if (e.ChangedButton != MouseButton.Left) return;

        if (e.OriginalSource is DependencyObject src && IsInteractiveDescendant(src))
            return;

        // D511 third amendment: on a window that takes a click on its title bar, a press there
        // that is let go without the window having moved is that click. It is acted on after
        // DragMove has returned, that is when the button is let go, so the release cannot fall
        // on a window behind one that has moved away.
        bool onTitleBar = TakesTitleBarClick && IsOnTitleBar(e.GetPosition(this));
        double leftBefore = Left, topBefore = Top;
        bool dragReturned = false;
        try
        {
            IsBeingDraggedByUser = true;
            DragMove();
            dragReturned = true;
            e.Handled = true;
        }
        catch
        {
            // DragMove can throw if called during certain window states; ignore.
        }
        finally
        {
            IsBeingDraggedByUser = false;
        }
        if (onTitleBar && dragReturned && IsClickNotDrag(leftBefore, topBefore, Left, Top))
            OnTitleBarClicked();
    }

    /// <summary>
    /// How far, in WPF units each way, a window may shift between the press on its title bar
    /// and the release for the two to count as a click rather than a drag (D511 third
    /// amendment): 4 units, 9 screen pixels at 225%, so a hand that trembles while it clicks
    /// still clicks.
    /// </summary>
    internal const double TitleBarClickSlack = 4;

    /// <summary>True when a window that stood at the first place at the press stands within
    /// <see cref="TitleBarClickSlack"/> of it at the release.</summary>
    internal static bool IsClickNotDrag(double leftBefore, double topBefore, double leftAfter, double topAfter)
    {
        if (double.IsNaN(leftBefore) || double.IsNaN(topBefore) || double.IsNaN(leftAfter) || double.IsNaN(topAfter))
            return false;
        return Math.Abs(leftAfter - leftBefore) < TitleBarClickSlack && Math.Abs(topAfter - topBefore) < TitleBarClickSlack;
    }

    /// <summary>
    /// True on a window that answers a click on its title bar with
    /// <see cref="OnTitleBarClicked"/>. Off by default; on for the transport (D511 second
    /// amendment, a double-click; made a single click by the third).
    /// </summary>
    protected virtual bool TakesTitleBarClick => false;

    /// <summary>The title bar was clicked (pressed and let go without a drag), off its buttons.</summary>
    protected virtual void OnTitleBarClicked() { }

    /// <summary>True for a point of this window that lies as high as its title bar strip.</summary>
    internal bool IsOnTitleBar(Point point)
        => Template?.FindName("TitleBarRow", this) is RowDefinition { ActualHeight: > 0 } row
           && point.Y >= 0 && point.Y < row.Offset + row.ActualHeight;

    /// <summary>
    /// True only while the user is dragging this window with the pointer (DragMove does not
    /// return until the button is released). A window that keeps a place of the user's own
    /// reads this to tell her drag from every move the program or Windows makes.
    /// </summary>
    protected bool IsBeingDraggedByUser { get; private set; }

    internal static bool IsInteractiveDescendant(DependencyObject start)
    {
        // Walk up from the clicked element. Use NextParent() rather than VisualTreeHelper.GetParent
        // directly because the click source may be flow-document content (Run, Hyperlink, Paragraph) —
        // a ContentElement that is NOT a Visual, so VisualTreeHelper.GetParent throws on it. That is the
        // case when clicking the rendered text inside the help window.
        for (DependencyObject? cur = start; cur != null; cur = NextParent(cur))
        {
            if (cur is FrameworkElement fe && fe.Tag is string tag && tag == "Interactive") return true;
            if (cur is ButtonBase) return true;
            if (cur is TextBoxBase) return true;
            if (cur is PasswordBox) return true;
            if (cur is Selector) return true;
            if (cur is RangeBase) return true;
            if (cur is ScrollBar) return true;
            if (cur is Canvas) return true;
            if (cur is InkCanvas) return true;
            // Flow-document content (rendered help text and links): treat as interactive so clicking
            // or selecting text never starts a window DragMove.
            if (cur is System.Windows.Documents.TextElement) return true;
            if (cur is System.Windows.Documents.Hyperlink) return true;
            // Custom interactive controls
            if (cur.GetType().Name == "ScrollWheelThumbDial") return true;
            if (cur.GetType().Name == "DropdownBar") return true; // click must reach the bar's toggle
            if (cur.GetType().Name == "StructuralTimelinePaletteItem") return true;
            if (cur.GetType().Name == "StructuralTimelineControl") return true;
            if (cur.GetType().Name == "TimelineStructuralElementControl") return true;
            if (cur.GetType().Name == "TwoOctavePianoRollControl") return true; // note clicks select, must not DragMove
            if (cur.GetType().Name == "ChordKeyboardControl") return true; // key clicks toggle chord pitches, must not DragMove
            // A palette's buttons are pressed to select and to drag a reference, and the
            // studio's palette right-clicks for its own menu (D258 fifth amendment, his
            // report 2026-11-29: a right-click there opened this window's OK / Cancel
            // menu, and its Cancel closed the studio with the palette unsaved).
            if (cur is Zylafaun.Views.Controls.Palettes.PaletteBase) return true;
            // The staff a figure is written on (ruling C204 twenty-sixth amendment, the
            // user's report 2026-12-30: "Clicking on it in a staff position doesn't do
            // anything"): the window took the press for a drag, and a right-click for its
            // own menu. A staff that only shows a figure is not clicked.
            if (cur is Zylafaun.Views.Controls.FigureStaffControl { Entry: not null }) return true;
            // Popup content is in a separate visual tree - check for PopupRoot
            if (cur.GetType().Name == "PopupRoot") return true;

            if (cur is UIElement ui && ui.IsHitTestVisible == false)
                continue;
        }

        return false;
    }

    /// <summary>
    /// Returns the parent of <paramref name="node"/> while crossing between the visual tree and the
    /// flow-document content tree safely. <see cref="VisualTreeHelper.GetParent"/> throws when called
    /// on a <see cref="System.Windows.Documents.ContentElement"/> (e.g. a <c>Run</c>), so content
    /// elements are advanced via their content/logical parent instead.
    /// </summary>
    private static DependencyObject? NextParent(DependencyObject node)
    {
        switch (node)
        {
            case Visual:
            case System.Windows.Media.Media3D.Visual3D:
                return VisualTreeHelper.GetParent(node);
            case FrameworkContentElement fce:
                // Paragraph, Span, Hyperlink, etc. — logical parent (falls back to content parent).
                return fce.Parent ?? ContentOperations.GetParent(fce);
            case ContentElement ce:
                // Run and other bare content elements.
                return ContentOperations.GetParent(ce);
            default:
                return LogicalTreeHelper.GetParent(node);
        }
    }

    private ContextMenu BuildContextMenu()
    {
        // The house dark menu — the template lives in DarkContextMenu (extracted
        // from here 2026-08-11 so every code-built menu shares it).
        var menu = Zylafaun.Views.Controls.DarkContextMenu.Create();

        menu.Items.Add(new MenuItem
        {
            Header = "Cancel",
            Command = CancelCommand,
            CommandTarget = this
        });

        menu.Items.Add(new MenuItem
        {
            Header = "OK",
            Command = AcceptCommand,
            CommandTarget = this
        });

        return menu;
    }
}
