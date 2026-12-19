using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Controls;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The Palette Selector (D258 thirteenth amendment, his order 2026-12-18): the saved
/// palettes of one tree, System or the open composition's, chosen by the two-path
/// button in its top lane, listed under a heading for each kind of palette
/// (<see cref="PaletteKinds"/>). Open, or a double-click, hands the highlighted palette
/// back as <see cref="SelectedPalette"/>; the Delete key deletes the highlighted one
/// after the stern warning box (D258 fourth amendment). It took over the Saved palettes
/// list the Palette Creation Studio held at its left from 2026-11-28 to 2026-12-18.
/// <para>
/// It opens nothing itself: the window that opens it decides what is done with the
/// palette chosen. The Palette Creation Studio opens it for editing.
/// </para>
/// </summary>
public partial class PaletteSelectorDialog : DialogLiteWindow
{
    public PaletteSelectorDialog()
    {
        InitializeComponent();

        Loaded += (_, _) => Refresh();

        // Filled again whenever a palette is saved or deleted elsewhere.
        PaletteAssetRegistry.Instance.PalettesChanged += SavedPalettesChanged;
        PaletteCreationStudioDialog.LocalPalettesChanged += SavedPalettesChanged;
        Closed += (_, _) =>
        {
            PaletteAssetRegistry.Instance.PalettesChanged -= SavedPalettesChanged;
            PaletteCreationStudioDialog.LocalPalettesChanged -= SavedPalettesChanged;
        };
    }

    /// <summary>Where the open composition comes from; null, or a provider returning null, means none is open.</summary>
    public Func<Composition?>? CompositionProvider { get; set; }

    private Composition? OpenComposition => CompositionProvider?.Invoke();

    /// <summary>
    /// The tree and name of the palette open in the window that opened this one (the
    /// studio), drawn in teal and marked "open here"; null when none is.
    /// </summary>
    public (PaletteScope Scope, string Name)? OpenElsewhere { get; set; }

    /// <summary>The palette chosen by Open or a double-click, a copy with its tree set; null until then.</summary>
    public PaletteDefinition? SelectedPalette { get; private set; }

    /// <summary>Raised after a palette was deleted here, with the palette as it was listed.</summary>
    public event EventHandler<PaletteDefinition>? PaletteDeleted;

    /// <summary>The chrome "?" opens the studio's help page, which describes this window.</summary>
    protected override void OnHelpRequested() =>
        Help.HelpService.Show("palette-creation-studio", this);

    // ── The tree shown ────────────────────────────────────────────────────────

    private PaletteScope _tree = PaletteScope.System;

    /// <summary>The tree whose palettes the list shows; set before the window is shown to open on it.</summary>
    public PaletteScope ShownTree
    {
        get => _tree;
        set
        {
            if (_tree == value) return;
            _tree = value;
            PaletteList.SelectedItem = null;
            if (IsLoaded) Refresh();
        }
    }

    private void TreeToggle_Click(object sender, RoutedEventArgs e) =>
        ShownTree = _tree == PaletteScope.System ? PaletteScope.Local : PaletteScope.System;

    /// <summary>The toggle's label for the composition's palettes: its title, then ": Palettes".</summary>
    private static string CompositionPalettesLabel(Composition? composition) =>
        (string.IsNullOrWhiteSpace(composition?.Title) ? "Composition" : composition!.Title.Trim()) + ": Palettes";

    private void SavedPalettesChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(new Action(Refresh));

    // ── Filling the list ──────────────────────────────────────────────────────

    private static readonly Brush OpenHereBrush = Frozen(Color.FromRgb(0x1D, 0xDD, 0xE0));
    private static readonly Brush CountBrush = Frozen(Color.FromRgb(0x99, 0x99, 0x99));
    private static readonly Brush NoteBrush = Frozen(Color.FromRgb(0x77, 0x77, 0x77));

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    /// <summary>
    /// Fills the list with the palettes of the tree the toggle names, under a heading
    /// for each kind. The row highlighted before is highlighted again when it is still
    /// there. The toggle's label is set here too, so it follows the composition's title.
    /// </summary>
    internal void Refresh()
    {
        var highlighted = HighlightedPalette;
        var composition = OpenComposition;

        bool system = _tree == PaletteScope.System;
        string label = system ? "System Palettes" : CompositionPalettesLabel(composition);
        TreeToggleLabel.Text = label;
        TreeToggle.ToolTip = label;
        SplitBorderToggle.SetState(TreeToggle, system ? SplitBorderToggleState.Initial : SplitBorderToggleState.Alternate);

        PaletteList.Items.Clear();

        IReadOnlyList<PaletteDefinition> palettes;
        if (system)
        {
            palettes = PaletteAssetRegistry.Instance.GetAll();
            if (palettes.Count == 0) PaletteList.Items.Add(NoteRow("none saved"));
        }
        else if (composition is null)
        {
            palettes = Array.Empty<PaletteDefinition>();
            PaletteList.Items.Add(NoteRow("no composition open"));
        }
        else
        {
            palettes = composition.Palettes;
            if (palettes.Count == 0) PaletteList.Items.Add(NoteRow("none in this composition"));
        }

        bool first = true;
        foreach (var (kind, members) in PaletteKinds.Group(palettes, composition))
        {
            PaletteList.Items.Add(HeadingRow(kind, first));
            first = false;
            foreach (var palette in members)
                PaletteList.Items.Add(PaletteRow(palette, _tree));
        }

        if (highlighted is not null)
        {
            PaletteList.SelectedItem = PaletteList.Items.OfType<ListBoxItem>()
                .FirstOrDefault(row => row.Tag is PaletteDefinition p
                    && p.Scope == highlighted.Scope
                    && string.Equals(p.Name, highlighted.Name, StringComparison.Ordinal));
        }
        OpenButton.IsEnabled = HighlightedPalette is not null;
    }

