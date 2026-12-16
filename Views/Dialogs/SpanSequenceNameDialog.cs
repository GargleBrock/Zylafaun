using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The Motivic Row Studio's span-sequence NAME prompt, serving two callers
    /// (his orders 2026-08-18, D193 and D195): RENAMING a sequence from the
    /// right-click menus, and the REQUIRED naming of a sequence that has just
    /// completed, before it enters the sequences lane. A DialogLite holding one
    /// text box and an explicit accept button — a bare Enter keystroke submits
    /// nothing, per the house text-entry rule; only the button acts.
    /// </summary>
    public sealed class SpanSequenceNameDialog : DialogLiteWindow
    {
        private readonly TextBox _textBox;
        private readonly TextBlock _errorText;

        /// <summary>The accepted (trimmed) name; null until the accept button succeeds.</summary>
        public string? SequenceName { get; private set; }

        /// <summary>
        /// Optional validation hook. Return null to accept, or a message to
        /// reject and keep the dialog open — a duplicate name, for instance.
        /// </summary>
        public Func<string, string?>? Validator { get; set; }

        public SpanSequenceNameDialog(string currentName,
            string dialogTitle = "Rename Span Sequence", string acceptLabel = "Rename")
        {
            Style = (Style)FindResource(typeof(DialogLiteWindow));
            DialogTitle = dialogTitle;
            CornerButtonMode = DialogLiteCornerButtons.Close;
            HelpButtonToolTipText =
                "Names the span sequence this dialog was opened for. Type the name and press "
                + $"{acceptLabel}. The box opens holding the name the sequence carries now.";
            SizeToContent = SizeToContent.WidthAndHeight;
            MinWidth = 380;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;

            var grid = new Grid { Margin = new Thickness(8) };
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _textBox = new TextBox
            {
                Height = 26,
                Text = currentName,
                Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1D)),
                Foreground = Brushes.White,
                BorderBrush = (Brush)FindResource("ZyPassiveOutline"),
                CaretBrush = Brushes.White,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(4, 0, 4, 0)
            };
            Help.HelpCard.SetTitle(_textBox, "Name");
            Help.HelpCard.SetText(_textBox,
                "The name the span sequence will carry. It opens holding the sequence's current "
                + "name. Typing here changes nothing by itself — the name is applied only when "
                + $"the {acceptLabel} button below is pressed, and the Enter key applies nothing.");
            Grid.SetRow(_textBox, 0);
            grid.Children.Add(_textBox);

            _errorText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80)),
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_errorText, 1);
            grid.Children.Add(_errorText);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            // Deliberately NOT IsDefault: with no default button in the
            // window, a carriage return in the text box submits nothing
            // (his standing rule — only an explicit submit button submits).
            var accept = new Button
            {
                Content = acceptLabel,
                MinWidth = 80,
                Height = 24,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 6, 0)
            };
            Help.HelpCard.SetTitle(accept, acceptLabel);
            Help.HelpCard.SetText(accept,
                "Applies the name typed in the box above to the span sequence this dialog was "
                + "opened for, and closes this dialog. The box must hold at least one character "
                + "or this button shows a message and does nothing. Only the sequence's name is "
                + "set — the spans standing in it are not touched.");
            accept.Click += OnAccept;
            buttons.Children.Add(accept);

            var cancel = new Button
            {
                Content = "Cancel",
                MinWidth = 72,
                Height = 24,
                Padding = new Thickness(10, 0, 10, 0),
                IsCancel = true
            };
            cancel.ToolTip = "Closes this dialog; the sequence keeps its current name.";
            buttons.Children.Add(cancel);

            Grid.SetRow(buttons, 2);
            grid.Children.Add(buttons);

            Content = grid;
            Loaded += (_, __) => { _textBox.Focus(); _textBox.SelectAll(); };
        }

        private void OnAccept(object sender, RoutedEventArgs e)
        {
            string name = _textBox.Text.Trim();
            if (name.Length == 0)
            {
                ShowError("The name box is empty — type a name, or press Cancel.");
                return;
            }

            string? validationError = Validator?.Invoke(name);
            if (validationError != null)
            {
                ShowError(validationError);
                return;
            }

            SequenceName = name;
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
