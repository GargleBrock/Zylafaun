using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace Zylafaun.Services.Labels
{
 public sealed class HybridLabelManager
 {
 private readonly Viewport3D _viewport;
 private readonly Canvas _overlay;
 private readonly Dictionary<object, TextBlock> _overlayLabels = new();
 public double BillboardThreshold =12.0; // not implemented here, overlay only for now
 public HybridLabelManager(Viewport3D viewport, Canvas overlay)
 { _viewport = viewport; _overlay = overlay; }

 public void UpdateLabel(object key, string text, Point3D world, PerspectiveCamera cam)
 {
 if (!_overlayLabels.TryGetValue(key, out var tb))
 {
 tb = new TextBlock { Foreground = Brushes.White, Background = Brushes.Transparent, Text = text, FontWeight = FontWeights.SemiBold };
 _overlay.Children.Add(tb); _overlayLabels[key] = tb;
 }
 tb.Text = text;
 var m = ComputeViewProj(cam, _overlay.ActualWidth, _overlay.ActualHeight);
 var p = m.Transform(world);
 if (p.Z <=0)
 { tb.Visibility = Visibility.Collapsed; return; }
 tb.Visibility = Visibility.Visible;
 var sx = (p.X / p.Z) * (_overlay.ActualWidth/2) + (_overlay.ActualWidth/2);
 var sy = (-p.Y / p.Z) * (_overlay.ActualHeight/2) + (_overlay.ActualHeight/2);
 Canvas.SetLeft(tb, sx +6);
 Canvas.SetTop(tb, sy -6);
 }

 public void Clear()
 {
 foreach (var tb in _overlayLabels.Values) _overlay.Children.Remove(tb);
 _overlayLabels.Clear();
 }

 static Matrix3D ComputeViewProj(PerspectiveCamera cam, double width, double height)
 {
 var z = -cam.LookDirection; z.Normalize();
 var x = Vector3D.CrossProduct(cam.UpDirection, z); x.Normalize();
 var y = Vector3D.CrossProduct(z, x);
 var pos = cam.Position;
 var view = new Matrix3D(
 x.X, y.X, z.X,0,
 x.Y, y.Y, z.Y,0,
 x.Z, y.Z, z.Z,0,
 -Vector3D.DotProduct((Vector3D)pos, x), -Vector3D.DotProduct((Vector3D)pos, y), -Vector3D.DotProduct((Vector3D)pos, z),1);
 double fov = cam.FieldOfView * Math.PI /180.0;
 double zn =0.1, zf =1000;
 double h =1 / Math.Tan(fov/2);
 double aspect = width / Math.Max(1.0, height);
 var proj = new Matrix3D(
 h/aspect,0,0,0,
0, h,0,0,
0,0, zf/(zf-zn),1,
0,0, (-zn*zf)/(zf-zn),0);
 return view * proj;
 }
 }
}