    /// <summary>
    /// The rows the list holds, as text, for the tests and the probe: a heading as
    /// "[Rhythm]", a palette as "Rhythms (19 buttons)", a note as "none saved".
    /// </summary>
    internal IReadOnlyList<string> RowTexts =>
        PaletteList.Items.OfType<ListBoxItem>()
            .Select(System.Windows.Automation.AutomationProperties.GetName)
            .ToList();

    /// <summary>A note in place of palettes: text only, never highlighted.</summary>
    private static ListBoxItem NoteRow(string text)
    {
        var row = new ListBoxItem
        {
            Content = new TextBlock { Text = text, Foreground = NoteBrush, FontStyle = FontStyles.Italic },
            Focusable = false,
            IsHitTestVisible = false,
        };
        System.Windows.Automation.AutomationProperties.SetName(row, text);
        return row;
    }

    /// <summary>
    /// The heading of one kind, in the outline color its buttons wear on a palette (the
    /// gray of the list's other text for Mixed and Empty); it takes no click.
    /// </summary>
    private static ListBoxItem HeadingRow(PaletteKinds.Kind kind, bool first)
    {
        Brush brush = kind.Color is { } color
            ? Frozen(Color.FromRgb(color.R, color.G, color.B))
            : CountBrush;
        var row = new ListBoxItem
        {
            Content = new TextBlock
            {
                Text = kind.Heading,
                Foreground = brush,
                FontWeight = FontWeights.SemiBold,
            },
            Margin = new Thickness(0, first ? 0 : 6, 0, 0),
            Focusable = false,
            IsHitTestVisible = false,
        };
        System.Windows.Automation.AutomationProperties.SetName(row, "[" + kind.Heading + "]");
        return row;
    }

    private ListBoxItem PaletteRow(PaletteDefinition palette, PaletteScope tree)
    {
        bool openHere = IsOpenElsewhere(tree, palette.Name);

        int count = palette.Buttons.Count;
        string right = openHere ? "open in the studio" : $"{count} button{(count == 1 ? "" : "s")}";

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var name = new TextBlock
        {
            Text = palette.Name,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
        };
        var tail = new TextBlock
        {
            Text = right,
            Margin = new Thickness(6, 0, 0, 0),
            Foreground = openHere ? OpenHereBrush : CountBrush,
        };
        if (openHere)
        {
            name.Foreground = OpenHereBrush;
            name.FontWeight = FontWeights.SemiBold;
            tail.FontWeight = FontWeights.SemiBold;
        }
        Grid.SetColumn(tail, 1);
        row.Children.Add(name);
        row.Children.Add(tail);

        // The palette as the list was filled; Open hands back a copy of it.
        var stored = palette.Clone();
        stored.Scope = tree;
        var item = new ListBoxItem
        {
            Content = row,
            Tag = stored,
            Padding = new Thickness(12, 1, 2, 1),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        System.Windows.Automation.AutomationProperties.SetName(item, $"{palette.Name} ({right})");
        return item;
    }

    private bool IsOpenElsewhere(PaletteScope tree, string name) =>
        OpenElsewhere is { } open && open.Scope == tree
        && string.Equals(open.Name, name, StringComparison.Ordinal);

    private PaletteDefinition? HighlightedPalette =>
        (PaletteList.SelectedItem as ListBoxItem)?.Tag as PaletteDefinition;

    private void PaletteList_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        OpenButton.IsEnabled = HighlightedPalette is not null;

    // ── Choosing ──────────────────────────────────────────────────────────────

    private void PaletteList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        var row = ItemsControl.ContainerFromElement(PaletteList, source) as ListBoxItem;
        if (row?.Tag is not PaletteDefinition palette) return;
        Choose(palette);
    }

    private void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        if (HighlightedPalette is { } palette) Choose(palette);
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Cancel();

    /// <summary>Hands the palette back and closes the window.</summary>
    internal void Choose(PaletteDefinition palette)
    {
        SelectedPalette = palette.Clone();
        SelectedPalette.Scope = palette.Scope;
        TrySetDialogResult(true);
        if (IsVisible) Close();
    }

