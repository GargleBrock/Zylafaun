using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

namespace Zylafaun.Views.Controls;

public partial class SyllableCellEditorControl : UserControl
{
    // Persistent collection of FunctionalCellSets shown in the left list.
    private readonly ObservableCollection<FunctionalCellSet> _sets;

    // Working copy of the variants belonging to the currently-selected (or
    // newly-being-added) set. Bound to CellsListBox while the set is open
    // for editing; copied back into the set on Save Set, discarded on Cancel.
    private readonly ObservableCollection<SyllableCell> _editingCells;

    // JSON persistence for user sets. Built-in (system, M*) sets are never
    // written; user edits to a previously-system set become a user override
    // by saving with Provenance="user", which on next load wins by id over
    // the built-in entry of the same id.
    private readonly FunctionalCellSetStore _store = new();

    private bool _suppressSelectionEvents;
    private bool _suppressCellFieldEvents;
    private bool _isAddSession;
    private SyllableCell? _editingCell;

    // When set (1-9), the Cell Sets list shows only sets whose Mode equals this
    // value, and a new set's Mode combo defaults to it. Null = no filter (all
    // modes shown). The full _sets collection is kept intact underneath so
    // persistence still writes every user set regardless of the filter.
    private int? _modeFilter;

    private Button AddSetButtonControl => (Button)FindName("AddSetButton");

    /// <summary>
    /// Snapshot of the current sets. Cloned so callers can't mutate internal state.
    /// </summary>
    public ImmutableArray<FunctionalCellSet> CellSets
        => _sets.Select(s => s.Clone()).ToImmutableArray();

    public SyllableCellEditorControl()
    {
        InitializeComponent();

        // Keep the cell-set list sorted alphabetically by Id (the value shown
        // via DisplayMemberPath="Id" in the left ListBox). The underlying
        // FunctionalCellSet objects are also reordered to match, so any
        // index-based access (selection restoration after delete, etc.)
        // operates on the same alphabetical order the user sees.
        _sets = new ObservableCollection<FunctionalCellSet>(
            _store.LoadAllMerged()
                  .Select(s => s.Clone())
                  .OrderBy(s => s.Id, StringComparer.OrdinalIgnoreCase));
        _editingCells = new ObservableCollection<SyllableCell>();

        CellSetsListBox.ItemsSource = _sets;
        CellsListBox.ItemsSource = _editingCells;

        // The list binds through the collection's default view so the mode
        // filter can hide sets without removing them from _sets.
        System.Windows.Data.CollectionViewSource.GetDefaultView(_sets).Filter =
            item => _modeFilter is not int mode
                    || (item is FunctionalCellSet set && set.Mode == mode);

        ModeCombo.ItemsSource = OctoechosModeItems;
        CellKindCombo.ItemsSource = Enum.GetValues<CellKind>();
        FunctionCombo.ItemsSource = Enum.GetValues<CellFunction>();
        TargetRoleCombo.ItemsSource = Enum.GetValues<CellTargetRole>();

        WireCellFieldEvents();

        // Open with no set selected; the user must explicitly choose or Add.
        LoadSet(null);
    }

    /// <summary>
    /// The mode (1-9) the Cell Sets list is restricted to, or null for no
    /// restriction. Setting it re-filters the list; if the currently-selected
    /// set is filtered out, the selection and the editing form are cleared.
    /// A new set's Mode combo defaults to this value while it is set.
    /// </summary>
    public int? ModeFilter
    {
        get => _modeFilter;
        set
        {
            if (_modeFilter == value)
                return;

            _modeFilter = value;
            System.Windows.Data.CollectionViewSource.GetDefaultView(_sets).Refresh();

            if (CellSetsListBox.SelectedItem is FunctionalCellSet selected
                && _modeFilter is int mode && selected.Mode != mode)
            {
                _suppressSelectionEvents = true;
                try { CellSetsListBox.SelectedItem = null; }
                finally { _suppressSelectionEvents = false; }
                LoadSet(null);
            }
        }
    }

