using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Data;

namespace Zylafaun.Converters
{
 /// <summary>
 /// Multi-value converter for binding a checkbox to membership of an int channel index in a List<int>.
 /// values[0] = List<int> (ChannelIndices)
 /// values[1] = int (Channel index)
 /// </summary>
 public sealed class ChannelMembershipConverter : IMultiValueConverter
 {
 public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
 {
 if (values.Length <2) return false;
 if (values[0] is IEnumerable<int> list && values[1] is int ch)
 {
 return list.Contains(ch);
 }
 return false;
 }

 public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
 {
 // value = bool (IsChecked)
 // targetTypes[0] should be IEnumerable<int>, targetTypes[1] is int (one-way, ignore)
 var resultList = new List<int>();
 int channel = -1;
 if (parameter is int p) channel = p; // not used (we rely on values)
 // We cannot access original list & channel here directly; multi-binding supplies them via binding targets.
 // WPF will call ConvertBack with value plus original sources not provided; so we cannot modify in-place safely.
 // Instead, we design binding so first source (ChannelIndices) is TwoWay and we reconstruct list by reading current list via BindingExpression Update BEFORE convert.
 // Simpler approach: do nothing; membership updates handled by CheckBox Checked/Unchecked event in code-behind if needed.
 // Returning Binding.DoNothing prevents overwriting the collection.
 return new object[] { System.Windows.Data.Binding.DoNothing, System.Windows.Data.Binding.DoNothing };
 }
 }
}
