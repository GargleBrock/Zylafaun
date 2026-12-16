using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Zylafaun.Converters
{
 public class GridViewportConverter : IMultiValueConverter
 {
 public double BaseCell { get; set; } =32.0;
 public double MinCell { get; set; } =16.0;
 public double MaxCell { get; set; } =64.0;
 public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
 {
 if (values.Length <2) return new Rect(0,0, BaseCell, BaseCell);
 if (values[0] is not double w || values[1] is not double h) return new Rect(0,0, BaseCell, BaseCell);
 if (double.IsNaN(w) || double.IsNaN(h) || w <=0 || h <=0) return new Rect(0,0, BaseCell, BaseCell);
 double min = Math.Min(w, h);
 // Derive a desired size relative to a baseline to create smooth scaling
 double desired = BaseCell * (min /800.0); //800px baseline
 if (desired <=0 || double.IsNaN(desired) || double.IsInfinity(desired)) desired = BaseCell;
 // Snap within [MinCell, MaxCell] cycling by powers of two
 while (desired > MaxCell) desired *=0.5;
 while (desired < MinCell) desired *=2.0;
 return new Rect(0,0, desired, desired);
 }
 public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
 {
 throw new NotSupportedException();
 }
 }
}