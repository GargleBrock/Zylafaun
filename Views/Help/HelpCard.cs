using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Help;

/// <summary>
/// The house help card: what a control gets instead of a plain WPF tooltip
/// when one line of text is not enough room to say what it does. Authored on the
/// control itself in XAML —
/// <c>help:HelpCard.Title="+Division"</c> and
/// <c>help:HelpCard.Text="…"</c> — and shown as an
/// <see cref="HelpCardWindow"/> card when the pointer rests on the control.
///
/// Behavior, in order:
/// the pointer entering the control starts a <see cref="ShowDelayMilliseconds"/>
/// wait; the card then appears under the control and holds, then fades and closes by
/// itself; the pointer moving off the control closes it after a short grace period,
/// which is the time the user has to move onto the card instead; the pointer resting
/// ON the card stops the fade; and clicking the card pins it, after which it stays
/// until it is clicked a second time or its control is used. Each tip carries a
/// "Don't show this tip again" checkbox.
///
/// Using the control takes the card away at once — a mouse button pressed on it, or
/// Space or Enter while it holds the keyboard, closes the card and cancels a card
/// that was still waiting to appear. The user who has acted on the control no longer
/// needs to be told what it does. This reaches a PINNED card too, but only the card
/// pinned from that same control; one pinned from a different control is not that
/// control's business and stays. A card being edited stays until its own Save or Cancel
/// (D604). A pinned card is otherwise ended by a further click
/// on it; the card carries no close control of its own.
///
/// Setting <see cref="TextProperty"/> on an element also turns off that element's
/// plain WPF tooltip, so a control converted from <c>ToolTip=</c> to an explanation
/// tip never shows both.
///
/// Setting the text on a panel covers everything inside it, since the pointer
/// entering a child is also the pointer entering the panel.
///
/// This is presentation only. It is the drawer help system's near neighbor
/// (<see cref="ElementExplanation"/>, which the drop-bar "?" assembles into its
/// control list) but a separate thing: that one lists every control in a drawer on
/// demand, this one answers for one control under the pointer.
/// </summary>
public static class HelpCard
{
    /// <summary>How long the pointer must rest on a control before its tip appears.</summary>
    public const int ShowDelayMilliseconds = 250;

    /// <summary>
    /// How long after the pointer leaves the control the tip waits before closing —
    /// the time the user has to move the pointer onto the card itself.
    /// </summary>
    public const int LeaveGraceMilliseconds = 400;

    // ── Attached properties ────────────────────────────────────────────────

    /// <summary>Short bold heading shown above the text. Optional.</summary>
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.RegisterAttached("Title", typeof(string), typeof(HelpCard),
            new PropertyMetadata(string.Empty));

    public static string GetTitle(DependencyObject element) => (string)element.GetValue(TitleProperty);
    public static void SetTitle(DependencyObject element, string value) => element.SetValue(TitleProperty, value);

    /// <summary>
    /// The explanation, in plain language, as long as it needs to be. It wraps;
    /// write <c>&amp;#10;</c> where a line break is wanted. Setting this is what
    /// gives the element its tip.
    /// </summary>
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.RegisterAttached("Text", typeof(string), typeof(HelpCard),
            new PropertyMetadata(string.Empty, OnTextChanged));

    public static string GetText(DependencyObject element) => (string)element.GetValue(TextProperty);
    public static void SetText(DependencyObject element, string value) => element.SetValue(TextProperty, value);

    /// <summary>
    /// Key this tip is remembered under when the user checks "Don't show this tip
    /// again". Optional: with none set, a key is derived from the tip's own title
    /// and text, which is stable for as long as that text is. Set one explicitly
    /// when the suppression must survive a rewording of the text.
    /// </summary>
    public static readonly DependencyProperty SuppressionKeyProperty =
        DependencyProperty.RegisterAttached("SuppressionKey", typeof(string), typeof(HelpCard),
            new PropertyMetadata(string.Empty));