    // ── Deleting (D258 fourth amendment) ──────────────────────────────────────

    private void PaletteList_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != System.Windows.Input.Key.Delete) return;
        if (HighlightedPalette is not { } palette) return;

        e.Handled = true;
        DeletePalette(palette);
    }

    /// <summary>Set by a test to answer the deletion warning without a window.</summary>
    internal Func<string, bool>? ConfirmDeletionOverride { get; set; }

    /// <summary>
    /// The stern warning a deletion asks through (his words 2026-11-28): the house
    /// deletion warning box, magenta, naming the palette, its tree, what goes and that
    /// it cannot be undone.
    /// </summary>
    internal string DeletionWarning(PaletteDefinition palette)
    {
        int count = palette.Buttons.Count;
        string buttons = $"{count} button{(count == 1 ? "" : "s")}";

        string text = palette.Scope == PaletteScope.System
            ? $"DELETE the System palette \"{palette.Name}\" ({buttons})?\n\n" +
              "It is removed from the system palette store on this computer at once, " +
              "and no composition will have it again.\n\n" +
              "THIS CANNOT BE UNDONE. There is no Undo, and nothing keeps a copy."
            : $"DELETE the Local palette \"{palette.Name}\" ({buttons}) from this composition?\n\n" +
              "It is removed from the open composition at once, and from the composition's " +
              "file the next time the composition is saved.\n\n" +
              "THIS CANNOT BE UNDONE. There is no Undo; only closing the composition " +
              "without saving it would bring the palette back.";

        text += "\n\nThe assets and attributes its buttons stood for are not touched.";
        if (IsOpenElsewhere(palette.Scope, palette.Name))
            text += "\n\nIt is open in the Palette Creation Studio: what stands there stays, " +
                    "as a palette not saved, and Save would write it again.";
        return text;
    }

    /// <summary>
    /// Deletes a listed palette from its tree, after the warning box; only the box's
    /// Delete button deletes. A System palette goes from the system palette store, a
    /// Local one from the open composition, which then counts as changed. Returns true
    /// when it was deleted.
    /// </summary>
    internal bool DeletePalette(PaletteDefinition palette)
    {
        string warning = DeletionWarning(palette);
        bool confirmed = ConfirmDeletionOverride?.Invoke(warning)
            ?? MessageBoxLite.ShowConfirmOverride(
                warning,
                palette.Scope == PaletteScope.System ? "Delete a System Palette" : "Delete a Local Palette",
                this,
                overrideButtonText: "Delete",
                cancelButtonText: "Cancel",
                mode: MessageBoxLiteMode.DeletionWarning);
        if (!confirmed) return false;

        bool deleted;
        if (palette.Scope == PaletteScope.System)
        {
            deleted = PaletteAssetRegistry.Instance.Delete(palette.Name);
        }
        else
        {
            var composition = OpenComposition;
            int index = composition?.Palettes.FindIndex(p => string.Equals(p.Name, palette.Name, StringComparison.Ordinal)) ?? -1;
            deleted = index >= 0;
            if (deleted)
            {
                composition!.Palettes.RemoveAt(index);
                composition.NotePalettesChanged();
                PaletteCreationStudioDialog.NoteLocalPalettesChanged(this);
            }
        }

        if (!deleted)
        {
            MessageBoxLite.Show(
                $"\"{palette.Name}\" was not found in its tree, so nothing was deleted. The list is filled again.",
                "Palette Selector", this);
            Refresh();
            return false;
        }

        TraceLogger.LogInspectorEvent("Palettes",
            $"Deleted {palette.Scope} palette \"{palette.Name}\" in the Palette Selector.");

        if (IsOpenElsewhere(palette.Scope, palette.Name))
            OpenElsewhere = null;
        PaletteDeleted?.Invoke(this, palette);
        Refresh();
        return true;
    }

    // ── For the tests and the probe ───────────────────────────────────────────

    /// <summary>The palette a row stands for, by tree and name, the list turned to that tree first; null when none is listed.</summary>
    internal PaletteDefinition? Listed(PaletteScope tree, string name)
    {
        ShownTree = tree;
        if (!IsLoaded) Refresh();
        return PaletteList.Items.OfType<ListBoxItem>()
            .Select(row => row.Tag as PaletteDefinition)
            .FirstOrDefault(p => p is not null && p.Scope == tree && string.Equals(p.Name, name, StringComparison.Ordinal));
    }

    /// <summary>Highlights a palette by tree and name, as a click does; false when it is not listed.</summary>
    internal bool Highlight(PaletteScope tree, string name)
    {
        ShownTree = tree;
        if (!IsLoaded) Refresh();
        var row = PaletteList.Items.OfType<ListBoxItem>()
            .FirstOrDefault(r => r.Tag is PaletteDefinition p && p.Scope == tree
                && string.Equals(p.Name, name, StringComparison.Ordinal));
        PaletteList.SelectedItem = row;
        return row is not null;
    }
}
