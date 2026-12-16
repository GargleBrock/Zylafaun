using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zylafaun.Views.Controls
{
    public partial class FunctionEditorControl : UserControl
    {
        private readonly Polyline _curve; // stores normalized points [0..1]
        private readonly System.Windows.Shapes.Path _smoothPath;
        private readonly List<Ellipse> _handles = new();
        private Canvas? _gridCanvas;
        private bool _isDragging;
        private int _dragIndex = -1;
        private const double HandleRadius =4.0; // pixels
        private const double MinDeltaX =2.0; // pixels minimal separation in X
        private const int SamplesPerSegment =32;

        // Grid scaling (code-behind)
        private const double MinCellPx =16.0;
        private const double MaxCellPx =64.0;
        private double _gridUnit =1.0; // logical units per major cell
        private double _gridScale =32.0; // pixels per logical unit
        private Size _lastCanvasSize = new Size(0,0);

        public FunctionEditorControl()
        {
            InitializeComponent();
            RightButtons = new ObservableCollection<FrameworkElement>();

            _gridCanvas = FindName("PART_GridCanvas") as Canvas;

            _smoothPath = new System.Windows.Shapes.Path
            {
                Stroke = new SolidColorBrush(Color.FromRgb(0x7A,0xFF,0x00)),
                StrokeThickness = 1,
                SnapsToDevicePixels = true,
                IsHitTestVisible = false
            };
            PART_FunctionCanvas.Children.Add(_smoothPath);

            _curve = new Polyline { Stroke = Brushes.Transparent, StrokeThickness =0, SnapsToDevicePixels = true };
            PART_FunctionCanvas.Children.Add(_curve);

            Loaded += (_, __) =>
            {
                _gridCanvas = FindName("PART_GridCanvas") as Canvas;
                if (_curve.Points.Count ==0) ResetDefaultShape();
                // initialize grid scale
                var size = new Size(PART_FunctionCanvas.ActualWidth, PART_FunctionCanvas.ActualHeight);
                UpdateGridScale(size);
                DrawGrid();
                UpdateSmoothPath();
                UpdateHandles();
            };
        }

        public FunctionEditorControl(string title, string domainName, string rangeName) : this()
        {
            Title = title; DomainName = domainName; RangeName = rangeName;
        }

        #region Dependency Properties
        public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(FunctionEditorControl), new PropertyMetadata("Function"));
        public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
        public static readonly DependencyProperty DomainNameProperty = DependencyProperty.Register(nameof(DomainName), typeof(string), typeof(FunctionEditorControl), new PropertyMetadata("Domain"));
        public string DomainName { get => (string)GetValue(DomainNameProperty); set => SetValue(DomainNameProperty, value); }
        public static readonly DependencyProperty RangeNameProperty = DependencyProperty.Register(nameof(RangeName), typeof(string), typeof(FunctionEditorControl), new PropertyMetadata("Range"));
        public string RangeName { get => (string)GetValue(RangeNameProperty); set => SetValue(RangeNameProperty, value); }
        public static readonly DependencyProperty RightButtonsProperty = DependencyProperty.Register(nameof(RightButtons), typeof(ObservableCollection<FrameworkElement>), typeof(FunctionEditorControl), new PropertyMetadata(null));
        public ObservableCollection<FrameworkElement> RightButtons { get => (ObservableCollection<FrameworkElement>)GetValue(RightButtonsProperty); set => SetValue(RightButtonsProperty, value); }
        public static readonly DependencyProperty IsSmoothProperty = DependencyProperty.Register(nameof(IsSmooth), typeof(bool), typeof(FunctionEditorControl), new PropertyMetadata(true, OnSmoothnessChanged));
        public bool IsSmooth { get => (bool)GetValue(IsSmoothProperty); set => SetValue(IsSmoothProperty, value); }
        private static void OnSmoothnessChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is FunctionEditorControl c) c.UpdateSmoothPath(); }
        public static readonly DependencyProperty SmoothingTensionProperty = DependencyProperty.Register(nameof(SmoothingTension), typeof(double), typeof(FunctionEditorControl), new PropertyMetadata(0.5, OnTensionChanged));
        public double SmoothingTension { get => (double)GetValue(SmoothingTensionProperty); set => SetValue(SmoothingTensionProperty, Math.Clamp(value,0,1)); }
        private static void OnTensionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is FunctionEditorControl c) c.UpdateSmoothPath(); }
        #endregion

        #region Interaction
        private void FunctionCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Points are normalized; just redraw to new size.
            UpdateGridScale(e.NewSize);
            DrawGrid();
            UpdateSmoothPath();
            UpdateHandles();
        }

        private void FunctionCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            PART_FunctionCanvas.Focus();
            var posCanvas = e.GetPosition(PART_FunctionCanvas);
            int idx = HitTestPoint(posCanvas, radius:8);
            if (idx >=0)
            {
                _isDragging = true; _dragIndex = idx; PART_FunctionCanvas.CaptureMouse(); return;
            }
            int insertIdx = InsertPointSorted(posCanvas);
            _isDragging = insertIdx >=0; _dragIndex = insertIdx; if (_isDragging) PART_FunctionCanvas.CaptureMouse();
            UpdateSmoothPath(); UpdateHandles();
        }

        private void FunctionCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_isDragging || _dragIndex <0) return;
            var posCanvas = e.GetPosition(PART_FunctionCanvas);
            var w = Math.Max(1.0, PART_FunctionCanvas.ActualWidth);
            var h = Math.Max(1.0, PART_FunctionCanvas.ActualHeight);
            var posNorm = new Point(Math.Clamp(posCanvas.X / w,0,1), Math.Clamp(posCanvas.Y / h,0,1));
            double minDeltaNorm = MinDeltaX / w;
            double minX = _dragIndex >0 ? _curve.Points[_dragIndex -1].X + minDeltaNorm :0;
            double maxX = _dragIndex < _curve.Points.Count -1 ? _curve.Points[_dragIndex +1].X - minDeltaNorm :1.0;
            posNorm.X = Math.Clamp(posNorm.X, minX, maxX);
            _curve.Points[_dragIndex] = posNorm;
            UpdateSmoothPath(); UpdateHandles();
        }

        private void FunctionCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_isDragging) return; _isDragging = false; _dragIndex = -1; PART_FunctionCanvas.ReleaseMouseCapture();
        }
        #endregion

        #region Render/Helpers
        private void ResetDefaultShape()
        {
            _curve.Points.Clear();
            _curve.Points.Add(new Point(0,0.5));
            _curve.Points.Add(new Point(1,0.5));
        }

        private Point ToCanvas(Point norm)
        {
            var w = Math.Max(1.0, PART_FunctionCanvas.ActualWidth);
            var h = Math.Max(1.0, PART_FunctionCanvas.ActualHeight);
            return new Point(norm.X * w, norm.Y * h);
        }

        private int HitTestPoint(Point posCanvas, double radius)
        {
            double r2 = radius * radius;
            for (int i =0; i < _curve.Points.Count; i++)
            {
                var p = ToCanvas(_curve.Points[i]);
                var dx = p.X - posCanvas.X; var dy = p.Y - posCanvas.Y;
                if (dx * dx + dy * dy <= r2) return i;
            }
            return -1;
        }

        private int InsertPointSorted(Point posCanvas)
        {
            var w = Math.Max(1.0, PART_FunctionCanvas.ActualWidth);
            var h = Math.Max(1.0, PART_FunctionCanvas.ActualHeight);
            var posNorm = new Point(Math.Clamp(posCanvas.X / w,0,1), Math.Clamp(posCanvas.Y / h,0,1));
            double minDeltaNorm = MinDeltaX / w;
            int i =0; for (; i < _curve.Points.Count; i++) if (posNorm.X < _curve.Points[i].X) break;
            double left = i >0 ? _curve.Points[i -1].X :0;
            double right = i < _curve.Points.Count ? _curve.Points[Math.Min(i, _curve.Points.Count -1)].X :1.0;
            double minx = left + minDeltaNorm; double maxx = right - minDeltaNorm;
            if (minx > maxx) return -1;
            posNorm.X = Math.Clamp(posNorm.X, minx, maxx);
            _curve.Points.Insert(i, posNorm);
            return i;
        }

        private void UpdateSmoothPath()
        {
            if (!IsSmooth || _curve.Points.Count <2) { _smoothPath.Data = null; return; }
            // Scale normalized points to canvas for rendering
            var pts = _curve.Points.Select(ToCanvas).ToList();
            var geom = new PathGeometry();
            var figure = new PathFigure { StartPoint = pts[0], IsClosed = false, IsFilled = false };
            var polySeg = new PolyLineSegment(); polySeg.Points.Add(pts[0]);
            for (int i =0; i < pts.Count -1; i++)
            {
                var p0 = i ==0 ? pts[0] : pts[i -1]; var p1 = pts[i]; var p2 = pts[i +1]; var p3 = i +2 < pts.Count ? pts[i +2] : pts[^1];
                double s =1.0 - SmoothingTension; double dx = p2.X - p1.X; if (dx <=0) continue;
                for (int k =1; k <= SamplesPerSegment; k++)
                {
                    double t = (double)k / SamplesPerSegment; double x = p1.X + dx * t;
                    Vector m1 = (p2 - p0); m1 *= s /2.0; Vector m2 = (p3 - p1); m2 *= s /2.0;
                    double t2 = t * t; double t3 = t2 * t;
                    double y = (2 * t3 -3 * t2 +1) * p1.Y + (t3 -2 * t2 + t) * m1.Y + (-2 * t3 +3 * t2) * p2.Y + (t3 - t2) * m2.Y;
                    // Clamp to canvas height
                    var ch = Math.Max(1.0, PART_FunctionCanvas.ActualHeight);
                    y = Math.Clamp(y,0, ch);
                    polySeg.Points.Add(new Point(x, y));
                }
            }
            figure.Segments.Add(polySeg); var path = new PathGeometry(); path.Figures.Add(figure); _smoothPath.Data = path;
        }

        public void SetNormalizedPoints(IEnumerable<Point> normalizedPoints)
        {
            if (normalizedPoints == null) return;
            var ordered = normalizedPoints.Select(p => new Point(Math.Clamp(p.X,0,1), Math.Clamp(p.Y,0,1))).OrderBy(p => p.X).ToList();
            _curve.Points.Clear(); if (ordered.Count ==0) { ResetDefaultShape(); return; }
            foreach (var p in ordered) _curve.Points.Add(p);
            UpdateSmoothPath(); UpdateHandles();
        }

        public IReadOnlyList<Point> GetNormalizedPoints()
        {
            return _curve.Points.ToList();
        }

        public void ResetToFlat(double yNormalized)
        {
            var y = Math.Clamp(yNormalized,0,1); _curve.Points.Clear();
            _curve.Points.Add(new Point(0, y)); _curve.Points.Add(new Point(1, y));
            UpdateSmoothPath(); UpdateHandles();
        }

        private void UpdateHandles()
        {
            for (int i = _handles.Count; i < _curve.Points.Count; i++)
            { var dot = new Ellipse { Width = HandleRadius *2, Height = HandleRadius *2, Fill = Brushes.White, Stroke = Brushes.Black, StrokeThickness =1, IsHitTestVisible = false }; _handles.Add(dot); PART_FunctionCanvas.Children.Add(dot); }
            while (_handles.Count > _curve.Points.Count)
            { var last = _handles[^1]; PART_FunctionCanvas.Children.Remove(last); _handles.RemoveAt(_handles.Count -1); }
            for (int i =0; i < _curve.Points.Count; i++) { var p = ToCanvas(_curve.Points[i]); Canvas.SetLeft(_handles[i], p.X - HandleRadius); Canvas.SetTop(_handles[i], p.Y - HandleRadius); }
        }

        private void UpdateGridScale(Size newSize)
        {
            double newMin = Math.Max(1.0, Math.Min(newSize.Width, newSize.Height));
            double oldMin = Math.Max(1.0, Math.Min(_lastCanvasSize.Width, _lastCanvasSize.Height));
            double uniformFactor = newMin / oldMin;
            if (!double.IsFinite(uniformFactor) || uniformFactor <=0) uniformFactor =1.0;
            _gridScale *= uniformFactor;
            _lastCanvasSize = newSize;
            // Snap behavior to keep major cell size within range
            double cellPx = _gridScale * _gridUnit;
            while (cellPx > MaxCellPx)
            {
                _gridScale *=0.5; // snap back
                _gridUnit *=2.0; // double logical cell units
                cellPx = _gridScale * _gridUnit;
            }
            while (cellPx < MinCellPx)
            {
                _gridScale *=2.0; // snap forward
                _gridUnit *=0.5; // halve logical units per cell
                cellPx = _gridScale * _gridUnit;
            }
        }

        private void DrawGrid()
        {
            var grid = _gridCanvas;
            if (grid == null) return;
            grid.Children.Clear();
            double w = PART_FunctionCanvas.ActualWidth;
            double h = PART_FunctionCanvas.ActualHeight;
            if (w <=0 || h <=0) return;
            double major = _gridScale * _gridUnit; // pixels per major cell
            double step = major /4.0; // quarter subdivisions
            if (!double.IsFinite(step) || step <=0) return;
            var minorBrush = new SolidColorBrush(Color.FromArgb(64,200,200,200));
            var majorBrush = new SolidColorBrush(Color.FromArgb(96,200,200,200));
            int maxLines =8000, count =0;
            // vertical lines
            for (double x =0, idx =0; x <= w && count < maxLines; x += step, idx++)
            {
                var ln = new Line { X1 = x, X2 = x, Y1 =0, Y2 = h, StrokeThickness =1, Stroke = (idx %4==0) ? majorBrush : minorBrush };
                ln.SnapsToDevicePixels = true;
                grid.Children.Add(ln); count++;
            }
            // horizontal lines
            for (double y =0, idx =0; y <= h && count < maxLines; y += step, idx++)
            {
                var ln = new Line { X1 =0, X2 = w, Y1 = y, Y2 = y, StrokeThickness =1, Stroke = (idx %4==0) ? majorBrush : minorBrush };
                ln.SnapsToDevicePixels = true;
                grid.Children.Add(ln); count++;
            }
        }
        #endregion
    }
}
