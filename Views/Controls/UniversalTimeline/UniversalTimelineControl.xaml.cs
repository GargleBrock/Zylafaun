using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zylafaun.Views.Controls.UniversalTimeline;

/// <summary>
/// The universal timeline: an always-contiguous sequence of typed units tiling a
/// bounded domain. Fixed height (set by the host); MinWidth grows with the unit
/// count so a horizontal ScrollViewer keeps every unit legible.
///
/// Interaction grammar:
/// - Plain body drag: the unit and everything on the side it moves toward compress;
///   the opposite side expands.
/// - Shift + body drag: the unit keeps its size and translates.
/// - Edge drag: the grabbed edge moves, the opposite edge stays; units beyond the
///   grabbed edge absorb the change.
/// - Click selects; Delete removes the selection (neighbors absorb the span).
/// - Double-click raises <see cref="UnitActivated"/> (the host opens the unit's dialog).
/// - Dragging a prototype in (DataObject format <see cref="DragDataFormat"/>) opens a
///   small transient gap at the nearest unit boundary; dropping inserts there.
/// </summary>
public partial class UniversalTimelineControl : UserControl
{
    /// <summary>DataObject format for dropping a new unit in. The data is a
    /// <see cref="TimelineUnit"/> prototype; the drop inserts a clone.</summary>
    public const string DragDataFormat = "Zylafaun.UniversalTimeline.UnitPrototype";

    private const double MinUnitPixels = 42.0;   // legibility floor per unit
    private const double EdgeGrabPixels = 6.0;
    private const double DragThresholdPixels = 3.0;
    private const double InsertGapPixels = 22.0; // transient insertion gap
    private const double ChipBorderPixels = 1.0; // 1px per unit → a 2px seam where two join
    private const double CaptionBandPixels = 12.0; // strip above the chips for length captions

    /// <summary>Scroll-wheel symmetric resize: share of the whole domain per notch.</summary>
    private const double WheelResizeFractionPerNotch = 0.02;