    public static string GetSuppressionKey(DependencyObject element) => (string)element.GetValue(SuppressionKeyProperty);
    public static void SetSuppressionKey(DependencyObject element, string value) => element.SetValue(SuppressionKeyProperty, value);

    /// <summary>
    /// What makes the parts of a card the code puts together (his order 2026-12-19:
    /// every help card is to be editable). It is asked when it is set and again each
    /// time the card is shown, so a card always says what its help page and its window
    /// say now; it also sets <see cref="TextProperty"/>. The card offers its ✎ button
    /// when at least one part is written in a file. A card whose words change with what the
    /// window shows needs an explicit SuppressionKey, for a key made from its words changes
    /// with them. The code gives a card its words in no other way
    /// (HelpCardsAreEditableTests); <see cref="HelpPageCardWords.GiveCard"/> does it for a
    /// card whose words stand under one name of a page.
    /// </summary>
    public static readonly DependencyProperty PartsProperty =
        DependencyProperty.RegisterAttached("Parts", typeof(Func<IReadOnlyList<HelpCardPart>>), typeof(HelpCard),
            new PropertyMetadata(null, OnPartsChanged));

    public static Func<IReadOnlyList<HelpCardPart>>? GetParts(DependencyObject element) =>
        (Func<IReadOnlyList<HelpCardPart>>?)element.GetValue(PartsProperty);
    public static void SetParts(DependencyObject element, Func<IReadOnlyList<HelpCardPart>> value) =>
        element.SetValue(PartsProperty, value);

