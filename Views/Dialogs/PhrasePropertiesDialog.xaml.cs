using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Unified properties dialog for <see cref="PhraseNode"/> nodes.
/// Used by both the structural timeline and the 3D navigator.
/// Operates as a modeless tool window: the corner minus button parks it in
/// the piano roll's MinimizedDialogsLane; the Save button is enabled only
/// when edits exist; Left/Right arrow keys auto-save and step to the
/// previous/next sibling <see cref="PhraseNode"/>.
/// </summary>
public partial class PhrasePropertiesDialog : DialogLiteWindow
{
    private PhraseNode _node;
    private DeepStructureNode? _deepNode;

    /// <summary>
    /// True while <see cref="LoadPhrase"/> is repopulating the controls so
    /// dirty-tracking handlers don't flag programmatic changes as user edits.
    /// </summary>
    private bool _suppressDirty;

    /// <summary>
    /// Whether the user has changed any field since the last load/save.
    /// Save button enabled state and arrow-key auto-save are gated on this.
    /// </summary>
    private bool _isDirty;

    /// <summary>
    /// Pending per-phrase contour overrides, edited via the Contour &amp; Shape
    /// sub-dialog and committed to the node in <see cref="CommitToNode"/>. Mirrors
    /// the morphology-dimension "pending profile" pattern in
    /// <see cref="ChantUnitPropertiesDialog"/>.
    /// </summary>
    private PhraseContourOverrides? _pendingContourOverrides;

    /// <summary>The currently-loaded <see cref="PhraseNode"/>.</summary>
    public PhraseNode CurrentPhrase => _node;

    /// <summary>
    /// True when the user ticked "Auto-complete structure on close". The caller
    /// (timeline control) completes this phrase's subtree on close (ISS-005).
    /// </summary>
    public bool AutoCompleteOnClose => AutoCompleteCheckBox.IsChecked == true;

    /// <summary>
    /// Raised when the user presses Left/Right while the dialog has focus
    /// (and focus is not in a text field). The opener (structural timeline
    /// or 3D navigator) is expected to move its own selection by one phrase
    /// and call <see cref="LoadPhrase"/> to retarget this dialog. If no
    /// handler is attached, the dialog falls back to walking
    /// <see cref="ChantTimelineNode.Previous"/>/<see cref="ChantTimelineNode.Next"/>
    /// itself so it remains usable in isolation.
    /// Auto-save of pending edits has already happened (and succeeded)
    /// before this event fires.
    /// </summary>
    public event EventHandler<PhraseNavigationEventArgs>? NavigationRequested;

    /// <summary>
    /// Sentinel item displayed at the top of the PhraseTypeKind combo to represent "no selection" (null).
    /// </summary>
    private const string NoneItem = "(None)";

    /// <summary>
    /// Creates the dialog for a <see cref="PhraseNode"/>.
    /// </summary>
    /// <param name="node">The phrase node to edit.</param>
    /// <param name="deepNode">
    /// Optional deep-structure node for sheaf info display.
    /// Pass non-null when opened from the 3D navigator.
    /// </param>
    /// <summary>Single-instance: it carries a corner minus button and parks in the lane.</summary>
    protected override bool IsSingleInstance => true;

    public PhrasePropertiesDialog(PhraseNode node, DeepStructureNode? deepNode = null)
    {
        _node = node;
        _deepNode = deepNode;
        InitializeComponent();

        // PhraseTypeKind is nullable — prepend a "(None)" sentinel
        var phraseTypes = new List<object> { NoneItem };
        phraseTypes.AddRange(Enum.GetValues<PhraseTypeKind>().Cast<object>());
        PhraseTypeKindCombo.ItemsSource = phraseTypes;

        PhraseComponentCombo.ItemsSource = Enum.GetValues<PhraseComponentKind>();

        // Mode: "(inherit)" + "Mode 1" through "Mode 9" (9 = Aeolian)
        ModeCombo.Items.Add("(inherit)");
        for (int m = 1; m <= 9; m++)
            ModeCombo.Items.Add(m == 9 ? "Mode 9 (Aeolian)" : $"Mode {m}");

        TextureComboHelper.Populate(TextureCombo);

        WireDirtyHandlers();

        // Arrow-key navigation between sibling phrase nodes.
        PreviewKeyDown += OnPreviewKeyDown;

        LoadPhrase(node, deepNode);
    }

