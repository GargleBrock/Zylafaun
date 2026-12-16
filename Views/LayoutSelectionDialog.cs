using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zylafaun.Views
{
    public class LayoutSelectionDialog : Window
    {
        private readonly ComboBox _comboBox;
        public string? SelectedLayout { get; private set; }

        public LayoutSelectionDialog(IEnumerable<string> layoutNames)
        {
            Title = "Load Window Layout";
            Width = 360;
            Height = 180;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = (Brush)new BrushConverter().ConvertFrom("#FF2D2D30")!;

            var grid = new Grid { Margin = new Thickness(12) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var prompt = new TextBlock
            {
                Text = "Select a layout to load:",
                Foreground = (Brush)new BrushConverter().ConvertFrom("#FFBBBBBB")!,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(prompt, 0);
            grid.Children.Add(prompt);

            _comboBox = new ComboBox
            {
                Height = 26,
                Background = (Brush)new BrushConverter().ConvertFrom("#FF2D2D30")!,
                Foreground = Brushes.White,
                BorderBrush = (Brush)new BrushConverter().ConvertFrom("#FF555555")!,
                ItemsSource = layoutNames.OrderBy(n => n).ToList()
            };
            
            // Apply dark theme styling to dropdown items for better readability
            var itemStyle = new Style(typeof(ComboBoxItem));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.ForegroundProperty, Brushes.White));
            itemStyle.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, (Brush)new BrushConverter().ConvertFrom("#FF2D2D30")!));
            
            // Style for mouse hover
            var hoverTrigger = new Trigger { Property = ComboBoxItem.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(ComboBoxItem.BackgroundProperty, (Brush)new BrushConverter().ConvertFrom("#FF3E3E42")!));
            itemStyle.Triggers.Add(hoverTrigger);
            
            _comboBox.ItemContainerStyle = itemStyle;
            
            if (_comboBox.Items.Count > 0)
            {
                _comboBox.SelectedIndex = 0;
            }
            
            Grid.SetRow(_comboBox, 1);
            grid.Children.Add(_comboBox);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };
            
            var ok = new Button
            {
                Content = "OK",
                Width = 80,
                IsDefault = true,
                Margin = new Thickness(6, 0, 0, 0)
            };
            ok.Click += (_, __) =>
            {
                SelectedLayout = _comboBox.SelectedItem as string;
                DialogResult = true;
                Close();
            };
            
            var cancel = new Button
            {
                Content = "Cancel",
                Width = 80,
                IsCancel = true,
                Margin = new Thickness(6, 0, 0, 0)
            };
            
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            Grid.SetRow(buttons, 2);
            grid.Children.Add(buttons);

            Content = grid;
            Loaded += (_, __) => _comboBox.Focus();
        }
    }
}
