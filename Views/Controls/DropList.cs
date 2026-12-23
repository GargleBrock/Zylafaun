using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// The house drop list (named by ruling D35, 2026-07-27; made the house standard
    /// by ruling D80, 2026-08-01). It is a combo box without the open/close chevron:
    /// a black display box showing the current selection — blank until something is
    /// selected — and a drop list of entries that highlight as the pointer passes
    /// over them.
    ///
    /// Behavior (D80; opening re-ruled by amendment 7, 2026-11-06):
    ///   • the list drops open on a CLICK on the display box, and on nothing else —
    ///     the pointer entering the box does nothing (his order 2026-11-06: "let's
    ///     change the behavior of the drop lists. Let's require a click to get them to
    ///     drop", returning to amendment 2 of 2026-08-01; amendment 4 of 2026-08-25 had
    ///     made it open the moment the pointer entered); a second click on the box
    ///     closes it again;
    ///   • it closes when the user SELECTS an entry (the selection becomes the
    ///     displayed value) or CLICKS OUTSIDE it (the displayed value is left
    ///     unchanged). The pointer leaving does NOT close it: the leave-close was
    ///     hover-open's companion and went with it — on 2026-08-01 he named it an
    ///     annoyance of its own ("slipping off long, narrow ones");
    ///   • the list has NO scroll bar and no height cap — it is as long as it needs
    ///     to be. His "for now" on that is explicit; do not cap it unasked;
    ///   • an entry that is a <see cref="DropListSubmenu"/> opens a submenu beside the
    ///     list when clicked, and is never itself selected (ruling D422).
    ///
    /// It derives from <see cref="ComboBox"/>, so it is a drop-in for a combo box:
    /// ItemsSource, SelectedItem, SelectedValue/SelectedValuePath, DisplayMemberPath,
    /// ItemTemplate and SelectionChanged all work as usual. The look is defined by the
    /// default style in Themes/Generic.xaml, which reaches every window with no
    /// per-dialog resource merge.
    ///
    /// There is no keyboard path, deliberately: the control takes no focus and is no
    /// tab stop, so a bare Enter can never act here. Selection is by click only.
    /// </summary>
    public class DropList : ComboBox
    {
        static DropList()
        {
            // Use the control template keyed to DropList in Themes/Generic.xaml.
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(DropList), new FrameworkPropertyMetadata(typeof(DropList)));
        }

        /// <summary>
        /// The rounding of the display box's four corners. It is a property rather
        /// than a fixed number in the template because the concatenating flavors
        /// square off the corners on the side they join — see
        /// <see cref="LeftEndDropList"/>, <see cref="CenterDropList"/> and
        /// <see cref="RightEndDropList"/>.
        /// </summary>
        public static readonly DependencyProperty CornerRadiusProperty =
            DependencyProperty.Register(
                nameof(CornerRadius), typeof(CornerRadius), typeof(DropList),
                new FrameworkPropertyMetadata(new CornerRadius(2),
                    FrameworkPropertyMetadataOptions.AffectsRender));

        /// <inheritdoc cref="CornerRadiusProperty"/>
        public CornerRadius CornerRadius
        {
            get => (CornerRadius)GetValue(CornerRadiusProperty);
            set => SetValue(CornerRadiusProperty, value);
        }

        /// <summary>
        /// Whether the display box draws its LEFT end line — the 1px vertical line in
        /// the highlight color that identifies the control as a drop list (his ruling
        /// 2026-08-24). True on the stand-alone; the concatenating flavors turn it off
        /// on the side they join, so a run shows the highlight only at its two outer
        /// ends and keeps ruling D87's one unbroken rectangle.
        /// </summary>
        public static readonly DependencyProperty ShowsLeftEndLineProperty =
            DependencyProperty.Register(
                nameof(ShowsLeftEndLine), typeof(bool), typeof(DropList),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <inheritdoc cref="ShowsLeftEndLineProperty"/>
        public bool ShowsLeftEndLine
        {
            get => (bool)GetValue(ShowsLeftEndLineProperty);
            set => SetValue(ShowsLeftEndLineProperty, value);
        }

        /// <summary>
        /// Whether the display box draws its RIGHT end line. See
        /// <see cref="ShowsLeftEndLineProperty"/>.
        /// </summary>
        public static readonly DependencyProperty ShowsRightEndLineProperty =
            DependencyProperty.Register(
                nameof(ShowsRightEndLine), typeof(bool), typeof(DropList),
                new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <inheritdoc cref="ShowsRightEndLineProperty"/>
        public bool ShowsRightEndLine
        {
            get => (bool)GetValue(ShowsRightEndLineProperty);
            set => SetValue(ShowsRightEndLineProperty, value);
        }

        /// <summary>The key of the entries' style in Themes/Generic.xaml. A drop list
        /// that sets an ItemContainerStyle of its own takes this as BasedOn, so its
        /// entries keep the house template.</summary>
        public static ComponentResourceKey EntryStyleKey { get; } =
            new(typeof(DropList), "DropListEntryStyle");

        /// <summary>
        /// The width that shows the longest of the names whole, from 100 to 260 pixels: the text has
        /// 4 pixels on each side, and the open list is exactly as wide as the box.
        /// </summary>
        public double WidthFor(System.Collections.Generic.IEnumerable<string> names)
        {
            double widest = 0;
            foreach (var name in names)
            {
                var text = new TextBlock { Text = name, FontSize = FontSize, FontFamily = FontFamily };
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                widest = Math.Max(widest, text.DesiredSize.Width);
            }
            return Math.Clamp(Math.Ceiling(widest) + 14, 100, 260);
        }

        /// <summary>True between a mouse release on an entry and the selection
        /// change it causes — see <see cref="SelectedItemChanged"/>.</summary>
        private bool _pickedFromList;

        /// <summary>Marks the release on an entry, held so it can be removed again
        /// when the entry is recycled.</summary>
        private readonly MouseButtonEventHandler _entryReleased;

        /// <summary>The pointer reaching an entry, held for the same reason.</summary>
        private readonly MouseEventHandler _entryEntered;

        public DropList()
        {
            Focusable = false;
            IsTabStop = false;
            _entryReleased = Entry_PreviewMouseLeftButtonUp;
            _entryEntered = Entry_MouseEnter;
        }

        private Popup? _popup;

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _popup = GetTemplateChild("PART_Popup") as Popup;
            UpdatePopupWidth();

            if (_submenuEntries != null)
            {
                _submenuEntries.PreviewMouseLeftButtonDown -= SubmenuEntries_PreviewMouseLeftButtonDown;
                _submenuEntries.PreviewMouseLeftButtonUp -= SubmenuEntries_PreviewMouseLeftButtonUp;
            }
            _submenuPopup = GetTemplateChild("PART_SubmenuPopup") as Popup;
            _submenuEntries = GetTemplateChild("PART_SubmenuEntries") as ItemsControl;
            if (_submenuEntries != null)
            {
                _submenuEntries.PreviewMouseLeftButtonDown += SubmenuEntries_PreviewMouseLeftButtonDown;
                _submenuEntries.PreviewMouseLeftButtonUp += SubmenuEntries_PreviewMouseLeftButtonUp;
            }
        }

        // ── Submenus (ruling D422, 2026-10-31) ──
        //
        // An entry whose item is a DropListSubmenu is never selected. A click on it
        // opens a second list to the right of the open list, its first entry level with
        // the clicked one; a second click on it closes that list again, and so does the
        // pointer moving onto another entry of the open list. A click on a submenu entry
        // closes both lists, leaves the selection as it was, and raises
        // SubmenuEntryPicked. The leave-watch counts the submenu as part of the open
        // list, so the pointer crossing into it does not roll the list up.

        private Popup? _submenuPopup;
        private ItemsControl? _submenuEntries;

        /// <summary>The entry whose submenu stands open, or null.</summary>
        private ComboBoxItem? _submenuOwner;

        /// <summary>The submenu standing open, or null.</summary>
        private DropListSubmenu? _openSubmenu;

        /// <summary>
        /// Raised when the user picks an entry in a submenu (see
        /// <see cref="DropListSubmenu"/>). It is raised after both lists have closed,
        /// so a handler may open a modal dialog.
        /// </summary>
        public event EventHandler<DropListSubmenuPickedEventArgs>? SubmenuEntryPicked;

        /// <summary>
        /// Raised when a click on a submenu entry is about to open its submenu. A handler
        /// that sets <see cref="DropListSubmenuOpeningEventArgs.Cancel"/> keeps it shut,
        /// and the list closes (D422 third amendment: the Mode list's Asset entry asks
        /// about a set-aside asset first). A handler that opens a modal window should
        /// open it later, once the list has closed.
        /// </summary>
        public event EventHandler<DropListSubmenuOpeningEventArgs>? SubmenuOpening;

        /// <summary>Set on an entry whose item is a <see cref="DropListSubmenu"/>; the
        /// entry template shows ▸ at its right end for it.</summary>
        public static readonly DependencyProperty OpensSubmenuProperty =
            DependencyProperty.RegisterAttached(
                "OpensSubmenu", typeof(bool), typeof(DropList), new FrameworkPropertyMetadata(false));

        public static bool GetOpensSubmenu(DependencyObject element) => (bool)element.GetValue(OpensSubmenuProperty);

        public static void SetOpensSubmenu(DependencyObject element, bool value) => element.SetValue(OpensSubmenuProperty, value);

        /// <summary>Set on the entry whose submenu stands open; the entry template keeps
        /// its highlight on while it is.</summary>
        public static readonly DependencyProperty IsSubmenuShownProperty =
            DependencyProperty.RegisterAttached(
                "IsSubmenuShown", typeof(bool), typeof(DropList), new FrameworkPropertyMetadata(false));

        public static bool GetIsSubmenuShown(DependencyObject element) => (bool)element.GetValue(IsSubmenuShownProperty);

        public static void SetIsSubmenuShown(DependencyObject element, bool value) => element.SetValue(IsSubmenuShownProperty, value);

        /// <summary>
        /// D80 amendment 9 (his choice 2026-11-25, "1, submenus": a list too long for the
        /// screen opens on groups, each opening its entries beside it). When true,
        /// the entries of the submenus ARE the list's values: a pick in a submenu becomes
        /// <see cref="PickedEntry"/>, which the closed box shows in place of the
        /// selection, and <see cref="SubmenuEntryPicked"/> is raised as always. The main
        /// list's entries are then only the groups. False (the default) keeps D422's
        /// behaviour: a submenu pick is an action and the selection stands.
        /// </summary>
        public static readonly DependencyProperty SubmenuPickIsValueProperty =
            DependencyProperty.Register(
                nameof(SubmenuPickIsValue), typeof(bool), typeof(DropList),
                new FrameworkPropertyMetadata(false));

        /// <inheritdoc cref="SubmenuPickIsValueProperty"/>
        public bool SubmenuPickIsValue
        {
            get => (bool)GetValue(SubmenuPickIsValueProperty);
            set => SetValue(SubmenuPickIsValueProperty, value);
        }

        /// <summary>
        /// The value of a list whose submenu picks are its values
        /// (<see cref="SubmenuPickIsValue"/>): the submenu entry last picked, or set by
        /// code; shown in the closed box by its ToString. Null shows an empty box.
        /// </summary>
        public static readonly DependencyProperty PickedEntryProperty =
            DependencyProperty.Register(
                nameof(PickedEntry), typeof(object), typeof(DropList),
                new FrameworkPropertyMetadata(null));

        /// <inheritdoc cref="PickedEntryProperty"/>
        public object? PickedEntry
        {
            get => GetValue(PickedEntryProperty);
            set => SetValue(PickedEntryProperty, value);
        }

        /// <summary>Whether a submenu stands open now.</summary>
        public bool IsSubmenuOpen => _submenuPopup?.IsOpen == true;

        /// <summary>The submenu's entry containers, for a caller that needs to find one
        /// on screen; null while no submenu has been opened.</summary>
        internal ItemsControl? SubmenuEntries => _submenuEntries;

        private void OpenSubmenu(ComboBoxItem owner, DropListSubmenu submenu)
        {
            if (_submenuPopup == null || _submenuEntries == null) return;

            CloseSubmenu();
            _submenuOwner = owner;
            _openSubmenu = submenu;
            SetIsSubmenuShown(owner, true);
            _submenuEntries.ItemsSource = submenu.Entries;
            _submenuPopup.PlacementTarget = owner;
            _submenuPopup.Placement = PlacementMode.Custom;
            _submenuPopup.CustomPopupPlacementCallback = PlaceSubmenuBesideEntry;
            _submenuPopup.HorizontalOffset = 0;
            _submenuPopup.VerticalOffset = 0;
            _submenuPopup.IsOpen = true;
        }

        /// <summary>
        /// Places the submenu to the RIGHT of its entry (D422 third amendment, his report
        /// 2026-11-01: it opened on the left). PlacementMode.Right is mirrored by WPF
        /// whenever Windows' "right-handed" menu setting is on
        /// (<see cref="SystemParameters.MenuDropAlignment"/>, true on his machine), so the
        /// placement is made here, where that setting does not reach. The entry's right
        /// edge is the open list's right border line, so the submenu's own left border
        /// lands on it and the two lists share one line; one pixel up puts the submenu's
        /// first entry level with the clicked one. Only when the right side has no room
        /// on the screen does the submenu open to the left. Device pixels, as in
        /// <see cref="PlaceNearAnchor"/>.
        /// </summary>
        private CustomPopupPlacement[] PlaceSubmenuBesideEntry(Size popupSize, Size targetSize, Point offset)
        {
            double up = VisualTreeHelper.GetDpi(this).DpiScaleY;
            return new[]
            {
                new CustomPopupPlacement(new Point(targetSize.Width, -up), PopupPrimaryAxis.Horizontal),
                new CustomPopupPlacement(new Point(-popupSize.Width, -up), PopupPrimaryAxis.Horizontal)
            };
        }

        /// <summary>
        /// Opens the list with <paramref name="submenu"/>'s own list standing open beside
        /// it, held until the pointer arrives as <see cref="OpenAndHoldUntilPointerArrives"/>
        /// holds it (D422 third amendment: after "Discard it" the Mode list comes back with
        /// the asset kinds showing). Raises no <see cref="SubmenuOpening"/>.
        /// </summary>
        public void OpenWithSubmenu(DropListSubmenu submenu)
        {
            if (!HasItems) return;

            _submenuRequestedByCode = true;
            OpenAndHoldUntilPointerArrives();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() =>
            {
                _submenuRequestedByCode = false;
                if (IsDropDownOpen && ItemContainerGenerator.ContainerFromItem(submenu) is ComboBoxItem owner)
                    OpenSubmenu(owner, submenu);
            }));
        }

        /// <summary>True while <see cref="OpenWithSubmenu"/> has opened the list and its
        /// submenu is still to come, so <see cref="OpenTheOnlyAvailableSubmenu"/> leaves
        /// the list to it.</summary>
        private bool _submenuRequestedByCode;

        /// <summary>
        /// D422 fifth amendment (his order 2026-11-11): when the list opens and the one
        /// entry that can be clicked is a submenu entry, its submenu opens with the list,
        /// as a click on that entry would open it (<see cref="SubmenuOpening"/> included).
        /// The piano roll's Mode list with no composition loaded is the case he named:
        /// Composition and Performance are greyed, so Asset is the only choice, and its
        /// asset kinds show at once. Greyed or hidden entries do not count; a list with two
        /// entries that can be clicked opens as before. Run once the open list's entries
        /// exist (Loaded priority after <see cref="OnDropDownOpened"/>).
        /// </summary>
        private void OpenTheOnlyAvailableSubmenu()
        {
            if (!IsDropDownOpen || _submenuOwner != null || _submenuRequestedByCode) return;

            ComboBoxItem? only = null;
            for (int i = 0; i < Items.Count; i++)
            {
                if (ItemContainerGenerator.ContainerFromIndex(i) is not ComboBoxItem entry) return;
                if (!entry.IsEnabled || entry.Visibility != Visibility.Visible) continue;
                if (only != null) return;
                only = entry;
            }

            if (only != null && ItemContainerGenerator.ItemFromContainer(only) is DropListSubmenu submenu)
                OpenSubmenuAsIfClicked(only, submenu);
        }

        private void CloseSubmenu()
        {
            if (_submenuOwner != null) SetIsSubmenuShown(_submenuOwner, false);
            _submenuOwner = null;
            _openSubmenu = null;
            if (_submenuPopup != null) _submenuPopup.IsOpen = false;
            if (_submenuEntries != null) _submenuEntries.ItemsSource = null;
        }

        /// <summary>A press on a submenu entry opens its submenu, or closes it when it
        /// already stands open. The entry is never selected.</summary>
        private void Entry_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not ComboBoxItem entry
                || ItemContainerGenerator.ItemFromContainer(entry) is not DropListSubmenu submenu)
                return;

            e.Handled = true;
            if (ReferenceEquals(_submenuOwner, entry))
            {
                CloseSubmenu();
                return;
            }

            OpenSubmenuAsIfClicked(entry, submenu);
        }

        /// <summary>What a click on a submenu entry does: <see cref="SubmenuOpening"/>
        /// first, then the submenu, or, when a handler cancels, both lists closed.</summary>
        private void OpenSubmenuAsIfClicked(ComboBoxItem entry, DropListSubmenu submenu)
        {
            var opening = new DropListSubmenuOpeningEventArgs(submenu);
            SubmenuOpening?.Invoke(this, opening);
            if (opening.Cancel)
            {
                CloseSubmenu();
                IsDropDownOpen = false;
                return;
            }
            OpenSubmenu(entry, submenu);
        }

        /// <summary>The release on an entry: on a submenu entry it is swallowed, so the
        /// entry is not selected; on any other entry it marks the pick (see
        /// <see cref="SelectedItemChanged"/>).</summary>
        private void Entry_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is ComboBoxItem entry
                && ItemContainerGenerator.ItemFromContainer(entry) is DropListSubmenu)
            {
                e.Handled = true;
                return;
            }
            _pickedFromList = true;
        }

        /// <summary>The pointer reaching another entry of the open list closes the
        /// submenu.</summary>
        private void Entry_MouseEnter(object sender, MouseEventArgs e)
        {
            if (_submenuOwner != null && !ReferenceEquals(sender, _submenuOwner))
                CloseSubmenu();
        }

        private void SubmenuEntries_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
            => e.Handled = true;

        private void SubmenuEntries_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_submenuEntries == null || _openSubmenu is not { } submenu
                || e.OriginalSource is not DependencyObject source)
                return;

            var container = ItemsControl.ContainerFromElement(_submenuEntries, source);
            if (container == null) return;
            object entry = _submenuEntries.ItemContainerGenerator.ItemFromContainer(container);
            if (entry == DependencyProperty.UnsetValue) return;
            // A greyed entry is listed to be seen, not picked: both lists stay open.
            if (entry is DropListGreyedEntry) return;

            PickSubmenuEntry(submenu, entry);
        }

        /// <summary>Closes both lists and reports the pick, once they have closed.</summary>
        private void PickSubmenuEntry(DropListSubmenu submenu, object entry)
        {
            CloseSubmenu();
            IsDropDownOpen = false;
            // D80 amendment 9: the pick is the list's value, shown at once.
            if (SubmenuPickIsValue) PickedEntry = entry;
            Dispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.Input,
                new Action(() => SubmenuEntryPicked?.Invoke(this, new DropListSubmenuPickedEventArgs(submenu, entry))));
        }

        private static readonly DependencyPropertyKey PopupWidthPropertyKey =
            DependencyProperty.RegisterReadOnly(
                nameof(PopupWidth), typeof(double), typeof(DropList),
                new FrameworkPropertyMetadata(double.NaN));

        /// <summary>
        /// The width the OPEN list is given: this control's own width, so the list
        /// stands exactly as wide as the display box (D80 amendment 5, 2026-08-25) —
        /// EXCEPT when the control has no width of its own, where it is
        /// <see cref="double.NaN"/> and the entries decide.
        /// <para>The exception is what a ZERO-SIZE anchor list needs. The keypad's
        /// palette list is 0 × 0, pinned at the pad's top-left corner and never drawn:
        /// it exists only to be opened at the pointer by <see cref="OpenNearPoint"/> on
        /// a right click. Binding its open list to that 0 width left the list 2 pixels
        /// wide — its two borders and nothing between — so the right click looked dead
        /// (his report 2026-08-29). Every drop list with a real width is unaffected and
        /// amendment 5 governs it exactly as before.</para>
        /// </summary>
        public static readonly DependencyProperty PopupWidthProperty =
            PopupWidthPropertyKey.DependencyProperty;

        /// <inheritdoc cref="PopupWidthProperty"/>
        public double PopupWidth => (double)GetValue(PopupWidthProperty);

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            UpdatePopupWidth();
        }

        private void UpdatePopupWidth()
            => SetValue(PopupWidthPropertyKey, ActualWidth > 0 ? ActualWidth : double.NaN);

        /// <summary>The point <see cref="OpenNearPoint"/> was last called with, read
        /// by <see cref="PlaceNearAnchor"/> while the list stays open this way.</summary>
        private Point _anchorPoint;

        /// <summary>How far below the anchor point the list's top edge sits.</summary>
        private const double AnchorGap = 4.0;

        /// <summary>
        /// Opens the list anchored to <paramref name="point"/> — a point in THIS
        /// control's own coordinate space, which need not lie inside its own
        /// bounds — instead of the ordinary position directly under the display
        /// box. The list is centered horizontally on the point and its top edge
        /// sits <see cref="AnchorGap"/> below it (his order 2026-08-09, on the
        /// keypad's shift-click: "opens up close beside the pointer and centered
        /// horizontally with the pointer"). The ordinary click-to-open placement
        /// under the box returns on close.
        /// </summary>
        public void OpenNearPoint(Point point)
        {
            if (!HasItems || _popup == null) return;

            _anchorPoint = point;
            _popup.PlacementTarget = this;
            _popup.CustomPopupPlacementCallback = PlaceNearAnchor;
            _popup.Placement = PlacementMode.Custom;
            IsDropDownOpen = true;
        }

        /// <summary>
        /// Places the open list centered on <see cref="_anchorPoint"/> and just below it.
        ///
        /// A trap worth the comment: this callback works in DEVICE pixels, not in the
        /// device-independent units the rest of WPF layout uses. Both the
        /// <paramref name="popupSize"/> handed in and the point handed back are scaled
        /// by the monitor's DPI factor, while <see cref="_anchorPoint"/> arrives from
        /// the caller in device-independent units — so it is converted here. Measured
        /// 2026-08-09 at a 2.25 scale factor: without the conversion the list landed
        /// 116 device pixels left of the pointer and 146 below it.
        /// </summary>
        private CustomPopupPlacement[] PlaceNearAnchor(Size popupSize, Size targetSize, Point offset)
        {
            var dpi = VisualTreeHelper.GetDpi(this);
            double anchorX = _anchorPoint.X * dpi.DpiScaleX;
            double anchorY = _anchorPoint.Y * dpi.DpiScaleY;

            return new[]
            {
                new CustomPopupPlacement(
                    new Point(anchorX - popupSize.Width / 2.0, anchorY + AnchorGap * dpi.DpiScaleY),
                    PopupPrimaryAxis.None)
            };
        }

        /// <summary>
        /// Raised after the user picks an entry from the open list — and only then.
        /// A programmatic assignment to SelectedItem (restoring a saved value, say)
        /// does not raise it, which the stock SelectionChanged cannot distinguish.
        /// </summary>
        public event EventHandler? SelectedItemChanged;

        // ── Opening (D80 amendment 7, 2026-11-06) ──
        //
        // The list opens on a CLICK on the display box (the template's ClickSurface
        // toggle) and on nothing else: the pointer entering the box does nothing. It
        // closes on a pick, on a click outside, or on a second click on the box. From
        // 2026-08-25 to 2026-11-06 (amendment 4) the pointer's entry opened it and a
        // repeating timer rolled it up when the pointer stood off both the box and the
        // open list; both went at his order to require a click, the leave-close being
        // hover-open's companion and, on 2026-08-01, an annoyance of its own.

        /// <summary>
        /// Opens the list from code, without a click on the display box, where something
        /// other than the box should raise it: the Composition Initialization dialog's
        /// Idiom ID buttons open the Idiom list this way when no idiom has been chosen yet
        /// (ruling D267). The name is from the hover-open days (D80 amendment 4), when a
        /// list opened this way had to be held open until the pointer reached it; since
        /// amendment 7 nothing but a pick, a click outside or a click on the box closes a
        /// list, so it simply opens.
        /// </summary>
        public void OpenAndHoldUntilPointerArrives()
        {
            if (!HasItems || IsDropDownOpen) return;
            IsDropDownOpen = true;
        }

        /// <summary>The open list is measured as it opens (D80 amendment 5); when its one
        /// entry that can be clicked is a submenu entry, that submenu opens with it (D422
        /// fifth amendment).</summary>
        protected override void OnDropDownOpened(EventArgs e)
        {
            base.OnDropDownOpened(e);
            UpdatePopupWidth();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(OpenTheOnlyAvailableSubmenu));
        }

        /// <summary>
        /// Marks each entry so a release on it is seen BEFORE the entry turns that
        /// release into a selection: the mark is read by OnSelectionChanged to tell
        /// a user pick from a programmatic assignment. The mark goes on the entry
        /// itself, not on this control — the drop list lives in a popup, whose
        /// event route does not carry mouse events back into the control (measured
        /// 2026-08-01: a release routed from an entry never reaches the DropList).
        /// The tunneling PREVIEW event is used because the entry's own class
        /// handler acts on the bubbling one.
        /// </summary>
        protected override void PrepareContainerForItemOverride(DependencyObject element, object item)
        {
            base.PrepareContainerForItemOverride(element, item);

            if (element is ComboBoxItem entry)
            {
                entry.RemoveHandler(PreviewMouseLeftButtonUpEvent, _entryReleased);
                entry.AddHandler(PreviewMouseLeftButtonUpEvent, _entryReleased, handledEventsToo: true);
                entry.PreviewMouseLeftButtonDown -= Entry_PreviewMouseLeftButtonDown;
                entry.PreviewMouseLeftButtonDown += Entry_PreviewMouseLeftButtonDown;
                // handledEventsToo: the entry's own class handler marks MouseEnter
                // handled before any instance handler would see it.
                entry.RemoveHandler(MouseEnterEvent, _entryEntered);
                entry.AddHandler(MouseEnterEvent, _entryEntered, handledEventsToo: true);
                SetOpensSubmenu(entry, item is DropListSubmenu);
            }
        }

        protected override void ClearContainerForItemOverride(DependencyObject element, object item)
        {
            if (element is ComboBoxItem entry)
            {
                entry.RemoveHandler(PreviewMouseLeftButtonUpEvent, _entryReleased);
                entry.PreviewMouseLeftButtonDown -= Entry_PreviewMouseLeftButtonDown;
                entry.RemoveHandler(MouseEnterEvent, _entryEntered);
                if (ReferenceEquals(entry, _submenuOwner)) CloseSubmenu();
            }

            base.ClearContainerForItemOverride(element, item);
        }

        protected override void OnSelectionChanged(SelectionChangedEventArgs e)
        {
            base.OnSelectionChanged(e);

            if (!_pickedFromList)
                return;

            _pickedFromList = false;
            SelectedItemChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Clears the entry-release mark, so a release that closed the list
        /// without selecting anything (a click outside) cannot be read as a pick by
        /// some later programmatic assignment. An <see cref="OpenNearPoint"/>
        /// placement is also given up here, so the NEXT ordinary click on the display
        /// box drops the list under the box as it always has.</summary>
        protected override void OnDropDownClosed(EventArgs e)
        {
            base.OnDropDownClosed(e);

            _pickedFromList = false;
            CloseSubmenu();

            if (_popup != null && _popup.Placement == PlacementMode.Custom)
            {
                _popup.CustomPopupPlacementCallback = null;
                _popup.Placement = PlacementMode.Bottom;
            }
        }
    }

    // ── The concatenating flavors (ruling D87, 2026-08-01) ────────────────────
    //
    // Three drop lists meant to stand side by side and read as ONE unbroken
    // rectangle. Each drops the border edge on the side it joins, so a run of
    // them carries a single outline around the whole run and no vertical line
    // between neighbors — and squares off the corners on that side, so the
    // black plates meet flush instead of curving away from the junction.
    //
    //     [ LeftEndDropList | CenterDropList | RightEndDropList ]
    //      └─ border: left, top, bottom      └─ border: right, top, bottom
    //                       └─ border: top and bottom only
    //
    // Behavior is the base DropList's, unchanged: click to open, close on a
    // pick or a click outside. The plain DropList remains the STAND-ALONE
    // flavor, with its border and rounding all the way around.
    // Put them in a horizontal StackPanel with NO spacing between them; give
    // each its own width, at least 8px wider than its longest entry.

    /// <summary>The LEFT END of a concatenated run of drop lists: no border on its
    /// right side, square right corners.</summary>
    public class LeftEndDropList : DropList
    {
        static LeftEndDropList()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(LeftEndDropList), new FrameworkPropertyMetadata(typeof(LeftEndDropList)));
        }
    }

    /// <summary>A MIDDLE member of a concatenated run of drop lists: no border on
    /// either end, square corners on both ends. Any number may stand in a row.</summary>
    public class CenterDropList : DropList
    {
        static CenterDropList()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(CenterDropList), new FrameworkPropertyMetadata(typeof(CenterDropList)));
        }
    }

    /// <summary>The RIGHT END of a concatenated run of drop lists: no border on its
    /// left side, square left corners.</summary>
    public class RightEndDropList : DropList
    {
        static RightEndDropList()
        {
            DefaultStyleKeyProperty.OverrideMetadata(
                typeof(RightEndDropList), new FrameworkPropertyMetadata(typeof(RightEndDropList)));
        }
    }
}
