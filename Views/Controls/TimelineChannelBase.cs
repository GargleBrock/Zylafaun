using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Zylafaun.Models;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Interface for all timeline channel types (notes, tempo, functions, etc.).
    /// Provides contract for horizontal synchronization (scroll/zoom) and measure line coordination.
    /// All timeline channels share the same time domain and viewport coordination.
    /// </summary>
    public interface ITimelineChannel
    {
        /// <summary>
/// Gets a human-readable name for this channel type (e.g., "Notes", "Tempo", "Tension").
    /// </summary>
        string ChannelTypeName { get; }

/// <summary>
        /// Gets or sets the composition context.
        /// </summary>
        Composition? Composition { get; set; }

        /// <summary>
        /// Normalized viewport center position (0.0 = left edge, 1.0 = right edge of content).
        /// Used to synchronize horizontal scrolling across all timeline channels.
        /// </summary>
        double ViewportCenterX01 { get; set; }

    /// <summary>
  /// Horizontal zoom scale in pixels per tick (or other time unit).
        /// Higher values = more zoomed in. Used to synchronize zoom across channels.
     /// </summary>
        double PixelsPerUnit { get; set; }

     /// <summary>
        /// Normalized positions of measure lines (0.0 to 1.0 along content width).
      /// Shared across all channels to ensure vertical alignment.
    /// </summary>
        IReadOnlyList<double>? MeasurePositions01 { get; set; }

        /// <summary>
   /// Global toggle for measure line visibility.
     /// </summary>
        bool ShowMeasureLines { get; set; }

   /// <summary>
      /// Renders the channel's content. Called when composition or viewport changes.
    /// </summary>
     void RenderContent();
    }

    /// <summary>
    /// Abstract base class for timeline channels implemented without XAML.
    /// Provides shared horizontal synchronization and measure line rendering.
    /// For XAML-based UserControls, implement ITimelineChannel directly instead.
    /// </summary>
    public abstract class TimelineChannelBase : UserControl, ITimelineChannel
    {
        #region Composition Context

        public static readonly DependencyProperty CompositionProperty = DependencyProperty.Register(
    nameof(Composition), 
            typeof(Composition), 
          typeof(TimelineChannelBase), 
  new PropertyMetadata(null, OnCompositionChanged));

  public Composition? Composition
      {
            get => (Composition?)GetValue(CompositionProperty);
         set => SetValue(CompositionProperty, value);
        }

  private static void OnCompositionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
  {
    if (d is TimelineChannelBase channel)
      {
                channel.OnCompositionChanged(e.OldValue as Composition, e.NewValue as Composition);
          }
        }

        /// <summary>
        /// Called when the composition changes. Override to refresh content.
        /// </summary>
        protected virtual void OnCompositionChanged(Composition? oldComposition, Composition? newComposition)
        {
            RenderContent();
        }

        #endregion

    #region Horizontal Viewport Synchronization

        /// <summary>
        /// Normalized viewport center position (0.0 = left edge, 1.0 = right edge of content).
        /// Used to synchronize horizontal scrolling across all timeline channels.
        /// </summary>
        public static readonly DependencyProperty ViewportCenterX01Property = DependencyProperty.Register(
      nameof(ViewportCenterX01),
     typeof(double),
            typeof(TimelineChannelBase),
            new PropertyMetadata(0.5, OnViewportChanged));

        public double ViewportCenterX01
      {
  get => (double)GetValue(ViewportCenterX01Property);
  set => SetValue(ViewportCenterX01Property, value);
      }

        /// <summary>
        /// Horizontal zoom scale in pixels per tick (or other time unit).
      /// Higher values = more zoomed in. Used to synchronize zoom across channels.
   /// </summary>
    public static readonly DependencyProperty PixelsPerUnitProperty = DependencyProperty.Register(
 nameof(PixelsPerUnit),
        typeof(double),
            typeof(TimelineChannelBase),
            new PropertyMetadata(100.0, OnViewportChanged));

        public double PixelsPerUnit
        {
            get => (double)GetValue(PixelsPerUnitProperty);
       set => SetValue(PixelsPerUnitProperty, value);
        }

        private static void OnViewportChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
 {
        if (d is TimelineChannelBase channel)
     {
    channel.OnViewportChanged();
   }
   }

        /// <summary>
        /// Called when viewport properties change. Override to update scrolling/zoom.
      /// </summary>
        protected virtual void OnViewportChanged()
        {
       // Default: no-op. Derived classes implement viewport tracking.
        }

        #endregion

        #region Measure Lines

     /// <summary>
        /// Normalized positions of measure lines (0.0 to 1.0 along content width).
        /// Shared across all channels to ensure vertical alignment.
    /// </summary>
        public static readonly DependencyProperty MeasurePositions01Property = DependencyProperty.Register(
   nameof(MeasurePositions01),
     typeof(IReadOnlyList<double>),
            typeof(TimelineChannelBase),
  new PropertyMetadata(null, OnMeasureLinesChanged));

        public IReadOnlyList<double>? MeasurePositions01
    {
      get => (IReadOnlyList<double>?)GetValue(MeasurePositions01Property);
            set => SetValue(MeasurePositions01Property, value);
        }

        /// <summary>
        /// Global toggle for measure line visibility.
 /// Can be overridden per-channel if needed.
        /// </summary>
        public static readonly DependencyProperty ShowMeasureLinesProperty = DependencyProperty.Register(
  nameof(ShowMeasureLines),
            typeof(bool),
            typeof(TimelineChannelBase),
            new PropertyMetadata(true, OnMeasureLinesChanged));

        public bool ShowMeasureLines
   {
            get => (bool)GetValue(ShowMeasureLinesProperty);
     set => SetValue(ShowMeasureLinesProperty, value);
        }

      private static void OnMeasureLinesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
      if (d is TimelineChannelBase channel)
       {
      channel.OnMeasureLinesChanged();
      }
        }

        /// <summary>
 /// Called when measure line properties change. Override to redraw lines.
        /// </summary>
        protected virtual void OnMeasureLinesChanged()
        {
            // Default: no-op. Derived classes implement measure line drawing.
        }

   /// <summary>
     /// Standardized measure line rendering into a given canvas.
        /// Can be called from derived classes or overridden for custom styling.
    /// </summary>
        /// <param name="canvas">Canvas to draw lines into</param>
        /// <param name="canvasWidth">Width of the canvas</param>
   /// <param name="canvasHeight">Height of the canvas</param>
        /// <param name="lineColor">Color for measure lines (default: medium gray)</param>
    protected virtual void DrawMeasureLines(Canvas canvas, double canvasWidth, double canvasHeight, Color? lineColor = null)
     {
      canvas.Children.Clear();

        if (!ShowMeasureLines || MeasurePositions01 == null || MeasurePositions01.Count == 0)
  return;

    var brush = new SolidColorBrush(lineColor ?? Color.FromRgb(110, 110, 110));
            brush.Freeze();

            foreach (var pos01 in MeasurePositions01)
   {
  double x = pos01 * canvasWidth;
      var line = new Line
 {
          X1 = x,
    X2 = x,
          Y1 = 0,
     Y2 = canvasHeight,
  Stroke = brush,
       StrokeThickness = 1
    };
     canvas.Children.Add(line);
          }
        }

        #endregion

        #region Abstract Members

        /// <summary>
        /// Gets a human-readable name for this channel type (e.g., "Notes", "Tempo", "Tension").
        /// </summary>
        public abstract string ChannelTypeName { get; }

        /// <summary>
        /// Renders the channel's content. Called when composition or viewport changes.
    /// Derived classes must implement their specific rendering logic.
        /// </summary>
    public abstract void RenderContent();

   #endregion

        #region Constructor

        protected TimelineChannelBase()
        {
 // Base initialization
   Loaded += (_, __) =>
   {
         if (IsLoaded)
     {
      RenderContent();
     }
            };
        }

        #endregion
    }

    /// <summary>
    /// Helper class providing shared dependency property registration for XAML-based timeline channels.
    /// Use this to avoid duplicating property definitions across UserControl-based channels.
    /// </summary>
    public static class TimelineChannelProperties
    {
        public static readonly DependencyProperty CompositionProperty = DependencyProperty.RegisterAttached(
            "Composition", typeof(Composition), typeof(TimelineChannelProperties), new PropertyMetadata(null));

   public static readonly DependencyProperty ViewportCenterX01Property = DependencyProperty.RegisterAttached(
            "ViewportCenterX01", typeof(double), typeof(TimelineChannelProperties), new PropertyMetadata(0.5));

        public static readonly DependencyProperty PixelsPerUnitProperty = DependencyProperty.RegisterAttached(
 "PixelsPerUnit", typeof(double), typeof(TimelineChannelProperties), new PropertyMetadata(100.0));

        public static readonly DependencyProperty MeasurePositions01Property = DependencyProperty.RegisterAttached(
            "MeasurePositions01", typeof(IReadOnlyList<double>), typeof(TimelineChannelProperties), new PropertyMetadata(null));

        public static readonly DependencyProperty ShowMeasureLinesProperty = DependencyProperty.RegisterAttached(
            "ShowMeasureLines", typeof(bool), typeof(TimelineChannelProperties), new PropertyMetadata(true));

        public static void SetComposition(UIElement element, Composition? value) => element.SetValue(CompositionProperty, value);
        public static Composition? GetComposition(UIElement element) => (Composition?)element.GetValue(CompositionProperty);

        public static void SetViewportCenterX01(UIElement element, double value) => element.SetValue(ViewportCenterX01Property, value);
        public static double GetViewportCenterX01(UIElement element) => (double)element.GetValue(ViewportCenterX01Property);

        public static void SetPixelsPerUnit(UIElement element, double value) => element.SetValue(PixelsPerUnitProperty, value);
        public static double GetPixelsPerUnit(UIElement element) => (double)element.GetValue(PixelsPerUnitProperty);

        public static void SetMeasurePositions01(UIElement element, IReadOnlyList<double>? value) => element.SetValue(MeasurePositions01Property, value);
        public static IReadOnlyList<double>? GetMeasurePositions01(UIElement element) => (IReadOnlyList<double>?)element.GetValue(MeasurePositions01Property);

        public static void SetShowMeasureLines(UIElement element, bool value) => element.SetValue(ShowMeasureLinesProperty, value);
        public static bool GetShowMeasureLines(UIElement element) => (bool)element.GetValue(ShowMeasureLinesProperty);
    }
}
