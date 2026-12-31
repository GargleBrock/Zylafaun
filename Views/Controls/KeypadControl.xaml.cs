using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Threading.Tasks;
using System.Windows.Controls.Primitives;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    public partial class KeypadControl : UserControl, Help.HelpCard.IHelpCardHost
    {
        public static readonly DependencyProperty CurrentModeProperty =
            DependencyProperty.Register("CurrentMode", typeof(KeypadModeDefinition), typeof(KeypadControl), new PropertyMetadata(null, OnCurrentModeChanged));

        private bool _isDragging;
        private Point _dragStart;

        public KeypadModeDefinition CurrentMode
        {
            get { return (KeypadModeDefinition)GetValue(CurrentModeProperty); }
            set { SetValue(CurrentModeProperty, value); }
        }

        private Dictionary<KeypadKey, Button> _buttonMap = new Dictionary<KeypadKey, Button>();

        /// <summary>
        /// D392: marks the keypad changing over from one window to another. The grey band
        /// round the keys (this control's background, showing through the grid's margin)
        /// brightens to the highlight colour and fades back to its grey over half a second.
        /// </summary>
        public void FlashBorder()
        {
            // The grey is read once, before the first flash: a second changeover inside the
            // half second must fade to the grey, not to wherever the first fade had got to.
            _flashRestingColor ??= (Background as SolidColorBrush)?.Color ?? Color.FromRgb(0x80, 0x80, 0x80);
            var highlight = Color.FromRgb(0x1D, 0xDD, 0xE0);
            var brush = new SolidColorBrush(highlight);
            Background = brush;
            brush.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation(highlight, _flashRestingColor.Value, new System.Windows.Duration(System.TimeSpan.FromMilliseconds(500))));
        }
        private Color? _flashRestingColor;

        public KeypadControl()
        {
            InitializeComponent();
            InitializeButtonMap();
            RestoreLengthenModeButton();

            // D350: keys re-ask what they can do whenever WPF suggests a requery — after
            // clicks and key presses, and when the view model invalidates on a selection
            // or chord-in-hand change.
            _requerySuggestedHandler = (_, __) => RefreshKeyStates();
            CommandManager.RequerySuggested += _requerySuggestedHandler;

            // D428: the ⊝ switch's state, read at every showing — one choice for every keypad.
            AddHandler(ToolTipService.ToolTipOpeningEvent, new ToolTipEventHandler(OnAnyToolTipOpening));
            Loaded += (_, __) => ApplyTooltipsButtonState();
            ApplyTooltipsButtonState();
        }

        // ── The tooltips switch (D428, his order 2026-11-02) ──────────────────────────
        // The ⊝ left of the "?" turns off every hover text the keypad has: the keys'
        // ordinary tooltips and the help cards of its buttons. One choice for every keypad
        // in the program, remembered across runs.

        /// <summary>The ⊝'s tooltip while the keypad's tooltips show — what a click does.</summary>
        public const string TurnOffTooltipsText = "Turn off tooltips";

        /// <summary>The ⊝'s tooltip once they are off.</summary>
        public const string TurnOnTooltipsText = "Turn on tooltips";

        /// <summary>The name the choice is remembered under, shared by every keypad.</summary>
        private const string TooltipsSettingKey = "Zylafaun.Views.Controls.KeypadControl";

        /// <summary>Whether the keypad's tooltips and help cards are turned off. Read from
        /// the settings once, then held: every tooltip opening asks.</summary>
        public static bool TooltipsHidden
        {
            get => _tooltipsHidden ??= Services.Settings.HelpCardVisibility.IsHiddenFor(TooltipsSettingKey);
            set
            {
                _tooltipsHidden = value;
                Services.Settings.HelpCardVisibility.SetHiddenFor(TooltipsSettingKey, value);
            }
        }
        private static bool? _tooltipsHidden;

        /// <summary>The help cards answer to the same switch (HelpCard.HostOf finds the pad
        /// first, popup or not).</summary>
        bool Help.HelpCard.IHelpCardHost.HelpCardsHidden => TooltipsHidden;

        private void KeypadTooltipsButton_Click(object sender, RoutedEventArgs e) => ToggleHelpCards();

        /// <summary>Turns the keypad's tooltips and help cards off or on: the ⊝ button's click, and Z over the pad (D603).</summary>
        public void ToggleHelpCards()
        {
            TooltipsHidden = !TooltipsHidden;
            ApplyTooltipsButtonState();
            if (TooltipsHidden) Help.HelpCard.CloseCardsFor(this);
            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("HelpCard", $"Keypad: tooltips {(TooltipsHidden ? "hidden" : "shown")}");
        }

        /// <summary>Glyph LightTeal while the tooltips show, white once they are off; the
        /// tooltip names what a click would do.</summary>
        private void ApplyTooltipsButtonState()
        {
            bool hidden = TooltipsHidden;
            KeypadTooltipsButton.ToolTip = hidden ? TurnOnTooltipsText : TurnOffTooltipsText;
            KeypadTooltipsButton.Foreground = hidden
                ? Brushes.White
                : (TryFindResource("LightTeal") as Brush ?? Brushes.White);
        }

        /// <summary>While the tooltips are off, every tooltip in the pad is stopped as it
        /// opens — all but the ⊝'s own.</summary>
        private void OnAnyToolTipOpening(object sender, ToolTipEventArgs e)
        {
            if (!TooltipsHidden) return;
            if (ReferenceEquals(e.Source, KeypadTooltipsButton)) return;
            e.Handled = true;
        }

        // ── The small-button lane (his order 2026-08-14; filled by D269, 2026-08-30) ──
        //
        // Buttons here set how the KEYS behave; they write nothing themselves. The lane
        // holds three mutually exclusive buttons naming what a lengthened note does to
        // the events in its way: Overwrite, Push, Push All. Exactly one is
        // chosen at any moment, and its label is lit.

        /// <summary>Each lane button paired with the sub-mode it names, in lane order.</summary>
        private (ToggleButton Button, Services.Settings.LengthenMode Mode)[] LengthenModeButtons => new[]
        {
            (OverwriteModeButton, Services.Settings.LengthenMode.Overwrite),
            (PushModeButton,      Services.Settings.LengthenMode.Push),
            (PushAllModeButton,   Services.Settings.LengthenMode.PushAll),
        };

        /// <summary>
        /// Lights the lane button the saved setting names and un-lights the other two, so
        /// the lane says what will actually happen the moment the pad appears. Reading the
        /// setting rather than assuming a starting state is what keeps the lane honest
        /// across a restart; a settings file written before D269 resolves through the old
        /// two-state bool, so nothing has to be migrated.
        /// </summary>
        private void RestoreLengthenModeButton()
            => ShowLengthenMode(Services.Settings.LengthenModeSetting.Read());

        /// <summary>
        /// Lights exactly one of the three buttons — the mutual exclusion, enforced here
        /// rather than by WPF's RadioButton grouping, because these are ToggleButtons
        /// wearing the house lit-label look and the group must survive this programmatic
        /// restore as well as a click.
        /// </summary>
        private void ShowLengthenMode(Services.Settings.LengthenMode mode)
        {
            foreach (var (button, buttonMode) in LengthenModeButtons)
                button.IsChecked = buttonMode == mode;
        }

        /// <summary>
        /// Click on one of the three lane buttons: that sub-mode becomes the chosen one,
        /// whichever was chosen before is un-chosen, and the choice is SAVED so it is
        /// still in force next time the program is opened. The lanes read the setting
        /// when a length actually changes, so nothing has to be told about the change.
        /// <para>Clicking the button already chosen changes nothing — one of the three is
        /// always in force, so there is no "none" to fall back to. A settings file that
        /// cannot be written leaves the lane exactly as it was, so it never says
        /// something untrue.</para>
        /// </summary>
        private void LengthenModeButton_Click(object sender, RoutedEventArgs e)
        {
            var picked = Array.Find(LengthenModeButtons, entry => ReferenceEquals(entry.Button, sender));
            if (picked.Button == null) return;

            var current = Services.Settings.LengthenModeSetting.Read();
            if (picked.Mode == current)
            {
                // A ToggleButton un-checks itself on click; put it back.
                ShowLengthenMode(current);
                return;
            }

            if (!Services.Settings.LengthenModeSetting.Write(picked.Mode))
            {
                ShowLengthenMode(current);
                return;
            }

            ShowLengthenMode(picked.Mode);

            Zylafaun.Services.Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent(
                "Keypad",
                "Lengthening a note now " + picked.Mode switch
                {
                    Services.Settings.LengthenMode.Push => "pushes what stands in its way aside on its own channel.",
                    Services.Settings.LengthenMode.PushAll => "pushes what stands in its way aside on every channel.",
                    _ => "overwrites what stands in its way.",
                });
        }

        private void InitializeButtonMap()
        {
            _buttonMap[KeypadKey.NumLock] = (Button)FindName("BtnNumLock");
            _buttonMap[KeypadKey.Divide] = (Button)FindName("BtnDivide");
            _buttonMap[KeypadKey.Multiply] = (Button)FindName("BtnMultiply");
            _buttonMap[KeypadKey.Subtract] = (Button)FindName("BtnSubtract");
            _buttonMap[KeypadKey.Num7] = (Button)FindName("BtnNum7");
            _buttonMap[KeypadKey.Num8] = (Button)FindName("BtnNum8");
            _buttonMap[KeypadKey.Num9] = (Button)FindName("BtnNum9");
            _buttonMap[KeypadKey.Add] = (Button)FindName("BtnAdd");
            _buttonMap[KeypadKey.Num4] = (Button)FindName("BtnNum4");
            _buttonMap[KeypadKey.Num5] = (Button)FindName("BtnNum5");
            _buttonMap[KeypadKey.Num6] = (Button)FindName("BtnNum6");
            _buttonMap[KeypadKey.Num1] = (Button)FindName("BtnNum1");
            _buttonMap[KeypadKey.Num2] = (Button)FindName("BtnNum2");
            _buttonMap[KeypadKey.Num3] = (Button)FindName("BtnNum3");
            _buttonMap[KeypadKey.Enter] = (Button)FindName("BtnEnter");
            _buttonMap[KeypadKey.Num0] = (Button)FindName("BtnNum0");
            _buttonMap[KeypadKey.Decimal] = (Button)FindName("BtnDecimal");
            // FuncN/R/H/U/M have no KEYS since D115 — they are the entries of the
            // palette drop list, built in UpdatePaletteList(). Since 2026-08-09 that
            // list has no lane of its own: a right click on the pad opens it.

            // Set tags so we can lookup key from button in click handler
            foreach(var kvp in _buttonMap)
            {
                if(kvp.Value != null)
                {
                    kvp.Value.Tag = kvp.Key;
                }
            }
        }

        private static void OnCurrentModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = (KeypadControl)d;
            control.UpdateButtons();
        }

        /// <summary>
        /// D381: the chord name the Chords palette shows on the wide key that takes the
        /// place of 0 and the decimal key. Empty shows the key blank.
        /// </summary>
        public string ChordName
        {
            get => ChordNameKeyText.Text;
            set => ChordNameKeyText.Text = value ?? string.Empty;
        }

        /// <summary>
        /// D381: on the Chords palette, 0 and the decimal key (which carry nothing there)
        /// give way to one wide key holding the chord's name. Every other palette keeps the
        /// two keys, the decimal key being the dot on the duration palettes.
        /// </summary>
        private void UpdateChordNameKey()
        {
            bool chords = string.Equals(CurrentMode?.Name, "CHORDS", StringComparison.OrdinalIgnoreCase);
            ChordNameKey.Visibility = chords ? Visibility.Visible : Visibility.Collapsed;
            BtnNum0.Visibility = chords ? Visibility.Collapsed : Visibility.Visible;
            BtnDecimal.Visibility = chords ? Visibility.Collapsed : Visibility.Visible;

            // D381 second amendment: the lane's two Chords-palette choices in place of
            // the three lengthen modes, which have nothing to act on there.
            var lengthen = chords || CurrentMode?.HasLane == false ? Visibility.Collapsed : Visibility.Visible;
            var analysis = chords ? Visibility.Visible : Visibility.Collapsed;
            OverwriteModeButton.Visibility = lengthen;
            PushModeButton.Visibility = lengthen;
            PushAllModeButton.Visibility = lengthen;
            ChordAnalysisChordButton.Visibility = analysis;
            ChordAnalysisAllNotesButton.Visibility = analysis;
            SmallButtonLane.Columns = chords ? 2 : 3;
        }

        /// <summary>
        /// D381 second amendment: true when the Chord at the cursor window analyzes every
        /// note sounding at the edited chord's start, false (the default) when it analyzes
        /// the chord's own notes only.
        /// </summary>
        public bool ChordAnalysisAllNotes
        {
            get => ChordAnalysisAllNotesButton.IsChecked == true;
            set
            {
                ChordAnalysisAllNotesButton.IsChecked = value;
                ChordAnalysisChordButton.IsChecked = !value;
            }
        }

        /// <summary>Raised when the user picks Chord or All notes.</summary>
        public event EventHandler<bool>? ChordAnalysisAllNotesChanged;

        private void ChordAnalysisButton_Click(object sender, RoutedEventArgs e)
        {
            // One of the two is always in force: a click on the chosen one keeps it.
            ChordAnalysisAllNotes = ReferenceEquals(sender, ChordAnalysisAllNotesButton);
            ChordAnalysisAllNotesChanged?.Invoke(this, ChordAnalysisAllNotes);
        }

        /// <summary>
        /// The palette keys, in the order they are offered in the drop list. A mode
        /// that declares only some of them (the Rhythm Studio declares two) gets a
        /// list of only those. The Artifacts page that D380 listed just below Rests is
        /// gone: its keys are on the rests palette again (D380 first amendment, 2026-11-03).
        /// The Articulations page (D431, the same day) is listed in its place. The Pitches
        /// page (D555, 2026-11-28) comes last, so the others keep their places.
        /// </summary>
        private static readonly KeypadKey[] PaletteKeys =
            { KeypadKey.FuncN, KeypadKey.FuncR, KeypadKey.FuncA, KeypadKey.FuncH, KeypadKey.FuncM, KeypadKey.FuncP };

        /// <summary>Entry text in the drop list, back to the key that switches to it.</summary>
        private readonly Dictionary<string, KeypadKey> _paletteEntries = new();

        /// <summary>
        /// Rebuilds the palette list from the current mode's palette keys, and points
        /// it at the palette now showing. Rebuilt rather than bound because the mode
        /// object is replaced wholesale on every switch.
        ///
        /// The selection is set programmatically here, which a house DropList does NOT
        /// report as a user pick (D80) — so this can never loop back into a switch.
        /// </summary>
        private void UpdatePaletteList()
        {
            if (ModePaletteList == null || CurrentMode == null) return;

            _paletteEntries.Clear();
            var entries = new List<string>();
            foreach (KeypadKey key in PaletteKeys)
            {
                if (!CurrentMode.KeyDefinitions.TryGetValue(key, out var def)) continue;
                if (def.Content is not string label || string.IsNullOrWhiteSpace(label)) continue;
                _paletteEntries[label] = key;
                entries.Add(label);
            }

            ModePaletteList.ItemsSource = entries;

            // Point it at the palette showing. The name is matched outright first, then
            // by its ending, because a host may qualify its mode names — the Rhythm
            // Studio calls its palettes "RHYTHM · NOTES" and "RHYTHM · RESTS". A mode
            // with no matching entry at all (MARKERS, which is entered from the roll
            // rather than picked here) leaves the selection where it was rather than
            // blanking the box.
            string name = CurrentMode.Name ?? string.Empty;
            string? match = entries.Find(e => string.Equals(e, name, StringComparison.OrdinalIgnoreCase))
                         ?? entries.Find(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase));
            if (match != null) ModePaletteList.SelectedItem = match;
        }

        // ── The title bar's mode buttons (D382, his order 2026-10-19) ──
        //
        // One letter button per palette the mode declares — N R A C M for the piano roll (A
        // is the Articulations page since D431), N R for the Rhythm Studio —
        // in a row at the right end of the title bar, the
        // palette showing lit. They are the letter buttons D115 took off the pad's bottom
        // lane, returned to the title bar at his order with the fifth palette's letter.
        // ToggleButtons in the house on/off text look, the exclusion enforced here as the
        // bottom lane's is; the letters come from KeypadShortcut.LetterOf, the one table
        // the keyboard reads too (D382 first amendment).

        /// <summary>Each title-bar letter button with the palette key it shows and that palette's name.</summary>
        private readonly List<(ToggleButton Button, KeypadKey Key, string Label)> _modeLetterButtons = new();

        /// <summary>
        /// Rebuilds the title bar's letter buttons from the current mode's palette keys —
        /// the same source as the drop list, so the two can never disagree — and lights
        /// the one whose palette is showing. Rebuilt, like the list, because the mode
        /// object is replaced wholesale on every switch.
        /// </summary>
        private void UpdateModeLetters()
        {
            if (ModeLetterPanel == null || CurrentMode == null) return;

            ModeLetterPanel.Children.Clear();
            _modeLetterButtons.Clear();

            foreach (KeypadKey key in PaletteKeys)
            {
                if (!CurrentMode.KeyDefinitions.TryGetValue(key, out var def)) continue;
                if (def.Content is not string label || string.IsNullOrWhiteSpace(label)) continue;
                string letter = KeypadShortcut.LetterOf(key);
                if (letter.Length == 0) continue;

                var button = new ToggleButton
                {
                    Content = letter,
                    Style = (Style)FindResource("OnOffTextToggle"),
                    // D382 second amendment: no plate - the letters sit on the title bar's
                    // own grey, and only their colour says which palette shows.
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Padding = new Thickness(3, 0, 3, 0),
                    Height = 16,
                    MinWidth = 16,
                    Margin = new Thickness(2, 0, 0, 0),
                    Focusable = false,
                    Tag = key,
                    // D382 second amendment: the tooltip is the palette's name alone -
                    // Notes, Rests/Artifacts, Articulations, Chords, MIDI record.
                    ToolTip = key == KeypadKey.FuncM ? "MIDI record" : label,
                };
                // D382 second amendment: no help card here - a card would replace the short
                // tooltip on hover. The title bar's ElementExplanation describes the row.
                button.Click += ModeLetterButton_Click;
                ModeLetterPanel.Children.Add(button);
                _modeLetterButtons.Add((button, key, label));
            }

            RelightModeLetters();
        }

        /// <summary>
        /// Lights exactly the button of the palette showing, matched as the drop list
        /// matches its entry: the mode name outright, or its ending, for a host that
        /// qualifies its names ("RHYTHM · NOTES"). MARKERS, which has no letter, lights none.
        /// </summary>
        private void RelightModeLetters()
        {
            string name = CurrentMode?.Name ?? string.Empty;
            foreach (var (button, _, label) in _modeLetterButtons)
            {
                button.IsChecked = string.Equals(label, name, StringComparison.OrdinalIgnoreCase)
                                   || name.EndsWith(label, StringComparison.OrdinalIgnoreCase);
                // D382 fourth amendment: the letters are black, the palette showing teal. Set
                // here rather than by the style, whose unlit letter is white.
                button.Foreground = button.IsChecked == true
                    ? (Brush)FindResource("LightTeal")
                    : Brushes.Black;
            }
        }

        /// <summary>
        /// A letter button shows its palette by the same path as a drop list pick or the
        /// letter key. Which button is lit is decided by the palette that results, never
        /// by the click itself, so the toggle is relit after the switch.
        /// </summary>
        private void ModeLetterButton_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not ToggleButton button || button.Tag is not KeypadKey key) return;
            ExecuteKey(key);
            RelightModeLetters();
        }

        /// <summary>
        /// One entry of the list a key opens with <see cref="OpenChoiceList"/>: the text
        /// shown, the color it is shown in, and the value handed back when it is picked.
        /// </summary>
        public sealed record KeyChoice(string Label, Brush Brush, object Value);

        private Action<object>? _keyChoicePicked;

        /// <summary>
        /// Opens a list of choices just below the middle of <paramref name="key"/>, and
        /// calls <paramref name="picked"/> with the chosen entry's value when one is
        /// picked. Picking closes the list; so does a click anywhere off it (the house
        /// drop list since D80 amendment 7), and then nothing is called. An empty list
        /// opens nothing.
        /// </summary>
        public void OpenChoiceList(KeypadKey key, IReadOnlyList<KeyChoice> choices, Action<object> picked)
        {
            if (KeyChoiceList == null || choices == null || choices.Count == 0 || picked == null) return;

            _keyChoicePicked = picked;
            // Nothing selected, so that picking the entry chosen last time is still a
            // change and is reported. Set from here it is not a user pick (D80).
            KeyChoiceList.SelectedItem = null;
            KeyChoiceList.ItemsSource = choices;

            var anchor = new Point(ActualWidth / 2, ActualHeight / 2);
            if (_buttonMap.TryGetValue(key, out var button) && button != null)
            {
                try
                {
                    anchor = button.TranslatePoint(
                        new Point(button.ActualWidth / 2, button.ActualHeight / 2), KeyChoiceList);
                }
                catch { }
            }
            KeyChoiceList.OpenNearPoint(anchor);
        }

        private void KeyChoiceList_SelectedItemChanged(object? sender, EventArgs e)
        {
            if (KeyChoiceList.SelectedItem is not KeyChoice choice) return;
            var picked = _keyChoicePicked;
            KeyChoiceList.SelectedItem = null;
            try { picked?.Invoke(choice.Value); } catch { }
        }

        /// <summary>
        /// D390 fifth amendment: a mode that declares a lane list gets it in the lane in
        /// place of every button there; the row keypad's five stream terms. The chosen
        /// entry is set programmatically, which the house list does not report as a pick
        /// (D80), so showing a mode never calls the host back. After this the lane is
        /// one column wide, the list filling it; a mode without a list gets the buttons
        /// back as <see cref="UpdateChordNameKey"/> left them.
        /// </summary>
        private void UpdateLaneList()
        {
            if (LaneList == null || SmallButtonLane == null) return;
            var list = CurrentMode?.LaneList;
            if (list == null)
            {
                LaneList.Visibility = Visibility.Collapsed;
                return;
            }

            foreach (var (button, _) in LengthenModeButtons) button.Visibility = Visibility.Collapsed;
            ChordAnalysisChordButton.Visibility = Visibility.Collapsed;
            ChordAnalysisAllNotesButton.Visibility = Visibility.Collapsed;
            SmallButtonLane.Columns = 1;

            LaneList.ItemsSource = list.Entries;
            LaneList.SelectedItem = list.Selected;
            LaneList.ToolTip = string.IsNullOrWhiteSpace(list.ToolTip) ? null : list.ToolTip;
            LaneList.Visibility = Visibility.Visible;
        }

        /// <summary>The lane list's entry in force, or null when no list shows.</summary>
        public string? LaneListSelected => CurrentMode?.LaneList == null ? null : LaneList?.SelectedItem as string;

        /// <summary>Shows the lane list's entry as chosen without a pick being reported.</summary>
        public void ShowLaneListEntry(string? entry)
        {
            if (LaneList == null || CurrentMode?.LaneList == null) return;
            LaneList.SelectedItem = entry;
        }

        private void LaneList_SelectedItemChanged(object? sender, EventArgs e)
        {
            if (CurrentMode?.LaneList?.Picked is { } picked && LaneList.SelectedItem is string entry)
                picked(entry);
        }

        private void ModePaletteList_SelectedItemChanged(object? sender, EventArgs e)
        {
            if (ModePaletteList.SelectedItem is string label
                && _paletteEntries.TryGetValue(label, out KeypadKey key))
            {
                ExecuteKey(key);
            }
        }

        /// <summary>
        /// A RIGHT click anywhere in the keypad opens the palette drop list at the
        /// pointer, holding the palettes the current mode declares. His order of
        /// 2026-08-09 replaced the shift + left click of earlier the same day with
        /// this, and removed the bottom lane the list used to stand in — so a right
        /// click, the N/R/A/C/M keyboard shortcuts and the title bar's letter buttons (D382) are the ways to reach it.
        ///
        /// It is the TUNNELING preview event because the numbered keys handle their
        /// own mouse input: a bubbling handler here would never see a click that
        /// landed on a key. Marking it handled is what stops anything underneath from
        /// acting on the click, so a right click writes nothing.
        ///
        /// A right click while the list is already open closes it, so the same gesture
        /// takes it back.
        /// </summary>
        private void Keypad_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (ModePaletteList == null) return;

            e.Handled = true;

            if (ModePaletteList.IsDropDownOpen)
            {
                ModePaletteList.IsDropDownOpen = false;
                return;
            }

            // The point is given in the drop list's own coordinate space, which is what
            // OpenNearPoint anchors against — it need not lie inside the list, and since
            // the list is now a zero-size element pinned at the pad's top-left corner,
            // it never does.
            ModePaletteList.OpenNearPoint(e.GetPosition(ModePaletteList));
        }

        private void KeypadHelpButton_Click(object sender, RoutedEventArgs e)
            => Help.HelpService.Show("keypad", Window.GetWindow(this));

        private void UpdateButtons()
        {
            if (CurrentMode == null) return;

            UpdatePaletteList();
            UpdateModeLetters();
            UpdateChordNameKey();
            UpdateLaneList();

            foreach (var kvp in _buttonMap)
            {
                var key = kvp.Key;
                var btn = kvp.Value;
                if (btn == null) continue;

                if (CurrentMode.KeyDefinitions.TryGetValue(key, out var def))
                {
                    btn.Content = def.Content;
                    // Command is executed manually to allow for flashing effect before execution if needed
                    btn.ToolTip = string.IsNullOrWhiteSpace(def.ToolTip) ? null : def.ToolTip;
                }
                else
                {
                    btn.Content = string.Empty;
                    btn.ToolTip = null;
                }
            }

            RefreshKeyStates();
        }

        /// <summary>
        /// His order 2026-10-10 (D350): a key that cannot act in the surface's present
        /// state is GRAYED, and only the keys that can act are live. Each key's command
        /// answers CanExecute for the state it reads (the selection, the chord in hand);
        /// a key with no function on the palette showing is grayed too. Asked again
        /// whenever WPF suggests a requery (after clicks and key presses, and whenever
        /// the view model invalidates), after every key executed here, and whenever the
        /// palette changes.
        /// </summary>
        public void RefreshKeyStates()
        {
            if (CurrentMode == null) return;
            foreach (var kvp in _buttonMap)
            {
                var btn = kvp.Value;
                if (btn == null) continue;
                bool live = CurrentMode.KeyDefinitions.TryGetValue(kvp.Key, out var def)
                            && def.Command != null
                            && def.Command.CanExecute(def.CommandParameter);
                if (btn.IsEnabled != live) btn.IsEnabled = live;
            }

            // D547: a page that shows the selection's state lights its keys here, so they
            // follow every change the keys are re-asked after. Set only when the set changes,
            // which leaves a pressed key's flash alone.
            if (CurrentMode.LitKeys is { } litNow)
            {
                HashSet<KeypadKey> now;
                try { now = new HashSet<KeypadKey>(litNow() ?? Enumerable.Empty<KeypadKey>()); }
                catch { now = new HashSet<KeypadKey>(); }
                if (!now.SetEquals(_litKeys)) SetLitKeys(now);
            }
        }

        /// <summary>The keys lit now (D351 chord keys, D547 a note's state), for tests.</summary>
        public IReadOnlyCollection<KeypadKey> LitKeys => _litKeys;

        // Held strongly here: CommandManager.RequerySuggested keeps only a weak reference
        // to its handlers, and a lambda added directly would be collected.
        private readonly EventHandler _requerySuggestedHandler;

        private void OnKeyClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is KeypadKey key)
            {
                ExecuteKey(key);
            }
        }

        // Armed-key latch: while a marker (or other armable function) is armed, its button stays
        // highlighted in the marker cyan (0x1DDDE0 — same as the marker-mode roll cursor) until
        // the latch is cleared (marker mode ends or another key is latched).
        private static readonly SolidColorBrush LatchBrush = CreateFrozenBrush(Color.FromRgb(0x1D, 0xDD, 0xE0));
        // Normal key face — MUST match the KeypadButtonStyle Background/Foreground in KeypadControl.xaml.
        private static readonly SolidColorBrush KeyFaceBrush = CreateFrozenBrush(Color.FromRgb(0x55, 0x55, 0x55));
        private KeypadKey? _latchedKey;

        private static SolidColorBrush CreateFrozenBrush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        /// <summary>The key held highlighted as "armed" (null = none). Setting it moves the held
        /// highlight; the previous key returns to its normal look.</summary>
        public KeypadKey? LatchedKey
        {
            get => _latchedKey;
            set
            {
                if (_latchedKey == value) return;
                var previous = _latchedKey;
                _latchedKey = value;
                if (previous.HasValue) RestoreKeyVisual(previous.Value);
                if (_latchedKey.HasValue) ApplyKeyVisual(_latchedKey.Value);
            }
        }

        // D351 (his order 2026-10-10): the keys pressed into the chord in hand stay lit,
        // in the same held look as an armed key, so the pad shows what chord is being
        // built. Several may be lit at once; the host decides which.
        private readonly HashSet<KeypadKey> _litKeys = new();

        /// <summary>Lights exactly <paramref name="keys"/> (none when null or empty); every other lit key returns to its normal look.</summary>
        public void SetLitKeys(IEnumerable<KeypadKey>? keys)
        {
            var next = new HashSet<KeypadKey>(keys ?? Enumerable.Empty<KeypadKey>());
            foreach (var key in _litKeys)
                if (!next.Contains(key) && _latchedKey != key) RestoreKeyVisual(key);
            foreach (var key in next)
                ApplyKeyVisual(key);
            _litKeys.Clear();
            _litKeys.UnionWith(next);
        }

        private void ApplyKeyVisual(KeypadKey key)
        {
            if (_buttonMap.TryGetValue(key, out var btn) && btn != null)
            {
                btn.Background = LatchBrush;
                btn.Foreground = Brushes.Black;
            }
        }

        private void RestoreKeyVisual(KeypadKey key)
        {
            if (_buttonMap.TryGetValue(key, out var btn) && btn != null)
            {
                btn.Background = KeyFaceBrush;
                btn.Foreground = Brushes.White;
            }
        }

        public void HighlightKey(KeypadKey key)
        {
             if (_buttonMap.TryGetValue(key, out var btn))
             {
                 // Flash animation
                 var original = btn.Background;
                 btn.Background = Brushes.Black;
                 btn.Foreground = Brushes.White;

                 Task.Delay(100).ContinueWith(_ =>
                 {
                     Dispatcher.Invoke(() =>
                     {
                         // If this key was latched (armed) by the click, or is lit as part
                         // of the chord in hand (D351), the flash resolves into the held
                         // highlight instead of the normal look.
                         if (_latchedKey == key || _litKeys.Contains(key)) ApplyKeyVisual(key);
                         else RestoreKeyVisual(key);
                     });
                 });
             }
        }

        public void ExecuteKey(KeypadKey key)
        {
            HighlightKey(key);

            if (CurrentMode?.KeyDefinitions.TryGetValue(key, out var def) == true)
            {
                if (def.Command?.CanExecute(def.CommandParameter) == true)
                {
                    def.Command.Execute(def.CommandParameter);
                }
            }

            // The press may have changed what the other keys can do (a quality key puts
            // a chord in hand, which wakes Enter and the position keys).
            RefreshKeyStates();
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _isDragging = true;
            // A drag begun while the pad is still sliding into place (D396) takes it from where it is.
            KeypadCoordinator.SettleSlide(FindParentPopup());
            _dragStart = PointToScreen(e.GetPosition(this));
            ((UIElement)sender).CaptureMouse();
        }

        private void Header_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging) return;

            var popup = FindParentPopup();
            if (popup == null) return;

            var current = PointToScreen(e.GetPosition(this));
            var dpi = VisualTreeHelper.GetDpi(this);
            popup.HorizontalOffset += (current.X - _dragStart.X) / dpi.DpiScaleX;
            popup.VerticalOffset += (current.Y - _dragStart.Y) / dpi.DpiScaleY;
            _dragStart = current;
        }

        private void Header_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            _isDragging = false;
            ((UIElement)sender).ReleaseMouseCapture();
        }

        private Popup? FindParentPopup()
        {
            DependencyObject current = this;
            while (current != null)
            {
                if (current is Popup popup)
                    return popup;
                current = VisualTreeHelper.GetParent(current)
                          ?? LogicalTreeHelper.GetParent(current);
            }
            return null;
        }

        private void KeypadGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (sender is not Grid grid) return;

            // Compute cell size from the grid width (which is fixed by the host)
            double cellSize = grid.ActualWidth / 4.0;

            // Set each content row height to match the cell width for square buttons
            for (int i = 1; i <= 5; i++)
            {
                grid.RowDefinitions[i].Height = new GridLength(cellSize);
            }
        }
    }
}