    private static readonly SolidColorBrush ChipBrush = new(Colors.Black);
    private static readonly SolidColorBrush LabelBrush = new(Color.FromRgb(0xCC, 0xCC, 0xCC));
    private static readonly SolidColorBrush GapBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));

    // Border states: light gray at rest (matching the palette buttons), the teal
    // highlight while dragging or selected, yellow when double-clicked (dialog open).
    private static readonly SolidColorBrush RestBorderBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush HighlightBorderBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush ActivatedBorderBrush = new(Colors.Yellow);

    static UniversalTimelineControl()
    {
        ChipBrush.Freeze();
        LabelBrush.Freeze();
        GapBrush.Freeze();
        RestBorderBrush.Freeze();
        HighlightBorderBrush.Freeze();
        ActivatedBorderBrush.Freeze();
    }

    /// <summary>The units, in temporal order. Mutate freely; the control re-renders.</summary>
    public ObservableCollection<TimelineUnit> Units { get; } = [];

    /// <summary>Raised after any structural edit (drag, insert, delete).</summary>
    public event EventHandler? StructureChanged;

    /// <summary>Raised on double-click; the host opens the unit's parameter dialog.</summary>
    public event EventHandler<TimelineUnit>? UnitActivated;

    /// <summary>Raised when the selection changes (null = nothing selected).</summary>
    public event EventHandler<TimelineUnit?>? SelectionChanged;

    /// <summary>Text shown, centred, in the empty-state placeholder box while no unit
    /// has been added yet. The host supplies the wording.</summary>
    public string EmptyPlaceholderText
    {
        get => EmptyPlaceholderLabel.Text;
        set => EmptyPlaceholderLabel.Text = value;
    }

    private readonly List<Border> _chips = [];
    // One label per unit BOUNDARY (count + 1): the time-domain percentages read
    // cumulatively — 0 at the domain's left edge, each boundary's running total,
    // 100 at the right edge — each boundary printed once (user, 2026-07-08).
    private readonly List<TextBlock> _boundaryLabels = [];
    private TimelineUnit? _selectedUnit;

    // The double-clicked unit whose dialog is open: bordered yellow until the host
    // calls ClearActivated() or the user selects/drags elsewhere.
    private TimelineUnit? _activatedUnit;

    // Drag state
    private enum DragMode { None, Body, LeftEdge, RightEdge }
    private DragMode _dragMode = DragMode.None;
    private int _dragIndex = -1;
    private bool _dragIsShift;
    private bool _dragMoved;
    private double _dragStartX;
    private double[] _dragStartWeights = [];

    // Transient insertion gap (drag-time affordance only, never persistent)
    private int? _insertBoundary;
    private Rectangle? _gapIndicator;

    public UniversalTimelineControl()
    {
        InitializeComponent();
        Units.CollectionChanged += OnUnitsChanged;
        SizeChanged += (_, _) => Relayout();
        KeyDown += OnKeyDown;
        MouseWheel += OnMouseWheel;
        // Start in the empty state so the placeholder box shows before the first unit.
        // Inset it below the caption band so it occupies the exact rectangle the first
        // chip will fill — adding the first unit changes only content, not size or place.
        EmptyPlaceholder.Margin = new Thickness(0, CaptionBandPixels, 0, 0);
        EmptyPlaceholder.Visibility = Visibility.Visible;
    }

    public TimelineUnit? SelectedUnit
    {
        get => _selectedUnit;
        private set
        {
            if (ReferenceEquals(_selectedUnit, value)) return;
            _selectedUnit = value;
            SelectionChanged?.Invoke(this, value);
            RestyleChips();
        }
    }

    private void OnUnitsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_selectedUnit != null && !Units.Contains(_selectedUnit))
            SelectedUnit = null;
        if (_activatedUnit != null && !Units.Contains(_activatedUnit))
            _activatedUnit = null;
        MinWidth = Units.Count * MinUnitPixels;
        Rebuild();
    }

    /// <summary>
    /// Clears the yellow double-clicked (dialog-open) border state; the host calls
    /// this when the unit's dialog closes.
    /// </summary>
    public void ClearActivated()
    {
        _activatedUnit = null;
        RestyleChips();
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Rendering
    // ═══════════════════════════════════════════════════════════════════════

    private void Rebuild()
    {
        // Empty state shows the light-gray placeholder box; any unit hides it.
        EmptyPlaceholder.Visibility = Units.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        TrackCanvas.Children.Clear();
        _chips.Clear();
        _boundaryLabels.Clear();
        _gapIndicator = null;

        foreach (var unit in Units)
        {
            var chip = MakeChip(unit);
            _chips.Add(chip);
            TrackCanvas.Children.Add(chip);
        }

        // Boundary percentage labels: one per unit boundary, so 0 · 50 · 100 for
        // two equal units — shared boundaries printed once.
        for (int b = 0; b <= Units.Count && Units.Count > 0; b++)
        {
            var label = new TextBlock
            {
                FontSize = 8,
                Foreground = LabelBrush,
                IsHitTestVisible = false,
            };
            _boundaryLabels.Add(label);
            TrackCanvas.Children.Add(label);
        }
        Relayout();
    }

    private Border MakeChip(TimelineUnit unit)
    {
        var grid = new Grid();
        if (unit.Image is DrawingImage drawingImage)
        {
            // The drawing tiles across the unit's span at (near-)natural proportions:
            // the repetition count is the nearest whole number of natural-width tiles,
            // and all tiles squeeze or stretch uniformly to fit the span exactly.
            // Relayout sets the brush's Viewport whenever the chip's size changes.
            var textureRect = new Rectangle
            {
                Fill = new DrawingBrush(drawingImage.Drawing)
                {
                    TileMode = TileMode.Tile,
                    Stretch = Stretch.Fill,
                    ViewportUnits = BrushMappingMode.Absolute,
                },
                IsHitTestVisible = false,
            };
            RenderOptions.SetBitmapScalingMode(textureRect, BitmapScalingMode.HighQuality);
            grid.Children.Add(textureRect);
        }
        else
        {
            // Image-less unit (a future non-texture consumer): show the label.
            grid.Children.Add(new TextBlock
            {
                Text = unit.Label,
                FontSize = 10,
                Foreground = LabelBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(2),
                TextTrimming = TextTrimming.CharacterEllipsis,
                IsHitTestVisible = false,
            });
        }

        var chip = new Border
        {
            Background = ChipBrush,
            BorderThickness = new Thickness(ChipBorderPixels),
            BorderBrush = BorderBrushFor(unit),
            SnapsToDevicePixels = true,
            Child = grid,
            Tag = unit,
            ToolTip = unit.HelpParts is null ? unit.Label : null,
        };
        if (unit.HelpParts is { } parts)
        {
            Zylafaun.Views.Help.HelpCard.SetTitle(chip, unit.Label);
            Zylafaun.Views.Help.HelpCard.SetParts(chip, parts);
        }
        chip.MouseLeftButtonDown += Chip_MouseLeftButtonDown;
        chip.MouseMove += Chip_MouseMove;
        chip.MouseLeftButtonUp += Chip_MouseLeftButtonUp;
        return chip;
    }

    /// <summary>
    /// The horizontal domain the chips tile. Until the units' summed NATURAL
    /// widths (each texture at its drawn proportion for the chip height) fill the
    /// canvas, the domain is that summed width, CENTERED — a lone texture shows
    /// as one texture width in the middle, not tiled across the whole expanse.
    /// Once the natural widths overflow the canvas, the domain is the full canvas
    /// width and the squeeze-fill takes over (user, 2026-07-08). Weights always
    /// redistribute within whichever domain is current, so drag-resizing works
    /// the same in both phases.
    /// </summary>
    private (double OffsetX, double Width) DomainMetrics(double canvasWidth, double canvasHeight)
    {
        double chipHeight = Math.Max(1, canvasHeight - CaptionBandPixels);
        double naturalTotal = 0;
        foreach (var chip in _chips)
            naturalTotal += NaturalChipWidth(chip, chipHeight);
        double width = Math.Min(canvasWidth, naturalTotal);
        return (Math.Max(0, (canvasWidth - width) / 2), width);
    }

    /// <summary>One texture width: the chip's drawing at natural proportion for
    /// this chip height (plus borders); image-less units use the legibility floor.</summary>
    private static double NaturalChipWidth(Border chip, double chipHeight)
    {
        double innerHeight = Math.Max(1, chipHeight - 2 * ChipBorderPixels);
        if (chip.Child is Grid grid && grid.Children.Count > 0
            && grid.Children[0] is Rectangle rectangle
            && rectangle.Fill is DrawingBrush brush
            && brush.Drawing is { } drawing
            && drawing.Bounds is { Width: > 0, Height: > 0 } bounds)
        {
            return innerHeight * (bounds.Width / bounds.Height) + 2 * ChipBorderPixels;
        }
        return MinUnitPixels;
    }

    /// <summary>Repositions the chips from the current weights without recreating them.</summary>
    private void Relayout()
    {
        double width = TrackCanvas.ActualWidth;
        double height = TrackCanvas.ActualHeight;
        if (width <= 0 || height <= 0 || _chips.Count == 0)
        {
            if (_gapIndicator != null) { TrackCanvas.Children.Remove(_gapIndicator); _gapIndicator = null; }
            return;
        }

        double total = 0;
        foreach (var u in Units) total += u.Weight;
        if (total <= 0) return;

        var (offsetX, domainWidth) = DomainMetrics(width, height);
        bool gapOpen = _insertBoundary.HasValue;
        double usable = gapOpen ? Math.Max(0, domainWidth - InsertGapPixels) : domainWidth;

        double x = offsetX;
        double cumulativeWeight = 0;
        for (int i = 0; i < _chips.Count; i++)
        {
            if (gapOpen && _insertBoundary!.Value == i)
                x += InsertGapPixels;

            PlaceBoundaryLabel(i, cumulativeWeight / total * 100.0, x, offsetX, domainWidth);

            double w = Units[i].Weight / total * usable;
            var chip = _chips[i];
            Canvas.SetLeft(chip, x);
            Canvas.SetTop(chip, CaptionBandPixels);
            chip.Width = Math.Max(1, w);
            chip.Height = Math.Max(1, height - CaptionBandPixels);
            UpdateChipTiling(chip);

            x += w;
            cumulativeWeight += Units[i].Weight;
        }

        // The closing boundary: always reads 100 at the domain's right edge.
        PlaceBoundaryLabel(_chips.Count, 100.0, x, offsetX, domainWidth);

        UpdateGapIndicator(height, offsetX, usable, total);
    }

    /// <summary>
    /// Places one cumulative-percentage boundary label: the opening boundary (0)
    /// left-aligns on the domain's left edge, the closing one (100) right-aligns
    /// on its right edge, and interior boundaries center on their seam.
    /// </summary>
    private void PlaceBoundaryLabel(int boundary, double percent, double x,
        double offsetX, double domainWidth)
    {
        if (boundary >= _boundaryLabels.Count) return;
        var label = _boundaryLabels[boundary];
        label.Text = $"{percent:0.#}";
        label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));

        double left =
            boundary == 0 ? offsetX
            : boundary == _boundaryLabels.Count - 1 ? offsetX + domainWidth - label.DesiredSize.Width
            : x - label.DesiredSize.Width / 2;
        Canvas.SetLeft(label, left);
        Canvas.SetTop(label, 0);
    }

    /// <summary>
    /// Retiles a chip's drawing for its current size: as many natural-proportion
    /// repetitions as fit best (nearest whole number — 5.7 natural widths become
    /// six squeezed tiles, 5.4 become five stretched ones), all deformed uniformly
    /// so the row fills the span exactly.
    /// </summary>
    private static void UpdateChipTiling(Border chip)
    {
        if (chip.Child is not Grid grid
            || grid.Children.Count == 0
            || grid.Children[0] is not Rectangle rectangle
            || rectangle.Fill is not DrawingBrush brush
            || brush.Drawing == null) return;

        double innerWidth = Math.Max(1, chip.Width - 2 * ChipBorderPixels);
        double innerHeight = Math.Max(1, chip.Height - 2 * ChipBorderPixels);

        var bounds = brush.Drawing.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        double naturalTileWidth = innerHeight * (bounds.Width / bounds.Height);
        int repetitions = Math.Max(1,
            (int)Math.Round(innerWidth / naturalTileWidth, MidpointRounding.AwayFromZero));
        brush.Viewport = new Rect(0, 0, innerWidth / repetitions, innerHeight);
    }

    private void UpdateGapIndicator(double height, double offsetX, double usable, double total)
    {
        if (!_insertBoundary.HasValue)
        {
            if (_gapIndicator != null) { TrackCanvas.Children.Remove(_gapIndicator); _gapIndicator = null; }
            return;
        }

        if (_gapIndicator == null)
        {
            _gapIndicator = new Rectangle { Fill = GapBrush, Width = 3, IsHitTestVisible = false };
            TrackCanvas.Children.Add(_gapIndicator);
        }

        double x = offsetX;
        for (int i = 0; i < _insertBoundary.Value && i < Units.Count; i++)
            x += Units[i].Weight / total * usable;

        Canvas.SetLeft(_gapIndicator,
            Math.Min(x + (InsertGapPixels - 3) / 2, offsetX + usable + InsertGapPixels - 3));
        Canvas.SetTop(_gapIndicator, CaptionBandPixels + 2);
        _gapIndicator.Height = Math.Max(0, height - CaptionBandPixels - 4);
    }

    private void RestyleChips()
    {
        foreach (var chip in _chips)
        {
            if (chip.Tag is TimelineUnit unit)
                chip.BorderBrush = BorderBrushFor(unit);
        }
    }

    private Brush BorderBrushFor(TimelineUnit unit)
    {
        if (ReferenceEquals(unit, _activatedUnit)) return ActivatedBorderBrush;
        if (ReferenceEquals(unit, _selectedUnit)) return HighlightBorderBrush;
        return RestBorderBrush;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Drag grammar
    // ═══════════════════════════════════════════════════════════════════════

    private void Chip_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border chip || chip.Tag is not TimelineUnit unit) return;
        int index = Units.IndexOf(unit);
        if (index < 0) return;

        if (e.ClickCount == 2)
        {
            // Double-click: yellow border while the unit's dialog is open.
            _activatedUnit = unit;
            SelectedUnit = unit;
            RestyleChips();
            UnitActivated?.Invoke(this, unit);
            e.Handled = true;
            return;
        }

        double xInChip = e.GetPosition(chip).X;
        // The domain's outermost edges are fixed bounds: no edge drag there.
        if (xInChip <= EdgeGrabPixels && index > 0)
            _dragMode = DragMode.LeftEdge;
        else if (xInChip >= chip.ActualWidth - EdgeGrabPixels && index < Units.Count - 1)
            _dragMode = DragMode.RightEdge;
        else
            _dragMode = DragMode.Body;

        _dragIndex = index;
        _dragIsShift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
        _dragMoved = false;
        _dragStartX = e.GetPosition(TrackCanvas).X;
        _dragStartWeights = new double[Units.Count];
        for (int i = 0; i < Units.Count; i++) _dragStartWeights[i] = Units[i].Weight;

        chip.CaptureMouse();
        e.Handled = true;
    }

    private void Chip_MouseMove(object sender, MouseEventArgs e)
    {
        if (sender is not Border chip) return;

        if (_dragMode == DragMode.None || !chip.IsMouseCaptured)
        {
            UpdateHoverCursor(chip, e);
            return;
        }

        double x = e.GetPosition(TrackCanvas).X;
        double dxPixels = x - _dragStartX;
        if (!_dragMoved && Math.Abs(dxPixels) < DragThresholdPixels) return;
        if (!_dragMoved)
        {
            // A real drag has begun: highlight the dragged unit for its duration.
            // Dragging is not selecting — the border returns to gray on release.
            _dragMoved = true;
            _activatedUnit = null;
            SelectedUnit = null;
            RestyleChips();
            chip.BorderBrush = HighlightBorderBrush;
        }

        // Drag deltas are fractions of the current DOMAIN (the centered
        // natural-width group before the strip fills, the full canvas after),
        // so a pixel of hand movement means the same share in both phases.
        var (_, domainWidth) = DomainMetrics(TrackCanvas.ActualWidth, TrackCanvas.ActualHeight);
        if (domainWidth <= 0) return;
        double delta = dxPixels / domainWidth;

        // Re-apply the whole cumulative delta to the pressed-time snapshot each
        // move, so clamping never accumulates drift across move events.
        var working = (double[])_dragStartWeights.Clone();
        bool changed = _dragMode switch
        {
            DragMode.Body when _dragIsShift => TimelineRedistribution.ShiftDrag(working, _dragIndex, delta),
            DragMode.Body => TimelineRedistribution.PlainDrag(working, _dragIndex, delta),
            DragMode.LeftEdge => TimelineRedistribution.EdgeDrag(working, _dragIndex, leftEdge: true, delta),
            DragMode.RightEdge => TimelineRedistribution.EdgeDrag(working, _dragIndex, leftEdge: false, delta),
            _ => false,
        };
        if (!changed && !_dragMoved) return;

        for (int i = 0; i < Units.Count && i < working.Length; i++)
            Units[i].Weight = working[i];
        Relayout();
    }

    private void UpdateHoverCursor(Border chip, MouseEventArgs e)
    {
        if (chip.Tag is not TimelineUnit unit) return;
        int index = Units.IndexOf(unit);
        double xInChip = e.GetPosition(chip).X;
        bool nearLeft = xInChip <= EdgeGrabPixels && index > 0;
        bool nearRight = xInChip >= chip.ActualWidth - EdgeGrabPixels && index < Units.Count - 1;
        chip.Cursor = nearLeft || nearRight ? Cursors.SizeWE : Cursors.Hand;
    }

    private void Chip_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border chip) return;
        bool wasDragging = _dragMode != DragMode.None && chip.IsMouseCaptured;
        bool moved = _dragMoved;

        chip.ReleaseMouseCapture();
        _dragMode = DragMode.None;
        _dragIndex = -1;
        _dragMoved = false;

        if (!wasDragging) return;

        if (moved)
        {
            // Drag over: the transient highlight reverts (nothing is selected).
            RestyleChips();
            StructureChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (chip.Tag is TimelineUnit unit)
        {
            // Click-and-release: select. The highlight persists so the unit can be
            // manipulated (edge stretch, scroll-wheel symmetric resize).
            _activatedUnit = null;
            SelectedUnit = unit;
            RestyleChips();
            Focus();
        }
        e.Handled = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Selected-unit manipulations: Delete, scroll-wheel symmetric resize
    // ═══════════════════════════════════════════════════════════════════════

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete || _selectedUnit == null) return;
        Units.Remove(_selectedUnit); // neighbors absorb the span via normalization
        StructureChanged?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    /// <summary>
    /// Scroll wheel over the timeline resizes the SELECTED unit symmetrically about
    /// its center: both edges move outward (up) or inward (down), the neighbors on
    /// each side absorbing half the change.
    /// </summary>
    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_selectedUnit == null) return;
        int index = Units.IndexOf(_selectedUnit);
        if (index < 0) return;

        double delta = e.Delta / 120.0 * WheelResizeFractionPerNotch;
        var working = new double[Units.Count];
        for (int i = 0; i < Units.Count; i++) working[i] = Units[i].Weight;

        if (TimelineRedistribution.SymmetricResize(working, index, delta))
        {
            for (int i = 0; i < Units.Count; i++) Units[i].Weight = working[i];
            Relayout();
            StructureChanged?.Invoke(this, EventArgs.Empty);
        }
        e.Handled = true;
    }

    // ═══════════════════════════════════════════════════════════════════════
    // Insertion by drag-in (transient gap at the nearest boundary)
    // ═══════════════════════════════════════════════════════════════════════

    private void TrackCanvas_DragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DragDataFormat))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        e.Effects = DragDropEffects.Copy;
        int boundary = NearestBoundary(e.GetPosition(TrackCanvas).X);
        if (_insertBoundary != boundary)
        {
            _insertBoundary = boundary;
            Relayout();
        }
        e.Handled = true;
    }

    private void TrackCanvas_DragLeave(object sender, DragEventArgs e)
    {
        // Opening the gap reflows the chips; when one lands under the pointer WPF raises a
        // DragLeave on the canvas even though the pointer never left it. Collapsing the gap
        // there would reflow again and re-enter — the "frantic open/close" flicker. Only
        // collapse when the pointer has genuinely left the track's bounds.
        var p = e.GetPosition(TrackCanvas);
        if (p.X >= 0 && p.Y >= 0 && p.X <= TrackCanvas.ActualWidth && p.Y <= TrackCanvas.ActualHeight)
            return;

        _insertBoundary = null;
        Relayout();
    }

    private void TrackCanvas_Drop(object sender, DragEventArgs e)
    {
        int? boundary = _insertBoundary;
        _insertBoundary = null;

        if (e.Data.GetData(DragDataFormat) is not TimelineUnit prototype)
        {
            Relayout();
            return;
        }

        var unit = prototype.Clone();
        var weights = new double[Units.Count];
        for (int i = 0; i < Units.Count; i++) weights[i] = Units[i].Weight;
        unit.Weight = TimelineRedistribution.DefaultInsertWeight(weights);

        int index = Math.Clamp(boundary ?? Units.Count, 0, Units.Count);
        Units.Insert(index, unit);
        SelectedUnit = unit;
        StructureChanged?.Invoke(this, EventArgs.Empty);
        e.Handled = true;
    }

    /// <summary>
    /// The unit boundary (0..Count) nearest to pixel <paramref name="x"/>,
    /// computed over the gap-free layout.
    /// </summary>
    private int NearestBoundary(double x)
    {
        if (TrackCanvas.ActualWidth <= 0 || Units.Count == 0) return Units.Count;

        double total = 0;
        foreach (var u in Units) total += u.Weight;
        if (total <= 0) return Units.Count;

        var (offsetX, domainWidth) = DomainMetrics(TrackCanvas.ActualWidth, TrackCanvas.ActualHeight);

        int best = 0;
        double bestDistance = double.MaxValue;
        double cursor = offsetX;
        for (int b = 0; b <= Units.Count; b++)
        {
            double distance = Math.Abs(x - cursor);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = b;
            }
            if (b < Units.Count) cursor += Units[b].Weight / total * domainWidth;
        }
        return best;
    }
}
