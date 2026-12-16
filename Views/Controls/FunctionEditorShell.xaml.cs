using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Zylafaun.Views.Controls
{
 public partial class FunctionEditorShell : UserControl
 {
 public FunctionEditorShell()
 {
 InitializeComponent();
 RightButtons = new ObservableCollection<FrameworkElement>();

 // Focus the surface on mouse enter for consistent input routing
 Loaded += (_, __) =>
 {
 if (PART_Surface != null)
 {
 PART_Surface.MouseEnter += (_, __2) => { if (!PART_Surface.IsKeyboardFocusWithin) PART_Surface.Focus(); };
 }
 };
 }

 public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
 nameof(Title), typeof(string), typeof(FunctionEditorShell), new PropertyMetadata("Function"));
 public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

 public static readonly DependencyProperty DomainNameProperty = DependencyProperty.Register(
 nameof(DomainName), typeof(string), typeof(FunctionEditorShell), new PropertyMetadata("Domain"));
 public string DomainName { get => (string)GetValue(DomainNameProperty); set => SetValue(DomainNameProperty, value); }

 public static readonly DependencyProperty RangeNameProperty = DependencyProperty.Register(
 nameof(RangeName), typeof(string), typeof(FunctionEditorShell), new PropertyMetadata("Range"));
 public string RangeName { get => (string)GetValue(RangeNameProperty); set => SetValue(RangeNameProperty, value); }

 public static readonly DependencyProperty RightButtonsProperty = DependencyProperty.Register(
 nameof(RightButtons), typeof(ObservableCollection<FrameworkElement>), typeof(FunctionEditorShell), new PropertyMetadata(null));
 public ObservableCollection<FrameworkElement> RightButtons { get => (ObservableCollection<FrameworkElement>)GetValue(RightButtonsProperty); set => SetValue(RightButtonsProperty, value); }

 public static readonly DependencyProperty IsSmoothProperty = DependencyProperty.Register(
 nameof(IsSmooth), typeof(bool), typeof(FunctionEditorShell), new PropertyMetadata(true));
 public bool IsSmooth { get => (bool)GetValue(IsSmoothProperty); set => SetValue(IsSmoothProperty, value); }

 public static readonly DependencyProperty SmoothingTensionProperty = DependencyProperty.Register(
 nameof(SmoothingTension), typeof(double), typeof(FunctionEditorShell), new PropertyMetadata(0.5));
 public double SmoothingTension { get => (double)GetValue(SmoothingTensionProperty); set => SetValue(SmoothingTensionProperty, value); }
 }
}