    /// <summary>
    /// Replace the editor's sets with a fresh, cloned copy.
    /// </summary>
    public void LoadCellSets(IEnumerable<FunctionalCellSet> sets)
    {
        _sets.Clear();
        foreach (var set in sets.Select(s => s.Clone())
                                .OrderBy(s => s.Id, StringComparer.OrdinalIgnoreCase))
            _sets.Add(set);

        CellSetsListBox.SelectedItem = null;
        LoadSet(null);
    }

    /// <summary>
    /// Insert <paramref name="set"/> into <see cref="_sets"/> at the position
    /// that keeps the collection alphabetically ordered (case-insensitive) by
    /// <see cref="FunctionalCellSet.Id"/>. The visible list shares the same
    /// ordering because <c>CellSetsListBox</c> is bound directly to <c>_sets</c>.
    /// </summary>
    private int InsertSetSorted(FunctionalCellSet set)
    {
        int i = 0;
        while (i < _sets.Count
               && string.Compare(_sets[i].Id, set.Id, StringComparison.OrdinalIgnoreCase) < 0)
            i++;
        _sets.Insert(i, set);
        return i;
    }

    /// <summary>
    /// Re-sort <see cref="_sets"/> alphabetically by Id, preserving the
    /// currently-selected item. Called after a save that may have changed
    /// the selected set's Id (which is the title shown in the list).
    /// </summary>
    private void ResortSets()
    {
        var selected = CellSetsListBox.SelectedItem as FunctionalCellSet;
        var ordered = _sets.OrderBy(s => s.Id, StringComparer.OrdinalIgnoreCase).ToList();
        for (int i = 0; i < ordered.Count; i++)
        {
            int currentIndex = _sets.IndexOf(ordered[i]);
            if (currentIndex != i)
                _sets.Move(currentIndex, i);
        }
        if (selected != null)
            CellSetsListBox.SelectedItem = selected;
    }

    // ---------- Set list interactions ----------

