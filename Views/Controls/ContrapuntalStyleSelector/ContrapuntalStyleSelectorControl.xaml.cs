using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Zylafaun.Views.Controls.ContrapuntalStyleSelector;

/// <summary>
/// A vertical image-strip selector for contrapuntal texture frames.
/// Displays a 3-frame-high viewport with smooth continuous scrolling.
/// The center frame is fully visible on a black background; the top and bottom
/// frames have gradient overlays fading from transparent to light gray (top to bottom).
/// Position is a continuous real value in [1, FrameCount], clamped at both termini.
/// Click any visible frame to snap it to center.
/// </summary>
public partial class ContrapuntalStyleSelectorControl : UserControl
{
    private const int FrameCount = 22;
    private const double FastScrollStep = 0.3;

    /// <summary>Unmodified-wheel step: fine, for dialing the interleave ratio between two textures.</summary>
    private const double FineScrollStep = 0.05;

    private readonly List<Image> _frameImages = new(FrameCount);

    #region Dependency Properties

    /// <summary>
    /// The continuous real-valued position indicating which frame is centered.
    /// Range [1, <see cref="FrameCount"/>]. Fractional values place the viewport
    /// between two frames.
    /// </summary>
    public static readonly DependencyProperty PositionProperty =
        DependencyProperty.Register(
            nameof(Position),
            typeof(double),
            typeof(ContrapuntalStyleSelectorControl),
            new FrameworkPropertyMetadata(
                1.0,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnPositionChanged,
                CoercePosition));

    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    private static void OnPositionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((ContrapuntalStyleSelectorControl)d).UpdateStripPosition();
    }

    private static object CoercePosition(DependencyObject d, object value)
    {
        return Math.Clamp((double)value, 1.0, FrameCount);
    }

    /// <summary>
    /// The 1-based index of the currently selected (centered and snapped) frame,
    /// or 0 if no frame is selected (scrolling between frames).
    /// </summary>
    private static readonly DependencyPropertyKey SelectedFrameIndexPropertyKey =
        DependencyProperty.RegisterReadOnly(
            nameof(SelectedFrameIndex),
            typeof(int),
            typeof(ContrapuntalStyleSelectorControl),
            new FrameworkPropertyMetadata(0));

    public static readonly DependencyProperty SelectedFrameIndexProperty =
        SelectedFrameIndexPropertyKey.DependencyProperty;

    public int SelectedFrameIndex
    {
        get => (int)GetValue(SelectedFrameIndexProperty);
        private set => SetValue(SelectedFrameIndexPropertyKey, value);
    }

    #endregion

    public ContrapuntalStyleSelectorControl()
    {
        InitializeComponent();
        LoadFrames();
        SizeChanged += (_, _) => UpdateFrameLayout();
    }

    private void LoadFrames()
    {
        for (int i = 1; i <= FrameCount; i++)
        {
            var uri = new Uri(
                $"pack://application:,,,/Resources/OrganumSelectorFrames/Organum%20Selector%20Control%20{i}.png",
                UriKind.Absolute);

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = uri;
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            var image = new Image
            {
                Source = bitmap,
                Stretch = Stretch.Uniform,
                UseLayoutRounding = true
            };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

            _frameImages.Add(image);
            ImageCanvas.Children.Add(image);
        }
    }

    private void UpdateFrameLayout()
    {
        if (ActualWidth <= 0) return;

        // Derive frame height from the first image's native aspect ratio so
        // frames fit the control width with no extra spacing.
        double frameHeight;
        if (_frameImages.Count > 0 && _frameImages[0].Source is BitmapSource bmp && bmp.PixelHeight > 0)
        {
            double aspect = (double)bmp.PixelWidth / bmp.PixelHeight;
            frameHeight = ActualWidth / aspect;
        }
        else
        {
            frameHeight = ActualHeight / 3.0;
        }

        for (int i = 0; i < _frameImages.Count; i++)
        {
            _frameImages[i].Width = ActualWidth;
            _frameImages[i].Height = frameHeight;
            Canvas.SetLeft(_frameImages[i], 0);
            Canvas.SetTop(_frameImages[i], i * frameHeight);
        }

        // Viewport must be exactly 3 frames tall
        MainGrid.Height = frameHeight * 3.0;

        CenterHighlight.Height = frameHeight;

        TopGradient.Height = frameHeight;
        BottomGradient.Height = frameHeight;

        UpdateStripPosition();
    }

    private double GetFrameHeight()
    {
        if (ActualWidth <= 0) return 0;
        if (_frameImages.Count > 0 && _frameImages[0].Source is BitmapSource bmp && bmp.PixelHeight > 0)
        {
            return ActualWidth / ((double)bmp.PixelWidth / bmp.PixelHeight);
        }
        return ActualHeight / 3.0;
    }

    private const double SnapEpsilon = 0.005;

    private void UpdateStripPosition()
    {
        double frameHeight = GetFrameHeight();
        if (frameHeight <= 0) return;

        // Snap to the nearest integer when very close, so the highlight locks in.
        double nearest = Math.Round(Position);
        bool isSnapped = Math.Abs(Position - nearest) < SnapEpsilon;
        if (isSnapped && Position != nearest)
        {
            Position = nearest;
            return; // re-entrant via OnPositionChanged
        }

        // Frame i (1-indexed) top is at (i-1)*frameHeight in strip coords.
        // Viewport center is at 1.5 * frameHeight. To center frame at Position:
        StripTransform.Y = 1.5 * frameHeight - (Position - 1.0) * frameHeight - frameHeight * 0.5;

        // Show highlight overlay when snapped to an integer position
        CenterHighlight.Visibility = isSnapped
            ? Visibility.Visible
            : Visibility.Collapsed;

        SelectedFrameIndex = isSnapped ? (int)nearest : 0;
    }

    private void OnMouseWheel(object sender, MouseWheelEventArgs e)
    {
        double notches = e.Delta / 120.0;
        double frameHeight = GetFrameHeight();
        double step;

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            // Shift+wheel: FAST — one whole texture (frame) per notch.
            step = 1.0;
        }
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            // Ctrl+wheel: one pixel per notch (ultra-fine).
            step = frameHeight > 0 ? 1.0 / frameHeight : FastScrollStep;
        }
        else
        {
            // Unmodified wheel: fine — five one-hundredths per notch.
            step = FineScrollStep;
        }

        Position = Math.Clamp(Position - notches * step, 1.0, FrameCount);
        e.Handled = true;
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        double frameHeight = GetFrameHeight();
        if (frameHeight <= 0) return;
        // Convert click viewport-Y to strip-Y, then to 1-indexed frame number.
        Point clickPoint = e.GetPosition(this);
        double stripY = clickPoint.Y - StripTransform.Y;
        double clickedIndex = Math.Floor(stripY / frameHeight) + 1.0;
        Position = Math.Clamp(clickedIndex, 1.0, FrameCount);
        e.Handled = true;
    }
}
