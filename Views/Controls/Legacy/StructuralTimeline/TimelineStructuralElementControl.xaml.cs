using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// A small square element placed on the timeline, matching the palette item appearance.
/// Sits on the center line and can be dragged to reorder (swapping with neighbors).
/// Supports edge-based resizing when cursor is near left/right border.
/// </summary>
public partial class TimelineStructuralElementControl : UserControl
{
    private static readonly SolidColorBrush NormalBorderBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush SelectedBorderBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush HoverBorderBrush = new(Color.FromRgb(0x5E, 0xFC, 0xFF));
    private static readonly SolidColorBrush ResizeHoverBorderBrush = new(Color.FromRgb(0xFF, 0xC0, 0xCB)); // Pink
    private static readonly SolidColorBrush ResizingBorderBrush = new(Color.FromRgb(0xFF, 0x00, 0xFF)); // Magenta

    private bool _isDragging;
    private Point _dragStartPoint;
    private const double DragThreshold = 5.0;

    // Resize state
    private const double ResizeEdgeThreshold = 4.0; // Pixels from edge to trigger resize mode
    private const double MinWidthRatio = 0.20; // 20% of original width
    private const double OriginalWidth = 63.0;
    private bool _isResizing;
    private bool _isInResizeZone;
    private ResizeEdge _resizeEdge = ResizeEdge.None;
    private double _resizeStartX;
    private double _resizeStartWidth;
    private double _resizeStartLeft;

    private enum ResizeEdge { None, Left, Right }

    static TimelineStructuralElementControl()
    {
        NormalBorderBrush.Freeze();
        SelectedBorderBrush.Freeze();
        HoverBorderBrush.Freeze();
        ResizeHoverBorderBrush.Freeze();
        ResizingBorderBrush.Freeze();
    }

    public TimelineStructuralElementControl()
    {
        InitializeComponent();

        MouseEnter += OnMouseEnter;
        MouseLeave += OnMouseLeave;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseMove += OnMouseMove;
        MouseRightButtonUp += OnMouseRightButtonUp;

        // Drop for Mora Voci
        Drop += OnDrop;
        DragOver += OnDragOver;
    }

    #region Dependency Properties

    public static readonly DependencyProperty ElementProperty =
        DependencyProperty.Register(nameof(Element), typeof(TimelineElement), typeof(TimelineStructuralElementControl),
            new PropertyMetadata(null, OnElementChanged));

