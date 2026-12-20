using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Services;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Palettes;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.Palettes;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The Palette Creation Studio (ruling D252): the surface that makes palettes,
/// opened from Asset Creation ▸ Palettes. It authors a palette into either tree —
/// the System palette store, or the open composition — and shows the palette itself,
/// live, in the same control any window would host it in. A palette holds attributes
/// only: a rhythm or a rhythmic cell added here is first made into one (D252 sixteenth
/// amendment, <see cref="AssetAttributes"/>).
/// <para>
/// The picking surface is deliberately the plainest thing that works: a list of what
/// the stores hold and an Add button. The considered version is ISS-203, deferred by
/// the user on 2026-08-27 ("Just the basic mechanics").
/// </para>
/// <para>
/// A palette already saved reopens here from the Assets panel — the Palettes lane
/// of either pane — through <see cref="OpenForEditing"/>: the window takes a COPY,
/// and the saved palette changes only when Save writes it back.
/// </para>
/// </summary>
public partial class PaletteCreationStudioDialog : DialogLiteWindow
{
    /// <summary>One row of the Available list: an object that could become a button.</summary>
    private sealed class AvailableItem
    {
        /// <summary>The attribute, or the asset seen as the attribute it would become.</summary>
        public required PaletteCandidate Candidate { get; init; }
        public string Display => Candidate.Display;
        public override string ToString() => Display;
    }

    private readonly PaletteDefinition _palette = new()
    {
        Scope = PaletteScope.System,
        ButtonHeight = PaletteDefinition.DefaultButtonHeight,
    };

    /// <summary>It carries a corner minus button and parks in the minimized lane.</summary>
    protected override bool IsSingleInstance => true;

    public PaletteCreationStudioDialog()
    {
        InitializeComponent();

        // The editor is authored as a sibling of its bar so its x:Name registers in
        // this window's name scope; move it into the bar's drawer here (the same
        // arrangement the Composition Initialization dialog uses for this control).
        System.Windows.NameScope.SetNameScope(AttributeEditorDrawerContent, System.Windows.NameScope.GetNameScope(this));
        ((Panel)AttributeEditorDrawerContent.Parent).Children.Remove(AttributeEditorDrawerContent);
        AttributeEditorBar.DrawerContent = AttributeEditorDrawerContent;
        AttributeEditorBar.Closed += AttributeEditorBar_Closed;

        // The editor's submit destination follows the System / Local toggle (D260).
        // OK (after an accepted submit) and Cancel both roll the bar shut through
        // CloseRequested.
        RefreshAttributeDestination();
        AttributeDefiner.AttributeDefined += AttributeDefiner_AttributeDefined;
        AttributeDefiner.CloseRequested += (_, _) => AttributeEditorBar.IsOpen = false;

        Loaded += (_, _) =>
        {
            PopulateCandidateTypes();
            PopulateAvailable();
            if (_pendingLoad is { } pending)
            {
                _pendingLoad = null;
                ApplyLoadedPalette(pending);
            }
            else
            {
                RefreshAll();
            }
        };

        // A window come to the front reads the attributes again at the next search:
        // another window may have changed them and announces nothing here.
        Activated += (_, _) => NoteCameToFront();

        // Ctrl+Z and Ctrl+Shift+Z on the palette being built (D258 seventh and eighth
        // amendments); a press on the palette brings the keyboard to the window.
        PreviewKeyDown += Studio_PreviewKeyDown;
        PreviewHost.PreviewMouseDown += PreviewHost_PreviewMouseDown;
    }

    /// <summary>
    /// Where the open composition comes from. A Local palette is saved into it, and a
    /// local attribute is resolved in it. Null, or a provider returning null, means no
    /// composition is open: the studio then authors System palettes only.
    /// </summary>
    public Func<Composition?>? CompositionProvider { get; set; }

    private Composition? OpenComposition => CompositionProvider?.Invoke();

    /// <summary>
    /// What each button stands with, read now (D252 eleventh and fifteenth amendments):
    /// its attribute's Sememe — a Local attribute's from the open composition, a System
    /// one's from the system attribute library.
    /// </summary>
    private Func<PaletteReference, string> ButtonTypeOf => PaletteButtonTypes.In(OpenComposition);

    /// <summary>
    /// Raised after a Local palette is written into the open composition or deleted
    /// from it, so the Assets panel can refresh its Composition Assets pane — the
    /// composition's own palette list announces nothing. A System save or deletion
    /// is announced by <see cref="PaletteAssetRegistry.PalettesChanged"/> instead.
    /// (PaletteSavedToComposition until D258 fourth amendment, 2026-11-28, when a
    /// deletion began to raise it too.)
    /// </summary>
    public static event EventHandler? LocalPalettesChanged;

    /// <summary>Raises <see cref="LocalPalettesChanged"/> for a Local palette deleted in the Palette Selector.</summary>
    internal static void NoteLocalPalettesChanged(object sender) =>
        LocalPalettesChanged?.Invoke(sender, EventArgs.Empty);

    // ── Reopening a saved palette ─────────────────────────────────────────────

    /// <summary>
    /// The tree and the name the palette on this window was loaded from, or last
    /// saved under; null for a palette begun here and not yet saved. It decides the
    /// wording of the same-name question on Save — D251 still asks; this only says
    /// why.
    /// </summary>
    private (PaletteScope Scope, string Name)? _savedAs;

    /// <summary>
    /// The own entries of the saved System palette opened here — the buttons that can
    /// never be removed from it (D252 fourteenth amendment, his words 2026-12-03: "The
    /// remove button should be disabled when a system palette is loaded and a system
    /// palette button is selected. It should be enabled for user system extension
    /// palette buttons that have been added by the user."). Empty for a palette begun
    /// here and for one opened from a composition. Compared by what each button refers
    /// to, so it holds whatever the palette's buttons are copied to.
    /// </summary>
    private HashSet<PaletteReference> _ownEntries = new();

    /// <summary>
    /// Whether <paramref name="button"/> is one of the own entries of the System
    /// palette opened here, while the palette is still System: the button Remove and
    /// Remove from Palette may not take off. Made Local, the palette is a Local one,
    /// whose buttons can all be removed.
    /// </summary>
    internal bool IsOwnEntryOfOpenedSystemPalette(PaletteReference button) =>
        _palette.Scope == PaletteScope.System && _ownEntries.Contains(button);

    /// <summary>
    /// Whether Remove may act: at least one button selected, and none of them one of
    /// the own entries of the System palette opened here (D252 fourteenth amendment).
    /// </summary>
    internal bool CanRemoveSelection
    {
        get
        {
            var selected = _paletteSelection.Where(i => i >= 0 && i < _palette.Buttons.Count).ToList();
            return selected.Count > 0
                && !selected.Any(i => IsOwnEntryOfOpenedSystemPalette(_palette.Buttons[i]));
        }
    }

    /// <summary>
    /// A palette handed to <see cref="LoadPalette"/> before the window had loaded,
    /// applied by the Loaded handler once the lists exist.
    /// </summary>
    private PaletteDefinition? _pendingLoad;

    /// <summary>
    /// True once anything about the palette being built has changed since it was
    /// begun, loaded, or last saved. Cleared by a successful Save, by a load, and by
    /// Start a New Palette.
    /// </summary>
    private bool _dirty;

    /// <summary>
    /// Whether this window holds work that replacing it would lose: a changed
    /// palette that has a name or at least one button.
    /// </summary>
    public bool HasUnsavedWork =>
        _dirty && (_palette.Buttons.Count > 0 || NameBox.Text.Trim().Length > 0);

    /// <summary>
    /// Opens a saved palette for editing — in the live studio when one is open,
    /// asking first when that studio holds unsaved work, or else in a new one. This
    /// is the route the Assets panel's Edit button and double-click take, through
    /// the editor registry. Returns false when the user kept the work already
    /// there, or when a Local palette arrives with no composition open to resolve
    /// it in.
    /// </summary>
    public static bool OpenForEditing(Window? owner, Func<Composition?>? compositionProvider, PaletteDefinition palette)
    {
        ArgumentNullException.ThrowIfNull(palette);

        var studio = LiveSingleInstance<PaletteCreationStudioDialog>();
        if (studio is not null && studio.HasUnsavedWork)
        {
            BringForward(studio);
            if (!studio.MayDiscardWorkFor(palette)) return false;
        }

        if (studio is null)
        {
            studio = new PaletteCreationStudioDialog
            {
                Owner = owner,
                CompositionProvider = compositionProvider,
            };
            studio.Show();
        }
        else
        {
            // The composition open NOW is the one a Local palette resolves in.
            if (compositionProvider is not null)
                studio.CompositionProvider = compositionProvider;
            BringForward(studio);
        }

        return studio.LoadPalette(palette);
    }

    /// <summary>
    /// Whether the palette on this window may be replaced by <paramref name="palette"/>:
    /// true at once when nothing here is unsaved; otherwise the user is asked, and
    /// only "Discard and Open" answers true (his principle 2026-11-11: nothing that
    /// discards work goes without asking).
    /// </summary>
    private bool MayDiscardWorkFor(PaletteDefinition palette) =>
        !HasUnsavedWork || MessageBoxLite.ShowConfirmOverride(
            "The Palette Creation Studio holds a palette that is not saved. " +
            $"Opening \"{palette.Name}\" discards that work.",
            "Palette Creation Studio", this,
            overrideButtonText: "Discard and Open",
            cancelButtonText: "Keep It",
            mode: MessageBoxLiteMode.DeletionWarning);

    /// <summary>Restores a parked studio, shows a hidden one, or activates a visible one.</summary>
    private static void BringForward(PaletteCreationStudioDialog studio)
    {
        if (MinimizedDialogManager.IsMinimized(studio))
            MinimizedDialogManager.Restore(studio);
        else if (!studio.IsVisible)
            studio.Show();
        else
            studio.Activate();
    }

    /// <summary>
    /// Puts a COPY of a saved palette on this window — its name, tree, button
    /// height, extensibility mark and every button — ready to edit. The saved
    /// palette itself is untouched until Save writes it back. A Local palette needs
    /// the open composition and is refused with a message when there is none.
    /// Before the window has loaded, the palette is held and applied on Loaded.
    /// </summary>
    public bool LoadPalette(PaletteDefinition palette)
    {
        ArgumentNullException.ThrowIfNull(palette);

        if (palette.Scope == PaletteScope.Local && OpenComposition is null)
        {
            MessageBoxLite.Show(
                $"\"{palette.Name}\" is a Local palette, which lives in a composition, and no composition is open.",
                "Palette Creation Studio", this);
            return false;
        }

        if (!IsLoaded)
        {
            _pendingLoad = palette;
            return true;
        }

        ApplyLoadedPalette(palette);
        return true;
    }

    private void ApplyLoadedPalette(PaletteDefinition source)
    {
        var copy = source.Clone();
        _palette.Name = copy.Name;
        _palette.Scope = copy.Scope;
        _palette.ButtonHeight = copy.ButtonHeight;
        _palette.IsUserExtensible = copy.IsUserExtensible;
        _palette.Buttons = copy.Buttons;
        _savedAs = (copy.Scope, copy.Name);
        _ownEntries = copy.Scope == PaletteScope.System
            ? new HashSet<PaletteReference>(copy.OwnEntries())
            : new HashSet<PaletteReference>();

        NameBox.Text = copy.Name;
        ButtonHeightSlider.Value = copy.ButtonHeight;
        _paletteSelection.Clear();
        RefreshAll();

        // The assignments above ran the change handlers, which mark work as unsaved;
        // a palette just loaded has nothing unsaved.
        _dirty = false;

        // A palette just loaded starts its own history (D258 seventh amendment): the
        // work it replaced was asked about before it went.
        ClearHistory();

        // The Palette Selector opens on this palette's tree next (D258 thirteenth amendment).
        _selectorTree = copy.Scope;

        TraceLogger.LogInspectorEvent("Palettes",
            $"Opened {copy.Scope} palette \"{copy.Name}\" for editing ({copy.Buttons.Count} button(s)).");
    }

