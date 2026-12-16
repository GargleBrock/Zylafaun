using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Zylafaun.Views.Controls
{
    public partial class DegreeWeightsEditor : UserControl
    {
        private ObservableCollection<DegreeWeightEntry> _entries = new();

        public static readonly DependencyProperty EditorTitleProperty =
            DependencyProperty.Register(nameof(EditorTitle), typeof(string), typeof(DegreeWeightsEditor),
                new PropertyMetadata("Degree Weights", OnEditorTitleChanged));

        public string EditorTitle
        {
            get => (string)GetValue(EditorTitleProperty);
            set => SetValue(EditorTitleProperty, value);
        }

        private static void OnEditorTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DegreeWeightsEditor editor)
            {
                editor.TitleTextBlock.Text = e.NewValue?.ToString() ?? "Degree Weights";
            }
        }

        public DegreeWeightsEditor()
        {
            InitializeComponent();
            DegreeWeightsDataGrid.ItemsSource = _entries;
        }

        public void LoadData(Dictionary<int, float> degreeWeights)
        {
            _entries.Clear();
            foreach (var kvp in degreeWeights.OrderBy(x => x.Key))
            {
                _entries.Add(new DegreeWeightEntry { Degree = kvp.Key, Weight = kvp.Value });
            }
        }

        public Dictionary<int, float> GetData()
        {
            var result = new Dictionary<int, float>();
            foreach (var entry in _entries)
            {
                result[entry.Degree] = entry.Weight;
            }
            return result;
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(NewDegreeTextBox.Text, out int degree))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Please enter a valid integer degree.", "Invalid Input", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!float.TryParse(NewWeightTextBox.Text, out float weight))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Please enter a valid weight (float).", "Invalid Input", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var existing = _entries.FirstOrDefault(e => e.Degree == degree);
            if (existing != null)
            {
                existing.Weight = weight;
            }
            else
            {
                _entries.Add(new DegreeWeightEntry { Degree = degree, Weight = weight });
            }

            NewDegreeTextBox.Clear();
            NewWeightTextBox.Clear();
            DegreeWeightsDataGrid.Items.Refresh();
        }

        private void RemoveButton_Click(object sender, RoutedEventArgs e)
        {
            if (DegreeWeightsDataGrid.SelectedItem is DegreeWeightEntry entry)
            {
                _entries.Remove(entry);
            }
        }

        public class DegreeWeightEntry
        {
            public int Degree { get; set; }
            public float Weight { get; set; }
        }
    }
}