    public TimelineElement? Element
    {
        get => (TimelineElement?)GetValue(ElementProperty);
        set => SetValue(ElementProperty, value);
    }

    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(TimelineStructuralElementControl),
            new PropertyMetadata(false, OnIsSelectedChanged));

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public static readonly DependencyProperty HasMoraVociProperty =
        DependencyProperty.Register(nameof(HasMoraVoci), typeof(bool), typeof(TimelineStructuralElementControl),
            new PropertyMetadata(false, OnHasMoraVociChanged));

    public bool HasMoraVoci
    {
        get => (bool)GetValue(HasMoraVociProperty);
        set => SetValue(HasMoraVociProperty, value);
    }

    #endregion

    #region Events

    public event EventHandler<ElementClickedEventArgs>? Clicked;
    public event EventHandler<ElementClickedEventArgs>? ContextMenuRequested;
    public event EventHandler<ElementDragEventArgs>? DragStarted;
    public event EventHandler<ElementDragEventArgs>? Dragging;
    public event EventHandler<ElementDragEventArgs>? DragEnded;
    public event EventHandler? MoraVociDropped;
    public event EventHandler<ElementResizeEventArgs>? ResizeStarted;
    public event EventHandler<ElementResizeEventArgs>? Resizing;
    public event EventHandler<ElementResizeEventArgs>? ResizeEnded;

    /// <summary>
    /// Maximum width the control can be resized to (typically the row width).
    /// </summary>
    public double MaxResizeWidth { get; set; } = 630.0; // Default to ~10 elements worth

    #endregion

    #region Property Changed Handlers

    private static void OnElementChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TimelineStructuralElementControl control && e.NewValue is TimelineElement element)
        {
            control.UpdateLetterFromElement(element);
            control.HasMoraVoci = element.HasMoraVoci;

            element.PropertyChanged += (s, args) =>
            {
                if (args.PropertyName == nameof(TimelineElement.TextureKind))
                    control.UpdateLetterFromElement(element);
                else if (args.PropertyName == nameof(TimelineElement.HasMoraVoci))
                    control.HasMoraVoci = element.HasMoraVoci;
            };
        }
    }

    private void UpdateLetterFromElement(TimelineElement element)
    {
        // Set letter based on texture kind
        string letter = element.TextureKind switch
        {
            StructuralTextureKind.Melismatic => "M",
            StructuralTextureKind.Neumatic => "N",
            StructuralTextureKind.Syllabic => "S",
            StructuralTextureKind.Recitative => "R",
            StructuralTextureKind.Phrase => "¶",
            _ => "?"
        };
        LetterContent.Content = letter;
    }

    private static void OnIsSelectedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TimelineStructuralElementControl control)
        {
            control.UpdateVisualState();
        }
    }

    private static void OnHasMoraVociChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TimelineStructuralElementControl control)
        {
            control.MoraVociRightBorder.Visibility = (bool)e.NewValue ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private void UpdateVisualState()
    {
        // Background stays black always, only border changes
        if (IsSelected)
        {
            ElementBorder.BorderBrush = SelectedBorderBrush;
        }
        else
        {
            ElementBorder.BorderBrush = NormalBorderBrush;
        }
    }

    #endregion

    #region Mouse Interaction

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (!IsSelected && !_isResizing)
        {
            ElementBorder.BorderBrush = HoverBorderBrush;
        }
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (!IsSelected && !_isDragging && !_isResizing)
        {
            ElementBorder.BorderBrush = NormalBorderBrush;
        }

        // Reset resize zone state and cursor
        if (!_isResizing)
        {
            _isInResizeZone = false;
            _resizeEdge = ResizeEdge.None;
            Cursor = Cursors.Hand;
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var localPos = e.GetPosition(this);
        var parentPos = e.GetPosition(Parent as IInputElement);
        var modifiers = Keyboard.Modifiers;

        // Check if we're in a resize zone
        _resizeEdge = GetResizeEdge(localPos);

        if (_resizeEdge != ResizeEdge.None)
        {
            // Start resize operation
            _isResizing = true;
            _resizeStartX = parentPos.X;
            _resizeStartWidth = ActualWidth;
            _resizeStartLeft = Canvas.GetLeft(this);

            ElementBorder.BorderBrush = ResizingBorderBrush;
            ResizeStarted?.Invoke(this, new ElementResizeEventArgs(Element, ActualWidth, _resizeEdge == ResizeEdge.Left));

            CaptureMouse();
            e.Handled = true;
            return;
        }

        // Normal click/drag behavior
        _dragStartPoint = parentPos;
        Clicked?.Invoke(this, new ElementClickedEventArgs(Element, modifiers));

        CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isResizing)
        {
            _isResizing = false;
            ResizeEnded?.Invoke(this, new ElementResizeEventArgs(Element, ActualWidth, _resizeEdge == ResizeEdge.Left));
            UpdateVisualState();
            ReleaseMouseCapture();
            return;
        }

        if (_isDragging)
        {
            DragEnded?.Invoke(this, new ElementDragEventArgs(Element, e.GetPosition(Parent as IInputElement)));
        }
        _isDragging = false;
        ReleaseMouseCapture();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var localPos = e.GetPosition(this);
        var parentPos = e.GetPosition(Parent as IInputElement);

        // Handle active resizing
        if (_isResizing && e.LeftButton == MouseButtonState.Pressed)
        {
            double deltaX = parentPos.X - _resizeStartX;
            double newWidth;
            double newLeft = _resizeStartLeft;

            if (_resizeEdge == ResizeEdge.Right)
            {
                // Dragging right edge - just change width
                newWidth = _resizeStartWidth + deltaX;
            }
            else // ResizeEdge.Left
            {
                // Dragging left edge - change width and position
                newWidth = _resizeStartWidth - deltaX;
                newLeft = _resizeStartLeft + deltaX;
            }

            // Enforce: left edge cannot go below 0 (within canvas)
            if (newLeft < 0)
            {
                double overflow = -newLeft;
                newLeft = 0;
                if (_resizeEdge == ResizeEdge.Left)
                {
                    // Reduce width by the overflow amount
                    newWidth -= overflow;
                }
            }

            // Clamp to min/max
            double minWidth = OriginalWidth * MinWidthRatio;
            newWidth = Math.Clamp(newWidth, minWidth, MaxResizeWidth);

            // Adjust left position if we hit limits on left-edge resize
            if (_resizeEdge == ResizeEdge.Left)
            {
                double actualDelta = _resizeStartWidth - newWidth;
                newLeft = _resizeStartLeft + actualDelta;

                // Re-check left bound after adjustment
                if (newLeft < 0)
                {
                    newLeft = 0;
                }
            }

            // Apply the new size
            Width = newWidth;
            if (_resizeEdge == ResizeEdge.Left)
            {
                Canvas.SetLeft(this, newLeft);
            }

            Resizing?.Invoke(this, new ElementResizeEventArgs(Element, newWidth, _resizeEdge == ResizeEdge.Left));
            e.Handled = true;
            return;
        }

        // Not resizing - check if we should show resize cursor
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            var edge = GetResizeEdge(localPos);

            if (edge != ResizeEdge.None)
            {
                // In resize zone
                if (!_isInResizeZone)
                {
                    _isInResizeZone = true;
                    Cursor = Cursors.SizeWE;
                    if (!IsSelected)
                    {
                        ElementBorder.BorderBrush = ResizeHoverBorderBrush;
                    }
                }
            }
            else
            {
                // Not in resize zone
                if (_isInResizeZone)
                {
                    _isInResizeZone = false;
                    Cursor = Cursors.Hand;
                    if (!IsSelected)
                    {
                        ElementBorder.BorderBrush = HoverBorderBrush;
                    }
                }
            }
            return;
        }

        // Handle normal dragging (when not in resize mode)
        if (!_isResizing)
        {
            var delta = parentPos.X - _dragStartPoint.X;

            if (!_isDragging && Math.Abs(delta) > DragThreshold)
            {
                _isDragging = true;
                DragStarted?.Invoke(this, new ElementDragEventArgs(Element, parentPos));
            }

            if (_isDragging)
            {
                Dragging?.Invoke(this, new ElementDragEventArgs(Element, parentPos));
            }
        }
    }

    /// <summary>
    /// Determines if the given local position is near the left or right edge.
    /// </summary>
    private ResizeEdge GetResizeEdge(Point localPos)
    {
        if (localPos.X <= ResizeEdgeThreshold)
            return ResizeEdge.Left;
        if (localPos.X >= ActualWidth - ResizeEdgeThreshold)
            return ResizeEdge.Right;
        return ResizeEdge.None;
    }

    private void OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        ContextMenuRequested?.Invoke(this, new ElementClickedEventArgs(Element, Keyboard.Modifiers));
        e.Handled = true;
    }

    #endregion

    #region Drag-Drop for Mora Voci

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent("MoraVoci"))
        {
            e.Effects = DragDropEffects.Copy;
            ElementBorder.BorderBrush = SelectedBorderBrush;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
        e.Handled = true;
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent("MoraVoci"))
        {
            MoraVociDropped?.Invoke(this, EventArgs.Empty);
            e.Handled = true;
        }
        UpdateVisualState();
    }

    #endregion
}

#region Event Args Classes

public class ElementClickedEventArgs : EventArgs
{
    public TimelineElement? Element { get; }
    public ModifierKeys Modifiers { get; }

    public ElementClickedEventArgs(TimelineElement? element, ModifierKeys modifiers)
    {
        Element = element;
        Modifiers = modifiers;
    }
}

public class ElementDragEventArgs : EventArgs
{
    public TimelineElement? Element { get; }
    public Point Position { get; }

    public ElementDragEventArgs(TimelineElement? element, Point position)
    {
        Element = element;
        Position = position;
    }
}

public class ElementResizeEventArgs : EventArgs
{
    public TimelineElement? Element { get; }
    public double NewWidth { get; }
    public bool IsLeftEdge { get; }

    public ElementResizeEventArgs(TimelineElement? element, double newWidth, bool isLeftEdge)
    {
        Element = element;
        NewWidth = newWidth;
        IsLeftEdge = isLeftEdge;
    }
}

#endregion
