using System.Windows;
using Zylafaun.Models;

namespace Zylafaun
{
  /// <summary>
/// Interaction logic for MeasurePropertiesDialog.xaml
 /// Stub dialog for editing measure properties
  /// </summary>
    public partial class MeasurePropertiesDialog : Window
    {
        private readonly Measure _measure;

public MeasurePropertiesDialog(Measure measure)
  {
  InitializeComponent();
    _measure = measure;
 
  // Display measure number
txtMeasureNumber.Text = measure.MeasureNumber.ToString();
 }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
 Close();
      }
    }
}
