using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Zylafaun.Models;

namespace Zylafaun.Views.Dialogs
{
    public partial class AttributeCreationDialog : DialogLiteWindow
    {
        public ObservableCollection<string> SymbolNames { get; } = new();
        public ReadOnlyObservableCollection<string> SymbolValueTypes { get; }
        private readonly ObservableCollection<string> _valueTypesBacking = new();

        private bool _addSymbolMode;
        private bool _addValueMode;
        private string? _pendingSymbol;

        public ObservableCollection<string> PendingAttributes { get; } = new();

        private static readonly Brush Cyan = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF1DDDE0")!);
        private static readonly Brush Grey = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF555555")!);

        public AttributeCreationDialog()
        {
            InitializeComponent();
            DataContext = this;
            LoadSymbols();
            LoadSymbolValueTypes();
            SymbolValueTypes = new ReadOnlyObservableCollection<string>(_valueTypesBacking);
            PendingAttributeDisplayList.ItemsSource = PendingAttributes;

            // Default: neither add mode is active.
            ApplyUiState();
        }

        private void ApplyUiState()
        {
            // Value types are only shown when Add Symbol+Value is active AND a symbol has been selected.
            var showValueTypes = _addValueMode && !string.IsNullOrEmpty(_pendingSymbol);

            // Symbol list highlights only when a mode is active.
            var showSymbolHighlight = _addSymbolMode || _addValueMode;

            var symbolBorder = FindName("SymbolListBorder") as Border;
            var valueBorder = FindName("ValueTypeListBorder") as Border;

            if (valueBorder != null)
                valueBorder.Visibility = showValueTypes ? Visibility.Visible : Visibility.Collapsed;

            // Highlights
            if (symbolBorder != null)
                symbolBorder.BorderBrush = !showSymbolHighlight ? Grey : (showValueTypes ? Grey : Cyan);

            if (valueBorder != null)
                valueBorder.BorderBrush = showValueTypes ? Cyan : Grey;

            if (!showValueTypes)
            {
                ValueTypeList.SelectedItem = null;
            }
        }

        private void LoadSymbols()
        {
            SymbolNames.Clear();
            foreach (var n in System.Enum.GetNames(typeof(ZySymbol)))
            {
                // Range sentinels are section boundaries, not choosable symbols.
                if (n.EndsWith("RangeBegin") || n.EndsWith("RangeEnd")) continue;
                SymbolNames.Add(n);
            }
        }

        private void LoadSymbolValueTypes()
        {
            _valueTypesBacking.Clear();
            _valueTypesBacking.Add("Integer");
            _valueTypesBacking.Add("FloatingPoint");
            _valueTypesBacking.Add("Boolean");
            _valueTypesBacking.Add("String");
        }

        private void SymbolSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            var text = (sender as TextBox)?.Text ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text)) return;
            var match = SymbolNames.FirstOrDefault(n => n.StartsWith(text, StringComparison.OrdinalIgnoreCase));
            if (match != null && SymbolList.Items.Contains(match))
            {
                SymbolList.SelectedItem = match;
                SymbolList.ScrollIntoView(match);
            }
        }

        private void AddSymbolToggle_Checked(object sender, RoutedEventArgs e)
        {
            _addSymbolMode = true;
            _addValueMode = false;
            _pendingSymbol = null;
            if (AddValueToggle.IsChecked == true) AddValueToggle.IsChecked = false;
            ApplyUiState();
        }

        private void AddSymbolToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            _addSymbolMode = false;
            _pendingSymbol = null;
            ApplyUiState();
        }

        private void AddValueToggle_Checked(object sender, RoutedEventArgs e)
        {
            _addValueMode = true;
            _addSymbolMode = false;
            _pendingSymbol = null;
            if (AddSymbolToggle.IsChecked == true) AddSymbolToggle.IsChecked = false;
            ApplyUiState();
        }

        private void AddValueToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            _addValueMode = false;
            _pendingSymbol = null;
            ApplyUiState();
        }

        private void SymbolList_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            var symbolName = SymbolList.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(symbolName)) return;

            if (!_addSymbolMode && !_addValueMode)
            {
                SymbolList.SelectedItem = null;
                return;
            }

            if (_addValueMode)
            {
                _pendingSymbol = symbolName;
                ApplyUiState();
                return;
            }

            if (_addSymbolMode)
            {
                AddPendingSymbolOnly(symbolName);
            }
        }

        private void AddPendingSymbolOnly(string symbolName)
        {
            PendingAttributes.Add(symbolName);
            SymbolList.SelectedItem = null;
        }

        private void SymbolList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_addSymbolMode && !_addValueMode)
            {
                if (SymbolList.SelectedItem != null)
                {
                    SymbolList.SelectedItem = null;
                }
                return;
            }

            if (_addValueMode)
            {
                _pendingSymbol = SymbolList.SelectedItem as string;
                ApplyUiState();
                return;
            }

            if (!_addSymbolMode) return;

            var symbolName = SymbolList.SelectedItem as string;
            if (string.IsNullOrWhiteSpace(symbolName)) return;

            AddPendingSymbolOnly(symbolName);
        }

        private void ValueTypeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_addValueMode || string.IsNullOrEmpty(_pendingSymbol)) return;
            var typeName = ValueTypeList.SelectedItem as string;
            if (string.IsNullOrEmpty(typeName)) return;
            if (!TryPromptForValue(typeName, out var display)) return;
            PendingAttributes.Add($"{_pendingSymbol}: {display}");
            _pendingSymbol = null;
            ValueTypeList.SelectedItem = null;
            SymbolList.SelectedItem = null;
            ApplyUiState();
        }

        private bool TryPromptForValue(string typeName, out string display)
        {
            display = string.Empty;
            var dlg = new ValueInputDialog(typeName, _pendingSymbol) { Owner = this };
            if (dlg.ShowDialog() != true) return false;
            var text = dlg.EnteredText ?? string.Empty;
            switch (typeName)
            {
                case "Integer":
                    if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var i))
                    {
                        display = i.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show(this, "Enter a valid integer.", "Invalid", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return TryPromptForValue(typeName, out display);
                case "FloatingPoint":
                case "RealNumber":
                    if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                    {
                        display = d.ToString(CultureInfo.InvariantCulture);
                        return true;
                    }
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show(this, "Enter a valid number.", "Invalid", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return TryPromptForValue(typeName, out display);
                case "Boolean":
                case "Boolian":
                    if (bool.TryParse(text, out var b))
                    {
                        display = b.ToString();
                        return true;
                    }
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show(this, "Enter true or false.", "Invalid", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return TryPromptForValue(typeName, out display);
                case "String":
                    display = text;
                    return true;
                default:
                    display = text;
                    return true;
            }
        }

        protected override void Accept()
        {
            base.Accept();
        }

        private void AddAttributeHelpButton_Click(object sender, RoutedEventArgs e)
        {
            Zylafaun.Views.Help.HelpService.Show("attribute-creation", this, modal: true);
        }
    }
}