    private static void OnPartsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // Its parts taken away, an element has no card.
        SetText(d, e.NewValue is Func<IReadOnlyList<HelpCardPart>> makeParts ? HelpCardPart.Text(makeParts()) : string.Empty);
    }

    /// <summary>True when the words of the element's card can be edited where they are
    /// written: the card is authored in XAML, or at least one of its parts is written.</summary>
    internal static bool IsEditable(DependencyObject element) =>
        GetParts(element) is not { } makeParts || makeParts().Any(p => p.Save != null);

    // ── A thing drawn, not a control ───────────────────────────────────────

    /// <summary>
    /// For a card that explains something DRAWN inside a control, which the pointer cannot
    /// enter as it enters a control (the Navigator's blue notes, D508 fourteenth amendment).
    /// The card's words are authored on an element that takes no mouse and stands where the
    /// thing is drawn; the control sets this as the pointer comes to the thing and leaves it,
    /// and the card then opens, stays and closes as a control's own does.
    /// </summary>
    private static readonly DependencyProperty PointerIsOnDrawnProperty =
        DependencyProperty.RegisterAttached("PointerIsOnDrawn", typeof(bool), typeof(HelpCard),
            new PropertyMetadata(false, (d, e) =>
            {
                if (d is not FrameworkElement element) return;
                if ((bool)e.NewValue) PointerCame(element);
                else PointerLeft();
            }));

    internal static bool GetPointerIsOnDrawn(FrameworkElement element) => (bool)element.GetValue(PointerIsOnDrawnProperty);
    internal static void SetPointerIsOnDrawn(FrameworkElement element, bool value) => element.SetValue(PointerIsOnDrawnProperty, value);

    /// <summary>The drawn thing was clicked: its card goes, as a control's does when it is used.</summary>
    internal static void DrawnThingUsed(FrameworkElement element) => OnTargetActivated(element);

    private static bool IsPointerOn(FrameworkElement element) => element.IsMouseOver || GetPointerIsOnDrawn(element);

    /// <summary>For the tests: the card on screen that is not pinned, and what it explains.</summary>
    internal static (HelpCardWindow Card, FrameworkElement Of)? Hovering =>
        _hoverTip is { } card && _hoverTarget is { } of ? (card, of) : null;

    /// <summary>Where a test has its cards shown, off the screen; null in the program.</summary>
    [ThreadStatic] internal static Point? CardPlaceInTests;

    // ── Turned off for ONE dialog (the DialogLite ⊝ button, ruling D123) ───

    /// <summary>
    /// A window that can have its help cards turned off. Implemented by
    /// <c>DialogLiteWindow</c>; the interface is what keeps this file from having to
    /// know about the dialog chrome.
    ///
    /// The switch is PER DIALOG (his ruling, 2026-08-08). A tip is silenced only when
    /// the window it belongs to has turned its own cards off — which reaches that
    /// dialog's drawers, since a drawer's content is a descendant of the drawer's bar
    /// and so of the dialog, and reaches nothing else. Other dialogs, the main window
    /// and the help window are untouched.
    /// </summary>
    public interface IHelpCardHost
    {
        bool HelpCardsHidden { get; }

        /// <summary>Turns its cards off when they are on, and on when they are off.</summary>
        void ToggleHelpCards();
    }

    /// <summary>
    /// What answers for a card that stands in no <see cref="IHelpCardHost"/>: the main window's
    /// menus and side panels (the Navigator, the Inspector), and a window with no ⊝ button.
    /// Only Z reaches it (D603). Nothing on the screen shows that these cards are off, so the
    /// choice is not saved: they are on again when the program starts.
    /// </summary>
    private sealed class OtherPlaces : IHelpCardHost
    {
        public bool HelpCardsHidden { get; private set; }

        public void ToggleHelpCards()
        {
            HelpCardsHidden = !HelpCardsHidden;
            if (HelpCardsHidden) CloseCardsFor(this);
            TraceLogger.LogInspectorEvent("HelpCard", $"The places with no ⊝ button: help cards {(HelpCardsHidden ? "hidden" : "shown")}");
        }
    }

    // One for each window thread, as the cards themselves are (see the live state below).
    [ThreadStatic] private static OtherPlaces? _otherPlaces;

    /// <summary>What turns the cards of <paramref name="node"/> off and on; null for no node.</summary>
    internal static IHelpCardHost? SwitchFor(DependencyObject? node)
        => node == null ? null : HostOf(node) ?? (_otherPlaces ??= new OtherPlaces());

    /// <summary>
    /// Z pressed with the pointer over <paramref name="place"/> (D603). On a card, the place is
    /// the control the card explains. Turned on, the card of the control under the pointer comes
    /// at once, as if the pointer had just come to it.
    /// </summary>
    internal static void ToggleAt(DependencyObject place)
    {
        if (Window.GetWindow(place) is HelpCardWindow card)
            place = ReferenceEquals(card, _hoverTip) ? _hoverTarget ?? place
                  : ReferenceEquals(card, _pinnedTip) ? _pinnedTarget ?? place : place;

        IHelpCardHost host = SwitchFor(place)!;
        host.ToggleHelpCards();
        if (!host.HelpCardsHidden && ExplainedAt(place) is { } control) PointerCame(control);
    }

    /// <summary>The control with a card that <paramref name="node"/> is, or stands in; the nearest one.</summary>
    private static FrameworkElement? ExplainedAt(DependencyObject? node)
    {
        for (; node != null; node = (node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : null)
                                    ?? LogicalTreeHelper.GetParent(node))
            if (node is FrameworkElement element && !string.IsNullOrWhiteSpace(GetText(element))) return element;
        return null;
    }

    /// <summary>
    /// The <see cref="IHelpCardHost"/> a control sits in, or null when it sits in an
    /// ordinary window. Walks the visual tree and steps out of any popup by way of the
    /// popup's placement target, so a control in a drop list or context menu is still
    /// answered for by the dialog it was raised from.
    /// </summary>
    private static IHelpCardHost? HostOf(DependencyObject? node)
    {
        for (int guard = 0; node != null && guard < 200; guard++)
        {
            if (node is IHelpCardHost host) return host;

            DependencyObject? parent = node is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(node)
                : LogicalTreeHelper.GetParent(node);

            // A popup's content is the root of its own visual tree; cross back to the
            // control the popup was opened from rather than stopping there.
            if (parent == null && node is FrameworkElement fe)
                parent = fe.Parent ?? (fe.TemplatedParent as DependencyObject);
            if (parent == null && node is FrameworkElement popupChild
                && LogicalTreeHelper.GetParent(popupChild) is Popup popup)
                parent = popup.PlacementTarget ?? (DependencyObject?)popup;

            node = parent;
        }
        return null;
    }

    /// <summary>
    /// Called by a dialog when it turns its own cards off: any card belonging to THAT
    /// dialog goes at once, hovering or pinned. Asking not to see a dialog's cards and
    /// then still looking at one would contradict itself. A card raised from a
    /// different dialog is not this dialog's business and stays.
    /// </summary>
    public static void CloseCardsFor(IHelpCardHost host)
    {
        if (host == null) return;

        if (ReferenceEquals(SwitchFor(_pendingTarget), host))
        {
            _showTimer?.Stop();
            _pendingTarget = null;
        }
        if (_hoverTip != null && ReferenceEquals(SwitchFor(_hoverTarget), host))
        {
            StopLeaveTimer();
            _hoverTip.CloseOnce("this dialog's help cards were turned off");
        }
        // A card whose words are being edited stays: closing it would lose what was typed.
        if (_pinnedTip is { IsEditing: false } && ReferenceEquals(SwitchFor(_pinnedTarget), host))
            _pinnedTip.CloseOnce("this dialog's help cards were turned off");
    }

    // ── Live state: at most one hovering card and one pinned card ──────────

    // One set per window thread (2026-12-06). The program draws every window on one
    // thread, so there this is the one set it always was. A test run shows windows on
    // several threads: with one set for all, a timer made on one thread was started for
    // a control of another, and its tick touched that control from the wrong thread and
    // crashed the test host (found when the whole suite aborted after 5,198 tests).
    [ThreadStatic] private static HelpCardWindow? _hoverTip;
    [ThreadStatic] private static FrameworkElement? _hoverTarget;
    [ThreadStatic] private static HelpCardWindow? _pinnedTip;
    [ThreadStatic] private static FrameworkElement? _pinnedTarget;
    [ThreadStatic] private static DispatcherTimer? _showTimer;
    [ThreadStatic] private static DispatcherTimer? _leaveTimer;
    [ThreadStatic] private static FrameworkElement? _pendingTarget;

    private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;

        element.MouseEnter -= OnTargetMouseEnter;
        element.MouseLeave -= OnTargetMouseLeave;
        element.PreviewMouseDown -= OnTargetActivatedByMouse;
        element.PreviewKeyDown -= OnTargetActivatedByKey;
        element.Unloaded -= OnTargetUnloaded;

        if (string.IsNullOrWhiteSpace(e.NewValue as string)) return;

        element.MouseEnter += OnTargetMouseEnter;
        element.MouseLeave += OnTargetMouseLeave;
        element.PreviewMouseDown += OnTargetActivatedByMouse;
        element.PreviewKeyDown += OnTargetActivatedByKey;
        element.Unloaded += OnTargetUnloaded;

        // The help card replaces the plain tooltip on this control; never both.
        ToolTipService.SetIsEnabled(element, false);
    }

    private static void OnTargetMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is FrameworkElement element) PointerCame(element);
    }

    private static void PointerCame(FrameworkElement element)
    {
        StopLeaveTimer();
        if (ReferenceEquals(_hoverTarget, element)) return;

        _pendingTarget = element;
        _showTimer ??= new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(ShowDelayMilliseconds),
        };
        _showTimer.Stop();
        _showTimer.Tick -= OnShowTimerTick;
        _showTimer.Tick += OnShowTimerTick;
        _showTimer.Start();
    }

    private static void OnShowTimerTick(object? sender, EventArgs e)
    {
        _showTimer?.Stop();
        FrameworkElement? target = _pendingTarget;
        _pendingTarget = null;
        if (target == null || !IsPointerOn(target) || !target.IsVisible) return;
        ShowFor(target);
    }

    private static void OnTargetMouseLeave(object sender, System.Windows.Input.MouseEventArgs e) => PointerLeft();

    private static void PointerLeft()
    {
        _showTimer?.Stop();
        _pendingTarget = null;
        if (_hoverTip == null) return;

        _leaveTimer ??= new DispatcherTimer(DispatcherPriority.Normal)
        {
            Interval = TimeSpan.FromMilliseconds(LeaveGraceMilliseconds),
        };
        _leaveTimer.Stop();
        _leaveTimer.Tick -= OnLeaveTimerTick;
        _leaveTimer.Tick += OnLeaveTimerTick;
        _leaveTimer.Start();
    }

    private static void OnLeaveTimerTick(object? sender, EventArgs e)
    {
        StopLeaveTimer();
        HelpCardWindow? tip = _hoverTip;
        if (tip == null) return;
        // The pointer may have travelled onto the card, or onto the control
        // again; either keeps it. Otherwise it goes.
        if (tip.IsPinned || tip.IsMouseOver) return;
        if (_hoverTarget is { } target && IsPointerOn(target)) return;
        tip.CloseOnce("the pointer left it");
    }

    private static void OnTargetActivatedByMouse(object sender, System.Windows.Input.MouseButtonEventArgs e)
        => OnTargetActivated(sender as FrameworkElement);

    private static void OnTargetActivatedByKey(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is System.Windows.Input.Key.Space or System.Windows.Input.Key.Enter)
            OnTargetActivated(sender as FrameworkElement);
    }

    /// <summary>
    /// The user has used the control, so its card goes at once — the pinned one as
    /// well as the hovering one — and a card still waiting on its delay never
    /// appears. A card pinned from some OTHER control is not this control's business
    /// and stays.
    /// </summary>
    private static void OnTargetActivated(FrameworkElement? element)
    {
        _showTimer?.Stop();
        _pendingTarget = null;
        StopLeaveTimer();
        _hoverTip?.CloseOnce("its control was used");
        if (element != null && ReferenceEquals(_pinnedTarget, element) && _pinnedTip is { IsEditing: false } pinned)
            pinned.CloseOnce("its control was used");
    }

    private static void OnTargetUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && ReferenceEquals(_hoverTarget, element))
            _hoverTip?.CloseOnce();
    }

    private static void StopLeaveTimer() => _leaveTimer?.Stop();

    private static void ShowFor(FrameworkElement target)
    {
        // One card at a time (D293), and a card being edited goes only by its own Save or
        // Cancel (D604): until then no other card comes.
        if (_pinnedTip is { IsEditing: true }) return;

        // Silenced only when the dialog this control belongs to has turned its own cards
        // off, or, for a control in no such dialog, when Z was pressed over one (D603).
        if (SwitchFor(target) is { HelpCardsHidden: true }) return;

        // A card of parts is put together now, so it says what its page and its window
        // say at this moment (the words may have been edited on another control's card).
        var makeParts = GetParts(target);
        if (makeParts != null) SetText(target, HelpCardPart.Text(makeParts()));
        else PutEditedWordsOn(target);

        string text = GetText(target);
        if (string.IsNullOrWhiteSpace(text)) return;

        string title = GetTitle(target);
        string key = GetSuppressionKey(target);
        if (string.IsNullOrWhiteSpace(key)) key = DeriveKey(title, GlossaryLinkedText.WithoutLinks(text));   // a link changes no word
        if (InfoDialogSuppression.IsSuppressed(key)) return;

        // ONE card at a time, one instance of it (D293). A pinned card IS the
        // standing card: hovering the control that raised it raises nothing
        // more — the card the hover asks for is already on screen. Hovering a
        // DIFFERENT help-bearing control replaces the pinned card with that
        // control's card, keeping the total at one.
        if (_pinnedTip != null)
        {
            if (ReferenceEquals(_pinnedTarget, target)) return;
            _pinnedTip.CloseOnce("another control's card replaced it");
        }

        _hoverTip?.CloseOnce("another control's card replaced it");

        string suppressionTitle = !string.IsNullOrWhiteSpace(title)
            ? title
            : GlossaryLinkedText.WithoutLinks(text) is { Length: > 48 } words ? words[..48] + "…"
            : GlossaryLinkedText.WithoutLinks(text);

        var tip = new HelpCardWindow(title, text, key, suppressionTitle)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Owner = Window.GetWindow(target),
            TraceName = !string.IsNullOrWhiteSpace(title) ? title
                : !string.IsNullOrWhiteSpace(target.Name) ? target.Name : "tip",
            // A control inside a popup (the piano roll's keypad) is drawn in a window
            // that stays above every ordinary window, so a card raised from it must stay
            // above too, or it opens underneath the popup (his report 2026-10-19).
            Topmost = IsInsidePopup(target),
        };

        _hoverTip = tip;
        _hoverTarget = target;

        // The card can be edited in place while the app runs (his order 2026-08-23):
        // a saved edit is written into the XAML that authors the tip by the card
        // itself, and put onto this control here, so the next hover shows the new
        // words without a rebuild. Offered only where the source folder is reachable.
        // A card of parts writes each edited part where that part is written, and is put
        // together again from its parts after a save.
        tip.CanEdit = HelpCardSource.IsAvailable && IsEditable(target);
        tip.MakeParts = makeParts;
        tip.EditSaved += (newTitle, newText) =>
        {
            SetTitle(target, newTitle);
            SetText(target, newText);
        };

        tip.Closed += (_, _) =>
        {
            if (ReferenceEquals(_hoverTip, tip)) { _hoverTip = null; _hoverTarget = null; }
            if (ReferenceEquals(_pinnedTip, tip)) { _pinnedTip = null; _pinnedTarget = null; }
        };
        tip.Pinned += (_, _) =>
        {
            // A pinned card stops being the hovering card and becomes THE pinned
            // one; the previous pinned card, if any, goes. The control it belongs
            // to is remembered so that using that control ends the card.
            if (ReferenceEquals(_hoverTip, tip)) { _hoverTip = null; _hoverTarget = null; }
            if (_pinnedTip != null && !ReferenceEquals(_pinnedTip, tip)) _pinnedTip.CloseOnce();
            _pinnedTip = tip;
            _pinnedTarget = target;
        };

        if (CardPlaceInTests is { } offScreen) (tip.Left, tip.Top) = (offScreen.X, offScreen.Y);
        tip.Show();
        if (CardPlaceInTests is null) tip.PlaceNear(target);
        tip.BeginFade(HelpCardWindow.InitialHoldSeconds);
        TraceLogger.LogInspectorEvent("HelpCard",
            $"{tip.TraceName}: shown at {tip.Left:F0},{tip.Top:F0} size {tip.ActualWidth:F0}x{tip.ActualHeight:F0}");
    }

    /// <summary>
    /// A card written in XAML carries the words the program was built with. When they have
    /// been edited since, on this control's card or on another's with the same words, the
    /// control takes the new ones.
    /// </summary>
    internal static void PutEditedWordsOn(FrameworkElement target)
    {
        if (HelpCardSource.EditedSinceTheBuild(GetTitle(target), GetText(target)) is not { } edited) return;
        SetTitle(target, edited.Title);
        SetText(target, edited.Text);
    }

    /// <summary>True when the element is drawn in a popup's own window rather than in an ordinary one.</summary>
    private static bool IsInsidePopup(Visual target)
    {
        try { return PresentationSource.FromVisual(target)?.RootVisual?.GetType().Name == "PopupRoot"; }
        catch { return false; }
    }

    /// <summary>
    /// A key derived from the tip's own words — FNV-1a over title and text, in hex.
    /// Stable across runs and machines, and it changes when the text is rewritten,
    /// which is the wanted behavior: reworded text is a tip the user has not read.
    /// </summary>
    private static string DeriveKey(string title, string text)
    {
        const ulong offset = 14695981039346656037;
        const ulong prime = 1099511628211;
        ulong hash = offset;
        foreach (char c in title + " " + text)
        {
            hash ^= c;
            hash *= prime;
        }
        return "tip:" + hash.ToString("x16");
    }
}
