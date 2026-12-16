using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Zylafaun.Views.Controls.Legacy
{
 public partial class FunctionEditorControlV1 : UserControl
 {
 private readonly Polyline _curve; // normalized points [0..1]
 private readonly System.Windows.Shapes.Path _smoothPath;
 private readonly List<Ellipse> _handles = new();
 private Canvas? _gridCanvas;
 private bool _isDragging;
 private int _dragIndex = -1;
 private const double HandleRadius =4.0;
 private const double MinDeltaX =2.0;
 private const int SamplesPerSegment =32;
 private const double MinCellPx =16.0;
 private const double MaxCellPx =64.0;
 private double _gridUnit =1.0;
 private double _gridScale =32.0;
 private Size _lastCanvasSize = new Size(0,0);

 public FunctionEditorControlV1()
 {
 InitializeComponent();
 RightButtons = new ObservableCollection<FrameworkElement>();
 _gridCanvas = FindName("PART_GridCanvas") as Canvas;
 _smoothPath = new System.Windows.Shapes.Path { Stroke = new SolidColorBrush(Color.FromRgb(0x7A,0xFF,0x00)), StrokeThickness = 1, SnapsToDevicePixels = true, IsHitTestVisible = false };
 PART_FunctionCanvas.Children.Add(_smoothPath);
 _curve = new Polyline { Stroke = Brushes.Transparent, StrokeThickness =0, SnapsToDevicePixels = true };
 PART_FunctionCanvas.Children.Add(_curve);
 Loaded += (_, __) =>
 {
 _gridCanvas = FindName("PART_GridCanvas") as Canvas;
 if (_curve.Points.Count ==0) ResetDefaultShape();
 var size = new Size(PART_FunctionCanvas.ActualWidth, PART_FunctionCanvas.ActualHeight);
 UpdateGridScale(size);
 DrawGrid();
 UpdateSmoothPath();
 UpdateHandles();
 };
 }

 public FunctionEditorControlV1(string title, string domainName, string rangeName) : this()
 { Title = title; DomainName = domainName; RangeName = rangeName; }

 public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(nameof(Title), typeof(string), typeof(FunctionEditorControlV1), new PropertyMetadata("Function"));
 public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
 public static readonly DependencyProperty DomainNameProperty = DependencyProperty.Register(nameof(DomainName), typeof(string), typeof(FunctionEditorControlV1), new PropertyMetadata("Domain"));
 public string DomainName { get => (string)GetValue(DomainNameProperty); set => SetValue(DomainNameProperty, value); }
 public static readonly DependencyProperty RangeNameProperty = DependencyProperty.Register(nameof(RangeName), typeof(string), typeof(FunctionEditorControlV1), new PropertyMetadata("Range"));
 public string RangeName { get => (string)GetValue(RangeNameProperty); set => SetValue(RangeNameProperty, value); }
 public static readonly DependencyProperty RightButtonsProperty = DependencyProperty.Register(nameof(RightButtons), typeof(ObservableCollection<FrameworkElement>), typeof(FunctionEditorControlV1), new PropertyMetadata(null));
 public ObservableCollection<FrameworkElement> RightButtons { get => (ObservableCollection<FrameworkElement>)GetValue(RightButtonsProperty); set => SetValue(RightButtonsProperty, value); }
 public static readonly DependencyProperty IsSmoothProperty = DependencyProperty.Register(nameof(IsSmooth), typeof(bool), typeof(FunctionEditorControlV1), new PropertyMetadata(true, OnSmoothnessChanged));
 public bool IsSmooth { get => (bool)GetValue(IsSmoothProperty); set => SetValue(IsSmoothProperty, value); }
 private static void OnSmoothnessChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is FunctionEditorControlV1 c) c.UpdateSmoothPath(); }
 public static readonly DependencyProperty SmoothingTensionProperty = DependencyProperty.Register(nameof(SmoothingTension), typeof(double), typeof(FunctionEditorControlV1), new PropertyMetadata(0.5, OnTensionChanged));
 public double SmoothingTension { get => (double)GetValue(SmoothingTensionProperty); set => SetValue(SmoothingTensionProperty, Math.Clamp(value,0,1)); }
 private static void OnTensionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) { if (d is FunctionEditorControlV1 c) c.UpdateSmoothPath(); }

 private void FunctionCanvas_SizeChanged(object sender, SizeChangedEventArgs e) { UpdateGridScale(e.NewSize); DrawGrid(); UpdateSmoothPath(); UpdateHandles(); }
 private void FunctionCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
 {
 PART_FunctionCanvas.Focus(); var pos = e.GetPosition(PART_FunctionCanvas); int idx = HitTestPoint(pos,8);
 if (idx >=0) { _isDragging = true; _dragIndex = idx; PART_FunctionCanvas.CaptureMouse(); return; }
 int insertIdx = InsertPointSorted(pos); _isDragging = insertIdx >=0; _dragIndex = insertIdx; if (_isDragging) PART_FunctionCanvas.CaptureMouse(); UpdateSmoothPath(); UpdateHandles();
 }
 private void FunctionCanvas_MouseMove(object sender, MouseEventArgs e)
 {
 if (!_isDragging || _dragIndex <0) return; var pos = e.GetPosition(PART_FunctionCanvas);
 var w = Math.Max(1.0, PART_FunctionCanvas.ActualWidth); var h = Math.Max(1.0, PART_FunctionCanvas.ActualHeight);
 var norm = new Point(Math.Clamp(pos.X / w,0,1), Math.Clamp(pos.Y / h,0,1)); double minDx = MinDeltaX / w;
 double minX = _dragIndex >0 ? _curve.Points[_dragIndex -1].X + minDx :0; double maxX = _dragIndex < _curve.Points.Count -1 ? _curve.Points[_dragIndex +1].X - minDx :1;
 norm.X = Math.Clamp(norm.X, minX, maxX); _curve.Points[_dragIndex] = norm; UpdateSmoothPath(); UpdateHandles();
 }
 private void FunctionCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e) { if (!_isDragging) return; _isDragging = false; _dragIndex = -1; PART_FunctionCanvas.ReleaseMouseCapture(); }

 private void ResetDefaultShape() { _curve.Points.Clear(); _curve.Points.Add(new Point(0,0.5)); _curve.Points.Add(new Point(1,0.5)); }
 private Point ToCanvas(Point n) { var w = Math.Max(1.0, PART_FunctionCanvas.ActualWidth); var h = Math.Max(1.0, PART_FunctionCanvas.ActualHeight); return new Point(n.X * w, n.Y * h); }
 private int HitTestPoint(Point p, double r) { double r2 = r*r; for (int i=0;i<_curve.Points.Count;i++){ var c = ToCanvas(_curve.Points[i]); double dx=c.X-p.X, dy=c.Y-p.Y; if(dx*dx+dy*dy<=r2) return i;} return -1; }
 private int InsertPointSorted(Point p) { var w=Math.Max(1.0,PART_FunctionCanvas.ActualWidth); var h=Math.Max(1.0,PART_FunctionCanvas.ActualHeight); var n=new Point(Math.Clamp(p.X/w,0,1),Math.Clamp(p.Y/h,0,1)); double minDx=MinDeltaX/w; int i=0; for(;i<_curve.Points.Count;i++) if(n.X<_curve.Points[i].X) break; double left=i>0?_curve.Points[i-1].X:0; double right=i<_curve.Points.Count?_curve.Points[Math.Min(i,_curve.Points.Count-1)].X:1; double minx=left+minDx,maxx=right-minDx; if(minx>maxx) return -1; n.X=Math.Clamp(n.X,minx,maxx); _curve.Points.Insert(i,n); return i; }
 private void UpdateSmoothPath()
 {
 if(!IsSmooth||_curve.Points.Count<2){_smoothPath.Data=null;return;} var pts=_curve.Points.Select(ToCanvas).ToList(); var g=new PathGeometry(); var f=new PathFigure{StartPoint=pts[0],IsClosed=false,IsFilled=false}; var seg=new PolyLineSegment(); seg.Points.Add(pts[0]);
 for(int i=0;i<pts.Count-1;i++){ var p0=i==0?pts[0]:pts[i-1]; var p1=pts[i]; var p2=pts[i+1]; var p3=i+2<pts.Count?pts[i+2]:pts[^1]; double s=1.0-SmoothingTension; double dx=p2.X-p1.X; if(dx<=0) continue; for(int k=1;k<=SamplesPerSegment;k++){ double t=(double)k/SamplesPerSegment; double x=p1.X+dx*t; Vector m1=(p2-p0); m1*=s/2.0; Vector m2=(p3-p1); m2*=s/2.0; double t2=t*t,t3=t2*t; double y=(2*t3-3*t2+1)*p1.Y+(t3-2*t2+t)*m1.Y+(-2*t3+3*t2)*p2.Y+(t3-t2)*m2.Y; double ch=Math.Max(1.0,PART_FunctionCanvas.ActualHeight); y=Math.Clamp(y,0,ch); seg.Points.Add(new Point(x,y)); } }
 f.Segments.Add(seg); g.Figures.Add(f); _smoothPath.Data=g;
 }
 private void UpdateGridScale(Size newSize){ double newMin=Math.Max(1.0,Math.Min(newSize.Width,newSize.Height)); double oldMin=Math.Max(1.0,Math.Min(_lastCanvasSize.Width,_lastCanvasSize.Height)); double factor=newMin/oldMin; if(!double.IsFinite(factor)||factor<=0) factor=1; _gridScale*=factor; _lastCanvasSize=newSize; double cell=_gridScale*_gridUnit; while(cell>MaxCellPx){ _gridScale*=0.5; _gridUnit*=2; cell=_gridScale*_gridUnit;} while(cell<MinCellPx){ _gridScale*=2; _gridUnit*=0.5; cell=_gridScale*_gridUnit; } }
 private void DrawGrid(){ var g=_gridCanvas; if(g==null) return; g.Children.Clear(); double w=PART_FunctionCanvas.ActualWidth,h=PART_FunctionCanvas.ActualHeight; if(w<=0||h<=0) return; double major=_gridScale*_gridUnit; double step=major/4.0; if(!double.IsFinite(step)||step<=0) return; var minor=new SolidColorBrush(Color.FromArgb(64,200,200,200)); var maj=new SolidColorBrush(Color.FromArgb(96,200,200,200)); int max=8000,c=0; for(double x=0,idx=0;x<=w&&c<max;x+=step,idx++){ var ln=new Line{X1=x,X2=x,Y1=0,Y2=h,StrokeThickness=1,Stroke=(idx%4==0)?maj:minor}; ln.SnapsToDevicePixels=true; g.Children.Add(ln); c++; } for(double y=0,idx=0;y<=h&&c<max;y+=step,idx++){ var ln=new Line{X1=0,X2=w,Y1=y,Y2=y,StrokeThickness=1,Stroke=(idx%4==0)?maj:minor}; ln.SnapsToDevicePixels=true; g.Children.Add(ln); c++; } }

 public void SetNormalizedPoints(IEnumerable<Point> points){ if(points==null) return; var ordered=points.Select(p=>new Point(Math.Clamp(p.X,0,1),Math.Clamp(p.Y,0,1))).OrderBy(p=>p.X).ToList(); _curve.Points.Clear(); if(ordered.Count==0){ ResetDefaultShape(); return;} foreach(var p in ordered) _curve.Points.Add(p); UpdateSmoothPath(); UpdateHandles(); }
 public IReadOnlyList<Point> GetNormalizedPoints()=>_curve.Points.ToList();
 public void ResetToFlat(double y){ y=Math.Clamp(y,0,1); _curve.Points.Clear(); _curve.Points.Add(new Point(0,y)); _curve.Points.Add(new Point(1,y)); UpdateSmoothPath(); UpdateHandles(); }
 private void UpdateHandles(){ for(int i=_handles.Count;i<_curve.Points.Count;i++){ var dot=new Ellipse{Width=HandleRadius*2,Height=HandleRadius*2,Fill=Brushes.White,Stroke=Brushes.Black,StrokeThickness=1,IsHitTestVisible=false}; _handles.Add(dot); PART_FunctionCanvas.Children.Add(dot);} while(_handles.Count>_curve.Points.Count){ var last=_handles[^1]; PART_FunctionCanvas.Children.Remove(last); _handles.RemoveAt(_handles.Count-1);} for(int i=0;i<_curve.Points.Count;i++){ var p=ToCanvas(_curve.Points[i]); Canvas.SetLeft(_handles[i],p.X-HandleRadius); Canvas.SetTop(_handles[i],p.Y-HandleRadius);} }
 }
}