    private void CellSetsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelectionEvents)
            return;

        if (_isAddSession)
            return;

        LoadSet(CellSetsListBox.SelectedItem as FunctionalCellSet);
    }

    private void AddSet_Click(object sender, RoutedEventArgs e)
    {
        _isAddSession = true;
        AddSetButtonControl.Tag = "Adding";

        _suppressSelectionEvents = true;
        try { CellSetsListBox.SelectedItem = null; }
        finally { _suppressSelectionEvents = false; }

        ClearFormForNewSet();
        SetEditorEnabled(true);
        SelectedSetTitle.Text = "New Cell Set";
        SelectedSetTitle.Visibility = Visibility.Visible;
    }

    private void DuplicateSet_Click(object sender, RoutedEventArgs e)
    {
        if (CellSetsListBox.SelectedItem is not FunctionalCellSet selected)
            return;

        var copy = selected.Clone();
        copy.Id = NextCopyId(selected.Id);
        copy.Provenance = "user";
        InsertSetSorted(copy);
        CellSetsListBox.SelectedItem = copy;
        PersistUserSets();
    }

    private void DeleteSet_Click(object sender, RoutedEventArgs e)
    {
        if (CellSetsListBox.SelectedItem is not FunctionalCellSet selected)
            return;

        int index = CellSetsListBox.SelectedIndex;
        _sets.Remove(selected);
        PersistUserSets();

        // Items.Count is the VISIBLE count (the mode-filtered view), which is
        // the index space SelectedIndex addresses — not _sets.Count.
        if (CellSetsListBox.Items.Count == 0)
        {
            EndAddSession();
            LoadSet(null);
            return;
        }

        CellSetsListBox.SelectedIndex = Math.Min(index, CellSetsListBox.Items.Count - 1);
    }

    // ---------- Variant list interactions ----------

    private void CellsListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => LoadCellIntoEditor(CellsListBox.SelectedItem as SyllableCell);

    private void AddCell_Click(object sender, RoutedEventArgs e)
    {
        // Only allowed once a set is being edited (existing or new).
        if (!IsEditingASet())
            return;

        var variant = new SyllableCell
        {
            FinalRelative = ImmutableArray<int>.Empty,
            PitchSequence = ImmutableArray<string>.Empty,
            Weight = 1.0
        };
        _editingCells.Add(variant);
        CellsListBox.SelectedItem = variant;
    }

    private void DeleteCell_Click(object sender, RoutedEventArgs e)
    {
        if (CellsListBox.SelectedItem is not SyllableCell selected)
            return;

        int index = CellsListBox.SelectedIndex;
        _editingCells.Remove(selected);
        RefreshCellList();

        if (_editingCells.Count == 0)
        {
            LoadCellIntoEditor(null);
            return;
        }

        CellsListBox.SelectedIndex = Math.Min(index, _editingCells.Count - 1);
    }

    // ---------- Save / Cancel ----------

    private void SaveSet_Click(object sender, RoutedEventArgs e)
        => SaveCurrentSet();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        // Discard the working copy: clear the form, deselect the list, and end any add session.
        ClearFormForNewSet();
        EndAddSession();

        _suppressSelectionEvents = true;
        try { CellSetsListBox.SelectedItem = null; }
        finally { _suppressSelectionEvents = false; }

        SetEditorEnabled(false);
        SelectedSetTitle.Visibility = Visibility.Hidden;
    }

    // ---------- Loading state into the form ----------

    private void LoadSet(FunctionalCellSet? set)
    {
        _suppressSelectionEvents = true;
        _suppressCellFieldEvents = true;
        try
        {
            bool enabled = set != null;
            SetEditorEnabled(enabled);

            SetIdTextBox.Text = set?.Id ?? string.Empty;
            CellKindCombo.SelectedItem = set?.CellKind ?? CellKind.Unknown;
            ModeCombo.SelectedItem = set?.Mode is >= 1 and <= 9
                ? OctoechosModeItems[set!.Mode - 1]
                : null;
            ModeFinalTextBox.Text = set?.ModeFinal ?? string.Empty;
            FunctionCombo.SelectedItem = set?.Function ?? CellFunction.Unknown;
            TargetRoleCombo.SelectedItem = set?.TargetRole ?? CellTargetRole.Unknown;
            TargetPitchTextBox.Text = set?.TargetPitch ?? string.Empty;
            TargetOffsetTextBox.Text = set?.TargetOffsetFromFinal.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
            SetWeightTextBox.Text = (set?.Weight ?? 1.0).ToString(CultureInfo.InvariantCulture);
            ProvenanceText.Text = set?.Provenance ?? "user";

            _editingCells.Clear();
            if (set is not null)
            {
                foreach (var v in set.Cells)
                    _editingCells.Add(v.Clone());
            }

            SelectedSetTitle.Text = "Selected Cell Set";
            SelectedSetTitle.Visibility = set is not null ? Visibility.Visible : Visibility.Hidden;
        }
        finally
        {
            _suppressSelectionEvents = false;
            _suppressCellFieldEvents = false;
        }

        // Auto-select the first variant if one exists, otherwise clear the variant editor.
        if (_editingCells.Count > 0)
            CellsListBox.SelectedIndex = 0;
        else
            LoadCellIntoEditor(null);
    }

    private void LoadCellIntoEditor(SyllableCell? variant)
    {
        _editingCell = variant;
        _suppressCellFieldEvents = true;
        try
        {
            CellOffsetsTextBox.Text = FormatDegrees(variant?.FinalRelative ?? ImmutableArray<int>.Empty);
            CellPitchNamesTextBox.Text = ComputePitchNames(
                variant?.FinalRelative ?? ImmutableArray<int>.Empty,
                ModeFinalTextBox.Text);
            CellWeightTextBox.Text = (variant?.Weight ?? 1.0).ToString(CultureInfo.InvariantCulture);
            CellSyllablesTextBox.Text = FormatDegrees(variant?.SyllableGroups ?? ImmutableArray<int>.Empty);
            CellAccentTextBox.Text = variant is { SyllableGroups.IsDefaultOrEmpty: false, AccentedGroup: int accent }
                ? accent.ToString(CultureInfo.InvariantCulture)
                : string.Empty;

            // Per-cell editor inputs follow the cell, not the set: they're enabled
            // when there is an actual cell to edit. Add Cell auto-selects the new
            // cell so this becomes true immediately after that click.
            bool enabled = variant != null;
            CellOffsetsTextBox.IsEnabled = enabled;
            CellWeightTextBox.IsEnabled = enabled;
            CellSyllablesTextBox.IsEnabled = enabled;
            CellAccentTextBox.IsEnabled = enabled;
            SelectedCellTitle.Visibility = enabled ? Visibility.Visible : Visibility.Hidden;
        }
        finally
        {
            _suppressCellFieldEvents = false;
        }
    }

    // ---------- Saving ----------

    private bool SaveCurrentSet()
    {
        FunctionalCellSet? target = _isAddSession ? null : CellSetsListBox.SelectedItem as FunctionalCellSet;

        string id = SetIdTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(id))
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Set Id is required.", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (!id.EndsWith("_Cells", StringComparison.Ordinal))
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Set Id must end with \"_Cells\".", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (_sets.Any(s => !ReferenceEquals(s, target)
                          && string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)))
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Set Id must be unique.", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (ModeCombo.SelectedItem is not ModeComboItem modeItem)
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Mode must be selected.", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (!int.TryParse(TargetOffsetTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int targetOffset))
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Target Offset must be an integer.", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (!TryParsePositiveDouble(SetWeightTextBox.Text, out double setWeight))
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Set Weight must be a non-negative number.", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        // Validate every variant in the working copy. The currently-selected variant's
        // pending field edits are flushed into the working copy before validation.
        if (!FlushSelectedCellFromForm(out string? variantError))
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Selected cell: {variantError}", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        // D462 fifth amendment: every cell's syllables must lie on its notes as they now stand
        // (a cell's notes may have been changed after its syllables were written).
        foreach (var cell in _editingCells)
        {
            if (SyllableCell.SyllablesFault(cell.FinalRelative, cell.SyllableGroups, cell.AccentedGroup) is string fault)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Cell {FormatDegrees(cell.FinalRelative)}: {fault}", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        // Validate the variants collection itself: at least one variant required, all weights >= 0.
        if (_editingCells.Count == 0)
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("A set must contain at least one cell.", "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        if (target is null)
        {
            target = new FunctionalCellSet();
            InsertSetSorted(target);
        }

        target.Id = id;
        target.CellKind = CellKindCombo.SelectedItem is CellKind kind ? kind : CellKind.Unknown;
        target.Mode = modeItem.Mode;
        target.ModeFinal = ModeFinalTextBox.Text.Trim();
        target.Function = FunctionCombo.SelectedItem is CellFunction function ? function : CellFunction.Unknown;
        target.TargetRole = TargetRoleCombo.SelectedItem is CellTargetRole role ? role : CellTargetRole.Unknown;
        target.TargetPitch = TargetPitchTextBox.Text.Trim();
        target.TargetOffsetFromFinal = targetOffset;
        target.Weight = setWeight;

        // Once the user saves a set we treat it as user-owned, even if its id
        // still carries the system M*-prefix. This is what lets edits to a
        // built-in set actually survive across sessions: only user-provenance
        // sets are written by FunctionalCellSetStore, and on next load they
        // override the corresponding built-in entry by id.
        target.Provenance = "user";
        ProvenanceText.Text = target.Provenance;

        // Snapshot the working variants into the set.
        target.Cells = _editingCells.Select(v => v.Clone()).ToImmutableArray();

        // The set's Id (the title shown in the left list) may have changed
        // during this save, so re-sort the collection alphabetically to
        // keep the list and its underlying objects in agreed order.
        ResortSets();
        CellSetsListBox.Items.Refresh();
        EndAddSession();
        PersistUserSets();

        // Clear the right pane: the user requested that after the data is
        // committed to the selected set on the left, all fields and the title
        // are cleared, leaving the editor ready for the next entry.
        _suppressSelectionEvents = true;
        try { CellSetsListBox.SelectedItem = null; }
        finally { _suppressSelectionEvents = false; }
        ClearFormForNewSet();
        SetEditorEnabled(false);
        SelectedSetTitle.Visibility = Visibility.Hidden;

        return true;
    }

    private bool FlushSelectedCellFromForm(out string? error)
    {
        error = null;
        if (_editingCell is null)
            return true;

        if (!TryParseInts(CellOffsetsTextBox.Text, out var degrees))
        {
            error = "pitch offsets must be comma-separated integers.";
            return false;
        }

        if (!TryParsePositiveDouble(CellWeightTextBox.Text, out double weight))
        {
            error = "weight must be a non-negative number.";
            return false;
        }

        if (!TryParseSyllables(degrees, out var groups, out int? accented, out error))
            return false;

        _editingCell.FinalRelative = degrees;
        // PitchSequence is a derived view of (degrees + ModeFinal); store it as
        // text tokens so consumers don't have to recompute. Empty when no final.
        _editingCell.PitchSequence = ParseStrings(ComputePitchNames(degrees, ModeFinalTextBox.Text));
        _editingCell.Weight = weight;
        _editingCell.SyllableGroups = groups;
        _editingCell.AccentedGroup = accented;
        RefreshCellList();
        return true;
    }

    // ---------- Helpers ----------

    private bool IsEditingASet()
        => _isAddSession || CellSetsListBox.SelectedItem is FunctionalCellSet;

    private void SetEditorEnabled(bool enabled)
    {
        SetIdTextBox.IsEnabled = enabled;
        CellKindCombo.IsEnabled = enabled;
        ModeCombo.IsEnabled = enabled;
        ModeFinalTextBox.IsEnabled = enabled;
        FunctionCombo.IsEnabled = enabled;
        TargetRoleCombo.IsEnabled = enabled;
        TargetPitchTextBox.IsEnabled = enabled;
        TargetOffsetTextBox.IsEnabled = enabled;
        SetWeightTextBox.IsEnabled = enabled;
        // Note: CellsListBox and the per-cell text boxes are intentionally NOT
        // gated here. Disabling the ListBox flips it to its disabled visual,
        // which the Aero theme paints white over our dark background; and the
        // per-cell text boxes must remain enabled while a set is being edited
        // so the user can type into them after clicking Add. Their effective
        // editability is governed instead by whether _editingCell is set
        // (see LoadCellIntoEditor) and by IsEditingASet for Add Cell.
    }

    private void ClearFormForNewSet()
    {
        _suppressSelectionEvents = true;
        _suppressCellFieldEvents = true;
        try
        {
            SetIdTextBox.Text = string.Empty;
            CellKindCombo.SelectedItem = CellKind.Unknown;
            // A new set defaults to the mode the list is filtered to, so a set
            // created under an active filter stays visible after Save.
            ModeCombo.SelectedItem = _modeFilter is >= 1 and <= 9
                ? OctoechosModeItems[_modeFilter.Value - 1]
                : null;
            ModeFinalTextBox.Text = string.Empty;
            FunctionCombo.SelectedItem = CellFunction.Unknown;
            TargetRoleCombo.SelectedItem = CellTargetRole.Unknown;
            TargetPitchTextBox.Text = string.Empty;
            TargetOffsetTextBox.Text = string.Empty;
            SetWeightTextBox.Text = "1";
            ProvenanceText.Text = "user";
            _editingCells.Clear();
        }
        finally
        {
            _suppressSelectionEvents = false;
            _suppressCellFieldEvents = false;
        }

        LoadCellIntoEditor(null);
    }

    private void EndAddSession()
    {
        _isAddSession = false;
        AddSetButtonControl.Tag = null;
    }

    /// <summary>
    /// Write the current user-provenance subset of <see cref="_sets"/> to the JSON
    /// store. Called after every mutation that should survive a restart so the
    /// user never has to think about saving cells.
    /// </summary>
    private void PersistUserSets()
    {
        try
        {
            _store.SaveUserSets(_sets);

            // Live-refresh the process-wide cell catalog so the chant generator
            // sees the user's edits on the very next phrase, without requiring
            // a restart. The merge is sub-millisecond and the provider's lock
            // is uncontended in normal use, so this is safe to call from the
            // UI thread inside the persistence path.
            CellCatalogProvider.Default.Refresh();
        }
        catch (Exception ex)
        {
            // Persistence is best-effort; surface the failure but don't take
            // down the editor session over a transient I/O error.
            Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Could not save cell sets: {ex.Message}",
                "Cell Set Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// Wire variant-field events so typing in the variant editor immediately updates
    /// the working copy. We only mutate <see cref="_editingCell"/>; the underlying
    /// set is touched only when Save Set is pressed.
    /// </summary>
    private void WireCellFieldEvents()
    {
        // Live-update the read-only Pitch Names box as the user types offsets,
        // and commit working-copy state on focus loss.
        CellOffsetsTextBox.TextChanged += (_, _) =>
        {
            if (_suppressCellFieldEvents) return;
            CellPitchNamesTextBox.Text = TryParseInts(CellOffsetsTextBox.Text, out var degrees)
                ? ComputePitchNames(degrees, ModeFinalTextBox.Text)
                : string.Empty;
        };
        ModeFinalTextBox.TextChanged += (_, _) =>
        {
            if (_suppressCellFieldEvents) return;
            CellPitchNamesTextBox.Text = TryParseInts(CellOffsetsTextBox.Text, out var degrees)
                ? ComputePitchNames(degrees, ModeFinalTextBox.Text)
                : string.Empty;
        };
        CellOffsetsTextBox.LostFocus += (_, _) => CommitCellFieldsSilently();
        CellWeightTextBox.LostFocus += (_, _) => CommitCellFieldsSilently();
        CellSyllablesTextBox.LostFocus += (_, _) => CommitCellFieldsSilently();
        CellAccentTextBox.LostFocus += (_, _) => CommitCellFieldsSilently();
    }

    private void CommitCellFieldsSilently()
    {
        if (_suppressCellFieldEvents || _editingCell is null)
            return;

        // Best-effort live update. Validation errors are surfaced again at Save Set time.
        if (TryParseInts(CellOffsetsTextBox.Text, out var degrees))
        {
            _editingCell.FinalRelative = degrees;
            _editingCell.PitchSequence = ParseStrings(ComputePitchNames(degrees, ModeFinalTextBox.Text));
        }
        if (TryParsePositiveDouble(CellWeightTextBox.Text, out double weight))
        {
            _editingCell.Weight = weight;
        }
        // The syllables are kept only when they can be laid on the notes as they now stand;
        // a fault is said at Save.
        if (TryParseSyllables(_editingCell.FinalRelative, out var groups, out int? accented, out _))
        {
            _editingCell.SyllableGroups = groups;
            _editingCell.AccentedGroup = accented;
        }
        RefreshCellList();
    }

    private void RefreshCellList()
    {
        // ListBox items are mutable SyllableCell instances; force refresh of the
        // displayed strings (driven by ToString below) after in-place edits.
        CellsListBox.Items.Refresh();
    }

    private string NextCopyId(string sourceId)
    {
        string baseId = string.IsNullOrWhiteSpace(sourceId) ? "X1_Cells" : sourceId.Trim();
        // Insert _COPY_n before the trailing _Cells suffix when present.
        string stem = baseId.EndsWith("_Cells", StringComparison.Ordinal)
            ? baseId[..^"_Cells".Length]
            : baseId;

        int number = 1;
        string candidate;
        do
        {
            candidate = $"{stem}_COPY_{number}_Cells";
            number++;
        } while (_sets.Any(s => string.Equals(s.Id, candidate, StringComparison.OrdinalIgnoreCase)));

        return candidate;
    }

    /// <summary>
    /// True when the prefix before the first underscore looks like <c>M1..M9</c>.
    /// Used to derive provenance from the canonical id.
    /// </summary>
    private static bool HasNumericSuffixBeforeUnderscore(string id)
    {
        int underscore = id.IndexOf('_');
        if (underscore <= 1)
            return false;

        string prefix = id[..underscore];
        return prefix.Length >= 2
            && (prefix[0] == 'M' || prefix[0] == 'm')
            && int.TryParse(prefix[1..], NumberStyles.None, CultureInfo.InvariantCulture, out int mode)
            && mode is >= 1 and <= 9;
    }

    // Combined-form serializer for a variant's pitch offsets: degrees first,
    // optional pitch names in parentheses. Examples:
    //   "4, 3, 4 (A, G, A)"     -- degrees with pitches
    //   "2, 1, 0"               -- degrees only
    //   ""                      -- empty
    private static string FormatOffsets(ImmutableArray<int> degrees, ImmutableArray<string> pitches)
    {
        if (degrees.IsDefaultOrEmpty)
            return string.Empty;

        string degreePart = string.Join(", ", degrees);
        if (pitches.IsDefaultOrEmpty)
            return degreePart;

        return $"{degreePart} ({string.Join(", ", pitches)})";
    }

    // Degrees-only form for the Pitch Offsets text box. Names are now shown
    // separately in the read-only Pitch Names field.
    private static string FormatDegrees(ImmutableArray<int> degrees)
        => degrees.IsDefaultOrEmpty ? string.Empty : string.Join(", ", degrees);

    // Derive note names from a degree sequence and the set's Mode Final letter
    // (A-G). Each degree is treated as a diatonic step offset from the final
    // along the natural-letter alphabet; +1 = next letter up (A->B), -1 = next
    // letter down (A->G), 0 = the final itself. No accidentals are applied
    // because the offsets in this editor are purely diatonic step counts.
    private static string ComputePitchNames(ImmutableArray<int> degrees, string modeFinalText)
    {
        if (degrees.IsDefaultOrEmpty)
            return string.Empty;

        string trimmed = (modeFinalText ?? string.Empty).Trim();
        if (trimmed.Length == 0)
            return string.Empty;

        char finalLetter = char.ToUpperInvariant(trimmed[0]);
        if (finalLetter < 'A' || finalLetter > 'G')
            return string.Empty;

        int finalIndex = finalLetter - 'A';
        var names = new string[degrees.Length];
        for (int i = 0; i < degrees.Length; i++)
        {
            // Modulo 7 with positive normalization so negative offsets wrap
            // correctly (e.g., A with offset -1 -> G).
            int letterIndex = ((finalIndex + degrees[i]) % 7 + 7) % 7;
            names[i] = ((char)('A' + letterIndex)).ToString();
        }

        return string.Join(", ", names);
    }

    private static bool TryParseOffsets(
        string text,
        out ImmutableArray<int> degrees,
        out ImmutableArray<string> pitches,
        out string? error)
    {
        degrees = ImmutableArray<int>.Empty;
        pitches = ImmutableArray<string>.Empty;
        error = null;

        text = (text ?? string.Empty).Trim();
        if (text.Length == 0)
            return true;

        string degreePart;
        string? pitchPart = null;

        int openParen = text.IndexOf('(');
        if (openParen >= 0)
        {
            int closeParen = text.LastIndexOf(')');
            if (closeParen <= openParen)
            {
                error = "missing closing ')' for pitch names.";
                return false;
            }

            degreePart = text[..openParen].Trim();
            pitchPart = text.Substring(openParen + 1, closeParen - openParen - 1).Trim();
        }
        else
        {
            degreePart = text;
        }

        if (!TryParseInts(degreePart, out degrees))
        {
            error = "degrees must be comma-separated integers.";
            degrees = ImmutableArray<int>.Empty;
            return false;
        }

        if (pitchPart is not null)
        {
            pitches = ParseStrings(pitchPart);
            if (pitches.Length != 0 && pitches.Length != degrees.Length)
            {
                error = "pitch count must match degree count.";
                degrees = ImmutableArray<int>.Empty;
                pitches = ImmutableArray<string>.Empty;
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// D462 fifth amendment: the Notes per syllable and Accented syllable boxes read against the
    /// cell's notes. Both empty is no syllables said. False, with the fault in words, when the
    /// boxes cannot be laid on the notes (<see cref="SyllableCell.SyllablesFault"/>).
    /// </summary>
    private bool TryParseSyllables(ImmutableArray<int> notes, out ImmutableArray<int> groups, out int? accented, out string? error)
    {
        accented = null;
        if (!TryParseInts(CellSyllablesTextBox.Text, out groups))
        {
            groups = ImmutableArray<int>.Empty;
            error = "notes per syllable must be comma-separated whole numbers.";
            return false;
        }
        string accentText = CellAccentTextBox.Text.Trim();
        if (accentText.Length > 0)
        {
            if (!int.TryParse(accentText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int a))
            {
                error = "the accented syllable must be a whole number.";
                return false;
            }
            accented = a;
        }
        error = SyllableCell.SyllablesFault(notes, groups, accented);
        return error is null;
    }

    private static bool TryParsePositiveDouble(string text, out double value)
    {
        if (double.TryParse((text ?? string.Empty).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !double.IsNaN(value)
            && !double.IsInfinity(value)
            && value >= 0.0)
        {
            return true;
        }

        value = 0.0;
        return false;
    }

    private static bool TryParseInts(string text, out ImmutableArray<int> values)
    {
        var builder = ImmutableArray.CreateBuilder<int>();
        foreach (string token in SplitTokens(text))
        {
            if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
            {
                values = ImmutableArray<int>.Empty;
                return false;
            }

            builder.Add(value);
        }

        values = builder.ToImmutable();
        return true;
    }

    private static ImmutableArray<string> ParseStrings(string text)
        => SplitTokens(text).ToImmutableArray();

    private static IEnumerable<string> SplitTokens(string text)
        => (text ?? string.Empty)
            .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // Octoechos plus the post-Gregorian extension mode 9 (Aeolian); item index
    // is Mode - 1, which LoadSet relies on.
    private static readonly ImmutableArray<ModeComboItem> OctoechosModeItems = ImmutableArray.Create(
        new ModeComboItem("M", 1, "Dorian"),
        new ModeComboItem("M", 2, "Hypodorian"),
        new ModeComboItem("M", 3, "Phrygian"),
        new ModeComboItem("M", 4, "Hypophrygian"),
        new ModeComboItem("M", 5, "Lydian"),
        new ModeComboItem("M", 6, "Hypolydian"),
        new ModeComboItem("M", 7, "Mixolydian"),
        new ModeComboItem("M", 8, "Hypomixolydian"),
        new ModeComboItem("M", 9, "Aeolian"));

    private sealed record ModeComboItem(string Prefix, int Mode, string Name)
    {
        public string DisplayName => $"{Prefix}{Mode} {Name}";
        public override string ToString() => DisplayName;
    }
}
