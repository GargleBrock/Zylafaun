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

    // Category colors for text (revealed on palette hover)
    private static readonly SolidColorBrush NormalTextBrush = Brushes.White;
    private static readonly SolidColorBrush DimmedTextBrush = new(Color.FromRgb(0x70, 0x70, 0x70));         // Dimmed when not frequent
    private static readonly SolidColorBrush InitialCategoryBrush = new(Color.FromRgb(0x8B, 0xC3, 0x4A));    // Green - establishment
    private static readonly SolidColorBrush MedialCategoryBrush = new(Color.FromRgb(0x42, 0xA5, 0xF5));     // Blue - development
    private static readonly SolidColorBrush TerminalCategoryBrush = new(Color.FromRgb(0xFF, 0xA7, 0x26));   // Orange - closure
    private static readonly SolidColorBrush ConnectiveCategoryBrush = new(Color.FromRgb(0xAB, 0x47, 0xBC)); // Purple - transition
    private static readonly SolidColorBrush FrequentBorderBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));     // Teal accent for frequent items

    private Point _dragStartPoint;
    private bool _isDragging;
    private const double DragThreshold = 3.0;

    static StructuralTimelinePaletteItem()
    {
        NormalBorderBrush.Freeze();
        HoverBorderBrush.Freeze();
        DraggingBorderBrush.Freeze();
        DimmedTextBrush.Freeze();
        InitialCategoryBrush.Freeze();
        MedialCategoryBrush.Freeze();
        TerminalCategoryBrush.Freeze();
        ConnectiveCategoryBrush.Freeze();
        FrequentBorderBrush.Freeze();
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
        // Update letter after control is loaded to ensure XAML-set properties are applied
        if (!IsMoraVoci)
        {
            // Prefer PhraseComponent if set, otherwise fall back to TextureKind
            if (PhraseComponent.HasValue)
                UpdateLetterFromPhraseComponent();
            else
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

    public static readonly DependencyProperty PhraseComponentProperty =
        DependencyProperty.Register(nameof(PhraseComponent), typeof(PhraseComponentKind?), typeof(StructuralTimelinePaletteItem),
            new PropertyMetadata(null, OnPhraseComponentChanged));

    /// <summary>
    /// The phrase component kind this palette item represents (new architecture).
    /// When set, this takes precedence over TextureKind for display and drag data.
    /// </summary>
    public PhraseComponentKind? PhraseComponent
    {
        get => (PhraseComponentKind?)GetValue(PhraseComponentProperty);
        set => SetValue(PhraseComponentProperty, value);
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

    public static readonly DependencyProperty IsFrequentInGenreProperty =
        DependencyProperty.Register(nameof(IsFrequentInGenre), typeof(bool), typeof(StructuralTimelinePaletteItem),
            new PropertyMetadata(false, OnIsFrequentInGenreChanged));

    /// <summary>
    /// When true, this phrase type is frequently used in the current genre.
    /// Affects visual presentation when palette hover reveals category colors.
    /// </summary>
    public bool IsFrequentInGenre
    {
        get => (bool)GetValue(IsFrequentInGenreProperty);
        set => SetValue(IsFrequentInGenreProperty, value);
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
        LabelText.Text = letter;
    }

    private static void OnPhraseComponentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelinePaletteItem item && e.NewValue is PhraseComponentKind)
        {
            item.UpdateLetterFromPhraseComponent();
        }
    }

    private void UpdateLetterFromPhraseComponent()
    {
        if (PhraseComponent is not PhraseComponentKind component)
            return;

        LabelText.Text = component.GetDisplayName();
    }

    /// <summary>
    /// Called by the parent palette container when mouse enters/leaves the palette area.
    /// Reveals category-specific text colors when hovering over the palette.
    /// Non-frequent items are dimmed when a genre has frequent types defined.
    /// </summary>
    /// <param name="isPaletteHovered">True when mouse is over the palette area.</param>
    /// <param name="hasGenreFrequencyData">True when the current genre has frequency data (dims non-frequent items).</param>
    public void SetPaletteHoverState(bool isPaletteHovered, bool hasGenreFrequencyData = false)
    {
        if (IsMoraVoci || PhraseComponent is not PhraseComponentKind component)
            return;

        if (isPaletteHovered)
        {
            // When genre has frequency data, dim non-frequent items
            bool shouldDim = hasGenreFrequencyData && !IsFrequentInGenre;

            if (shouldDim)
            {
                // Non-frequent items get dimmed text
                LabelText.Foreground = DimmedTextBrush;
            }
            else
            {
                // Frequent items (or no genre data) get full category color
                LabelText.Foreground = component.GetCategory() switch
                {
                    PhraseCategory.Initial => InitialCategoryBrush,
                    PhraseCategory.Medial => MedialCategoryBrush,
                    PhraseCategory.Terminal => TerminalCategoryBrush,
                    PhraseCategory.Connective => ConnectiveCategoryBrush,
                    _ => NormalTextBrush
                };
            }

            // Frequent items get highlighted border when genre data is present
            if (hasGenreFrequencyData && IsFrequentInGenre)
            {
                ItemBorder.BorderBrush = FrequentBorderBrush;
            }
        }
        else
        {
            LabelText.Foreground = NormalTextBrush;
            ItemBorder.BorderBrush = NormalBorderBrush;
        }
    }

    private static void OnIsMoraVociChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StructuralTimelinePaletteItem item && (bool)e.NewValue)
        {
            item.ApplyMoraVociStyle();
        }
    }

    private static void OnIsFrequentInGenreChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        // Visual update happens through SetPaletteHoverState when palette is hovered
        // No immediate action needed - the hover state will pick up the new value
    }

    private void ApplyMoraVociStyle()
    {
        // Mora Voci: narrow white block, same height
        ItemBorder.Background = Brushes.White;
        ItemBorder.BorderBrush = Brushes.White;
        LabelText.Visibility = Visibility.Collapsed;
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
            else if (PhraseComponent.HasValue)
            {
                data.SetData("PhraseComponentKind", PhraseComponent.Value);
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
