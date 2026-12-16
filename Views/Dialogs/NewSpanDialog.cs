using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The Motivic Row Studio's NEW SPAN box (his order 2026-10-25, D406): "we need to
    /// define or load the span first. To do that, the user needs to specify the number of
    /// row repetitions allowed within the span and an optional name tag." A DialogLite
    /// holding a Repetitions drop list and a Name tag box, and an explicit Create button
    /// — a bare Enter submits nothing, per the house text-entry rule.
    /// </summary>
    public sealed class NewSpanDialog : DialogLiteWindow
    {
        private readonly Controls.DropList _repetitionsList;
        private readonly TextBox _nameTagBox;
        private readonly TextBlock _errorText;

        /// <summary>The repetitions chosen; valid once Create has succeeded.</summary>
        public int Repetitions { get; private set; } = 1;

        /// <summary>The name tag typed, trimmed; empty when none was given.</summary>
        public string NameTag { get; private set; } = "";

        /// <summary>
        /// Optional check of a non-empty name tag. Return null to accept, or a message to
        /// reject and keep the box open — a tag another span already carries, for instance.
        /// </summary>
        public Func<string, string?>? Validator { get; set; }

        public NewSpanDialog()
        {
            Style = (Style)FindResource(typeof(DialogLiteWindow));
            DialogTitle = "New Span";
            CornerButtonMode = DialogLiteCornerButtons.Close;
            HelpButtonToolTipText =
                "Defines a new span at the right end of the spans lane: how many row repetitions "
                + "it holds, and an optional name tag. Press Create to add it.";
            SizeToContent = SizeToContent.WidthAndHeight;
            MinWidth = 380;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;

            var grid = new Grid { Margin = new Thickness(8) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < 4; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var label = (Brush)new SolidColorBrush(Color.FromRgb(0xBB, 0xBB, 0xBB));

            var repetitionsLabel = new TextBlock
            {
                Text = "Repetitions:", Foreground = label,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
            };
            grid.Children.Add(repetitionsLabel);

            _repetitionsList = new Controls.DropList
            {
                Width = 44, Height = 22,
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            for (int n = 1; n <= 12; n++) _repetitionsList.Items.Add(n);
            _repetitionsList.SelectedItem = 1;
            Help.HelpCard.SetTitle(_repetitionsList, "Repetitions");
            Help.HelpCard.SetText(_repetitionsList,
                "How many row repetitions the new span holds. A row repetition is one pass in which "
                + "every pitch class of the row appears once, so with three here the span is complete "
                + "when every motif on the spans staff stands in it three times. A motif dropped into "
                + "the span more often than this is refused.\n\n"
                + "It opens on 1. Nothing changes until Create is pressed.");
            Grid.SetColumn(_repetitionsList, 1);
            grid.Children.Add(_repetitionsList);

            var nameLabel = new TextBlock
            {
                Text = "Name tag:", Foreground = label,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 8, 8, 0)
            };
            Grid.SetRow(nameLabel, 1);
            grid.Children.Add(nameLabel);

            _nameTagBox = new TextBox
            {
                Height = 26,
                Margin = new Thickness(0, 8, 0, 0),
                Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1D)),
                Foreground = Brushes.White,
                BorderBrush = (Brush)FindResource("ZyPassiveOutline"),
                CaretBrush = Brushes.White,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(4, 0, 4, 0)
            };
            Help.HelpCard.SetTitle(_nameTagBox, "Name tag");
            Help.HelpCard.SetText(_nameTagBox,
                "An optional name for the new span. It may be left empty: the span's button reads "
                + "S and its position in the lane either way, and the tag is shown on the button's "
                + "card and in the rhythm staff's readout. Typing here changes nothing by itself — "
                + "the Enter key applies nothing; only Create does.");
            Grid.SetRow(_nameTagBox, 1);
            Grid.SetColumn(_nameTagBox, 1);
            grid.Children.Add(_nameTagBox);

            _errorText = new TextBlock
            {
                Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80)),
                Margin = new Thickness(0, 6, 0, 0),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            Grid.SetRow(_errorText, 2);
            Grid.SetColumnSpan(_errorText, 2);
            grid.Children.Add(_errorText);

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 12, 0, 0)
            };

            // Deliberately NOT IsDefault: a carriage return in the name box submits
            // nothing (his standing rule — only an explicit submit button submits).
            var create = new Button
            {
                Content = "Create",
                MinWidth = 80,
                Height = 24,
                Padding = new Thickness(10, 0, 10, 0),
                Margin = new Thickness(0, 0, 6, 0)
            };
            Help.HelpCard.SetTitle(create, "Create");
            Help.HelpCard.SetText(create,
                "Adds the new span at the right end of the spans lane with the repetitions and name "
                + "tag above, and closes this box. The new span's button reads S and its position, "
                + "and it stands selected, ready for motifs to be dragged into it. A name tag another "
                + "span already carries shows a message here and adds nothing.");
            create.Click += OnCreate;
            buttons.Children.Add(create);

            var cancel = new Button
            {
                Content = "Cancel",
                MinWidth = 72,
                Height = 24,
                Padding = new Thickness(10, 0, 10, 0),
                IsCancel = true,
                ToolTip = "Closes this box; no span is added."
            };
            buttons.Children.Add(cancel);

            Grid.SetRow(buttons, 3);
            Grid.SetColumnSpan(buttons, 2);
            grid.Children.Add(buttons);

            Content = grid;
            Loaded += (_, __) => _nameTagBox.Focus();
        }

        private void OnCreate(object sender, RoutedEventArgs e)
        {
            string tag = _nameTagBox.Text.Trim();
            if (tag.Length > 0 && Validator?.Invoke(tag) is string error)
            {
                _errorText.Text = error;
                _errorText.Visibility = Visibility.Visible;
                _nameTagBox.Focus();
                _nameTagBox.SelectAll();
                return;
            }

            Repetitions = _repetitionsList.SelectedItem is int n && n > 0 ? n : 1;
            NameTag = tag;
            TrySetDialogResult(true);
            Close();
        }
    }
}