    /// <summary>
    /// Retargets this open dialog at a different <see cref="PhraseNode"/>
    /// without closing/recreating the window. Mirrors WordEditorDialog.LoadWord.
    /// </summary>
    public void LoadPhrase(PhraseNode node, DeepStructureNode? deepNode = null)
    {
        _node = node;
        _deepNode = deepNode;

        _suppressDirty = true;
        try
        {
            HeaderLabel.Text = $"Phrase: {node.Label}";

            if (deepNode != null)
            {
                SheafInfoLabel.Text = $"Role: {deepNode.Role ?? "(none)"}  |  Offset: {deepNode.Offset}  |  Length: {deepNode.Length}";
                SheafInfoLabel.Visibility = Visibility.Visible;
            }
            else
            {
                SheafInfoLabel.Visibility = Visibility.Collapsed;
            }

            PhraseTypeKindCombo.SelectedItem = node.PhraseTypeKind.HasValue
                ? (object)node.PhraseTypeKind.Value
                : NoneItem;

            PhraseComponentCombo.SelectedItem = node.PhraseComponent;

            DurationTextBox.Text = node.Duration.ToString("F3", CultureInfo.InvariantCulture);

            ModeCombo.SelectedIndex = node.Mode is int md && md >= 1 && md <= 9 ? md : 0;

            TextureComboHelper.Select(TextureCombo, node.TextureState);

            CentoReferenceTextBox.Text = node.CentoReference ?? string.Empty;

            MoraVociCheckBox.IsChecked = node.HasMoraVoci;

            LockCheckBox.IsChecked = node.IsLocked;

            _pendingContourOverrides = node.ContourOverrides;
            UpdateContourButtonHighlight();

            // Realization (D375): one slider, Stochastic to Centonization; an unset
            // phrase shows the middle (D375 first amendment).
            RealizationSlider.LoadFrom(node);

            // Read-only obligation diagnostic. Populated after chant generation
            // (including autocomplete-driven FinishTree); null until the phrase
            // has gone through ChantPhraseOrchestrator at least once. Explicit
            // "(not yet generated)" text differentiates the null case from a
            // generated phrase that legitimately discharged to zero — a
            // Termination/Cadential phrase always finishes at (0, 0) because
            // its Cadential component carries dis=(∞, ∞) per spec §1.
            ObligationStateLabel.Text = node.ObligationStateAtEnd is { } o
                ? string.Format(CultureInfo.InvariantCulture,
                    "O_close {0:F2} · O_link {1:F2}", o.Close, o.Link)
                : "(not yet generated)";
        }
        finally
        {
            _suppressDirty = false;
        }

        SetDirty(false);
    }

    /// <summary>
    /// Subscribes to change notifications from every editable control so the
    /// Save button only lights up when the user has actually modified something.
    /// </summary>
    private void WireDirtyHandlers()
    {
        PhraseTypeKindCombo.SelectionChanged += OnEditChanged;
        PhraseComponentCombo.SelectionChanged += OnEditChanged;
        ModeCombo.SelectionChanged += OnEditChanged;
        TextureCombo.SelectionChanged += OnEditChanged;
        DurationTextBox.TextChanged += OnEditChanged;
        CentoReferenceTextBox.TextChanged += OnEditChanged;
        MoraVociCheckBox.Checked += OnEditChanged;
        MoraVociCheckBox.Unchecked += OnEditChanged;
        LockCheckBox.Checked += OnEditChanged;
        LockCheckBox.Unchecked += OnEditChanged;

        // The realization slider exposes its share as a DependencyProperty;
        // DependencyPropertyDescriptor observes it without a dedicated event.
        DependencyPropertyDescriptor
            .FromProperty(RealizationMixSlider.CentonizationShareProperty, typeof(RealizationMixSlider))
            .AddValueChanged(RealizationSlider, OnEditChanged);
    }

    private void OnEditChanged(object? sender, EventArgs e)
    {
        if (_suppressDirty) return;
        SetDirty(true);
    }

    private void SetDirty(bool dirty)
    {
        _isDirty = dirty;
        SaveButton.IsEnabled = dirty;
    }

    /// <summary>
    /// Commits dialog field values to <see cref="_node"/>. Returns false (and
    /// shows a warning) if any field fails validation; in that case the node
    /// is left untouched and the dirty state is preserved.
    /// </summary>
    private bool CommitToNode()
    {
        if (!double.TryParse(DurationTextBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var duration) || duration <= 0)
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Duration must be a positive number.", "Phrase Properties", MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        _node.Duration = duration;

        if (PhraseTypeKindCombo.SelectedItem is PhraseTypeKind ptk)
            _node.PhraseTypeKind = ptk;
        else
            _node.PhraseTypeKind = null;

        if (PhraseComponentCombo.SelectedItem is PhraseComponentKind pc)
            _node.PhraseComponent = pc;

        // Index 0 = "(inherit)" → null; 1–9 = Mode 1–9
        _node.Mode = ModeCombo.SelectedIndex >= 1 ? ModeCombo.SelectedIndex : null;

        _node.TextureState = TextureComboHelper.Read(TextureCombo);

        RealizationSlider.WriteTo(_node);

        _node.CentoReference = string.IsNullOrWhiteSpace(CentoReferenceTextBox.Text)
            ? null
            : CentoReferenceTextBox.Text.Trim();

        _node.HasMoraVoci = MoraVociCheckBox.IsChecked == true;
        _node.IsLocked = LockCheckBox.IsChecked == true;

        _node.ContourOverrides = _pendingContourOverrides;

        // Sync deep-structure display name if present
        if (_deepNode != null)
            _deepNode.Name = _node.Label;

        SetDirty(false);
        return true;
    }

