using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Services;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>What the span box's list at its foot does to the span (D453).</summary>
    public enum SpanBoxAction
    {
        /// <summary>A copy of the span, placed right after it in the lane.</summary>
        Copy,
        /// <summary>The span leaves the lane with its parts (the old menu's Delete span).</summary>
        Delete,
        /// <summary>The span written out on the rhythm staff (the old menu's Give it a rhythm).</summary>
        ApplyRhythm,
    }

    /// <summary>
    /// The Motivic Row Studio's SPAN BOX (his order 2026-11-06, D453), opened by a
    /// right-click on a span's button in place of the span menu. A DialogLite with NO
    /// TITLE BAR, its top-left corner at the pointer, holding five labelled lanes: Tag
    /// (the name tag), Repetitions, Transposition (in semitones, one signed digit),
    /// Direction of Play (an arrow toggle), and Actions (a narrow drop list of Copy,
    /// Delete and Apply Rhythm; D453 first amendment — as first built the list ran the
    /// box's full width with no label, and the two middle lanes read Reps and Trans).
    ///
    /// The toggle and the list act AT ONCE, through <see cref="DirectionToggled"/> and
    /// <see cref="ActionPicked"/>; the three fields are READ WHEN THE BOX CLOSES. The box
    /// is modeless and closes the moment it loses the keyboard — a click anywhere outside
    /// it — so the fields are applied by clicking away; Esc closes it with the fields
    /// left as they were (<see cref="Discarded"/>). A bare Enter does nothing, per the
    /// house rule. The box only shows and reads; the view applies what it reads (D78), and
    /// <see cref="Pick"/> lets a caller with no pointer work the list.
    /// </summary>
    public sealed class SpanEditBox : DialogLiteWindow
    {
        /// <summary>The box's width. His first words made it "the width of the drop list",
        /// which then filled it; the list is narrow since the first amendment. 220 until
        /// the second amendment: the label column (Direction of Play, about 113 with its
        /// gap) left the field column 107, and the Actions list at 110 ran past the box's
        /// right edge and was cropped (his report, 2026-11-06 afternoon).</summary>
        public const double BoxWidth = 236;

        /// <summary>The Tag field's and the Actions list's width (D453 second amendment,
        /// his words: "there's actually excess room in both those drop lists. Shorten them
        /// and give them more room from the right margin"): both end well short of the
        /// box's right margin, and "Apply Rhythm" fits the list's entries whole.</summary>
        public const double WideFieldWidth = 92;

        private readonly TextBox _tagBox;
        private readonly TextBox _repsBox;
        private readonly TextBox _transBox;
        private readonly ToggleButton _directionToggle;
        private readonly Controls.DropList _actions;
        private SpanBoxAction? _picked;
        private bool _closing;

        /// <summary>The Tag field as it stands.</summary>
        public string TagText { get => _tagBox.Text; set => _tagBox.Text = value; }

        /// <summary>The Reps field as it stands.</summary>
        public string RepsText { get => _repsBox.Text; set => _repsBox.Text = value; }

        /// <summary>The Trans field as it stands.</summary>
        public string TransText { get => _transBox.Text; set => _transBox.Text = value; }

        /// <summary>The direction of play the toggle shows: true = reversed (←).</summary>
        public bool IsPlayReversed => _directionToggle.IsChecked == true;

        /// <summary>True once Esc closed the box: the fields are not to be read.</summary>
        public bool Discarded { get; private set; }

        /// <summary>The arrow toggle pressed: the span's direction of play turns round at
        /// once. <see cref="IsPlayReversed"/> already shows the new direction.</summary>
        public event EventHandler? DirectionToggled;

        /// <summary>An entry of the list at the foot picked. Raised after the box has
        /// closed, so the fields have been read first.</summary>
        public event EventHandler<SpanBoxAction>? ActionPicked;

        /// <summary>The toggle's face: → forward, ← reversed.</summary>
        public static string DirectionGlyph(bool isPlayReversed) => isPlayReversed ? "←" : "→";

        /// <summary>A transposition as the Trans field shows it: "+3", "-2", "0".</summary>
        public static string TransGlyph(int semitones) => semitones > 0 ? $"+{semitones}" : semitones.ToString();

        public SpanEditBox(string tag, int repetitions, int transposition, bool isPlayReversed)
        {
            Style = (Style)FindResource(typeof(DialogLiteWindow));
            ShowTitleBar = false;
            ShowHelpButton = false;
            Width = BoxWidth;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ShowInTaskbar = false;

            var labelBrush = new SolidColorBrush(Color.FromRgb(0xBB, 0xBB, 0xBB));
            var fieldBackground = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x1D));
            var outline = (Brush)FindResource("ZyPassiveOutline");

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int i = 0; i < 5; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock Label(string text, int row)
            {
                var label = new TextBlock
                {
                    Text = text,
                    Foreground = labelBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, row == 0 ? 0 : 4, 8, 0),
                };
                Grid.SetRow(label, row);
                grid.Children.Add(label);
                return label;
            }

            TextBox Field(int row, string text, double? width)
            {
                var box = new TextBox
                {
                    Height = 22,
                    Text = text,
                    Margin = new Thickness(0, row == 0 ? 0 : 4, 0, 0),
                    Background = fieldBackground,
                    Foreground = Brushes.White,
                    BorderBrush = outline,
                    CaretBrush = Brushes.White,
                    VerticalContentAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(4, 0, 4, 0),
                };
                if (width is double w)
                {
                    box.Width = w;
                    box.HorizontalAlignment = HorizontalAlignment.Left;
                }
                Grid.SetRow(box, row);
                Grid.SetColumn(box, 1);
                grid.Children.Add(box);
                return box;
            }

            // Lane 1: Tag — a fixed width since the second amendment; it had stretched to
            // the box's right margin.
            Label("Tag", 0);
            _tagBox = Field(0, tag, WideFieldWidth);
            _tagBox.ToolTip =
                "The span's name tag, shown on its button's card and in the rhythm staff's readout. "
                + "Type a new tag here, or empty the field for none. It is applied when this box "
                + "closes — click anywhere outside the box; Esc closes it without applying. A tag "
                + "another span already carries is refused and the old tag kept; the Inspector says so.";
            Help.HelpCard.SetTitle(_tagBox, "Tag");
            Help.HelpCard.SetText(_tagBox, (string)_tagBox.ToolTip);

            // Lane 2: Repetitions (labelled Reps until his change the same morning: "There's
            // enough room to give the labels their full length").
            Label("Repetitions", 1);
            _repsBox = Field(1, repetitions.ToString(), 44);
            _repsBox.MaxLength = 2;
            _repsBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(char.IsAsciiDigit);
            _repsBox.ToolTip =
                $"How many row repetitions the span holds, 1 to {MotivicSpanRules.MaxRepetitions}. Applied when this box "
                + "closes by a click outside it; Esc discards it. A number smaller than the times a motif "
                + "already stands in the span is refused and the old value kept; the Inspector says which. "
                + "Changing it can complete the span or reopen it.";
            Help.HelpCard.SetTitle(_repsBox, "Repetitions");
            Help.HelpCard.SetText(_repsBox, (string)_repsBox.ToolTip);

            // Lane 3: Transposition (labelled Trans until the same change).
            Label("Transposition", 2);
            _transBox = Field(2, TransGlyph(transposition), 44);
            _transBox.MaxLength = 2;
            _transBox.PreviewTextInput += (_, e) => e.Handled = !e.Text.All(c => char.IsAsciiDigit(c) || c == '+' || c == '-');
            _transBox.ToolTip =
                "The span's transposition in semitones: one digit with an optional sign. +3 plays "
                + "and writes the span a minor third higher, -2 a tone lower, 0 as it stands. The "
                + "motifs' own notes are not changed: the transposition is applied when the span "
                + "plays and when Apply Rhythm writes it out. Applied when this box closes by a click "
                + "outside it; Esc discards it. Anything else here is refused and the old value kept.";
            Help.HelpCard.SetTitle(_transBox, "Transposition");
            Help.HelpCard.SetText(_transBox, (string)_transBox.ToolTip);

            // Lane 4: Direction of Play.
            Label("Direction of Play", 3);
            // The house on/off text toggle (Styles/ButtonStyles.xaml): black plate, the
            // glyph white, light teal while checked (← reversed).
            _directionToggle = new ToggleButton
            {
                Style = (Style)FindResource("OnOffTextToggle"),
                Content = DirectionGlyph(isPlayReversed),
                IsChecked = isPlayReversed,
                Width = 28,
                Height = 22,
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                Background = fieldBackground,
                FontSize = 14,
                Padding = new Thickness(0),
                Focusable = false,
            };
            _directionToggle.ToolTip =
                "The span's direction of play: → its notes in their order, ← from the last to the "
                + "first. Pressing it turns the span round at once — when it plays, and when Apply "
                + "Rhythm writes it out; Ctrl+Z in the tab takes it back. The motifs' own arrows are "
                + "not touched.";
            Help.HelpCard.SetTitle(_directionToggle, "Direction of Play");
            Help.HelpCard.SetText(_directionToggle, (string)_directionToggle.ToolTip);
            _directionToggle.Click += (_, __) =>
            {
                _directionToggle.Content = DirectionGlyph(IsPlayReversed);
                DirectionToggled?.Invoke(this, EventArgs.Empty);
            };
            Grid.SetRow(_directionToggle, 3);
            Grid.SetColumn(_directionToggle, 1);
            grid.Children.Add(_directionToggle);

            // Lane 5: Actions — a narrow list under a label like the lanes above (his change
            // on seeing the box, 2026-11-06: "Narrow the drop list and give it the label
            // Actions"; as first built it ran the box's full width, unlabelled).
            Label("Actions", 4);
            _actions = new Controls.DropList
            {
                Width = WideFieldWidth,
                Height = 22,
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            foreach (var action in new[] { SpanBoxAction.Copy, SpanBoxAction.Delete, SpanBoxAction.ApplyRhythm })
                _actions.Items.Add(new ActionEntry(action));
            _actions.ToolTip =
                "What to do with the span. Copy puts a copy of it — its parts, repetitions, "
                + "transposition and direction — right after it in the lane under a new letter. "
                + "Delete removes it with its parts, asking first when it holds any. Apply Rhythm "
                + "writes its notes out on the rhythm staff as even quarters, in its direction of "
                + "play and transposed. The list drops when clicked; picking an entry closes this "
                + "box, applies the fields above, then acts.";
            Help.HelpCard.SetTitle(_actions, "Actions");
            Help.HelpCard.SetText(_actions, (string)_actions.ToolTip);
            _actions.SelectedItemChanged += (_, __) =>
            {
                if (_actions.SelectedItem is ActionEntry entry) Pick(entry.Action);
            };
            Grid.SetRow(_actions, 4);
            Grid.SetColumn(_actions, 1);
            grid.Children.Add(_actions);

            Content = grid;

            // The keyboard goes to the Tag field, its caret at the end — not selected, so a
            // stray key cannot wipe the tag.
            Loaded += (_, __) =>
            {
                _tagBox.Focus();
                _tagBox.CaretIndex = _tagBox.Text.Length;
            };
            Deactivated += (_, __) =>
            {
                if (!_closing) Close();
            };
            PreviewKeyDown += (_, e) =>
            {
                if (e.Key != Key.Escape) return;
                e.Handled = true;
                Discarded = true;
                Close();
            };
        }

        /// <summary>Works the list from code: closes the box (its fields read by whoever
        /// listens to Closed) and then raises <see cref="ActionPicked"/>.</summary>
        public void Pick(SpanBoxAction action)
        {
            _picked = action;
            Close();
        }

        /// <summary>A box that opens where the pointer is shows itself at once, as the menu
        /// it replaces did.</summary>
        protected override bool FadesInOnShow => false;

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            base.OnClosing(e);
            if (!e.Cancel) _closing = true;
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            if (_picked is SpanBoxAction action) ActionPicked?.Invoke(this, action);
        }

        /// <summary>One entry of the list: its action, shown by its label.</summary>
        private sealed class ActionEntry
        {
            public ActionEntry(SpanBoxAction action) { Action = action; }
            public SpanBoxAction Action { get; }
            public override string ToString() => Action switch
            {
                SpanBoxAction.Copy => "Copy",
                SpanBoxAction.Delete => "Delete",
                _ => "Apply Rhythm",
            };
        }
    }
}