    /// <summary>The chrome "?" opens this window's help page.</summary>
    protected override void OnHelpRequested() =>
        Help.HelpService.Show("palette-creation-studio", this);

    // ── The palette's own properties ──────────────────────────────────────────

    private void ScopeToggle_Click(object sender, RoutedEventArgs e)
    {
        var before = Capture();
        if (_palette.Scope == PaletteScope.System)
        {
            if (OpenComposition is null)
            {
                MessageBoxLite.Show(
                    "A Local palette is saved inside a composition, and no composition is open. " +
                    "Open one, or leave this palette on System.",
                    "Palette Creation Studio", this);
                return;
            }

            _palette.Scope = PaletteScope.Local;
        }
        else
        {
            var local = _palette.Buttons.FirstOrDefault(b => b.Scope == PaletteScope.Local);
            if (local is not null)
            {
                MessageBoxLite.Show(
                    $"A System palette may not hold a local object, and this palette holds {local}. " +
                    "Remove that button first, or leave this palette on Local.",
                    "Palette Creation Studio", this);
                return;
            }

            _palette.Scope = PaletteScope.System;
        }

        _dirty = true;
        Record(_palette.Scope == PaletteScope.Local ? "Make the palette Local" : "Make the palette System", before);
        RefreshAll();
    }

