using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A collapsible control bar. The bar itself is a black strip that fills the width
    /// of its host, carries a single light-grey border along its top edge, an open/close
    /// chevron at its far left, and its title centered. Clicking the bar flips the
    /// chevron and rolls a drawer down (or up) that hosts an assigned user control,
    /// centered within the drawer.
    ///
    /// The caller assigns the hosted control via <see cref="DrawerContent"/> and is
    /// responsible for supplying one that fits the available width.
    ///
    /// Every bar carries a "?" help button at its far right — it is not optional.
    /// The bar must declare a <see cref="HelpTopic"/>; clicking "?" shows that topic
    /// followed by the drawer's control explanations, assembled live from the
    /// elements' <see cref="Help.ElementExplanation"/> attached properties
    /// (see <see cref="Help.HelpService.ShowForDrawer"/>).
    /// </summary>
    public partial class DropdownBar : UserControl
    {
        private static readonly TimeSpan OpenDuration = TimeSpan.FromMilliseconds(180);
        private static readonly TimeSpan CloseDuration = TimeSpan.FromMilliseconds(160);

        public DropdownBar()
        {
            InitializeComponent();
            UpdateTitleInlines();
        }

        /// <summary>Text shown centered on the bar.</summary>
        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(DropdownBar),
                new PropertyMetadata(string.Empty, OnTitleTextChanged));

        /// <summary>
        /// A word to show in the house highlight color wherever it occurs in the
        /// title (case-insensitive), e.g. "Idiom" on the idiom-related bars of the
        /// Composition Initialization dialog. Empty = the whole title in the
        /// normal title color.
        /// </summary>
        public string TitleHighlightWord
        {
            get => (string)GetValue(TitleHighlightWordProperty);
            set => SetValue(TitleHighlightWordProperty, value);
        }

        public static readonly DependencyProperty TitleHighlightWordProperty =
            DependencyProperty.Register(nameof(TitleHighlightWord), typeof(string), typeof(DropdownBar),
                new PropertyMetadata(string.Empty, OnTitleTextChanged));

        private static void OnTitleTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var bar = (DropdownBar)d;
            if (e.Property == TitleProperty && !bar._settingTitleParts) bar._coloredPart = null;
            bar.UpdateTitleInlines();
        }

        // The stretch of the title SetTitle drew in a color of its own; null when there is none.
        private (int Start, int Length, Brush Brush)? _coloredPart;
        private bool _settingTitleParts;

        /// <summary>
        /// Sets the title in three parts, the middle one in <paramref name="brush"/>: the name of
        /// what the bar is standing on, wherever else in the title the same words occur.
        /// <see cref="Title"/> reads the three joined; setting it directly ends the coloring.
        /// </summary>
        public void SetTitle(string before, string colored, string after, Brush brush)
        {
            _coloredPart = colored.Length == 0 ? null : (before.Length, colored.Length, brush);
            _settingTitleParts = true;
            try { Title = before + colored + after; }
            finally { _settingTitleParts = false; }
            UpdateTitleInlines();   // the same words may have been split elsewhere
        }

        /// <summary>
        /// Writes the title into PART_Title, giving every occurrence of
        /// <see cref="TitleHighlightWord"/> the house highlight color.
        /// </summary>
        private void UpdateTitleInlines()
        {
            var inlines = PART_Title.Inlines;
            inlines.Clear();
            string title = Title ?? string.Empty;
            string word = TitleHighlightWord ?? string.Empty;

            if (_coloredPart is { } part && part.Start + part.Length <= title.Length)
            {
                inlines.Add(new System.Windows.Documents.Run(title.Substring(0, part.Start)));
                inlines.Add(new System.Windows.Documents.Run(title.Substring(part.Start, part.Length)) { Foreground = part.Brush });
                inlines.Add(new System.Windows.Documents.Run(title.Substring(part.Start + part.Length)));
                return;
            }

            if (word.Length == 0)
            {
                inlines.Add(new System.Windows.Documents.Run(title));
                return;
            }

            int at = 0;
            while (at < title.Length)
            {
                int hit = title.IndexOf(word, at, StringComparison.OrdinalIgnoreCase);
                if (hit < 0)
                {
                    inlines.Add(new System.Windows.Documents.Run(title.Substring(at)));
                    break;
                }
                if (hit > at)
                    inlines.Add(new System.Windows.Documents.Run(title.Substring(at, hit - at)));
                inlines.Add(new System.Windows.Documents.Run(title.Substring(hit, word.Length))
                {
                    Foreground = TitleHighlightBrush
                });
                at = hit + word.Length;
            }
        }

        /// <summary>
        /// Optional glyph character(s) shown just left of the title (e.g. the clef
        /// of the channel a bar is initializing). Empty = no glyph, title exactly
        /// as before.
        /// </summary>
        public string TitleGlyph
        {
            get => (string)GetValue(TitleGlyphProperty);
            set => SetValue(TitleGlyphProperty, value);
        }

        public static readonly DependencyProperty TitleGlyphProperty =
            DependencyProperty.Register(nameof(TitleGlyph), typeof(string), typeof(DropdownBar),
                new PropertyMetadata(string.Empty));

        /// <summary>The user control hosted in the drawer, centered when revealed.</summary>
        public object DrawerContent
        {
            get => GetValue(DrawerContentProperty);
            set => SetValue(DrawerContentProperty, value);
        }

        public static readonly DependencyProperty DrawerContentProperty =
            DependencyProperty.Register(nameof(DrawerContent), typeof(object), typeof(DropdownBar),
                new PropertyMetadata(null));

        /// <summary>
        /// Horizontal placement of the hosted control within the drawer. Center by
        /// default (the original behavior); set Stretch for full-width content such
        /// as the Diatonic Modal Monophony Studio drawers.
        /// </summary>
        public HorizontalAlignment DrawerContentAlignment
        {
            get => (HorizontalAlignment)GetValue(DrawerContentAlignmentProperty);
            set => SetValue(DrawerContentAlignmentProperty, value);
        }

        public static readonly DependencyProperty DrawerContentAlignmentProperty =
            DependencyProperty.Register(nameof(DrawerContentAlignment), typeof(HorizontalAlignment), typeof(DropdownBar),
                new PropertyMetadata(HorizontalAlignment.Center));

        /// <summary>
        /// Background of the drawer surface. Default is the original near-black;
        /// a window whose drawers carry black controls sets a lighter gray so
        /// those controls stand out (Counterpoint Agent Studio, 2026-07-09).
        /// </summary>
        public System.Windows.Media.Brush DrawerBackground
        {
            get => (System.Windows.Media.Brush)GetValue(DrawerBackgroundProperty);
            set => SetValue(DrawerBackgroundProperty, value);
        }

        public static readonly DependencyProperty DrawerBackgroundProperty =
            DependencyProperty.Register(nameof(DrawerBackground), typeof(System.Windows.Media.Brush), typeof(DropdownBar),
                new PropertyMetadata(new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(0x1E, 0x1E, 0x1E))));

        /// <summary>
        /// The bar's own top and bottom margin in pixels (left and right stay 0 —
        /// the strip touches both sides of its window, D7). Default 2 — the house
        /// stacking margin of D8 as amended 2026-09-04 (second amendment: the gap
        /// between stacked bars "should be 4 pixels, as it should be standard"),
        /// so two stacked closed bars sit 4 pixels apart. It was 1 (2-pixel gaps)
        /// from the 2026-08-23 first amendment until then. Hosts add no margin of
        /// their own to a bar; a host may set this per bar if one ever needs
        /// another value.
        /// </summary>
        public double StackingMargin
        {
            get => (double)GetValue(StackingMarginProperty);
            set => SetValue(StackingMarginProperty, value);
        }

        public static readonly DependencyProperty StackingMarginProperty =
            DependencyProperty.Register(nameof(StackingMargin), typeof(double), typeof(DropdownBar),
                new PropertyMetadata(2.0, OnStackingMarginChanged));

        private static void OnStackingMarginChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var bar = (DropdownBar)d;
            double m = Math.Max(0.0, (double)e.NewValue);
            if (bar.PART_Root != null)
                bar.PART_Root.Margin = new Thickness(0, m, 0, m);
        }

        /// <summary>
        /// Tooltip text for the "?" help button. Defaults to the standard
        /// explanation shared with the DialogLite chrome help buttons.
        /// </summary>
        public string HelpButtonToolTipText
        {
            get => (string)GetValue(HelpButtonToolTipTextProperty);
            set => SetValue(HelpButtonToolTipTextProperty, value);
        }

        public static readonly DependencyProperty HelpButtonToolTipTextProperty =
            DependencyProperty.Register(nameof(HelpButtonToolTipText), typeof(string), typeof(DropdownBar),
                new PropertyMetadata(Dialogs.DialogLiteWindow.HelpButtonTooltip));

        /// <summary>
        /// Required help-topic key: the file name (no extension) of a markdown file
        /// under Help/Content. Clicking "?" shows that topic followed by the drawer's
        /// assembled control explanations. Declared in XAML on every bar; the
        /// HelpCoverageTests fail on a bar without one.
        /// </summary>
        public string HelpTopic
        {
            get => (string)GetValue(HelpTopicProperty);
            set => SetValue(HelpTopicProperty, value);
        }

        public static readonly DependencyProperty HelpTopicProperty =
            DependencyProperty.Register(nameof(HelpTopic), typeof(string), typeof(DropdownBar),
                new PropertyMetadata(string.Empty));

        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            HelpService.ShowForDrawer(this, Window.GetWindow(this));
        }

        /// <summary>Whether the drawer is currently rolled open.</summary>
        public bool IsOpen
        {
            get => (bool)GetValue(IsOpenProperty);
            set => SetValue(IsOpenProperty, value);
        }

        public static readonly DependencyProperty IsOpenProperty =
            DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(DropdownBar),
                new PropertyMetadata(false, OnIsOpenChanged));

        private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var bar = (DropdownBar)d;
            // Only animate once the control is loaded; before that just settle the
            // collapsed/expanded state without motion.
            bar.SetDrawerState((bool)e.NewValue, animate: bar.IsLoaded);
        }

        /// <summary>
        /// Raised once the drawer has finished rolling closed — the chevron has rolled
        /// up and the close animation completed. A host can use this to remove the bar
        /// from view after it has closed.
        /// </summary>
        public event EventHandler? Closed;

        /// <summary>
        /// Whether the bar can be opened. True by default. When false the bar stays
        /// present but its twirly chevron grays and clicking the bar does nothing —
        /// used to show a bar that is not yet ready to act on (e.g. before its
        /// inputs are chosen). The "?" help button, if shown, stays live. A bar set
        /// non-actionable while open rolls itself closed.
        /// </summary>
        public bool IsActionable
        {
            get => (bool)GetValue(IsActionableProperty);
            set => SetValue(IsActionableProperty, value);
        }

        public static readonly DependencyProperty IsActionableProperty =
            DependencyProperty.Register(nameof(IsActionable), typeof(bool), typeof(DropdownBar),
                new PropertyMetadata(true, OnIsActionableChanged));

        private static readonly Brush ChevronActiveBrush = CreateFrozenBrush(0xDD, 0xDD, 0xDD);
        private static readonly Brush ChevronInactiveBrush = CreateFrozenBrush(0x5A, 0x5A, 0x5A);
        // The house highlight (cyan), for the title word TitleHighlightWord names.
        private static readonly Brush TitleHighlightBrush = CreateFrozenBrush(0x1D, 0xDD, 0xE0);

        private static Brush CreateFrozenBrush(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private static void OnIsActionableChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var bar = (DropdownBar)d;
            bool actionable = (bool)e.NewValue;
            bar.PART_Chevron.Stroke = actionable ? ChevronActiveBrush : ChevronInactiveBrush;
            bar.PART_Bar.Cursor = actionable ? Cursors.Hand : Cursors.Arrow;
            // A bar turned non-actionable while open can no longer be clicked shut,
            // so roll it closed here.
            if (!actionable && bar.IsOpen) bar.IsOpen = false;
        }

        private void Bar_Click(object sender, RoutedEventArgs e)
        {
            if (!IsActionable) return;
            IsOpen = !IsOpen;
        }

        /// <summary>
        /// Rolls the drawer to its open or closed state and flips the chevron.
        /// </summary>
        private void SetDrawerState(bool open, bool animate)
        {
            double chevronAngle = open ? 180 : 0;

            if (open)
            {
                double target = MeasureDrawerContentHeight();
                if (animate)
                {
                    // Explicit From: the drawer's BASE Height is NaN once a
                    // previous open released it to Auto, and a To-only
                    // animation replacing another mid-flight can then find no
                    // origin — an AnimationException ("default origin value of
                    // 'NaN'") that kills the app (found 2026-07-10 by the
                    // offscreen harness toggling a bar closed and open in one
                    // frame). ActualHeight is always a real number.
                    var anim = new DoubleAnimation(PART_Drawer.ActualHeight, target, OpenDuration)
                    {
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                    };
                    // Release the fixed height back to Auto once open, so the hosted
                    // control can grow/shrink freely afterward.
                    anim.Completed += (_, __) =>
                    {
                        if (IsOpen)
                        {
                            PART_Drawer.BeginAnimation(HeightProperty, null);
                            PART_Drawer.Height = double.NaN;
                        }
                    };
                    PART_Drawer.BeginAnimation(HeightProperty, anim);
                }
                else
                {
                    PART_Drawer.BeginAnimation(HeightProperty, null);
                    PART_Drawer.Height = double.NaN;
                }
            }
            else
            {
                if (animate)
                {
                    double from = PART_Drawer.ActualHeight;
                    var anim = new DoubleAnimation(from, 0, CloseDuration)
                    {
                        EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn }
                    };
                    // Announce the finished close so a host can act on it (e.g. hide the
                    // bar). Guard on !IsOpen so a re-open mid-animation cancels it.
                    anim.Completed += (_, __) =>
                    {
                        if (!IsOpen) Closed?.Invoke(this, EventArgs.Empty);
                    };
                    PART_Drawer.BeginAnimation(HeightProperty, anim);
                }
                else
                {
                    PART_Drawer.BeginAnimation(HeightProperty, null);
                    PART_Drawer.Height = 0;
                }
            }

            if (animate)
            {
                PART_ChevronRotate.BeginAnimation(RotateTransform.AngleProperty,
                    new DoubleAnimation(chevronAngle, OpenDuration));
            }
            else
            {
                PART_ChevronRotate.BeginAnimation(RotateTransform.AngleProperty, null);
                PART_ChevronRotate.Angle = chevronAngle;
            }
        }

        /// <summary>Natural height of the hosted content at the current drawer width.</summary>
        private double MeasureDrawerContentHeight()
        {
            double width = PART_Drawer.ActualWidth > 0 ? PART_Drawer.ActualWidth : ActualWidth;
            PART_Content.Measure(new Size(
                width > 0 ? width : double.PositiveInfinity,
                double.PositiveInfinity));
            return PART_Content.DesiredSize.Height;
        }
    }
}
