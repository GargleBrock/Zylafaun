using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// A structural composition interface for extended Gregorian chant works.
/// Allows assembling, ordering, and proportionally shaping chant texture elements
/// on a horizontal timeline representing approximate relative time (0-100%).
/// </summary>
public partial class StructuralTimelineControl : UserControl
{
    private static readonly SolidColorBrush RulerTextBrush = new(Color.FromRgb(0x88, 0x88, 0x88));
    private static readonly SolidColorBrush RulerTickBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush DropIndicatorBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush GapHighlightBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4)); // Standard highlight color

    private readonly Dictionary<Guid, TimelineStructuralElementControl> _elementControls = [];
    private TimelineStructuralElementControl? _selectedControl;
    private Rectangle? _dropIndicator;
    private Line? _gapHighlight;
    private Line? _gapHighlightSecondary;

    // Drag state
    private TimelineElement? _draggingElement;

    // Gap detection state
    private const double GapDetectionThreshold = 4.0; // Pixels from element edge to detect gap
    private (double start, double end, int row)? _currentGap;

    // Timeline extent - tracks the 100% mark position independently of element positions
    // This prevents the 100% mark from snapping back when elements are deleted
    private double _timelineExtentPixels = 0;

    static StructuralTimelineControl()
    {
        RulerTextBrush.Freeze();
        RulerTickBrush.Freeze();
        DropIndicatorBrush.Freeze();
        GapHighlightBrush.Freeze();
    }

    public StructuralTimelineControl()
    {
        InitializeComponent();
        Elements = [];
        Elements.CollectionChanged += OnElementsCollectionChanged;

        // Wire up click events for palette items to append elements
        // These are wired directly (not in Loaded) to avoid duplicate handlers
        MelismaticPaletteItem.Clicked += (_, _) => AppendElement(StructuralTextureKind.Melismatic);
        NeumaticPaletteItem.Clicked += (_, _) => AppendElement(StructuralTextureKind.Neumatic);
        SyllabicPaletteItem.Clicked += (_, _) => AppendElement(StructuralTextureKind.Syllabic);
        RecitativePaletteItem.Clicked += (_, _) => AppendElement(StructuralTextureKind.Recitative);
        PhrasePaletteItem.Clicked += (_, _) => AppendElement(StructuralTextureKind.Phrase);

        // Wire up mouse events for gap detection
        TimelineCanvas.MouseMove += TimelineCanvas_MouseMove;
        TimelineCanvas.MouseLeave += TimelineCanvas_MouseLeave;
    }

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
        RebuildTimeline();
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
        ElementCountText.Text = count == 1 ? "1 element" : $"{count} elements";
    }

    #endregion

    #region Drag-Drop from Palette

    private void TimelineLane_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent("StructuralTextureKind"))
        {
            e.Effects = DragDropEffects.Copy;
            ShowDropIndicator(e.GetPosition(TimelineCanvas).X);
        }
        else if (e.Data.GetDataPresent("MoraVoci"))
        {
            // Mora Voci can only be dropped on elements, not empty space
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

        if (e.Data.GetDataPresent("StructuralTextureKind"))
        {
            var textureKind = (StructuralTextureKind)e.Data.GetData("StructuralTextureKind");
            var dropPosition = e.GetPosition(TimelineCanvas);
            InsertElementAtPosition(textureKind, dropPosition.X, dropPosition.Y);
            e.Handled = true;
        }
    }

    private void ShowDropIndicator(double x)
    {
        if (_dropIndicator == null)
        {
            _dropIndicator = new Rectangle
            {
                Width = 2,
                Height = TimelineCanvas.ActualHeight - 8,
                Fill = DropIndicatorBrush
            };
            TimelineCanvas.Children.Add(_dropIndicator);
        }

        Canvas.SetLeft(_dropIndicator, x);
        Canvas.SetTop(_dropIndicator, 4);
        _dropIndicator.Visibility = Visibility.Visible;
    }

    private void HideDropIndicator()
    {
        if (_dropIndicator != null)
        {
            _dropIndicator.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>
    /// Inserts an element at a specific position, accounting for which row the drop occurred on.
    /// If dropped on/near an existing element, inserts to the left or right of that element
    /// based on which side of the element's center the drop occurred, and shifts other elements.
    /// </summary>
    private void InsertElementAtPosition(StructuralTextureKind textureKind, double pixelX, double pixelY)
    {
        if (Elements == null) return;

        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) return;

        const double DefaultWidth = 63.0; // Default element width for new elements

        // Determine which row was dropped on based on Y position
        int dropRow = (int)(pixelY / RowHeight);
        dropRow = Math.Max(0, dropRow); // Ensure non-negative

        // Calculate row width for converting visual position to absolute position
        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultWidth));
        double rowWidth = elementsPerRow * DefaultWidth;

        // Convert visual X position to absolute position by adding row offset
        double dropAbsoluteX = (dropRow * rowWidth) + Math.Max(0, pixelX);

        // Check if drop position overlaps with an existing element
        TimelineElement? overlappedElement = null;
        foreach (var element in Elements)
        {
            double elemLeft = element.StartPercent;
            double elemWidth = GetElementWidth(element);
            double elemRight = elemLeft + elemWidth;

            // Check if drop X falls within this element's bounds
            if (dropAbsoluteX >= elemLeft && dropAbsoluteX < elemRight)
            {
                overlappedElement = element;
                break;
            }
        }

        double insertPosition;

        if (overlappedElement != null)
        {
            // Dropped on an existing element - determine left or right based on center
            double elemWidth = GetElementWidth(overlappedElement);
            double elemCenter = overlappedElement.StartPercent + (elemWidth / 2.0);

            if (dropAbsoluteX < elemCenter)
            {
                // Insert to the LEFT of this element
                insertPosition = overlappedElement.StartPercent;

                // Shift this element and all elements at or after this position to the right
                ShiftElementsRight(insertPosition, DefaultWidth);
            }
            else
            {
                // Insert to the RIGHT of this element
                insertPosition = overlappedElement.StartPercent + elemWidth;

                // Shift all elements at or after the insert position to the right
                ShiftElementsRight(insertPosition, DefaultWidth);
            }
        }
        else
        {
            // No direct overlap - dropping into a gap or empty space
            // Find the left neighbor (element whose right edge is closest to but before the drop position)
            TimelineElement? leftNeighbor = null;
            double leftNeighborRightEdge = 0;

            foreach (var element in Elements)
            {
                double elemRight = element.StartPercent + GetElementWidth(element);
                if (elemRight <= dropAbsoluteX && elemRight > leftNeighborRightEdge)
                {
                    leftNeighbor = element;
                    leftNeighborRightEdge = elemRight;
                }
            }

            // Snap to the right edge of the left neighbor (or 0 if no left neighbor)
            insertPosition = leftNeighbor != null ? leftNeighborRightEdge : 0;

            if (leftNeighbor != null)
            {
                double gapFromLeft = dropAbsoluteX - leftNeighborRightEdge;
                if (gapFromLeft > GapDetectionThreshold)
                {
                    insertPosition = dropAbsoluteX;
                }
            }

            // If there's no left neighbor but drop position is > 0, use the drop position
            // (allows creating gaps intentionally at the start)
            if (leftNeighbor == null && dropAbsoluteX > DefaultWidth)
            {
                insertPosition = dropAbsoluteX;
            }

            // Find the right neighbor (first element that starts after the insert position)
            // and shift it (and all after) to be contiguous with the new element's right edge
            double newElementRightEdge = insertPosition + DefaultWidth;

            // Find the first element that would need to be shifted
            TimelineElement? rightNeighbor = null;
            foreach (var element in Elements.OrderBy(e => e.StartPercent))
            {
                if (element.StartPercent >= insertPosition)
                {
                    rightNeighbor = element;
                    break;
                }
            }

            if (rightNeighbor != null)
            {
                // Calculate exactly how much to shift so the right neighbor becomes contiguous
                // with the new element's right edge
                double shiftAmount = newElementRightEdge - rightNeighbor.StartPercent;

                // Only shift if the right neighbor would overlap or has a gap
                if (shiftAmount > 0 || (rightNeighbor.StartPercent - newElementRightEdge) <= GapDetectionThreshold)
                {
                    // If there's a gap, we want to close it (shift amount would be negative)
                    // If there's overlap, we want to push right (shift amount is positive)
                    // We always want the right neighbor to start at newElementRightEdge
                    foreach (var elemToShift in Elements)
                    {
                        if (elemToShift.StartPercent >= rightNeighbor.StartPercent)
                        {
                            elemToShift.StartPercent += shiftAmount;
                        }
                    }
                }
            }
        }

        // New elements get default width stored in DurationPercent
        var newElement = new TimelineElement(textureKind, insertPosition, DefaultWidth);

        // Record for undo
        RecordUndoableOperation(UndoableOperationType.Insert, newElement);

        Elements.Add(newElement);
        StatusText.Text = $"Inserted {textureKind}";
    }

    /// <summary>
    /// Shifts all elements at or after the given position to the right by the specified amount.
    /// This preserves gaps - only elements at or past the threshold are moved.
    /// </summary>
    private void ShiftElementsRight(double fromPosition, double shiftAmount)
    {
        if (Elements == null) return;

        foreach (var element in Elements)
        {
            if (element.StartPercent >= fromPosition)
            {
                element.StartPercent += shiftAmount;
            }
        }
    }

    /// <summary>
    /// Appends a new element contiguous with the rightmost element's right edge.
    /// Uses actual element widths (not just default 63px).
    /// If the timeline is empty, starts at pixel 0.
    /// </summary>
    private void AppendElement(StructuralTextureKind textureKind)
    {
        if (Elements == null) return;

        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) return;

        const double DefaultWidth = 63.0;
        double elementWidthPercent = (DefaultWidth / canvasWidth) * 100.0;

        // Find the pixel position after the rightmost element's right edge
        double nextPixelPosition = 0;
        if (Elements.Count > 0)
        {
            // Find the rightmost right edge using actual element widths
            double maxRightEdge = 0;
            foreach (var elem in Elements)
            {
                double rightEdge = elem.StartPercent + GetElementWidth(elem);
                if (rightEdge > maxRightEdge)
                    maxRightEdge = rightEdge;
            }
            nextPixelPosition = maxRightEdge;
        }

        var newElement = new TimelineElement(textureKind, nextPixelPosition, DefaultWidth);

        // Record for undo
        RecordUndoableOperation(UndoableOperationType.Insert, newElement);


        Elements.Add(newElement);
        StatusText.Text = $"Appended {textureKind}";
    }

    /// <summary>
    /// Finds a snap position for a new element. Snaps to nearby elements if within threshold.
    /// If equidistant to left and right, snaps left.
    /// Always clamps result to valid timeline bounds (0% to 100%).
    /// </summary>
    private double FindSnapPosition(double targetPercent, double elementWidthPercent, double snapThresholdPercent)
    {
        // First clamp the target to valid bounds
        targetPercent = Math.Clamp(targetPercent, 0, 100 - elementWidthPercent);

        if (Elements == null || Elements.Count == 0)
        {
            return targetPercent;
        }

        var sorted = Elements.OrderBy(e => e.StartPercent).ToList();

        double? leftNeighborEnd = null;
        double? rightNeighborStart = null;

        // Find immediate left and right neighbors
        foreach (var element in sorted)
        {
            if (element.EndPercent <= targetPercent)
            {
                leftNeighborEnd = element.EndPercent;
            }
            else if (element.StartPercent >= targetPercent && rightNeighborStart == null)
            {
                rightNeighborStart = element.StartPercent;
                break;
            }
        }

        // Calculate distances
        double leftDistance = leftNeighborEnd.HasValue ? targetPercent - leftNeighborEnd.Value : double.MaxValue;
        double rightDistance = rightNeighborStart.HasValue ? rightNeighborStart.Value - targetPercent : double.MaxValue;

        double resultPosition = targetPercent;

        // Snap if within threshold
        if (leftDistance <= snapThresholdPercent && leftDistance <= rightDistance)
        {
            // Snap to right edge of left neighbor
            resultPosition = leftNeighborEnd!.Value;
        }
        else if (rightDistance < snapThresholdPercent)
        {
            // Snap to left edge of right neighbor (place just before it)
            resultPosition = rightNeighborStart!.Value - elementWidthPercent;
        }

        // Always clamp final result to valid bounds
        return Math.Clamp(resultPosition, 0, 100 - elementWidthPercent);
    }

    #endregion

    #region Element Selection and Context Menu

    private void TimelineCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Check for double-click on a gap
        if (e.ClickCount == 2 && _currentGap != null)
        {
            var gap = _currentGap.Value;
            RemoveGap(gap.start, gap.end);

            _currentGap = null;
            HideGapHighlight();
            e.Handled = true;
            return;
        }

        // Single click on empty space - deselect
        DeselectAll();
    }

    private void OnElementClicked(object? sender, ElementClickedEventArgs e)
    {
        if (sender is not TimelineStructuralElementControl control || e.Element == null)
            return;

        // Control-click: duplicate
        if ((e.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            DuplicateElement(e.Element);
            return;
        }

        // Shift-click: boundary selection (deferred)
        if ((e.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
        {
            // TODO: Implement boundary selection when adjacent element is also selected
            SelectElement(control);
            return;
        }

        // Normal click: select
        SelectElement(control);
    }

    private void SelectElement(TimelineStructuralElementControl control)
    {
        DeselectAll();
        control.IsSelected = true;
        _selectedControl = control;
    }

    private void DeselectAll()
    {
        foreach (var ctrl in _elementControls.Values)
        {
            ctrl.IsSelected = false;
        }
        _selectedControl = null;
    }

    private void OnElementContextMenuRequested(object? sender, ElementClickedEventArgs e)
    {
        if (sender is not TimelineStructuralElementControl control || e.Element == null)
            return;

        SelectElement(control);

        var contextMenu = new ContextMenu();

        var deleteItem = new MenuItem { Header = "Delete Structural Element" };
        deleteItem.Click += (s, args) => DeleteElement(e.Element);
        contextMenu.Items.Add(deleteItem);

        var removeMoraVociItem = new MenuItem
        {
            Header = "Remove Mora Voci",
            IsEnabled = e.Element.HasMoraVoci
        };
        removeMoraVociItem.Click += (s, args) => RemoveMoraVoci(e.Element);
        contextMenu.Items.Add(removeMoraVociItem);

        contextMenu.IsOpen = true;
    }

    private void DeleteElement(TimelineElement element)
    {
        if (Elements == null) return;

        RecordUndoableOperation(UndoableOperationType.Delete, element);
        Elements.Remove(element);
        StatusText.Text = $"Deleted {element.Label} element";
    }

    private void DuplicateElement(TimelineElement element)
    {
        if (Elements == null) return;

        // Get actual width of the element being duplicated
        double elementWidth = GetElementWidth(element);

        var clone = element.Clone();

        // Place duplicate right after the original
        double newStart = element.StartPercent + elementWidth;
        clone.StartPercent = newStart;
        clone.DurationPercent = elementWidth; // Keep same width as original

        RecordUndoableOperation(UndoableOperationType.Insert, clone);
        Elements.Add(clone);
        StatusText.Text = $"Duplicated {element.Label} element";
    }

    #endregion

    #region Gap Detection and Removal

    /// <summary>
    /// Detects gaps in the timeline as the mouse moves.
    /// A gap is highlighted when the cursor is within GapDetectionThreshold pixels of an element edge
    /// and there is empty space between elements or between an element and the timeline extent.
    /// </summary>
    private void TimelineCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        if (Elements == null || Elements.Count == 0 || _draggingElement != null)
        {
            HideGapHighlight();
            return;
        }

        var mousePos = e.GetPosition(TimelineCanvas);
        var gap = DetectGapAtPosition(mousePos.X, mousePos.Y);

        if (gap.HasValue)
        {
            _currentGap = gap;
            ShowGapHighlight(gap.Value.start, gap.Value.end, gap.Value.row);
        }
        else
        {
            _currentGap = null;
            HideGapHighlight();
        }
    }

    private void TimelineCanvas_MouseLeave(object sender, MouseEventArgs e)
    {
        _currentGap = null;
        HideGapHighlight();
    }

    /// <summary>
    /// Detects if there is a gap at the given position.
    /// Gap is detected when the cursor is within the gap area AND near the center line (vertically).
    /// Returns the gap boundaries (start, end, row) if found, or null if no gap.
    /// </summary>
    private (double start, double end, int row)? DetectGapAtPosition(double pixelX, double pixelY)
    {
        if (Elements == null || Elements.Count == 0)
            return null;

        const double DefaultWidth = 63.0;
        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) return null;

        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultWidth));
        double rowWidth = elementsPerRow * DefaultWidth;

        // Determine which row the mouse is on
        int mouseRow = (int)(pixelY / RowHeight);
        if (mouseRow < 0) return null;

        // Calculate the center line Y position for this row
        double rowTop = mouseRow * RowHeight;
        double elementAreaTop = rowTop + LabelHeight;
        double elementAreaHeight = RowHeight - LabelHeight;
        double centerLineY = elementAreaTop + elementAreaHeight / 2.0;

        // Check if mouse is vertically near the center line
        double distanceFromCenterLine = Math.Abs(pixelY - centerLineY);
        if (distanceFromCenterLine > GapDetectionThreshold)
        {
            // Not close enough to the center line
            return null;
        }

        // Convert visual X to absolute X for this row
        double absoluteX = (mouseRow * rowWidth) + pixelX;

        // Check if mouse is over an element (not in a gap)
        foreach (var element in Elements)
        {
            double elemLeft = element.StartPercent;
            double elemRight = elemLeft + GetElementWidth(element);

            if (absoluteX >= elemLeft && absoluteX < elemRight)
            {
                // Mouse is over an element, not a gap
                return null;
            }
        }

        // Find gaps by looking at elements on this row
        var sorted = Elements.OrderBy(e => e.StartPercent).ToList();
        double rowStart = mouseRow * rowWidth;
        double rowEnd = rowStart + rowWidth;
        double maxRightEdge = 0;
        foreach (var elem in sorted)
        {
            double rightEdge = elem.StartPercent + GetElementWidth(elem);
            if (rightEdge > maxRightEdge)
                maxRightEdge = rightEdge;
        }
        double effectiveExtent = _timelineExtentPixels > 0 ? _timelineExtentPixels : maxRightEdge;

        var rowElements = sorted
            .Where(e => e.StartPercent >= rowStart - 0.01 && e.StartPercent < rowEnd - 0.01)
            .OrderBy(e => e.StartPercent)
            .ToList();

        TimelineElement? nextRowFirst = sorted.FirstOrDefault(e => e.StartPercent >= rowEnd - 0.01);
        TimelineElement? prevRowLast = sorted.LastOrDefault(e => e.StartPercent < rowStart - 0.01);

        if (rowElements.Count > 0)
        {
            // Gap before first element on this row
            double gapStart = rowStart;
            double gapEnd = rowElements[0].StartPercent;

            if (absoluteX >= gapStart && absoluteX < gapEnd)
            {
                if (prevRowLast != null)
                {
                    double prevRight = prevRowLast.StartPercent + GetElementWidth(prevRowLast);
                    if (prevRight < rowStart - 0.01)
                    {
                        gapStart = prevRight;
                    }
                }

                return (gapStart, gapEnd, mouseRow);
            }

            // Gaps between elements on this row
            for (int i = 0; i < rowElements.Count - 1; i++)
            {
                double leftElemRight = rowElements[i].StartPercent + GetElementWidth(rowElements[i]);
                double rightElemLeft = rowElements[i + 1].StartPercent;

                if (rightElemLeft > leftElemRight)
                {
                    gapStart = leftElemRight;
                    gapEnd = rightElemLeft;

                    if (absoluteX >= gapStart && absoluteX < gapEnd)
                    {
                        return (gapStart, gapEnd, mouseRow);
                    }
                }
            }

            // Gap after last element on this row (to row end or extent)
            gapStart = rowElements[^1].StartPercent + GetElementWidth(rowElements[^1]);
            gapEnd = Math.Min(rowEnd, effectiveExtent);

            if (gapEnd > gapStart + 0.01 && absoluteX >= gapStart && absoluteX < gapEnd)
            {
                if (nextRowFirst != null && nextRowFirst.StartPercent > rowEnd + 0.01)
                {
                    gapEnd = nextRowFirst.StartPercent;
                }

                return (gapStart, gapEnd, mouseRow);
            }
        }
        else
        {
            // Entire row is empty; treat as a gap for linking
            double gapStart = rowStart;
            double gapEnd = Math.Min(rowEnd, effectiveExtent);

            if (prevRowLast != null)
            {
                double prevRight = prevRowLast.StartPercent + GetElementWidth(prevRowLast);
                if (prevRight < rowStart - 0.01)
                {
                    gapStart = prevRight;
                }
            }

            if (nextRowFirst != null && nextRowFirst.StartPercent > rowEnd + 0.01)
            {
                gapEnd = nextRowFirst.StartPercent;
            }

            if (gapEnd > gapStart + 0.01 && absoluteX >= rowStart && absoluteX < rowEnd)
            {
                return (gapStart, gapEnd, mouseRow);
            }
        }

        // Gap after last element overall (timeline extent)
        if (sorted.Count > 0 && _timelineExtentPixels > 0)
        {
            var lastElem = sorted[^1];
            double lastElemRight = lastElem.StartPercent + GetElementWidth(lastElem);

            if (_timelineExtentPixels > lastElemRight)
            {
                double gapStart = lastElemRight;
                double gapEnd = _timelineExtentPixels;

                if (absoluteX >= gapStart && absoluteX < gapEnd)
                {
                    return (gapStart, gapEnd, mouseRow);
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Shows a visual highlight for the detected gap - just the center line, not the whole area.
    /// </summary>
    private void ShowGapHighlight(double gapStartAbsolute, double gapEndAbsolute, int row)
    {
        const double DefaultWidth = 63.0;
        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) return;

        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultWidth));
        double rowWidth = elementsPerRow * DefaultWidth;

        int startRow = (int)(gapStartAbsolute / rowWidth);
        int endRow = (int)((gapEndAbsolute - 0.01) / rowWidth);

        if (_gapHighlight == null)
        {
            _gapHighlight = new Line
            {
                Stroke = GapHighlightBrush,
                StrokeThickness = 2,
                IsHitTestVisible = false
            };
        }

        if (!TimelineCanvas.Children.Contains(_gapHighlight))
        {
            TimelineCanvas.Children.Add(_gapHighlight);
        }

        if (endRow > startRow && _gapHighlightSecondary == null)
        {
            _gapHighlightSecondary = new Line
            {
                Stroke = GapHighlightBrush,
                StrokeThickness = 2,
                IsHitTestVisible = false
            };
        }

        if (endRow > startRow && _gapHighlightSecondary != null && !TimelineCanvas.Children.Contains(_gapHighlightSecondary))
        {
            TimelineCanvas.Children.Add(_gapHighlightSecondary);
        }

        DrawGapHighlightSegment(_gapHighlight, gapStartAbsolute, gapEndAbsolute, startRow, rowWidth);

        if (endRow > startRow && _gapHighlightSecondary != null)
        {
            DrawGapHighlightSegment(_gapHighlightSecondary, gapStartAbsolute, gapEndAbsolute, endRow, rowWidth);
            _gapHighlightSecondary.Visibility = Visibility.Visible;
        }
        else if (_gapHighlightSecondary != null)
        {
            _gapHighlightSecondary.Visibility = Visibility.Collapsed;
        }
    }

    private void DrawGapHighlightSegment(Line? line, double gapStartAbsolute, double gapEndAbsolute, int row, double rowWidth)
    {
        if (line == null) return;

        double visualStart = gapStartAbsolute - (row * rowWidth);
        double visualEnd = gapEndAbsolute - (row * rowWidth);

        visualStart = Math.Max(0, visualStart);
        visualEnd = Math.Min(rowWidth, visualEnd);

        double rowTop = row * RowHeight;
        double elementAreaTop = rowTop + LabelHeight;
        double elementAreaHeight = RowHeight - LabelHeight;
        double centerY = elementAreaTop + elementAreaHeight / 2.0;

        line.X1 = visualStart;
        line.Y1 = centerY;
        line.X2 = visualEnd;
        line.Y2 = centerY;
        line.Visibility = Visibility.Visible;
    }

    private void HideGapHighlight()
    {
        if (_gapHighlight != null)
        {
            _gapHighlight.Visibility = Visibility.Collapsed;
        }

        if (_gapHighlightSecondary != null)
        {
            _gapHighlightSecondary.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>
    /// Removes the gap by either promoting elements from the next row or shrinking the timeline extent.
    /// 
    /// For gaps between elements on the same row: shifts elements left to close the gap.
    /// 
    /// For row-end gaps (gap at end of a row with elements on the next row):
    /// - If the first element on the next row CAN fit in the available space, it is "promoted"
    ///   to the current row, and remaining elements shift left by that element's width.
    /// - If it CANNOT fit, only the timeline extent is shrunk (percentages recalculate, no elements move).
    /// 
    /// For trailing gaps (after the last element): shrinks the timeline extent.
    /// </summary>
    private void RemoveGap(double gapStart, double gapEnd)
    {
        if (Elements == null || Elements.Count == 0)
            return;

        double gapSize = gapEnd - gapStart;
        if (gapSize <= 0) return;

        var sorted = Elements.OrderBy(e => e.StartPercent).ToList();

        // Calculate row information
        const double DefaultWidth = 63.0;
        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) canvasWidth = 400;
        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultWidth));
        double rowWidth = elementsPerRow * DefaultWidth;

        // Check if this is a trailing gap (after the last element on the entire timeline)
        var lastElem = sorted[^1];
        double lastElemRight = lastElem.StartPercent + GetElementWidth(lastElem);

        if (gapStart >= lastElemRight - 0.01) // Small tolerance for floating point
        {
            // This is a trailing gap at the end of the timeline - shrink the extent
            _timelineExtentPixels = lastElemRight;
            RebuildTimeline();
            StatusText.Text = "Removed trailing gap (shrunk timeline)";
            return;
        }

        // Determine which row the gap is on
        int gapRow = (int)(gapStart / rowWidth);
        double rowEnd = (gapRow + 1) * rowWidth;

        // Row-end gap with elements on the next row
        if (gapEnd >= rowEnd - 0.01)
        {
            TimelineElement? firstElementOnNextRow = null;
            foreach (var elem in sorted)
            {
                if (elem.StartPercent >= rowEnd - 0.01)
                {
                    firstElementOnNextRow = elem;
                    break;
                }
            }

            if (firstElementOnNextRow != null)
            {
                double availableSpace = rowEnd - gapStart;
                double firstElemWidth = GetElementWidth(firstElementOnNextRow);

                if (firstElemWidth <= availableSpace + 0.01)
                {
                    double originalPosition = firstElementOnNextRow.StartPercent;
                    firstElementOnNextRow.StartPercent = gapStart;

                    foreach (var elem in Elements)
                    {
                        if (elem.Id == firstElementOnNextRow.Id)
                            continue;

                        if (elem.StartPercent >= originalPosition - 0.01)
                        {
                            elem.StartPercent -= firstElemWidth;
                        }
                    }

                    double maxRightEdge = 0;
                    foreach (var elem in Elements)
                    {
                        double rightEdge = elem.StartPercent + GetElementWidth(elem);
                        if (rightEdge > maxRightEdge)
                            maxRightEdge = rightEdge;
                    }
                    _timelineExtentPixels = maxRightEdge;

                    RebuildTimeline();
                    StatusText.Text = $"Promoted element to row {gapRow}";
                    return;
                }

                StatusText.Text = "Row-end gap removed (no promotion)";
                return;
            }
        }

        // Normal gap between elements on the same row - shift elements left to close the gap
        bool anyShifted = false;
        foreach (var element in Elements)
        {
            if (element.StartPercent >= gapEnd - 0.01) // Small tolerance
            {
                element.StartPercent -= gapSize;
                anyShifted = true;
            }
        }

        if (anyShifted)
        {
            // Recalculate timeline extent based on the new positions
            double maxRightEdge = 0;
            foreach (var elem in Elements)
            {
                double rightEdge = elem.StartPercent + GetElementWidth(elem);
                if (rightEdge > maxRightEdge)
                    maxRightEdge = rightEdge;
            }
            _timelineExtentPixels = maxRightEdge;

            RebuildTimeline();
            StatusText.Text = $"Removed gap ({gapSize:F0}px)";
        }
    }

    #endregion

    #region Consolidation - Remove Gaps

    private void ConsolidateLeftButton_Click(object sender, RoutedEventArgs e)
    {
        if (Elements == null || Elements.Count == 0)
        {
            StatusText.Text = "No elements to consolidate";
            return;
        }

        ConsolidateLeft();
    }

    private void ConsolidateRightButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedControl?.Element == null || Elements == null || Elements.Count == 0)
        {
            StatusText.Text = "Select an element first";
            return;
        }

        ConsolidateRight(_selectedControl.Element);
    }

    /// <summary>
    /// Compacts all elements from the left edge (0%), making them contiguous.
    /// Uses actual element widths (variable sizes supported).
    /// </summary>
    private void ConsolidateLeft()
    {
        var sorted = Elements.OrderBy(e => e.StartPercent).ToList();

        // Start from 0 pixels and place each element contiguously using actual widths
        double currentPosition = 0;

        foreach (var element in sorted)
        {
            element.StartPercent = currentPosition;
            currentPosition += GetElementWidth(element);
        }

        // Reset extent to match actual content
        _timelineExtentPixels = currentPosition;

        RebuildTimeline();
        StatusText.Text = $"Compacted {sorted.Count} element(s) to the left";
    }

    /// <summary>
    /// Removes gaps between elements to the right of the selected element,
    /// making them contiguous from the selected element onward.
    /// Uses actual element widths (variable sizes supported).
    /// </summary>
    private void ConsolidateRight(TimelineElement selectedElement)
    {
        var sorted = Elements.OrderBy(e => e.StartPercent).ToList();
        int selectedIndex = sorted.FindIndex(e => e.Id == selectedElement.Id);

        if (selectedIndex < 0 || selectedIndex >= sorted.Count - 1)
        {
            StatusText.Text = "No elements to the right to consolidate";
            return;
        }

        // Work forwards from the selected element
        // Each element should start where the previous one ends (using actual widths)
        double prevEnd = selectedElement.StartPercent + GetElementWidth(selectedElement);

        for (int i = selectedIndex + 1; i < sorted.Count; i++)
        {
            var element = sorted[i];
            element.StartPercent = prevEnd;
            prevEnd += GetElementWidth(element);
        }

        // Reset extent to match actual content
        _timelineExtentPixels = prevEnd;

        RebuildTimeline();
        StatusText.Text = $"Consolidated {sorted.Count - selectedIndex - 1} element(s) to the right";
    }

    #endregion

    #region Mora Voci Handling

    private void OnMoraVociDropped(object? sender, EventArgs e)
    {
        if (sender is TimelineStructuralElementControl control && control.Element != null)
        {
            var element = control.Element;
            RecordUndoableOperation(UndoableOperationType.ModifyMoraVoci, element, !element.HasMoraVoci);
            element.HasMoraVoci = true;
            StatusText.Text = $"Applied Mora Voci to {element.Label}";
        }
    }

    private void RemoveMoraVoci(TimelineElement element)
    {
        RecordUndoableOperation(UndoableOperationType.ModifyMoraVoci, element, false);
        element.HasMoraVoci = false;
        StatusText.Text = $"Removed Mora Voci from {element.Label}";
    }

    #endregion

    #region Drag Behavior - Horizontal Repositioning

    private const double SnapThresholdPixels = 4.0; // Only snap when within 4 pixels of another element
    private double _dragOffsetX; // Offset from element left edge to mouse position
    private double _originalTop; // Original Y position (locked during drag)
    private int _originalRow; // Row the element was on when drag started

    private void OnElementDragStarted(object? sender, ElementDragEventArgs e)
    {
        if (e.Element == null) return;
        _draggingElement = e.Element;

        // Calculate offset from element's visual position to mouse position
        if (_elementControls.TryGetValue(_draggingElement.Id, out var control))
        {
            double elementLeft = Canvas.GetLeft(control);
            _originalTop = Canvas.GetTop(control); // Lock Y position
            _dragOffsetX = e.Position.X - elementLeft;

            // Determine which row this element is on based on its absolute position
            const double ElementWidth = 63.0;
            double canvasWidth = TimelineCanvas.ActualWidth;
            if (canvasWidth <= 0) canvasWidth = 400;
            int elementsPerRow = Math.Max(1, (int)(canvasWidth / ElementWidth));
            double rowWidth = elementsPerRow * ElementWidth;

            _originalRow = (int)(_draggingElement.StartPercent / rowWidth);
        }
    }

    private void OnElementDragging(object? sender, ElementDragEventArgs e)
    {
        if (_draggingElement == null || Elements == null)
            return;

        // Move the control horizontally only (Y is locked)
        if (_elementControls.TryGetValue(_draggingElement.Id, out var control))
        {
            double newLeft = e.Position.X - _dragOffsetX;

            // Allow dragging beyond current canvas width (will extend timeline)
            newLeft = Math.Max(0, newLeft);

            Canvas.SetLeft(control, newLeft);
            Canvas.SetTop(control, _originalTop); // Keep Y locked
        }
    }

    /// <summary>
    /// Called when element drag ends - update StartPercent based on final X position.
    /// Only snaps if within SnapThresholdPixels of another element's edge.
    /// Accounts for which row the element was on to calculate absolute position.
    /// When wrapping to a new row, shifts existing elements on that row to the right.
    /// </summary>
    private void OnElementDragEnded(object? sender, ElementDragEventArgs e)
    {
        if (_draggingElement == null || Elements == null)
        {
            _draggingElement = null;
            return;
        }

        // Get the current visual position of the dragged element
        if (!_elementControls.TryGetValue(_draggingElement.Id, out var control))
        {
            _draggingElement = null;
            RebuildTimeline();
            return;
        }

        double dropX = Canvas.GetLeft(control);
        const double DefaultElementWidth = 63.0;

        // Get actual width of the dragged element
        double actualElementWidth = GetElementWidth(_draggingElement);

        // Calculate row width for converting visual position to absolute position
        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) canvasWidth = 400;
        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultElementWidth));
        double rowWidth = elementsPerRow * DefaultElementWidth;

        // Convert visual X position to absolute position by adding row offset
        double absoluteX = (_originalRow * rowWidth) + dropX;

        // Check if the element was dragged past the current row's boundary
        double originalRowEnd = (_originalRow + 1) * rowWidth;
        bool wrappedToNewRow = false;

        if (absoluteX >= originalRowEnd)
        {
            // Element crossed into the next row - snap to start of that row (left-justified)
            int newRow = (int)(absoluteX / rowWidth);
            absoluteX = newRow * rowWidth;
            wrappedToNewRow = true;
        }
        else if (absoluteX < _originalRow * rowWidth && _originalRow > 0)
        {
            // Element was dragged left past the current row's start - move to previous row
            int newRow = (int)(absoluteX / rowWidth);
            double xWithinRow = absoluteX - (newRow * rowWidth);
            absoluteX = (newRow * rowWidth) + xWithinRow;
        }

        // Apply snap behavior - only snap if within threshold pixels of another element
        // Snap uses actual element width for accurate snapping
        double snappedAbsoluteX = ApplySnapToNearbyElements(absoluteX, actualElementWidth);

        // If the element wrapped to a new row, shift all elements at or past the drop position
        // Use the same simple approach as ShiftElementsRight - shift everything at/after the position
        if (wrappedToNewRow)
        {
            foreach (var element in Elements)
            {
                if (element.Id == _draggingElement.Id)
                    continue;

                // Shift all elements that start at or after where we're dropping
                if (element.StartPercent >= snappedAbsoluteX)
                {
                    element.StartPercent += actualElementWidth;
                }
            }
        }
        else
        {
            // Even when not wrapping to a new row, check if we're dropping into a gap
            // that's too small and need to shift elements to make room
            double newRightEdge = snappedAbsoluteX + actualElementWidth;

            // Find any elements that would overlap with the dragged element at its new position
            // and shift them (and all elements after them) to make room
            foreach (var element in Elements.OrderBy(e => e.StartPercent))
            {
                if (element.Id == _draggingElement.Id)
                    continue;

                double elemLeft = element.StartPercent;
                double elemRight = elemLeft + GetElementWidth(element);

                // Check if this element overlaps with where the dragged element is going
                if (snappedAbsoluteX < elemRight && newRightEdge > elemLeft)
                {
                    // Calculate how much we need to shift to make room
                    double shiftAmount = newRightEdge - elemLeft;

                    // Shift this element and all elements at or after it
                    foreach (var elemToShift in Elements)
                    {
                        if (elemToShift.Id == _draggingElement.Id)
                            continue;

                        if (elemToShift.StartPercent >= elemLeft)
                        {
                            elemToShift.StartPercent += shiftAmount;
                        }
                    }
                    break; // We've handled all overlapping elements
                }
            }
        }

        // Store the absolute pixel position
        _draggingElement.StartPercent = snappedAbsoluteX;

        RecordUndoableOperation(UndoableOperationType.Reorder, _draggingElement);
        StatusText.Text = $"Moved {_draggingElement.Label}";

        _draggingElement = null;

        // Rebuild to show final positions
        RebuildTimeline();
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

    #region Resize Behavior

    private TimelineElement? _resizingElement;
    private double _resizeOriginalWidth;
    private double _resizeOriginalPosition;
    private double _resizeOriginalRightEdge;

    private void OnElementResizeStarted(object? sender, ElementResizeEventArgs e)
    {
        if (e.Element == null) return;

        _resizingElement = e.Element;
        _resizeOriginalWidth = GetElementWidth(e.Element);
        _resizeOriginalPosition = e.Element.StartPercent;
        _resizeOriginalRightEdge = _resizeOriginalPosition + _resizeOriginalWidth;
    }

    private void OnElementResizing(object? sender, ElementResizeEventArgs e)
    {
        // During resize, visual feedback is handled by the control
        // Could add live preview of element shifting here if desired
    }

    private void OnElementResizeEnded(object? sender, ElementResizeEventArgs e)
    {
        if (_resizingElement == null || e.Element == null || Elements == null)
        {
            _resizingElement = null;
            return;
        }

        if (sender is not TimelineStructuralElementControl control)
        {
            _resizingElement = null;
            return;
        }

        const double DefaultWidth = 63.0;
        const double MinWidth = DefaultWidth * 0.20;
        double canvasWidth = TimelineCanvas.ActualWidth;
        if (canvasWidth <= 0) canvasWidth = 400;
        int elementsPerRow = Math.Max(1, (int)(canvasWidth / DefaultWidth));
        double rowWidth = elementsPerRow * DefaultWidth;

        // Get the final visual position and width from the control
        double visualLeft = Canvas.GetLeft(control);
        double finalWidth = control.ActualWidth;

        // Determine which row the element is on
        int currentRow = (int)(_resizeOriginalPosition / rowWidth);

        // Calculate the new absolute position
        double newAbsolutePosition = _resizeOriginalPosition;
        if (e.IsLeftEdge)
        {
            // Left edge resize: position changes based on visual left within row
            newAbsolutePosition = (currentRow * rowWidth) + visualLeft;

            // Enforce: cannot go below 0
            if (newAbsolutePosition < 0)
            {
                double overflow = -newAbsolutePosition;
                newAbsolutePosition = 0;
                finalWidth -= overflow;
            }
        }

        // Enforce minimum width
        if (finalWidth < MinWidth)
        {
            finalWidth = MinWidth;
        }

        // Calculate new right edge
        double newRightEdge = newAbsolutePosition + finalWidth;

        // If stretching right, push all elements to the right that overlap
        if (!e.IsLeftEdge && newRightEdge > _resizeOriginalRightEdge)
        {
            double shiftAmount = newRightEdge - _resizeOriginalRightEdge;

            // Push all elements whose left edge is at or past the original right edge
            foreach (var element in Elements)
            {
                if (element.Id == _resizingElement.Id)
                    continue;

                if (element.StartPercent >= _resizeOriginalRightEdge)
                {
                    element.StartPercent += shiftAmount;
                }
            }
        }

        // If stretching left (making element wider by moving left edge left),
        // we might need to push this element's position and shrink it if hitting 0
        if (e.IsLeftEdge)
        {
            _resizingElement.StartPercent = newAbsolutePosition;
        }

        // Store the new width
        _resizingElement.DurationPercent = finalWidth;

        // Extend timeline extent if needed
        double elementRightEdge = (e.IsLeftEdge ? newAbsolutePosition : _resizeOriginalPosition) + finalWidth;
        if (elementRightEdge > _timelineExtentPixels)
        {
            _timelineExtentPixels = elementRightEdge;
        }

        RecordUndoableOperation(UndoableOperationType.Resize, _resizingElement);
        StatusText.Text = $"Resized {_resizingElement.Label} to {finalWidth:F0}px";

        _resizingElement = null;

        // Rebuild to apply final positions
        RebuildTimeline();
    }

    #endregion

    #region Undo/Redo Support

    private void RecordUndoableOperation(UndoableOperationType type, TimelineElement element, object? additionalData = null)
    {
        UndoableOperationPerformed?.Invoke(this, new UndoableOperationEventArgs(type, element, additionalData));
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
