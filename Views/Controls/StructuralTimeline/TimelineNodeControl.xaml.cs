using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Visual control representing a ChantTimelineNode on the canvas.
/// Supports selection, dragging for reorder, and resizing.
/// </summary>
public partial class TimelineNodeControl : UserControl
{
    private static readonly SolidColorBrush NormalBackgroundBrush = new(Color.FromRgb(0x00, 0x00, 0x00));
    private static readonly SolidColorBrush LaneBackgroundBrush = new(Color.FromRgb(0x25, 0x25, 0x26));
    private static readonly SolidColorBrush NormalBorderBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush SelectedBorderBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush HoverBorderBrush = new(Color.FromRgb(0x5E, 0xFC, 0xFF));
    private static readonly SolidColorBrush ResizeHoverBrush = new(Color.FromRgb(0xFF, 0x4D, 0xFF));
    private static readonly SolidColorBrush ResizingBrush = new(Color.FromRgb(0xFF, 0x00, 0xFF));

    // A HOLE / artifact (a deleted slot) renders as a faint "ghost": a translucent
    // warm fill, a dim warm outline, and a dimmed label — so the slot reads as a
    // visible gap holding its place, not a normal node.
    private static readonly SolidColorBrush HoleBackgroundBrush = new(Color.FromArgb(0x22, 0x9A, 0x86, 0x6E));
    private static readonly SolidColorBrush HoleBorderBrush = new(Color.FromRgb(0x6A, 0x5E, 0x4C));
    private static readonly SolidColorBrush NormalLabelBrush = new(Color.FromRgb(0xFF, 0xFF, 0xFF));

    private bool _isDragging;
    private Point _dragStartPoint;
    private const double DragThreshold = 5.0;

    // Resize state
    private const double ResizeEdgeThreshold = 8.0;
    private bool _isResizing;
    // A press landed in a resize edge zone, but the resize is not engaged until the
    // pointer actually moves past the drag threshold. Pressing alone must NOT resize:
    // on a narrow node almost the whole width is within the edge zone, so an immediate
    // resize-on-press turned ordinary clicks (and double-clicks) into micro-resizes.
    private bool _resizeArmed;
    private bool _isInResizeZone;
    private ResizeEdge _resizeEdge = ResizeEdge.None;
    private double _resizeStartX;
    private double _resizeStartDuration;
    private double _resizePreviewDuration;
    private double _resizeStartPixelsPerUnit;

    private enum ResizeEdge { None, Left, Right }

    static TimelineNodeControl()
    {
        NormalBackgroundBrush.Freeze();
        LaneBackgroundBrush.Freeze();
        NormalBorderBrush.Freeze();
        SelectedBorderBrush.Freeze();
        HoverBorderBrush.Freeze();
        ResizeHoverBrush.Freeze();
        ResizingBrush.Freeze();
        HoleBackgroundBrush.Freeze();
        HoleBorderBrush.Freeze();
        NormalLabelBrush.Freeze();
    }

    /// <summary>
    /// Prevents WPF from applying an internal LayoutClip when the control's
    /// Width is smaller than its children's desired size. Without this override,
    /// labels vanish at narrow widths because FrameworkElement.GetLayoutClip
    /// generates a clip geometry equal to the tiny arrange slot — even when
    /// ClipToBounds is False.
    /// </summary>
    protected override Geometry? GetLayoutClip(Size layoutSlotSize) => null;

    public TimelineNodeControl()
    {
        InitializeComponent();

        MouseEnter += OnMouseEnter;
        MouseLeave += OnMouseLeave;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
        MouseRightButtonDown += OnMouseRightButtonDown;
        MouseMove += OnMouseMove;
        MouseRightButtonUp += OnMouseRightButtonUp;
        Drop += OnDrop;
        DragOver += OnDragOver;
        IsEnabledChanged += (_, _) =>
        {
            if (Node != null) UpdateFromNode(Node);
        };

        // Center the label text over the control whenever size changes.
        // LetterContent lives in a Canvas (infinite arrange space) to avoid LayoutClip,
        // so we position it manually.
        SizeChanged += (_, _) => CenterLabel();
        LetterContent.SizeChanged += (_, _) => CenterLabel();
    }

