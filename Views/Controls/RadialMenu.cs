using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zylafaun.Views.Controls
{
    /// <summary>One option of a <see cref="RadialMenu"/>.</summary>
    public sealed class RadialMenuItem
    {
        /// <summary>The large text in the option's circle (for the keypad's modes, the letter).</summary>
        public string Header { get; init; } = string.Empty;

        /// <summary>The header's size; null for the large size a single letter takes. A word
        /// header (the drop list's entries) takes a smaller one and wraps inside its circle.</summary>
        public double? HeaderFontSize { get; init; }

        /// <summary>The small text under it (the mode's name).</summary>
        public string Caption { get; init; } = string.Empty;

        /// <summary>Drawn lit (teal), as the keypad's title bar lights the mode showing.</summary>
        public bool IsCurrent { get; init; }

        /// <summary>A key that picks this option while the menu is open; none when null.</summary>
        public Key? AccessKey { get; init; }

        /// <summary>Run when the option is picked, after the menu has closed.</summary>
        public Action? Picked { get; init; }
    }

    /// <summary>
    /// D541 (his order 2026-11-22): "a circular pop up menu, the type where, when you open them
    /// the options are displayed around the clicked point, so the user can click any one of
    /// them, moving the same distance." The options stand on one circle round the centre
    /// point, evenly spaced, the first at the top and the rest clockwise, each the same
    /// distance from the centre. A click on an option picks it; Escape, the key that opened
    /// the menu, a click on the menu's dark ground or centre, or a click anywhere else closes
    /// it with nothing picked. While it is open each option's access key picks it.
    /// <para>House look, the session's choice: a dark disc (see-through since D541's fourth
    /// amendment, <see cref="GroundAlpha"/>), each option a black circle with a
    /// grey edge and white text, the lit option's edge and letter teal, the option under the
    /// pointer edged white. Opens at once, with no animation. A menu that would cross the edge
    /// of the screen is moved inside it, the options keeping their places round its own
    /// centre.</para>
    /// </summary>
    public sealed class RadialMenu : Window
    {
        /// <summary>Distance from the centre to each option's centre, in WPF units.</summary>
        internal const double RingRadius = 84;

        /// <summary>Each option's diameter, in WPF units.</summary>
        internal const double OptionDiameter = 66;

        private const double GroundMargin = 6;
        private const double WindowMargin = 4;

        internal static readonly Color LitColor = Color.FromRgb(0x1D, 0xDD, 0xE0);
        private static readonly Brush LitBrush = Frozen(new SolidColorBrush(LitColor));
        private static readonly Brush OptionFill = Frozen(new SolidColorBrush(Colors.Black));
        private static readonly Brush OptionHoverFill = Frozen(new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2A)));
        private static readonly Brush OptionEdge = Frozen(new SolidColorBrush(Color.FromRgb(0x80, 0x80, 0x80)));
        /// <summary>
        /// The dark disc's cover, as alpha. D541 fourth amendment (his order 2026-11-24: "Make the
        /// background of the encompassing circle that holds the menu items much more
        /// transparent"): 0x55, a third covered, from 0xF0 (nearly solid) — the session's
        /// figure. The options' circles stay solid black, so their words read as before.
        /// </summary>
        internal const byte GroundAlpha = 0x55;

        private static readonly Brush GroundFill = Frozen(new SolidColorBrush(Color.FromArgb(GroundAlpha, 0x20, 0x20, 0x20)));
        private static readonly Brush GroundEdge = Frozen(new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A)));
        private static readonly Brush CaptionBrush = Frozen(new SolidColorBrush(Color.FromRgb(0xC8, 0xC8, 0xC8)));

        private readonly IReadOnlyList<RadialMenuItem> _items;
        private readonly Key? _closeKey;
        private readonly Key? _switchKey;
        private readonly Action? _switchTo;
        private RadialMenuItem? _picked;
        private bool _switching;
        private bool _closing;

        /// <summary>The menu on screen, if any; one at a time.</summary>
        public static RadialMenu? Current { get; private set; }

        /// <summary>The options' circles, in the order of the items (for tests).</summary>
        internal IReadOnlyList<Border> OptionCircles { get; }

        /// <summary>Side of the square window, in WPF units.</summary>
        internal static double Side => 2 * (RingRadius + OptionDiameter / 2 + GroundMargin + WindowMargin);

        /// <param name="switchKey">D541 fourth amendment: a key that closes this menu with nothing
        /// picked and then runs <paramref name="switchTo"/> — in the piano roll, J on the L menu
        /// opens the J menu in its place, and L on the J menu the L menu.</param>
        internal RadialMenu(IReadOnlyList<RadialMenuItem> items, Key? closeKey,
            Key? switchKey = null, Action? switchTo = null)
        {
            _items = items;
            _closeKey = closeKey;
            _switchKey = switchKey;
            _switchTo = switchTo;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = Side;
            Height = Side;
            Title = "Menu";

            double c = Side / 2;
            var canvas = new Canvas { Width = Side, Height = Side };

            double groundRadius = RingRadius + OptionDiameter / 2 + GroundMargin;
            var ground = new Ellipse
            {
                Width = 2 * groundRadius,
                Height = 2 * groundRadius,
                Fill = GroundFill,
                Stroke = GroundEdge,
                StrokeThickness = 1
            };
            Canvas.SetLeft(ground, c - groundRadius);
            Canvas.SetTop(ground, c - groundRadius);
            ground.MouseLeftButtonUp += (_, __) => CloseWithoutPick();
            canvas.Children.Add(ground);

            // The centre: the point the menu was opened on.
            var centre = new Ellipse { Width = 8, Height = 8, Fill = OptionEdge };
            Canvas.SetLeft(centre, c - 4);
            Canvas.SetTop(centre, c - 4);
            centre.MouseLeftButtonUp += (_, __) => CloseWithoutPick();
            canvas.Children.Add(centre);

            var circles = new List<Border>();
            var centres = OptionCentres(items.Count, RingRadius);
            for (int i = 0; i < items.Count; i++)
            {
                var circle = BuildOption(items[i]);
                Canvas.SetLeft(circle, c + centres[i].X - OptionDiameter / 2);
                Canvas.SetTop(circle, c + centres[i].Y - OptionDiameter / 2);
                canvas.Children.Add(circle);
                circles.Add(circle);
            }
            OptionCircles = circles;

            Content = canvas;
            PreviewKeyDown += OnPreviewKeyDown;
            // A click anywhere else takes the activation away: the menu goes, nothing picked.
            // Closed after the deactivation has finished, not inside it.
            Deactivated += (_, __) => Dispatcher.BeginInvoke(new Action(CloseWithoutPick));
            Closed += (_, __) =>
            {
                if (ReferenceEquals(Current, this)) Current = null;
                var picked = _picked;
                _picked = null;
                try { picked?.Picked?.Invoke(); } catch { }
                // The other menu opens once this window is fully gone, so the activation
                // Windows hands back to the owner on the close cannot shut the new one.
                if (_switching && _switchTo is { } switchTo)
                {
                    _switching = false;
                    Dispatcher.BeginInvoke(new Action(() => { try { switchTo(); } catch { } }));
                }
            };
        }

        /// <summary>
        /// The centre of each of <paramref name="count"/> options relative to the menu's centre:
        /// on one circle of <paramref name="radius"/>, evenly spaced, the first straight above the
        /// centre and the rest clockwise (y grows downward, as on screen).
        /// </summary>
        internal static Point[] OptionCentres(int count, double radius)
        {
            var points = new Point[Math.Max(0, count)];
            for (int i = 0; i < points.Length; i++)
            {
                double angle = -Math.PI / 2 + i * 2 * Math.PI / points.Length;
                points[i] = new Point(radius * Math.Cos(angle), radius * Math.Sin(angle));
            }
            return points;
        }

        /// <summary>
        /// Opens the menu centred on <paramref name="centre"/>, a screen point in physical pixels.
        /// Any menu already open is closed first, with nothing picked.
        /// </summary>
        internal static RadialMenu ShowAt(Window owner, NearInvocationPlacement.POINT centre,
            IReadOnlyList<RadialMenuItem> items, Key? closeKey = null,
            Key? switchKey = null, Action? switchTo = null)
        {
            Current?.CloseWithoutPick();
            var menu = new RadialMenu(items, closeKey, switchKey, switchTo);
            try { menu.Owner = owner; } catch { }

            // Physical pixels to WPF units by the owner's own transform (the program is
            // system-DPI-aware, so one scale is exact on every monitor), then kept inside the
            // working area of the monitor holding the point.
            double scaleX = 1, scaleY = 1;
            var source = PresentationSource.FromVisual(owner);
            if (source?.CompositionTarget != null)
            {
                scaleX = source.CompositionTarget.TransformToDevice.M11;
                scaleY = source.CompositionTarget.TransformToDevice.M22;
            }
            if (scaleX <= 0) scaleX = 1;
            if (scaleY <= 0) scaleY = 1;
            double left = centre.X / scaleX - Side / 2;
            double top = centre.Y / scaleY - Side / 2;
            var area = MonitorWorkArea.ForPhysicalPoint(centre, owner);
            left = Math.Max(area.Left, Math.Min(left, area.Right - Side));
            top = Math.Max(area.Top, Math.Min(top, area.Bottom - Side));
            menu.Left = left;
            menu.Top = top;

            Current = menu;
            menu.Show();
            menu.Activate();
            return menu;
        }

        /// <summary>Picks <paramref name="item"/>: the menu closes, then its action runs.</summary>
        internal void Pick(RadialMenuItem item)
        {
            if (_closing) return;
            _picked = item;
            _closing = true;
            Close();
        }

        /// <summary>D541 fourth amendment: closes this menu with nothing picked and opens the
        /// other one (its switch key's action) after it has gone.</summary>
        internal void SwitchToOther()
        {
            if (_closing || _switchTo == null) return;
            _switching = true;
            CloseWithoutPick();
        }

        /// <summary>Closes the menu with nothing picked.</summary>
        internal void CloseWithoutPick()
        {
            if (_closing) return;
            _closing = true;
            try { Close(); } catch { }
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (HandleKey(e.Key)) e.Handled = true;
        }

        /// <summary>A key pressed while the menu is open; returns whether it was taken.</summary>
        internal bool HandleKey(Key key)
        {
            if (key == Key.Escape || (_closeKey != null && key == _closeKey))
            {
                CloseWithoutPick();
                return true;
            }
            if (_switchKey != null && key == _switchKey && _switchTo != null)
            {
                SwitchToOther();
                return true;
            }
            var item = _items.FirstOrDefault(i => i.AccessKey == key);
            if (item == null) return false;
            Pick(item);
            return true;
        }

        private Border BuildOption(RadialMenuItem item)
        {
            var header = new TextBlock
            {
                Text = item.Header,
                FontSize = item.HeaderFontSize ?? 18,
                FontWeight = item.HeaderFontSize == null ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = item.IsCurrent ? LitBrush : Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                // Lines break between words only, never inside one.
                TextWrapping = TextWrapping.WrapWithOverflow,
                MaxWidth = OptionDiameter - 6
            };
            var caption = new TextBlock
            {
                Text = item.Caption,
                FontSize = 9,
                Foreground = item.IsCurrent ? LitBrush : CaptionBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = OptionDiameter - 10
            };
            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            stack.Children.Add(header);
            if (item.Caption.Length > 0) stack.Children.Add(caption);

            Brush restingEdge = item.IsCurrent ? LitBrush : OptionEdge;
            var circle = new Border
            {
                Width = OptionDiameter,
                Height = OptionDiameter,
                CornerRadius = new CornerRadius(OptionDiameter / 2),
                Background = OptionFill,
                BorderBrush = restingEdge,
                BorderThickness = new Thickness(2),
                Child = stack,
                Cursor = Cursors.Hand,
                Tag = item
            };
            circle.MouseEnter += (_, __) =>
            {
                circle.Background = OptionHoverFill;
                if (!item.IsCurrent) circle.BorderBrush = Brushes.White;
            };
            circle.MouseLeave += (_, __) =>
            {
                circle.Background = OptionFill;
                circle.BorderBrush = restingEdge;
            };
            circle.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                Pick(item);
            };
            return circle;
        }

        private static Brush Frozen(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }
    }
}
