using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Models;
using Zylafaun.ViewModels;

namespace Zylafaun.Views
{
    public partial class ChannelViewSetsDialog : Window
    {
        public ChannelViewSetsDialog(PianoRollViewModel vm)
        {
            InitializeComponent();
            DataContext = vm;
            if (vm.SelectedChannelSet == null)
            {
                vm.SelectedChannelSet = vm.ChannelSets.FirstOrDefault() ?? ChannelSet.CreateDefaultAllChannels(Array.Empty<int>());
                if (!vm.ChannelSets.Contains(vm.SelectedChannelSet)) vm.ChannelSets.Add(vm.SelectedChannelSet);
            }
        }

        private void CheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (DataContext is not PianoRollViewModel vm) return;
            if (sender is CheckBox cb && cb.Tag is int ch)
            {
                var set = vm.SelectedChannelSet;
                if (set != null && !set.IsSystemDefault && !set.ChannelIndices.Contains(ch))
                {
                    set.ChannelIndices.Add(ch);
                    set.ChannelIndices.Sort();
                    set.UpdatedAt = System.DateTimeOffset.UtcNow;
                    vm.NotifyChannelSetsEdited();
                }
            }
        }

        private void CheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (DataContext is not PianoRollViewModel vm) return;
            if (sender is CheckBox cb && cb.Tag is int ch)
            {
                var set = vm.SelectedChannelSet;
                if (set != null && !set.IsSystemDefault && set.ChannelIndices.Contains(ch))
                {
                    set.ChannelIndices.Remove(ch);
                    set.UpdatedAt = System.DateTimeOffset.UtcNow;
                    vm.NotifyChannelSetsEdited();
                }
            }
        }

        private void ChannelCheckbox_Loaded(object sender, RoutedEventArgs e)
        {
            if (DataContext is not PianoRollViewModel vm) return;
            if (sender is CheckBox cb && cb.Tag is int ch)
            {
                var set = vm.SelectedChannelSet;
                cb.IsChecked = set != null && set.ChannelIndices.Contains(ch);
            }
        }
    }
}