using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Data point for the distribution graph.
    /// </summary>
    public sealed record DistributionPoint(double Position, double Weight);

    /// <summary>
    /// A control that displays a distribution graph with four scroll-wheel thumb dials:
    /// - Left side: Primary and Secondary parameter dials
    /// - Right side: Upper and Lower bound dials
    /// The graph shows vertical bars for each distribution point with optional range highlighting.
    /// </summary>
    public partial class DistributionRangeControl : UserControl
    {
        private static readonly SolidColorBrush BarBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
        private static readonly SolidColorBrush DimmedBarBrush = new(Color.FromRgb(0x40, 0x60, 0x60));
        private static readonly SolidColorBrush HighlightBrush = new(Color.FromArgb(0x40, 0x02, 0xD1, 0xD4));
        private static readonly SolidColorBrush CenterLineBrush = new(Color.FromRgb(0xFF, 0xFF, 0x00)); // Yellow
        private static readonly SolidColorBrush CursorOverlayBrush = new(Color.FromArgb(0xCC, 0xFF, 0xFF, 0x00)); // Transparent yellow
        private static readonly SolidColorBrush DimmedCursorOverlayBrush = new(Color.FromArgb(0x66, 0x88, 0x88, 0x88)); // Dim gray
        private static readonly SolidColorBrush CurveFillBrush = new(Color.FromArgb(0x30, 0x80, 0x80, 0x80)); // Transparent gray for curve fill
        private static readonly SolidColorBrush HistogramStrokeBrush = new(Color.FromArgb(0x80, 0x02, 0xD1, 0xD4)); // Semi-transparent cyan for histogram

        private ScrollWheelThumbDial? _activeDial;
        private string? _savedOverlayText;
        private Brush? _savedOverlayBrush;
        private Visibility _savedOverlayVisibility;
        private bool _isTrackingCursor;

        static DistributionRangeControl()
        {
            BarBrush.Freeze();
            DimmedBarBrush.Freeze();
            HighlightBrush.Freeze();
            CenterLineBrush.Freeze();
            CursorOverlayBrush.Freeze();
            DimmedCursorOverlayBrush.Freeze();
            CurveFillBrush.Freeze();
            HistogramStrokeBrush.Freeze();
        }

        public DistributionRangeControl()
        {
            InitializeComponent();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            // Validate required properties
            if (string.IsNullOrEmpty(DomainLabel))
            {
                throw new InvalidOperationException(
                    $"DistributionRangeControl requires DomainLabel to be set. " +
                    $"Specify the dimension of the x-axis (e.g., DomainLabel=\"Degree\").");
            }

            // Wire up dial activation events
            WireDialEvents(PrimaryDial, PrimaryParameterLabel);
            WireDialEvents(SecondaryDial, SecondaryParameterLabel);
            WireDialEvents(UpperBoundDial, UpperBoundLabel);
            WireDialEvents(LowerBoundDial, LowerBoundLabel);
        }

        private void WireDialEvents(ScrollWheelThumbDial dial, string label)
        {
            dial.IsActiveChanged += (s, isActive) => OnDialActiveChanged(dial, label, isActive);
            dial.ValueChangedWhileActive += (s, _) => UpdateOverlay(dial, label);
        }

        private void OnDialActiveChanged(ScrollWheelThumbDial dial, string label, bool isActive)
        {
            if (isActive)
            {
                // Deactivate any previously active dial
                if (_activeDial != null && _activeDial != dial)
                {
                    _activeDial.IsActive = false;
                }
                _activeDial = dial;
                UpdateOverlay(dial, label);
            }
            else
            {
                if (_activeDial == dial)
                {
                    _activeDial = null;
                    HideOverlay();
                }
            }
        }

        private void UpdateOverlay(ScrollWheelThumbDial dial, string label)
        {
            if (!_isTrackingCursor)
            {
                // Use mixed fonts for M₀ label (Bell MT italic) vs value (Consolas)
                ActiveValueOverlay.Inlines.Clear();

                var labelRun = new System.Windows.Documents.Run(label)
                {
                    FontFamily = new FontFamily("Bell MT, Palatino Linotype, Times New Roman"),
                    FontStyle = FontStyles.Italic
                };
                var valueRun = new System.Windows.Documents.Run($": {dial.DisplayValue}")
                {
                    FontFamily = new FontFamily("Consolas"),
                    FontStyle = FontStyles.Normal
                };

                ActiveValueOverlay.Inlines.Add(labelRun);
                ActiveValueOverlay.Inlines.Add(valueRun);
                ActiveValueOverlay.Foreground = new SolidColorBrush(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF));
                ActiveValueOverlay.Visibility = Visibility.Visible;
            }
        }

        private void HideOverlay()
        {
            if (!_isTrackingCursor)
            {
                ActiveValueOverlay.Visibility = Visibility.Collapsed;
            }
        }

        #region Cursor Tracking

        private void GraphContainer_MouseEnter(object sender, MouseEventArgs e)
        {
            // Save current overlay state
            _savedOverlayText = ActiveValueOverlay.Text;
            _savedOverlayBrush = ActiveValueOverlay.Foreground;
            _savedOverlayVisibility = ActiveValueOverlay.Visibility;
            _isTrackingCursor = true;

            UpdateCursorPosition(e.GetPosition(GraphCanvas));
        }

        private void GraphContainer_MouseLeave(object sender, MouseEventArgs e)
        {
            ExitCursorTracking();
        }

        private void ExitCursorTracking()
        {
            _isTrackingCursor = false;

            // Restore cursor
            GraphContainer.Cursor = Cursors.Arrow;

            // Restore previous overlay state
            ActiveValueOverlay.Text = _savedOverlayText ?? string.Empty;
            ActiveValueOverlay.Foreground = _savedOverlayBrush ?? new SolidColorBrush(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF));
            ActiveValueOverlay.Visibility = _savedOverlayVisibility;
        }

        private void GraphContainer_MouseMove(object sender, MouseEventArgs e)
        {
            if (_isTrackingCursor)
            {
                UpdateCursorPosition(e.GetPosition(GraphCanvas));
            }
        }

        private void UpdateCursorPosition(Point position)
        {
            double canvasWidth = GraphCanvas.ActualWidth;
            double canvasHeight = GraphCanvas.ActualHeight;

            if (canvasWidth <= 0 || canvasHeight <= 0)
            {
                return;
            }

            // Domain calculation
            double minPos = LowerBoundMinimum;
            double maxPos = UpperBoundMaximum;
            double posRange = maxPos - minPos;

            if (posRange <= 0)
            {
                return;
            }

            // Calculate domain value from X position
            double normalizedX = Math.Clamp((position.X - 5) / (canvasWidth - 10), 0, 1);
            double domainValue = minPos + normalizedX * posRange;

            // Check if in shaded (out of bounds) region
            bool inShadedRegion = domainValue < LowerBoundValue || domainValue > UpperBoundValue;

            // Always show crosshairs cursor in graph area
            GraphContainer.Cursor = Cursors.Cross;

            // Calculate range (weight) value at this position using Gaussian
            double center = PrimaryParameterValue;
            double sigma = Math.Max(SecondaryParameterValue, 0.1);
            double weight = ComputeGaussianWeight(domainValue, center, sigma);

            // Format display
            string domainStr = BoundsUseInteger ? $"{domainValue:F0}" : $"{domainValue:F2}";
            string rangeStr = $"{weight:F3}";

            string domainName = DomainLabel ?? "X";
            ActiveValueOverlay.Text = $"{domainName}: {domainStr}  P: {rangeStr}";
            ActiveValueOverlay.Visibility = Visibility.Visible;

            // Use yellow in active region, dim gray in shaded region
            ActiveValueOverlay.Foreground = inShadedRegion ? DimmedCursorOverlayBrush : CursorOverlayBrush;
        }

        #endregion

        #region Distribution Data

        public static readonly DependencyProperty DistributionProperty =
            DependencyProperty.Register(
                nameof(Distribution),
                typeof(ObservableCollection<DistributionPoint>),
                typeof(DistributionRangeControl),
                new PropertyMetadata(null, OnDistributionChanged));

        public ObservableCollection<DistributionPoint> Distribution
        {
            get => (ObservableCollection<DistributionPoint>)GetValue(DistributionProperty);
            set => SetValue(DistributionProperty, value);
        }

        private static void OnDistributionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DistributionRangeControl control)
            {
                if (e.OldValue is INotifyCollectionChanged oldCollection)
                {
                    oldCollection.CollectionChanged -= control.OnDistributionCollectionChanged;
                }
                if (e.NewValue is INotifyCollectionChanged newCollection)
                {
                    newCollection.CollectionChanged += control.OnDistributionCollectionChanged;
                }
                control.RedrawGraph();
            }
        }

        private void OnDistributionCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            RedrawGraph();
        }

        #endregion

        #region Right Side: Bound Dials

        public static readonly DependencyProperty UpperBoundValueProperty =
            DependencyProperty.Register(nameof(UpperBoundValue), typeof(double), typeof(DistributionRangeControl),
                new FrameworkPropertyMetadata(10.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundsChanged));
        public double UpperBoundValue { get => (double)GetValue(UpperBoundValueProperty); set => SetValue(UpperBoundValueProperty, value); }

        public static readonly DependencyProperty UpperBoundMinimumProperty =
            DependencyProperty.Register(nameof(UpperBoundMinimum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(0.0));
        public double UpperBoundMinimum { get => (double)GetValue(UpperBoundMinimumProperty); set => SetValue(UpperBoundMinimumProperty, value); }

        public static readonly DependencyProperty UpperBoundMaximumProperty =
            DependencyProperty.Register(nameof(UpperBoundMaximum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(20.0));
        public double UpperBoundMaximum { get => (double)GetValue(UpperBoundMaximumProperty); set => SetValue(UpperBoundMaximumProperty, value); }

        public static readonly DependencyProperty UpperBoundStepProperty =
            DependencyProperty.Register(nameof(UpperBoundStep), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(1.0));
        public double UpperBoundStep { get => (double)GetValue(UpperBoundStepProperty); set => SetValue(UpperBoundStepProperty, value); }

        public static readonly DependencyProperty UpperBoundLabelProperty =
            DependencyProperty.Register(nameof(UpperBoundLabel), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Max"));
        public string UpperBoundLabel { get => (string)GetValue(UpperBoundLabelProperty); set => SetValue(UpperBoundLabelProperty, value); }

        public static readonly DependencyProperty UpperBoundToolTipProperty =
            DependencyProperty.Register(nameof(UpperBoundToolTip), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Upper bound"));
        public string UpperBoundToolTip { get => (string)GetValue(UpperBoundToolTipProperty); set => SetValue(UpperBoundToolTipProperty, value); }

        public static readonly DependencyProperty LowerBoundValueProperty =
            DependencyProperty.Register(nameof(LowerBoundValue), typeof(double), typeof(DistributionRangeControl),
                new FrameworkPropertyMetadata(-10.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnBoundsChanged));
        public double LowerBoundValue { get => (double)GetValue(LowerBoundValueProperty); set => SetValue(LowerBoundValueProperty, value); }

        public static readonly DependencyProperty LowerBoundMinimumProperty =
            DependencyProperty.Register(nameof(LowerBoundMinimum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(-20.0));
        public double LowerBoundMinimum { get => (double)GetValue(LowerBoundMinimumProperty); set => SetValue(LowerBoundMinimumProperty, value); }

        public static readonly DependencyProperty LowerBoundMaximumProperty =
            DependencyProperty.Register(nameof(LowerBoundMaximum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(0.0));
        public double LowerBoundMaximum { get => (double)GetValue(LowerBoundMaximumProperty); set => SetValue(LowerBoundMaximumProperty, value); }

        public static readonly DependencyProperty LowerBoundStepProperty =
            DependencyProperty.Register(nameof(LowerBoundStep), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(1.0));
        public double LowerBoundStep { get => (double)GetValue(LowerBoundStepProperty); set => SetValue(LowerBoundStepProperty, value); }

        public static readonly DependencyProperty LowerBoundLabelProperty =
            DependencyProperty.Register(nameof(LowerBoundLabel), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Min"));
        public string LowerBoundLabel { get => (string)GetValue(LowerBoundLabelProperty); set => SetValue(LowerBoundLabelProperty, value); }

        public static readonly DependencyProperty LowerBoundToolTipProperty =
            DependencyProperty.Register(nameof(LowerBoundToolTip), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Lower bound"));
        public string LowerBoundToolTip { get => (string)GetValue(LowerBoundToolTipProperty); set => SetValue(LowerBoundToolTipProperty, value); }

        public static readonly DependencyProperty BoundsUseIntegerProperty =
            DependencyProperty.Register(nameof(BoundsUseInteger), typeof(bool), typeof(DistributionRangeControl), new PropertyMetadata(true));
        public bool BoundsUseInteger { get => (bool)GetValue(BoundsUseIntegerProperty); set => SetValue(BoundsUseIntegerProperty, value); }

        public static readonly DependencyProperty BoundsDecimalPlacesProperty =
            DependencyProperty.Register(nameof(BoundsDecimalPlaces), typeof(int), typeof(DistributionRangeControl), new PropertyMetadata(0));
        public int BoundsDecimalPlaces { get => (int)GetValue(BoundsDecimalPlacesProperty); set => SetValue(BoundsDecimalPlacesProperty, value); }


        public static readonly DependencyProperty DomainLabelProperty =
            DependencyProperty.Register(nameof(DomainLabel), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata(null));
        public string DomainLabel { get => (string)GetValue(DomainLabelProperty); set => SetValue(DomainLabelProperty, value); }

        /// <summary>
        /// When set, histogram bars are displayed in this order (left-to-right by preference).
        /// The list contains domain values (degrees) in order of preference (first = most preferred).
        /// </summary>
        public static readonly DependencyProperty PreferenceOrderProperty =
            DependencyProperty.Register(nameof(PreferenceOrder), typeof(IReadOnlyList<int>), typeof(DistributionRangeControl),
                new PropertyMetadata(null, OnPreferenceOrderChanged));
        public IReadOnlyList<int>? PreferenceOrder 
        { 
            get => (IReadOnlyList<int>?)GetValue(PreferenceOrderProperty); 
            set => SetValue(PreferenceOrderProperty, value); 
        }

        private static void OnPreferenceOrderChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DistributionRangeControl control)
            {
                control.RedrawGraph();
            }
        }

        #endregion

        #region Left Side: Primary Parameter Dial

        public static readonly DependencyProperty PrimaryParameterValueProperty =
            DependencyProperty.Register(nameof(PrimaryParameterValue), typeof(double), typeof(DistributionRangeControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnPrimaryParameterChanged));
        public double PrimaryParameterValue { get => (double)GetValue(PrimaryParameterValueProperty); set => SetValue(PrimaryParameterValueProperty, value); }

        private static void OnPrimaryParameterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DistributionRangeControl control)
            {
                control.RedrawGraph();
            }
        }

        public static readonly DependencyProperty PrimaryParameterMinimumProperty =
            DependencyProperty.Register(nameof(PrimaryParameterMinimum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(-10.0));
        public double PrimaryParameterMinimum { get => (double)GetValue(PrimaryParameterMinimumProperty); set => SetValue(PrimaryParameterMinimumProperty, value); }

        public static readonly DependencyProperty PrimaryParameterMaximumProperty =
            DependencyProperty.Register(nameof(PrimaryParameterMaximum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(10.0));
        public double PrimaryParameterMaximum { get => (double)GetValue(PrimaryParameterMaximumProperty); set => SetValue(PrimaryParameterMaximumProperty, value); }

        public static readonly DependencyProperty PrimaryParameterStepProperty =
            DependencyProperty.Register(nameof(PrimaryParameterStep), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(0.1));
        public double PrimaryParameterStep { get => (double)GetValue(PrimaryParameterStepProperty); set => SetValue(PrimaryParameterStepProperty, value); }

        public static readonly DependencyProperty PrimaryParameterLabelProperty =
            DependencyProperty.Register(nameof(PrimaryParameterLabel), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Param1"));
        public string PrimaryParameterLabel { get => (string)GetValue(PrimaryParameterLabelProperty); set => SetValue(PrimaryParameterLabelProperty, value); }

        public static readonly DependencyProperty PrimaryParameterToolTipProperty =
            DependencyProperty.Register(nameof(PrimaryParameterToolTip), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Primary parameter"));
        public string PrimaryParameterToolTip { get => (string)GetValue(PrimaryParameterToolTipProperty); set => SetValue(PrimaryParameterToolTipProperty, value); }

        public static readonly DependencyProperty PrimaryParameterUseIntegerProperty =
            DependencyProperty.Register(nameof(PrimaryParameterUseInteger), typeof(bool), typeof(DistributionRangeControl), new PropertyMetadata(false));
        public bool PrimaryParameterUseInteger { get => (bool)GetValue(PrimaryParameterUseIntegerProperty); set => SetValue(PrimaryParameterUseIntegerProperty, value); }

        public static readonly DependencyProperty PrimaryParameterDecimalPlacesProperty =
            DependencyProperty.Register(nameof(PrimaryParameterDecimalPlaces), typeof(int), typeof(DistributionRangeControl), new PropertyMetadata(2));
        public int PrimaryParameterDecimalPlaces { get => (int)GetValue(PrimaryParameterDecimalPlacesProperty); set => SetValue(PrimaryParameterDecimalPlacesProperty, value); }

        #endregion

        #region Left Side: Secondary Parameter Dial

        public static readonly DependencyProperty SecondaryParameterValueProperty =
            DependencyProperty.Register(nameof(SecondaryParameterValue), typeof(double), typeof(DistributionRangeControl),
                new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSecondaryParameterChanged));
        public double SecondaryParameterValue { get => (double)GetValue(SecondaryParameterValueProperty); set => SetValue(SecondaryParameterValueProperty, value); }

        private static void OnSecondaryParameterChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DistributionRangeControl control)
            {
                control.RedrawGraph();
            }
        }

        public static readonly DependencyProperty SecondaryParameterMinimumProperty =
            DependencyProperty.Register(nameof(SecondaryParameterMinimum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(0.0));
        public double SecondaryParameterMinimum { get => (double)GetValue(SecondaryParameterMinimumProperty); set => SetValue(SecondaryParameterMinimumProperty, value); }

        public static readonly DependencyProperty SecondaryParameterMaximumProperty =
            DependencyProperty.Register(nameof(SecondaryParameterMaximum), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(1.0));
        public double SecondaryParameterMaximum { get => (double)GetValue(SecondaryParameterMaximumProperty); set => SetValue(SecondaryParameterMaximumProperty, value); }

        public static readonly DependencyProperty SecondaryParameterStepProperty =
            DependencyProperty.Register(nameof(SecondaryParameterStep), typeof(double), typeof(DistributionRangeControl), new PropertyMetadata(0.05));
        public double SecondaryParameterStep { get => (double)GetValue(SecondaryParameterStepProperty); set => SetValue(SecondaryParameterStepProperty, value); }

        public static readonly DependencyProperty SecondaryParameterLabelProperty =
            DependencyProperty.Register(nameof(SecondaryParameterLabel), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Param2"));
        public string SecondaryParameterLabel { get => (string)GetValue(SecondaryParameterLabelProperty); set => SetValue(SecondaryParameterLabelProperty, value); }

        public static readonly DependencyProperty SecondaryParameterToolTipProperty =
            DependencyProperty.Register(nameof(SecondaryParameterToolTip), typeof(string), typeof(DistributionRangeControl), new PropertyMetadata("Secondary parameter"));
        public string SecondaryParameterToolTip { get => (string)GetValue(SecondaryParameterToolTipProperty); set => SetValue(SecondaryParameterToolTipProperty, value); }

        public static readonly DependencyProperty SecondaryParameterUseIntegerProperty =
            DependencyProperty.Register(nameof(SecondaryParameterUseInteger), typeof(bool), typeof(DistributionRangeControl), new PropertyMetadata(false));
        public bool SecondaryParameterUseInteger { get => (bool)GetValue(SecondaryParameterUseIntegerProperty); set => SetValue(SecondaryParameterUseIntegerProperty, value); }

        public static readonly DependencyProperty SecondaryParameterDecimalPlacesProperty =
            DependencyProperty.Register(nameof(SecondaryParameterDecimalPlaces), typeof(int), typeof(DistributionRangeControl), new PropertyMetadata(2));
        public int SecondaryParameterDecimalPlaces { get => (int)GetValue(SecondaryParameterDecimalPlacesProperty); set => SetValue(SecondaryParameterDecimalPlacesProperty, value); }

        #endregion

        #region Graph Rendering

        private static void OnBoundsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DistributionRangeControl control)
            {
                control.RedrawGraph();
            }
        }

        private void GraphCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RedrawGraph();
        }

        /// <summary>
        /// Computes a Gaussian weight for a given position.
        /// </summary>
        /// <param name="position">The position to evaluate.</param>
        /// <param name="center">The center (mean/mode) of the Gaussian.</param>
        /// <param name="sigma">The standard deviation (spread). Larger = wider/flatter curve.</param>
        /// <returns>Weight value between 0 and 1 (normalized to peak at 1.0).</returns>
        private static double ComputeGaussianWeight(double position, double center, double sigma)
        {
            if (sigma <= 0)
            {
                // Degenerate case: spike at center
                return Math.Abs(position - center) < 0.001 ? 1.0 : 0.0;
            }

            // Gaussian (normalized to peak at 1.0 at the center)
            double exponent = -0.5 * Math.Pow((position - center) / sigma, 2);
            return Math.Exp(exponent);
        }

        private void RedrawGraph()
        {
            GraphCanvas.Children.Clear();

            double canvasWidth = GraphCanvas.ActualWidth;
            double canvasHeight = GraphCanvas.ActualHeight;

            if (canvasWidth <= 0 || canvasHeight <= 0)
            {
                return;
            }

            // Domain is defined by the bound limits (the hard limits, not current values)
            double minPos = LowerBoundMinimum;
            double maxPos = UpperBoundMaximum;
            double posRange = maxPos - minPos;

            if (posRange <= 0)
            {
                return;
            }

            // Parameters for the distribution
            double center = PrimaryParameterValue;        // Mean/mode of the Gaussian
            double sigma = SecondaryParameterValue;       // Standard deviation (spread)

            // Ensure sigma is positive (minimum small value to avoid division by zero)
            sigma = Math.Max(sigma, 0.1);

            // Drawing margins
            const double marginX = 5;
            const double marginY = 5;
            double plotWidth = canvasWidth - 2 * marginX;
            double plotHeight = canvasHeight - 2 * marginY;

            // Draw highlight region for active bounds
            double lowerNorm = (LowerBoundValue - minPos) / posRange;
            double upperNorm = (UpperBoundValue - minPos) / posRange;

            double highlightLeft = marginX + lowerNorm * plotWidth;
            double highlightRight = marginX + upperNorm * plotWidth;

            if (highlightRight > highlightLeft)
            {
                var highlightRect = new Rectangle
                {
                    Width = highlightRight - highlightLeft,
                    Height = canvasHeight,
                    Fill = HighlightBrush
                };
                Canvas.SetLeft(highlightRect, highlightLeft);
                Canvas.SetTop(highlightRect, 0);
                GraphCanvas.Children.Add(highlightRect);
            }

            // Number of points for smooth curve
            int pointCount = Math.Max(100, (int)plotWidth);

            // Build points for the curve
            var activePoints = new PointCollection();
            var dimmedPoints = new PointCollection();

            double? lastActiveX = null;
            double? lastActiveY = null;
            double? lastDimmedX = null;
            double? lastDimmedY = null;

            for (int i = 0; i <= pointCount; i++)
            {
                double t = (double)i / pointCount;
                double pos = minPos + t * posRange;
                double weight = ComputeGaussianWeight(pos, center, sigma);

                double x = marginX + t * plotWidth;
                double y = canvasHeight - marginY - weight * plotHeight;

                bool inRange = pos >= LowerBoundValue && pos <= UpperBoundValue;

                if (inRange)
                {
                    // Connect from dimmed to active if needed
                    if (activePoints.Count == 0 && lastDimmedX.HasValue)
                    {
                        activePoints.Add(new Point(lastDimmedX.Value, lastDimmedY!.Value));
                    }
                    activePoints.Add(new Point(x, y));
                    lastActiveX = x;
                    lastActiveY = y;
                }
                else
                {
                    // Connect from active to dimmed if needed
                    if (dimmedPoints.Count == 0 && lastActiveX.HasValue)
                    {
                        dimmedPoints.Add(new Point(lastActiveX.Value, lastActiveY!.Value));
                    }
                    else if (activePoints.Count > 0 && dimmedPoints.Count == 0)
                    {
                        // Transition point - add last active point to start dimmed
                        dimmedPoints.Add(new Point(x, y));
                    }
                    dimmedPoints.Add(new Point(x, y));
                    lastDimmedX = x;
                    lastDimmedY = y;
                }
            }

            // Draw dimmed curve first (behind)
            if (dimmedPoints.Count > 1)
            {
                var dimmedCurve = new Polyline
                {
                    Points = dimmedPoints,
                    Stroke = DimmedBarBrush,
                    StrokeThickness = 2,
                    StrokeLineJoin = PenLineJoin.Round
                };
                GraphCanvas.Children.Add(dimmedCurve);
            }

            // Draw filled area under the curve (transparent gray)
            if (activePoints.Count > 1)
            {
                var fillPoints = new PointCollection(activePoints);
                // Close the polygon by adding bottom corners
                double bottomY = canvasHeight - marginY;
                fillPoints.Add(new Point(activePoints[activePoints.Count - 1].X, bottomY));
                fillPoints.Add(new Point(activePoints[0].X, bottomY));

                var fillPolygon = new Polygon
                {
                    Points = fillPoints,
                    Fill = CurveFillBrush,
                    Stroke = null
                };
                GraphCanvas.Children.Add(fillPolygon);
            }

            // Draw active curve on top
            if (activePoints.Count > 1)
            {
                var activeCurve = new Polyline
                {
                    Points = activePoints,
                    Stroke = BarBrush,
                    StrokeThickness = 2,
                    StrokeLineJoin = PenLineJoin.Round
                };
                GraphCanvas.Children.Add(activeCurve);
            }

            // For integer domains, draw histogram with open rectangles
            if (BoundsUseInteger)
            {
                int minInt = (int)Math.Ceiling(minPos);
                int maxInt = (int)Math.Floor(maxPos);

                // Collect all degrees and their Gaussian weights
                var degreesDict = new Dictionary<int, double>();
                for (int i = minInt; i <= maxInt; i++)
                {
                    double weight = ComputeGaussianWeight(i, center, sigma);
                    degreesDict[i] = weight;
                }

                // Determine order: use PreferenceOrder if set, otherwise domain order
                IEnumerable<int> orderedDegrees;
                if (PreferenceOrder != null && PreferenceOrder.Count > 0)
                {
                    // Use preference order, filtering to only degrees in our domain
                    orderedDegrees = PreferenceOrder.Where(d => degreesDict.ContainsKey(d));
                }
                else
                {
                    // Keep domain order
                    orderedDegrees = degreesDict.Keys.OrderBy(d => d);
                }

                // Draw bars in the determined order, positioned left-to-right
                int barIndex = 0;
                int totalBars = degreesDict.Count;
                if (totalBars == 0) return;
                
                double barSlotWidth = plotWidth / totalBars;

                foreach (int degree in orderedDegrees)
                {
                    double gaussianWeight = degreesDict[degree];
                    double barX = marginX + barIndex * barSlotWidth;
                    double barWidth = barSlotWidth;
                    double barHeight = gaussianWeight * plotHeight;
                    double barY = canvasHeight - marginY - barHeight;

                    bool inBounds = degree >= LowerBoundValue && degree <= UpperBoundValue;

                    var histRect = new Rectangle
                    {
                        Width = barWidth,
                        Height = Math.Max(barHeight, 1),
                        Stroke = inBounds ? HistogramStrokeBrush : DimmedBarBrush,
                        StrokeThickness = 1,
                        Fill = null // Open rectangle (no fill)
                    };
                    Canvas.SetLeft(histRect, barX);
                    Canvas.SetTop(histRect, barY);
                    GraphCanvas.Children.Add(histRect);

                    // Add degree label below the bar
                    var label = new System.Windows.Controls.TextBlock
                    {
                        Text = degree.ToString(),
                        FontSize = 8,
                        Foreground = inBounds ? HistogramStrokeBrush : DimmedBarBrush,
                        TextAlignment = TextAlignment.Center
                    };
                    label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Canvas.SetLeft(label, barX + (barWidth - label.DesiredSize.Width) / 2);
                    Canvas.SetTop(label, canvasHeight - marginY + 1);
                    GraphCanvas.Children.Add(label);

                    barIndex++;
                }
            }

            // Draw center marker line
            double centerNorm = (center - minPos) / posRange;
            double centerX = marginX + centerNorm * plotWidth;

            if (centerX >= marginX && centerX <= canvasWidth - marginX)
            {
                var centerLine = new Line
                {
                    X1 = centerX,
                    Y1 = 2,
                    X2 = centerX,
                    Y2 = canvasHeight - 2,
                    Stroke = CenterLineBrush,
                    StrokeThickness = 1,
                    StrokeDashArray = new DoubleCollection { 2, 2 }
                };
                GraphCanvas.Children.Add(centerLine);
            }
        }

        #endregion
    }
}
