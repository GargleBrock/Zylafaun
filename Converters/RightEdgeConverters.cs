using System;
using System.Globalization;
using System.Windows.Data;

namespace Zylafaun.Converters
{
 public sealed class SumConverter : IMultiValueConverter
 {
 public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
 {
 double sum =0d;
 if (values != null)
 {
 foreach (var v in values)
 {
 if (v is double d && !double.IsNaN(d)) sum += d;
 }
 }
 if (parameter != null && double.TryParse(parameter.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var add))
 sum += add;
 return sum;
 }
 public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
 {
 return new object[targetTypes.Length];
 }
 }

 public sealed class RightEdgeRemainingConverter : IMultiValueConverter
 {
 private static double Get(object o) => (o is double d && !double.IsNaN(d)) ? d :0d;
 public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
 {
 if (values == null) return 0d;
 double tempoLabel = values.Length >0 ? Get(values[0]) :0d;
 double bpmBox = values.Length >1 ? Get(values[1]) :0d;
 double spacer = values.Length >2 ? Get(values[2]) :0d;
 double combo = values.Length >3 ? Get(values[3]) :0d;
 double beats = values.Length >4 ? Get(values[4]) :0d;
 double slash = values.Length >5 ? Get(values[5]) :0d;
 double beatUnit = values.Length >6 ? Get(values[6]) :0d;
 double spacer2 = values.Length >7 ? Get(values[7]) :0d;
 double measuresLabel = values.Length >8 ? Get(values[8]) :0d;
 double rightEdge = tempoLabel + bpmBox + spacer + combo;
 double consumed = beats + slash + beatUnit + spacer2 + measuresLabel;
 double result = rightEdge - consumed;
 return result <0 ?0d : result;
 }
 public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
 {
 return new object[targetTypes.Length];
 }
 }
}
