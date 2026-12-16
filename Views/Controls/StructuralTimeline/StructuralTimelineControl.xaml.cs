using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Controls how timeline nodes are laid out when they exceed available width.
/// </summary>
public enum TimelineLayoutMode
{
    /// <summary>All nodes are scaled to fit within a single row.</summary>
    StretchToFit,

    /// <summary>Nodes keep their natural size and wrap to additional rows when full.</summary>
    FoldWhenFull
}

/// <summary>
/// A structural Chant Suite interface for extended Modal chant works.
/// Uses a doubly linked list model where position is derived at render time
/// by traversing from head and accumulating durations.
/// </summary>
public partial class StructuralTimelineControl : UserControl
{
    private static readonly SolidColorBrush RulerTextBrush = new(Color.FromRgb(0x88, 0x88, 0x88));
    private static readonly SolidColorBrush RulerTickBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush DropIndicatorBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush CenterLineBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));

    // ═══════════════════════════════════════════════════════════════════════════
    // Russian Doll Navigation - EditingContext
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// EditingContext dependency property for Russian Doll navigation.
    /// </summary>
    public static readonly DependencyProperty EditingContextProperty =
        DependencyProperty.Register(
            nameof(EditingContext),
            typeof(EditingContext),
            typeof(StructuralTimelineControl),
            new PropertyMetadata(null, OnEditingContextChanged));

    /// <summary>
    /// The editing context that manages navigation state and level transitions.
    /// </summary>
    public EditingContext? EditingContext
    {
        get => (EditingContext?)GetValue(EditingContextProperty);
        set => SetValue(EditingContextProperty, value);
    }

    private static void OnEditingContextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelineControl control)
        {
            control.OnEditingContextChanged((EditingContext?)e.OldValue, (EditingContext?)e.NewValue);
        }
    }

    private void OnEditingContextChanged(EditingContext? oldContext, EditingContext? newContext)
    {
        // Delegate context management to the ViewModel
        _vm.EditingContext = newContext;

        // Update UI for new context
        UpdateForCurrentLevel();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Composition pass-through for deep structure projection
    // ═══════════════════════════════════════════════════════════════════════════

    public static readonly DependencyProperty CompositionProperty =
        DependencyProperty.Register(
            nameof(Composition),
            typeof(Composition),
            typeof(StructuralTimelineControl),
            new PropertyMetadata(null, OnCompositionChanged));

    public Composition? Composition
    {
        get => (Composition?)GetValue(CompositionProperty);
        set => SetValue(CompositionProperty, value);
    }

    private static void OnCompositionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelineControl control)
        {
            control._vm.Composition = (Composition?)e.NewValue;
        }
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Composition NameID - Read from the Asset Storage configuration field
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// CompositionNameId dependency property. Bound from the parent to the
    /// Asset Storage control's ResourceTitle field. Used by "Begin Creation"
    /// to name the composition tree root.
    /// </summary>
    public static readonly DependencyProperty CompositionNameIdProperty =
        DependencyProperty.Register(
            nameof(CompositionNameId),
            typeof(string),
            typeof(StructuralTimelineControl),
            new PropertyMetadata(string.Empty, OnCompositionNameIdChanged));

    private static void OnCompositionNameIdChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not StructuralTimelineControl control) return;
        var suiteRoot = control._vm?.ChantSuiteRoot;
        if (suiteRoot == null) return;

        string newId = (e.NewValue as string) ?? string.Empty;
        suiteRoot.Title = string.IsNullOrWhiteSpace(newId)
            ? ChantSuiteNode.PlaceholderTitle
            : newId;
    }

    /// <summary>
    /// The composition NameID read from the Configuration ID text field.
    /// </summary>
    public string CompositionNameId
    {
        get => (string)GetValue(CompositionNameIdProperty);
        set => SetValue(CompositionNameIdProperty, value);
    }

    /// <summary>
    /// Raised when the "Begin Creation" handler needs the user to enter a NameID.
    /// The parent should focus the Asset Storage title text field.
    /// </summary>
    public event EventHandler? FocusNameIdRequested;

    /// <summary>
    /// Raised when the "Begin Creation" handler detects no mode selection.
    /// The parent should focus the Form Mode combo box.
    /// </summary>
    public event EventHandler? FocusModeRequested;

    /// <summary>
    /// Callback provided by the parent to check whether a mode preset has been selected.
    /// Returns true if a mode is selected, false otherwise.
    /// </summary>
    public Func<bool>? IsModeSelectedCheck { get; set; }

    // ═══════════════════════════════════════════════════════════════════════════
    // Genre Configuration - Controls palette highlighting and default sequences
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// CurrentGenre dependency property for genre-aware palette behavior.
    /// </summary>
    public static readonly DependencyProperty CurrentGenreProperty =
        DependencyProperty.Register(
            nameof(CurrentGenre),
            typeof(ChantLevelKind?),
            typeof(StructuralTimelineControl),
            new PropertyMetadata(null, OnCurrentGenreChanged));

    /// <summary>
    /// The current chant genre being edited. Controls which phrase types are
    /// highlighted as "frequent" in the palette, and provides the default
    /// phrase sequence when a new genre is initialized.
    /// </summary>
    public ChantLevelKind? CurrentGenre
    {
        get => (ChantLevelKind?)GetValue(CurrentGenreProperty);
        set => SetValue(CurrentGenreProperty, value);
    }

    private static void OnCurrentGenreChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelineControl control)
        {
            control.OnCurrentGenreChanged((ChantLevelKind?)e.OldValue, (ChantLevelKind?)e.NewValue);
        }
    }

    private void OnCurrentGenreChanged(ChantLevelKind? oldGenre, ChantLevelKind? newGenre)
    {
        // Update palette highlighting for the new genre
        UpdateFrequentPhraseHighlighting();

        // Update the palette to show only genre-applicable phrase types
        var level = EditingContext?.CurrentLevel ?? EditingLevel.ChantSuite;
        UpdatePaletteForLevel(level);
    }

    private void DrillUpButton_Click(object sender, RoutedEventArgs e)
    {
        EditingContext?.DrillUp();
    }

    // At the Chant Suite level the Forms / Units button (D573) switches the palette
    // between the forms palette — the liturgical-assemblage templates, shown first —
    // and the units palette, the individual chant-unit kinds. Clicking a chant-unit
    // palette item appends that unit (see PaletteItem_MouseUp), and its properties
    // are edited later by opening the node.
    private bool _showSuiteComponentsPalette;

    private void PaletteKindToggle_Click(object sender, RoutedEventArgs e)
    {
        _showSuiteComponentsPalette = !_showSuiteComponentsPalette;
        UpdatePaletteForLevel(EditingContext?.CurrentLevel ?? EditingLevel.ChantSuite);
    }

    /// <summary>D573: the Forms / Units button shows which palette is up.</summary>
    private void RefreshPaletteKindToggle()
    {
        if (FindName("PaletteKindToggle") is not Button toggle) return;
        SplitBorderToggle.SetState(toggle, _showSuiteComponentsPalette
            ? SplitBorderToggleState.Alternate
            : SplitBorderToggleState.Initial);
        toggle.Content = _showSuiteComponentsPalette ? "Units" : "Forms";
    }

    /// <summary>
    /// Updates the entire control UI based on the current editing level.
    /// </summary>
    private void UpdateForCurrentLevel()
    {
        var level = EditingContext?.CurrentLevel ?? EditingLevel.ChantSuite;

        // Update palette visibility
        UpdatePaletteForLevel(level);

        // Update breadcrumb display
        UpdateBreadcrumbDisplay();

        // Update status text
        UpdateStatusTextForLevel(level);

        // Update drill-up button visibility
        if (FindName("DrillUpButton") is Button drillUpButton)
        {
            drillUpButton.Visibility = EditingContext?.CanDrillUp == true
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        // The Forms / Units button (D573) shows at the suite level only
        if (FindName("PaletteKindToggle") is Button paletteKindToggle)
        {
            paletteKindToggle.Visibility = level == EditingLevel.ChantSuite
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        // Update level indicator
        if (FindName("LevelIndicator") is TextBlock levelIndicator)
        {
            levelIndicator.Text = $"Level {level.OntologyLevel()}";
        }
    }

    /// <summary>
    /// Shows/hides palette items based on the current editing level.
    /// </summary>
    private void UpdatePaletteForLevel(EditingLevel level)
    {
        // Palette is always visible, but content changes based on level
        PhraseTypePaletteContainer.Visibility = Visibility.Visible;

        switch (level)
        {
            case EditingLevel.CompositionRoot:
                // At CompositionRoot level, palette is empty as we are viewing the single root node
                UnifiedPhraseTypePalette.ItemsSource = null;
                break;

            case EditingLevel.ChantSuite:
                // Pre-compose: the assemblage palette (liturgical templates +
                // inventio) shows immediately so the user can scaffold the suite
                // by picking from it — no click required (ISS-005). The Forms / Units
                // button (D573) switches to the units palette: the individual
                // chant-unit kinds, added one at a time.
                if (_showSuiteComponentsPalette)
                    UnifiedPhraseTypePalette.ItemsSource = PaletteItemCollections.ChantLevelItems;
                else
                    UnifiedPhraseTypePalette.ItemsSource = PaletteItemCollections.SuiteAssemblageItems;
                RefreshPaletteKindToggle();
                break;

            case EditingLevel.ChantUnit:
                // At ChantUnit level, show ALL phrase types as a flat list.
                // Applicable types for the current genre are highlighted; others are dimmed.
                _paletteViewModel.CurrentGenre = _vm.CurrentGenre;
                UnifiedPhraseTypePalette.ItemsSource = _paletteViewModel.Items;
                break;

            case EditingLevel.Phrase:
                // At Phrase level, show component palette (Intonation, Recitative, etc.)
                UnifiedPhraseTypePalette.ItemsSource = PaletteItemCollections.ComponentLevelItems;
                break;

            default:
                _paletteViewModel.CurrentGenre = _vm.CurrentGenre;
                UnifiedPhraseTypePalette.ItemsSource = _paletteViewModel.Items;
                break;
        }
    }

    /// <summary>
    /// Called when mouse enters the phrase type palette area.
    /// Container-level hover is no longer used for blanket colorization.
    /// </summary>
    private void PhraseTypePalette_MouseEnter(object sender, MouseEventArgs e)
    {
        // No blanket behavior — per-button hover handles highlighting.
    }

    /// <summary>
    /// Called when mouse leaves the phrase type palette area.
    /// </summary>
    private void PhraseTypePalette_MouseLeave(object sender, MouseEventArgs e)
    {
        // No blanket behavior — per-button hover handles highlighting.
    }

    /// <summary>
    /// Updates the hover state on all phrase type palette items.
    /// When a genre is set, non-applicable items are dimmed while applicable items are highlighted.
    /// </summary>
    private void SetAllPaletteItemsHoverState(bool isHovered)
    {
        // No-op: blanket hover replaced by per-button hover.
    }

    /// <summary>
    /// Updates the applicability state on all palette items based on the current genre.
    /// Called when CurrentGenre changes.
    /// </summary>
    private void UpdateFrequentPhraseHighlighting()
    {
        _paletteViewModel.CurrentGenre = CurrentGenre;
    }

    /// <summary>
    /// Clears frequency highlighting from all palette items.
    /// </summary>
    private void ClearAllFrequentHighlighting()
    {
        _paletteViewModel.CurrentGenre = null;
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Unified Phrase Type Palette Mouse Handlers
    // ═══════════════════════════════════════════════════════════════════════════

    // Drag threshold state for unified phrase type palette items
    private Point _paletteItemDragStartPoint;
    private bool _paletteItemIsDragging;
    private FrameworkElement? _paletteItemCapturedElement;
    private const double PaletteItemDragThreshold = 3.0;

    private void PaletteItem_MouseEnter(object sender, MouseEventArgs e)
    {
        if (sender is Border border)
        {
            border.BorderBrush = new SolidColorBrush(Color.FromRgb(0x02, 0xD1, 0xD4)); // MediumTeal

            // Notify the ViewModel for per-button hover and category highlighting
            if (border.Tag is PhraseTypePaletteItemViewModel itemVm)
            {
                _paletteViewModel.NotifyButtonHovered(itemVm);
            }
        }
    }

    private void PaletteItem_MouseLeave(object sender, MouseEventArgs e)
    {
        if (sender is Border border)
        {
            border.BorderBrush = new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A)); // Normal gray

            // Clear per-button hover and category highlighting
            if (border.Tag is PhraseTypePaletteItemViewModel itemVm)
            {
                _paletteViewModel.ClearButtonHover(itemVm);
            }
        }
    }

    private void PaletteItem_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            _paletteItemDragStartPoint = e.GetPosition(element);
            _paletteItemIsDragging = false;
            _paletteItemCapturedElement = element;
            element.CaptureMouse();
            e.Handled = true;
        }
    }

    private void PaletteItem_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _paletteItemIsDragging)
            return;

        if (sender is not FrameworkElement element || element != _paletteItemCapturedElement)
            return;

        var currentPoint = e.GetPosition(element);
        var delta = currentPoint - _paletteItemDragStartPoint;

        // Start drag only after moving beyond threshold
        if (Math.Abs(delta.X) > PaletteItemDragThreshold || Math.Abs(delta.Y) > PaletteItemDragThreshold)
        {
            _paletteItemIsDragging = true;
            element.ReleaseMouseCapture();
            _paletteItemCapturedElement = null;

            // Handle drag based on item type
            var data = new DataObject();
            switch (element.Tag)
            {
                case PhraseTypePaletteItemViewModel phraseTypeVm:
                    data.SetData("PhraseTypeKind", phraseTypeVm.Kind);
                    DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
                    break;
                case ChantLevelPaletteItem chantItem:
                    data.SetData("ChantLevelKind", chantItem.ChantKind);
                    DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
                    break;
                case PhraseLevelPaletteItem phraseItem:
                    data.SetData("PhraseTypeKind", phraseItem.PhraseType);
                    DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
                    break;
            }

            _paletteItemIsDragging = false;
        }
    }

    private void PaletteItem_MouseUp(object sender, MouseButtonEventArgs e)
    {
        bool wasDragging = _paletteItemIsDragging;
        bool wasOurCapture = sender is FrameworkElement el && el == _paletteItemCapturedElement;

        if (wasOurCapture)
        {
            ((FrameworkElement)sender).ReleaseMouseCapture();
        }

        _paletteItemCapturedElement = null;
        _paletteItemIsDragging = false;

        // Only process as click if MouseDown actually occurred on this element.
        // Without this guard, palette rebuilds during drill-down cause spurious
        // MouseUp events on newly rendered items (no prior MouseDown).
        if (!wasDragging && wasOurCapture && sender is FrameworkElement { Tag: var tag })
        {
            switch (tag)
            {
                case PhraseTypePaletteItemViewModel phraseTypeVm:
                    _vm.AppendPhraseType(phraseTypeVm.Kind);
                    break;
                case AssemblagePaletteItem assemblageItem:
                    _vm.AppendAssemblage(assemblageItem.Assemblage);
                    break;
                case InventioPaletteItem:
                    _vm.AppendChantUnit(ChantLevelKind.UndefinedChant);
                    break;
                case ChantLevelPaletteItem chantItem:
                    _vm.AppendChantUnit(chantItem.ChantKind);
                    break;
                case PhraseLevelPaletteItem phraseItem:
                    _vm.AppendPhraseType(phraseItem.PhraseType);
                    break;
                case ComponentLevelPaletteItem componentItem:
                    _vm.AppendNode(componentItem.ComponentKind);
                    break;
                case MelodicSegmentPaletteItem segmentItem:
                    _vm.AppendMelodicSegment(segmentItem.SegmentKind);
                    break;
            }
        }
    }

    /// <summary>
    /// Inserts a phrase type node at the specified position.
    /// </summary>
    private void InsertPhraseTypeAtPosition(PhraseTypeKind phraseType, double dropX)
    {
        var metadata = PhraseTypeRegistry.GetMetadata(phraseType);
        var componentKind = PhraseTypeKindToComponentKind(phraseType);
        var node = new PhraseNode(phraseType, componentKind);

        if (Nodes.Count == 0)
        {
            Nodes.InsertFirst(node);
            StatusText.Text = $"Inserted {metadata.DisplayName}";
            return;
        }

        // Convert to content-relative position (subtract left margin)
        double contentX = Math.Max(0, dropX - TimelineLeftMargin);

        // Find which node the drop position falls within
        var (targetNode, offsetWithinNode) = FindNodeAtPixelPosition(contentX);

        // Dropping onto a hole fills the blank slot in place rather than appending beside it.
        if (targetNode is { IsHole: true })
        {
            FillHole(targetNode, node);
            StatusText.Text = $"Filled hole with {metadata.DisplayName}";
            return;
        }

        if (targetNode == null)
        {
            // Dropped beyond end - if there's a cauda, insert before it
            if (Nodes.Tail?.IsCauda == true)
            {
                Nodes.InsertBefore(Nodes.Tail, node);
            }
            else
            {
                Nodes.InsertLast(node);
            }
        }
        else if (targetNode.IsCauda)
        {
            // Dropped on cauda - always insert before it
            Nodes.InsertBefore(targetNode, node);
        }
        else
        {
            // Determine if we should insert before or after based on position within node
            double nodePixelWidth = GetNodePixelWidth(targetNode);
            if (offsetWithinNode < nodePixelWidth / 2)
            {
                Nodes.InsertBefore(targetNode, node);
            }
            else
            {
                // If the next node is a cauda, insert before it instead of after target
                if (targetNode.Next?.IsCauda == true)
                {
                    Nodes.InsertBefore(targetNode.Next, node);
                }
                else
                {
                    Nodes.InsertAfter(targetNode, node);
                }
            }
        }
        StatusText.Text = $"Inserted {metadata.DisplayName}";
    }

    /// <summary>
    /// Maps PhraseTypeKind to PhraseComponentKind for ChantTimelineNode creation.
    /// The 42 phrase types collapse to 13 rendering components based on functional similarity.
    /// </summary>
    private static PhraseComponentKind PhraseTypeKindToComponentKind(PhraseTypeKind phraseType)
    {
        return phraseType switch
        {
            // Initial phrases -> Intonation, DirectRecitation, or Exclamatory
            PhraseTypeKind.Intonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.DirectRecitation => PhraseComponentKind.DirectRecitation,
            PhraseTypeKind.Exclamatory => PhraseComponentKind.Exclamatory,
            PhraseTypeKind.MetricHead => PhraseComponentKind.Intonation,
            PhraseTypeKind.MelismaticIntonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.FinalisIntonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.DeepIntonation => PhraseComponentKind.Intonation,
            PhraseTypeKind.FormulaicInitium => PhraseComponentKind.Intonation,
            PhraseTypeKind.MetricOpening => PhraseComponentKind.Intonation,

            // Medial phrases -> StableRecitation, Progressive, Elaborative, or Parenthetical
            PhraseTypeKind.StableRecitation => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.Progressive => PhraseComponentKind.Progressive,
            PhraseTypeKind.Elaborative => PhraseComponentKind.Elaborative,
            PhraseTypeKind.Parenthetical => PhraseComponentKind.Parenthetical,
            PhraseTypeKind.AscendingMedial => PhraseComponentKind.Progressive,
            PhraseTypeKind.FormulaicMedial => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.HighProgressive => PhraseComponentKind.Progressive,
            PhraseTypeKind.FormulaicRecitation => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.MetricRecitation => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.IterativeExtension => PhraseComponentKind.Elaborative,
            PhraseTypeKind.OpenMelisma => PhraseComponentKind.Elaborative,

            // Terminal phrases -> Cadential, Transitional, MelismaticSummary, or Cauda
            PhraseTypeKind.Cadential => PhraseComponentKind.Cadential,
            PhraseTypeKind.Transitional => PhraseComponentKind.Transitional,
            PhraseTypeKind.MelismaticSummary => PhraseComponentKind.MelismaticSummary,
            PhraseTypeKind.Cauda => PhraseComponentKind.Cauda,
            PhraseTypeKind.DirectCadence => PhraseComponentKind.Cadential,
            PhraseTypeKind.FormulaClosure => PhraseComponentKind.Cadential,
            PhraseTypeKind.FormulaicCadence => PhraseComponentKind.Cadential,
            PhraseTypeKind.FormulaicTerminal => PhraseComponentKind.Cadential,
            PhraseTypeKind.ExtendedMelisma => PhraseComponentKind.Elaborative,
            PhraseTypeKind.DescentMelisma => PhraseComponentKind.Elaborative,
            PhraseTypeKind.HalfCadence => PhraseComponentKind.Transitional,
            PhraseTypeKind.StrophicRepeat => PhraseComponentKind.Cadential,

            // Connective phrases -> Bridge or Iterative
            PhraseTypeKind.Bridge => PhraseComponentKind.Bridge,
            PhraseTypeKind.Iterative => PhraseComponentKind.Iterative,
            PhraseTypeKind.ProgressiveBridge => PhraseComponentKind.Bridge,
            PhraseTypeKind.FreeMelisma => PhraseComponentKind.Elaborative,
            PhraseTypeKind.MelismaticBridge => PhraseComponentKind.Bridge,

            // Special
            PhraseTypeKind.Climactic => PhraseComponentKind.Elaborative,

            // Free composition
            PhraseTypeKind.Inventio => PhraseComponentKind.Intonation,
            PhraseTypeKind.MediatioInventa => PhraseComponentKind.StableRecitation,
            PhraseTypeKind.Terminatio => PhraseComponentKind.Cadential,
            PhraseTypeKind.Transitus => PhraseComponentKind.Bridge,

            _ => PhraseComponentKind.StableRecitation
        };
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Dynamic Palette Item Mouse Handlers (for higher levels)
    // ═══════════════════════════════════════════════════════════════════════════

    // Drag threshold state for dynamic palette items
    private Point _dynamicPaletteDragStartPoint;
    private bool _dynamicPaletteIsDragging;
    private FrameworkElement? _dynamicPaletteCapturedElement;
    private const double DynamicPaletteDragThreshold = 3.0;

    private void DynamicPaletteItem_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement element)
        {
            _dynamicPaletteDragStartPoint = e.GetPosition(element);
            _dynamicPaletteIsDragging = false;
            _dynamicPaletteCapturedElement = element;
            element.CaptureMouse();
            e.Handled = true;
        }
    }

    private void DynamicPaletteItem_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dynamicPaletteIsDragging)
            return;

        if (sender is not FrameworkElement element || element != _dynamicPaletteCapturedElement)
            return;

        var currentPoint = e.GetPosition(element);
        var delta = currentPoint - _dynamicPaletteDragStartPoint;

        // Start drag only after moving beyond threshold
        if (Math.Abs(delta.X) > DynamicPaletteDragThreshold || Math.Abs(delta.Y) > DynamicPaletteDragThreshold)
        {
            _dynamicPaletteIsDragging = true;
            element.ReleaseMouseCapture();
            _dynamicPaletteCapturedElement = null;

            if (element.DataContext is PaletteItem item)
            {
                var data = new DataObject();
                data.SetData("PaletteItem", item);
                DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
            }

            _dynamicPaletteIsDragging = false;
        }
    }

    private void DynamicPaletteItem_MouseUp(object sender, MouseButtonEventArgs e)
    {
        bool wasDragging = _dynamicPaletteIsDragging;
        bool wasOurCapture = sender is FrameworkElement el && el == _dynamicPaletteCapturedElement;

        if (wasOurCapture)
        {
            ((FrameworkElement)sender).ReleaseMouseCapture();
        }

        _dynamicPaletteCapturedElement = null;
        _dynamicPaletteIsDragging = false;

        // Only process as click if MouseDown actually occurred on this element.
        if (!wasDragging && wasOurCapture && sender is FrameworkElement { DataContext: PaletteItem item })
        {
            HandlePaletteItemClick(item);
        }
    }

    private void HandlePaletteItemClick(PaletteItem item)
    {
        switch (item)
        {
            case ChantLevelPaletteItem chantItem:
                _vm.AppendChantUnit(chantItem.ChantKind);
                break;

            case PhraseLevelPaletteItem phraseItem:
                _vm.AppendPhraseType(phraseItem.PhraseType);
                break;

            case ComponentLevelPaletteItem componentItem:
                _vm.AppendNode(componentItem.ComponentKind);
                break;

            case MelodicSegmentPaletteItem segmentItem:
                _vm.AppendMelodicSegment(segmentItem.SegmentKind);
                break;
        }
    }

    private void HandlePaletteItemDrop(PaletteItem item, double dropX)
    {
        switch (item)
        {
            case ChantLevelPaletteItem chantItem:
                // At ChantCycle level, drop inserts a chant unit at position
                InsertChantUnitAtPosition(chantItem.ChantKind, dropX);
                break;

            case PhraseLevelPaletteItem phraseItem:
                // At ChantUnit level, drop inserts a phrase at position
                InsertPhraseAtPosition(phraseItem, dropX);
                break;

            case ComponentLevelPaletteItem componentItem:
                // At Phrase level, drop inserts a component at position
                InsertNodeAtPosition(componentItem.ComponentKind, dropX);
                break;

            case MelodicSegmentPaletteItem segmentItem:
                // At Phrase level, drop inserts a melodic segment at position
                InsertMelodicSegmentAtPosition(segmentItem.SegmentKind, dropX);
                break;
        }
    }

    /// <summary>
    /// Fills a HOLE (a deleted/blank slot) in place with <paramref name="newNode"/> instead
    /// of inserting a sibling beside it. The new node takes the hole's list position and
    /// inherits the hole's <see cref="ChantTimelineNode.Duration"/>, so dropping a palette
    /// item onto a blank space consumes that space rather than appending next to it (and
    /// surrounding material does not slide). Not undoable (matching the plain inserts).
    /// </summary>
    private void FillHole(ChantTimelineNode hole, ChantTimelineNode newNode)
    {
        newNode.Duration = hole.Duration;
        Nodes.Replace(hole, newNode);

        // Replace only edits the live drill-level Nodes buffer. The auto-sync that
        // would persist it into the authoritative node tree (SyncNodesToTree) runs on
        // the same StructureChanged but is guarded (_isRestoringLevel) and writes only
        // the current level — so when the fill happens at a drilled-in level (the usual
        // case: a phrase/word hole revealed from the Navigator), the root tree the
        // Navigator rebuilds from can still hold the old hole and the fill "doesn't
        // update the tree". Mirror the proven delete-to-hole path: drill back to the
        // root so every level's buffer is saved into its parent's Children (each DrillUp
        // stashes), then force a rebuild from the now-authoritative tree.
        while (_vm.CurrentLevel != EditingLevel.CompositionRoot)
            _vm.DrillUp();
        RaiseStructureChanged();
    }

    /// <summary>
    /// Inserts a new chant unit at the specified position.
    /// </summary>
    private void InsertChantUnitAtPosition(ChantLevelKind chantKind, double dropX)
    {
        // Create a node representing this chant unit
        // Duration 1.0 produces a 42px square (1.0 * DefaultNodeWidth) matching palette buttons
        var node = new ChantUnitNode(chantKind);

        if (Nodes.Count == 0)
        {
            Nodes.InsertFirst(node);
            StatusText.Text = $"Inserted {chantKind.DisplayName()}";
            return;
        }

        // Convert to content-relative position (subtract left margin)
        double contentX = Math.Max(0, dropX - TimelineLeftMargin);

        // Find which node the drop position falls within
        var (targetNode, offsetWithinNode) = FindNodeAtPixelPosition(contentX);

        // Dropping onto a hole fills the blank slot in place rather than appending beside it.
        if (targetNode is { IsHole: true })
        {
            FillHole(targetNode, node);
            StatusText.Text = $"Filled hole with {chantKind.DisplayName()}";
            return;
        }

        if (targetNode == null)
        {
            // Dropped beyond end of all nodes
            Nodes.InsertLast(node);
        }
        else
        {
            // Determine if we should insert before or after based on position within node
            double nodePixelWidth = GetNodePixelWidth(targetNode);
            if (offsetWithinNode < nodePixelWidth / 2)
            {
                Nodes.InsertBefore(targetNode, node);
            }
            else
            {
                Nodes.InsertAfter(targetNode, node);
            }
        }
        StatusText.Text = $"Inserted {chantKind.DisplayName()}";
    }

    /// <summary>
    /// Inserts a new phrase at the specified position.
    /// </summary>
    private void InsertPhraseAtPosition(PhraseLevelPaletteItem phraseItem, double dropX)
    {
        var component = phraseItem.PhraseType;
        InsertPhraseTypeAtPosition(component, dropX);
        StatusText.Text = $"Inserted {phraseItem.Name} phrase";
    }

    /// <summary>
    /// Updates the breadcrumb display from the current context.
    /// </summary>
    private void UpdateBreadcrumbDisplay()
    {
        if (BreadcrumbPanel == null) return;

        BreadcrumbPanel.Children.Clear();

        if (EditingContext == null)
        {
            // Default breadcrumb when no context
            AddBreadcrumbText("Phrase Components", isLast: true);
            return;
        }

        var breadcrumbs = EditingContext.Breadcrumbs;
        for (int i = 0; i < breadcrumbs.Count; i++)
        {
            var crumb = breadcrumbs[i];
            bool isLast = i == breadcrumbs.Count - 1;

            if (isLast)
            {
                AddBreadcrumbText(crumb.DisplayName, isLast: true);
            }
            else
            {
                AddBreadcrumbLink(crumb);
                AddBreadcrumbSeparator();
            }
        }
    }

    private void AddBreadcrumbText(string text, bool isLast)
    {
        var textBlock = new TextBlock
        {
            Text = text,
            Foreground = isLast ? new SolidColorBrush(Color.FromRgb(0x02, 0xD1, 0xD4)) : new SolidColorBrush(Colors.White),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        BreadcrumbPanel?.Children.Add(textBlock);
    }

    private void AddBreadcrumbLink(BreadcrumbItem crumb)
    {
        var link = new TextBlock
        {
            Text = crumb.DisplayName,
            Foreground = new SolidColorBrush(Color.FromRgb(0x99, 0x99, 0x99)),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            Cursor = Cursors.Hand,
            Tag = crumb.Level
        };
        link.MouseLeftButtonDown += BreadcrumbLink_Click;
        link.MouseEnter += (s, e) => ((TextBlock)s).TextDecorations = TextDecorations.Underline;
        link.MouseLeave += (s, e) => ((TextBlock)s).TextDecorations = null;
        BreadcrumbPanel?.Children.Add(link);
    }

    private void AddBreadcrumbSeparator()
    {
        var separator = new TextBlock
        {
            Text = " > ",
            Foreground = new SolidColorBrush(Color.FromRgb(0x66, 0x66, 0x66)),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        BreadcrumbPanel?.Children.Add(separator);
    }

    private void BreadcrumbLink_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is TextBlock { Tag: EditingLevel level } && EditingContext != null)
        {
            EditingContext.NavigateTo(level);
        }
    }

    /// <summary>
    /// Sets the readout line for the current editing level. The line is a READOUT,
    /// not an instruction (no unasked explanatory text on a surface, 2026-07-28):
    /// blank at every level except Phrase, where it names the genre's default phrase
    /// sequence; the insert/move/delete handlers then write what was done.
    /// </summary>
    private void UpdateStatusTextForLevel(EditingLevel level)
    {
        StatusText.Text = level switch
        {
            EditingLevel.ChantSuite => string.Empty,
            EditingLevel.ChantUnit => string.Empty,
            EditingLevel.Phrase => GetGenreSpecificPhraseStatusText(),
            EditingLevel.Component => string.Empty,
            _ => string.Empty
        };
    }

    /// <summary>
    /// Gets a status text showing the default phrase sequence for the current genre.
    /// </summary>
    private string GetGenreSpecificPhraseStatusText()
    {
        if (!CurrentGenre.HasValue)
            return string.Empty;

        var sequence = GenrePhraseConfigurationProvider.Instance.GetDefaultSequence(CurrentGenre.Value);
        if (sequence.Count == 0)
            return string.Empty;

        var phraseNames = sequence.Select(pt => PhraseTypeRegistry.GetMetadata(pt).DisplayName);
        return $"Default: {string.Join(" → ", phraseNames)}";
    }

    /// <summary>
    /// Gets the current palette items based on editing level.
    /// </summary>
    public IReadOnlyList<PaletteItem> CurrentPaletteItems
    {
        get
        {
            var level = EditingContext?.CurrentLevel ?? EditingLevel.Phrase;
            return PaletteProviderService.Instance.GetPaletteItems(level);
        }
    }

    // Note: BreadcrumbPanel is defined in XAML via x:Name, accessed directly as a field

    // ═══════════════════════════════════════════════════════════════════════════
    // Unified Phrase Type Palette
    // ═══════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// View model for the unified phrase type palette.
    /// </summary>
    private readonly PhraseTypePaletteViewModel _paletteViewModel = new();
    private readonly StructuralTimelineViewModel _vm = new();

    /// <summary>
    /// Provides read-only access to the timeline ViewModel for external consumers
    /// (e.g., building a navigable tree root for the 3D Navigator).
    /// </summary>
    public StructuralTimelineViewModel TimelineViewModel => _vm;

    // ═══════════════════════════════════════════════════════════════════════════

    // Visual state (stays in code-behind)
    private readonly Dictionary<Guid, TimelineNodeControl> _nodeControls = [];
    private TimelineNodeControl? _selectedNodeControl;
    private readonly HashSet<TimelineNodeControl> _selectedNodeControls = []; // Multi-selection support
    private ChantTimelineNode? _draggingNode;
    private TimelineLayoutMode _layoutMode = TimelineLayoutMode.StretchToFit;

    private double _originalTop;
    private const double SnapThresholdPixels = 6.0;

    // Legacy model - retained for backward compatibility
    private readonly Dictionary<Guid, TimelineStructuralElementControl> _elementControls = [];
    private TimelineStructuralElementControl? _selectedControl;
    private readonly HashSet<TimelineStructuralElementControl> _selectedControls = []; // Multi-selection support
    private TimelineElement? _draggingElement;
    private double _timelineExtentPixels = 0;
    private const double GapDetectionThreshold = 4.0; // Legacy - for element insertion snap behavior

    private Rectangle? _dropIndicator;

    static StructuralTimelineControl()
    {
        RulerTextBrush.Freeze();
        RulerTickBrush.Freeze();
        DropIndicatorBrush.Freeze();
        CenterLineBrush.Freeze();
    }


    public StructuralTimelineControl()
    {
        InitializeComponent();

        // Subscribe to ViewModel events
        _vm.Nodes.StructureChanged += OnNodesStructureChanged;
        _vm.PropertyChanged += OnViewModelPropertyChanged;
        _vm.LevelChanged += (_, _) => UpdateForCurrentLevel();
        _vm.GenreChanged += (_, _) =>
        {
            // Sync the View's CurrentGenre DP from the ViewModel's authoritative value.
            // This ensures OnCurrentGenreChanged fires and palette highlighting updates.
            CurrentGenre = _vm.CurrentGenre;
        };
        _vm.Navigated += OnViewModelNavigated;

        // Legacy: also initialize Elements for backward compatibility during transition
        Elements = [];
        Elements.CollectionChanged += OnElementsCollectionChanged;

        // Initialize the unified phrase type palette to Chant Suite level (default).
        // Overridden by UpdatePaletteForLevel; the suite palette only shows on demand.
        UnifiedPhraseTypePalette.ItemsSource = PaletteItemCollections.SuiteAssemblageItems;

        // Wire up mouse events
        TimelineCanvas.MouseMove += TimelineCanvas_MouseMove;
        TimelineCanvas.MouseLeave += TimelineCanvas_MouseLeave;
        TimelineCanvas.MouseWheel += TimelineCanvas_MouseWheel;

        // Wire up keyboard events for undo/redo
        Focusable = true;
        KeyDown += OnKeyDown;
    }

    /// <summary>
    /// Syncs the StatusText TextBlock when the ViewModel's StatusText changes.
    /// </summary>
    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(StructuralTimelineViewModel.StatusText))
        {
            StatusText.Text = _vm.StatusText;
        }
    }

    /// <summary>
    /// Handles navigation events from the ViewModel (drill-down/up).
    /// Updates visual state that the ViewModel cannot access.
    /// </summary>
    private void OnViewModelNavigated(object? sender, NavigationEventArgs e)
    {
        UpdateForCurrentLevel();
    }

    private void TimelineCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        // Resize selected controls proportionally with scroll wheel
        bool hasNodeSelection = _selectedNodeControls.Count > 0;
        bool hasElementSelection = _selectedControls.Count > 0;

        if (!hasNodeSelection && !hasElementSelection)
            return;

        // Calculate scale factor based on wheel delta
        // Delta is typically 120 per "notch", positive = scroll up, negative = scroll down
        const double ScalePerNotch = 0.1; // 10% per notch
        double scaleFactor = 1.0 + (e.Delta / 120.0) * ScalePerNotch;

        // Clamp scale factor to reasonable bounds
        scaleFactor = Math.Clamp(scaleFactor, 0.5, 2.0);

        if (hasNodeSelection)
        {
            ResizeSelectedNodesProportionally(scaleFactor);
        }
        else if (hasElementSelection)
        {
            ResizeSelectedElementsProportionally(scaleFactor);
        }

        e.Handled = true;
    }

    private void ResizeSelectedNodesProportionally(double scaleFactor)
    {
        if (Nodes == null)
            return;

        const double MinDuration = 0.2;
        const double MaxDuration = 10.0;

        foreach (var control in _selectedNodeControls)
        {
            if (control.Node == null)
                continue;

            double newDuration = control.Node.Duration * scaleFactor;
            newDuration = Math.Clamp(newDuration, MinDuration, MaxDuration);
            control.Node.Duration = newDuration;

            SyncReprisePartnerDuration(control.Node);
        }

        // Repaint so the partner's visual width reflects its new duration.
        UpdateNodeLayoutInPlace();

        StatusText.Text = $"Resized {_selectedNodeControls.Count} node(s) by {scaleFactor:P0}";
    }

    private void ResizeSelectedElementsProportionally(double scaleFactor)
    {
        if (Elements == null)
            return;

        const double MinDurationPercent = 2.0;
        const double MaxDurationPercent = 50.0;

        foreach (var control in _selectedControls)
        {
            if (control.Element == null)
                continue;

            double newDuration = control.Element.DurationPercent * scaleFactor;
            newDuration = Math.Clamp(newDuration, MinDurationPercent, MaxDurationPercent);
            control.Element.DurationPercent = newDuration;
        }

        RebuildTimeline();
        StatusText.Text = $"Resized {_selectedControls.Count} element(s) by {scaleFactor:P0}";
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.Z)
            {
                Undo();
                e.Handled = true;
            }
            else if (e.Key == Key.Y)
            {
                Redo();
                e.Handled = true;
            }
        }
    }

    #region New Linked List Model

    /// <summary>
    /// The doubly linked list of timeline nodes. Delegates to the ViewModel.
    /// </summary>
    public TimelineList Nodes => _vm.Nodes;

    /// <summary>
    /// Inserts a melodic segment node at the position determined by drop location.
    /// </summary>
    private void InsertMelodicSegmentAtPosition(MelodicSegmentKind segment, double pixelX)
    {
        var node = new WordNode(segment);

        if (Nodes.Count == 0)
        {
            Nodes.InsertFirst(node);
            StatusText.Text = $"Inserted {segment.GetDisplayName()}";
            return;
        }

        // Convert to content-relative position (subtract left margin)
        double contentX = Math.Max(0, pixelX - TimelineLeftMargin);

        // Find which node the drop position falls within
        var (targetNode, offsetWithinNode) = FindNodeAtPixelPosition(contentX);

        // Dropping onto a hole fills the blank slot in place rather than appending beside it.
        if (targetNode is { IsHole: true })
        {
            FillHole(targetNode, node);
            StatusText.Text = $"Filled hole with {segment.GetDisplayName()}";
            return;
        }

        if (targetNode == null)
        {
            if (Nodes.Tail?.IsCauda == true)
            {
                Nodes.InsertBefore(Nodes.Tail, node);
            }
            else
            {
                Nodes.InsertLast(node);
            }
        }
        else if (targetNode.IsCauda)
        {
            Nodes.InsertBefore(targetNode, node);
        }
        else
        {
            double nodePixelWidth = GetNodePixelWidth(targetNode);
            if (offsetWithinNode < nodePixelWidth / 2)
            {
                Nodes.InsertBefore(targetNode, node);
            }
            else
            {
                if (targetNode.Next?.IsCauda == true)
                {
                    Nodes.InsertBefore(targetNode.Next, node);
                }
                else
                {
                    Nodes.InsertAfter(targetNode, node);
                }
            }
        }

        StatusText.Text = $"Inserted {segment.GetDisplayName()}";
    }

    /// <summary>
    /// Inserts a node at the position determined by drop location.
    /// If a Cauda exists, nodes cannot be inserted after it.
    /// </summary>
    private void InsertNodeAtPosition(PhraseComponentKind phraseComponent, double pixelX)
    {
        var node = new PhraseNode(phraseComponent);

        if (Nodes.Count == 0)
        {
            Nodes.InsertFirst(node);
            StatusText.Text = $"Inserted {phraseComponent}";
            return;
        }

        // Convert to content-relative position (subtract left margin)
        double contentX = Math.Max(0, pixelX - TimelineLeftMargin);

        // Find which node the drop position falls within
        var (targetNode, offsetWithinNode) = FindNodeAtPixelPosition(contentX);

        // Dropping onto a hole fills the blank slot in place rather than appending beside it.
        if (targetNode is { IsHole: true })
        {
            FillHole(targetNode, node);
            StatusText.Text = $"Filled hole with {phraseComponent}";
            return;
        }

        if (targetNode == null)
        {
            // Dropped beyond end - if there's a cauda, insert before it
            if (Nodes.Tail?.IsCauda == true)
            {
                Nodes.InsertBefore(Nodes.Tail, node);
            }
            else
            {
                Nodes.InsertLast(node);
            }
        }
        else if (targetNode.IsCauda)
        {
            // Dropped on cauda - always insert before it
            Nodes.InsertBefore(targetNode, node);
        }
        else
        {
            // Determine if we should insert before or after based on position within node
            double nodePixelWidth = GetNodePixelWidth(targetNode);
            if (offsetWithinNode < nodePixelWidth / 2)
            {
                Nodes.InsertBefore(targetNode, node);
            }
            else
            {
                // If the next node is a cauda, insert before it instead of after target
                if (targetNode.Next?.IsCauda == true)
                {
                    Nodes.InsertBefore(targetNode.Next, node);
                }
                else
                {
                    Nodes.InsertAfter(targetNode, node);
                }
            }
        }

        // Record for undo
        RecordUndoableAction(new TimelineUndoAction
        {
            ActionType = TimelineActionType.AddNode,
            Node = node,
            PhraseComponent = phraseComponent,
            NewPredecessor = node.Previous,
            Description = $"Add {phraseComponent}"
        });

        StatusText.Text = $"Inserted {phraseComponent}";
    }

    // Flag to suppress re-rendering during resize operations
    private bool _suppressRenderDuringResize = false;
    private ChantTimelineNode? _activeResizeNode;
    private bool _activeResizeIsLeftEdge;
    private double _activeResizeOriginalDuration;
    private readonly List<(ChantTimelineNode Node, double OriginalDuration)> _activeResizeLeftNodes = [];
    private double _activeResizeLeftTotalOriginal;
    private readonly List<(ChantTimelineNode Node, double OriginalDuration)> _activeResizeRightNodes = [];
    private double _activeResizeRightTotalOriginal;
    private ChantTimelineNode? _activeResizeReprisePartner;
    private double _activeResizeReprisePartnerOriginalDuration;

    private void OnNodesStructureChanged(object? sender, EventArgs e)
    {
        System.Diagnostics.Debug.WriteLine($"[OnNodesStructureChanged] NodeCount={_vm.Nodes.Count}, SuppressResize={_suppressRenderDuringResize}, HasSubscribers={StructureChanged != null}");
        // Don't re-render during resize - it causes the control to jump
        if (_suppressRenderDuringResize)
            return;

        RenderTimeline();
        StructureChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Undo/Redo

    /// <summary>
    /// Records an undoable operation for legacy elements.
    /// </summary>
    private void RecordUndoableOperation(UndoableOperationType type, TimelineElement element)
    {
        UndoableOperationPerformed?.Invoke(this, new UndoableOperationEventArgs(type, element));
    }

    /// <summary>
    /// Records an action for undo support. Delegates to ViewModel.
    /// </summary>
    private void RecordUndoableAction(TimelineUndoAction action)
        => _vm.RecordUndoableAction(action);

    /// <summary>
    /// Returns true if there are actions that can be undone.
    /// </summary>
    public bool CanUndo => _vm.CanUndo;

    /// <summary>
    /// Returns true if there are actions that can be redone.
    /// </summary>
    public bool CanRedo => _vm.CanRedo;

    /// <summary>
    /// Undoes the last action. Delegates to ViewModel.
    /// </summary>
    public void Undo() => _vm.Undo();

    /// <summary>
    /// Redoes the last undone action. Delegates to ViewModel.
    /// </summary>
    public void Redo() => _vm.Redo();

    #endregion

    #region Dependency Properties

    public static readonly DependencyProperty ElementsProperty =
        DependencyProperty.Register(nameof(Elements), typeof(ObservableCollection<TimelineElement>), typeof(StructuralTimelineControl),
            new PropertyMetadata(null, OnElementsPropertyChanged));

    public ObservableCollection<TimelineElement> Elements
    {
        get => (ObservableCollection<TimelineElement>)GetValue(ElementsProperty);
        set => SetValue(ElementsProperty, value);
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the timeline structure changes (elements added, removed, resized, or reordered).
    /// </summary>
    public event EventHandler? StructureChanged;

    /// <summary>
    /// Raised when the user clicks "Begin Creation" on a ChantSuiteNode.
    /// Subscribers should open the navigator so the root appears.
    /// </summary>
    public event EventHandler? CreationBegun;

    /// <summary>
    /// Allows the parent control to raise the CreationBegun event.
    /// Also latches the timeline lane enabled, so that subsequent
    /// <see cref="SetCreationReady"/>(false) calls (which fire as soon as
    /// <c>_creationHasBegun</c> flips true on the form) do not disable the
    /// lane and thereby block clicks/double-clicks on the freshly populated
    /// chant units. Without this latch, after auto-create the timeline shows
    /// the units but no node interaction (selection, drill-down, breadcrumb
    /// updates from drill-down) is possible — the breadcrumb bar still works
    /// only because it lives outside the disabled lane border.
    /// </summary>
    public void RaiseCreationBegun()
    {
        _creationStarted = true;
        if (FindName("TimelineLaneBorder") is System.Windows.Controls.Border lane)
            lane.IsEnabled = true;
        CreationBegun?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Allows the parent control to raise the StructureChanged event.
    /// </summary>
    public void RaiseStructureChanged() => StructureChanged?.Invoke(this, EventArgs.Empty);

    /// <summary>
    /// Raised when the user clicks the suite root node in the timeline while
    /// it is in the "ready to begin" state. The form control responds by
    /// running the same flow the old Begin Creation button used to run.
    /// </summary>
    public event EventHandler? BeginCreationRequested;

    private bool _creationReady;

    // Latched true the first time RaiseCreationBegun is called. Once creation
    // has begun, the lane must stay interactive regardless of the readiness
    // gate, which is only meaningful for the pre-creation suite-root click.
    // ResetStudio() (via ResetCreationStarted) clears this back to false.
    private bool _creationStarted;

    /// <summary>
    /// Tells the timeline whether the prerequisites for beginning creation
    /// (Mode + Rhythm) have been satisfied. The suite root node uses this
    /// to flip its tooltip and click affordance.
    /// </summary>
    public void SetCreationReady(bool ready)
    {
        if (_creationReady == ready) return;
        _creationReady = ready;
        // Pre-creation: gate lane interactivity behind readiness so the user
        // can't drop items before configuring Mode/Rhythm. Post-creation: the
        // lane must remain enabled so node clicks, double-click drill-down
        // and breadcrumb-driven re-renders all work on the populated tree.
        if (!_creationStarted
            && FindName("TimelineLaneBorder") is System.Windows.Controls.Border lane)
        {
            lane.IsEnabled = ready;
        }
        ApplyCreationReadyToSuiteNode();
    }

    /// <summary>
    /// Resets the "creation has begun" latch so that the readiness gate can
    /// once again disable the timeline lane (used by ResetStudio).
    /// </summary>
    public void ResetCreationStarted()
    {
        _creationStarted = false;
    }

    private void ApplyCreationReadyToSuiteNode()
    {
        var suiteRoot = _vm?.ChantSuiteRoot;
        if (suiteRoot == null) return;
        if (!_nodeControls.TryGetValue(suiteRoot.Id, out var control) || control == null) return;
        control.ToolTip = "Click to begin creation";
        control.Cursor = _creationReady ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.No;
    }

    /// <summary>
    /// Raised when the dialog updates the CompositionNameId (title).
    /// The parent should sync this back to the ResourceTitle field.
    /// </summary>
    public event EventHandler? CompositionNameIdUpdated;

    /// <summary>
    /// Raised when an undoable operation is performed.
    /// </summary>
    public event EventHandler<UndoableOperationEventArgs>? UndoableOperationPerformed;

    #endregion

    #region Property Changed Handlers

    private static void OnElementsPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelineControl control)
        {
            if (e.OldValue is INotifyCollectionChanged oldCollection)
            {
                oldCollection.CollectionChanged -= control.OnElementsCollectionChanged;
            }
            if (e.NewValue is INotifyCollectionChanged newCollection)
            {
                newCollection.CollectionChanged += control.OnElementsCollectionChanged;
            }
            control.AttachElementHandlers(e.NewValue as IEnumerable<TimelineElement>);
            control.RebuildTimeline();
        }
    }

    private void OnElementsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is IEnumerable<TimelineElement> removed)
        {
            foreach (var element in removed)
            {
                element.PropertyChanged -= OnElementPropertyChanged;
            }
        }

        if (e.NewItems is IEnumerable<TimelineElement> added)
        {
            foreach (var element in added)
            {
                element.PropertyChanged -= OnElementPropertyChanged;
                element.PropertyChanged += OnElementPropertyChanged;
            }
        }

        RebuildTimeline();
    }

    private void AttachElementHandlers(IEnumerable<TimelineElement>? elements)
    {
        if (elements == null) return;

        foreach (var element in elements)
        {
            element.PropertyChanged -= OnElementPropertyChanged;
            element.PropertyChanged += OnElementPropertyChanged;
        }
    }

    private void OnElementPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TimelineElement.StartPercent) or nameof(TimelineElement.DurationPercent) or nameof(TimelineElement.EndPercent))
        {
            RebuildTimeline();
        }
    }

    #endregion

    #region Timeline Rendering

    private const double ElementHeight = 63.0;
    private const double LabelHeight = 14.0; // Space for percentage labels at top of each row
    private const double RowHeight = 93.0; // Element height + label height + 16px spacing
    private const double RowCenterOffset = 53.0; // Center line offset within each row (accounts for label space)

    private void TimelineCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Use new linked list model if it has nodes, otherwise fall back to legacy
        if (Nodes != null && Nodes.Count > 0)
        {
            RenderTimeline();
        }
        else
        {
            RebuildTimeline();
        }
    }

    private void RebuildTimeline()
    {
        TimelineCanvas.Children.Clear();
        _elementControls.Clear();

        if (Elements == null || TimelineCanvas.ActualWidth <= 0)
            return;

        const double ElementWidth = 63.0;
        double canvasWidth = TimelineCanvas.ActualWidth;

        // Sort elements by their pixel position
        var sortedElements = Elements.OrderBy(e => e.StartPercent).ToList();

        // Calculate layout - elements positioned at their pixel positions, wrapping to rows
        var (elementRows, elementXPositions, elementsPerRow, maxRightEdge) = CalculateElementLayout(sortedElements);

        // Update timeline extent - only grow, never shrink (prevents snap-back on delete)
        // Extent only shrinks via explicit compaction
        if (maxRightEdge > _timelineExtentPixels)
        {
            _timelineExtentPixels = maxRightEdge;
        }

        // Use the tracked extent for the 100% mark
        double effectiveExtent = _timelineExtentPixels > 0 ? _timelineExtentPixels : maxRightEdge;

        // Determine how many rows we need based on the furthest element position
        int maxRow = elementRows.Count > 0 ? elementRows.Values.Max() : 0;
        int rowCount = maxRow + 1;

        // Update canvas height to fit all rows BEFORE adding children
        double requiredHeight = rowCount * RowHeight;
        TimelineCanvas.Height = Math.Max(RowHeight, requiredHeight);

        // Draw center lines for each row
        DrawCenterLines(rowCount);

        // Draw percentage scale markers (100% = timeline extent, not just rightmost element)
        DrawPercentageScale(rowCount, elementsPerRow, effectiveExtent, canvasWidth, sortedElements, elementRows);

        foreach (var element in sortedElements)
        {
            var control = CreateElementControl(element);
            int row = elementRows.TryGetValue(element.Id, out var r) ? r : 0;
            double xPos = elementXPositions.TryGetValue(element.Id, out var x) ? x : 0;
            PositionElementControl(control, row, xPos);
            TimelineCanvas.Children.Add(control);
            _elementControls[element.Id] = control;
        }

        UpdateElementCount();

        StructureChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Draws horizontal center lines for each row of the timeline.
    /// </summary>
    private void DrawCenterLines(int rowCount)
    {
        for (int row = 0; row < rowCount; row++)
        {
            // Center line is in the middle of the element area (below the label area)
            double rowTop = row * RowHeight;
            double elementAreaTop = rowTop + LabelHeight;
            double elementAreaHeight = RowHeight - LabelHeight;
            double y = elementAreaTop + elementAreaHeight / 2.0;

            var line = new System.Windows.Shapes.Line
            {
                X1 = 0,
                Y1 = y,
                X2 = TimelineCanvas.ActualWidth,
                Y2 = y,
                Stroke = new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A)),
                StrokeThickness = 1
            };
            TimelineCanvas.Children.Add(line);
        }
    }

    /// <summary>
    /// Calculates which row each element should be placed on and its X position.
    /// StartPercent stores the absolute pixel X position.
    /// Elements wrap to the next row when their RIGHT EDGE exceeds the current row's boundary.
    /// Gaps are preserved - no automatic compaction.
    /// </summary>
    private (Dictionary<Guid, int> rows, Dictionary<Guid, double> xPositions, int elementsPerRow, double maxRightEdge) CalculateElementLayout(List<TimelineElement> sortedElements)
    {
        var elementRows = new Dictionary<Guid, int>();
        var elementXPositions = new Dictionary<Guid, double>();

        const double DefaultElementWidth = 63.0;
        const double MinElementWidth = 63.0 * 0.20;
        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) canvasWidth = 400; // Fallback

        // Calculate how many default-sized elements can fit per row
        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultElementWidth));

        // Calculate effective row width for wrapping
        double rowWidth = elementsPerRow * DefaultElementWidth;

        // Find the maximum right edge using actual element widths
        double maxRightEdge = 0;
        if (sortedElements.Count > 0)
        {
            foreach (var elem in sortedElements)
            {
                double elemWidth = elem.DurationPercent >= MinElementWidth ? elem.DurationPercent : DefaultElementWidth;
                double rightEdge = elem.StartPercent + elemWidth;
                if (rightEdge > maxRightEdge)
                    maxRightEdge = rightEdge;
            }
        }

        // Track the next available position for elements that need to wrap
        // This prevents stacking when multiple elements overflow to the same row
        var rowNextPosition = new Dictionary<int, double>();

        foreach (var element in sortedElements)
        {
            // Use StartPercent as the absolute pixel X position
            double absoluteX = element.StartPercent;
            double elemWidth = GetElementWidth(element);
            double absoluteRightEdge = absoluteX + elemWidth;

            // Calculate which row the element's LEFT edge is on
            int row = (int)(absoluteX / rowWidth);
            double xWithinRow = absoluteX - (row * rowWidth);

            // Check if the element's right edge exceeds this row's boundary
            double rowEndBoundary = (row + 1) * rowWidth;
            if (absoluteRightEdge > rowEndBoundary)
            {
                // Element extends beyond current row - it needs to move to the next row
                row = row + 1;

                // Get the next available position on this row (to prevent stacking)
                double nextAvailableX = rowNextPosition.GetValueOrDefault(row, 0);
                xWithinRow = nextAvailableX;

                // Calculate the new absolute position
                double newAbsolutePosition = (row * rowWidth) + xWithinRow;
                if (Math.Abs(element.StartPercent - newAbsolutePosition) > 0.01)
                {
                    element.StartPercent = newAbsolutePosition;
                }

                // Update the next available position for this row
                rowNextPosition[row] = xWithinRow + elemWidth;
            }
            else
            {
                // Element fits on current row - update next available position
                double elemEndWithinRow = xWithinRow + elemWidth;
                double currentNext = rowNextPosition.GetValueOrDefault(row, 0);
                if (elemEndWithinRow > currentNext)
                {
                    rowNextPosition[row] = elemEndWithinRow;
                }
            }

            elementRows[element.Id] = row;
            elementXPositions[element.Id] = xWithinRow;
        }

        // Recalculate max right edge after any position adjustments
        maxRightEdge = 0;
        foreach (var elem in sortedElements)
        {
            double elemWidth = GetElementWidth(elem);
            double rightEdge = elem.StartPercent + elemWidth;
            if (rightEdge > maxRightEdge)
                maxRightEdge = rightEdge;
        }

        return (elementRows, elementXPositions, elementsPerRow, maxRightEdge);
    }

    /// <summary>
    /// Gets the actual width of an element (from DurationPercent, or default if not set).
    /// </summary>
    private static double GetElementWidth(TimelineElement element)
    {
        const double DefaultWidth = 63.0;
        const double MinWidth = 63.0 * 0.20;
        double width = element.DurationPercent;
        return width >= MinWidth ? width : DefaultWidth;
    }

    private TimelineStructuralElementControl CreateElementControl(TimelineElement element)
    {
        // Calculate row width for resize limit (one segment max)
        const double DefaultElementWidth = 63.0;
        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) canvasWidth = 400;
        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultElementWidth));
        double rowWidth = elementsPerRow * DefaultElementWidth;

        var control = new TimelineStructuralElementControl
        {
            Element = element,
            MaxResizeWidth = rowWidth * 2 // Allow resizing up to 2 rows worth (will extend timeline)
        };

        // Wire up events
        control.Clicked += OnElementClicked;
        control.ContextMenuRequested += OnElementContextMenuRequested;
        control.DragStarted += OnElementDragStarted;
        control.Dragging += OnElementDragging;
        control.DragEnded += OnElementDragEnded;
        control.MoraVociDropped += OnMoraVociDropped;

        // Wire up resize events
        control.ResizeStarted += OnElementResizeStarted;
        control.Resizing += OnElementResizing;
        control.ResizeEnded += OnElementResizeEnded;

        return control;
    }

    private void PositionElementControl(TimelineStructuralElementControl control, int row, double xPosition)
    {
        // Calculate vertical position based on row
        // Each row is RowHeight pixels tall
        // Leave LabelHeight space at top of each row for percentage labels
        double rowTop = row * RowHeight;
        double elementAreaTop = rowTop + LabelHeight;
        double elementAreaHeight = RowHeight - LabelHeight;
        double top = elementAreaTop + (elementAreaHeight - ElementHeight) / 2.0;

        Canvas.SetLeft(control, xPosition);
        Canvas.SetTop(control, top);

        // Apply width from element's DurationPercent (now stores pixel width)
        // Use default width if DurationPercent is not set or too small
        const double DefaultWidth = 63.0;
        const double MinWidth = 63.0 * 0.20; // 20% minimum
        double width = control.Element?.DurationPercent ?? DefaultWidth;
        if (width < MinWidth)
        {
            width = DefaultWidth;
        }
        control.Width = width;
    }

    /// <summary>
    /// Draws percentage scale markers at the top of each row.
    /// Each row shows its portion of the overall timeline (0-100%).
    /// Also shows a percentage marker at the rightmost element's right edge on each row.
    /// </summary>
    private void DrawPercentageScale(int rowCount, int elementsPerRow, double maxRightEdge, double canvasWidth,
        List<TimelineElement> sortedElements, Dictionary<Guid, int> elementRows)
    {
        if (rowCount == 0) return;
        if (canvasWidth <= 0) return;

        if (sortedElements.Count == 0)
        {
            var startLabel = new TextBlock
            {
                Text = "0%",
                Foreground = RulerTextBrush,
                FontSize = 8
            };
            Canvas.SetLeft(startLabel, 2);
            Canvas.SetTop(startLabel, 2);
            TimelineCanvas.Children.Add(startLabel);
            return;
        }

        const double ElementWidth = 63.0;
        double rowWidth = elementsPerRow * ElementWidth;

        // Total timeline extent (for calculating percentages)
        double totalExtent = maxRightEdge > 0 ? maxRightEdge : canvasWidth;

        for (int row = 0; row < rowCount; row++)
        {
            // Calculate Y position for this row's labels (at the top of the row)
            double rowTop = row * RowHeight;
            double labelY = rowTop + 2;

            // Calculate percentage range for this row
            double rowStartPixel = row * rowWidth;
            double rowEndPixel = Math.Min((row + 1) * rowWidth, totalExtent);

            double startPercent = (rowStartPixel / totalExtent) * 100.0;
            double endPercent = (rowEndPixel / totalExtent) * 100.0;

            // Draw start percentage label
            var startLabel = new TextBlock
            {
                Text = $"{startPercent:F0}%",
                Foreground = RulerTextBrush,
                FontSize = 8
            };
            Canvas.SetLeft(startLabel, 2);
            Canvas.SetTop(startLabel, labelY);
            TimelineCanvas.Children.Add(startLabel);

            // Find the rightmost element's right edge on this row
            double? rightmostElementRightEdge = null;
            foreach (var element in sortedElements)
            {
                if (elementRows.TryGetValue(element.Id, out var elemRow) && elemRow == row)
                {
                    double elemRightEdge = element.StartPercent + GetElementWidth(element);
                    if (!rightmostElementRightEdge.HasValue || elemRightEdge > rightmostElementRightEdge.Value)
                    {
                        rightmostElementRightEdge = elemRightEdge;
                    }
                }
            }

            // Draw percentage marker at the rightmost element's right edge on this row
            if (rightmostElementRightEdge.HasValue)
            {
                double elemRightPercent = (rightmostElementRightEdge.Value / totalExtent) * 100.0;
                double elemRightXOnRow = rightmostElementRightEdge.Value - rowStartPixel;

                var elemRightLabel = new TextBlock
                {
                    Text = $"{elemRightPercent:F0}%",
                    Foreground = DropIndicatorBrush, // Use highlight color to distinguish from row markers
                    FontSize = 8,
                    FontWeight = FontWeights.SemiBold
                };
                elemRightLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double elemLabelX = elemRightXOnRow - elemRightLabel.DesiredSize.Width - 2;

                // Ensure it doesn't overlap with start label
                if (elemLabelX >= 30)
                {
                    Canvas.SetLeft(elemRightLabel, elemLabelX);
                    Canvas.SetTop(elemRightLabel, labelY);
                    TimelineCanvas.Children.Add(elemRightLabel);
                }
            }

            // Calculate where on this row the end percent label should go
            double endXOnRow = rowEndPixel - rowStartPixel;

            // Draw end percentage label (only if it's different from the rightmost element marker)
            bool skipEndLabel = rightmostElementRightEdge.HasValue;

            if (!skipEndLabel)
            {
                var endLabel = new TextBlock
                {
                    Text = $"{endPercent:F0}%",
                    Foreground = RulerTextBrush,
                    FontSize = 8
                };
                endLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double endLabelX = Math.Min(endXOnRow - endLabel.DesiredSize.Width - 2, canvasWidth - endLabel.DesiredSize.Width - 2);
                Canvas.SetLeft(endLabel, Math.Max(30, endLabelX)); // Don't overlap with start label
                Canvas.SetTop(endLabel, labelY);
                TimelineCanvas.Children.Add(endLabel);
            }

        }
    }

    private void UpdateElementCount()
    {
        int count = Elements?.Count ?? 0;
        int nodeCount = Nodes?.Count ?? 0;
        if (nodeCount > 0)
        {
            int renderedNodeCount = _nodeControls.Count;
            if (renderedNodeCount != nodeCount)
            {
                ElementCountText.Text = $"{nodeCount} nodes (rendered {renderedNodeCount})";
                StatusText.Text = $"Render mismatch: data={nodeCount}, view={renderedNodeCount}";
                return;
            }
        }
        // Show node count (new model) if nodes exist, otherwise element count (legacy)
        int displayCount = nodeCount > 0 ? nodeCount : count;
        ElementCountText.Text = displayCount == 1 ? "1 element" : $"{displayCount} elements";
    }

    #endregion

    #region New Linked List Rendering

    private const double DefaultNodeWidth = 42.0;
    private const double NodeHeight = 42.0;
    private const double NodeLabelHeight = 14.0;
    private const double NodeRowHeight = 93.0;
    private const double NodeRowCenterOffset = 53.0;

    /// <summary>
    /// Left margin where 0% position begins. Controls cannot go left of this.
    /// </summary>
    private const double TimelineLeftMargin = 8.0;

    /// <summary>
    /// Right margin. The 100% boundary marker is placed here.
    /// </summary>
    private const double TimelineRightMargin = 8.0;

    /// <summary>
    /// Renders the timeline by traversing the linked list and computing positions.
    /// Position is derived by accumulating Durations.
    /// Nodes are rendered as fixed-size squares (42x42) per 1.0 duration unit.
    /// </summary>
    /// <summary>
    /// Gets the effective pixels-per-unit value based on the current layout mode.
    /// In StretchToFit mode, nodes are scaled so the total fits in one row.
    /// In FoldWhenFull mode, a fixed 42px per 1.0 duration unit is used.
    /// </summary>
    private double GetEffectivePixelsPerUnit()
    {
        if (_layoutMode == TimelineLayoutMode.StretchToFit)
        {
            double totalDuration = Nodes?.TotalDuration ?? 0;
            if (totalDuration <= 0)
                return DefaultNodeWidth;

            double contentWidth = GetContentWidth();
            return contentWidth / totalDuration;
        }

        return DefaultNodeWidth;
    }

    private void RenderTimeline()
    {
        TimelineCanvas.Children.Clear();
        _nodeControls.Clear();

        if (TimelineCanvas.ActualWidth <= 0)
        {
            UpdateElementCount();
            return;
        }

        if (Nodes == null || Nodes.Count == 0)
        {
            // Empty lane. At ChantSuite level (e.g. a chant created with
            // "Autocomplete structure on creation" unchecked) there are no
            // child units to render, leaving the user stranded — see ISS-005.
            // Draw a placeholder rectangle the user can click to reveal the
            // chant-unit palette and add the first unit.
            if ((EditingContext?.CurrentLevel ?? EditingLevel.ChantSuite) == EditingLevel.ChantSuite)
            {
                DrawEmptySuitePlaceholder();
            }
            UpdateElementCount();
            return;
        }

        double canvasWidth = TimelineCanvas.ActualWidth;
        double totalDuration = Nodes.TotalDuration;
        double pixelsPerUnit = GetEffectivePixelsPerUnit();

        // Absolute fractions for composition-wide percentages
        var (absoluteStart, absoluteFraction) = _vm.GetAbsoluteTimelineFractions();

        // Effective content width (between the margins)
        double contentWidth = canvasWidth - TimelineLeftMargin - TimelineRightMargin;

        // Check if we need multiple rows based on content width
        double totalPixelWidth = totalDuration * pixelsPerUnit;
        int rowCount = _layoutMode == TimelineLayoutMode.StretchToFit
            ? 1
            : Math.Max(1, (int)Math.Ceiling(totalPixelWidth / contentWidth));

        // Update canvas height
        TimelineCanvas.Height = Math.Max(NodeRowHeight, rowCount * NodeRowHeight);

        // Draw center lines
        DrawNodeCenterLines(rowCount);

        // Traverse list and position nodes contiguously
        double accumulatedX = 0;
        var currentNode = Nodes.Head;

        while (currentNode != null)
        {
            double nodePixelWidth = currentNode.Duration * pixelsPerUnit;

            // Absolute percentage: this node's share of the entire composition
            double nodeAbsolutePercent = totalDuration > 0
                ? (currentNode.Duration / totalDuration) * absoluteFraction
                : 0;

            if (_layoutMode == TimelineLayoutMode.StretchToFit)
            {
                // Single row - no wrapping
                var control = CreateNodeControl(currentNode);
                control.TimelinePercentage = nodeAbsolutePercent;
                control.Width = nodePixelWidth;
                PositionNodeControl(control, 0, accumulatedX + TimelineLeftMargin);
                TimelineCanvas.Children.Add(control);
                _nodeControls[currentNode.Id] = control;
            }
            else
            {
                // Calculate row based on accumulated position (using content width, not canvas width)
                int row = (int)(accumulatedX / contentWidth);
                double xWithinRow = accumulatedX - (row * contentWidth);

                // Check if node extends beyond row content area - wrap if needed
                if (xWithinRow + nodePixelWidth > contentWidth && xWithinRow > 0)
                {
                    row++;
                    xWithinRow = 0;
                    accumulatedX = row * contentWidth;
                }

                // Create and position the control (add left margin offset)
                var control = CreateNodeControl(currentNode);
                control.TimelinePercentage = nodeAbsolutePercent;
                control.Width = nodePixelWidth;
                PositionNodeControl(control, row, xWithinRow + TimelineLeftMargin);
                TimelineCanvas.Children.Add(control);
                _nodeControls[currentNode.Id] = control;
            }

            accumulatedX += nodePixelWidth;
            currentNode = currentNode.Next;
        }

        // Draw percentage markers (absolute composition-wide)
        DrawNodePercentageMarkers(rowCount, totalDuration, pixelsPerUnit, contentWidth, absoluteStart, absoluteFraction);

        // Refresh suite-root tooltip/cursor after controls are recreated
        ApplyCreationReadyToSuiteNode();

        UpdateElementCount();
    }

    /// <summary>
    /// Draws a dashed placeholder rectangle in the empty ChantSuite lane as a
    /// prompt (ISS-005). The assemblage palette is shown immediately above the
    /// timeline at ChantSuite level (see <see cref="UpdatePaletteForLevel"/>),
    /// so the placeholder is a non-interactive hint, not a button — the user
    /// adds units by picking from the palette.
    /// </summary>
    private void DrawEmptySuitePlaceholder()
    {
        // Give the lane a single row of height so the placeholder is visible
        // (the normal render path sets this; the empty branch must too).
        TimelineCanvas.Height = NodeRowHeight;

        // One row of center line / boundary markers for visual context.
        DrawNodeCenterLines(1);

        const double placeholderWidth = 180.0;
        double elementAreaTop = NodeLabelHeight;
        double elementAreaHeight = NodeRowHeight - NodeLabelHeight;
        double y = elementAreaTop + (elementAreaHeight - NodeHeight) / 2.0;

        var accent = Color.FromRgb(0x02, 0xD1, 0xD4); // MediumTeal (matches drop indicator)
        var accentBrush = new SolidColorBrush(accent);

        var dashedOutline = new Rectangle
        {
            Stroke = accentBrush,
            StrokeThickness = 1.5,
            StrokeDashArray = [4, 3],
            RadiusX = 3,
            RadiusY = 3,
            Fill = new SolidColorBrush(Color.FromArgb(0x14, 0x02, 0xD1, 0xD4))
        };

        var label = new TextBlock
        {
            Text = "Select Assemblage or Inventio",
            Foreground = accentBrush,
            FontSize = 11,
            Width = placeholderWidth - 10,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        var placeholder = new Grid
        {
            Width = placeholderWidth,
            Height = NodeHeight,
            IsHitTestVisible = false,
            Children = { dashedOutline, label }
        };

        Canvas.SetLeft(placeholder, TimelineLeftMargin);
        Canvas.SetTop(placeholder, y);
        TimelineCanvas.Children.Add(placeholder);
    }

    private void DrawNodeCenterLines(int rowCount)
    {
        double canvasWidth = TimelineCanvas.ActualWidth;

        for (int row = 0; row < rowCount; row++)
        {
            double rowTop = row * NodeRowHeight;
            double elementAreaTop = rowTop + NodeLabelHeight;
            double elementAreaHeight = NodeRowHeight - NodeLabelHeight;
            double centerY = elementAreaTop + elementAreaHeight / 2.0;

            // Draw the center line across full width
            var line = new Line
            {
                X1 = 0,
                Y1 = centerY,
                X2 = canvasWidth,
                Y2 = centerY,
                Stroke = CenterLineBrush,
                StrokeThickness = 1
            };
            TimelineCanvas.Children.Add(line);

            // Draw 0% boundary marker (1px to the left of where 0% actually is)
            // This is a short vertical line so you can see it even when a control is at 0%
            double zeroMarkerX = TimelineLeftMargin - 1;
            var zeroMarker = new Line
            {
                X1 = zeroMarkerX,
                Y1 = centerY - 12,
                X2 = zeroMarkerX,
                Y2 = centerY + 12,
                Stroke = DropIndicatorBrush,
                StrokeThickness = 1
            };
            TimelineCanvas.Children.Add(zeroMarker);

            // Draw row-end boundary marker (where wrapping would occur)
            // This shows where content wraps to the next row
            double rowEndX = canvasWidth - TimelineRightMargin;
            var endMarker = new Line
            {
                X1 = rowEndX,
                Y1 = centerY - 12,
                X2 = rowEndX,
                Y2 = centerY + 12,
                Stroke = new SolidColorBrush(Color.FromArgb(0x80, 0x02, 0xD1, 0xD4)), // Dimmer than 0% marker
                StrokeThickness = 1,
                StrokeDashArray = [2, 2] // Dashed to indicate "soft" boundary (can push past)
            };
            TimelineCanvas.Children.Add(endMarker);
        }
    }

    private TimelineNodeControl CreateNodeControl(ChantTimelineNode node)
    {
        var control = new TimelineNodeControl
        {
            Node = node,
            Height = NodeHeight
        };

        if (node is ChantSuiteNode)
        {
            control.ToolTip = "Click to begin creation";
            control.Cursor = _creationReady ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.No;
        }

        control.Clicked += OnNodeClicked;
        control.DoubleClicked += OnNodeDoubleClicked;
        control.ContextMenuRequested += OnNodeContextMenuRequested;
        control.DragStarted += OnNodeDragStarted;
        control.Dragging += OnNodeDragging;
        control.DragEnded += OnNodeDragEnded;
        control.MoraVociDropped += OnNodeMoraVociDropped;
        control.ResizeStarted += OnNodeResizeStarted;
        control.Resizing += OnNodeResizing;
        control.ResizeEnded += OnNodeResizeEnded;

        return control;
    }

    private void PositionNodeControl(TimelineNodeControl control, int row, double xWithinRow)
    {
        double rowTop = row * NodeRowHeight;
        double elementAreaTop = rowTop + NodeLabelHeight;
        double elementAreaHeight = NodeRowHeight - NodeLabelHeight;
        double y = elementAreaTop + (elementAreaHeight - NodeHeight) / 2.0;

        Canvas.SetLeft(control, xWithinRow);
        Canvas.SetTop(control, y);
    }

    private void DrawNodePercentageMarkers(
        int rowCount, double totalDuration, double pixelsPerUnit, double contentWidth,
        double absoluteStart, double absoluteFraction)
    {
        // Calculate the actual total pixel width (rightmost edge)
        double totalPixelWidth = totalDuration * pixelsPerUnit;
        int lastRow = Math.Max(0, (int)((totalPixelWidth - 0.1) / contentWidth));
        double lastRowEndPixel = totalPixelWidth - (lastRow * contentWidth);

        // Absolute end percentage for the entire timeline span being viewed
        double absoluteEndPercent = (absoluteStart + absoluteFraction) * 100.0;

        for (int row = 0; row < rowCount; row++)
        {
            double rowTop = row * NodeRowHeight;
            double labelY = rowTop + 2;

            // Calculate local fraction at start and end of this row, then map to absolute
            double rowStartDuration = (row * contentWidth) / pixelsPerUnit;
            double rowEndDuration = Math.Min(((row + 1) * contentWidth) / pixelsPerUnit, totalDuration);

            double localStartFraction = totalDuration > 0 ? rowStartDuration / totalDuration : 0;
            double localEndFraction = totalDuration > 0 ? rowEndDuration / totalDuration : 0;

            double startPercent = (absoluteStart + localStartFraction * absoluteFraction) * 100.0;
            double endPercent = (absoluteStart + localEndFraction * absoluteFraction) * 100.0;

            var startLabel = new TextBlock
            {
                Text = $"{startPercent:F1}%",
                Foreground = RulerTextBrush,
                FontSize = 8
            };
            Canvas.SetLeft(startLabel, TimelineLeftMargin + 2);
            Canvas.SetTop(startLabel, labelY);
            TimelineCanvas.Children.Add(startLabel);

            // On the last row, show the absolute end percentage at the rightmost edge
            if (row == lastRow && totalDuration > 0)
            {
                bool isCompositionEnd = Math.Abs(absoluteEndPercent - 100.0) < 0.1;
                var endLabel = new TextBlock
                {
                    Text = isCompositionEnd ? "100%" : $"{absoluteEndPercent:F1}%",
                    Foreground = isCompositionEnd ? DropIndicatorBrush : RulerTextBrush,
                    FontSize = 8,
                    FontWeight = isCompositionEnd ? FontWeights.SemiBold : FontWeights.Normal
                };
                endLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double endX = TimelineLeftMargin + lastRowEndPixel - endLabel.DesiredSize.Width - 2;
                if (endX > TimelineLeftMargin + 30)
                {
                    Canvas.SetLeft(endLabel, endX);
                    Canvas.SetTop(endLabel, labelY);
                    TimelineCanvas.Children.Add(endLabel);
                }
            }
            else if (endPercent - startPercent > 0.5) // Only show end if there's room and not last row
            {
                var endLabel = new TextBlock
                {
                    Text = $"{endPercent:F1}%",
                    Foreground = RulerTextBrush,
                    FontSize = 8
                };
                endLabel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                double endX = Math.Min(TimelineLeftMargin + contentWidth - endLabel.DesiredSize.Width - 2,
                    TimelineLeftMargin + (rowEndDuration - rowStartDuration) * pixelsPerUnit - endLabel.DesiredSize.Width - 2);
                Canvas.SetLeft(endLabel, Math.Max(TimelineLeftMargin + 30, endX));
                Canvas.SetTop(endLabel, labelY);
                TimelineCanvas.Children.Add(endLabel);
            }
        }
    }

    /// <summary>
    /// Finds the node at a given pixel X position by traversing the list.
    /// Returns the node and the offset within that node's pixel width.
    /// </summary>
    private (ChantTimelineNode? Node, double OffsetWithinNode) FindNodeAtPixelPosition(double pixelX)
    {
        if (Nodes == null || Nodes.Count == 0 || TimelineCanvas.ActualWidth <= 0)
            return (null, 0);

        double pixelsPerUnit = GetEffectivePixelsPerUnit();

        double accumulatedX = 0;
        var currentNode = Nodes.Head;

        while (currentNode != null)
        {
            double nodePixelWidth = currentNode.Duration * pixelsPerUnit;

            if (pixelX >= accumulatedX && pixelX < accumulatedX + nodePixelWidth)
            {
                return (currentNode, pixelX - accumulatedX);
            }

            accumulatedX += nodePixelWidth;
            currentNode = currentNode.Next;
        }

        return (null, 0);
    }

    /// <summary>
    /// Finds the node at a given pixel X position, excluding a specific node from being returned.
    /// The excluded node still contributes to the layout width calculation.
    /// </summary>
    private (ChantTimelineNode? Node, double OffsetWithinNode) FindNodeAtPixelPositionExcluding(double pixelX, ChantTimelineNode? excludedNode)
    {
        if (Nodes == null || Nodes.Count == 0 || TimelineCanvas.ActualWidth <= 0)
            return (null, 0);

        double pixelsPerUnit = GetEffectivePixelsPerUnit();
        double accumulatedX = 0;
        var currentNode = Nodes.Head;

        while (currentNode != null)
        {
            double nodePixelWidth = currentNode.Duration * pixelsPerUnit;

            if (pixelX >= accumulatedX && pixelX < accumulatedX + nodePixelWidth)
            {
                if (!ReferenceEquals(currentNode, excludedNode))
                {
                    return (currentNode, pixelX - accumulatedX);
                }
                // If it is the excluded node, we continue (return null for this position)
            }

            accumulatedX += nodePixelWidth;
            currentNode = currentNode.Next;
        }

        return (null, 0);
    }

    /// <summary>
    /// Gets the pixel position of a node's left edge by accumulating durations.
    /// Uses the SAME wrapping logic as RenderTimeline to ensure consistency.
    /// </summary>
    private double GetNodePixelPosition(ChantTimelineNode targetNode)
    {
        if (Nodes == null)
            return 0;

        double pixelsPerUnit = GetEffectivePixelsPerUnit();
        double contentWidth = GetContentWidth();
        double accumulatedX = 0;
        var currentNode = Nodes.Head;

        while (currentNode != null)
        {
            double nodePixelWidth = currentNode.Duration * pixelsPerUnit;

            if (_layoutMode == TimelineLayoutMode.FoldWhenFull)
            {
                // Check for row wrapping - SAME logic as RenderTimeline
                int row = (int)(accumulatedX / contentWidth);
                double xWithinRow = accumulatedX - (row * contentWidth);

                if (xWithinRow + nodePixelWidth > contentWidth && xWithinRow > 0)
                {
                    // Node would overflow - wrap to next row
                    row++;
                    xWithinRow = 0;
                    accumulatedX = row * contentWidth;
                }
            }

            // If this is the target node, return its position
            if (ReferenceEquals(currentNode, targetNode))
                return accumulatedX;

            // Add the node width
            accumulatedX += nodePixelWidth;
            currentNode = currentNode.Next;
        }

        return accumulatedX;
    }

    /// <summary>
    /// Gets the pixel width of a node based on its duration.
    /// Scales with layout mode: fixed in FoldWhenFull, proportional in StretchToFit.
    /// </summary>
    private double GetNodePixelWidth(ChantTimelineNode node)
    {
        return node.Duration * GetEffectivePixelsPerUnit();
    }

    #endregion

    #region Node Event Handlers

    private void OnNodeClicked(object? sender, NodeClickedEventArgs e)
    {
        if (sender is not TimelineNodeControl control)
            return;

        // ChantSuiteNode: left-click triggers Begin Creation (when ready) or
        // opens the context popup. Once creation has begun, fall through to
        // the normal popup so navigation/properties remain available.
        if (e.Node is ChantSuiteNode)
        {
            if (_creationReady)
            {
                BeginCreationRequested?.Invoke(this, EventArgs.Empty);
                return;
            }

            OnNodeContextMenuRequested(sender, e);
            return;
        }

        // Alt-click: duplicate/clone node
        if ((e.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt && e.Node != null)
        {
            DuplicateNode(e.Node);
            return;
        }

        // Control-click: toggle multi-selection
        if ((e.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            ToggleNodeSelection(control);
            return;
        }

        // Normal click: single select (deselect others)
        SelectNode(control);
    }

    /// <summary>
    /// Double-click drills down into the node at ChantCycle or ChantUnit level.
    /// For ChantSuiteNode, opens the properties dialog only when unconfigured (vector is 0,0,0).
    /// Once configured, double-click drills down into the cycle like any other node.
    /// </summary>
    private void OnNodeDoubleClicked(object? sender, NodeClickedEventArgs e)
    {
        if (e.Node == null)
            return;

        if (e.Node is ChantSuiteNode suiteNode)
        {
            // Open properties dialog only when unconfigured (first time)
            bool isUnconfigured = suiteNode.RealizationAlpha == 0.0
                                  && suiteNode.RealizationBeta == 0.0
                                  && suiteNode.RealizationGamma == 0.0;

            if (isUnconfigured)
            {
                var dialog = new ChantSuitePropertiesDialog(suiteNode, CompositionNameId)
                {
                    Owner = Window.GetWindow(this),
                    WindowStartupLocation = WindowStartupLocation.CenterOwner
                };

                if (dialog.ShowDialog() == true)
                {
                    // ── Sync title back to ResourceTitle ──────────────────────
                    if (!string.IsNullOrWhiteSpace(suiteNode.Title) && suiteNode.Title != "New Chant Suite")
                    {
                        CompositionNameId = suiteNode.Title;
                        CompositionNameIdUpdated?.Invoke(this, EventArgs.Empty);
                    }

                    // Update breadcrumb to reflect the title
                    UpdateSuiteBreadcrumbFromTitle(suiteNode);
                }

                return;
            }

            // Already configured — drill down if a deeper level is available
            var currentLevel = EditingContext?.CurrentLevel ?? EditingLevel.Phrase;
            if (currentLevel == EditingLevel.CompositionRoot || currentLevel == EditingLevel.ChantSuite)
            {
                _vm.DrillDownIntoNode(suiteNode);
            }

            return;
        }

        var level = EditingContext?.CurrentLevel ?? EditingLevel.Phrase;
        if (level == EditingLevel.ChantSuite || level == EditingLevel.ChantUnit)
        {
            _vm.DrillDownIntoNode(e.Node);
        }
    }

    /// <summary>
    /// Updates the ChantCycle breadcrumb text to reflect the cycle node's title.
    /// </summary>
    private void UpdateSuiteBreadcrumbFromTitle(ChantSuiteNode suiteNode)
    {
        if (EditingContext == null) return;

        string displayName = !string.IsNullOrWhiteSpace(suiteNode.Title)
            ? $"Chant Suite: {suiteNode.Title}"
            : "Chant Suite";

        EditingContext.UpdateBreadcrumbDisplayName(EditingLevel.ChantSuite, displayName);
        UpdateBreadcrumbDisplay();
    }

    // ═══════════════════════════════════════════════════════════════════════════
    // Drill-Down Content Loading
    // ═══════════════════════════════════════════════════════════════════════════

    private void SelectNode(TimelineNodeControl control)
    {
        DeselectAllNodes();
        control.IsSelected = true;
        _selectedNodeControl = control;
        _selectedNodeControls.Add(control);

        // Sync selection with the Navigator (DeepStructureControl). The reprise-echo
        // glow (a repeat's source lit blue/lime) lives in the Navigator, driven by its
        // own selection — not here in the timeline.
        SyncNavigatorSelection(control.Node);
    }

    // Set while RevealAndSelectNode is driving selection FROM a navigator click,
    // so the SelectNode → SyncNavigatorSelection round-trip below short-circuits
    // instead of bouncing the selection back into the navigator.
    private bool _suppressNavigatorSync;

    /// <summary>
    /// True while a navigator-originated reveal is drilling this timeline
    /// (<see cref="RevealAndSelectNode"/>). The drill mutates <c>Nodes</c>, which
    /// fires <see cref="StructureChanged"/> synchronously — but the navigator's
    /// projection is drill-level-dependent, so rebuilding it mid-reveal would
    /// re-scope the tree and clobber the selection the click just set. The
    /// navigator host checks this flag to skip that rebuild.
    /// </summary>
    public bool IsRevealingFromNavigator => _suppressNavigatorSync;

    /// <summary>
    /// Reveals and selects the timeline node that corresponds to a node clicked
    /// in the 3D Navigator. Drills the timeline to the node's level if it isn't
    /// the one currently displayed, then highlights the node and brings it into
    /// view. No-op for a null target or one not present in this timeline's tree.
    /// </summary>
    public void RevealAndSelectNode(ChantTimelineNode? target)
    {
        if (target == null)
            return;

        _suppressNavigatorSync = true;
        try
        {
            // Drill so the target is shown as a selectable item at the resulting
            // level (changes the displayed level when necessary). For the suite
            // root / a top-level node this leaves the timeline at CompositionRoot.
            _vm.NavigateToNode(target);

            // NavigateToNode re-renders synchronously (Nodes.Clear/Append fires
            // StructureChanged → RenderTimeline), so the node controls for the
            // resulting level already exist.
            if (_nodeControls.TryGetValue(target.Id, out var control) && control != null)
            {
                SelectNode(control);
                control.BringIntoView();
            }
        }
        finally
        {
            _suppressNavigatorSync = false;
        }
    }

    /// <summary>
    /// Deletes the timeline node with the given Guid "N" id (the Navigator's node
    /// key), along with its whole subtree. Returns false if the node can't be found
    /// or is the Chant Suite root (which can't be deleted from here). Reuses the
    /// same remove-with-undo path as the timeline's own right-click Delete: it
    /// navigates the node to the live level first so the deletion goes through the
    /// authoritative <see cref="Nodes"/> buffer (mutating a drilled-into parent's
    /// Children directly would be resurrected on the next drill-up).
    /// </summary>
    public bool DeleteNodeById(string nodeIdN)
    {
        // Drill to the root so every node's Children is authoritative (live drill
        // buffers are saved back on the way up), then resolve a fresh reference.
        while (_vm.CurrentLevel != EditingLevel.CompositionRoot)
            _vm.DrillUp();

        var target = FindTimelineNodeById(nodeIdN);
        if (target == null || target is ChantSuiteNode)
            return false;

        // Sub-unit deletes (a phrase or word INSIDE a chant unit) must not collapse
        // the timeline — the unit's internal rhythm depends on that slot staying put.
        // Instead the slot becomes a HOLE: it keeps its place and duration and sounds
        // as a rest until refilled (Generate Missing). Only whole CHANT UNITS collapse
        // on delete (the gap closes / the asset shortens), which is the path below.
        if (target is PhraseNode or WordNode)
            return ConvertNodeToHole(target);

        if (!_vm.NavigateToNode(target))
            return false;

        RecordUndoableAction(new TimelineUndoAction
        {
            ActionType = TimelineActionType.RemoveNode,
            Node = target,
            PreviousPredecessor = target.Previous,
            PhraseComponent = target.PhraseComponent,
            Description = $"Delete {target.PhraseComponent}"
        });

        Nodes.Remove(target);

        // Nodes.Remove only edits the live drill-level buffer. Persist it into the
        // node tree (which the Navigator and generation read) by drilling back to
        // the root — each DrillUp saves the current buffer into its parent's Children.
        while (_vm.CurrentLevel != EditingLevel.CompositionRoot)
            _vm.DrillUp();

        // Force one final rebuild from the now-authoritative root tree so the
        // Navigator re-renders without the deleted node.
        RaiseStructureChanged();
        return true;
    }

    /// <summary>
    /// Turns a sub-unit node (phrase/word) into a HOLE in place: empties its content
    /// but keeps the node — and its <see cref="ChantTimelineNode.Duration"/> — so the
    /// surrounding material does not slide earlier. A hole sounds as a rest of that
    /// duration until it is refilled (Generate Missing clears the flag and rebuilds
    /// it). The node's authored generative identity is discarded (its children, any
    /// cached schematic, and its lock), matching "delete loses the node's settings"
    /// while preserving timing. Mutating the node object directly is safe here because
    /// the caller has drilled to the root, so the tree's Children are authoritative
    /// (the Nodes buffer holds the same references). Returns true.
    /// </summary>
    private bool ConvertNodeToHole(ChantTimelineNode target)
    {
        target.Children.Clear();
        if (target is WordNode word)
            word.LastSchematic = null;
        target.IsLocked = false;
        target.IsHole = true;

        // Rebuild the Navigator/timeline from the now-authoritative root tree so the
        // emptied slot shows as a hole rather than its old content.
        RaiseStructureChanged();
        return true;
    }

    /// <summary>
    /// Clears all children of the timeline node with the given Guid "N" id, leaving
    /// the node itself in place. Returns false if the node can't be found or already
    /// has no children. Drills into the node so its children become the live
    /// <see cref="Nodes"/> buffer, clears it, then drills back up — which saves the
    /// now-empty buffer into the node's Children.
    /// </summary>
    public bool DeleteNodeChildrenById(string nodeIdN)
    {
        while (_vm.CurrentLevel != EditingLevel.CompositionRoot)
            _vm.DrillUp();

        var target = FindTimelineNodeById(nodeIdN);
        if (target == null || target.Children.Count == 0)
            return false;

        if (!_vm.NavigateToNode(target))
            return false;

        _vm.DrillDownIntoNode(target);
        Nodes.Clear();

        // Drill back to the root: the first DrillUp saves the now-empty buffer into
        // target.Children (persisting the clear into the tree), the rest settle the
        // view and ensure the Navigator rebuilds from an authoritative tree.
        while (_vm.CurrentLevel != EditingLevel.CompositionRoot)
            _vm.DrillUp();

        RaiseStructureChanged();
        return true;
    }

    /// <summary>
    /// Depth-first search of the timeline tree for the node whose Id matches the
    /// given Guid "N" string. Searches from the authoritative top-level nodes, so
    /// callers should drill to the root first.
    /// </summary>
    private ChantTimelineNode? FindTimelineNodeById(string nodeIdN)
    {
        if (string.IsNullOrEmpty(nodeIdN))
            return null;

        foreach (var root in _vm.TopLevelNodes)
        {
            var found = FindInSubtree(root, nodeIdN);
            if (found != null)
                return found;
        }
        return null;

        static ChantTimelineNode? FindInSubtree(ChantTimelineNode n, string idN)
        {
            if (n.Id.ToString("N").Equals(idN, StringComparison.OrdinalIgnoreCase))
                return n;
            foreach (var c in n.Children)
            {
                var r = FindInSubtree(c, idN);
                if (r != null)
                    return r;
            }
            return null;
        }
    }

    /// <summary>
    /// Syncs the Navigator's selection to match the timeline's selected node.
    /// Walks the visual tree to find the MainWindow and its embedded Navigator.
    /// </summary>
    private void SyncNavigatorSelection(ChantTimelineNode? node)
    {
        if (node == null)
            return;

        // Don't bounce a navigator-originated selection back to the navigator.
        if (_suppressNavigatorSync)
            return;

        var window = Window.GetWindow(this);
        while (window != null)
        {
            if (window is MainWindow mw)
            {
                // Prefer ID-based selection for precision (works even in variable depth trees)
                mw.SelectNavigatorNodeById(node.Id.ToString("N"));
                return;
            }
            window = window.Owner;
        }
    }

    private void ToggleNodeSelection(TimelineNodeControl control)
    {
        if (control.IsSelected)
        {
            // Deselect this control
            control.IsSelected = false;
            _selectedNodeControls.Remove(control);

            // Update _selectedNodeControl to another selected control if any
            _selectedNodeControl = _selectedNodeControls.Count > 0 ? _selectedNodeControls.First() : null;
        }
        else
        {
            // Add to selection
            control.IsSelected = true;
            _selectedNodeControls.Add(control);
            _selectedNodeControl = control;
        }
    }

    private void DeselectAllNodes()
    {
        foreach (var ctrl in _nodeControls.Values)
        {
            ctrl.IsSelected = false;
        }
        _selectedNodeControl = null;
        _selectedNodeControls.Clear();
    }

    private void DuplicateNode(ChantTimelineNode node)
    {
        _vm.DuplicateNode(node);
    }

    private void OnNodeContextMenuRequested(object? sender, NodeClickedEventArgs e)
    {
        if (sender is not TimelineNodeControl control || e.Node == null)
            return;

        var menu = new ContextMenu();
        var currentLevel = EditingContext?.CurrentLevel ?? EditingLevel.Phrase;
        int nodeNumber = e.Node.Index + 1;

        var propertiesItem = new MenuItem { Header = $"Open Properties Dialog {nodeNumber}" };
        propertiesItem.Click += (_, _) => OpenNodePropertiesDialog(e.Node);
        menu.Items.Add(propertiesItem);

        if (e.Node is ChantSuiteNode)
        {
            control.ContextMenu = menu;
            menu.IsOpen = true;
            return;
        }

        menu.Items.Add(new Separator());

        var deleteItem = new MenuItem { Header = $"Delete {nodeNumber}" };
        deleteItem.Click += (_, _) =>
        {
            // Sub-unit nodes (phrase/word) leave a HOLE instead of collapsing — same
            // rule as the Navigator delete — so the unit's internal rhythm is preserved
            // and the emptied slot sounds as a rest until refilled. Whole chant units
            // still collapse.
            if (e.Node is PhraseNode or WordNode)
            {
                ConvertNodeToHole(e.Node);
                StatusText.Text = $"Emptied {e.Node.PhraseComponent} — hole (sounds as a rest)";
                return;
            }

            // Capture state for undo before removal
            var predecessor = e.Node.Previous;

            RecordUndoableAction(new TimelineUndoAction
            {
                ActionType = TimelineActionType.RemoveNode,
                Node = e.Node,
                PreviousPredecessor = predecessor,
                PhraseComponent = e.Node.PhraseComponent,
                Description = $"Delete {e.Node.PhraseComponent}"
            });

            Nodes.Remove(e.Node);
            StatusText.Text = $"Deleted {e.Node.PhraseComponent}";
        };
        menu.Items.Add(deleteItem);

        var moraVociItem = new MenuItem
        {
            Header = e.Node.HasMoraVoci ? $"Remove Mora Voci {nodeNumber}" : $"Add Mora Voci {nodeNumber}"
        };
        moraVociItem.Click += (_, _) =>
        {
            e.Node.HasMoraVoci = !e.Node.HasMoraVoci;
        };
        menu.Items.Add(moraVociItem);

        // "Load Defaults" — drills into the node and populates with default structure.
        // Available at ChantCycle level (for genre nodes) and ChantUnit level (for phrase nodes).
        if (currentLevel == EditingLevel.ChantSuite && e.Node is ChantUnitNode unitNode)
        {
            menu.Items.Add(new Separator());
            var loadDefaultsItem = new MenuItem
            {
                Header = $"Load Default Phrases ({unitNode.MorphologyProfile.DisplayName}) {nodeNumber}"
            };
            loadDefaultsItem.Click += (_, _) =>
            {
                _vm.DrillDownIntoNode(e.Node);
                _vm.LoadChantUnitPhrases(unitNode.ChantLevelKind);
            };
            menu.Items.Add(loadDefaultsItem);

            var finishTreeItem = new MenuItem
            {
                Header = $"Auto Complete {nodeNumber}"
            };
            finishTreeItem.Click += (_, _) =>
            {
                int created = _vm.FinishTree(e.Node);
                StatusText.Text = $"Finished tree: {created} nodes created";
                StructureChanged?.Invoke(this, EventArgs.Empty);
            };
            menu.Items.Add(finishTreeItem);

            // "Add Repeat" — available for non-reprise chant units at ChantCycle level.
            // A reprise unit instead gets a checkable "Contrafactum" toggle that
            // chooses between a literal repeat and a re-realized (contrafactum) one.
            if (!unitNode.IsReprise)
            {
                var addRepeatItem = new MenuItem
                {
                    Header = $"Add Repeat ({unitNode.MorphologyProfile.DisplayName}) {nodeNumber}"
                };
                addRepeatItem.Click += (_, _) =>
                {
                    if (_vm.CreateRepeatChantUnit(unitNode))
                    {
                        RenderTimeline();
                        StructureChanged?.Invoke(this, EventArgs.Empty);
                    }
                };
                menu.Items.Add(addRepeatItem);
            }
            else
            {
                var contrafactumItem = new MenuItem
                {
                    Header = $"Contrafactum (re-realize rhythm) {nodeNumber}",
                    IsCheckable = true,
                    IsChecked = unitNode.ContrafactumRepeat,
                };
                Zylafaun.Views.Help.HelpCard.SetTitle(contrafactumItem, "Contrafactum");
                Zylafaun.Views.Help.HelpCard.SetText(contrafactumItem,
                    "On: this repeat keeps the pitches of the unit it repeats, with new rhythm and accents.\n\n"
                    + "Off: the same pitches and the same rhythm.");
                contrafactumItem.Click += (_, _) =>
                {
                    unitNode.ContrafactumRepeat = contrafactumItem.IsChecked;
                    // The reprise-echo glow lives in the Navigator now; it re-reads this
                    // flag (blue ↔ lime) the next time the repeat is selected there.
                };
                menu.Items.Add(contrafactumItem);
            }
        }
        else if (currentLevel == EditingLevel.ChantUnit && e.Node is PhraseNode phraseNode)
        {
            menu.Items.Add(new Separator());
            var loadDefaultsItem = new MenuItem
            {
                Header = $"Load Default Segments ({PhraseTypeRegistry.GetDisplayName(phraseNode.PhraseTypeKind.Value)}) {nodeNumber}"
            };
            loadDefaultsItem.Click += (_, _) =>
            {
                _vm.DrillDownIntoNode(e.Node);
                _vm.LoadPhraseComponents(e.Node);
            };
            menu.Items.Add(loadDefaultsItem);

            var finishTreeItem = new MenuItem
            {
                Header = $"Auto Complete {nodeNumber}"
            };
            finishTreeItem.Click += (_, _) =>
            {
                int created = _vm.FinishTree(e.Node);
                StatusText.Text = $"Finished tree: {created} nodes created";
                StructureChanged?.Invoke(this, EventArgs.Empty);
            };
            menu.Items.Add(finishTreeItem);
        }

        // "Complete All at [Level]"
        // Available at ChantCycle and ChantUnit levels (same levels that offer per-node Auto Complete).
        if (currentLevel is EditingLevel.ChantSuite or EditingLevel.ChantUnit)
        {
            menu.Items.Add(new Separator());
            var completeAllItem = new MenuItem
            {
                Header = $"Complete All at {currentLevel.DisplayName()} Level"
            };
            completeAllItem.Click += (_, _) =>
            {
                int totalCreated = 0;
                foreach (var node in Nodes)
                {
                    totalCreated += _vm.FinishTree(node);
                }
                StatusText.Text = $"Completed all at {currentLevel.DisplayName()}: {totalCreated} nodes created";
                StructureChanged?.Invoke(this, EventArgs.Empty);
            };
            menu.Items.Add(completeAllItem);
        }

        control.ContextMenu = menu;
        menu.IsOpen = true;
    }

    // Single modeless Chant Suite Properties editor for this control.
    private ChantSuitePropertiesDialog? _suitePropertiesDialog;

    // Single modeless Word Editor for this control; shared across word opens.
    private WordEditorDialog? _wordEditor;

    /// <summary>Fired when the word editor's Regenerate button is clicked from the timeline context.</summary>
    public event Action<WordNode>? WordRegenerateRequested;

    private void OpenNodePropertiesDialog(ChantTimelineNode node)
    {
        if (node is ChantSuiteNode suiteNode)
        {
            // Modeless properties editor: reuse the already-open instance, else
            // create one and refresh the timeline when it closes.
            if (_suitePropertiesDialog is { IsLoaded: true } open)
            {
                if (open.WindowState == WindowState.Minimized) open.WindowState = WindowState.Normal;
                open.Activate();
                return;
            }

            var dialog = new ChantSuitePropertiesDialog(suiteNode, CompositionNameId)
            {
                Owner = Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            _suitePropertiesDialog = dialog;
            dialog.Closed += (_, _) =>
            {
                if (ReferenceEquals(_suitePropertiesDialog, dialog)) _suitePropertiesDialog = null;
                if (!string.IsNullOrWhiteSpace(suiteNode.Title) && suiteNode.Title != "New Chant Suite")
                {
                    CompositionNameId = suiteNode.Title;
                    CompositionNameIdUpdated?.Invoke(this, EventArgs.Empty);
                }
                UpdateSuiteBreadcrumbFromTitle(suiteNode);
                RenderTimeline();

                // Auto-complete the suite's subtree on close when ticked (ISS-020).
                if (dialog.AutoCompleteOnClose)
                    RunAutoCompleteOnClose(suiteNode);
            };
            dialog.Show();
            return;
        }

        DialogLiteWindow? dlg = node switch
        {
            ChantUnitNode unitNode => new ChantUnitPropertiesDialog(unitNode, _vm?.ChantSuiteRoot)
            {
                Owner = Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            },
            PhraseNode phraseNode => OpenPhraseEditor(phraseNode),
            WordNode wordNode => OpenWordEditorFromTimeline(wordNode),
            _ => null
        };

        if (dlg != null && dlg.ShowDialog() == true)
        {
            RenderTimeline();

            // Auto-complete this node's subtree on OK when the dialog's
            // checkbox is ticked (ISS-005). Word nodes are leaves — nothing to
            // complete — so only the chant-unit dialog offers this.
            if (dlg is ChantUnitPropertiesDialog { AutoCompleteOnClose: true } cu)
                RunAutoCompleteOnClose(cu.Node);
        }
    }

    /// <summary>
    /// Completes the subtree rooted at <paramref name="node"/> when the node's
    /// properties dialog had "Auto-complete structure on close" ticked (ISS-005).
    /// Predefined nodes are filled silently; if the subtree contains any
    /// incomplete user-defined nodes (Inventio units / Ficta phrases), a single
    /// Yes/No prompt decides whether those are completed stochastically too.
    /// </summary>
    private void RunAutoCompleteOnClose(ChantTimelineNode node)
    {
        if (_vm == null) return;

        bool includeUserDefined = true;
        int userDefinedCount = _vm.CountIncompleteUserDefined(node);
        if (userDefinedCount > 0)
        {
            var answer = Zylafaun.Views.Dialogs.HouseMessageBox.Show(
                Window.GetWindow(this),
                $"This branch has {userDefinedCount} user-defined (Inventio/Ficta) node(s) " +
                "with no structure yet.\n\nComplete them stochastically as well?",
                "Auto-complete structure",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            includeUserDefined = answer == MessageBoxResult.Yes;
        }

        // Fill in structure while preserving existing nodes' slot widths, so the
        // timeline's time distribution isn't distorted by FinishTree's roll-up.
        int created = _vm.CompleteSubtreePreservingLayout(node, includeUserDefined);

        StatusText.Text = $"Auto-completed: {created} node(s) created";
        StructureChanged?.Invoke(this, EventArgs.Empty);
        RenderTimeline();
    }

    /// <summary>
    /// Backing field for the modeless <see cref="PhrasePropertiesDialog"/>.
    /// Reused across opens so subsequent double-clicks retarget the existing
    /// window rather than spawning a new one — required because the dialog is
    /// modeless and may be parked in the MinimizedDialogsLane.
    /// </summary>
    private PhrasePropertiesDialog? _phraseEditor;

    /// <summary>
    /// Opens (or retargets) the modeless <see cref="PhrasePropertiesDialog"/>
    /// for <paramref name="phraseNode"/>. Returns null because the dialog is
    /// shown directly (modeless) rather than through ShowDialog(); the
    /// caller's switch expression simply discards the null and skips the
    /// modal result branch.
    /// </summary>
    private DialogLiteWindow? OpenPhraseEditor(PhraseNode phraseNode)
    {
        if (_phraseEditor is { } existing && existing.IsLoaded)
        {
            // If parked in the minimized lane, restore it; otherwise just retarget.
            MinimizedDialogManager.TryRestore(existing);
            existing.LoadPhrase(phraseNode);
            existing.Activate();
        }
        else
        {
            var dlg = new PhrasePropertiesDialog(phraseNode)
            {
                Owner = Window.GetWindow(this),
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            _phraseEditor = dlg;
            // Drive arrow-key navigation through the timeline so the
            // selected/highlighted node stays in sync with the dialog.
            dlg.NavigationRequested += OnPhraseEditorNavigationRequested;
            dlg.Closed += (_, _) =>
            {
                if (ReferenceEquals(_phraseEditor, dlg))
                    _phraseEditor = null;
                RenderTimeline();

                // Auto-complete the phrase's subtree on close when ticked (ISS-005).
                if (dlg.AutoCompleteOnClose)
                    RunAutoCompleteOnClose(dlg.CurrentPhrase);
            };
            dlg.Show();
        }
        return null;
    }

    /// <summary>
    /// Opens (or retargets) the modeless <see cref="WordEditorDialog"/> for the
    /// given <see cref="WordNode"/>. Returns null so the caller's ShowDialog path
    /// is skipped — the editor manages its own lifetime.
    /// </summary>
    private DialogLiteWindow? OpenWordEditorFromTimeline(WordNode wordNode)
    {
        var dsn = new DeepStructureNode
        {
            Id = wordNode.Id.ToString("N"),
            Name = wordNode.Label,
            Role = "Component"
        };

        if (_wordEditor is { } existing && existing.IsLoaded)
        {
            // If parked in the minimized lane, restore it through the manager so the
            // lane label is removed; a bare Show() would leave an orphan label behind.
            MinimizedDialogManager.TryRestore(existing);
            existing.LoadWord(dsn, wordNode);
            if (!existing.IsVisible) existing.Show();
            existing.Activate();
            return null;
        }

        var dlg = new WordEditorDialog(dsn, wordNode) { Owner = Window.GetWindow(this) };
        _wordEditor = dlg;
        dlg.WordEdited += (_, _) => RenderTimeline();
        dlg.RegenerateRequested += (_, _) => WordRegenerateRequested?.Invoke(wordNode);
        dlg.Closed += (_, _) =>
        {
            if (ReferenceEquals(_wordEditor, dlg)) _wordEditor = null;
        };
        dlg.Show();
        return null;
    }

    /// <summary>
    /// Handles Left/Right arrow navigation forwarded from the modeless
    /// phrase properties dialog. Moves the timeline's selection to the
    /// adjacent <see cref="PhraseNode"/> sibling and retargets the dialog
    /// so its highlighted node matches the editor contents.
    /// </summary>
    private void OnPhraseEditorNavigationRequested(object? sender, PhraseNavigationEventArgs e)
    {
        if (sender is not PhrasePropertiesDialog dlg) return;

        var current = dlg.CurrentPhrase;
        var cursor = e.Direction == PhraseNavigationDirection.Next ? current.Next : current.Previous;
        PhraseNode? target = null;
        while (cursor != null)
        {
            if (cursor is PhraseNode p) { target = p; break; }
            cursor = e.Direction == PhraseNavigationDirection.Next ? cursor.Next : cursor.Previous;
        }
        if (target == null) return;

        // Update timeline selection visuals when the new phrase has a
        // visible control; otherwise just retarget the dialog.
        if (_nodeControls.TryGetValue(target.Id, out var control) && control != null)
        {
            SelectNode(control);
        }

        dlg.LoadPhrase(target);
    }

    private void OnNodeDragStarted(object? sender, NodeDragEventArgs e)
    {
        _draggingNode = e.Node;
        if (e.Node != null)
        {
            // Get the absolute content-relative position of the node (in content coordinates)
            _dragStartNodePosition = GetNodePixelPosition(e.Node);
            _dragStartPredecessor = e.Node.Previous;

            double contentWidth = GetContentWidth();

            // Calculate which row the node is on based on its absolute position
            _dragStartRow = (int)(_dragStartNodePosition / contentWidth);

            // Calculate the visual X position within the row (what Canvas.GetLeft should be)
            _dragStartVisualX = (_dragStartNodePosition - (_dragStartRow * contentWidth)) + TimelineLeftMargin;

            // Bring dragging control to front and add visual feedback
            if (_nodeControls.TryGetValue(e.Node.Id, out var control))
            {
                Panel.SetZIndex(control, 1000); // Bring to front - always on top
                control.Opacity = 0.7; // Semi-transparent to show it's being dragged
            }

            StatusText.Text = $"Dragging {e.Node.PhraseComponent}...";
        }
    }

    private double _dragStartNodePosition; // Absolute content-relative position
    private double _dragStartVisualX;      // Visual X position on canvas (includes margin)
    private ChantTimelineNode? _dragStartPredecessor;
    private int _dragStartRow;

    /// <summary>
    /// Gets the content width (canvas width minus margins).
    /// </summary>
    private double GetContentWidth()
    {
        return Math.Max(1, TimelineCanvas.ActualWidth - TimelineLeftMargin - TimelineRightMargin);
    }

    /// <summary>
    /// Finds a snap position for the dragged node's left edge based on nearby node edges.
    /// Returns the snapped visual X if within threshold, otherwise returns the original.
    /// </summary>
    private double FindSnapPosition(double proposedVisualX, double nodeWidth, ChantTimelineNode draggedNode)
    {
        const double NodeSnapThreshold = 6.0; // Snap within 6 pixels of another node
        double contentWidth = GetContentWidth();

        // Convert visual X to absolute content position
        double proposedContentX = (proposedVisualX - TimelineLeftMargin) + (_dragStartRow * contentWidth);
        double proposedRightEdge = proposedContentX + nodeWidth;

        double? bestSnapX = null;
        double bestSnapDistance = NodeSnapThreshold + 1;

        // Check snap to previous node's right edge (snap dragged node's left edge to it)
        if (draggedNode.Previous != null)
        {
            double prevNodeRightEdge = GetNodePixelPosition(draggedNode.Previous) + GetNodePixelWidth(draggedNode.Previous);
            double distance = Math.Abs(proposedContentX - prevNodeRightEdge);
            if (distance <= NodeSnapThreshold && distance < bestSnapDistance)
            {
                bestSnapX = prevNodeRightEdge;
                bestSnapDistance = distance;
            }
        }
        else
        {
            // First node - snap to 0 (left edge)
            double distance = Math.Abs(proposedContentX);
            if (distance <= NodeSnapThreshold && distance < bestSnapDistance)
            {
                bestSnapX = 0;
                bestSnapDistance = distance;
            }
        }

        // Check snap to next node's left edge (snap dragged node's right edge to it)
        if (draggedNode.Next != null)
        {
            double nextNodeLeftEdge = GetNodePixelPosition(draggedNode.Next);
            double distance = Math.Abs(proposedRightEdge - nextNodeLeftEdge);
            if (distance <= NodeSnapThreshold && distance < bestSnapDistance)
            {
                // Snap right edge to next node's left edge
                bestSnapX = nextNodeLeftEdge - nodeWidth;
                bestSnapDistance = distance;
            }
        }

        if (bestSnapX.HasValue)
        {
            // Convert back to visual X
            double snappedVisualX = (bestSnapX.Value - (_dragStartRow * contentWidth)) + TimelineLeftMargin;
            return snappedVisualX;
        }

        return proposedVisualX;
    }

    private void OnNodeDragging(object? sender, NodeDragEventArgs e)
    {
        // Show drop indicator at potential insertion point
        if (e.Position.X >= TimelineLeftMargin)
        {
            ShowDropIndicator(e.Position.X);
        }

        // Move the control visually to follow the mouse (horizontal only, stay on same row)
        if (_draggingNode != null && _nodeControls.TryGetValue(_draggingNode.Id, out var control))
        {
            // Ensure the dragged control is always on top (in case it got reset)
            Panel.SetZIndex(control, 1000);

            // Calculate where the control should be based on mouse position
            // The control's left edge follows the mouse minus an offset
            double nodeWidth = control.Width;
            double newVisualX = e.Position.X - (nodeWidth / 2); // Center the control on the mouse

            // Clamp to valid range: can't go left of TimelineLeftMargin, can't exceed row width
            double contentWidth = GetContentWidth();
            newVisualX = Math.Max(TimelineLeftMargin, newVisualX);
            newVisualX = Math.Min(TimelineLeftMargin + contentWidth - nodeWidth, newVisualX);

            // Update the control's visual position (Y stays locked to original row)
            Canvas.SetLeft(control, newVisualX);
            Canvas.SetTop(control, _originalTop); // Keep Y locked
        }
    }

    private void OnNodeDragEnded(object? sender, NodeDragEventArgs e)
    {
        HideDropIndicator();

        if (_draggingNode == null)
        {
            StatusText.Text = "Drag ended (no node)";
            return;
        }

        // Restore visual state of dragged control
        if (_nodeControls.TryGetValue(_draggingNode.Id, out var draggedControl))
        {
            Panel.SetZIndex(draggedControl, 0);
            draggedControl.Opacity = 1.0;
        }

        double contentWidth = GetContentWidth();
        double draggedNodeWidth = GetNodePixelWidth(_draggingNode);

        // Get the visual position of the dragged control's LEFT edge
        double draggedControlLeft = Canvas.GetLeft(draggedControl) - TimelineLeftMargin;
        draggedControlLeft = Math.Max(0, Math.Min(draggedControlLeft, contentWidth));

        // Convert to absolute content position by adding the row offset
        double draggedLeftPixelX = (_dragStartRow * contentWidth) + draggedControlLeft;

        // Calculate the center of the dragged control
        double draggedCenterPixelX = draggedLeftPixelX + (draggedNodeWidth / 2);

        // Find the target node at the CENTER of the dragged control (excluding the dragged node)
        var (targetNode, offsetWithinTarget) = FindNodeAtPixelPositionExcluding(draggedCenterPixelX, _draggingNode);

        if (targetNode != null)
        {
            // The dragged node's center is over the target node
            // If the center is past the target's midpoint, insert after; otherwise insert before
            double targetPixelWidth = GetNodePixelWidth(targetNode);
            ChantTimelineNode? newPredecessor;

            if (offsetWithinTarget < targetPixelWidth / 2)
            {
                // Dragged center is in the left half of target - insert before target
                newPredecessor = targetNode.Previous;
            }
            else
            {
                // Dragged center is in the right half of target - insert after target
                newPredecessor = targetNode;
            }

            // Only move if position actually changed
            if (!ReferenceEquals(_draggingNode.Previous, newPredecessor))
            {
                RecordUndoableAction(new TimelineUndoAction
                {
                    ActionType = TimelineActionType.MoveNode,
                    Node = _draggingNode,
                    PreviousPredecessor = _dragStartPredecessor,
                    NewPredecessor = newPredecessor,
                    Description = $"Move {_draggingNode.PhraseComponent}"
                });

                Nodes.MoveAfter(_draggingNode, newPredecessor);
                StatusText.Text = $"Moved {_draggingNode.PhraseComponent}";
            }
            else
            {
                StatusText.Text = $"No movement for {_draggingNode.PhraseComponent}";
                RenderTimeline();
            }
        }
        else
        {
            // No target found - check if we should move to start or end of timeline
            // Calculate total width excluding the dragged node
            double totalWidthExcluding = 0;
            var node = Nodes.Head;
            while (node != null && !ReferenceEquals(node, _draggingNode))
            {
                totalWidthExcluding += GetNodePixelWidth(node);
                node = node.Next;
            }

            if (draggedCenterPixelX >= totalWidthExcluding)
            {
                // Moving to the end
                var lastNonDragged = Nodes.Tail;
                if (ReferenceEquals(lastNonDragged, _draggingNode))
                {
                    lastNonDragged = _draggingNode.Previous;
                }

                if (lastNonDragged != null && !ReferenceEquals(_draggingNode.Previous, lastNonDragged))
                {
                    RecordUndoableAction(new TimelineUndoAction
                    {
                        ActionType = TimelineActionType.MoveNode,
                        Node = _draggingNode,
                        PreviousPredecessor = _dragStartPredecessor,
                        NewPredecessor = lastNonDragged,
                        Description = $"Move {_draggingNode.PhraseComponent}"
                    });

                    Nodes.MoveAfter(_draggingNode, lastNonDragged);
                    StatusText.Text = $"Moved {_draggingNode.PhraseComponent} to end";
                }
                else
                {
                    RenderTimeline();
                }
            }
            else if (draggedCenterPixelX <= 0)
            {
                // Moving to the start
                if (_draggingNode.Previous != null)
                {
                    RecordUndoableAction(new TimelineUndoAction
                    {
                        ActionType = TimelineActionType.MoveNode,
                        Node = _draggingNode,
                        PreviousPredecessor = _dragStartPredecessor,
                        NewPredecessor = null,
                        Description = $"Move {_draggingNode.PhraseComponent}"
                    });

                    Nodes.MoveAfter(_draggingNode, null); // Move to front
                    StatusText.Text = $"Moved {_draggingNode.PhraseComponent} to start";
                }
                else
                {
                    RenderTimeline();
                }
            }
            else
            {
                StatusText.Text = $"No movement for {_draggingNode.PhraseComponent}";
                RenderTimeline();
            }
        }

        _draggingNode = null;
    }

    /// <summary>
    /// Snaps to nearby element edges only if within SnapThresholdPixels.
    /// Uses actual element widths for accurate snapping.
    /// Otherwise returns the original position unchanged.
    /// </summary>
    private double ApplySnapToNearbyElements(double targetX, double elementWidth)
    {
        if (Elements == null) return targetX;

        double targetRightEdge = targetX + elementWidth;
        double? snapPosition = null;
        double closestDistance = double.MaxValue;

        foreach (var element in Elements)
        {
            if (element.Id == _draggingElement?.Id)
                continue;

            // Get this element's pixel position and actual width
            double otherX = element.StartPercent;
            double otherWidth = GetElementWidth(element);
            double otherRightEdge = otherX + otherWidth;

            // Check if our left edge should snap to their right edge
            double distToRightEdge = Math.Abs(targetX - otherRightEdge);
            if (distToRightEdge <= SnapThresholdPixels && distToRightEdge < closestDistance)
            {
                closestDistance = distToRightEdge;
                snapPosition = otherRightEdge;
            }

            // Check if our right edge should snap to their left edge
            double distToLeftEdge = Math.Abs(targetRightEdge - otherX);
            if (distToLeftEdge <= SnapThresholdPixels && distToLeftEdge < closestDistance)
            {
                closestDistance = distToLeftEdge;
                snapPosition = otherX - elementWidth;
            }
        }

        // Also snap to left edge of timeline (0)
        if (targetX <= SnapThresholdPixels)
        {
            snapPosition = 0;
        }

        return snapPosition ?? targetX;
    }

    #endregion

    #region Public API

    /// <summary>
    /// Gets the current timeline structure as an ordered list of elements.
    /// </summary>
    public IReadOnlyList<TimelineElement> GetOrderedElements()
    {
        return Elements?.OrderBy(e => e.StartPercent).ToList() ?? [];
    }

    /// <summary>
    /// Clears all elements from the timeline.
    /// </summary>
    public void Clear()
    {
        Elements?.Clear();
        _timelineExtentPixels = 0; // Reset extent when clearing
        StatusText.Text = "Timeline cleared";
    }

    /// <summary>
    /// Compacts the timeline by removing gaps and resetting the extent to match actual elements.
    /// Elements are repositioned to be contiguous from position 0, using actual element widths.
    /// </summary>
    public void CompactTimeline()
    {
        if (Elements == null || Elements.Count == 0) return;

        var sorted = Elements.OrderBy(e => e.StartPercent).ToList();

        // Reposition elements contiguously using actual widths
        double currentPosition = 0;
        for (int i = 0; i < sorted.Count; i++)
        {
            sorted[i].StartPercent = currentPosition;
            currentPosition += GetElementWidth(sorted[i]);
        }

        // Reset extent to match actual content
        _timelineExtentPixels = currentPosition;

        StatusText.Text = "Timeline compacted";
        RebuildTimeline();
    }

    /// <summary>
    /// Resets the timeline extent to match the rightmost element's right edge.
    /// Uses actual element widths. Use this to shrink the 100% mark after deleting elements.
    /// </summary>
    public void ShrinkExtentToContent()
    {
        if (Elements == null || Elements.Count == 0)
        {
            _timelineExtentPixels = 0;
        }
        else
        {
            // Find rightmost right edge using actual element widths
            double maxRightEdge = 0;
            foreach (var elem in Elements)
            {
                double rightEdge = elem.StartPercent + GetElementWidth(elem);
                if (rightEdge > maxRightEdge)
                    maxRightEdge = rightEdge;
            }
            _timelineExtentPixels = maxRightEdge;
        }

        RebuildTimeline();
        StatusText.Text = "Timeline extent adjusted";
    }

    /// <summary>
    /// Loads elements into the timeline.
    /// </summary>
    public void LoadElements(IEnumerable<TimelineElement> elements)
    {
        if (Elements == null) return;

        Elements.Clear();
        foreach (var element in elements)
        {
            Elements.Add(element);
        }

        // Reset extent based on loaded elements using actual widths
        if (Elements.Count > 0)
        {
            double maxRightEdge = 0;
            foreach (var elem in Elements)
            {
                double rightEdge = elem.StartPercent + GetElementWidth(elem);
                if (rightEdge > maxRightEdge)
                    maxRightEdge = rightEdge;
            }
            _timelineExtentPixels = maxRightEdge;
        }
        else
        {
            _timelineExtentPixels = 0;
        }
    }

    #endregion

    #region Missing Handlers

    private TimelineElement? _resizingElement;
    private double _resizeOriginalWidth;
    private double _resizeOriginalPosition;
    private double _resizeOriginalRightEdge;

    private void TimelineLane_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent("PhraseComponentKind") ||
            e.Data.GetDataPresent("StructuralTextureKind") ||
            e.Data.GetDataPresent("PaletteItem") ||
            e.Data.GetDataPresent("PhraseTypeKind") ||
            e.Data.GetDataPresent("ChantLevelKind"))
        {
            e.Effects = DragDropEffects.Copy;
            ShowDropIndicator(e.GetPosition(TimelineCanvas).X);
        }
        else if (e.Data.GetDataPresent("MoraVoci"))
        {
            e.Effects = DragDropEffects.None;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void TimelineLane_Drop(object sender, DragEventArgs e)
    {
        HideDropIndicator();

        if (e.Data.GetDataPresent("PhraseComponentKind"))
        {
            var phraseComponent = (PhraseComponentKind)e.Data.GetData("PhraseComponentKind");
            var dropPosition = e.GetPosition(TimelineCanvas);
            InsertNodeAtPosition(phraseComponent, dropPosition.X);
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent("PhraseTypeKind"))
        {
            var phraseType = (PhraseTypeKind)e.Data.GetData("PhraseTypeKind");
            var dropPosition = e.GetPosition(TimelineCanvas);
            InsertPhraseTypeAtPosition(phraseType, dropPosition.X);
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent("ChantLevelKind"))
        {
            var chantKind = (ChantLevelKind)e.Data.GetData("ChantLevelKind");
            var dropPosition = e.GetPosition(TimelineCanvas);
            InsertChantUnitAtPosition(chantKind, dropPosition.X);
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent("StructuralTextureKind"))
        {
            // Legacy support
            var textureKind = (StructuralTextureKind)e.Data.GetData("StructuralTextureKind");
            var dropPosition = e.GetPosition(TimelineCanvas);
            var phraseComponent = MapLegacyTextureToPhraseComponent(textureKind);
            InsertNodeAtPosition(phraseComponent, dropPosition.X);
            e.Handled = true;
        }
        else if (e.Data.GetDataPresent("PaletteItem"))
        {
            var item = (PaletteItem)e.Data.GetData("PaletteItem");
            var dropPosition = e.GetPosition(TimelineCanvas);
            HandlePaletteItemDrop(item, dropPosition.X);
            e.Handled = true;
        }
    }

    private static PhraseComponentKind MapLegacyTextureToPhraseComponent(StructuralTextureKind textureKind) => textureKind switch
    {
        StructuralTextureKind.Melismatic => PhraseComponentKind.Elaborative,
        StructuralTextureKind.Neumatic => PhraseComponentKind.StableRecitation,
        StructuralTextureKind.Syllabic => PhraseComponentKind.StableRecitation,
        StructuralTextureKind.Recitative => PhraseComponentKind.StableRecitation,
        StructuralTextureKind.Phrase => PhraseComponentKind.Cadential,
        _ => PhraseComponentKind.StableRecitation
    };

    private void TimelineCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Clear selection when clicking on empty canvas
        DeselectAllNodes();
        // Clear legacy selection too
        foreach (var ctrl in _elementControls.Values) ctrl.IsSelected = false;
        _selectedControls.Clear();
        _selectedControl = null;
    }

    private void TimelineCanvas_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Placeholder
    }

    private void TimelineCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        // Placeholder - Palette dragging handled by PaletteItem_MouseMove
    }

    private void TimelineCanvas_MouseLeave(object sender, MouseEventArgs e)
    {
        // Placeholder
    }

    // Legacy Element Handlers
    private void OnElementClicked(object? sender, ElementClickedEventArgs e)
    {
        if (sender is TimelineStructuralElementControl control)
        {
            // Simple selection logic
            foreach (var c in _elementControls.Values) c.IsSelected = false;
            _selectedControls.Clear();

            control.IsSelected = true;
            _selectedControl = control;
            _selectedControls.Add(control);
        }
    }

    private void OnElementContextMenuRequested(object? sender, ElementClickedEventArgs e) { }
    private void OnElementDragStarted(object? sender, ElementDragEventArgs e) { _draggingElement = e.Element; }
    private void OnElementDragging(object? sender, ElementDragEventArgs e) { }
    private void OnElementDragEnded(object? sender, ElementDragEventArgs e) { _draggingElement = null; }
    private void OnMoraVociDropped(object? sender, EventArgs e) { }

    // Legacy Resize Handlers
    private void OnElementResizeStarted(object? sender, ElementResizeEventArgs e)
    {
        _resizingElement = e.Element;
        _resizeOriginalWidth = GetElementWidth(e.Element);
        _resizeOriginalPosition = e.Element.StartPercent;
        _resizeOriginalRightEdge = _resizeOriginalPosition + _resizeOriginalWidth;
    }

    private void OnElementResizing(object? sender, ElementResizeEventArgs e) { }

    private void OnElementResizeEnded(object? sender, ElementResizeEventArgs e)
    {
        if (_resizingElement == null || e.Element == null) return;

        // Minimal implementation to fix build
        _resizingElement.DurationPercent = e.Element.DurationPercent;

        RecordUndoableOperation(UndoableOperationType.Resize, _resizingElement);
        _resizingElement = null;
        RebuildTimeline();
    }

    private void ShowDropIndicator(double x)
    {
        if (_dropIndicator == null)
        {
            _dropIndicator = new Rectangle { Width = 2, Height = TimelineCanvas.ActualHeight - 8, Fill = DropIndicatorBrush };
            TimelineCanvas.Children.Add(_dropIndicator);
        }
        Canvas.SetLeft(_dropIndicator, x);
        Canvas.SetTop(_dropIndicator, 4);
        _dropIndicator.Visibility = Visibility.Visible;
    }

    private void HideDropIndicator()
    {
        if (_dropIndicator != null) _dropIndicator.Visibility = Visibility.Collapsed;
    }

    // New Node Handlers
    private void OnNodeMoraVociDropped(object? sender, EventArgs e)
    {
        if (sender is TimelineNodeControl control && control.Node != null)
        {
            control.Node.HasMoraVoci = true;
        }
    }

    private void OnNodeResizeStarted(object? sender, NodeResizeEventArgs e)
    {
        if (e.Node == null)
            return;

        _suppressRenderDuringResize = true;
        _activeResizeNode = e.Node;
        _activeResizeIsLeftEdge = e.IsLeftEdge;
        _activeResizeOriginalDuration = e.OriginalDuration;
        _activeResizeLeftNodes.Clear();
        _activeResizeLeftTotalOriginal = 0;
        _activeResizeRightNodes.Clear();
        _activeResizeRightTotalOriginal = 0;

        // Detect reprise partner so it can be excluded from proportional
        // redistribution and instead mirror the resized node's duration.
        _activeResizeReprisePartner = FindReprisePartner(e.Node);
        _activeResizeReprisePartnerOriginalDuration = _activeResizeReprisePartner?.Duration ?? 0;

        var left = e.Node.Previous;
        while (left != null)
        {
            if (!ReferenceEquals(left, _activeResizeReprisePartner))
            {
                _activeResizeLeftNodes.Add((left, left.Duration));
                _activeResizeLeftTotalOriginal += left.Duration;
            }
            left = left.Previous;
        }

        var right = e.Node.Next;
        while (right != null)
        {
            if (!ReferenceEquals(right, _activeResizeReprisePartner))
            {
                _activeResizeRightNodes.Add((right, right.Duration));
                _activeResizeRightTotalOriginal += right.Duration;
            }
            right = right.Next;
        }
    }

    private void OnNodeResizing(object? sender, NodeResizeEventArgs e)
    {
        if (_activeResizeNode == null || e.Node == null || !ReferenceEquals(_activeResizeNode, e.Node))
            return;

        const double MinDuration = 0.2;
        double requestedTarget = Math.Max(MinDuration, e.NewDuration);

        // The reprise partner (if any) mirrors the resized node's duration.
        // Its delta is the same as the resized node's delta, so the
        // redistribution pool must absorb both.
        double partnerDelta = _activeResizeReprisePartner != null
            ? requestedTarget - _activeResizeReprisePartnerOriginalDuration
            : 0;

        if (_activeResizeIsLeftEdge)
        {
            if (_activeResizeLeftNodes.Count == 0)
            {
                _activeResizeNode.Duration = requestedTarget;
                MirrorToReprisePartner(requestedTarget);
                UpdateNodeLayoutInPlace();
                return;
            }

            // Left-edge resize: preserve the target node's right edge by redistributing
            // duration across left-side nodes proportionally.
            // The total delta to absorb includes the partner's growth.
            double leftRequestedDelta = requestedTarget - _activeResizeOriginalDuration + partnerDelta;

            // Constrain positive expansion so left-side proportional scaling never
            // drops a left node below MinDuration.
            double leftMaxPositiveDelta = double.PositiveInfinity;
            if (_activeResizeLeftTotalOriginal > 0)
            {
                double maxMinRatio = 0;
                foreach (var (_, originalDuration) in _activeResizeLeftNodes)
                {
                    if (originalDuration <= 0)
                        continue;

                    double ratio = MinDuration / originalDuration;
                    if (ratio > maxMinRatio)
                        maxMinRatio = ratio;
                }

                if (maxMinRatio > 1.0)
                    maxMinRatio = 1.0;

                leftMaxPositiveDelta = _activeResizeLeftTotalOriginal * (1.0 - maxMinRatio);
            }

            double leftAppliedDelta = leftRequestedDelta;
            if (leftAppliedDelta > leftMaxPositiveDelta)
                leftAppliedDelta = leftMaxPositiveDelta;

            // When constrained, back-solve the target duration so the node
            // and its reprise partner both receive the same (clamped) value.
            double leftNewTargetDuration;
            if (_activeResizeReprisePartner != null && leftAppliedDelta < leftRequestedDelta)
            {
                // appliedDelta = (target - nodeOrig) + (target - partnerOrig)
                // => target = (appliedDelta + nodeOrig + partnerOrig) / 2
                leftNewTargetDuration = Math.Max(MinDuration,
                    (leftAppliedDelta + _activeResizeOriginalDuration + _activeResizeReprisePartnerOriginalDuration) / 2.0);
            }
            else if (_activeResizeReprisePartner != null)
            {
                leftNewTargetDuration = requestedTarget;
            }
            else
            {
                leftNewTargetDuration = Math.Max(MinDuration, _activeResizeOriginalDuration + leftAppliedDelta);
            }

            double newLeftTotal = _activeResizeLeftTotalOriginal - leftAppliedDelta;
            double leftScale = _activeResizeLeftTotalOriginal > 0
                ? newLeftTotal / _activeResizeLeftTotalOriginal
                : 1.0;

            _activeResizeNode.Duration = leftNewTargetDuration;
            MirrorToReprisePartner(leftNewTargetDuration);

            foreach (var (leftNode, originalDuration) in _activeResizeLeftNodes)
            {
                double redistributed = Math.Max(MinDuration, originalDuration * leftScale);
                leftNode.Duration = redistributed;
            }

            SyncRedistributedBookends();
            UpdateNodeLayoutInPlace();
            return;
        }

        if (_activeResizeRightNodes.Count == 0)
        {
            _activeResizeNode.Duration = requestedTarget;
            MirrorToReprisePartner(requestedTarget);
            UpdateNodeLayoutInPlace();
            return;
        }

        // Right-edge resize: preserve total extent by redistributing duration
        // across right-side nodes proportionally to their original durations.
        // Total delta includes the partner's growth.
        double requestedDelta = requestedTarget - _activeResizeOriginalDuration + partnerDelta;

        // Constrain positive expansion so proportional scaling never drops a right node below MinDuration.
        double maxPositiveDelta = double.PositiveInfinity;
        if (_activeResizeRightTotalOriginal > 0)
        {
            double maxMinRatio = 0;
            foreach (var (_, originalDuration) in _activeResizeRightNodes)
            {
                if (originalDuration <= 0)
                    continue;

                double ratio = MinDuration / originalDuration;
                if (ratio > maxMinRatio)
                    maxMinRatio = ratio;
            }

            if (maxMinRatio > 1.0)
                maxMinRatio = 1.0;

            maxPositiveDelta = _activeResizeRightTotalOriginal * (1.0 - maxMinRatio);
        }

        double appliedDelta = requestedDelta;
        if (appliedDelta > maxPositiveDelta)
            appliedDelta = maxPositiveDelta;

        // When constrained, back-solve the target duration so the node
        // and its reprise partner both receive the same (clamped) value.
        double newTargetDuration;
        if (_activeResizeReprisePartner != null && appliedDelta < requestedDelta)
        {
            // appliedDelta = (target - nodeOrig) + (target - partnerOrig)
            // => target = (appliedDelta + nodeOrig + partnerOrig) / 2
            newTargetDuration = Math.Max(MinDuration,
                (appliedDelta + _activeResizeOriginalDuration + _activeResizeReprisePartnerOriginalDuration) / 2.0);
        }
        else if (_activeResizeReprisePartner != null)
        {
            newTargetDuration = requestedTarget;
        }
        else
        {
            newTargetDuration = Math.Max(MinDuration, _activeResizeOriginalDuration + appliedDelta);
        }

        double newRightTotal = _activeResizeRightTotalOriginal - appliedDelta;
        double scale = _activeResizeRightTotalOriginal > 0
            ? newRightTotal / _activeResizeRightTotalOriginal
            : 1.0;

        _activeResizeNode.Duration = newTargetDuration;
        MirrorToReprisePartner(newTargetDuration);

        foreach (var (rightNode, originalDuration) in _activeResizeRightNodes)
        {
            double redistributed = Math.Max(MinDuration, originalDuration * scale);
            rightNode.Duration = redistributed;
        }

        SyncRedistributedBookends();
        UpdateNodeLayoutInPlace();
    }

    /// <summary>
    /// After proportional redistribution, scans all redistributed nodes (left and
    /// right lists) for bookend pairs via <see cref="FindReprisePartner"/>.  When a
    /// redistributed node's partner is found on the opposite side, the partner's
    /// duration is forced to match so bookend pairs remain identical.
    /// </summary>
    private void SyncRedistributedBookends()
    {
        // Collect all redistributed nodes into a lookup for quick membership tests.
        // We need to know whether a partner is "on the other side" and should be synced.
        var redistributed = new Dictionary<ChantTimelineNode, double>();
        foreach (var (node, _) in _activeResizeLeftNodes)
            redistributed[node] = node.Duration;
        foreach (var (node, _) in _activeResizeRightNodes)
            redistributed[node] = node.Duration;

        // Track which nodes have already been synced so we don't ping-pong.
        var synced = new HashSet<ChantTimelineNode>(ReferenceEqualityComparer.Instance);

        foreach (var (node, _) in _activeResizeLeftNodes)
        {
            if (synced.Contains(node))
                continue;

            var partner = FindReprisePartner(node);
            if (partner is null || ReferenceEquals(partner, _activeResizeNode))
                continue;

            // Partner is in the redistribution lists — force it to match.
            if (redistributed.ContainsKey(partner) && !synced.Contains(partner))
            {
                partner.Duration = node.Duration;
                synced.Add(node);
                synced.Add(partner);
            }
        }

        foreach (var (node, _) in _activeResizeRightNodes)
        {
            if (synced.Contains(node))
                continue;

            var partner = FindReprisePartner(node);
            if (partner is null || ReferenceEquals(partner, _activeResizeNode))
                continue;

            if (redistributed.ContainsKey(partner) && !synced.Contains(partner))
            {
                partner.Duration = node.Duration;
                synced.Add(node);
                synced.Add(partner);
            }
        }
    }

    /// <summary>
    /// Sets the reprise partner's duration to match the resized node (if a partner exists).
    /// </summary>
    private void MirrorToReprisePartner(double duration)
    {
        if (_activeResizeReprisePartner != null
            && Math.Abs(_activeResizeReprisePartner.Duration - duration) > 0.0001)
        {
            _activeResizeReprisePartner.Duration = duration;
        }
    }

    private void OnNodeResizeEnded(object? sender, NodeResizeEventArgs e)
    {
        _suppressRenderDuringResize = false;
        if (_activeResizeNode != null)
        {
            RecordUndoableAction(new TimelineUndoAction
            {
                ActionType = TimelineActionType.ResizeNode,
                Node = _activeResizeNode,
                PreviousDuration = _activeResizeOriginalDuration,
                NewDuration = _activeResizeNode.Duration,
                Description = $"Resize {_activeResizeNode.PhraseComponent} to {_activeResizeNode.Duration:F2}"
            });
        }

        _activeResizeNode = null;
        _activeResizeReprisePartner = null;
        _activeResizeReprisePartnerOriginalDuration = 0;
        _activeResizeLeftNodes.Clear();
        _activeResizeLeftTotalOriginal = 0;
        _activeResizeRightNodes.Clear();
        _activeResizeRightTotalOriginal = 0;

        RenderTimeline();
    }

    /// <summary>
    /// Finds the reprise/bookend partner of a <see cref="ChantUnitNode"/> in the
    /// current linked list.  Returns null when the node has no partner or is not
    /// a ChantUnitNode.
    /// <para>Detection strategy (in priority order):</para>
    /// <list type="number">
    /// <item>Stamped flags — <see cref="ChantUnitNode.IsReprise"/> /
    /// <see cref="ChantUnitNode.RepriseSourceIndex"/> set by templates or
    /// <see cref="ChantMelodyGenerator.DetectBookendReprises"/>.</item>
    /// <item>Dynamic bookend detection — if exactly one other sibling shares the
    /// same <see cref="ChantLevelKind"/>, it is the bookend partner regardless of
    /// whether flags were stamped.</item>
    /// </list>
    /// </summary>
    private ChantTimelineNode? FindReprisePartner(ChantTimelineNode node)
    {
        if (node is not ChantUnitNode unitNode)
            return null;

        var siblings = new List<ChantUnitNode>();
        var current = Nodes.Head;
        while (current != null)
        {
            if (current is ChantUnitNode cun)
                siblings.Add(cun);
            current = current.Next;
        }

        int myIndex = siblings.IndexOf(unitNode);
        if (myIndex < 0)
            return null;

        // ── 1. Stamped flags (template / DetectBookendReprises) ──────────
        if (unitNode.IsReprise && unitNode.RepriseSourceIndex >= 0
            && unitNode.RepriseSourceIndex < siblings.Count)
        {
            return siblings[unitNode.RepriseSourceIndex];
        }

        foreach (var sibling in siblings)
        {
            if (sibling.IsReprise && sibling.RepriseSourceIndex == myIndex)
                return sibling;
        }

        // ── 2. Dynamic bookend detection by ChantLevelKind ───────────────
        // If exactly one OTHER sibling shares the same kind, it's a bookend.
        var kind = unitNode.ChantLevelKind;
        ChantUnitNode? candidate = null;
        foreach (var sibling in siblings)
        {
            if (sibling == unitNode || sibling.ChantLevelKind != kind)
                continue;

            if (candidate is not null)
                return null;   // >1 match — ambiguous, no partner

            candidate = sibling;
        }

        return candidate;
    }

    /// <summary>
    /// When a <see cref="ChantUnitNode"/> is resized, finds its reprise/bookend
    /// partner (if any) and mirrors the duration so bookend structures stay
    /// synchronized.  Uses the same detection strategy as
    /// <see cref="FindReprisePartner"/>: stamped flags first, then dynamic
    /// bookend detection by <see cref="ChantLevelKind"/>.
    /// </summary>
    private void SyncReprisePartnerDuration(ChantTimelineNode resizedNode)
    {
        var partner = FindReprisePartner(resizedNode);
        if (partner is not null && Math.Abs(partner.Duration - resizedNode.Duration) > 0.0001)
            partner.Duration = resizedNode.Duration;
    }

    private void UpdateNodeLayoutInPlace()
    {
        if (Nodes == null || Nodes.Count == 0 || TimelineCanvas.ActualWidth <= 0)
            return;

        double canvasWidth = TimelineCanvas.ActualWidth;
        double totalDuration = Nodes.TotalDuration;
        double pixelsPerUnit = GetEffectivePixelsPerUnit();
        double contentWidth = canvasWidth - TimelineLeftMargin - TimelineRightMargin;
        var (absoluteStart, absoluteFraction) = _vm.GetAbsoluteTimelineFractions();

        int rowCount = _layoutMode == TimelineLayoutMode.StretchToFit
            ? 1
            : Math.Max(1, (int)Math.Ceiling((totalDuration * pixelsPerUnit) / contentWidth));
        TimelineCanvas.Height = Math.Max(NodeRowHeight, rowCount * NodeRowHeight);

        double accumulatedX = 0;
        var currentNode = Nodes.Head;

        while (currentNode != null)
        {
            if (!_nodeControls.TryGetValue(currentNode.Id, out var control))
            {
                currentNode = currentNode.Next;
                continue;
            }

            double nodePixelWidth = currentNode.Duration * pixelsPerUnit;
            double nodeAbsolutePercent = totalDuration > 0
                ? (currentNode.Duration / totalDuration) * absoluteFraction
                : 0;

            int row;
            double xWithinRow;

            if (_layoutMode == TimelineLayoutMode.StretchToFit)
            {
                row = 0;
                xWithinRow = accumulatedX;
            }
            else
            {
                row = (int)(accumulatedX / contentWidth);
                xWithinRow = accumulatedX - (row * contentWidth);

                if (xWithinRow + nodePixelWidth > contentWidth && xWithinRow > 0)
                {
                    row++;
                    xWithinRow = 0;
                    accumulatedX = row * contentWidth;
                }
            }

            control.TimelinePercentage = nodeAbsolutePercent;
            control.Width = nodePixelWidth;
            PositionNodeControl(control, row, xWithinRow + TimelineLeftMargin);

            accumulatedX += nodePixelWidth;
            currentNode = currentNode.Next;
        }

        UpdateElementCount();
    }

    #endregion
}

#region Undo/Redo Types

public enum UndoableOperationType
{
    Insert,
    Delete,
    Resize,
    Reorder,
    ModifyMoraVoci
}

public class UndoableOperationEventArgs : EventArgs
{
    public UndoableOperationType OperationType { get; }
    public TimelineElement Element { get; }
    public object? AdditionalData { get; }

    public UndoableOperationEventArgs(UndoableOperationType type, TimelineElement element, object? additionalData = null)
    {
        OperationType = type;
        Element = element;
        AdditionalData = additionalData;
    }
}

#endregion

/// <summary>
/// Template selector for palette items that can be either individual items or groups.
/// </summary>
public class PaletteItemTemplateSelector : DataTemplateSelector
{
    /// <summary>
    /// Template for individual palette items (ChantLevelPaletteItem, PhraseTypePaletteItemViewModel).
    /// </summary>
    public DataTemplate? ItemTemplate { get; set; }

    /// <summary>
    /// Template for grouped palette items (PhraseTypePaletteGroup).
    /// </summary>
    public DataTemplate? GroupTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container)
    {
        return item switch
        {
            PhraseTypePaletteGroup => GroupTemplate,
            _ => ItemTemplate
        };
    }
}
