using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
 public class FunctionSurface : FrameworkElement
 {
 private readonly List<Point> _points = new();
 private int _dragIndex = -1;
 private bool _isDragging;
 private bool _isPanning;
 private Point _lastPanScreen;

 // Geometry cache (LOD-aware)
 private StreamGeometry? _cachedGeometry;
 private double _cacheZoom;
 private Point _cacheOrigin;
 private Size _cacheSize;
 private bool _cacheSmooth;
 private double _cacheTension;
 private int _cachePointsVersion;
 private int _pointsVersion;
 private const double PixelTolerance =0.75; // screen-space error tolerance for adaptive tessellation
 private const int MaxSubdivDepth =14;

 // Reduced from5.0 to2.5 (50% reduction)
 public static readonly DependencyProperty PanSpeedProperty = DependencyProperty.Register(
 nameof(PanSpeed), typeof(double), typeof(FunctionSurface), new PropertyMetadata(2.5));
 public double PanSpeed { get => (double)GetValue(PanSpeedProperty); set => SetValue(PanSpeedProperty, value); }

 public static readonly DependencyProperty ZoomProperty = DependencyProperty.Register(
 nameof(Zoom), typeof(double), typeof(FunctionSurface),
 new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender, (d,e) => { var c = (FunctionSurface)d; c.InvalidateCurveCache(); c.InvalidateVisual(); }));
 public double Zoom { 
 get => (double)GetValue(ZoomProperty); 
 set => SetValue(ZoomProperty, Math.Clamp(value,0.1,100000)); // Increased max from10000 to100000
 }

 public static readonly DependencyProperty ViewOriginProperty = DependencyProperty.Register(
 nameof(ViewOrigin), typeof(Point), typeof(FunctionSurface),
 new FrameworkPropertyMetadata(new Point(0,0), FrameworkPropertyMetadataOptions.AffectsRender, (d,e) => { var c = (FunctionSurface)d; c.InvalidateCurveCache(); c.InvalidateVisual(); }));
 public Point ViewOrigin { get => (Point)GetValue(ViewOriginProperty); set => SetValue(ViewOriginProperty, value); }

 public static readonly DependencyProperty IsSmoothProperty = DependencyProperty.Register(
 nameof(IsSmooth), typeof(bool), typeof(FunctionSurface), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender, (d,e)=> { var c=(FunctionSurface)d; c.InvalidateCurveCache(); }));
 public bool IsSmooth { get => (bool)GetValue(IsSmoothProperty); set => SetValue(IsSmoothProperty, value); }

 public static readonly DependencyProperty SmoothingTensionProperty = DependencyProperty.Register(
 nameof(SmoothingTension), typeof(double), typeof(FunctionSurface), new FrameworkPropertyMetadata(0.5, FrameworkPropertyMetadataOptions.AffectsRender, (d,e)=> { var c=(FunctionSurface)d; c.InvalidateCurveCache(); }));
 public double SmoothingTension { get => (double)GetValue(SmoothingTensionProperty); set => SetValue(SmoothingTensionProperty, value); }

 private readonly Pen _majorPen = new(new SolidColorBrush(Color.FromArgb(96,200,200,200)),1);
 private readonly Pen _minorPen = new(new SolidColorBrush(Color.FromArgb(64,200,200,200)),1);
 private readonly Pen _curvePen = new(new SolidColorBrush(Color.FromRgb(0x7A,0xFF,0x00)),1); // Back to1 pixel
 private readonly Brush _handleFill = Brushes.White;
 private readonly Pen _handlePen = new(Brushes.Black,1);
 private readonly Pen _crosshairPen = new(new SolidColorBrush(Color.FromArgb(128,255,0,0)),1); // Red crosshair

 private const double HandleRadius =5.0; // Bigger
 private const double MinDeltaXpx =2.0;
 private const int SamplesPerSegment =32;
 private double _gridStepWorld =1.0;

 public FunctionSurface()
 {
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] Constructor called");
 Focusable = true;
 Loaded += (_, __) => 
 { 
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] Loaded event - Points count before: {_points.Count}");
 if (_points.Count ==0) ResetToFlat(0.5); 
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] Loaded event - Points count after: {_points.Count}");
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] Calling FitWidth - ActualWidth:{ActualWidth}, ActualHeight:{ActualHeight}");
 FitWidth(); 
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] After FitWidth - Zoom:{Zoom:F1}, ViewOrigin:({ViewOrigin.X:F3}, {ViewOrigin.Y:F3})");
 };
 SizeChanged += (_, e) =>
 {
 // When size changes (especially height), recalculate zoom to maintain aspect ratio
 if (e.HeightChanged || e.WidthChanged)
 {
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] SizeChanged - New size: {e.NewSize.Width}×{e.NewSize.Height}");
 
 // Recalculate zoom based on new height to maintain1:24 aspect ratio
 double newZoom = e.NewSize.Height *24.0;
 
 // Adjust ViewOrigin to keep the content centered
 double worldWidthVisible = e.NewSize.Width / newZoom;
 ViewOrigin = new Point(
0.5 - worldWidthVisible /2.0, // Center horizontally
 ViewOrigin.Y // Keep vertical position stable
 );
 
 Zoom = newZoom;
 InvalidateCurveCache();
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] After size change - Zoom:{Zoom:F1}, ViewOrigin:({ViewOrigin.X:F3}, {ViewOrigin.Y:F3})");
 }
 };
 MouseEnter += (_, __) => Focus();
 PreviewMouseWheel += OnMouseWheel;
 }

 private void InvalidateCurveCache()
 {
 _cachedGeometry = null;
 }

 public void SetNormalizedPoints(IEnumerable<Point> normalized)
 {
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] SetNormalizedPoints called");
 _points.Clear();
 if (normalized != null)
 {
 var newPoints = normalized.Select(p => new Point(Math.Clamp(p.X,0,1), Math.Clamp(p.Y,0,1))).OrderBy(p => p.X).ToList();
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] SetNormalizedPoints - Adding {newPoints.Count} points");
 foreach (var pt in newPoints)
 {
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] Point: ({pt.X:F3}, {pt.Y:F3})");
 _points.Add(pt);
 }
 }
 if (_points.Count ==0) ResetToFlat(0.5);
 _pointsVersion++;
 InvalidateCurveCache();
 InvalidateVisual();
 }

 public IReadOnlyList<Point> GetNormalizedPoints() => _points.ToList();

 public void ResetToFlat(double y)
 {
 y = Math.Clamp(y,0,1);
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] ResetToFlat({y}) called");
 _points.Clear();
 _points.Add(new Point(0, y));
 _points.Add(new Point(1, y));
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] ResetToFlat - Now have {_points.Count} points at y={y}");
 _pointsVersion++;
 InvalidateCurveCache();
 InvalidateVisual();
 }

 public void FitWidth()
 {
 if (ActualWidth <=0 || ActualHeight <=0) 
 {
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] FitWidth skipped - invalid dimensions");
 return;
 }
 
 // Goal: Maintain1:24 aspect ratio for the function's visual appearance
 // The function must maintain its geometric shape (constant derivatives/slopes)
 // 
 // Coordinate transform:
 // screenX = (worldX - ViewOrigin.X) * Zoom
 // screenY = (worldY - ViewOrigin.Y) * Zoom
 //
 // The window has fixed width but variable height.
 // At the default1:24 screen ratio: ActualWidth/ActualHeight =24
 // We want world [0,1] horizontally to map to90% of screen width with margins
 //
 // Zoom is determined by BOTH dimensions to maintain aspect ratio:
 // - Horizontal constraint: Zoom = ActualWidth *0.90 /1.0 (map1.0 world units to90% of width)
 // - Vertical constraint: Zoom = ActualHeight *24.0 /1.0 (maintain1:24 ratio)
 //
 // We use the SMALLER zoom to ensure content fits, but since height varies,
 // we calculate zoom to maintain the aspect ratio at current height
 
 // Calculate zoom that makes the1:24 aspect ratio match current window proportions
 // If window is1200×50 (24:1), zoom should fill width and show narrow vertical range
 // If window is1200×100 (12:1), zoom increases, showing less horizontal range
 
 double zoomFromWidth = ActualWidth *0.90; // Zoom if we fill90% of width
 double zoomFromHeight = ActualHeight *24.0; // Zoom that makes1 world unit =24 screen units
 
 // Use the height-based zoom to maintain proper aspect ratio
 // This ensures the function's geometric shape stays constant
 Zoom = zoomFromHeight;
 
 // Now calculate ViewOrigin to center the visible content
 // Horizontal: center the visible world width in the screen width
 double worldWidthVisible = ActualWidth / Zoom;
 ViewOrigin = new Point(
0.5 - worldWidthVisible /2.0, // Center horizontally around x=0.5
0.5 -1.0 /24.0 /2.0 // Center vertically around y=0.5, showing1/24 world unit height
 );
 InvalidateCurveCache();
 
 System.Diagnostics.Debug.WriteLine($"[FunctionSurface] FitWidth complete - Size:{ActualWidth}×{ActualHeight}, Zoom:{Zoom:F1}, ViewOrigin:({ViewOrigin.X:F3}, {ViewOrigin.Y:F3})");
 }

 public double Evaluate(double x)
 {
 if (_points.Count <2) return 0.0;
 x = Math.Clamp(x,0,1);
 int seg = -1;
 for (int i =0; i < _points.Count -1; i++)
 if (x >= _points[i].X && x <= _points[i+1].X) { seg = i; break; }
 if (seg <0) return _points[0].Y;
 
 var p1 = _points[seg];
 var p2 = _points[seg +1];
 var p0 = seg ==0 ? p1 : _points[seg -1];
 var p3 = seg +2 < _points.Count ? _points[seg +2] : p2;
 
 double s =1.0 - SmoothingTension;
 double dx = p2.X - p1.X;
 if (dx <=0) return p1.Y;
 double t = (x - p1.X) / dx;
 
 Vector m1 = (p2 - p0) * (s /2.0);
 Vector m2 = (p3 - p1) * (s /2.0);
 double t2 = t * t, t3 = t2 * t;
 double y = (2*t3 -3*t2 +1) * p1.Y + (t3 -2*t2 + t) * m1.Y + (-2*t3 +3*t2) * p2.Y + (t3 - t2) * m2.Y;
 return Math.Clamp(y,0,1);
 }

 protected override void OnRender(DrawingContext dc)
 {
 double w = ActualWidth, h = ActualHeight;
 if (w <=0 || h <=0) return;
 
 // Draw dark background so movement is obvious
 dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(30,30,30)), null, new Rect(0,0, w, h));
 
 // Grid removed - only draw the function curve and handles
 DrawCrosshair(dc, w, h); // Visual reference point

 // Draw curve using cached geometry
 var geo = GetOrBuildGeometry();
 if (geo != null)
 {
 dc.DrawGeometry(null, _curvePen, geo);
 }

 DrawHandles(dc, w, h);
 DrawDebugInfo(dc, w, h); // Show zoom/origin values
 }

 private StreamGeometry? GetOrBuildGeometry()
 {
 if (_points.Count <2) return null;
 var size = new Size(ActualWidth, ActualHeight);
 if (_cachedGeometry != null && _cacheZoom == Zoom && _cacheOrigin == ViewOrigin && _cacheSize.Equals(size) && _cacheSmooth == IsSmooth && Math.Abs(_cacheTension - SmoothingTension) <1e-9 && _cachePointsVersion == _pointsVersion)
 {
 return _cachedGeometry;
 }

 var geo = new StreamGeometry();
 using (var gc = geo.Open())
 {
 // Begin figure at first point of first segment
 var start = WorldToScreen(_points[0]);
 gc.BeginFigure(start, false, false);
 if (!IsSmooth)
 {
 // Piecewise-linear, append all vertices
 for (int i =1; i < _points.Count; i++)
 {
 gc.LineTo(WorldToScreen(_points[i]), true, false);
 }
 }
 else
 {
 for (int seg =0; seg < _points.Count -1; seg++)
 {
 AppendAdaptiveSegment(gc, seg, PixelTolerance,0, WorldToScreen(_points[seg]));
 }
 }
 }
 geo.Freeze();
 _cachedGeometry = geo;
 _cacheZoom = Zoom;
 _cacheOrigin = ViewOrigin;
 _cacheSize = size;
 _cacheSmooth = IsSmooth;
 _cacheTension = SmoothingTension;
 _cachePointsVersion = _pointsVersion;
 return _cachedGeometry;
 }

 private void AppendAdaptiveSegment(StreamGeometryContext gc, int segIndex, double tolPx, int depth, Point p0)
 {
 // Evaluate end and midpoints in screen space
 Point p1 = EvaluateScreen(segIndex,1.0);
 // Straight line is acceptable?
 if (depth >= MaxSubdivDepth || DistancePointToSegment(EvaluateScreen(segIndex,0.5), p0, p1) <= tolPx)
 {
 gc.LineTo(p1, true, false);
 return;
 }
 // Subdivide [0,1] into [0,0.5] and [0.5,1]
 double midT =0.5;
 Point pm = EvaluateScreen(segIndex, midT);
 // Left half
 if (DistancePointToSegment(EvaluateScreen(segIndex,0.25), p0, pm) > tolPx)
 {
 AppendAdaptiveSegment(gc, segIndex, tolPx, depth +1, p0);
 // After the recursive left call, the last point added is at pm; ensure continuity for right
 }
 else
 {
 gc.LineTo(pm, true, false);
 }
 // Right half
 if (DistancePointToSegment(EvaluateScreen(segIndex,0.75), pm, p1) > tolPx)
 {
 // Start from pm
 AppendAdaptiveSegmentFrom(gc, segIndex, tolPx, depth +1, pm,0.5,1.0);
 }
 else
 {
 gc.LineTo(p1, true, false);
 }
 }

 private void AppendAdaptiveSegmentFrom(StreamGeometryContext gc, int segIndex, double tolPx, int depth, Point pStart, double t0, double t1)
 {
 if (depth >= MaxSubdivDepth)
 {
 gc.LineTo(EvaluateScreen(segIndex, t1), true, false);
 return;
 }
 double tm = (t0 + t1) *0.5;
 Point pmid = EvaluateScreen(segIndex, tm);
 Point pend = EvaluateScreen(segIndex, t1);
 if (DistancePointToSegment(pmid, pStart, pend) <= tolPx)
 {
 gc.LineTo(pend, true, false);
 return;
 }
 // subdivide
 AppendAdaptiveSegmentFrom(gc, segIndex, tolPx, depth +1, pStart, t0, tm);
 AppendAdaptiveSegmentFrom(gc, segIndex, tolPx, depth +1, EvaluateScreen(segIndex, tm), tm, t1);
 }

 private static double DistancePointToSegment(Point p, Point a, Point b)
 {
 // Perpendicular distance from p to segment a-b (in pixels)
 double vx = b.X - a.X, vy = b.Y - a.Y;
 double wx = p.X - a.X, wy = p.Y - a.Y;
 double c1 = vx * wx + vy * wy;
 if (c1 <=0) return Math.Sqrt(wx*wx + wy*wy);
 double c2 = vx * vx + vy * vy;
 if (c2 <= c1) { double dx = p.X - b.X, dy = p.Y - b.Y; return Math.Sqrt(dx*dx + dy*dy); }
 double t = c1 / c2;
 double projx = a.X + t * vx, projy = a.Y + t * vy;
 double dx2 = p.X - projx, dy2 = p.Y - projy;
 return Math.Sqrt(dx2*dx2 + dy2*dy2);
 }

 private Point EvaluateScreen(int seg, double t)
 {
 // Evaluate segment at t in [0,1] in screen coordinates
 var a1w = _points[seg];
 var a2w = _points[seg +1];
 if (!IsSmooth)
 {
 var p = new Point(
 a1w.X + (a2w.X - a1w.X) * t,
 a1w.Y + (a2w.Y - a1w.Y) * t);
 return WorldToScreen(p);
 }
 var a0w = seg ==0 ? a1w : _points[seg -1];
 var a3w = seg +2 < _points.Count ? _points[seg +2] : a2w;
 // Work in screen space to measure error properly
 var a0 = WorldToScreen(a0w);
 var a1 = WorldToScreen(a1w);
 var a2 = WorldToScreen(a2w);
 var a3 = WorldToScreen(a3w);
 double s =1.0 - SmoothingTension;
 Vector m1 = (a2 - a0) * (s /2.0);
 Vector m2 = (a3 - a1) * (s /2.0);
 double t2 = t * t, t3 = t2 * t;
 double x = (2*t3 -3*t2 +1) * a1.X + (t3 -2*t2 + t) * m1.X + (-2*t3 +3*t2) * a2.X + (t3 - t2) * m2.X;
 double y = (2*t3 -3*t2 +1) * a1.Y + (t3 -2*t2 + t) * m1.Y + (-2*t3 +3*t2) * a2.Y + (t3 - t2) * m2.Y;
 return new Point(x, y);
 }

 private void DrawCrosshair(DrawingContext dc, double w, double h)
 {
 // Draw crosshair at center to make pan obvious
 double cx = w /2, cy = h /2;
 dc.DrawLine(_crosshairPen, new Point(cx -20, cy), new Point(cx +20, cy));
 dc.DrawLine(_crosshairPen, new Point(cx, cy -20), new Point(cx, cy +20));
 }

 private void DrawDebugInfo(DrawingContext dc, double w, double h)
 {
 // Show current state in corner
 var text = new FormattedText(
 $"Zoom: {Zoom:F1}x\nOrigin: ({ViewOrigin.X:F2}, {ViewOrigin.Y:F2})",
 System.Globalization.CultureInfo.CurrentCulture,
 FlowDirection.LeftToRight,
 new Typeface("Consolas"),
10,
 Brushes.Yellow,
1.0);
 dc.DrawText(text, new Point(5,5));
 }

 private void DrawCurve(DrawingContext dc, double w, double h)
 {
 // Deprecated by cached geometry path; keep method for potential grid or alt rendering
 if (_points.Count <2) return;
 var geo = new StreamGeometry();
 using (var gc = geo.Open())
 {
 var p0 = WorldToScreen(_points[0]);
 gc.BeginFigure(p0, false, false);
 
 if (!IsSmooth)
 {
 for (int i =1; i < _points.Count; i++)
 gc.LineTo(WorldToScreen(_points[i]), true, false);
 }
 else
 {
 var pts = _points.Select(WorldToScreen).ToList();
 for (int i =0; i < pts.Count -1; i++)
 {
 var a0 = i ==0 ? pts[0] : pts[i-1];
 var a1 = pts[i];
 var a2 = pts[i+1];
 var a3 = i+2 < pts.Count ? pts[i+2] : pts[^1];
 
 double s =1.0 - SmoothingTension;
 double dx = a2.X - a1.X;
 if (dx <=0) continue;
 
 for (int k =1; k <= SamplesPerSegment; k++)
 {
 double t = (double)k / SamplesPerSegment;
 Vector m1 = (a2 - a0) * (s /2.0);
 Vector m2 = (a3 - a1) * (s /2.0);
 double t2 = t * t, t3 = t2 * t;
 double x = a1.X + dx * t;
 double y = (2*t3 -3*t2 +1) * a1.Y + (t3 -2*t2 + t) * m1.Y + (-2*t3 +3*t2) * a2.Y + (t3 - t2) * m2.Y;
 gc.LineTo(new Point(x, Math.Clamp(y,0, h)), true, false);
 }
 }
 }
 }
 geo.Freeze();
 dc.DrawGeometry(null, _curvePen, geo);
 }

 private void DrawHandles(DrawingContext dc, double w, double h)
 {
 foreach (var p in _points)
 {
 var c = WorldToScreen(p);
 dc.DrawEllipse(_handleFill, _handlePen, c, HandleRadius, HandleRadius);
 }
 }

 protected override void OnMouseDown(MouseButtonEventArgs e)
 {
 Focus();
 var pos = e.GetPosition(this);

 if (e.ChangedButton == MouseButton.Left)
 {
 if (e.ClickCount ==2)
 {
 InsertPoint(pos);
 e.Handled = true;
 return;
 }
 int idx = HitTest(pos);
 if (idx >=0)
 {
 _isDragging = true;
 _dragIndex = idx;
 CaptureMouse();
 e.Handled = true;
 return;
 }
 }
 
 // ANY button starts pan (Left, Middle, Right all work)
 _isPanning = true;
 _lastPanScreen = pos;
 CaptureMouse();
 e.Handled = true;
 }

 protected override void OnMouseMove(MouseEventArgs e)
 {
 var pos = e.GetPosition(this);
 
 if (_isPanning)
 {
 var delta = pos - _lastPanScreen;
 _lastPanScreen = pos;
 
 // Direct, immediate update
 ViewOrigin = new Point(
 ViewOrigin.X - delta.X / Zoom * PanSpeed,
 ViewOrigin.Y - delta.Y / Zoom * PanSpeed);
 
 InvalidateVisual();
 e.Handled = true;
 return;
 }
 
 if (_isDragging && _dragIndex >=0)
 {
 var world = ScreenToWorld(pos);
 world.X = Math.Clamp(world.X,0,1);
 world.Y = Math.Clamp(world.Y,0,1);
 
 double minDx = MinDeltaXpx / Zoom;
 double minX = _dragIndex >0 ? _points[_dragIndex-1].X + minDx :0;
 double maxX = _dragIndex < _points.Count-1 ? _points[_dragIndex+1].X - minDx :1.0;
 world.X = Math.Clamp(world.X, minX, maxX);
 
 _points[_dragIndex] = world;
 _pointsVersion++;
 InvalidateCurveCache();
 InvalidateVisual();
 e.Handled = true;
 }
 }

 protected override void OnMouseUp(MouseButtonEventArgs e)
 {
 if (_isPanning || _isDragging)
 {
 _isPanning = false;
 _isDragging = false;
 _dragIndex = -1;
 ReleaseMouseCapture();
 e.Handled = true;
 }
 }

 private void OnMouseWheel(object sender, MouseWheelEventArgs e)
 {
 var pos = e.GetPosition(this);
 var worldPt = ScreenToWorld(pos);
 
 // HUGE zoom steps -50% per notch!
 double factor = e.Delta >0 ?1.5 :1.0 /1.5;
 double newZoom = Math.Clamp(Zoom * factor,0.1,100000);
 
 // CRITICAL: Enforce minimum zoom based on window height to maintain aspect ratio
 // The function must maintain1:24 aspect ratio, so zoom is tied to height
 // minZoom = ActualHeight *24.0 ensures we don't zoom out past the design ratio
 double minZoom = ActualHeight *24.0;
 if (newZoom < minZoom)
 {
 newZoom = minZoom;
 // When at minimum zoom, recenter to default view
 double worldWidthVisible = ActualWidth / newZoom;
 ViewOrigin = new Point(
0.5 - worldWidthVisible /2.0, // Center horizontally
0.5 -1.0 /24.0 /2.0 // Center vertically at1:24 ratio
 );
 }
 else
 {
 // Normal zoom: zoom around mouse cursor
 ViewOrigin = new Point(
 worldPt.X - pos.X / newZoom,
 worldPt.Y - pos.Y / newZoom);
}
 
 Zoom = newZoom;
 InvalidateCurveCache();
 InvalidateVisual();
 e.Handled = true;
 }

 private Point WorldToScreen(Point w) => new((w.X - ViewOrigin.X) * Zoom, (w.Y - ViewOrigin.Y) * Zoom);
 private Point ScreenToWorld(Point s) => new(s.X / Zoom + ViewOrigin.X, s.Y / Zoom + ViewOrigin.Y);

 private int HitTest(Point screenPos)
 {
 double r2 = (HandleRadius +4) * (HandleRadius +4);
 for (int i =0; i < _points.Count; i++)
 {
 var c = WorldToScreen(_points[i]);
 double dx = c.X - screenPos.X, dy = c.Y - screenPos.Y;
 if (dx*dx + dy*dy <= r2) return i;
 }
 return -1;
 }

 private void InsertPoint(Point screenPos)
 {
 var world = ScreenToWorld(screenPos);
 world.X = Math.Clamp(world.X,0,1);
 world.Y = Math.Clamp(world.Y,0,1);
 
 double minDx = MinDeltaXpx / Zoom;
 int i =0;
 for (; i < _points.Count; i++)
 if (world.X < _points[i].X) break;
 
 double left = i >0 ? _points[i-1].X :0;
 double right = i < _points.Count ? _points[i].X :1.0;
 double minx = left + minDx, maxx = right - minDx;
 
 if (minx <= maxx)
 {
 world.X = Math.Clamp(world.X, minx, maxx);
 _points.Insert(i, world);
 _isDragging = true;
 _dragIndex = i;
 CaptureMouse();
 _pointsVersion++;
 InvalidateCurveCache();
 InvalidateVisual();
 }
 }
 }
}