    /// <summary>
    /// Positions <see cref="LetterContent"/> at the visual center of this control.
    /// Called when the control's width or the label text changes.
    /// </summary>
    private void CenterLabel()
    {
        // Constrain the label to the control's width so multi-word names fold
        // (wrap) onto multiple lines instead of overflowing across neighbours.
        // A floor keeps very narrow nodes from collapsing the text to nothing.
        double maxWidth = Math.Max(MinLabelWrapWidth, ActualWidth);
        LetterContent.Width = maxWidth;

        LetterContent.Measure(new Size(maxWidth, double.PositiveInfinity));
        double textWidth = LetterContent.DesiredSize.Width;
        double textHeight = LetterContent.DesiredSize.Height;

        double x = (ActualWidth - textWidth) / 2.0;
        double y = (ActualHeight - textHeight) / 2.0;

        Canvas.SetLeft(LetterContent, x);
        Canvas.SetTop(LetterContent, y);
    }

    /// <summary>
    /// Minimum width the label wraps within, so narrow nodes still fold long
    /// names onto a few lines rather than one character per line.
    /// </summary>
    private const double MinLabelWrapWidth = 54.0;

    #region Dependency Properties

    public static readonly DependencyProperty NodeProperty =
        DependencyProperty.Register(nameof(Node), typeof(ChantTimelineNode), typeof(TimelineNodeControl),
            new PropertyMetadata(null, OnNodeChanged));

