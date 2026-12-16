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
    /// A histogram editor control where bar heights represent probabilities.
    /// Hover over a bar to highlight it, scroll wheel to adjust its value.
    /// Domain is consecutive integers (e.g., scale degrees).
    /// </summary>
    public partial class HistogramEditorControl : UserControl
    {
        private static readonly SolidColorBrush BarFillBrush = new(Color.FromArgb(0x80, 0x02, 0xD1, 0xD4));
        private static readonly SolidColorBrush BarStrokeBrush = new(Color.FromRgb(0x02, 0xD1, 0xD4));
        private static readonly SolidColorBrush HighlightFillBrush = new(Color.FromArgb(0xCC, 0xFF, 0xFF, 0x00));
        private static readonly SolidColorBrush HighlightStrokeBrush = new(Color.FromRgb(0xFF, 0xFF, 0x00));
        private static readonly SolidColorBrush LabelBrush = new(Color.FromRgb(0x88, 0x88, 0x88));
        private static readonly SolidColorBrush HighlightLabelBrush = new(Color.FromRgb(0xFF, 0xFF, 0x00));

        private int? _hoveredBarIndex;
        private readonly List<Rectangle> _barRectangles = [];
        private readonly List<TextBlock> _barLabels = [];
        private bool _isDragging;
        private double _dragStartY;
        private double _dragStartValue;

        static HistogramEditorControl()
        {
            BarFillBrush.Freeze();
            BarStrokeBrush.Freeze();
            HighlightFillBrush.Freeze();
            HighlightStrokeBrush.Freeze();
            LabelBrush.Freeze();
            HighlightLabelBrush.Freeze();
        }

        public HistogramEditorControl()
        {
            InitializeComponent();
        }

        #region Dependency Properties

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(HistogramEditorControl),
                new PropertyMetadata("Histogram"));
        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public static readonly DependencyProperty DomainMinProperty =
            DependencyProperty.Register(nameof(DomainMin), typeof(int), typeof(HistogramEditorControl),
                new PropertyMetadata(-4, OnDomainChanged));
        public int DomainMin
        {
            get => (int)GetValue(DomainMinProperty);
            set => SetValue(DomainMinProperty, value);
        }

        public static readonly DependencyProperty DomainMaxProperty =
            DependencyProperty.Register(nameof(DomainMax), typeof(int), typeof(HistogramEditorControl),
                new PropertyMetadata(8, OnDomainChanged));
        public int DomainMax
        {
            get => (int)GetValue(DomainMaxProperty);
            set => SetValue(DomainMaxProperty, value);
        }

        public static readonly DependencyProperty ValuesProperty =
            DependencyProperty.Register(nameof(Values), typeof(ObservableCollection<double>), typeof(HistogramEditorControl),
                new PropertyMetadata(null, OnValuesChanged));
        public ObservableCollection<double>? Values
        {
            get => (ObservableCollection<double>?)GetValue(ValuesProperty);
            set => SetValue(ValuesProperty, value);
        }

        public static readonly DependencyProperty ValueMinProperty =
            DependencyProperty.Register(nameof(ValueMin), typeof(double), typeof(HistogramEditorControl),
                new PropertyMetadata(0.0));
        public double ValueMin
        {
            get => (double)GetValue(ValueMinProperty);
            set => SetValue(ValueMinProperty, value);
        }

        public static readonly DependencyProperty ValueMaxProperty =
            DependencyProperty.Register(nameof(ValueMax), typeof(double), typeof(HistogramEditorControl),
                new PropertyMetadata(1.0));
        public double ValueMax
        {
            get => (double)GetValue(ValueMaxProperty);
            set => SetValue(ValueMaxProperty, value);
        }

        public static readonly DependencyProperty ValueStepProperty =
            DependencyProperty.Register(nameof(ValueStep), typeof(double), typeof(HistogramEditorControl),
                new PropertyMetadata(0.05));
        public double ValueStep
        {
            get => (double)GetValue(ValueStepProperty);
            set => SetValue(ValueStepProperty, value);
        }

        public static readonly DependencyProperty DomainLabelProperty =
            DependencyProperty.Register(nameof(DomainLabel), typeof(string), typeof(HistogramEditorControl),
                new PropertyMetadata("Degree"));
        public string DomainLabel
        {
            get => (string)GetValue(DomainLabelProperty);
            set => SetValue(DomainLabelProperty, value);
        }

        /// <summary>
        /// When true, automatically normalizes all values to sum to 1.0 after any adjustment.
        /// </summary>
        public static readonly DependencyProperty NormalizeValuesProperty =
            DependencyProperty.Register(nameof(NormalizeValues), typeof(bool), typeof(HistogramEditorControl),
                new PropertyMetadata(true));
        public bool NormalizeValues
        {
            get => (bool)GetValue(NormalizeValuesProperty);
            set => SetValue(NormalizeValuesProperty, value);
        }

        /// <summary>
        /// When true, bar heights use the fixed ValueMax as ceiling (absolute scale).
        /// When false (default), bar heights scale to the actual maximum value in the dataset.
        /// </summary>
        public static readonly DependencyProperty UseAbsoluteScaleProperty =
            DependencyProperty.Register(nameof(UseAbsoluteScale), typeof(bool), typeof(HistogramEditorControl),
                new PropertyMetadata(false, OnUseAbsoluteScaleChanged));
        public bool UseAbsoluteScale
        {
            get => (bool)GetValue(UseAbsoluteScaleProperty);
            set => SetValue(UseAbsoluteScaleProperty, value);
        }

        /// <summary>
        /// When true, the histogram displays values but does not allow editing (scroll wheel, drag).
        /// Hover highlighting and display text still update.
        /// </summary>
        public static readonly DependencyProperty IsReadOnlyProperty =
            DependencyProperty.Register(nameof(IsReadOnly), typeof(bool), typeof(HistogramEditorControl),
                new PropertyMetadata(false));
        public bool IsReadOnly
        {
            get => (bool)GetValue(IsReadOnlyProperty);
            set => SetValue(IsReadOnlyProperty, value);
        }

        /// <summary>
        /// The currently displayed hover text (read-only, for external binding).
        /// </summary>
        private static readonly DependencyPropertyKey ActiveDisplayTextPropertyKey =
            DependencyProperty.RegisterReadOnly(nameof(ActiveDisplayText), typeof(string), typeof(HistogramEditorControl),
                new PropertyMetadata(string.Empty));
        public static readonly DependencyProperty ActiveDisplayTextProperty = ActiveDisplayTextPropertyKey.DependencyProperty;
        public string ActiveDisplayText
        {
            get => (string)GetValue(ActiveDisplayTextProperty);
            private set => SetValue(ActiveDisplayTextPropertyKey, value);
        }

        #endregion

        #region Property Changed Handlers

        private static void OnUseAbsoluteScaleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is HistogramEditorControl control)
            {
                control.RedrawHistogram();
            }
        }

        private static void OnDomainChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is HistogramEditorControl control)
            {
                control.InitializeValues();
                control.RedrawHistogram();
            }
        }

        private static void OnValuesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is HistogramEditorControl control)
            {
                if (e.OldValue is INotifyCollectionChanged oldCollection)
                {
                    oldCollection.CollectionChanged -= control.OnValuesCollectionChanged;
                }
                if (e.NewValue is INotifyCollectionChanged newCollection)
                {
                    newCollection.CollectionChanged += control.OnValuesCollectionChanged;
                }
                control.RedrawHistogram();
            }
        }

        private void OnValuesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            RedrawHistogram();
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Gets the current values as a dictionary mapping domain value to probability.
        /// </summary>
        public Dictionary<int, float> GetData()
        {
            var result = new Dictionary<int, float>();
            if (Values == null) return result;

            int barCount = DomainMax - DomainMin + 1;
            for (int i = 0; i < Math.Min(Values.Count, barCount); i++)
            {
                result[DomainMin + i] = (float)Values[i];
            }
            return result;
        }

        /// <summary>
        /// Loads data from a dictionary mapping domain value to probability.
        /// </summary>
        public void LoadData(Dictionary<int, float> data)
        {
            InitializeValues();
            if (Values == null || data == null) return;

            foreach (var (degree, probability) in data)
            {
                int index = degree - DomainMin;
                if (index >= 0 && index < Values.Count)
                {
                    Values[index] = Math.Clamp(probability, ValueMin, ValueMax);
                }
            }
            ApplyNormalization();
            RedrawHistogram();
        }

        /// <summary>
        /// Initializes all values to a default (e.g., uniform distribution).
        /// </summary>
        public void InitializeValues()
        {
            int barCount = DomainMax - DomainMin + 1;
            if (barCount <= 0) return;

            var values = new ObservableCollection<double>();
            double defaultValue = 1.0 / barCount; // Uniform distribution

            for (int i = 0; i < barCount; i++)
            {
                values.Add(defaultValue);
            }

            Values = values;
        }

        #endregion

        #region Rendering

        private void HistogramCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            RedrawHistogram();
        }

        private void AbsoluteScaleCheckBox_Changed(object sender, RoutedEventArgs e)
        {
            RedrawHistogram();
        }

        private void RedrawHistogram()
        {
            HistogramCanvas.Children.Clear();
            LabelCanvas.Children.Clear();
            _barRectangles.Clear();
            _barLabels.Clear();

            double canvasWidth = HistogramCanvas.ActualWidth;
            double canvasHeight = HistogramCanvas.ActualHeight;

            if (canvasWidth <= 0 || canvasHeight <= 0) return;
            if (Values == null || Values.Count == 0)
            {
                InitializeValues();
                if (Values == null) return;
            }

            int barCount = DomainMax - DomainMin + 1;
            if (barCount <= 0) return;

            const double marginX = 5;
            const double marginY = 5;
            const double barGap = 2;

            double plotWidth = canvasWidth - 2 * marginX;
            double plotHeight = canvasHeight - 2 * marginY;
            double barWidth = (plotWidth - (barCount - 1) * barGap) / barCount;

            double maxValue;
            if (UseAbsoluteScale)
            {
                maxValue = ValueMax > 0 ? ValueMax : 1.0;
            }
            else
            {
                maxValue = Values.Max();
                if (maxValue <= 0) maxValue = 1.0;
            }

            for (int i = 0; i < barCount && i < Values.Count; i++)
            {
                double value = Values[i];
                double normalizedHeight = Math.Clamp(value / maxValue, 0, 1);
                double barHeight = normalizedHeight * plotHeight;

                double barX = marginX + i * (barWidth + barGap);
                double barY = canvasHeight - marginY - barHeight;

                bool isHovered = _hoveredBarIndex == i;

                var rect = new Rectangle
                {
                    Width = Math.Max(barWidth, 2),
                    Height = Math.Max(barHeight, 1),
                    Fill = isHovered ? HighlightFillBrush : BarFillBrush,
                    Stroke = isHovered ? HighlightStrokeBrush : BarStrokeBrush,
                    StrokeThickness = 1,
                    Tag = i // Store index for hit testing
                };

                Canvas.SetLeft(rect, barX);
                Canvas.SetTop(rect, barY);
                HistogramCanvas.Children.Add(rect);
                _barRectangles.Add(rect);

                // Add degree label below
                int degree = DomainMin + i;
                var label = new TextBlock
                {
                    Text = degree.ToString(),
                    FontSize = 9,
                    Foreground = isHovered ? HighlightLabelBrush : LabelBrush,
                    TextAlignment = TextAlignment.Center
                };
                label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(label, barX + (barWidth - label.DesiredSize.Width) / 2);
                Canvas.SetTop(label, 0);
                LabelCanvas.Children.Add(label);
                _barLabels.Add(label);
            }
        }

        #endregion

        #region Mouse Interaction

        private void HistogramCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            var position = e.GetPosition(HistogramCanvas);

            // Handle dragging for coarse adjustment
            if (!IsReadOnly && _isDragging && _hoveredBarIndex.HasValue && Values != null)
            {
                int index = _hoveredBarIndex.Value;
                if (index >= 0 && index < Values.Count)
                {
                    double canvasHeight = HistogramCanvas.ActualHeight;
                    const double marginY = 5;
                    double plotHeight = canvasHeight - 2 * marginY;

                    // Calculate delta from drag start (upward = increase, downward = decrease)
                    double deltaY = _dragStartY - position.Y;
                    double deltaValue = (deltaY / plotHeight) * (ValueMax - ValueMin);
                    double newValue = Math.Clamp(_dragStartValue + deltaValue, ValueMin + 0.001, ValueMax);

                    Values[index] = newValue;
                    ApplyNormalization();
                    RedrawHistogram();
                    UpdateActiveValueDisplay();
                }
                return;
            }

            int? newHoveredIndex = GetBarIndexAtPosition(position);

            if (newHoveredIndex != _hoveredBarIndex)
            {
                _hoveredBarIndex = newHoveredIndex;
                RedrawHistogram();
                UpdateActiveValueDisplay();
            }

            HistogramCanvas.Cursor = _hoveredBarIndex.HasValue && !IsReadOnly ? Cursors.SizeNS : Cursors.Arrow;
        }

        private void HistogramCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (IsReadOnly) return;
            if (_hoveredBarIndex.HasValue && Values != null)
            {
                int index = _hoveredBarIndex.Value;
                if (index >= 0 && index < Values.Count)
                {
                    _isDragging = true;
                    _dragStartY = e.GetPosition(HistogramCanvas).Y;
                    _dragStartValue = Values[index];
                    HistogramCanvas.CaptureMouse();
                    e.Handled = true;
                }
            }
        }

        private void HistogramCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (_isDragging)
            {
                _isDragging = false;
                HistogramCanvas.ReleaseMouseCapture();
                e.Handled = true;
            }
        }

        private void HistogramCanvas_MouseLeave(object sender, MouseEventArgs e)
        {
            if (!_isDragging && _hoveredBarIndex.HasValue)
            {
                _hoveredBarIndex = null;
                RedrawHistogram();
                UpdateActiveValueDisplay();
            }
            if (!_isDragging)
            {
                HistogramCanvas.Cursor = Cursors.Arrow;
            }
        }

        private void HistogramCanvas_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (IsReadOnly) return;
            if (!_hoveredBarIndex.HasValue || Values == null) return;

            int index = _hoveredBarIndex.Value;
            if (index < 0 || index >= Values.Count) return;

            double delta = e.Delta > 0 ? ValueStep : -ValueStep;
            double newValue = Math.Clamp(Values[index] + delta, ValueMin + 0.001, ValueMax);
            Values[index] = newValue;

            ApplyNormalization();
            RedrawHistogram();
            UpdateActiveValueDisplay();
            e.Handled = true;
        }

        private void ApplyNormalization()
        {
            if (!NormalizeValues || Values == null || Values.Count == 0) return;

            double sum = Values.Sum();
            if (sum <= 0) return;

            // Normalize all values to sum to 1.0
            for (int i = 0; i < Values.Count; i++)
            {
                Values[i] = Values[i] / sum;
            }
        }

        private int? GetBarIndexAtPosition(Point position)
        {
            double canvasWidth = HistogramCanvas.ActualWidth;
            if (canvasWidth <= 0 || Values == null) return null;

            int barCount = DomainMax - DomainMin + 1;
            if (barCount <= 0) return null;

            const double marginX = 5;
            const double barGap = 2;
            double plotWidth = canvasWidth - 2 * marginX;
            double barWidth = (plotWidth - (barCount - 1) * barGap) / barCount;

            double x = position.X - marginX;
            if (x < 0) return null;

            int index = (int)(x / (barWidth + barGap));
            if (index >= 0 && index < barCount && index < Values.Count)
            {
                // Check if within bar bounds (not in gap)
                double barStart = index * (barWidth + barGap);
                double barEnd = barStart + barWidth;
                if (x >= barStart && x <= barEnd)
                {
                    return index;
                }
            }

            return null;
        }

        private void UpdateActiveValueDisplay()
        {
            if (_hoveredBarIndex.HasValue && Values != null && _hoveredBarIndex.Value < Values.Count)
            {
                int degree = DomainMin + _hoveredBarIndex.Value;
                double value = Values[_hoveredBarIndex.Value];
                string text = $"{DomainLabel} = {degree}  P = {value:F3}";
                ActiveDisplayText = text;
            }
            else
            {
                ActiveDisplayText = string.Empty;
            }
        }

        #endregion
    }
}
