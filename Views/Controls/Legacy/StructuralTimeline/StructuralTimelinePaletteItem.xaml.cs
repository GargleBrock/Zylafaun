using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// A square draggable palette block representing a structural texture type.
/// Drag this onto the timeline to create a new structural element.
/// The label is displayed externally; this is just the draggable square.
/// Background remains black at all times.
/// </summary>
public partial class StructuralTimelinePaletteItem : UserControl
{
    private static readonly SolidColorBrush NormalBorderBrush = new(Color.FromRgb(0x5A, 0x5A, 0x5A));
    private static readonly SolidColorBrush HoverBorderBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly SolidColorBrush DraggingBorderBrush = new(Color.FromRgb(0x5E, 0xFC, 0xFF));

    private Point _dragStartPoint;
    private bool _isDragging;
    private const double DragThreshold = 3.0;

    static StructuralTimelinePaletteItem()
    {
        NormalBorderBrush.Freeze();
        HoverBorderBrush.Freeze();
        DraggingBorderBrush.Freeze();
    }

    public StructuralTimelinePaletteItem()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        MouseEnter += OnMouseEnter;
        MouseLeave += OnMouseLeave;
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        MouseMove += OnMouseMove;
        MouseLeftButtonUp += OnMouseLeftButtonUp;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Update letter after control is loaded to ensure XAML-set TextureKind is applied
        if (!IsMoraVoci)
        {
            UpdateLetterFromTextureKind();
        }
    }

    #region Dependency Properties

    public static readonly DependencyProperty TextureKindProperty =
        DependencyProperty.Register(nameof(TextureKind), typeof(StructuralTextureKind), typeof(StructuralTimelinePaletteItem),
            new PropertyMetadata(StructuralTextureKind.Neumatic, OnTextureKindChanged));

    public StructuralTextureKind TextureKind
    {
        get => (StructuralTextureKind)GetValue(TextureKindProperty);
        set => SetValue(TextureKindProperty, value);
    }

    public static readonly DependencyProperty IsMoraVociProperty =
        DependencyProperty.Register(nameof(IsMoraVoci), typeof(bool), typeof(StructuralTimelinePaletteItem),
            new PropertyMetadata(false, OnIsMoraVociChanged));

    /// <summary>
    /// When true, this palette item represents the special Mora Voci terminator.
    /// </summary>
    public bool IsMoraVoci
    {
        get => (bool)GetValue(IsMoraVociProperty);
        set => SetValue(IsMoraVociProperty, value);
    }

    #endregion

    #region Property Changed Handlers

    private static void OnTextureKindChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelinePaletteItem item)
        {
            item.UpdateLetterFromTextureKind();
        }
    }

    private void UpdateLetterFromTextureKind()
    {
        string letter = TextureKind switch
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

    private static void OnIsMoraVociChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelinePaletteItem item && (bool)e.NewValue)
        {
            item.ApplyMoraVociStyle();
        }
    }

    private void ApplyMoraVociStyle()
    {
        // Mora Voci: narrow white block, same height
        ItemBorder.Background = Brushes.White;
        ItemBorder.BorderBrush = Brushes.White;
        LetterContent.Visibility = Visibility.Collapsed;
        Width = 8;
    }

    #endregion

    #region Mouse Interaction - Drag to Timeline

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        if (!_isDragging && !IsMoraVoci)
        {
            // Only change border on hover, background stays black
            ItemBorder.BorderBrush = HoverBorderBrush;
        }
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isDragging && !IsMoraVoci)
        {
            ItemBorder.BorderBrush = NormalBorderBrush;
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(this);
        _isDragging = false;
        CaptureMouse();
        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _isDragging)
            return;

        var currentPoint = e.GetPosition(this);
        var delta = currentPoint - _dragStartPoint;

        // Start drag only after moving beyond threshold
        if (Math.Abs(delta.X) > DragThreshold || Math.Abs(delta.Y) > DragThreshold)
        {
            _isDragging = true;
            ReleaseMouseCapture();

            // Visual feedback during drag - only border changes
            if (!IsMoraVoci)
            {
                ItemBorder.BorderBrush = DraggingBorderBrush;
            }

            // Start drag-drop operation
            var data = new DataObject();

            if (IsMoraVoci)
            {
                data.SetData("MoraVoci", true);
            }
            else
            {
                data.SetData("StructuralTextureKind", TextureKind);
            }

            DragDrop.DoDragDrop(this, data, DragDropEffects.Copy);

            // Reset visual state after drag completes
            _isDragging = false;
            if (!IsMoraVoci)
            {
                ItemBorder.BorderBrush = NormalBorderBrush;
            }
        }
    }

    private void OnMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        bool wasDragging = _isDragging;
        ReleaseMouseCapture();
        _isDragging = false;

        // If we didn't drag, this was a click - raise the Clicked event
        if (!wasDragging && !IsMoraVoci)
        {
            Clicked?.Invoke(this, EventArgs.Empty);
        }
    }

    #endregion

    #region Events

    /// <summary>
    /// Raised when the palette item is clicked (not dragged).
    /// Used to append a new element to the end of the timeline.
    /// </summary>
    public event EventHandler? Clicked;

    #endregion
}