    private void ExtensibleToggle_Click(object sender, RoutedEventArgs e)
    {
        // A Local palette is always extensible (D252 thirteenth amendment): there
        // the button is greyed out and a click changes nothing.
        if (_palette.Scope == PaletteScope.Local) return;

        var before = Capture();
        _palette.IsUserExtensible = !_palette.IsUserExtensible;
        _dirty = true;
        Record(_palette.IsUserExtensible ? "Make the palette User Extensible" : "Make the palette System Fixed", before);
        RefreshAll();
    }

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e) => _dirty = true;

    private void ButtonHeightSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        // Fires once during construction, before the palette or the readout exist.
        if (ButtonHeightReadout is null) return;

        _palette.ButtonHeight = e.NewValue;
        _dirty = true;
        ButtonHeightReadout.Text = ((int)e.NewValue).ToString();
        RefreshPreview();
        RenderPreviewVisual();
    }

    // ── Building the palette ──────────────────────────────────────────────────

    /// <summary>
    /// The studio's own record of which palette buttons are selected, by index into
    /// the palette's button list. The palette control is made anew at every change
    /// (D252 point 1 as amended), so the selection lives here and is put back onto
    /// each new control; the control's own changes come back through
    /// <see cref="Preview_SelectionChanged"/>.
    /// </summary>
    private List<int> _paletteSelection = new();

    private void AvailableList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // The preview follows the entry last clicked. With extended selection, the
        // last entry a change ADDED is the one clicked; when the previewed entry's
        // own highlight goes away, the latest entry still highlighted takes over,
        // and with none there, the palette's selection.
        var clicked = e.AddedItems.OfType<AvailableItem>().LastOrDefault();
        if (clicked is not null)
        {
            _previewSource = PreviewSource.Available;
            _previewedAvailableItem = clicked;
        }
        else if (_previewSource == PreviewSource.Available
                 && (_previewedAvailableItem is null || !AvailableList.SelectedItems.Contains(_previewedAvailableItem)))
        {
            _previewedAvailableItem = AvailableList.SelectedItems.OfType<AvailableItem>().LastOrDefault();
            if (_previewedAvailableItem is null)
                _previewSource = _paletteSelection.Count > 0 ? PreviewSource.Palette : PreviewSource.None;
        }

        ShowTagsOfHighlightedNames();
        RenderPreviewVisual();
        RefreshButtonStates();
    }

    /// <summary>
    /// The palette's selection changed — by a click on it, or by the studio putting
    /// the selection back onto a new control. The button the change ADDED is the one
    /// clicked and is previewed; with none added, the last selected; with nothing
    /// selected, the preview falls back to the Available list's highlight.
    /// </summary>
    private void Preview_SelectionChanged(object? sender, EventArgs e)
    {
        if (sender is not PaletteBase control || !ReferenceEquals(control, _preview)) return;

        var now = control.SelectedIndices;
        int added = now.Where(index => !_paletteSelection.Contains(index)).DefaultIfEmpty(-1).Max();
        _paletteSelection = now.ToList();

        if (now.Count > 0)
        {
            _previewSource = PreviewSource.Palette;
            _previewedPaletteIndex = added >= 0 ? added : now[^1];
        }
        else if (_previewSource == PreviewSource.Palette)
        {
            _previewedPaletteIndex = -1;
            _previewSource = AvailableList.SelectedItems.Count > 0 ? PreviewSource.Available : PreviewSource.None;
        }

        RenderPreviewVisual();
        RefreshButtonStates();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        // Every highlighted entry goes on, in list order (the selection reports them
        // in click order).
        AddToPalette(AvailableList.SelectedItems.OfType<AvailableItem>()
            .OrderBy(item => AvailableList.Items.IndexOf(item))
            .ToList());
    }

    /// <summary>
    /// A double-click on an Available entry puts that entry alone on the palette, as
    /// Add would (his order 2026-10-22). Add's own conditions hold: nothing goes on
    /// while Add is off.
    /// </summary>
    private void AvailableList_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        var clicked = (ItemsControl.ContainerFromElement(AvailableList, (DependencyObject)e.OriginalSource)
            as ListBoxItem)?.Content as AvailableItem;
        if (clicked is null || !AddButton.IsEnabled) return;

        AddToPalette(new List<AvailableItem> { clicked });
    }

    /// <summary>
    /// Answers the question of an asset changed since it was made into an attribute,
    /// without a window: true updates the attribute. For the tests.
    /// </summary>
    internal Func<string, bool>? UpdateAskOverride { get; set; }

    /// <summary>
    /// The references the buttons of these entries hold, in the order given. An
    /// attribute's is the one it has. An ASSET is first made into an attribute (D252
    /// sixteenth amendment), which goes where the System / Local button points, as a new
    /// attribute's does (D260): the system attribute library or the open composition. An
    /// asset made into an attribute before gives the attribute it has; changed since, the
    /// user is asked whether to bring the attribute up to date, and the names updated are
    /// added to <paramref name="updated"/>. Null when the palette is Local and no
    /// composition is open.
    /// </summary>
    private List<PaletteReference>? ReferencesOf(List<AvailableItem> picked, HashSet<string> updated)
    {
        var assets = picked.Where(item => item.Candidate.Reference is null)
            .Select(item => item.Candidate.Attribute).ToList();
        IReadOnlyList<string> names = Array.Empty<string>();
        var tree = _palette.Scope;
        if (assets.Count > 0)
        {
            IAttributeStore store;
            if (tree == PaletteScope.System) store = SystemAttributeLibrary.Instance;
            else if (OpenComposition is { } composition) store = new CompositionAttributes(composition);
            else
            {
                Notice("A Local palette's attributes live in a composition, and no composition is open. " +
                       "Switch the System / Local button to System to put this on a System palette.");
                return null;
            }

            names = AssetAttributes.PutInto(store, assets, changed =>
            {
                if (!MayUpdate(changed)) return false;
                updated.UnionWith(changed);
                return true;
            });
        }

        int next = 0;
        return picked.Select(item => item.Candidate.Reference?.Clone()
            ?? new PaletteReference { Scope = tree, TargetId = names[next++] }).ToList();
    }

    /// <summary>Asks whether attributes whose assets have changed since are brought up to date; only "Update" answers true.</summary>
    private bool MayUpdate(IReadOnlyList<string> attributes)
    {
        string text = (attributes.Count == 1
                ? $"\"{attributes[0]}\" has been changed since it was made into an attribute. "
                : "These have been changed since they were made into attributes:\n"
                  + string.Join("\n", attributes) + "\n\n")
            + (attributes.Count == 1
                ? "Update puts it into the attribute as it is now, and every palette holding the attribute shows it so."
                : "Update puts each into its attribute as it is now, and every palette holding the attribute shows it so.");
        return UpdateAskOverride?.Invoke(text) ?? MessageBoxLite.ShowConfirmOverride(
            text, "Palette Creation Studio", this,
            overrideButtonText: "Update",
            cancelButtonText: "Leave It As It Was");
    }

    /// <summary>
    /// Puts the given entries on the palette in the order given, an asset as the
    /// attribute it is made into (<see cref="ReferencesOf"/>). What cannot go on is
    /// passed over and named afterwards in one message, and the rest still goes on. The
    /// attributes made stay in their library when Undo takes the buttons off again, as an
    /// attribute entered with New Attribute does.
    /// </summary>
    private void AddToPalette(List<AvailableItem> picked)
    {
        if (picked.Count == 0) return;

        var before = Capture();
        var updated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (ReferencesOf(picked, updated) is not { } references) return;

        var passedOver = new List<string>();
        PaletteReference? lastAdded = null;
        var typeOf = ButtonTypeOf;
        for (int i = 0; i < picked.Count; i++)
        {
            var reference = references[i];
            if (!_palette.CanHold(reference))
            {
                passedOver.Add($"{picked[i].Display} — a System palette may hold System attributes only.");
                continue;
            }

            if (!_palette.TryAdd(reference, typeOf))
            {
                // One just brought up to date is on the palette and shows its new form.
                if (!updated.Contains(reference.TargetId))
                    passedOver.Add($"{picked[i].Display} — already on this palette; one attribute makes one button.");
                continue;
            }

            lastAdded = reference;
        }

        if (lastAdded is not null)
        {
            // A button joins the end of the buttons of its type, which need not be the
            // end of the palette; the last one added is found where it went.
            _dirty = true;
            _paletteSelection = new List<int> { _palette.Buttons.IndexOf(lastAdded) };
            int added = _palette.Buttons.Count - before.Palette.Buttons.Count;
            Record(added == 1 ? "Add 1 button" : $"Add {added} buttons", before);
            RefreshAll();
        }
        else if (updated.Count > 0)
        {
            RefreshAll();
        }

        if (passedOver.Count > 0)
            Notice("Not added:\n" + string.Join("\n", passedOver));
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e) => RemoveSelectedButtons();

    /// <summary>
    /// Takes every selected button off the palette being built: the Remove button's
    /// work, and the right-click menu's "Remove from Palette".
    /// </summary>
    private void RemoveSelectedButtons()
    {
        // Every selected button comes off, highest index first so the lower ones
        // keep their places; the button now standing where the first removed one
        // stood is selected after.
        // None of a saved System palette's own entries comes off (D252 fourteenth
        // amendment): with one of them selected, Remove is greyed out and this does
        // nothing.
        if (!CanRemoveSelection) return;

        var indices = _paletteSelection
            .Where(index => index >= 0 && index < _palette.Buttons.Count)
            .OrderByDescending(index => index)
            .ToList();
        if (indices.Count == 0) return;

        var before = Capture();
        foreach (int index in indices)
            _palette.Buttons.RemoveAt(index);

        _dirty = true;
        int next = Math.Min(indices.Min(), _palette.Buttons.Count - 1);
        _paletteSelection = next >= 0 ? new List<int> { next } : new List<int>();
        Record(indices.Count == 1 ? "Remove 1 button" : $"Remove {indices.Count} buttons", before);
        RefreshAll();
    }

    private void MoveEarlierButton_Click(object sender, RoutedEventArgs e) => MoveSelected(-1);

    private void MoveLaterButton_Click(object sender, RoutedEventArgs e) => MoveSelected(+1);

    private void MoveSelected(int step)
    {
        if (_paletteSelection.Count != 1) return;

        int index = _paletteSelection[0];
        var before = Capture();
        if (!_palette.Move(index, index + step, ButtonTypeOf)) return;

        _dirty = true;
        _paletteSelection = new List<int> { index + step };
        Record(step < 0 ? "Move a button earlier" : "Move a button later", before);
        RefreshAll();
    }

    // ── Undo and Redo (D258 seventh amendment) ───────────────────────────────
    //
    // His note 2026-12-01: "Palette Creation Studio. Deleting/removing items from a
    // palette under construction cannot be undone." Every change to the palette being
    // built is one step of this window's history: buttons added (Add, a double-click in
    // the Available list, an attribute entered with New Attribute), removed (Remove,
    // Remove from Palette), moved by the arrows, System / Local, System Fixed / User
    // Extensible, and Start a New Palette. Undo takes the last step back, Redo brings
    // it forward again. The button height and the name are not steps: the slider
    // moves in many small steps, and the name box takes its own typing back.
    //
    // D258 EIGHTH AMENDMENT (his words 2026-12-02: "Remove the undo and redo buttons and
    // have those actions done through the standard Control-Z and Control-Shift-Z"):
    // Undo and Redo are the two keys only.

    /// <summary>The palette being built as it stood at one moment.</summary>
    private sealed record StudioState(
        PaletteDefinition Palette, List<int> Selection, string Name, (PaletteScope Scope, string Name)? SavedAs,
        HashSet<PaletteReference> OwnEntries);

    /// <summary>
    /// One change to the palette being built: what it did, in words, and the palette
    /// before and after it. A WHOLE step (Start a New Palette) puts back the name, the
    /// button height, the saved palette it was opened from and that palette's own
    /// entries as well; every other step leaves those as they stand.
    /// </summary>
    private sealed record StudioStep(string What, StudioState Before, StudioState After, bool Whole);

    private readonly List<StudioStep> _undoSteps = new();
    private readonly List<StudioStep> _redoSteps = new();

    /// <summary>For the tests: what Undo would take back, or null.</summary>
    internal string? NextUndo => _undoSteps.Count > 0 ? _undoSteps[^1].What : null;

    /// <summary>For the tests: what Redo would bring forward, or null.</summary>
    internal string? NextRedo => _redoSteps.Count > 0 ? _redoSteps[^1].What : null;

    /// <summary>For the tests: the buttons on the palette being built, in order.</summary>
    internal IReadOnlyList<PaletteReference> PaletteButtons => _palette.Buttons;

    private StudioState Capture() =>
        new(_palette.Clone(), _paletteSelection.ToList(), NameBox.Text, _savedAs,
            new HashSet<PaletteReference>(_ownEntries));

    /// <summary>A change just made becomes the newest step; whatever Redo could bring forward goes.</summary>
    private void Record(string what, StudioState before, bool whole = false)
    {
        _undoSteps.Add(new StudioStep(what, before, Capture(), whole));
        _redoSteps.Clear();
    }

    private void ClearHistory()
    {
        _undoSteps.Clear();
        _redoSteps.Clear();
    }

    /// <summary>Takes the last change to the palette back. False when there is none.</summary>
    internal bool Undo()
    {
        if (_undoSteps.Count == 0) return false;
        var step = _undoSteps[^1];
        _undoSteps.RemoveAt(_undoSteps.Count - 1);
        _redoSteps.Add(step);
        PutBack(step.Before, step.Whole);
        TraceLogger.LogInspectorEvent("Palettes", $"Undo: {step.What}.");
        return true;
    }

    /// <summary>Brings the last change taken back forward again. False when there is none.</summary>
    internal bool Redo()
    {
        if (_redoSteps.Count == 0) return false;
        var step = _redoSteps[^1];
        _redoSteps.RemoveAt(_redoSteps.Count - 1);
        _undoSteps.Add(step);
        PutBack(step.After, step.Whole);
        TraceLogger.LogInspectorEvent("Palettes", $"Redo: {step.What}.");
        return true;
    }

    /// <summary>
    /// Puts the palette being built back as it stood. Its buttons, tree and
    /// extensibility mark always; the name, the button height and the saved palette it
    /// was opened from only for a whole step. The window counts as holding work after
    /// either, so closing it still asks.
    /// </summary>
    private void PutBack(StudioState state, bool whole)
    {
        double height = _palette.ButtonHeight;
        string name = _palette.Name;
        _palette.CopyFrom(state.Palette);
        _palette.ButtonHeight = height;
        _palette.Name = name;
        _paletteSelection = state.Selection.ToList();
        DropButtonsOfDeletedAttributes();

        if (whole)
        {
            NameBox.Text = state.Name;
            ButtonHeightSlider.Value = state.Palette.ButtonHeight;
            _palette.ButtonHeight = state.Palette.ButtonHeight;
            _savedAs = state.SavedAs;
            _ownEntries = new HashSet<PaletteReference>(state.OwnEntries);
        }

        _dirty = true;
        _previewSource = _paletteSelection.Count > 0 ? PreviewSource.Palette : PreviewSource.None;
        _previewedPaletteIndex = _paletteSelection.Count > 0 ? _paletteSelection[^1] : -1;
        RefreshAll();
        RenderPreviewVisual();
    }

    private void Studio_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (UndoKey(e.Key, System.Windows.Input.Keyboard.Modifiers, e.OriginalSource)) e.Handled = true;
    }

    /// <summary>
    /// Ctrl+Z takes the last change to the palette back and Ctrl+Shift+Z brings it
    /// forward (D258 eighth amendment), anywhere in the window except in a text box,
    /// which takes back its own typing, and in the attribute editor, which has its own
    /// history of the attribute being entered (D444 sixth amendment; until then the
    /// keys acted on the palette there too). True when a change was taken back or
    /// brought forward.
    /// </summary>
    internal bool UndoKey(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers, object? source)
    {
        if (key != System.Windows.Input.Key.Z) return false;
        if ((modifiers & System.Windows.Input.ModifierKeys.Control) == 0) return false;
        if ((modifiers & System.Windows.Input.ModifierKeys.Alt) != 0) return false;
        if (source is TextBox) return false;
        if (source is DependencyObject origin && IsInAttributeEditor(origin)) return false;
        return (modifiers & System.Windows.Input.ModifierKeys.Shift) != 0 ? Redo() : Undo();
    }

    /// <summary>True when an element stands inside the attribute editor (its drop lists'
    /// open item lists included, through their logical parents).</summary>
    private bool IsInAttributeEditor(DependencyObject element)
    {
        for (DependencyObject? at = element; at != null;
             at = LogicalTreeHelper.GetParent(at)
                  ?? (at is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D
                      ? System.Windows.Media.VisualTreeHelper.GetParent(at) : null))
        {
            if (ReferenceEquals(at, AttributeDefiner)) return true;
        }
        return false;
    }

    /// <summary>
    /// A press on the palette takes the keyboard out of a text box, or out of the
    /// attribute editor (D444 sixth amendment), onto the window, so the next Ctrl+Z
    /// reaches the palette rather than the box's own typing (the name just typed, for
    /// one) or the attribute being entered.
    /// </summary>
    private void PreviewHost_PreviewMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (System.Windows.Input.Keyboard.FocusedElement is TextBox || !IsKeyboardFocusWithin
            || AttributeDefiner.IsKeyboardFocusWithin)
            Focus();
    }

    // ── The palette's buttons: right-click and double-click ──────────────────
    //
    // D258 FIFTH AMENDMENT (his words 2026-11-29: "I right clicked in the pallet and got
    // a pop that that had two options: OK and Cancel. I hit Cancel, and the Palette
    // Studio closed, losing everything. At this point, right-clicking on a palette button
    // should give the option to delete. Double-clicking it should reopen it in the
    // editor."). The OK / Cancel menu was every house dialog's own, opened on any part
    // of the window not counted as a control; a palette now counts as one
    // (DialogLiteWindow), and closing this window with work in it asks first
    // (MayCloseWithWork).

    /// <summary>The menu a right-click on a palette button last opened. For the tests.</summary>
    internal ContextMenu? ButtonMenu { get; private set; }

    /// <summary>
    /// A right-click on a palette button (it is selected by then): a menu of what can be
    /// done with it. "Remove from Palette" takes the selected buttons off, as Remove
    /// does — "Remove", not "Delete", because Delete in this window deletes a saved
    /// palette outright. "Open in the Attribute Editor" opens the button's attribute, as a
    /// double-click does; the button of an attribute that stands for a rhythm also offers
    /// "Show in the Rhythm Studio", the read-only display a right-click on it opens on
    /// every other palette (D276).
    /// </summary>
    private void Preview_ButtonMenuRequested(object? sender, PaletteButtonEventArgs e)
    {
        var menu = DarkContextMenu.Create();
        var reference = e.Reference;

        menu.Items.Add(MenuEntry("Open in the Attribute Editor", () => OpenAttributeForEditing(reference)));
        if (RhythmOf(reference) is not null)
            menu.Items.Add(MenuEntry("Show in the Rhythm Studio", () => ShowRhythmReadOnly(reference)));

        // Greyed out, as Remove is, when a selected button is one of the own entries of
        // the System palette opened here (D252 fourteenth amendment).
        int count = _paletteSelection.Count;
        var remove = MenuEntry(
            count > 1 ? $"Remove {count} Buttons from Palette" : "Remove from Palette",
            RemoveSelectedButtons);
        remove.IsEnabled = CanRemoveSelection;
        menu.Items.Add(remove);

        ButtonMenu = menu;
        menu.PlacementTarget = e.Button;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    private static MenuItem MenuEntry(string header, Action act)
    {
        var item = new MenuItem { Header = header };
        item.Click += (_, _) => act();
        return item;
    }

    /// <summary>The rhythm a button's attribute stands for, read from the copy it holds; null for any other.</summary>
    private Zylafaun.Models.Resources.Rhythms.RhythmAsset? RhythmOf(PaletteReference reference) =>
        AssetAttributes.AssetOf(PaletteButtonTypes.AttributeOf(reference, OpenComposition))
            as Zylafaun.Models.Resources.Rhythms.RhythmAsset;

    /// <summary>The read-only display, in the Rhythm Studio (D276), of the rhythm a button's attribute holds.</summary>
    private void ShowRhythmReadOnly(PaletteReference reference)
    {
        if (RhythmOf(reference) is { } rhythm) RhythmStudioWindow.ShowAssetReadOnly(this, rhythm);
    }

    /// <summary>
    /// A double-click on a palette button: its attribute opens in the attribute editor, to
    /// be changed. Deferred, so the palette the click landed on is not made anew while its
    /// own handler runs.
    /// </summary>
    private void Preview_ButtonDoubleClicked(object? sender, PaletteButtonEventArgs e)
    {
        var reference = e.Reference;
        Dispatcher.BeginInvoke(new Action(() => OpenAttributeForEditing(reference)));
    }

    /// <summary>The submit's caption while an attribute is open to be changed — the sketch's and the Composition Initialization window's.</summary>
    private const string ApplyChangesCaption = "Apply the changes";

    /// <summary>The bar's title while an attribute is open to be changed.</summary>
    private const string EditAttributeTitle = "Change Attribute";

    /// <summary>
    /// The attribute open in the editor to be changed — the tree it lives in and its
    /// name — or null while the editor makes a new attribute.
    /// </summary>
    private (PaletteScope Scope, string Name)? _editingAttribute;

    /// <summary>For the tests: the name of the attribute open to be changed, or null.</summary>
    internal string? EditingAttributeName => _editingAttribute?.Name;

    /// <summary>
    /// Opens the attribute a palette button refers to in the attribute editor, to be
    /// changed (D258 fifth amendment): the bar unrolls titled "Change Attribute", the
    /// entry holds a copy of the attribute, and the submit reads "Apply the changes".
    /// Work already in the editor — an attribute being entered, or changes to another —
    /// is asked about first. Returns true when the attribute is open.
    /// </summary>
    internal bool OpenAttributeForEditing(PaletteReference reference)
    {
        var attribute = PaletteButtonTypes.AttributeOf(reference, OpenComposition);
        if (attribute is null) return false;

        bool alreadyOpen = _editingAttribute is { } open && open.Scope == reference.Scope
            && string.Equals(open.Name, attribute.Name, StringComparison.OrdinalIgnoreCase);
        if (!alreadyOpen)
        {
            if (!MayOpenAnother(attribute)) return false;

            _editingAttribute = (reference.Scope, attribute.Name);
            AttributeDefiner.SubmitCaptionOverride = ApplyChangesCaption;
            AttributeDefiner.LoadAttribute(attribute);
        }

        UnrollEditor(EditAttributeTitle);
        return true;
    }

    /// <summary>Whether the editor may be given this attribute: what stands in it is asked about first.</summary>
    private bool MayOpenAnother(Zylafaun.Models.Sketch.ZyAttribute attribute)
    {
        string next = $"open \"{attribute.DisplayName}\"";
        return AnExistingAttributeIsOpen ? LeaveEditing(next) : AttributeDefiner.MayLeaveEntry(next);
    }

    private void UnrollEditor(string title)
    {
        AttributeEditorBar.Title = title;
        AttributeEditorBar.IsActionable = true;
        AttributeEditorBar.IsOpen = true;
    }

    /// <summary>
    /// The kind and name of the asset open in the editor as the attribute it would become
    /// (D258 fourteenth amendment), or null. It is in no library yet, so there is nothing to
    /// apply changes to: the submit adds it to the palette, as Add does.
    /// </summary>
    private (string? Kind, string Name)? _openedAsset;

    /// <summary>Whether the editor holds an attribute or an asset opened from a list or the palette, not one entered anew.</summary>
    private bool AnExistingAttributeIsOpen => _editingAttribute is not null || _openedAsset is not null;

    /// <summary>The bar's title while what is open in the editor was opened, not entered anew.</summary>
    private string TitleOfOpenAttribute =>
        _editingAttribute is not null ? EditAttributeTitle : _newAttributeEntry.DisplayName;

    /// <summary>
    /// Opens an asset of the Names list in the attribute editor, as the attribute it would
    /// become. The submit keeps its "Add attribute to Palette". Returns true when it is open.
    /// </summary>
    private bool OpenAssetAsAttribute(Zylafaun.Models.Sketch.ZyAttribute attribute)
    {
        var asset = (AssetAttributes.AssetAtomOf(attribute)?.AssetKind, attribute.Name);
        if (_openedAsset != asset)
        {
            if (!MayOpenAnother(attribute)) return false;

            _openedAsset = asset;
            AttributeDefiner.SubmitCaptionOverride = null;
            AttributeDefiner.LoadAttribute(attribute);
        }

        UnrollEditor(TitleOfOpenAttribute);
        return true;
    }

    /// <summary>
    /// Leaves the attribute open to be changed before the editor is put to another use:
    /// asks first when it has changes not applied (apply them, discard them, or keep
    /// them). True when the caller may go on.
    /// </summary>
    private bool LeaveEditing(string next)
    {
        if (!AnExistingAttributeIsOpen) return true;
        if (!AttributeDefiner.MayLeaveEntry(next)) return false;
        // Applied (the submit ended the change), discarded, or never changed.
        if (AnExistingAttributeIsOpen)
        {
            AttributeDefiner.ClearEntry();
            EndEditing();
        }
        return true;
    }

    /// <summary>The editor goes back to making a new attribute.</summary>
    private void EndEditing()
    {
        _editingAttribute = null;
        _openedAsset = null;
        AttributeDefiner.SubmitCaptionOverride = null;
        if (AttributeEditorBar.IsOpen) AttributeEditorBar.Title = _newAttributeEntry.DisplayName;
    }

    // ── The Names list: right-click (D258 fourteenth amendment) ──────────────
    //
    // His words 2026-12-19: "When a user right-clicks an attribute name in the leftmost
    // listbox, it should offer to delete the attribute from the system with a warning box.
    // And it should offer to open the attribute in the attribute editor/viewer."

    /// <summary>The menu a right-click on a name last opened. For the tests.</summary>
    internal ContextMenu? NameMenu { get; private set; }

    /// <summary>
    /// A right-click on a name highlights it alone and opens its menu. "Open in the
    /// Attribute Editor" opens the attribute to be changed, as a double-click on its palette
    /// button does, or an asset as the attribute it would become. "Delete from the System"
    /// ("from the Composition" for one of the open composition's own) deletes the attribute
    /// after the warning box; it is greyed out for an asset, which is no attribute of any
    /// library and is deleted, where it can be, in the Assets panel.
    /// </summary>
    private void AvailableList_PreviewMouseRightButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source) return;
        if (ItemsControl.ContainerFromElement(AvailableList, source) is not ListBoxItem { Content: AvailableItem clicked } row)
            return;

        e.Handled = true;
        if (AvailableList.SelectedItems.Count != 1 || !ReferenceEquals(AvailableList.SelectedItem, clicked))
            AvailableList.SelectedItem = clicked;

        var candidate = clicked.Candidate;
        var menu = DarkContextMenu.Create();
        menu.Items.Add(MenuEntry("Open in the Attribute Editor", () => OpenCandidate(candidate)));
        var delete = MenuEntry(
            candidate.Reference?.Scope == PaletteScope.Local ? "Delete from the Composition" : "Delete from the System",
            () => DeleteAttribute(candidate));
        delete.IsEnabled = candidate.Reference is not null;
        menu.Items.Add(delete);

        NameMenu = menu;
        menu.PlacementTarget = row;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        menu.IsOpen = true;
    }

    /// <summary>Opens what a name stands for in the attribute editor; true when it is open.</summary>
    private bool OpenCandidate(PaletteCandidate candidate)
    {
        if (candidate.Reference is not { } reference) return OpenAssetAsAttribute(candidate.Attribute);
        if (PaletteButtonTypes.AttributeOf(reference, OpenComposition) is not null) return OpenAttributeForEditing(reference);

        NoticeNoLongerThere(candidate);
        return false;
    }

    /// <summary>The attribute was deleted elsewhere after the list was filled: says so and fills the list again.</summary>
    private void NoticeNoLongerThere(PaletteCandidate candidate)
    {
        Notice($"\"{candidate.Display}\" is no longer there. The list is filled again.");
        PopulateAvailable(ListsChange.AttributeDeleted);
    }

    /// <summary>Set by a test to answer the deletion warning without a window: true deletes.</summary>
    internal Func<string, bool>? ConfirmDeletionOverride { get; set; }

    /// <summary>
    /// The stern warning before an attribute is deleted, worded as the Palette Selector's:
    /// the attribute, its tree, the palettes that lose its button, what stays, and that it
    /// cannot be undone.
    /// </summary>
    private string DeletionWarning(PaletteCandidate candidate, PaletteReference reference)
    {
        bool system = reference.Scope == PaletteScope.System;
        string text = system
            ? $"DELETE the attribute \"{candidate.Display}\" from the system?\n\n" +
              "It is removed from the system attribute library on this computer at once."
            : $"DELETE the attribute \"{candidate.Display}\" from this composition?\n\n" +
              "It is removed from the open composition at once, and from the composition's " +
              "file the next time the composition is saved.";

        var palettes = AttributeDeletion.PalettesHolding(reference, OpenComposition);
        if (palettes.Count > 0)
            text += (palettes.Count == 1 ? "\n\nIts button goes from this palette: " : "\n\nIts button goes from these palettes: ")
                + string.Join(", ", palettes.Select(name => $"\"{name}\"")) + ".";
        if (_palette.HoldsButtonOf(reference))
            text += "\n\nIts button goes from the palette open in this window.";
        if (system)
            text += "\n\nA palette kept in a composition that is not open loses the button as well, if it has one.";

        if (IsOpenInEditor(reference) && AttributeDefiner.HoldsEntryWork)
            text += "\n\nIt is open in the attribute editor, and the changes not applied there go with it.";

        if (AssetAttributes.AssetAtomOf(candidate.Attribute) is { AssetName: { } assetName } atom
            && AssetAttributes.TryFind(atom.AssetKind, assetName) is not null)
            text += $"\n\nThe asset it was made from, \"{assetName}\", is not deleted, so that name still stands in the Names list.";

        return text + (system
            ? "\n\nTHIS CANNOT BE UNDONE. There is no Undo, and nothing keeps a copy."
            : "\n\nTHIS CANNOT BE UNDONE. There is no Undo; only closing the composition " +
              "without saving it would bring the attribute back.");
    }

    /// <summary>Whether this attribute is the one open in the editor to be changed.</summary>
    private bool IsOpenInEditor(PaletteReference reference) =>
        _editingAttribute is { } open && open.Scope == reference.Scope
        && string.Equals(open.Name, reference.TargetId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The attributes deleted from this window. Ctrl+Z puts back a palette as it stood, and
    /// one that stood with a button of a deleted attribute comes back without it.
    /// </summary>
    private readonly List<PaletteReference> _deletedAttributes = new();

    /// <summary>
    /// Deletes the attribute a name stands for, after the warning box; only its Delete
    /// button deletes. The attribute leaves the editor when it is open there, its button
    /// leaves the saved palettes (<see cref="AttributeDeletion"/>) and the palette being
    /// built, and the lists are filled again with the picked tags kept. Returns true when
    /// it was deleted.
    /// </summary>
    private bool DeleteAttribute(PaletteCandidate candidate)
    {
        if (candidate.Reference is not { } reference) return false;

        string warning = DeletionWarning(candidate, reference);
        bool confirmed = ConfirmDeletionOverride?.Invoke(warning)
            ?? MessageBoxLite.ShowConfirmOverride(
                warning,
                reference.Scope == PaletteScope.System ? "Delete a System Attribute" : "Delete a Composition Attribute",
                this,
                overrideButtonText: "Delete",
                cancelButtonText: "Cancel",
                mode: MessageBoxLiteMode.DeletionWarning);
        if (!confirmed) return false;

        int place = AvailableList.SelectedIndex;
        var composition = OpenComposition;
        bool onLocalPalette = composition?.Palettes.Any(palette => palette.HoldsButtonOf(reference)) == true;
        if (!AttributeDeletion.Delete(reference, composition))
        {
            NoticeNoLongerThere(candidate);
            return false;
        }

        if (IsOpenInEditor(reference))
        {
            AttributeDefiner.ClearEntry();
            EndEditing();
            AttributeEditorBar.IsOpen = false;
        }

        // The palette here then stands as its saved one does, so it counts as no new work.
        _deletedAttributes.Add(reference.Clone());
        DropButtonsOfDeletedAttributes();
        if (onLocalPalette) NoteLocalPalettesChanged(this);

        RefreshAll();
        PopulateAvailable(ListsChange.AttributeDeleted);
        if (AvailableList.Items.Count > 0)
            AvailableList.ScrollIntoView(AvailableList.Items[Math.Clamp(place, 0, AvailableList.Items.Count - 1)]);
        return true;
    }

    /// <summary>
    /// Takes the buttons of attributes deleted from this window off the palette being
    /// built; the other selected buttons stay selected. One entered again under the same
    /// name since is an attribute like any other, and its button stays.
    /// </summary>
    private void DropButtonsOfDeletedAttributes()
    {
        var gone = _deletedAttributes
            .Where(deleted => PaletteButtonTypes.AttributeOf(deleted, OpenComposition) is null)
            .ToList();
        if (!gone.Any(_palette.HoldsButtonOf)) return;

        var selected = _paletteSelection
            .Where(index => index >= 0 && index < _palette.Buttons.Count)
            .Select(index => _palette.Buttons[index])
            .ToList();
        foreach (var deleted in gone) _palette.RemoveButtonsOf(deleted);
        _paletteSelection = selected.Select(button => _palette.Buttons.IndexOf(button)).Where(index => index >= 0).ToList();

        if (_previewSource == PreviewSource.Palette)
        {
            _previewedPaletteIndex = _paletteSelection.Count > 0 ? _paletteSelection[^1] : -1;
            if (_previewedPaletteIndex < 0) _previewSource = PreviewSource.None;
        }
    }

    /// <summary>
    /// The changes to an attribute opened from a palette button, written into the
    /// attribute where it lives — the system attribute library, or the open composition
    /// — in place, so it keeps its place there. The palette is drawn again: a changed
    /// Type shows in the outline, and the button stands among the buttons of that Type
    /// (D252 eleventh amendment). The name cannot change here (the session's choice,
    /// his to change): a name is an attribute's identity, and every palette that holds
    /// the attribute finds its button by that name, so a renamed attribute's buttons
    /// would vanish from those palettes. False, with the reason said, when the changes
    /// are refused; the entry then stays.
    /// </summary>
    private bool ApplyChanges((PaletteScope Scope, string Name) editing, Zylafaun.Models.Sketch.ZyAttribute changed)
    {
        if (!string.Equals(editing.Name, changed.Name, StringComparison.OrdinalIgnoreCase))
        {
            Notice(
                $"The name of \"{editing.Name}\" cannot be changed here. A palette finds each of its " +
                "buttons by the attribute's name, so a renamed attribute's buttons would vanish from " +
                $"every palette that holds it. Put back the name \"{editing.Name}\" to apply the " +
                "changes. An attribute under another name is a new attribute: make it with New Attribute.");
            return false;
        }

        if (editing.Scope == PaletteScope.System)
        {
            if (!SystemAttributeLibrary.Instance.TryApplyChanges(editing.Name, changed))
            {
                Notice($"\"{editing.Name}\" is no longer in the system attribute library, so the changes have nowhere to go.");
                return false;
            }
        }
        else
        {
            var composition = OpenComposition;
            if (composition?.Attributes[editing.Name] is not { } held)
            {
                Notice($"\"{editing.Name}\" is not in the open composition, so the changes have nowhere to go.");
                return false;
            }
            held.CopyFrom(changed);
            composition.NoteValueChangedInPlace();
        }

        TraceLogger.LogInspectorEvent("Palettes",
            $"Changes applied to the {editing.Scope} attribute \"{editing.Name}\" from the Palette Creation Studio.");
        RefreshAll();
        PopulateAvailable();
        return true;
    }

    /// <summary>Takes the studio's notices in place of the message box. For the tests.</summary>
    internal Action<string>? NoticeOverride { get; set; }

    /// <summary>A notice to the user: a message box, or the tests' override.</summary>
    private void Notice(string text)
    {
        if (NoticeOverride is not null) { NoticeOverride(text); return; }
        MessageBoxLite.Show(text, "Palette Creation Studio", this);
    }

    // ── Closing the window ────────────────────────────────────────────────────

    /// <summary>
    /// Answers the question closing the window asks, without a window: true closes.
    /// For the tests.
    /// </summary>
    internal Func<string, bool>? CloseAskOverride { get; set; }

    /// <summary>The window's X, Escape, and the house menu's Cancel: closing asks first when work would be lost.</summary>
    protected override void Cancel()
    {
        if (!MayCloseWithWork()) return;
        base.Cancel();
    }

    /// <summary>The house menu's OK closes this window too, so it asks the same.</summary>
    protected override void Accept()
    {
        if (!MayCloseWithWork()) return;
        base.Accept();
    }

    /// <summary>
    /// Whether the window may close (D258 fifth amendment; his principle 2026-11-11:
    /// nothing that discards work goes without asking): true at once when nothing would
    /// be lost; otherwise he is asked, and only "Discard and Close" closes. The palette
    /// being built counts when it is not saved, and so does the attribute editor's entry.
    /// </summary>
    private bool MayCloseWithWork()
    {
        if (!IsVisible) return true;

        bool palette = HasUnsavedWork;
        bool entry = AttributeDefiner.HoldsEntryWork;
        if (!palette && !entry) return true;

        string attributeWork = _editingAttribute is null
            ? "an attribute in the editor that has not been added to the palette"
            : "changes to an attribute in the editor that have not been applied";
        string what = palette && entry ? $"a palette that is not saved, and {attributeWork}"
            : palette ? "a palette that is not saved"
            : attributeWork;
        string text = $"The Palette Creation Studio holds {what}. Closing the window discards that work.";

        return CloseAskOverride?.Invoke(text) ?? MessageBoxLite.ShowConfirmOverride(
            text, "Palette Creation Studio", this,
            overrideButtonText: "Discard and Close",
            cancelButtonText: "Keep It",
            mode: MessageBoxLiteMode.DeletionWarning);
    }

    // ── Saving ────────────────────────────────────────────────────────────────

    /// <summary>What Start a New Palette asks when the palette is not saved.</summary>
    internal const string StartOverQuestion =
        "The Palette Creation Studio holds a palette that is not saved. Start a New Palette empties the window and discards that work.";

    /// <summary>
    /// Answers Start a New Palette's question without a window: true empties the window.
    /// For the tests.
    /// </summary>
    internal Func<string, bool>? StartOverAskOverride { get; set; }

    /// <summary>
    /// Start a New Palette empties the window, asking first when the palette is not
    /// saved (D258 ninth amendment). What it empties is kept as one step of
    /// the window's history (D258 seventh amendment), so Undo brings the whole palette
    /// back — its name, tree, button height, extensibility mark, buttons and the saved
    /// palette it was opened from. An empty window has nothing to keep.
    /// </summary>
    private void StartOverButton_Click(object sender, RoutedEventArgs e)
    {
        // D258 ninth amendment (his words 2026-12-02: "if palette data has been entered,
        // start a new palette action should have a warning message box"): a palette not
        // saved is asked about first; kept, nothing changes.
        if (HasUnsavedWork && !(StartOverAskOverride?.Invoke(StartOverQuestion) ?? MessageBoxLite.ShowConfirmOverride(
                StartOverQuestion, "Palette Creation Studio", this,
                overrideButtonText: "Discard and Start New",
                cancelButtonText: "Keep It",
                mode: MessageBoxLiteMode.DeletionWarning)))
            return;

        var before = Capture();
        bool held = before.Palette.Buttons.Count > 0 || before.Name.Trim().Length > 0 || before.SavedAs is not null;
        ResetToFreshPalette();
        if (held) Record("Start a New Palette", before, whole: true);
    }

    /// <summary>
    /// Empties the window for a fresh palette: Start a New Palette does it at a
    /// click, and Save does it once the palette is written (his order 2026-10-21:
    /// "once a palette is saved, the palette window can be reset or cleared").
    /// </summary>
    private void ResetToFreshPalette()
    {
        _palette.Name = "";
        _palette.Buttons.Clear();
        _palette.Scope = PaletteScope.System;
        _palette.IsUserExtensible = false;
        _palette.ButtonHeight = PaletteDefinition.DefaultButtonHeight;

        NameBox.Text = "";
        ButtonHeightSlider.Value = PaletteDefinition.DefaultButtonHeight;
        _paletteSelection.Clear();

        // The preview area empties too (his order 2026-10-21: "When the save button
        // is clicked, that display should be cleared as well"): nothing highlighted
        // in the Available list, nothing previewed.
        AvailableList.UnselectAll();
        _previewSource = PreviewSource.None;
        _previewedAvailableItem = null;
        _previewedPaletteIndex = -1;
        _hoveredAvailableItem = null;
        RefreshAll();
        RenderPreviewVisual();

        // A fresh palette: nothing loaded, nothing unsaved, no own entries to keep.
        _savedAs = null;
        _ownEntries = new HashSet<PaletteReference>();
        _dirty = false;
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        string name = NameBox.Text.Trim();
        if (name.Length == 0)
        {
            MessageBoxLite.Show("The palette needs a name before it can be saved.",
                "Palette Creation Studio", this);
            NameBox.Focus();
            return;
        }

        if (_palette.Buttons.Count == 0)
        {
            MessageBoxLite.Show("The palette holds no buttons, so there is nothing to save.",
                "Palette Creation Studio", this);
            return;
        }

        _palette.Name = name;

        bool saved = _palette.Scope == PaletteScope.Local ? SaveLocal(name) : SaveSystem(name);
        if (!saved) return;

        // The Palette Selector opens on the tree the palette went to, so it is seen
        // there at once (D258 thirteenth amendment, as the Saved palettes list did).
        _selectorTree = _palette.Scope;

        TraceLogger.LogInspectorEvent("Palettes",
            $"Saved {_palette.Scope} palette \"{name}\" with {_palette.Buttons.Count} button(s).");
        // Half the house notice's time (his order 2026-10-21: "it needs to run for
        // about half the length it does now"): 1.5 s standing, 0.5 s fading.
        NotificationWindow.Show(
            $"The {_palette.Scope} palette \"{name}\" is saved.", owner: this,
            visibleFor: System.TimeSpan.FromTicks(NotificationWindow.DefaultHold.Ticks / 2));

        // The palette is in its tree; this window empties for the next one. It
        // reopens from the Assets panel like any saved palette. The history goes
        // with it (D258 seventh amendment): what was built is saved.
        ResetToFreshPalette();
        ClearHistory();
    }

    private bool SaveSystem(string name)
    {
        var registry = PaletteAssetRegistry.Instance;
        if (registry.Contains(name) && !ConfirmOverwrite(name, "the system palette store", PaletteScope.System))
            return false;

        if (registry.Register(PaletteToSaveAsSystem())) return true;

        MessageBoxLite.Show(
            "The system palette store refused this palette. The Inspector log says why.",
            "Palette Creation Studio", this);
        return false;
    }

    /// <summary>
    /// A copy of the palette being built, each button marked with who added it, as it
    /// goes into the system palette store (D252 fourteenth amendment): the own entries
    /// of the System palette opened here stay its own entries; a button the user added
    /// earlier stays the user's; a button put on since is the user's when the palette
    /// was opened from the system store and is User Extensible, and otherwise becomes
    /// one of the palette's own entries — a palette begun here holds only its own.
    /// </summary>
    internal PaletteDefinition PaletteToSaveAsSystem()
    {
        var toSave = _palette.Clone();
        bool openedFromSystemStore = _savedAs is { Scope: PaletteScope.System };
        toSave.MarkWhoAdded(_ownEntries, openedFromSystemStore && _palette.IsUserExtensible);
        return toSave;
    }

    private bool SaveLocal(string name)
    {
        var composition = OpenComposition;
        if (composition is null)
        {
            MessageBoxLite.Show(
                "A Local palette is saved inside a composition, and no composition is open.",
                "Palette Creation Studio", this);
            return false;
        }

        int existing = composition.Palettes.FindIndex(p => string.Equals(p.Name, name, StringComparison.Ordinal));
        if (existing >= 0 && !ConfirmOverwrite(name, "this composition", PaletteScope.Local))
            return false;

        var stored = _palette.Clone();
        stored.Scope = PaletteScope.Local;

        if (existing >= 0)
            composition.Palettes[existing] = stored;
        else
            composition.Palettes.Add(stored);

        composition.NotePalettesChanged();
        LocalPalettesChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>
    /// The same-name guard of ruling D251: two choices, Overwrite or a return here to
    /// type a different name, and never a silent replacement. Every path other than a
    /// deliberate click on Overwrite leaves the stored palette alone. When the name
    /// is the one this window's palette was opened under, in the same tree, the
    /// message says so — the question is the same.
    /// </summary>
    private bool ConfirmOverwrite(string name, string where, PaletteScope tree)
    {
        bool reopened = _savedAs is { } saved
            && saved.Scope == tree
            && string.Equals(saved.Name, name, StringComparison.Ordinal);

        string message = reopened
            ? $"\"{name}\" is the saved palette that was opened here for editing. " +
              $"Overwrite writes the palette as it stands here over it, in {where}."
            : $"A palette named \"{name}\" is already in {where}.";

        bool overwrite = MessageBoxLite.ShowConfirmOverride(
            message,
            "Palette Creation Studio", this,
            overrideButtonText: "Overwrite",
            cancelButtonText: "Try a Different Name");

        if (!overwrite)
        {
            NameBox.Focus();
            NameBox.SelectAll();
        }

        return overwrite;
    }

    // ── Opening a saved palette: the Palette Selector (D258 thirteenth amendment) ──

    /// <summary>
    /// Open a Saved Palette: the Palette Selector, opened on the tree the System / Local
    /// button names; the palette chosen there opens here, asking first when the palette
    /// here is not saved. The Saved palettes list that stood at this window's left from
    /// 2026-11-28 (D258 third amendment) is the selector's list now (his words
    /// 2026-12-18: "The names list box isn't wide enough to encompass all the names. We
    /// need a palette selector dialog.").
    /// </summary>
    private void OpenSavedPaletteButton_Click(object sender, RoutedEventArgs e)
    {
        var selector = MakeSelector();
        selector.Owner = this;
        bool chosen = selector.ShowDialog() == true;
        _selectorTree = selector.ShownTree;
        if (chosen && selector.SelectedPalette is { } palette)
            OpenSavedPalette(palette);
    }

    /// <summary>
    /// The tree the Palette Selector opens on: that of the palette last opened here or
    /// saved from here, or the one the selector last showed, whichever came last; System
    /// at first. So a palette just saved is seen at once in its own tree, as the Saved
    /// palettes list turned to it (D258 eleventh amendment, choice (b)).
    /// </summary>
    private PaletteScope _selectorTree = PaletteScope.System;

    /// <summary>
    /// The Palette Selector as this window opens it: the open composition, the palette
    /// open here marked, the tree of <see cref="_selectorTree"/>, and a palette deleted
    /// there that is open here left here as unsaved work. Internal for the tests and the
    /// probe, which show it without waiting on it.
    /// </summary>
    internal PaletteSelectorDialog MakeSelector()
    {
        var selector = new PaletteSelectorDialog
        {
            CompositionProvider = CompositionProvider,
            OpenElsewhere = _savedAs,
            ShownTree = _selectorTree,
        };
        selector.PaletteDeleted += (_, deleted) => NotePaletteDeleted(deleted);
        return selector;
    }

    /// <summary>
    /// A palette was deleted in the Palette Selector. When it is the one open here, it
    /// stays here as a palette not saved, so Save would write it again (D258 fourth
    /// amendment).
    /// </summary>
    private void NotePaletteDeleted(PaletteDefinition deleted)
    {
        if (_savedAs is { } open && open.Scope == deleted.Scope
            && string.Equals(open.Name, deleted.Name, StringComparison.Ordinal))
        {
            _savedAs = null;
            _dirty = true;
        }
    }

    /// <summary>Opens a saved palette here, asking first when the palette here is not saved.</summary>
    internal bool OpenSavedPalette(PaletteDefinition palette)
    {
        if (!MayDiscardWorkFor(palette)) return false;
        return LoadPalette(palette);
    }

    // ── Filling the lists and the preview ─────────────────────────────────────

    /// <summary>
    /// The drop list's first entry (D258): not a type of existing object but the way
    /// to make a new attribute — picking it unrolls the attribute editor from the
    /// bar below the palette (D258 sixth amendment). It lists nothing.
    /// </summary>
    private PaletteCandidateType _newAttributeEntry = null!;

    /// <summary>
    /// The type the drop list showed before New Attribute was picked, restored when
    /// the editor's bar rolls shut.
    /// </summary>
    private PaletteCandidateType? _typeBeforeEditor;

    /// <summary>
    /// Fills the type drop list — Library Attribute first, then New Attribute, then
    /// the catalog's asset types — and selects Library Attribute, so the Available
    /// list opens on the attributes there are (D258 twelfth amendment, his words
    /// 2026-12-15: "Library attributes should be at the top of the available drop
    /// list, so that's what [it] is showing when the studio opens"; before, New
    /// Attribute stood first and the list opened on Rhythmic Cell). Runs once, when
    /// the window loads.
    /// </summary>
    private void PopulateCandidateTypes()
    {
        _newAttributeEntry = new PaletteCandidateType
        {
            Key = "NewAttribute",
            DisplayName = "New Attribute",
            Enumerate = _ => Array.Empty<PaletteCandidate>(),
        };

        var library = PaletteCandidateCatalog.ByKey(PaletteCandidateCatalog.AttributesKey)!;
        var entries = new List<PaletteCandidateType> { library, _newAttributeEntry };
        entries.AddRange(PaletteCandidateCatalog.Types.Where(t => t != library));
        CandidateTypeList.ItemsSource = entries;

        _typeBeforeEditor = library;
        CandidateTypeList.SelectedItem = _typeBeforeEditor;
    }

    private void CandidateTypeList_SelectedItemChanged(object? sender, EventArgs e)
    {
        if (CandidateTypeList.SelectedItem == _newAttributeEntry)
        {
            // An attribute open to be changed is left first, asking when it has
            // changes; kept, the bar stays on it.
            if (!LeaveEditing("begin a new attribute")) return;
            PopulateAvailable();
            RefreshAttributeDestination();
            AttributeEditorBar.Title = _newAttributeEntry.DisplayName;
            AttributeEditorBar.IsActionable = true;
            AttributeEditorBar.IsOpen = true;
            return;
        }

        _typeBeforeEditor = CandidateTypeList.SelectedItem as PaletteCandidateType;
        if (AttributeEditorBar.IsOpen) AttributeEditorBar.IsOpen = false;
        PopulateAvailable();
    }

    /// <summary>
    /// The editor's bar has rolled shut — by OK, by Cancel, or by another type being
    /// picked. It returns to its resting state, unlabeled and inactive, and when New
    /// Attribute is still the picked entry the drop list goes back to the type it
    /// showed before.
    /// </summary>
    private void AttributeEditorBar_Closed(object? sender, EventArgs e)
    {
        // The bar rolled shut on an attribute open to be changed (another type picked,
        // or the bar's own arrow): its changes are asked about; kept, the bar unrolls
        // again on them.
        if (!LeaveEditing("close"))
        {
            Dispatcher.BeginInvoke(new Action(() => UnrollEditor(TitleOfOpenAttribute)));
            return;
        }

        AttributeEditorBar.Title = "";
        AttributeEditorBar.IsActionable = false;

        if (CandidateTypeList.SelectedItem == _newAttributeEntry)
        {
            CandidateTypeList.SelectedItem = _typeBeforeEditor;
            PopulateAvailable();
        }
    }

    /// <summary>
    /// The editor's submit caption in this window: "Add attribute to Palette" (D260
    /// first amendment, his words 2026-11-28: the button "adds the attribute to the
    /// composition rather than to the palette, so both that button's label and its
    /// function need to be context-dependent"). Before, it read "Add attribute to
    /// System Library" or "Add attribute to Composition", naming the tree only.
    /// </summary>
    private void RefreshAttributeDestination() =>
        AttributeDefiner.DestinationName = "Palette";

    /// <summary>
    /// The editor's one submit, in this window: the new attribute's button goes on
    /// the palette being built (D260 first amendment). A palette button holds a
    /// reference and never a copy (D252 point 3), so the attribute itself must live
    /// somewhere: it goes into the tree the System / Local toggle names, as before
    /// (D260) — the system attribute library, or the open composition. Both trees
    /// refuse a name they already hold — a name is an attribute's identity — and a
    /// refusal leaves the entry standing so the name can be changed and submitted
    /// again, with nothing put on the palette.
    /// </summary>
    private void AttributeDefiner_AttributeDefined(object? sender, AttributeDefinedEventArgs e)
    {
        // An attribute opened from a palette button takes the changes where it lives,
        // and its button is already on the palette (D258 fifth amendment).
        if (_editingAttribute is { } editing)
        {
            e.Accepted = ApplyChanges(editing, e.Attribute);
            if (e.Accepted) EndEditing();
            return;
        }

        PaletteScope tree = _palette.Scope;
        if (tree == PaletteScope.System)
        {
            if (!SystemAttributeLibrary.Instance.TryAdd(e.Attribute))
            {
                e.Accepted = false;
                MessageBoxLite.Show(
                    $"The system attribute library already has an attribute named \"{e.Attribute.Name}\". " +
                    "Give this one a different name to distinguish it.",
                    "Duplicate Attribute Name", this);
                return;
            }
        }
        else
        {
            var composition = OpenComposition;
            if (composition is null)
            {
                e.Accepted = false;
                MessageBoxLite.Show(
                    "A Local attribute lives in a composition, and no composition is open. " +
                    "Switch the System / Local button to System to enter it into the system attribute library.",
                    "Palette Creation Studio", this);
                return;
            }

            if (!composition.Attributes.TryAdd(e.Attribute))
            {
                e.Accepted = false;
                MessageBoxLite.Show(
                    $"This composition already has an attribute named \"{e.Attribute.Name}\". " +
                    "Give this one a different name to distinguish it.",
                    "Duplicate Attribute Name", this);
                return;
            }
        }

        // An asset opened from the Names list is an attribute of the library now.
        if (_openedAsset is not null) EndEditing();
        PutNewAttributeOnPalette(e.Attribute.Name, tree);
    }

    /// <summary>
    /// Puts the button of an attribute just entered on the palette being built, as
    /// Add would: at the end of the buttons of its type, selected.
    /// </summary>
    private void PutNewAttributeOnPalette(string name, PaletteScope tree)
    {
        var reference = new PaletteReference
        {
            Scope = tree,
            TargetId = name,
        };
        var before = Capture();
        if (!_palette.TryAdd(reference, ButtonTypeOf)) return;

        _dirty = true;
        _paletteSelection = new List<int> { _palette.Buttons.IndexOf(reference) };
        Record("Add 1 button", before);
        RefreshAll();
        TraceLogger.LogInspectorEvent("Palettes",
            $"New {tree} attribute \"{name}\" entered and its button put on the palette.");
    }

    /// <summary>
    /// Fills the Available list from the type chosen in the drop list, and from that
    /// type only (his order 2026-08-28: the candidate libraries will run to many
    /// hundreds, so a single list of everything will not do). What each type holds is
    /// the catalog's business (<see cref="PaletteCandidateCatalog"/>); the plain list
    /// itself is still the placeholder for the picking surface of ISS-203.
    /// </summary>
    /// <param name="change">
    /// What asked for it: the rows read again, or a key typed in the Search box after
    /// another window may have changed the attributes.
    /// </param>
    private void PopulateAvailable(ListsChange change = ListsChange.RowsReadAgain)
    {
        // The rows are about to be replaced, so whatever the pointer was over is gone.
        _hoveredAvailableItem = null;

        // The Search lane (D538), the two tag lists and the three headings (D538 third
        // amendment) show only for the attributes.
        bool attributes = CandidateTypeList.SelectedItem is PaletteCandidateType { Key: PaletteCandidateCatalog.AttributesKey };
        var shownForAttributes = attributes ? Visibility.Visible : Visibility.Collapsed;
        AttributeSearchLabel.Visibility = shownForAttributes;
        AttributeSearchBox.Visibility = shownForAttributes;
        NameListHeading.Visibility = shownForAttributes;
        SememeTagListHeading.Visibility = shownForAttributes;
        AtomTagListHeading.Visibility = shownForAttributes;
        SememeTagList.Visibility = shownForAttributes;
        AtomTagList.Visibility = shownForAttributes;
        NamesFollowSearch.Visibility = shownForAttributes;
        SememesFollowSearch.Visibility = shownForAttributes;
        AtomsFollowSearch.Visibility = shownForAttributes;

        if (CandidateTypeList.SelectedItem is not PaletteCandidateType type)
        {
            AvailableList.ItemsSource = null;
            SememeTagList.ItemsSource = null;
            AtomTagList.ItemsSource = null;
            RenderPreviewVisual();
            RefreshButtonStates();
            return;
        }

        _available = type.Enumerate(OpenComposition);
        _availableIndex = null;
        _availableMayBeOld = false;
        ShowAvailable(change);
    }

    /// <summary>What asks for the lists to be filled again.</summary>
    private enum ListsChange
    {
        /// <summary>Another type was picked, or the attributes were read again: every list starts again with nothing highlighted.</summary>
        RowsReadAgain,

        /// <summary>The Search box changed: the lists that follow it start again; one that does not keeps its highlight.</summary>
        SearchTyped,

        /// <summary>A Sememe or an atom tag was clicked (D538 fourth amendment): the highlighted tags narrow the lists.</summary>
        TagClicked,

        /// <summary>A check / X button above a list was clicked (D538 sixth amendment): that list is filled again, and every highlight a list still holds stays.</summary>
        FollowsSearchClicked,

        /// <summary>An attribute was deleted (D258 fourteenth amendment): the attributes were read again, and the picked tags that are still there stay picked.</summary>
        AttributeDeleted,
    }

    /// <summary>The lists that follow the Search box: those whose button shows the green check mark (D538 sixth amendment).</summary>
    private ListsFollowingSearch FollowingSearch => new(
        NamesFollowSearch.IsChecked == true,
        SememesFollowSearch.IsChecked == true,
        AtomsFollowSearch.IsChecked == true);

    private void FollowsSearch_Click(object sender, RoutedEventArgs e) =>
        ShowAvailable(ListsChange.FollowsSearchClicked,
            ReferenceEquals(sender, NamesFollowSearch) ? AvailableList
            : ReferenceEquals(sender, SememesFollowSearch) ? SememeTagList : AtomTagList);

    /// <summary>What the picked type holds, as last read; the Available list shows all of it or what the search finds.</summary>
    private IReadOnlyList<PaletteCandidate> _available = Array.Empty<PaletteCandidate>();

    /// <summary>The search tags of <see cref="_available"/>, made at the first search of it (D538 second amendment).</summary>
    private AttributeSearchIndex? _availableIndex;

    /// <summary>
    /// The window has come to the front since <see cref="_available"/> was read. Another
    /// window may have changed the attributes meanwhile and announces nothing here, so
    /// the next search reads them again first.
    /// </summary>
    private bool _availableMayBeOld;

    /// <summary>The window has come to the front. Internal for the tests, whose windows never do.</summary>
    internal void NoteCameToFront()
    {
        _availableMayBeOld = true;
    }

    /// <summary>
    /// Fills the Available list: every entry of the picked type. For the attributes it
    /// fills three lists with what the Search box finds, the nearest first (D538 third
    /// amendment): the Available list with the attributes, by name, and the two lists
    /// beside it with the Sememe tags and the atom tags. What cannot be searched (more
    /// than three entries, or three question marks) empties the lists that follow the
    /// Search box and draws the box's outline in the warning color.
    /// <para>
    /// A LIST WHOSE BUTTON SHOWS THE X (D538 seventh amendment, his words 2026-12-19: "It
    /// should display nothing until an element is clicked in an unchecked box, and then it
    /// should display matches") is empty until an entry is clicked in another list, and
    /// then holds what matches the entry clicked. Typing changes nothing in it, its
    /// highlight and its place included, and neither does a click in the list itself; it
    /// is empty again once no other list has an entry highlighted by a click.
    /// </para>
    /// </summary>
    /// <param name="change">What asks for the lists to be filled.</param>
    /// <param name="at">The list clicked in, or the list whose check / X button was clicked.</param>
    private void ShowAvailable(ListsChange change, ListBox? at = null)
    {
        // The rows are about to be replaced, so whatever the pointer was over is gone.
        _hoveredAvailableItem = null;

        IEnumerable<PaletteCandidate> shown = _available;
        bool error = false;
        _fillingTagLists = true;
        try
        {
            var following = FollowingSearch;
            bool typed = change == ListsChange.SearchTyped;
            if (change == ListsChange.RowsReadAgain || (typed && following.Sememes)) _pickedSememe = null;
            if (change == ListsChange.RowsReadAgain || (typed && following.Atoms)) _pickedAtom = null;

            if (change == ListsChange.AttributeDeleted)
            {
                // The last attribute that carried a picked tag may be the one deleted.
                _availableIndex ??= new AttributeSearchIndex(_available.Select(candidate => candidate.Attribute).ToList());
                var standing = _availableIndex.Search("");
                if (_pickedSememe is not null && !standing.SememeTags.Contains(_pickedSememe)) _pickedSememe = null;
                if (_pickedAtom is not null && !standing.AtomTags.Contains(_pickedAtom)) _pickedAtom = null;
            }

            if (AttributeSearchBox.Visibility == Visibility.Visible)
            {
                bool buttonClicked = change == ListsChange.FollowsSearchClicked;
                bool nameWasHighlighted = HighlightedPlaces().Count > 0;
                var picksBefore = (_pickedSememe, _pickedAtom);

                // A list just given the X keeps its own picked tag only where an entry
                // highlighted in another list finds it.
                if (buttonClicked && !nameWasHighlighted)
                {
                    if (ReferenceEquals(at, SememeTagList) && !following.Sememes && _pickedAtom is null) _pickedSememe = null;
                    if (ReferenceEquals(at, AtomTagList) && !following.Atoms && _pickedSememe is null) _pickedAtom = null;
                }

                var found = FoundByBoxAndPicks(beganToFollow: buttonClicked ? at : null);
                error = found.IsError;
                bool clickGone = buttonClicked && picksBefore != (_pickedSememe, _pickedAtom);

                // A list on the X is left as it stands by typing, by a click in itself,
                // and by another list's button unless that took away what filled it.
                bool LeftStanding(ListBox list, bool follows) => !follows && change switch
                {
                    ListsChange.SearchTyped => true,
                    ListsChange.TagClicked => ReferenceEquals(list, at),
                    ListsChange.FollowsSearchClicked => !ReferenceEquals(list, at) && !clickGone,
                    _ => false,
                };

                shown = LeftStanding(AvailableList, following.Names)
                    ? NamesStanding()
                    : found.Attributes.Select(place => _available[place]);
                FillNames(shown, keepHighlight: buttonClicked || (typed && !following.Names));

                // While a name is highlighted the two lists show its tags (D538 fifth
                // amendment), until a list that follows the Search box is typed for.
                var highlighted = HighlightedPlaces();
                clickGone |= buttonClicked && nameWasHighlighted && highlighted.Count == 0;
                var tags = highlighted.Count > 0 && !typed ? _availableIndex!.TagsOf(highlighted) : found;
                if (!LeftStanding(SememeTagList, following.Sememes)) FillTagList(SememeTagList, tags.SememeTags, _pickedSememe);
                if (!LeftStanding(AtomTagList, following.Atoms)) FillTagList(AtomTagList, tags.AtomTags, _pickedAtom);
            }
            else
            {
                SememeTagList.ItemsSource = null;
                AtomTagList.ItemsSource = null;
                FillNames(shown, keepHighlight: false);
            }

            // Set on the box itself, the magenta stands over the gray and the blue of the
            // box's style; taken off, the style's own outline shows again.
            if (error) AttributeSearchBox.BorderBrush = (System.Windows.Media.Brush)FindResource("Magenta");
            else AttributeSearchBox.ClearValue(Control.BorderBrushProperty);
        }
        finally
        {
            _fillingTagLists = false;
        }

        RenderPreviewVisual();
        RefreshButtonStates();
    }

    /// <summary>
    /// Puts the entries into the Available list. With <paramref name="keepHighlight"/> a
    /// list that already shows these entries is left standing, its highlight and its
    /// place with it; where the entries changed, those highlighted before and still
    /// listed are highlighted again.
    /// </summary>
    private void FillNames(IEnumerable<PaletteCandidate> entries, bool keepHighlight)
    {
        var rows = entries.Select(candidate => new AvailableItem { Candidate = candidate }).ToList();
        if (keepHighlight
            && AvailableList.ItemsSource is List<AvailableItem> standing
            && standing.Count == rows.Count
            && standing.Zip(rows).All(pair => ReferenceEquals(pair.First.Candidate, pair.Second.Candidate)))
            return;

        var highlighted = keepHighlight
            ? AvailableList.SelectedItems.OfType<AvailableItem>().Select(item => item.Display).ToHashSet()
            : new HashSet<string>();
        AvailableList.ItemsSource = rows;
        if (highlighted.Count == 0) return;

        var again = rows.Where(row => highlighted.Contains(row.Display)).ToList();
        foreach (var row in again) AvailableList.SelectedItems.Add(row);
        if (again.Count > 0) AvailableList.ScrollIntoView(again[0]);
    }

    /// <summary>
    /// What the Search box and the two picked tags find. A picked tag is no longer picked
    /// when it is an atom tag picked before another Sememe was clicked, which the
    /// attributes of that Sememe do not hold, or when its list has just begun to follow a
    /// Search box that does not find it. Any other picked tag stands in its list, whether
    /// the letters typed find it or not: with "hab" typed and Habanera highlighted, a
    /// click on the Rhythm shown for it finds every rhythm (D538 fifth amendment).
    /// </summary>
    /// <param name="beganToFollow">The list whose check / X button was just clicked, or null.</param>
    private AttributeSearchResult FoundByBoxAndPicks(ListBox? beganToFollow = null)
    {
        _availableIndex ??= new AttributeSearchIndex(_available.Select(candidate => candidate.Attribute).ToList());
        var following = FollowingSearch;

        if (_pickedSememe is not null && _pickedAtom is not null
            && !_availableIndex.Search("", _pickedSememe).AtomTags.Contains(_pickedAtom))
            _pickedAtom = null;

        var found = _availableIndex.Search(AttributeSearchBox.Text, _pickedSememe, _pickedAtom, following);
        if (_pickedSememe is not null && ReferenceEquals(beganToFollow, SememeTagList) && following.Sememes
            && !found.SememeTags.Contains(_pickedSememe))
        {
            _pickedSememe = null;
            found = _availableIndex.Search(AttributeSearchBox.Text, null, _pickedAtom, following);
        }
        if (_pickedAtom is not null && ReferenceEquals(beganToFollow, AtomTagList) && following.Atoms
            && !found.AtomTags.Contains(_pickedAtom))
        {
            _pickedAtom = null;
            found = _availableIndex.Search(AttributeSearchBox.Text, _pickedSememe, null, following);
        }

        return found with
        {
            SememeTags = WithPicked(found.SememeTags, _pickedSememe),
            AtomTags = WithPicked(found.AtomTags, _pickedAtom),
        };

        static IReadOnlyList<string> WithPicked(IReadOnlyList<string> tags, string? picked) =>
            picked is null || tags.Contains(picked) ? tags : tags.Prepend(picked).ToArray();
    }

    /// <summary>
    /// The entries the Names list shows, for a list on the X that stays as it is. They are
    /// taken from <see cref="_available"/> by what they show, since the attributes may have
    /// been read again since; one that is gone is left out.
    /// </summary>
    private List<PaletteCandidate> NamesStanding()
    {
        var byDisplay = _available.ToLookup(candidate => candidate.Display);
        return AvailableList.Items.OfType<AvailableItem>()
            .Select(item => item.Display).Distinct()
            .SelectMany(display => byDisplay[display])
            .ToList();
    }

    /// <summary>The places in <see cref="_available"/> of the names highlighted in the Names list.</summary>
    private List<int> HighlightedPlaces() =>
        AvailableList.SelectedItems.OfType<AvailableItem>()
            .Select(item => PlaceInAvailable(item.Candidate))
            .Where(place => place >= 0)
            .ToList();

    /// <summary>
    /// The Sememe tag and the atom tag clicked in their lists (D538 fourth amendment), or
    /// null. They are kept here, not read from the lists' highlight, because the lists
    /// show other tags while a name is highlighted (<see cref="ShowTagsOfHighlightedNames"/>).
    /// </summary>
    private string? _pickedSememe, _pickedAtom;

    /// <summary>
    /// True while this window fills the three lists, so its own changes to their
    /// highlight are not taken for clicks.
    /// </summary>
    private bool _fillingTagLists;

    /// <summary>
    /// A name was clicked in the Names list, or its highlight went (D538 fifth amendment,
    /// his words 2026-12-14: "I single-click a name in the names list box. It's sememe,
    /// and atoms should show."): while names are highlighted, the Sememes list shows the
    /// Sememes of the highlighted attributes and the Atoms list their atom tags, and
    /// nothing else; with no name highlighted the two lists show again what the Search
    /// box and the picked tags find. The Names list itself is not changed.
    /// </summary>
    private void ShowTagsOfHighlightedNames()
    {
        if (_fillingTagLists || AttributeSearchBox.Visibility != Visibility.Visible) return;

        var highlighted = HighlightedPlaces();

        _fillingTagLists = true;
        try
        {
            var found = highlighted.Count > 0 && _availableIndex is not null
                ? _availableIndex.TagsOf(highlighted)
                : FoundByBoxAndPicks();
            FillTagList(SememeTagList, found.SememeTags, _pickedSememe);
            FillTagList(AtomTagList, found.AtomTags, _pickedAtom);
        }
        finally
        {
            _fillingTagLists = false;
        }
    }

    /// <summary>The place of a candidate in <see cref="_available"/>, the list the search index was made of, or -1.</summary>
    private int PlaceInAvailable(PaletteCandidate candidate)
    {
        for (int place = 0; place < _available.Count; place++)
            if (ReferenceEquals(_available[place], candidate)) return place;
        return -1;
    }

    /// <summary>
    /// Puts the tags into one of the two tag lists and highlights the picked one. A list
    /// that already shows these tags is left standing, so it does not scroll back to its
    /// top at a click in it.
    /// </summary>
    private static void FillTagList(ListBox list, IReadOnlyList<string> tags, string? picked)
    {
        if (list.ItemsSource is not IReadOnlyList<string> shown || !shown.SequenceEqual(tags))
            list.ItemsSource = tags;
        list.SelectedItem = picked;
    }

    /// <summary>
    /// A Sememe or an atom tag was clicked (D538 fourth amendment): the Names list is
    /// narrowed to the attributes of the highlighted Sememe that hold the highlighted
    /// atom tag, and the Atoms list to the atom tags of the highlighted Sememe's
    /// attributes.
    /// </summary>
    private void TagList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingTagLists) return;

        if (ReferenceEquals(sender, SememeTagList)) _pickedSememe = SememeTagList.SelectedItem as string;
        else _pickedAtom = AtomTagList.SelectedItem as string;
        ShowAvailable(ListsChange.TagClicked, (ListBox)sender);
    }

    /// <summary>
    /// A click on the tag that is highlighted already takes its highlight off, and what
    /// it narrowed shows whole again: a list of one choice offers no other way back but
    /// changing the Search box.
    /// </summary>
    private void TagList_PreviewMouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is not ListBox list || e.OriginalSource is not DependencyObject source) return;
        if (ItemsControl.ContainerFromElement(list, source) is not ListBoxItem { IsSelected: true }) return;

        list.SelectedItem = null;
        e.Handled = true;
    }

    private void AttributeSearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_availableMayBeOld) PopulateAvailable(ListsChange.SearchTyped);
        else ShowAvailable(ListsChange.SearchTyped);
    }

    private void RefreshAll()
    {
        SplitBorderToggle.SetState(ScopeToggle,
            _palette.Scope == PaletteScope.System
                ? SplitBorderToggleState.Initial
                : SplitBorderToggleState.Alternate);
        ScopeToggle.Content = _palette.Scope == PaletteScope.System ? "System" : "Local";

        // The same two-state button, driven the same way: fixed is the starting
        // state, extensible the alternate (D252 fourth amendment). A Local palette
        // is always extensible (D252 thirteenth amendment): it reads User Extensible
        // there, greyed out, and only a System palette is given the choice.
        SplitBorderToggle.SetState(ExtensibleToggle,
            _palette.IsUserExtensible
                ? SplitBorderToggleState.Alternate
                : SplitBorderToggleState.Initial);
        ExtensibleToggle.Content = _palette.IsUserExtensible ? "User Extensible" : "System Fixed";
        ExtensibleToggle.IsEnabled = _palette.Scope == PaletteScope.System;
        RefreshAttributeDestination();

        RefreshPreview();
        RefreshButtonStates();
    }

    /// <summary>The palette control standing in the box now, or null while the box has no size.</summary>
    private StudioPaletteControl? _preview;

    /// <summary>For the tests: the palette standing in the box now.</summary>
    internal StudioPaletteControl? PaletteShown => _preview;

    /// <summary>
    /// Makes the palette anew: a palette is configured when it is made and not after
    /// (D252 point 1 as amended 2026-10-20), so each change here is shown by a new
    /// palette at the size the box has, and the selection is put back onto it.
    /// Before the box is laid out it has no size, and the first palette is made
    /// when <see cref="PreviewHost_SizeChanged"/> fires.
    /// </summary>
    private void RefreshPreview()
    {
        PreviewHost.Child = null;
        _preview = null;

        var border = PreviewHost.BorderThickness;
        double width = PreviewHost.ActualWidth - border.Left - border.Right;
        double height = PreviewHost.ActualHeight - border.Top - border.Bottom;
        if (width <= 0 || height <= 0) return;

        GatherPaletteByType();

        // The studio's own palette: the plain palette's function, with the right-click
        // menu and the double-click of D258 fifth amendment.
        var control = new StudioPaletteControl(
            new PaletteConfiguration(_palette, OpenComposition, width, height));
        _preview = control;
        control.SelectionChanged += Preview_SelectionChanged;
        control.ButtonMenuRequested += Preview_ButtonMenuRequested;
        control.ButtonDoubleClicked += Preview_ButtonDoubleClicked;
        PreviewHost.Child = control;

        // Indices with no drawn button are passed over, and the control reports
        // back what it kept, so the studio's record never names a button that is
        // not there.
        control.SetSelection(_paletteSelection);
    }

    /// <summary>
    /// Puts the buttons of each type together in the palette being built, before it
    /// is drawn (D252 eleventh amendment). The order changes only for a palette
    /// saved before that amendment, or when an attribute's Type was changed after
    /// its button was put on; the palette control gathers its own copy the same
    /// way, so the selection's indices name the same buttons in both. A selected
    /// button stays selected wherever it lands. A changed order is not unsaved
    /// work: a palette closed without saving is gathered again when next drawn.
    /// </summary>
    private void GatherPaletteByType()
    {
        var selected = _paletteSelection
            .Where(index => index >= 0 && index < _palette.Buttons.Count)
            .Select(index => _palette.Buttons[index])
            .ToList();

        if (!_palette.GatherByType(ButtonTypeOf)) return;

        _paletteSelection = selected
            .Select(reference => _palette.Buttons.IndexOf(reference))
            .OrderBy(index => index)
            .ToList();
    }

    private void PreviewHost_SizeChanged(object sender, SizeChangedEventArgs e) => RefreshPreview();

    /// <summary>Which list the previewed entry was last clicked in.</summary>
    private enum PreviewSource { None, Available, Palette }

    private PreviewSource _previewSource = PreviewSource.None;

    /// <summary>
    /// The Available entry the pointer is over right now, or null. While it stands,
    /// the preview area draws IT (his order 2026-08-30: as the pointer highlights an
    /// entry, its button previews — the buttons are often more explanatory than the
    /// list entries); the click-based preview beneath is untouched and returns the
    /// moment the pointer leaves the list.
    /// </summary>
    private AvailableItem? _hoveredAvailableItem;

    /// <summary>The previewed Available entry, when the source is that list.</summary>
    private AvailableItem? _previewedAvailableItem;

    /// <summary>The previewed palette button's index, when the source is the palette.</summary>
    private int _previewedPaletteIndex = -1;

    /// <summary>
    /// The preview area's widest — narrower than the 180px column beside the
    /// Available list, and the XAML Viewbox carries the same number as its
    /// MaxWidth/MaxHeight.
    /// </summary>
    private const double PreviewAreaWidth = 142;

    /// <summary>
    /// How far the preview may ENLARGE a button visual past its natural size (his
    /// correction 2026-09-02: full-width enlargement of a small cell plate went
    /// overboard). A visual wider than the area is still shown whole, at less than
    /// natural size when it must be.
    /// </summary>
    private const double PreviewMaxMagnification = 2.5;

    /// <summary>
    /// The pointer moved over the Available list: the entry under it — the one whose
    /// row is highlighting — takes the preview area for as long as it is hovered.
    /// </summary>
    private void AvailableList_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        var hovered = (ItemsControl.ContainerFromElement(AvailableList, (DependencyObject)e.OriginalSource)
            as ListBoxItem)?.Content as AvailableItem;

        if (ReferenceEquals(hovered, _hoveredAvailableItem)) return;

        _hoveredAvailableItem = hovered;
        RenderPreviewVisual();
    }

    /// <summary>The pointer left the list: the click-based preview returns.</summary>
    private void AvailableList_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_hoveredAvailableItem is null) return;

        _hoveredAvailableItem = null;
        RenderPreviewVisual();
    }

    /// <summary>
    /// The attribute whose button the preview area should draw: the Available entry under
    /// the pointer while there is one (an asset as the attribute it would become),
    /// otherwise the entry last clicked in either list, resolved live so a stale pointer
    /// can never be drawn. Null when nothing is hovered or highlighted anywhere.
    /// </summary>
    private Zylafaun.Models.Sketch.ZyAttribute? PreviewedAttribute()
    {
        if (_hoveredAvailableItem is not null)
            return _hoveredAvailableItem.Candidate.Attribute;

        if (_previewSource == PreviewSource.Available)
            return _previewedAvailableItem?.Candidate.Attribute;

        if (_previewSource == PreviewSource.Palette
            && _previewedPaletteIndex >= 0 && _previewedPaletteIndex < _palette.Buttons.Count)
            return PaletteButtonTypes.AttributeOf(_palette.Buttons[_previewedPaletteIndex], OpenComposition);

        return null;
    }

    /// <summary>
    /// Draws the previewed entry's button visual into the preview area at the
    /// palette's current button height (a type pick alone previews nothing — his
    /// correction of 2026-08-28 withdrawing the random grayed example). The visual
    /// takes no pointer action, so a pass over it raises the area's own explanation,
    /// not the entry's. With nothing previewed the area is empty.
    /// </summary>
    private void RenderPreviewVisual()
    {
        var visual = PreviewedAttribute() is { } attribute
            ? PaletteButtonVisualRegistry.CreateVisual(attribute, new PaletteVisualContext
            {
                ButtonHeight = _palette.ButtonHeight,
                Composition = OpenComposition,
            })
            : null;

        if (visual is not null)
        {
            visual.IsHitTestVisible = false;

            // The area's Viewbox stretches whatever it holds to the full 142px width,
            // which magnified a small cell plate more than 3× — the name under the
            // cell then read oversized (his correction 2026-09-02: the enlargement
            // "went overboard"). The magnification is capped instead: a visual grows
            // at most PreviewMaxMagnification times its natural size, and a wide one
            // still stops at the area's edge. The two knobs are named below.
            visual.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double naturalWidth = visual.DesiredSize.Width;
            PreviewVisualBox.Width = naturalWidth > 0
                ? Math.Min(PreviewAreaWidth, naturalWidth * PreviewMaxMagnification)
                : double.NaN;
        }

        PreviewVisualBox.Child = visual;
        PreviewVisualHost.Visibility = visual is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void RefreshButtonStates()
    {
        AddButton.IsEnabled = AvailableList.SelectedItems.Count > 0;

        // D252 fourteenth amendment: greyed out while a selected button is one of the
        // own entries of the System palette opened here.
        RemoveButton.IsEnabled = CanRemoveSelection;

        // The arrows move ONE button, among the buttons of its type; with several
        // selected they stay off, and for the first and the last button of a type the
        // arrow that would move it past the buttons of its type is off.
        bool single = _paletteSelection.Count == 1;
        int index = single ? _paletteSelection[0] : -1;
        var typeOf = ButtonTypeOf;
        MoveEarlierButton.IsEnabled = single && _palette.CanMove(index, index - 1, typeOf);
        MoveLaterButton.IsEnabled = single && _palette.CanMove(index, index + 1, typeOf);

    }
}