    public ChantTimelineNode? Node
    {
        get => (ChantTimelineNode?)GetValue(NodeProperty);
        set => SetValue(NodeProperty, value);
    }

    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(TimelineNodeControl),
            new PropertyMetadata(false, OnIsSelectedChanged));

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public static readonly DependencyProperty TimelinePercentageProperty =
        DependencyProperty.Register(nameof(TimelinePercentage), typeof(double), typeof(TimelineNodeControl),
            new PropertyMetadata(0.0));

    public double TimelinePercentage
    {
        get => (double)GetValue(TimelinePercentageProperty);
        set => SetValue(TimelinePercentageProperty, value);
    }

    #endregion

    #region Events

    public event EventHandler<NodeClickedEventArgs>? Clicked;
    public event EventHandler<NodeClickedEventArgs>? DoubleClicked;
    public event EventHandler<NodeClickedEventArgs>? ContextMenuRequested;
    public event EventHandler<NodeDragEventArgs>? DragStarted;
    public event EventHandler<NodeDragEventArgs>? Dragging;
    public event EventHandler<NodeDragEventArgs>? DragEnded;
    public event EventHandler? MoraVociDropped;
    public event EventHandler<NodeResizeEventArgs>? ResizeStarted;
    public event EventHandler<NodeResizeEventArgs>? Resizing;
    public event EventHandler<NodeResizeEventArgs>? ResizeEnded;

    #endregion

    #region Property Changed Handlers

    private static void OnNodeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TimelineNodeControl control && e.NewValue is ChantTimelineNode node)
        {
            control.UpdateFromNode(node);
            control.MoraVociRightBorder.Visibility = node.HasMoraVoci ? Visibility.Visible : Visibility.Collapsed;

            node.PropertyChanged += (s, args) =>
            {
                // Update display when any property affecting label/letter changes
                if (args.PropertyName is nameof(ChantTimelineNode.PhraseComponent) or
                    nameof(ChantTimelineNode.Label) or
                    nameof(ChantTimelineNode.Letter))
                {
                    control.UpdateFromNode(node);
                }
                else if (args.PropertyName == nameof(ChantTimelineNode.HasMoraVoci))
                {
                    control.MoraVociRightBorder.Visibility = node.HasMoraVoci ? Visibility.Visible : Visibility.Collapsed;
                }
            };
        }
    }

    private void UpdateFromNode(ChantTimelineNode node)
    {
        // Suite root: while the timeline lane is disabled (i.e., creation has
        // not yet been enabled), blend the rectangle into the lane background.
        // The Name ID label is always shown so the user can see the title as
        // soon as it is entered, even before Mode/Rhythm enable the timeline.
        bool isSuiteRoot = node is ChantSuiteNode;
        bool blendIntoLane = isSuiteRoot && !IsEnabled;

        if (node.IsHole)
        {
            // A deleted-node artifact: faint ghost fill so the slot reads as a hole.
            ElementBorder.Background = HoleBackgroundBrush;
            ElementBorder.BorderBrush = HoleBorderBrush;
        }
        else
        {
            ElementBorder.Background = blendIntoLane ? LaneBackgroundBrush : NormalBackgroundBrush;
            ElementBorder.BorderBrush = blendIntoLane ? LaneBackgroundBrush : NormalBorderBrush;
        }

        // Full display label for a normal node; a HOLE shows NO text — it is an empty
        // placeholder whose slot could hold any of several components, so the deleted
        // node's old name must not linger on it.
        string labelText = node.IsHole ? string.Empty : node.Label;
        if (LetterContent is TextBlock textBlock)
        {
            textBlock.Text = labelText;
            textBlock.Foreground = NormalLabelBrush;
        }
        else
        {
            LetterContent.Text = labelText;
        }
        ElementBorder.ToolTip = GetComponentTooltip(node);
        UpdateDcseIndicators(node);
    }

    /// <summary>
    /// Gets a descriptive tooltip for the phrase component.
    /// Prioritizes PhraseTypeKind tooltip when available for genre-specific descriptions.
    /// Always begins with the display name.
    /// </summary>
    private static string GetComponentTooltip(ChantTimelineNode node)
    {
        if (node is ChantUnitNode unitNode)
        {
            return unitNode.ChantLevelKind.DisplayName();
        }

        // Use PhraseTypeKind registry tooltip when available (genre-specific)
        if (node is PhraseNode phraseNode && phraseNode.PhraseTypeKind.HasValue)
        {
            return PhraseTypeRegistry.GetToolTip(phraseNode.PhraseTypeKind.Value);
        }

        // Use MelodicSegmentKind tooltip when available
        if (node is WordNode wordNode)
        {
            return wordNode.MelodicSegment.GetDescription();
        }

        // Fall back to PhraseComponentKind tooltips (legacy)
        return node.PhraseComponent switch
        {
            // Initial phrases
            PhraseComponentKind.Intonation => "Intonation: Opens from finalis to tenor, establishing modal scale",
            PhraseComponentKind.DirectRecitation => "Direct Recitation: Begins on tenor, reserves melodic energy for later",
            PhraseComponentKind.Exclamatory => "Exclamatory: Emphatic opening from top of ambitus",

            // Medial phrases
            PhraseComponentKind.StableRecitation => "Stable Recitation: Maintains tenor with minor fluctuations",
            PhraseComponentKind.Progressive => "Progressive: Moves melodic focus from tenor toward confinalis",
            PhraseComponentKind.Elaborative => "Elaborative: Melismatic passage with higher note density",
            PhraseComponentKind.Parenthetical => "Parenthetical: Short formulaic insertion for minor clauses",

            // Terminal phrases
            PhraseComponentKind.Cadential => "Cadential: Standard conclusion descending to finalis",
            PhraseComponentKind.Transitional => "Transitional: Terminal shaped for psalm tone connection",
            PhraseComponentKind.MelismaticSummary => "Melismatic Summary: Ornate terminal summarizing preceding melodic content",

            // Connective phrases
            PhraseComponentKind.Bridge => "Bridge: Short transition resetting pitch between phrases",
            PhraseComponentKind.Iterative => "Iterative: Repeats preceding contour with new text",

            // Special
            PhraseComponentKind.Cauda => "Cauda: Special terminal marker with distinct modal profile",

            _ => node.Label
        };
    }

    /// <summary>
    /// Updates phrase-related visual indicators based on node position and type.
    /// </summary>
    private void UpdateDcseIndicators(ChantTimelineNode node)
    {
        // Prime Colon indicator: Show when this is the first initial phrase (head of timeline)
        // The opening phrase establishes all subsequent system parameters.
        bool isPrimeColon = node.IsHead && node.PhraseComponent.GetCategory() == PhraseCategory.Initial;
        if (FindName("FirstColonIndicator") is FrameworkElement firstColonIndicator)
        {
            firstColonIndicator.Visibility = isPrimeColon ? Visibility.Visible : Visibility.Collapsed;
        }

        // Terminal linkage indicator: Show when this is a Transitional with a following node
        // Transitional phrases are force-fit to subsequent Component's opening.
        bool hasTransitionalLink = node.PhraseComponent == PhraseComponentKind.Transitional && node.Next != null;
        if (FindName("DifferentiaLinkIndicator") is FrameworkElement differentiaLinkIndicator)
        {
            differentiaLinkIndicator.Visibility = hasTransitionalLink ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static void OnIsSelectedChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TimelineNodeControl control)
        {
            control.UpdateVisualState();
        }
    }

    private void UpdateVisualState()
    {
        if (_isResizing)
        {
            ElementBorder.BorderBrush = ResizingBrush;
        }
        else if (_isInResizeZone && IsMouseOver)
        {
            ElementBorder.BorderBrush = ResizeHoverBrush;
        }
        else if (IsSelected)
        {
            ElementBorder.BorderBrush = SelectedBorderBrush;
        }
        else if (IsMouseOver)
        {
            ElementBorder.BorderBrush = HoverBorderBrush;
        }
        else
        {
            // At rest: a hole keeps its dim ghost outline; otherwise the normal node border.
            ElementBorder.BorderBrush = Node?.IsHole == true ? HoleBorderBrush
                : NormalBorderBrush;
        }

        if (FindName("PercentageIndicator") is TextBlock percentageIndicator)
        {
            bool shouldShow = IsSelected || _isResizing || IsMouseOver;
            percentageIndicator.Visibility = shouldShow ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    #endregion

    #region Mouse Interaction

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        UpdateVisualState();
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isResizing)
        {
            _isInResizeZone = false;
            _resizeEdge = ResizeEdge.None;
            Cursor = Cursors.Hand;
        }

        UpdateVisualState();
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // The second press of a double-click opens the properties dialog. Handle it
        // here (not via the separate MouseDoubleClick event) so the resize-edge zone,
        // drag, and mouse capture below can never swallow it.
        if (e.ClickCount == 2)
        {
            DoubleClicked?.Invoke(this, new NodeClickedEventArgs(Node, Keyboard.Modifiers));
            e.Handled = true;
            return;
        }

        var localPos = e.GetPosition(this);
        var parentPos = e.GetPosition(Parent as IInputElement);
        var modifiers = Keyboard.Modifiers;

        // Arm (but do NOT engage) a resize if the press is on an edge zone. The
        // resize only starts once the pointer moves past the threshold in
        // OnMouseMove — so a plain click selects, and a double-click still opens
        // properties, instead of the press starting a micro-resize.
        _resizeEdge = GetResizeEdge(localPos);
        if (_resizeEdge != ResizeEdge.None && Node != null)
        {
            _resizeArmed = true;
            _resizeStartX = parentPos.X;
            _resizeStartDuration = Node.Duration;
            _resizePreviewDuration = Node.Duration;
            _resizeStartPixelsPerUnit = Node.Duration > 0.0001 ? (ActualWidth / Node.Duration) : 0;
        }

        _dragStartPoint = parentPos;
        Clicked?.Invoke(this, new NodeClickedEventArgs(Node, modifiers));

        CaptureMouse();
        e.Handled = true;
    }

    private ResizeEdge GetResizeEdge(Point localPos)
    {
        if (localPos.X <= ResizeEdgeThreshold)
            return ResizeEdge.Left;
        if (localPos.X >= ActualWidth - ResizeEdgeThreshold)
            return ResizeEdge.Right;
        return ResizeEdge.None;
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isResizing && Node != null)
        {
            _isResizing = false;
            _resizeArmed = false;
            ResizeEnded?.Invoke(this, new NodeResizeEventArgs(Node, _resizeStartDuration, _resizePreviewDuration, _resizeEdge == ResizeEdge.Left));
            _isInResizeZone = false;
            _resizeEdge = ResizeEdge.None;
            Cursor = Cursors.Hand;
            UpdateVisualState();
            ReleaseMouseCapture();
            return;
        }

        // Armed but never engaged (a plain click in an edge zone) — clear the arm.
        _resizeArmed = false;
        _resizeEdge = ResizeEdge.None;

        if (_isDragging)
        {
            DragEnded?.Invoke(this, new NodeDragEventArgs(Node, e.GetPosition(Parent as IInputElement)));
        }
        _isDragging = false;
        ReleaseMouseCapture();
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var localPos = e.GetPosition(this);
        var parentPos = e.GetPosition(Parent as IInputElement);

        // Engage a previously-armed resize once the pointer actually moves past the
        // threshold (the same gesture a drag uses). Until then a press in the edge
        // zone is just a click, so single-click selects and double-click opens.
        if (_resizeArmed && !_isResizing && e.LeftButton == MouseButtonState.Pressed && Node != null
            && Math.Abs(parentPos.X - _resizeStartX) > DragThreshold)
        {
            _isResizing = true;
            UpdateVisualState();
            ResizeStarted?.Invoke(this, new NodeResizeEventArgs(Node, _resizeStartDuration, _resizeStartDuration, _resizeEdge == ResizeEdge.Left));
        }

        // Handle active resizing
        if (_isResizing && e.LeftButton == MouseButtonState.Pressed && Node != null)
        {
            double deltaX = parentPos.X - _resizeStartX;

            double pixelsPerUnit = _resizeStartPixelsPerUnit > 0.0001
                ? _resizeStartPixelsPerUnit
                : 42.0;
            double durationDelta = deltaX / pixelsPerUnit;

            double newDuration;

            if (_resizeEdge == ResizeEdge.Right)
            {
                // Right edge resize: increase duration when dragging right
                newDuration = _resizeStartDuration + durationDelta;
            }
            else // ResizeEdge.Left
            {
                // Left edge resize: increase duration when dragging left (negative delta)
                newDuration = _resizeStartDuration - durationDelta;
            }

            // Clamp duration to minimum
            const double MinDuration = 0.2;
            if (newDuration < MinDuration)
            {
                newDuration = MinDuration;
            }

            _resizePreviewDuration = newDuration;

            // Update the visual control directly (timeline applies full proportional layout)
            double newWidth = newDuration * pixelsPerUnit;
            Width = newWidth;

            Resizing?.Invoke(this, new NodeResizeEventArgs(Node, _resizeStartDuration, newDuration, _resizeEdge == ResizeEdge.Left));
            e.Handled = true;
            return;
        }

        // Check for resize zone (both edges)
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            var edge = GetResizeEdge(localPos);

            if (edge != ResizeEdge.None)
            {
                if (!_isInResizeZone)
                {
                    _isInResizeZone = true;
                    Cursor = Cursors.SizeWE;
                    UpdateVisualState();
                }
            }
            else
            {
                if (_isInResizeZone)
                {
                    _isInResizeZone = false;
                    Cursor = Cursors.Hand;
                    UpdateVisualState();
                }
            }
            return;
        }

        // Handle normal dragging (but not for Cauda nodes - they cannot be repositioned,
        // and not while a resize is armed/active near an edge).
        if (!_isResizing && !_resizeArmed && Node?.IsCauda != true)
        {
            var delta = parentPos.X - _dragStartPoint.X;

            if (!_isDragging && Math.Abs(delta) > DragThreshold)
            {
                _isDragging = true;
                DragStarted?.Invoke(this, new NodeDragEventArgs(Node, parentPos));
            }

            if (_isDragging)
            {
                Dragging?.Invoke(this, new NodeDragEventArgs(Node, parentPos));
            }
        }
    }

    private void OnMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        ContextMenuRequested?.Invoke(this, new NodeClickedEventArgs(Node, Keyboard.Modifiers));
        e.Handled = true;
    }

    private void OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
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

public class NodeClickedEventArgs : EventArgs
{
    public ChantTimelineNode? Node { get; }
    public ModifierKeys Modifiers { get; }

    public NodeClickedEventArgs(ChantTimelineNode? node, ModifierKeys modifiers)
    {
        Node = node;
        Modifiers = modifiers;
    }
}

public class NodeDragEventArgs : EventArgs
{
    public ChantTimelineNode? Node { get; }
    public Point Position { get; }

    public NodeDragEventArgs(ChantTimelineNode? node, Point position)
    {
        Node = node;
        Position = position;
    }
}

public class NodeResizeEventArgs : EventArgs
{
    public ChantTimelineNode? Node { get; }
    public double OriginalDuration { get; }
    public double NewDuration { get; }
    public bool IsLeftEdge { get; }

    public NodeResizeEventArgs(ChantTimelineNode? node, double originalDuration, double newDuration, bool isLeftEdge)
    {
        Node = node;
        OriginalDuration = originalDuration;
        NewDuration = newDuration;
        IsLeftEdge = isLeftEdge;
    }
}

#endregion