    private void Save_Click(object sender, RoutedEventArgs e) => CommitToNode();

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>
    /// Opens the per-phrase Contour &amp; Shape tuning sub-dialog, seeded with the
    /// pending overrides and the current global contour values (shown as the
    /// inherited defaults). On OK the result is stashed in
    /// <see cref="_pendingContourOverrides"/> and committed to the node on Save —
    /// the same deferred-commit flow as every other field here.
    /// </summary>
    private void ContourShapeButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ContourShapeTuningDialog(
            _pendingContourOverrides,
            ConjunctDominanceParameters.Dial,
            RepercussionParameters.Dial,
            ObligationBiasParameters.Current)
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        if (dialog.ShowDialog() == true)
        {
            _pendingContourOverrides = dialog.Result;
            UpdateContourButtonHighlight();
            SetDirty(true);
        }
    }

    /// <summary>
    /// Bolds and re-labels the Contour &amp; Shape button when this phrase carries
    /// an override, so the divergence from the global default is visible at a glance.
    /// </summary>
    private void UpdateContourButtonHighlight()
    {
        bool hasOverride = _pendingContourOverrides is { IsEmpty: false };
        ContourShapeButton.FontWeight = hasOverride ? FontWeights.Bold : FontWeights.Normal;
        ContourShapeButton.Content = hasOverride ? "Contour & Shape ●" : "Contour & Shape…";
    }

    /// <summary>
    /// Left/Right arrow keys navigate to the previous/next sibling
    /// <see cref="PhraseNode"/> in the timeline doubly-linked list. If the
    /// current edits are dirty they are auto-saved first; if they fail
    /// validation, navigation is cancelled.
    /// Arrow keys are ignored while focus is in any text-entry control so
    /// caret movement still works during editing.
    /// </summary>
    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Left && e.Key != Key.Right) return;

        // Don't hijack arrow keys inside text entry fields.
        if (Keyboard.FocusedElement is TextBoxBase) return;

        // Auto-save before navigating; cancel navigation if validation fails
        // so the user can correct the offending field.
        if (_isDirty && !CommitToNode())
        {
            e.Handled = true;
            return;
        }

        var direction = e.Key == Key.Left
            ? PhraseNavigationDirection.Previous
            : PhraseNavigationDirection.Next;

        // Prefer the navigator-driven path: it knows the visual selection,
        // can skip filtered/hidden nodes, and keeps the highlighted node in
        // sync with the dialog. Falls back to a local sibling walk only
        // when nothing is wired up (e.g. dialog opened standalone).
        if (NavigationRequested is { } handler)
        {
            handler(this, new PhraseNavigationEventArgs(direction));
            e.Handled = true;
            return;
        }

        var target = FindAdjacentPhrase(_node, forward: direction == PhraseNavigationDirection.Next);
        if (target == null) return;

        // Sheaf info only makes sense for the originally-opened deep node;
        // siblings reached via the local fallback hide the sheaf line.
        LoadPhrase(target, deepNode: null);
        e.Handled = true;
    }

    private static PhraseNode? FindAdjacentPhrase(ChantTimelineNode from, bool forward)
    {
        var cursor = forward ? from.Next : from.Previous;
        while (cursor != null)
        {
            if (cursor is PhraseNode p) return p;
            cursor = forward ? cursor.Next : cursor.Previous;
        }
        return null;
    }
}

/// <summary>Direction of a phrase navigation request.</summary>
public enum PhraseNavigationDirection
{
    Previous,
    Next,
}

/// <summary>
/// Event payload for <see cref="PhrasePropertiesDialog.NavigationRequested"/>.
/// The handler should move its visible selection by one phrase in
/// <see cref="Direction"/> and call
/// <see cref="PhrasePropertiesDialog.LoadPhrase"/> to retarget the dialog.
/// </summary>
public sealed class PhraseNavigationEventArgs : EventArgs
{
    public PhraseNavigationEventArgs(PhraseNavigationDirection direction)
    {
        Direction = direction;
    }

    public PhraseNavigationDirection Direction { get; }
}
