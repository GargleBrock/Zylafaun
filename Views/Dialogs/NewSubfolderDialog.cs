using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// Small modal prompt for naming a new asset sub-folder.
    /// An optional <see cref="Validator"/> lets the caller reject a name
    /// (e.g. a duplicate) and show an inline message without closing.
    /// </summary>
    public sealed class NewSubfolderDialog : Window
    {
        private readonly TextBox _textBox;
        private readonly TextBlock _errorText;

        /// <summary>The accepted (trimmed) folder name; null until OK succeeds.</summary>
        public string? FolderName { get; private set; }

        /// <summary>
        /// Optional validation hook. Return null to accept, or an error message
        /// to reject and keep the dialog open.
        /// </summary>
        public Func<string, string?>? Validator { get; set; }

        public NewSubfolderDialog(string assetTypeName)
        {
            Title = "New Sub-folder";
            Width = 380;
            Height = 175;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ResizeMode = ResizeMode.NoResize;
            Background = (Brush)new BrushConverter().ConvertFrom("#FF2D2D30")!;

            var grid = new Grid { Margin = new Thickness(12) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var prompt = new TextBlock
            {
                Text = $"New sub-folder in {assetTypeName}:",
                Foreground = (Brush)new BrushConverter().ConvertFrom("#FFBBBBBB")!,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(prompt, 0);
            grid.Children.Add(prompt);

            _textBox = new TextBox
            {
                Height = 26,
                Background = (Brush)new BrushConverter().ConvertFrom("#FF2D2D30")!,
                Foreground = Brushes.White,
                BorderBrush = (Brush)new BrushConverter().ConvertFrom("#FF555555")!,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(4, 0, 4, 0)
            };
            Grid.SetRow(_textBox, 1);
            grid.Children.Add(_textBox);

            _errorText = new TextBlock
            {
                Foreground = (Brush)new BrushConverter().ConvertFrom("#FFFF8080")!,
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_errorText, 2);
            grid.Children.Add(_errorText);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 12, 0, 0)
            };
            var ok = new Button { Content = "Create", Width = 80, IsDefault = true, Margin = new Thickness(6, 0, 0, 0) };
            ok.Click += OnOk;
            var cancel = new Button { Content = "Cancel", Width = 80, IsCancel = true, Margin = new Thickness(6, 0, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            Grid.SetRow(buttons, 3);
            grid.Children.Add(buttons);

            Content = grid;
            Loaded += (_, __) => _textBox.Focus();
        }

        private void OnOk(object sender, RoutedEventArgs e)
        {
            string name = _textBox.Text.Trim();
            if (name.Length == 0)
            {
                ShowError("Please enter a name.");
                return;
            }

            string? validationError = Validator?.Invoke(name);
            if (validationError != null)
            {
                ShowError(validationError);
                return;
            }

            FolderName = name;
            DialogResult = true;
            Close();
        }

        private void ShowError(string message)
        {
            _errorText.Text = message;
            _errorText.Visibility = Visibility.Visible;
            _textBox.Focus();
            _textBox.SelectAll();
        }
    }
}
