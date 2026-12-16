using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A priority list ordered with the up and down arrows (ruling C140 fifth
    /// amendment, 2026-11-18, his specification). One row per item: a checkbox
    /// (on or off the "to be used" list), its number, and its words. Every
    /// checked row has a number; a click on a row highlights it, and the up and
    /// down arrow keys, or the up and down arrow buttons under the list, move
    /// the highlighted row and so change the numbers. Rows not used sit at the
    /// bottom with no number, their words gray, their checkbox still working;
    /// checked again, a row takes the next number. Done, at the right of the
    /// arrows, is the list's OK button (fourth amendment): always available, it
    /// raises <see cref="DonePressed"/> so the host closes the list.
    /// <para>The behaviour is <see cref="PriorityOrder"/>'s, which takes no
    /// window (ruling D78); this control draws it and passes the pointer and
    /// the two arrow keys on. No other key does anything here, Enter included.</para>
    /// </summary>
    public sealed class PriorityOrderList : ContentControl
    {
        // Frozen: shared by every list on every thread (an unfrozen brush belongs to
        // the thread that made it, and a second window's list could not use it).
        private static readonly Brush Plain = Frozen(Color.FromRgb(0xC8, 0xC8, 0xC8));
        private static readonly Brush Gray = Frozen(Color.FromRgb(0x70, 0x70, 0x70));

        private static Brush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private readonly StackPanel _rows = new();
        private readonly Button _upButton = ArrowButton("↑");
        private readonly Button _downButton = ArrowButton("↓");
        private readonly Button _doneButton = new() { Content = "Done", Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(10, 2, 10, 2) };
        private IReadOnlyDictionary<string, string> _labels = new Dictionary<string, string>();
        private PriorityOrder _order = PriorityOrder.Fresh(Array.Empty<string>());
        private string? _selected;

        /// <summary>Raised after the user changes the list (a checkbox, an arrow
        /// key, an arrow button). Never raised by setting <see cref="Order"/>
        /// from code.</summary>
        public event EventHandler? OrderChanged;

        /// <summary>Raised when Done is pressed: the user is finished with the
        /// list, as with an OK button (C140 fourth amendment). The host closes
        /// what holds it.</summary>
        public event EventHandler? DonePressed;

        private static Button ArrowButton(string arrow)
        {
            var button = new Button { Width = 28, Padding = new Thickness(0), Margin = new Thickness(0, 0, 4, 0) };
            button.Content = new TextBlock { Text = arrow, FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            return button;
        }

        public PriorityOrderList()
        {
            Focusable = true;
            IsTabStop = false;
            FocusVisualStyle = null;

            const string arrowsHelp =
                "Acts on the list above this button, not on anything else in the window.\n\n"
                + "Moves the highlighted row one place {0}, so it exchanges numbers with the row it passes. Click a "
                + "row first to highlight it; the {1} arrow key on the keyboard does the same. A row whose checkbox "
                + "is unchecked has no number and does not move.\n\n"
                + "Dimmed while no checked row is highlighted.";
            HelpCard.SetTitle(_upButton, "Move Up");
            HelpCard.SetText(_upButton, string.Format(arrowsHelp, "up", "up"));
            HelpCard.SetTitle(_downButton, "Move Down");
            HelpCard.SetText(_downButton, string.Format(arrowsHelp, "down", "down"));
            HelpCard.SetTitle(_doneButton, "Done");
            HelpCard.SetText(_doneButton,
                "Acts on the list above this button, not on anything else in the window.\n\n"
                + "Says you are finished with the list, as an OK button does: the drawer holding the list rolls "
                + "shut. Click the bar to open it again; nothing is locked.\n\n"
                + "Always available. The list is saved with the agent when the agent is saved.");
            _upButton.Click += (_, _) => MoveSelected(-1);
            _downButton.Click += (_, _) => MoveSelected(+1);
            _doneButton.Click += (_, _) =>
            {
                // No row stays highlighted: the list is about to roll shut, and
                // an arrow key must not move a row nobody can see.
                _selected = null;
                Rebuild();
                DonePressed?.Invoke(this, EventArgs.Empty);
            };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0) };
            buttons.Children.Add(_upButton);
            buttons.Children.Add(_downButton);
            buttons.Children.Add(_doneButton);
            var panel = new StackPanel();
            panel.Children.Add(_rows);
            panel.Children.Add(buttons);
            Content = panel;
            PreviewKeyDown += OnPreviewKeyDown;
            Rebuild();
        }

        /// <summary>The words shown for each key. Set before <see cref="Order"/>.</summary>
        public IReadOnlyDictionary<string, string> Labels
        {
            get => _labels;
            set { _labels = value ?? new Dictionary<string, string>(); Rebuild(); }
        }

        /// <summary>The list as it stands. Setting it from code redraws and
        /// raises nothing.</summary>
        public PriorityOrder Order
        {
            get => _order;
            set
            {
                _order = value ?? PriorityOrder.Fresh(Array.Empty<string>());
                if (_selected is not null && _order.Items.All(i => i.Key != _selected)) _selected = null;
                Rebuild();
            }
        }

        private void Commit(PriorityOrder next)
        {
            bool changed = !next.Equals(_order);
            _order = next;
            Rebuild();
            if (changed) OrderChanged?.Invoke(this, EventArgs.Empty);
        }

        private void MoveSelected(int by)
        {
            if (_selected is null) return;
            Commit(_order.Move(_selected, by));
            Focus();
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key is not (Key.Up or Key.Down) || _selected is null) return;
            Commit(_order.Move(_selected, e.Key == Key.Up ? -1 : +1));
            e.Handled = true;
        }

        private void Rebuild()
        {
            _rows.Children.Clear();
            var highlight = TryFindResource("ZySplitBorderHighlight") as Brush ?? Brushes.Aqua;
            foreach (var item in _order.Items)
            {
                string key = item.Key;
                var row = new Grid { Background = Brushes.Transparent, Margin = new Thickness(0, 1, 0, 1) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var check = new CheckBox
                {
                    IsChecked = item.Used, VerticalAlignment = VerticalAlignment.Center, Focusable = false,
                    ToolTip = "Checked: the agent may do this. Unchecked: it never does.",
                };
                check.Click += (_, _) => { _selected = key; Commit(_order.SetUsed(key, check.IsChecked == true)); Focus(); };
                row.Children.Add(check);

                var brush = !item.Used ? Gray : key == _selected ? highlight : Plain;
                var number = new TextBlock
                {
                    Text = _order.NumberOf(key)?.ToString() ?? "", Foreground = brush,
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 6, 0),
                };
                Grid.SetColumn(number, 1);
                row.Children.Add(number);

                var words = new TextBlock
                {
                    Text = _labels.TryGetValue(key, out string? label) ? label : key, Foreground = brush,
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(words, 2);
                row.Children.Add(words);

                row.MouseLeftButtonDown += (_, e) =>
                {
                    if (e.OriginalSource is DependencyObject source && IsInside(source, check)) return;
                    _selected = key;
                    Focus();
                    Rebuild();
                    e.Handled = true;
                };
                _rows.Children.Add(row);
            }
            bool movable = _selected is not null && _order.NumberOf(_selected) is not null;
            _upButton.IsEnabled = movable;
            _downButton.IsEnabled = movable;
        }

        private static bool IsInside(DependencyObject source, DependencyObject ancestor)
        {
            for (DependencyObject? d = source; d is not null; d = d is Visual or System.Windows.Media.Media3D.Visual3D
                     ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                if (ReferenceEquals(d, ancestor)) return true;
            return false;
        }
    }
}
