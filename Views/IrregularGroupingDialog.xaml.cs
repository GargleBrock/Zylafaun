using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Zylafaun.Views
{
    public partial class IrregularGroupingDialog : Window
    {
        public int[]? SelectedGrouping { get; private set; }

        public IrregularGroupingDialog(int numerator, int denominator, List<int[]> groupings)
        {
            InitializeComponent();

            HeaderText.Text = $"Select grouping for {numerator}/{denominator}";

            foreach (var g in groupings)
            {
                GroupingList.Items.Add(new GroupingItem
                {
                    Groups = g,
                    Display = string.Join(" + ", g)
                });
            }

            if (GroupingList.Items.Count > 0)
                GroupingList.SelectedIndex = 0;
        }

        private void OnOkClick(object sender, RoutedEventArgs e)
        {
            if (GroupingList.SelectedItem is GroupingItem item)
            {
                SelectedGrouping = item.Groups;
                DialogResult = true;
            }
            else
            {
                DialogResult = false;
            }

            Close();
        }

        private class GroupingItem
        {
            public required int[] Groups { get; init; }
            public required string Display { get; init; }
            public override string ToString() => Display;
        }
    }
}
