using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// The Style Library window (ruling C155 and its amendments, 2026-11-24): at the left
    /// the index of the styles defined, each under its idiom and its kind; at the right
    /// the tab "Parameters" with the values of the style chosen. A value typed or picked
    /// is held here, its box bordered amber, until the Apply button puts it in force (no
    /// key applies a value); a value in force that differs from the shipped value has a
    /// teal border and its shipped value beside it. Restore Defaults asks, then removes
    /// his changes of the one style.
    /// </summary>
    public partial class StyleLibraryWindow : DialogLiteWindow
    {
        private static StyleLibraryWindow? _open;

        /// <summary>
        /// Opens the library's one window, or brings it to the front, and shows the
        /// style of that name (the entry that holds Palestrina, Byrd and Lassus shows
        /// Palestrina; a name the library does not hold leaves the style shown).
        /// </summary>
        public static StyleLibraryWindow ShowFor(string? styleName)
        {
            if (_open is null)
            {
                _open = new StyleLibraryWindow(StyleLibrary.Current);
                if (Application.Current?.MainWindow is { IsLoaded: true } main && !ReferenceEquals(main, _open))
                    _open.Owner = main;
                _open.Closed += (_, _) => _open = null;
                _open.Show();
            }
            else
            {
                // The window stands and may not be on screen (his report 2026-11-28: "the
                // style library button worked the first time I used it, but after that, it
                // would not reopen"): its minus button parks it, hidden, with only a label in
                // the piano roll's lane, and Activate does nothing to a hidden window. It is
                // taken out of the lane, shown, and brought to the front.
                if (!MinimizedDialogManager.TryRestore(_open) && !_open.IsVisible) _open.Show();
                if (_open.WindowState == WindowState.Minimized) _open.WindowState = WindowState.Normal;
                _open.Activate();
            }
            _open.ShowStyle(styleName);
            return _open;
        }

        private sealed record Row(Control Editor, TextBlock? Note, StyleLibraryValue Value, string Label);

        private static readonly Brush PlainBorder = Frozen(0x5A, 0x5A, 0x5A);
        private static readonly Brush ChangedBorder = Frozen(0x1D, 0xDD, 0xE0);
        private static readonly Brush TypedBorder = Frozen(0xE0, 0xA0, 0x30);
        private static readonly Brush RefusedBorder = Frozen(0xE0, 0x50, 0x50);
        private static readonly Brush LightText = Frozen(0xE8, 0xE8, 0xE8);
        private static readonly Brush GreyText = Frozen(0xA8, 0xA8, 0xA8);
        private static readonly Brush DimText = Frozen(0x77, 0x77, 0x77);

        private static Brush Frozen(byte r, byte g, byte b)
        {
            var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
            brush.Freeze();
            return brush;
        }

        private readonly StyleLibrary _library;
        private string? _style;
        /// <summary>The values typed or picked for the style shown and not applied, by path.</summary>
        private readonly Dictionary<string, object> _typed = new(StringComparer.Ordinal);
        /// <summary>Why a typed value was refused at the last Apply, by path.</summary>
        private readonly Dictionary<string, string> _refused = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Row> _rows = new(StringComparer.Ordinal);
        private readonly HashSet<string> _openGroups = new(StringComparer.Ordinal);
        private bool _filling;
        private bool _applying;

        public StyleLibraryWindow() : this(StyleLibrary.Current)
        {
        }

        public StyleLibraryWindow(StyleLibrary library)
        {
            InitializeComponent();
            _library = library;
            _library.Changed += Library_Changed;
            _library.Figures.Changed += Figures_Changed;
            Closing += Window_Closing;
            Closed += (_, _) =>
            {
                _library.Changed -= Library_Changed;
                _library.Figures.Changed -= Figures_Changed;
            };
            FillIndex();
            ShowStyle(null);
        }

        protected override void OnHelpRequested() => HelpService.Show("style-library", this);

        // ── The index ────────────────────────────────────────────────────────────

        private void FillIndex()
        {
            _filling = true;
            try
            {
                IndexList.Items.Clear();
                foreach (var group in _library.Index.GroupBy(e => (e.Idiom, e.Kind)))
                {
                    IndexList.Items.Add(HeadingItem($"{group.Key.Idiom} · {group.Key.Kind}"));
                    foreach (var entry in group) IndexList.Items.Add(EntryItem(entry));
                }
                // The chant styles come from the chant thread (C155: counterpoint side first).
                if (!_library.Index.Any(e => e.Idiom == StyleLibrary.DiatonicModality && e.Kind == StyleVoiceKind.Monophony))
                {
                    IndexList.Items.Add(HeadingItem($"{StyleLibrary.DiatonicModality} · {StyleVoiceKind.Monophony}"));
                    IndexList.Items.Add(NotAStyleItem("no style defined yet", indent: 14));
                }
            }
            finally
            {
                _filling = false;
            }
        }

        private static ListBoxItem HeadingItem(string text) => new()
        {
            Content = new TextBlock { Text = text, FontWeight = FontWeights.SemiBold, Foreground = GreyText },
            IsHitTestVisible = false,
            Focusable = false,
            Padding = new Thickness(4, 8, 4, 3),
        };

        private static ListBoxItem NotAStyleItem(string text, double indent) => new()
        {
            Content = new TextBlock { Text = text, Foreground = DimText, TextWrapping = TextWrapping.Wrap },
            IsHitTestVisible = false,
            Focusable = false,
            Padding = new Thickness(indent, 2, 4, 2),
        };

        private ListBoxItem EntryItem(StyleLibraryEntry entry)
        {
            double indent = entry.HeldBy is null ? 14 : 30;
            // The entry that holds other styles, and a style with no values yet, are
            // shown and cannot be chosen (D546: Byrd shows but cannot be picked).
            if (entry.HoldsStyles)
                return new ListBoxItem
                {
                    Content = new TextBlock { Text = entry.Name, Foreground = LightText, TextWrapping = TextWrapping.Wrap },
                    IsHitTestVisible = false,
                    Focusable = false,
                    Padding = new Thickness(indent, 2, 4, 2),
                };
            if (!entry.HasSettings) return NotAStyleItem(EntryText(entry), indent);
            return new ListBoxItem
            {
                Tag = entry.Name,
                Content = new TextBlock { Text = EntryText(entry), Foreground = LightText, TextWrapping = TextWrapping.Wrap },
                Padding = new Thickness(indent, 2, 4, 2),
            };
        }

        private string EntryText(StyleLibraryEntry entry)
        {
            string text = entry.Name;
            if (entry.School is not null) text += " · " + entry.School;
            if (entry.SameSettingsAs is not null) text += $" (reads {entry.SameSettingsAs}'s values)";
            if (!entry.HasSettings && !entry.HoldsStyles) text += " (no values yet)";
            int changed = entry.HasSettings ? _library.ChangedCount(entry.Name) : 0;
            if (changed > 0) text += $"  [{changed} changed]";
            return text;
        }

        private void RefreshIndexTexts()
        {
            foreach (var item in IndexList.Items.OfType<ListBoxItem>())
                if (item.Tag is string name && item.Content is TextBlock text && _library.Entry(name) is { } entry)
                    text.Text = EntryText(entry);
        }

        /// <summary>
        /// Shows the style of that name. The name of a collection of styles shows the
        /// first style found through it that has values; with no name, or a name that has
        /// no values, the style already shown stays, or the first style of the index is shown.
        /// </summary>
        public void ShowStyle(string? styleName)
        {
            var entry = _library.Entry(styleName);
            string? wanted = entry is { HoldsStyles: true } ? _library.Index.FirstOrDefault(e => e.HeldBy == entry.Name && e.HasSettings)?.Name
                : entry is { HasSettings: true } ? entry.Name
                : null;
            wanted ??= _style ?? _library.Index.FirstOrDefault(e => e.HasSettings)?.Name;
            var item = IndexList.Items.OfType<ListBoxItem>().FirstOrDefault(i => (string?)i.Tag == wanted);
            if (item is null || ReferenceEquals(IndexList.SelectedItem, item)) return;
            IndexList.SelectedItem = item;
            item.BringIntoView();
        }

        private void IndexList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_filling) return;
            string? chosen = (IndexList.SelectedItem as ListBoxItem)?.Tag as string;
            if (chosen == _style) return;
            if (!MayLeaveTypedValues())
            {
                // He kept the typed values: the style shown stays chosen.
                _filling = true;
                try
                {
                    IndexList.SelectedItem = IndexList.Items.OfType<ListBoxItem>().FirstOrDefault(i => (string?)i.Tag == _style);
                }
                finally
                {
                    _filling = false;
                }
                return;
            }
            _style = chosen;
            ParametersScroll.ScrollToVerticalOffset(0);
            BuildParameters(keepPlace: false);
        }

        // ── The Parameters tab ───────────────────────────────────────────────────

        private void BuildParameters(bool keepPlace = true)
        {
            double place = ParametersScroll.VerticalOffset;
            _filling = true;
            try
            {
                ParametersPanel.Children.Clear();
                _rows.Clear();
                var entry = _library.Entry(_style);
                var values = InRowOrder(_library.ValuesOf(_style));
                WriteHeading(entry, values);
                if (entry is null || values.Count == 0) return;

                var withTheirOwnBars = new HashSet<StyleLibraryValue>();
                void AddSectionBars(IEnumerable<string> sections)
                {
                    foreach (string section in sections)
                    {
                        var held = InSections(StyleLibrary.TechniquePrefix,
                            values.Where(v => ValuePath(v).StartsWith(StyleLibrary.TechniquePrefix + StyleValueTree.Separator, StringComparison.Ordinal)).ToList(),
                            v => SettingOf(ValuePath(v)).Split(StyleValueTree.Separator)[0]).FirstOrDefault(s => s.Section == section).Values;
                        if (held is null) continue;
                        AddGroup(SectionKey(StyleLibrary.TechniquePrefix, section), held);
                        withTheirOwnBars.UnionWith(held);
                    }
                }
                AddSectionBars(StyleValueSections.AtTheTopIn(_style));
                bool first = withTheirOwnBars.Count > 0;
                foreach (var value in values.Where(v => !ValuePath(v).Contains(StyleValueTree.Separator)))
                {
                    string name = Words(ValuePath(value)) + ForVoicesWords(value);
                    var row = ValueRow(value, name, name, indent: 0);
                    row.Tag = OwnValuesCategory;
                    if (first) row.Margin = new Thickness(0, 12, 0, 2);
                    first = false;
                    ParametersPanel.Children.Add(row);
                }
                AddSectionBars(StyleValueSections.BelowTheOwnValues);
                foreach (var group in values.Where(v => ValuePath(v).Contains(StyleValueTree.Separator) && !withTheirOwnBars.Contains(v))
                             .GroupBy(v => ValuePath(v).Substring(0, ValuePath(v).IndexOf(StyleValueTree.Separator))))
                    AddGroup(group.Key, group.ToList());
            }
            finally
            {
                _filling = false;
                if (ParametersPanel.Children.Count == 0) CategoryLaneText.Text = "";
            }
            UpdateButtons();
            if (keepPlace)
                Dispatcher.BeginInvoke(new Action(() => ParametersScroll.ScrollToVerticalOffset(place)), DispatcherPriority.Loaded);
            UpdateCategoryLane();
        }

        // ── A value's figure for a number of voices (ruling C224, 2027-01-01) ────
        //
        // One style for every number of voices: a value's figure for five or for six voices is a
        // row of its own, directly under the row of the value, named as the value with the number
        // of voices after it. It stands in the category and the section of its value.

        /// <summary>The path of the value a row belongs to: of a figure for a number of voices,
        /// the path of its value.</summary>
        private static string ValuePath(StyleLibraryValue value) => ValuePath(value.Path);

        private static string ValuePath(string path)
        {
            StyleLibrary.IsVoicesPath(path, out _, out string valuePath);
            return valuePath;
        }

        /// <summary>The number of voices a row's figure is for; 0 for a value's one figure.</summary>
        private static int VoicesOf(StyleLibraryValue value)
        {
            StyleLibrary.IsVoicesPath(value.Path, out int voices, out _);
            return voices;
        }

        /// <summary>A number of voices in words: "five voices".</summary>
        internal static string VoicesInWords(int voices) => voices switch
        {
            2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight",
            _ => voices.ToString(CultureInfo.InvariantCulture),
        } + " voices";

        /// <summary>What follows a value's name in the row of its figure for a number of voices;
        /// nothing in the row of its one figure.</summary>
        private static string ForVoicesWords(StyleLibraryValue value)
        {
            int voices = VoicesOf(value);
            return voices > 0 ? " · " + VoicesInWords(voices) : "";
        }

        /// <summary>The values in the order of their rows: each figure for a number of voices
        /// directly after its value's one figure; where the value has none (a table read for that
        /// number of voices only), after the last value of the same name, or of the same
        /// category.</summary>
        private static List<StyleLibraryValue> InRowOrder(IReadOnlyList<StyleLibraryValue> values)
        {
            var one = values.Where(v => VoicesOf(v) == 0).ToList();
            if (one.Count == values.Count) return one;

            static string Category(string path) => path.Split(StyleValueTree.Separator)[0];
            static string Name(string path)
            {
                string[] parts = path.Split(StyleValueTree.Separator);
                return parts[0] == StyleLibrary.TechniquePrefix && parts.Length > 2 ? parts[0] + StyleValueTree.Separator + parts[2]
                    : parts.Length > 1 ? parts[0] + StyleValueTree.Separator + parts[1] : parts[0];
            }
            var at = new Dictionary<string, int>(StringComparer.Ordinal);
            var lastOfName = new Dictionary<string, int>(StringComparer.Ordinal);
            var lastOfCategory = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < one.Count; i++)
            {
                at[one[i].Path] = i;
                lastOfName[Name(one[i].Path)] = i;
                lastOfCategory[Category(one[i].Path)] = i;
            }
            int After(StyleLibraryValue value)
            {
                string path = ValuePath(value);
                return at.TryGetValue(path, out int same) ? same
                    : lastOfName.TryGetValue(Name(path), out int named) ? named
                    : lastOfCategory.TryGetValue(Category(path), out int held) ? held
                    : int.MaxValue;
            }
            return values.Select((v, i) => (Value: v, Index: i))
                .OrderBy(x => After(x.Value)).ThenBy(x => VoicesOf(x.Value)).ThenBy(x => x.Index)
                .Select(x => x.Value).ToList();
        }

        private void WriteHeading(StyleLibraryEntry? entry, IReadOnlyList<StyleLibraryValue> values)
        {
            if (entry is null)
            {
                StyleNameText.Text = "No style chosen";
                StyleKeyText.Text = "";
                StyleNoteText.Text = "";
            }
            else
            {
                int changed = values.Count(v => v.Changed);
                StyleNameText.Text = entry.Name + (entry.School is null ? "" : " · " + entry.School);
                StyleKeyText.Text = $"{entry.Idiom} · {entry.Kind} · {values.Count} values"
                    + (changed == 0 ? ", all as shipped" : $", {changed} changed by you");
                StyleNoteText.Text =
                    entry.SameSettingsAs is { } owner
                        ? $"{entry.Name} reads {owner}'s values: a change made here is a change of {owner}'s."
                    : entry.Name == StyleLibrary.Palestrina
                        ? "Read for every number of voices. " + FiguresForVoicesNote(_library.VoicesWithFiguresOf(entry.Name))
                          + "Roman school reads these values too. A change made here changes no other style."
                    : entry.HeldBy is not null
                        ? $"Some values here are fitted to {entry.Name}'s music, provisionally. A change made here changes no other style, and no other style changes these values."
                        : "";
            }
            StyleNoteText.Visibility = StyleNoteText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;

            string file =
                _library.FilePath is null ? "No file is read: a change made here lasts until the program closes."
                : _library.FileNotRead is { } why ? "The library's file, " + _library.FilePath + ", could not be read and is left as it is ("
                    + why + "). A change made here lasts until the program closes."
                : !_library.KeepsChanges ? "This is a test copy: it reads your changed values and does not write them. A change made here lasts until this copy closes."
                : "Your changed values are kept in " + _library.FilePath + ".";
            if (_library.UnreadCount > 0)
                file += $" {_library.UnreadCount} value(s) in that file name a style or a value this copy does not have; they are left in the file.";
            FileNoteText.Text = file;
        }

        /// <summary>The sentence of a style's note that says how its figures for a number of
        /// voices are shown; nothing for a style that has none.</summary>
        internal static string FiguresForVoicesNote(IReadOnlyList<int> voices) => voices.Count == 0 ? ""
            : "A value with a row marked " + string.Join(" or ", voices.Select(v => "\"" + VoicesInWords(v) + "\""))
              + " under it is read with that figure in a passage of that many voices. ";

        /// <summary>One group of values under a bar that opens and closes it. The rows
        /// are made when the bar is first opened.</summary>
        private void AddGroup(string name, List<StyleLibraryValue> values)
        {
            var bar = new ToggleButton { Style = (Style)FindResource("GroupBar"), Tag = name };
            var body = new StackPanel { Margin = new Thickness(10, 4, 0, 6), Visibility = Visibility.Collapsed };
            bool filled = false;

            void Title() => bar.Content = (bar.IsChecked == true ? "▾  " : "▸  ") + GroupName(name) + GroupCounts(values);

            void Open()
            {
                // His order 2026-11-28: "When any one of these categories is opened, the
                // others should close unless the category selected is shift-clicked, in
                // which any open categories remain open." Not while the tab is being
                // built again, when every group that stood open is opened as it stood.
                if (!_restoringGroups && !_keepOthersOpen
                    && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) == 0)
                {
                    foreach (var other in ParametersPanel.Children.OfType<ToggleButton>())
                        if (!ReferenceEquals(other, bar) && other.IsChecked == true) other.IsChecked = false;
                    // The bars above it have closed: the opened bar is brought to the top
                    // of the list once the list has been laid out again.
                    Dispatcher.BeginInvoke(new Action(() => ScrollBarToTop(bar)), DispatcherPriority.Loaded);
                }
                if (!filled)
                {
                    bool wasFilling = _filling;
                    _filling = true;
                    try
                    {
                        if (name == StyleLibrary.TechniquePrefix) FillTechnique(body, values);
                        else
                        {
                            if (TopSection(name) is not null || !StyleValueSections.Has(name)) AddRestoreButton(body, name, GroupName(name), values);
                            if (TopSection(name) == StyleValueSections.EnteredFigures) FillEnteredFigures(body, values);
                            else if (TopSection(name) is not null) FillTechniqueRows(body, values);
                            else FillGroup(body, name, values);
                        }
                    }
                    finally
                    {
                        _filling = wasFilling;
                    }
                    filled = true;
                }
                body.Visibility = Visibility.Visible;
                _openGroups.Add(name);
                Title();
                UpdateCategoryLane();
            }

            bar.Checked += (_, _) => Open();
            bar.Unchecked += (_, _) =>
            {
                body.Visibility = Visibility.Collapsed;
                _openGroups.Remove(name);
                Title();
                UpdateCategoryLane();
            };
            HelpCard.SetTitle(bar, GroupName(name));
            HelpCard.SetParts(bar, () => WrittenUnder(TopSection(name) is { } section ? StyleValueMeanings.TopBarKey(section) : name, StyleValueMeanings.CategoryBarKey));
            HelpCard.SetSuppressionKey(bar, "StyleLibrary.GroupBar");

            Title();
            ParametersPanel.Children.Add(bar);
            ParametersPanel.Children.Add(body);
            if (_openGroups.Contains(name))
            {
                _restoringGroups = true;
                try { bar.IsChecked = true; }
                finally { _restoringGroups = false; }
            }
        }

        /// <summary>True while the tab is built again and the groups that stood open are
        /// opened as they stood: opening one of them then closes no other.</summary>
        private bool _restoringGroups;

        /// <summary>For the tests: a group opened through <see cref="OpenGroup"/> with
        /// <c>keepOthersOpen</c> closes no other, as a click with Shift held does.</summary>
        private bool _keepOthersOpen;

        /// <summary>Scrolls the list so that a group's bar stands at its top.</summary>
        private void ScrollBarToTop(ToggleButton bar)
        {
            if (!bar.IsDescendantOf(ParametersScroll)) return;
            double top = bar.TransformToAncestor(ParametersScroll).Transform(new Point(0, 0)).Y;
            ParametersScroll.ScrollToVerticalOffset(Math.Max(0, ParametersScroll.VerticalOffset + top));
        }

        /// <summary>The name shown in the lane above the list while the list stands on
        /// the values that belong to no group.</summary>
        internal const string OwnValuesCategory = "The style's own values";

        /// <summary>The category of the values at the top of the scrolling list: the group
        /// whose bar or rows cross the list's top edge, or <see cref="OwnValuesCategory"/>
        /// where the values of no group stand there.</summary>
        internal string CategoryInView()
        {
            string category = ParametersPanel.Children.Count > 0 && ParametersPanel.Children[0] is ToggleButton { Tag: string first } ? GroupName(first) : OwnValuesCategory;
            if (!ParametersPanel.IsDescendantOf(ParametersScroll)) return category;
            foreach (FrameworkElement child in ParametersPanel.Children)
            {
                if (child.Visibility != Visibility.Visible) continue;
                double top = child.TransformToAncestor(ParametersScroll).Transform(new Point(0, 0)).Y;
                // A bar counts from the moment its upper edge reaches the list's top.
                if (top > 0.5) break;
                if (child is ToggleButton bar && bar.Tag is string name) category = GroupName(name);
                else if (child.Tag is OwnValuesCategory) category = OwnValuesCategory;
            }
            return category;
        }

        private void UpdateCategoryLane()
        {
            if (_style is null || ParametersPanel.Children.Count == 0) { CategoryLaneText.Text = ""; return; }
            // After the layout that follows an opened or closed group.
            Dispatcher.BeginInvoke(new Action(() => CategoryLaneText.Text = CategoryInView()), DispatcherPriority.Loaded);
        }

        private void ParametersScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_style is null || ParametersPanel.Children.Count == 0) { CategoryLaneText.Text = ""; return; }
            CategoryLaneText.Text = CategoryInView();
        }

        private static string GroupName(string name) =>
            name == StyleLibrary.TechniquePrefix ? "Writing technique: " + Words(name) : TopSection(name) ?? Words(name);

        /// <summary>The section of the writing technique a bar of the list itself holds
        /// (<see cref="StyleValueSections.AtTheTopIn"/>, <see cref="StyleValueSections.BelowTheOwnValues"/>);
        /// null for a category's name.</summary>
        private static string? TopSection(string name) =>
            name.StartsWith(StyleLibrary.TechniquePrefix + StyleValueTree.Separator, StringComparison.Ordinal)
                ? name.Substring(StyleLibrary.TechniquePrefix.Length + 1) : null;

        /// <summary>For the tests and the picture probe: opens the group of that name
        /// (the first name of its values' paths) as a click on its bar does.</summary>
        internal void OpenGroup(string name, bool keepOthersOpen = false)
        {
            var bar = ParametersPanel.Children.OfType<ToggleButton>().FirstOrDefault(b => (string?)b.Tag == name);
            if (bar is null) return;
            _keepOthersOpen = keepOthersOpen;
            try { bar.IsChecked = true; }
            finally { _keepOthersOpen = false; }
        }

        /// <summary>For the tests: the groups whose values are shown now.</summary>
        internal IReadOnlyCollection<string> OpenGroups => _openGroups;

        /// <summary>For the tests: what the lane above the list says.</summary>
        internal string CategoryLane => CategoryLaneText.Text;

        /// <summary>For the tests and the picture probe: the control the value at that
        /// path is changed in; null while its group has not been opened.</summary>
        internal Control? EditorOf(string path) => _rows.TryGetValue(path, out var row) ? row.Editor : null;

        /// <summary>For the tests: gives up what is typed and not applied, without
        /// the question, so that a test's window closes by itself.</summary>
        internal void DiscardTypedValuesForClosing()
        {
            _typed.Clear();
            _refused.Clear();
        }

        /// <summary>For the tests: the line beside the value at that path.</summary>
        internal string? NoteOf(string path) => _rows.TryGetValue(path, out var row) ? row.Note?.Text : null;

        private string GroupCounts(List<StyleLibraryValue> values)
        {
            int changed = values.Count(v => v.Changed);
            int typed = values.Count(v => _typed.ContainsKey(v.Path));
            return $"   ({values.Count} values" + (changed > 0 ? $", {changed} changed" : "")
                + (typed > 0 ? $", {typed} typed and not applied" : "") + ")";
        }

        /// <summary>A group's rows. A value that stands under a further name (a table,
        /// a list) is put under that name as a small heading.</summary>
        private void FillGroup(StackPanel body, string name, List<StyleLibraryValue> values)
        {
            void Rows(StackPanel into, IEnumerable<StyleLibraryValue> rows)
            {
                string? heading = null;
                foreach (var value in rows)
                {
                    string[] parts = ValuePath(value).Substring(name.Length + 1).Split(StyleValueTree.Separator);
                    AddRowUnderItsHeading(into, value, parts, GroupName(name), ref heading);
                }
            }

            if (!StyleValueSections.Has(name))
            {
                Rows(body, values);
                return;
            }
            foreach (var (section, sectionValues) in InSections(name, values,
                         v => ValuePath(v).Substring(name.Length + 1).Split(StyleValueTree.Separator)[0]))
                Rows(AddSection(body, name, section, sectionValues), sectionValues);
        }

        // ── The sections of a large category (his order 2026-12-09) ──────────────

        /// <summary>The sections that stand open, as "category/section".</summary>
        private readonly HashSet<string> _openSections = new(StringComparer.Ordinal);

        private static string SectionKey(string category, string section) => category + StyleValueTree.Separator + section;

        /// <summary>A category's values by section, the sections in their written order
        /// (<see cref="StyleValueSections"/>), the values of one section in the order the
        /// section names them; the values no section names come last, in their own order.</summary>
        private static List<(string Section, List<StyleLibraryValue> Values)> InSections(
            string category, List<StyleLibraryValue> values, Func<StyleLibraryValue, string> valueName)
        {
            var result = new List<(string, List<StyleLibraryValue>)>();
            foreach (var (section, names) in StyleValueSections.Of(category))
            {
                var held = values.Where(v => names.Contains(valueName(v)))
                    .OrderBy(v => ((IList<string>)names).IndexOf(valueName(v))).ToList();
                if (held.Count > 0) result.Add((section, held));
            }
            var other = values.Where(v => StyleValueSections.SectionOf(category, valueName(v)) == StyleValueSections.Other).ToList();
            if (other.Count > 0) result.Add((StyleValueSections.Other, other));
            return result;
        }

        /// <summary>One section of a category: a bar that opens and closes the values that
        /// belong together. Returns the panel the section's rows are put in. Opening a
        /// section closes the category's other sections unless Shift is held, as the
        /// categories' own bars do.</summary>
        private StackPanel AddSection(StackPanel categoryBody, string category, string section, List<StyleLibraryValue> values)
        {
            string key = SectionKey(category, section);
            var bar = new ToggleButton { Style = (Style)FindResource("SectionBar"), Tag = key };
            var body = new StackPanel { Margin = new Thickness(14, 4, 0, 6), Visibility = Visibility.Collapsed };

            void Title() => bar.Content = (bar.IsChecked == true ? "▾  " : "▸  ") + section + GroupCounts(values);

            bar.Checked += (_, _) =>
            {
                if (!_restoringGroups && !_keepOthersOpen
                    && (System.Windows.Input.Keyboard.Modifiers & System.Windows.Input.ModifierKeys.Shift) == 0)
                {
                    foreach (var other in categoryBody.Children.OfType<ToggleButton>())
                        if (!ReferenceEquals(other, bar) && other.IsChecked == true) other.IsChecked = false;
                    Dispatcher.BeginInvoke(new Action(() => bar.BringIntoView()), DispatcherPriority.Loaded);
                }
                body.Visibility = Visibility.Visible;
                _openSections.Add(key);
                Title();
            };
            bar.Unchecked += (_, _) =>
            {
                body.Visibility = Visibility.Collapsed;
                _openSections.Remove(key);
                Title();
            };
            HelpCard.SetTitle(bar, GroupName(category) + " · " + section);
            HelpCard.SetParts(bar, () => WrittenUnder(StyleValueMeanings.SectionBarKey));
            HelpCard.SetSuppressionKey(bar, "StyleLibrary.SectionBar");

            Title();
            categoryBody.Children.Add(bar);
            categoryBody.Children.Add(body);
            if (_openSections.Contains(key))
            {
                bool restoring = _restoringGroups;
                _restoringGroups = true;
                try { bar.IsChecked = true; }
                finally { _restoringGroups = restoring; }
            }
            AddRestoreButton(body, key, GroupName(category) + " · " + section, values);
            return body;
        }

        /// <summary>
        /// "Restore These Defaults", at the top right of the values a bar opens (ruling C204 twenty-first
        /// amendment, his "We will need 'reset defaults' available for all of these"): the values under
        /// that one bar that he changed take the shipped values again, after a question; every other value of
        /// the style stays. Enabled while one of them is changed.
        /// </summary>
        private void AddRestoreButton(StackPanel body, string key, string name, List<StyleLibraryValue> values)
        {
            int changed = values.Count(v => v.Changed);
            var button = new Button
            {
                Content = "Restore These Defaults",
                Tag = RestoreTag + key,
                Style = (Style)FindResource("DarkActionButton"),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 2, 0, 4),
                IsEnabled = changed > 0,
            };
            button.Click += (_, _) =>
            {
                if (_style is null || changed == 0) return;
                string owner = _library.SettingsOwnerOf(_style) ?? _style;
                int typed = values.Count(v => _typed.ContainsKey(v.Path));
                string message =
                    $"Restore the values shipped with the program for {owner}, under \"{name}\" only?\n\n"
                    + (changed == 1 ? "The 1 value you changed there" : $"The {changed} values you changed there")
                    + " will take the shipped values again. The rest of the style is not touched." + WithRomanSchool(owner);
                if (typed > 0) message += $"\n\nThe {typed} value(s) typed there and not applied are given up too.";
                if (MessageBoxLite.ShowConfirmOverride(message, "Restore These Defaults", this, "Restore Defaults")) RestoreValues(values);
            };
            HelpCard.SetTitle(button, "Restore These Defaults");
            HelpCard.SetParts(button, () => WrittenUnder(StyleValueMeanings.RestoreBarKey));
            HelpCard.SetSuppressionKey(button, "StyleLibrary.RestoreTheseDefaults");
            body.Children.Insert(0, button);
        }

        private const string RestoreTag = "restore:";

        /// <summary>What "Restore These Defaults" does once he has said yes.</summary>
        private void RestoreValues(List<StyleLibraryValue> values)
        {
            foreach (var value in values)
            {
                _typed.Remove(value.Path);
                _refused.Remove(value.Path);
            }
            _library.RestoreDefaults(_style, values.Select(v => v.Path));
        }

        /// <summary>For the tests: the button that restores the values under that bar (a category, or
        /// "category/section"), and what it does after his yes.</summary>
        internal Button? RestoreButtonOf(string key) => Within(ParametersPanel).FirstOrDefault(b => (string?)b.Tag == RestoreTag + key);

        internal void RestoreUnder(string category, string section) => RestoreValues(
            InSections(category, _library.ValuesOf(_style).Where(v => ValuePath(v).StartsWith(category + StyleValueTree.Separator, StringComparison.Ordinal)).ToList(),
                v => category == StyleLibrary.TechniquePrefix ? SettingOf(ValuePath(v)).Split(StyleValueTree.Separator)[0] : ValuePath(v).Split(StyleValueTree.Separator)[1])
                .Single(s => s.Section == section).Values);

        private static IEnumerable<Button> Within(Panel panel) =>
            panel.Children.OfType<Button>().Concat(panel.Children.OfType<Panel>().SelectMany(Within));

        /// <summary>For the tests and the picture probe: opens that section of that
        /// category (the category is opened first) as a click on its bar does.</summary>
        internal void OpenSection(string category, string section, bool keepOthersOpen = false)
        {
            if (!_openGroups.Contains(category)) OpenGroup(category, keepOthersOpen);
            var bar = SectionBars(category).FirstOrDefault(b => (string?)b.Tag == SectionKey(category, section));
            if (bar is null) return;
            _keepOthersOpen = keepOthersOpen;
            try { bar.IsChecked = true; }
            finally { _keepOthersOpen = false; }
        }

        /// <summary>For the tests: the sections that stand open, as "category/section".</summary>
        internal IReadOnlyCollection<string> OpenSections => _openSections;

        /// <summary>For the tests: the names on the section bars of an opened category, in
        /// their order on screen, without the counts.</summary>
        internal IReadOnlyList<string> SectionsShown(string category) =>
            SectionBars(category).Select(b => ((string)b.Tag).Substring(category.Length + 1)).ToList();

        private IEnumerable<ToggleButton> SectionBars(string category)
        {
            var children = ParametersPanel.Children;
            for (int i = 0; i + 1 < children.Count; i++)
                if (children[i] is ToggleButton bar && (string?)bar.Tag == category && children[i + 1] is StackPanel body)
                    return body.Children.OfType<ToggleButton>();
            return Enumerable.Empty<ToggleButton>();
        }

        private void AddRowUnderItsHeading(StackPanel body, StyleLibraryValue value, string[] parts, string groupName, ref string? heading)
        {
            string[] words = PartsAsWords(parts);
            // The figure for a number of voices is named as its value, with the number of voices after it.
            string voices = ForVoicesWords(value);
            string whole = groupName + " · " + string.Join(" · ", words) + voices;
            if (parts.Length == 1)
            {
                heading = null;
                body.Children.Add(ValueRow(value, words[0] + voices, whole, indent: 0));
                return;
            }
            if (parts[0] != heading)
            {
                heading = parts[0];
                body.Children.Add(SmallHeading(words[0]));
            }
            body.Children.Add(ValueRow(value, string.Join(" · ", words.Skip(1)) + voices, whole, indent: 14));
        }

        private static readonly string[] VoicePlaces = { "Top voice", "Inner voices", "Bottom voice" };

        private static readonly string[] Percentiles =
            { "10th percentile", "20th percentile", "30th percentile", "40th percentile", "Median",
              "60th percentile", "70th percentile", "80th percentile", "90th percentile" };

        private static string[] Tenths(string ofWhat) =>
            new[] { "First", "Second", "Third", "Fourth", "Fifth", "Sixth", "Seventh", "Eighth", "Ninth", "Last" }
                .Select(n => $"{n} tenth {ofWhat}").ToArray();

        /// <summary>
        /// What the numbered members of a list stand for, where the code's comments
        /// say so: the list's name, then the names of its members, level by level.
        /// A list not named here shows its members' numbers.
        /// </summary>
        private static readonly Dictionary<string, string[][]> MemberNames = new(StringComparer.Ordinal)
        {
            ["NoteLengthFactorsByVoice"] = new[]
            {
                VoicePlaces,
                new[] { "1 crotchet", "2 crotchets", "3 crotchets", "4 crotchets", "6 crotchets", "8 crotchets" },
            },
            ["MovePricesByVoice"] = new[] { VoicePlaces, new[] { "Same note", "Step", "Third", "Larger leap" } },
            ["NoteLengthWeightsByPlace"] = new[]
            {
                new[]
                {
                    "Struck on the bar's first crotchet", "Struck on the bar's second crotchet",
                    "Struck on the bar's third crotchet", "Struck on the bar's fourth crotchet",
                },
            },
            ["StruckOverHeldLowestNotLeftDownPrices"] = new[]
            {
                new[] { "Semitone", "Whole tone", "Fourth", "Tritone", "Minor seventh", "Major seventh" },
            },
            ["EntryLagWeights"] = new[]
            {
                new[]
                {
                    "After 1 semibreve", "After 2 semibreves", "After 3 semibreves",
                    "After 4 semibreves", "After 5 semibreves", "After 6 semibreves",
                },
            },
            // Ruling C202: the tables that came from the planners' code.
            ["VoicesStatingWeights"] = new[]
            {
                Array.Empty<string>(),   // the number of voices of the piece, in words already
                new[] { "Two voices take the soggetto", "Three voices take the soggetto", "Four voices take the soggetto",
                    "Five voices take the soggetto", "Six voices take the soggetto" },
            },
            ["RestBeforeEntryWeights"] = new[]
            {
                Array.Empty<string>(),
                Enumerable.Range(1, 24).Select(k => k == 1 ? "A rest of 1 minim" : k == 24 ? "A rest of 24 minims or more" : $"A rest of {k} minims").ToArray(),
            },
            // Ruling C204 thirty-first amendment: the first weight is for no time at all.
            ["OpeningDistances"] = new[]
            {
                Array.Empty<string>(),
                Enumerable.Range(0, 13).Select(k => k == 0 ? "Together with the voice before it" : k == 12 ? "24 crotchets after it or more"
                    : $"{2 * k} crotchets after it").ToArray(),
            },
            ["VoicesFirstNoteWeights"] = new[]
            {
                Array.Empty<string>(),
                new[] { "On the final", "On the second degree", "On the third degree", "On the fourth degree", "On the fifth degree", "On the sixth degree", "On the seventh degree" },
            },
            ["PeakPositionShares"] = new[] { Tenths("of the phrase") },
            ["HighestPhraseFirstShares"] = new[] { Tenths("of the phrases") },
            ["HighestPhraseLastShares"] = new[] { Tenths("of the phrases") },
            ["LowestNoteAgainstTheTenors"] = new[] { Array.Empty<string>(), Percentiles },
            ["Spans"] = new[] { Array.Empty<string>(), Percentiles },
            ["MiddleAgainstTheTenorsHalfSemitones"] = new[] { Array.Empty<string>(), Percentiles },
            ["RepeatRateByTercile"] = new[] { new[] { "First third of the piece", "Second third of the piece", "Last third of the piece" } },
            ["PointLengthWeights"] = new[] { Enumerable.Range(1, 60).Select(k => $"Line {k}").ToArray() },
            ["ChainSegmentWeights"] = new[] { Enumerable.Range(1, 12).Select(k => $"Line {k}").ToArray() },
            ["LengthShares"] = new[]
            {
                new[]
                {
                    "3 short notes", "4 short notes", "5 short notes", "6 short notes",
                    "7 short notes", "8 short notes", "9 short notes", "10 or more short notes",
                },
            },
            ["LongestSweepShares"] = new[]
            {
                new[] { "1 note", "2 notes", "3 notes", "4 notes", "5 notes", "6 notes", "7 notes", "8 or more notes" },
            },
            // Ruling C204 twentieth amendment: the figures with quick notes.
            ["QuickFigureStatementCountWeights"] = new[] { Enumerable.Range(2, 7).Select(k => $"Sung {k} times").ToArray() },
            ["QuickFigureDelayWeights"] = new[] { Enumerable.Range(1, 8).Select(k => k == 1 ? "After 1 crotchet" : $"After {k} crotchets").ToArray() },
            ["QuickFigureNoteCountWeights"] = new[] { Enumerable.Range(4, 6).Select(k => $"{k} notes").ToArray() },
        };

        /// <summary>The names of a path as words, a list's numbered members by what
        /// they stand for where <see cref="MemberNames"/> says.</summary>
        internal static string[] PartsAsWords(string[] parts)
        {
            string[] words = parts.Select(Words).ToArray();
            for (int i = 0; i < parts.Length; i++)
            {
                if (!MemberNames.TryGetValue(parts[i], out var levels)) continue;
                for (int level = 0; level < levels.Length && i + 1 + level < parts.Length; level++)
                    if (int.TryParse(parts[i + 1 + level], NumberStyles.None, CultureInfo.InvariantCulture, out int number)
                        && number >= 1 && number <= levels[level].Length)
                        words[i + 1 + level] = levels[level][number - 1];
            }
            return words;
        }

        private static TextBlock SmallHeading(string text) => new()
        {
            Text = text,
            Foreground = GreyText,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 8, 0, 2),
        };

        /// <summary>The writing technique's rows: a value that is one for all modes is a
        /// row as any other; a value that differs by mode is its name over eight boxes,
        /// one a mode, each with the mode's name at its left.</summary>
        private void FillTechnique(StackPanel body, List<StyleLibraryValue> values)
        {
            foreach (var (section, sectionValues) in InSections(StyleLibrary.TechniquePrefix, values,
                         v => SettingOf(ValuePath(v)).Split(StyleValueTree.Separator)[0]))
                FillTechniqueRows(AddSection(body, StyleLibrary.TechniquePrefix, section, sectionValues), sectionValues);
        }

        private void FillTechniqueRows(StackPanel body, List<StyleLibraryValue> values)
        {
            string groupName = GroupName(StyleLibrary.TechniquePrefix);
            string? heading = null;
            // A setting's figures for a number of voices are a setting's rows of their own, after it.
            foreach (var setting in values.GroupBy(v => (Setting: SettingOf(ValuePath(v)), Voices: VoicesOf(v))))
            {
                string[] parts = setting.Key.Setting.Split(StyleValueTree.Separator);
                var all = setting.ToList();
                if (all.Count == 1 && ModeOf(ValuePath(all[0])) == StyleLibrary.AllModes)
                {
                    AddRowUnderItsHeading(body, all[0], parts, groupName, ref heading);
                    continue;
                }

                string[] words = PartsAsWords(parts);
                string voices = ForVoicesWords(all[0]);
                string label;
                if (parts.Length == 1)
                {
                    heading = null;
                    label = words[0] + voices;
                }
                else
                {
                    if (parts[0] != heading)
                    {
                        heading = parts[0];
                        body.Children.Add(SmallHeading(words[0]));
                    }
                    label = string.Join(" · ", words.Skip(1)) + voices;
                }
                string whole = groupName + " · " + string.Join(" · ", words) + voices;
                var settingName = new TextBlock
                {
                    Text = label + "  (one value for each mode)",
                    Foreground = LightText,
                    Margin = new Thickness(parts.Length == 1 ? 0 : 14, 6, 0, 2),
                    HorizontalAlignment = HorizontalAlignment.Left,
                };
                GiveMeaningCard(settingName, all[0].Path, whole);
                body.Children.Add(settingName);
                var cells = new UniformGrid { Columns = 4, Margin = new Thickness(parts.Length == 1 ? 0 : 14, 0, 0, 4) };
                foreach (string mode in ByLengthPitchTogetherWritingSettings.FittedModes)
                {
                    var value = all.FirstOrDefault(v => ModeOf(ValuePath(v)) == mode);
                    if (value is null) continue;
                    var cell = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
                    cell.Children.Add(new TextBlock
                    {
                        Text = mode,
                        Width = 98,
                        TextAlignment = TextAlignment.Right,
                        Foreground = GreyText,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 6, 0),
                    });
                    var editor = EditorFor(value, 58, whole + " · " + mode);
                    cell.Children.Add(editor);
                    _rows[value.Path] = new Row(editor, null, value, whole + " · " + mode);
                    Paint(value.Path);
                    cells.Children.Add(cell);
                }
                body.Children.Add(cells);
            }
        }

        // ── The user's own figures (ruling C204, twenty-second amendment) ────────

        private const double PictureWidth = 176, WeightWidth = 74;

        /// <summary>The bar "Entered figures": New Figure, the two numbers, and a row for every figure of the one list with its
        /// notes, its name, its two weights in this style, Edit and Delete. A figure too long for an ornament has no box
        /// for that weight.</summary>
        private void FillEnteredFigures(StackPanel body, List<StyleLibraryValue> values)
        {
            var add = FigureButton("New Figure", "new-figure", "Opens a window in which you write a figure.", () => EditFigure(null));
            // "Restore These Defaults" stands already at the top right (AddRestoreButton): the two share one line.
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, -28, 0, 4);
            body.Children.Add(add);
            string groupName = GroupName(StyleLibrary.TechniquePrefix);
            foreach (var value in values.Where(v => !IsWeight(v)))
            {
                string words = Words(SettingOf(value.Path));
                body.Children.Add(ValueRow(value, words, groupName + " · " + words, indent: 0));
            }
            if (_library.Figures.Figures.Count == 0) return;

            FrameworkElement Heading(string text, string weights)
            {
                var heading = new TextBlock { Text = text, Foreground = GreyText, FontSize = 11, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom };
                GiveMeaningCard(heading, StyleLibrary.TechniquePrefix + StyleValueTree.Separator + StyleLibrary.AllModes + StyleValueTree.Separator + weights, text);
                return heading;
            }
            var headings = FigureRow();
            Put(headings, Heading("Ornament weight", nameof(ByLengthPitchTogetherWritingSettings.EnteredOrnamentWeights)), 2);
            Put(headings, Heading("Voice to voice weight", nameof(ByLengthPitchTogetherWritingSettings.EnteredVoiceToVoiceWeights)), 3);
            headings.Margin = new Thickness(0, 8, 0, 2);
            body.Children.Add(headings);

            foreach (var figure in _library.Figures.Figures)
            {
                var row = FigureRow();
                Put(row, new FigureStaffControl
                {
                    Space = 4.2, Width = PictureWidth - 10, Height = 58, HorizontalAlignment = HorizontalAlignment.Left, Figure = figure,
                }, 0);
                Put(row, new TextBlock { Text = figure.Name, Foreground = LightText, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }, 1);
                void Weight(string path, string words, int column)
                {
                    if (values.FirstOrDefault(v => v.Path == path + figure.Name) is not { } value) return;
                    string whole = figure.Name + " · " + words;
                    var editor = EditorFor(value, WeightWidth - 14, whole);
                    _rows[value.Path] = new Row(editor, null, value, whole);
                    Paint(value.Path);
                    Put(row, editor, column);
                }
                Weight(StyleLibrary.OrnamentWeightPath, "Ornament weight", 2);
                Weight(StyleLibrary.VoiceToVoiceWeightPath, "Voice to voice weight", 3);
                Put(row, FigureButton("Edit", "edit:" + figure.Name, "Opens this figure, to change its notes or its name.", () => EditFigure(figure)), 4);
                Put(row, FigureButton("Delete", "delete:" + figure.Name, "Takes this figure out of the list. It asks first.", () => DeleteFigure(figure)), 5);
                body.Children.Add(row);
            }
        }

        private static bool IsWeight(StyleLibraryValue value) =>
            value.Path.StartsWith(StyleLibrary.OrnamentWeightPath, StringComparison.Ordinal) || value.Path.StartsWith(StyleLibrary.VoiceToVoiceWeightPath, StringComparison.Ordinal);

        private static Grid FigureRow()
        {
            var grid = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            foreach (var width in new[] { new GridLength(PictureWidth), new GridLength(1, GridUnitType.Star), new GridLength(WeightWidth), new GridLength(WeightWidth), new GridLength(52), new GridLength(66) })
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            return grid;
        }

        private static void Put(Grid grid, FrameworkElement element, int column)
        {
            Grid.SetColumn(element, column);
            grid.Children.Add(element);
        }

        private Button FigureButton(string text, string tag, string toolTip, Action pressed)
        {
            var button = new Button
            {
                Content = text, Tag = tag, ToolTip = toolTip, Style = (Style)FindResource("DarkActionButton"), Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
            };
            button.Click += (_, _) => pressed();
            return button;
        }

        private void EditFigure(EnteredFigure? figure) => new FigureWindow(_library.Figures, figure) { Owner = this }.ShowDialog();

        private void DeleteFigure(EnteredFigure figure)
        {
            if (MessageBoxLite.ShowConfirmOverride($"Delete the figure \"{figure.Name}\"?\n\nIts weights are taken out of every style. A piece composed with it keeps its own copy.",
                    "Delete", this, "Delete") && !_library.Figures.Delete(figure.Name))
                MessageBoxLite.Show("The figure was not deleted: the figures' file could not be written.", "Delete", this);
        }

        /// <summary>A weight typed for a figure and not applied goes with the figure's new name, and with the figure where it is deleted.</summary>
        private void Figures_Changed(object? sender, EnteredFiguresChangedEventArgs change)
        {
            if (change.NameBefore is { } name)
                foreach (string weights in new[] { StyleLibrary.OrnamentWeightPath, StyleLibrary.VoiceToVoiceWeightPath })
                {
                    _refused.Remove(weights + name);
                    if (!_typed.Remove(weights + name, out object? typed) || change.Now is not { } now) continue;
                    if (weights == StyleLibrary.VoiceToVoiceWeightPath || now.CanBeAnOrnament) _typed[weights + now.Name] = typed;
                }
            Library_Changed(sender, change);
        }

        /// <summary>For the tests: the button of that tag under the bar "Entered figures".</summary>
        internal Button? FigureButtonOf(string tag) => Everything(ParametersPanel).OfType<Button>().FirstOrDefault(b => (string?)b.Tag == tag);

        private static IEnumerable<UIElement> Everything(Panel panel) =>
            panel.Children.OfType<UIElement>().SelectMany(c => c is Panel inner ? Everything(inner) : new[] { c });

        private static string ModeOf(string techniquePath) =>
            techniquePath.Split(StyleValueTree.Separator)[1];

        private static string SettingOf(string techniquePath) =>
            string.Join(StyleValueTree.Separator, techniquePath.Split(StyleValueTree.Separator).Skip(2));

        /// <summary>One value's row: its name at the left, its box, and at the right a
        /// line that says where the value stands (its shipped value where it is
        /// changed; that it is typed and not applied; why it was refused).</summary>
        private FrameworkElement ValueRow(StyleLibraryValue value, string label, string wholeName, double indent)
        {
            var grid = new Grid { Margin = new Thickness(indent, 2, 0, 2) };
            // The boxes of all rows start at one place: the name takes what is left of
            // the row, the box 170, the line beside it 190.
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });

            var name = new TextBlock
            {
                Text = label,
                Foreground = LightText,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };
            GiveMeaningCard(name, value.Path, wholeName);
            grid.Children.Add(name);

            bool wide = value.Kind is StyleValueKind.Text or StyleValueKind.Choice;
            var editor = EditorFor(value, wide ? 170 : 110, wholeName);
            Grid.SetColumn(editor, 1);
            grid.Children.Add(editor);

            var note = new TextBlock
            {
                Foreground = GreyText,
                FontSize = 11,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
            };
            Grid.SetColumn(note, 2);
            grid.Children.Add(note);

            _rows[value.Path] = new Row(editor, note, value, wholeName);
            Paint(value.Path);
            return grid;
        }

        /// <summary>The control a value is changed in: a box to type in for a number or
        /// text, a tick box for yes or no, a drop list for one of a list of names.</summary>
        private Control EditorFor(StyleLibraryValue value, double width, string wholeName)
        {
            string path = value.Path;
            Control editor;
            switch (value.Kind)
            {
                case StyleValueKind.YesNo:
                {
                    var tick = new CheckBox
                    {
                        IsChecked = _typed.TryGetValue(path, out var typed) ? (bool)typed : (bool)value.Current,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Left,
                        Margin = new Thickness(0, 2, 0, 2),
                        BorderThickness = new Thickness(1),
                    };
                    tick.Click += (_, _) => Typed(path, tick.IsChecked == true);
                    editor = tick;
                    break;
                }
                case StyleValueKind.Choice:
                {
                    var list = new DropList
                    {
                        ItemsSource = value.Choices,
                        SelectedItem = _typed.TryGetValue(path, out var typed) ? (string)typed : (string)value.Current,
                        Width = width,
                        Height = 22,
                        HorizontalAlignment = HorizontalAlignment.Left,
                    };
                    list.SelectionChanged += (_, _) =>
                    {
                        if (list.SelectedItem is string picked) Typed(path, picked);
                    };
                    editor = list;
                    break;
                }
                default:
                {
                    var box = new TextBox
                    {
                        Style = (Style)FindResource("DarkField"),
                        Text = _typed.TryGetValue(path, out var typed) ? (string)typed : Shown(value.Current),
                        Width = width,
                        HorizontalAlignment = HorizontalAlignment.Left,
                    };
                    box.TextChanged += (_, _) => Typed(path, box.Text);
                    editor = box;
                    break;
                }
            }

            HelpCard.SetTitle(editor, wholeName);
            HelpCard.SetParts(editor, () =>
            {
                var parts = MeaningOf(path);
                parts.Add(HelpCardPart.Made(
                    $"**Value in force:** {ShownInWords(value.Current)}" + (value.Changed ? " (your value)" : " (the shipped value)") + "\n"
                    + $"**Shipped with the program:** {ShownInWords(value.Shipped)}"));
                parts.AddRange(WrittenUnder(StyleValueMeanings.ValueBoxKey));
                return parts;
            });
            HelpCard.SetSuppressionKey(editor, "StyleLibrary.ValueBox");
            return editor;
        }

        // ── The cards' words ─────────────────────────────────────────────────────

        /// <summary>The words written under those keys in the help page of the values, each
        /// a part that can be edited on the card (his order 2026-12-19: the Style Library's
        /// help cards are to be editable). No words of a card stand in this file but those
        /// made from the values themselves.</summary>
        private static List<HelpCardPart> WrittenUnder(params string[] keys)
        {
            var page = StyleValueMeanings.Current;
            return keys.Select(page.Under).OfType<StyleValueMeaning>().Select(StyleValueCardWords.Part).ToList();
        }

        /// <summary>
        /// What the value at that path means, for its cards (ruling C155, sixth
        /// amendment): the words written for it in the help page of the values; for
        /// a rule's weight, the rule's own name first and what its number measures
        /// last.
        /// </summary>
        private static List<HelpCardPart> MeaningOf(string path)
        {
            var meaning = StyleValueMeanings.Current.Of(path);
            if (meaning is null) return new() { HelpCardPart.Made("No meaning is written for this value yet.") };
            var parts = new List<HelpCardPart> { StyleValueCardWords.Part(meaning) };
            string rulePrefix = StyleValueMeanings.RuleWeightGroup + StyleValueTree.Separator;
            if (!path.StartsWith(rulePrefix, StringComparison.Ordinal)) return parts;
            string ruleId = path.Substring(rulePrefix.Length);
            bool wired = ModalRuleCatalogue.All.FirstOrDefault(r => r.RuleId == ruleId)?.Wired ?? true;
            parts.Insert(0, HelpCardPart.Made($"**{meaning.Heading}**"));
            parts.Add(HelpCardPart.Made(wired
                ? $"**The number:** {StyleValueMeanings.RuleWeightScale(ruleId)}"
                : "This rule is not applied by the program yet, so its number changes nothing in the music written."));
            return parts;
        }

        /// <summary>A value's name carries a card that says what the value means.</summary>
        private static void GiveMeaningCard(FrameworkElement name, string path, string wholeName)
        {
            // A figure for a number of voices means what its value means.
            path = ValuePath(path);
            HelpCard.SetTitle(name, wholeName);
            HelpCard.SetParts(name, () => MeaningOf(path));
            HelpCard.SetSuppressionKey(name, "StyleLibrary.Meaning." + StyleValueMeanings.KeyOf(path));
        }

        /// <summary>A value was typed or picked: it is held as typed where it differs
        /// from the value in force, and given up where it is that value again.</summary>
        private void Typed(string path, object typed)
        {
            if (_filling || !_rows.TryGetValue(path, out var row)) return;
            bool asInForce = typed is string text && row.Value.Kind is not StyleValueKind.Choice
                ? text.Trim() == Shown(row.Value.Current)
                : Equals(typed, row.Value.Current);
            if (asInForce) _typed.Remove(path);
            else _typed[path] = typed;
            _refused.Remove(path);
            Paint(path);
            UpdateButtons();
        }

        /// <summary>The border of a value's box and the line beside it, by where the
        /// value stands: refused, typed and not applied, changed, or as shipped.</summary>
        private void Paint(string path)
        {
            if (!_rows.TryGetValue(path, out var row)) return;
            Brush border;
            string note;
            if (_refused.TryGetValue(path, out string? why))
            {
                border = RefusedBorder;
                note = "not applied: " + why;
            }
            else if (_typed.ContainsKey(path))
            {
                border = TypedBorder;
                note = "typed, not applied";
            }
            else if (row.Value.Changed)
            {
                border = ChangedBorder;
                note = "shipped: " + ShownInWords(row.Value.Shipped);
            }
            else
            {
                border = PlainBorder;
                note = "";
            }
            row.Editor.BorderBrush = border;
            if (row.Note is not null) row.Note.Text = note;
        }

        private static string Shown(object value) => value switch
        {
            double number => number.ToString("0.######", CultureInfo.InvariantCulture),
            long whole => whole.ToString(CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
        };

        private static string ShownInWords(object value) => value switch
        {
            bool yes => yes ? "yes" : "no",
            string { Length: 0 } => "(nothing)",
            _ => Shown(value),
        };

        private static readonly Regex WordStarts = new(
            "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.CultureInvariant | RegexOptions.Compiled);

        private static readonly HashSet<string> NamesKeptCapital = new(StringComparer.Ordinal)
        {
            "Dorian", "Hypodorian", "Phrygian", "Hypophrygian", "Lydian", "Hypolydian",
            "Mixolydian", "Hypomixolydian", "Aeolian", "Hypoaeolian", "Ionian", "Hypoionian", "Cantus",
        };

        /// <summary>A name of the code written as words: "BassFourthLeapCost" is shown
        /// as "Bass fourth leap cost". A mode's name keeps its capital; a name that
        /// is not run together (a rule's name, a number) is shown as it is.</summary>
        internal static string Words(string name)
        {
            string[] words = WordStarts.Split(name);
            if (words.Length == 1) return name;
            for (int i = 1; i < words.Length; i++)
                if (!NamesKeptCapital.Contains(words[i]) && !(words[i].Length > 1 && words[i].All(char.IsUpper)))
                    words[i] = words[i].ToLowerInvariant();
            return string.Join(" ", words);
        }

        // ── The buttons ──────────────────────────────────────────────────────────

        private void UpdateButtons()
        {
            int typed = _typed.Count;
            ApplyButton.IsEnabled = typed > 0;
            ApplyButton.Content = typed == 0 ? "Apply" : typed == 1 ? "Apply 1 value" : $"Apply {typed} values";
            DiscardButton.IsEnabled = typed > 0;
            RestoreDefaultsButton.IsEnabled = _library.ChangedCount(_style) > 0;
        }

        private void ApplyButton_Click(object sender, RoutedEventArgs e) => ApplyTyped();

        /// <summary>Puts every typed value in force; a value the library refuses stays
        /// typed, its box bordered red, and a box names it with the reason.</summary>
        private void ApplyTyped()
        {
            if (_style is null || _typed.Count == 0) return;
            var refusals = new List<string>();
            _applying = true;
            try
            {
                foreach (var (path, typed) in _typed.ToList())
                {
                    string? refusal = _library.Change(_style, path, typed);
                    if (refusal is null)
                    {
                        _typed.Remove(path);
                        _refused.Remove(path);
                    }
                    else
                    {
                        _refused[path] = refusal;
                        refusals.Add((_rows.TryGetValue(path, out var row) ? row.Label : path) + "\n    " + refusal);
                    }
                }
            }
            finally
            {
                _applying = false;
            }
            RefreshIndexTexts();
            BuildParameters();
            if (refusals.Count > 0)
                MessageBoxLite.Show(
                    (refusals.Count == 1 ? "1 value was not applied:" : $"{refusals.Count} values were not applied:")
                    + "\n\n" + string.Join("\n\n", refusals)
                    + "\n\nEach is still in its box, with a red border.",
                    "Style Library", this);
        }

        private void DiscardButton_Click(object sender, RoutedEventArgs e)
        {
            if (_typed.Count == 0) return;
            string count = _typed.Count == 1 ? "the 1 value" : $"the {_typed.Count} values";
            if (!MessageBoxLite.ShowConfirmOverride(
                    $"Discard {count} you typed for {_style} and have not applied?\n\nEvery box will show again the value in force.",
                    "Style Library", this, "Discard them"))
                return;
            _typed.Clear();
            _refused.Clear();
            BuildParameters();
        }

        private void RestoreDefaultsButton_Click(object sender, RoutedEventArgs e)
        {
            int changed = _library.ChangedCount(_style);
            if (_style is null || changed == 0) return;
            string owner = _library.SettingsOwnerOf(_style) ?? _style;
            string message =
                $"Restore the values shipped with the program for {owner}?\n\n"
                + (changed == 1 ? "The 1 value you changed" : $"The {changed} values you changed")
                + " in this style will take the shipped values again. Other styles are not touched." + WithRomanSchool(owner);
            if (_typed.Count > 0)
                message += $"\n\nThe {_typed.Count} value(s) typed here and not applied are given up too.";
            if (!MessageBoxLite.ShowConfirmOverride(message, "Restore Defaults", this, "Restore Defaults")) return;
            _typed.Clear();
            _refused.Clear();
            _library.RestoreDefaults(_style);
        }

        /// <summary>Palestrina's values are Roman school's too: one set under two names. Said before a restoring.</summary>
        private static string WithRomanSchool(string owner) =>
            owner == StyleLibrary.Palestrina ? "\n\nRoman school reads the same values, so it is restored with it." : "";

        /// <summary>
        /// Where values are typed and not applied, asks what shall become of them
        /// before the style shown is left or the window closes (D212 fifth amendment:
        /// nothing of his is discarded without asking). True when he applied or
        /// discarded them; false when he keeps them and stays.
        /// </summary>
        private bool MayLeaveTypedValues()
        {
            if (_typed.Count == 0) return true;
            string count = _typed.Count == 1 ? "1 value" : $"{_typed.Count} values";
            var choice = SaveClearConfirmDialog.Show(this,
                message: $"{count} typed for {_style} are not applied.",
                title: "Style Library",
                saveLabel: "Apply them",
                discardLabel: "Discard them",
                saveToolTip: "Puts the typed values in force, then goes on.",
                discardToolTip: "Gives the typed values up, then goes on.",
                cancelToolTip: "Stays here; the typed values stay in their boxes.");
            switch (choice)
            {
                case SaveClearChoice.SaveAndClear:
                    ApplyTyped();
                    return _typed.Count == 0;
                case SaveClearChoice.ClearWithoutSave:
                    _typed.Clear();
                    _refused.Clear();
                    return true;
                default:
                    return false;
            }
        }

        private void Window_Closing(object? sender, CancelEventArgs e)
        {
            if (!MayLeaveTypedValues()) e.Cancel = true;
        }

        private void Library_Changed(object? sender, EventArgs e)
        {
            if (_applying) return;
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => Library_Changed(sender, e)));
                return;
            }
            RefreshIndexTexts();
            BuildParameters();
        }
    }
}
