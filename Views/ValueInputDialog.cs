using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Documents;

namespace Zylafaun.Views
{
 public class ValueInputDialog : Window
 {
 private readonly TextBox _textBox;
 public string? EnteredText { get; private set; }

 public ValueInputDialog(string typeName, string? symbolName = null)
 {
 Title = "Enter Value";
 Width =360;
 Height =160;
 WindowStartupLocation = WindowStartupLocation.CenterOwner;
 ResizeMode = ResizeMode.NoResize;
 Background = (Brush)new BrushConverter().ConvertFrom("#FF2D2D30")!;

 var grid = new Grid { Margin = new Thickness(12) };
 grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
 grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
 grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

 var prompt = new TextBlock
 {
 Foreground = (Brush)new BrushConverter().ConvertFrom("#FFBBBBBB")!,
 Margin = new Thickness(0,0,0,8)
 };

 // Prompt format: Enter <type> value for <symbol>:
 // Symbol is highlighted in teal.
 prompt.Inlines.Add(new Run("Enter "));
 prompt.Inlines.Add(new Run(typeName));
 prompt.Inlines.Add(new Run(" value"));
 if (!string.IsNullOrWhiteSpace(symbolName))
 {
 var teal = (Brush)new BrushConverter().ConvertFrom("#FF1DDDE0")!;
 prompt.Inlines.Add(new Run(" for "));
 prompt.Inlines.Add(new Run(symbolName) { Foreground = teal, FontWeight = FontWeights.Bold });
 }
 prompt.Inlines.Add(new Run(":"));

 Grid.SetRow(prompt,0);
 grid.Children.Add(prompt);

 _textBox = new TextBox
 {
 Height =26,
 Background = (Brush)new BrushConverter().ConvertFrom("#FF2D2D30")!,
 Foreground = Brushes.White,
 BorderBrush = (Brush)new BrushConverter().ConvertFrom("#FF555555")!
 };
 Grid.SetRow(_textBox,1);
 grid.Children.Add(_textBox);

 var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,12,0,0) };
 var ok = new Button { Content = "OK", Width =80, IsDefault = true, Margin = new Thickness(6,0,0,0) };
 ok.Click += (_, __) => { EnteredText = _textBox.Text; DialogResult = true; Close(); };
 var cancel = new Button { Content = "Cancel", Width =80, IsCancel = true, Margin = new Thickness(6,0,0,0) };
 buttons.Children.Add(ok);
 buttons.Children.Add(cancel);
 Grid.SetRow(buttons,2);
 grid.Children.Add(buttons);

 Content = grid;
 Loaded += (_, __) => _textBox.Focus();
 }
 }
}
