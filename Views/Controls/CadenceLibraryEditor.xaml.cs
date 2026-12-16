using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Views.Controls
{
    public partial class CadenceLibraryEditor : UserControl
    {
        private List<CadencePattern> _cadencePatterns = new();
        private ObservableCollection<CadenceDisplayItem> _displayItems = new();
        private string _modeName = "Unknown Mode";
        private string _tonicName = "D";
        private string _finalName = "D";

        public static readonly DependencyProperty EditorTitleProperty =
            DependencyProperty.Register(nameof(EditorTitle), typeof(string), typeof(CadenceLibraryEditor),
                new PropertyMetadata("Cadence Library", OnEditorTitleChanged));

        public string EditorTitle
        {
            get => (string)GetValue(EditorTitleProperty);
            set => SetValue(EditorTitleProperty, value);
        }

        private static void OnEditorTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is CadenceLibraryEditor editor)
            {
                editor.TitleTextBlock.Text = e.NewValue?.ToString() ?? "Cadence Library";
            }
        }

        public CadenceLibraryEditor()
        {
            InitializeComponent();
            CadenceListBox.ItemsSource = _displayItems;
            UpdateNotationControl(null);
        }

        /// <summary>
        /// Sets the mode context for proper note name display.
        /// </summary>
        public void SetModeContext(string modeName, string tonicName, string finalName)
        {
            _modeName = modeName;
            _tonicName = tonicName;
            _finalName = finalName;
            
            // Update the notation control if there's a selection
            if (CadenceListBox.SelectedItem is CadenceDisplayItem item)
            {
                UpdateNotationControl(item.Pattern);
            }
        }

        public void LoadData(List<CadencePattern> cadences)
        {
            _cadencePatterns = new List<CadencePattern>(cadences);
            RefreshList();
        }

        public List<CadencePattern> GetData()
        {
            return new List<CadencePattern>(_cadencePatterns);
        }

        /// <summary>
        /// Raised whenever the user mutates the cadence list (add / edit / remove).
        /// Hosts should subscribe to push the new list into their owning model/config
        /// so the changes are captured by the next save — the editor itself only mutates
        /// its in-memory copy and does not own persistence.
        /// </summary>
        public event EventHandler? DataChanged;

        private void RaiseDataChanged()
        {
            DataChanged?.Invoke(this, EventArgs.Empty);
        }

        private void RefreshList()
        {
            _displayItems.Clear();
            // Strongest first: sort by Weight descending so the most heavily-weighted
            // cadences appear at the top of the list. This is purely a presentation
            // ordering — the underlying _cadencePatterns list keeps its insertion order
            // so weight edits don't quietly reshuffle the persisted collection.
            foreach (var cadence in _cadencePatterns.OrderByDescending(c => c.Weight))
            {
                _displayItems.Add(new CadenceDisplayItem
                {
                    Pattern = cadence,
                    NameText = cadence.Name,
                    SequenceText = string.Join(", ", cadence.DegreeSequence),
                    WeightText = cadence.Weight.ToString("0.0")
                });
            }
        }

        private void UpdateNotationControl(CadencePattern? cadence)
        {
            if (cadence == null || cadence.DegreeSequence.Count == 0)
            {
                CadenceNotationControl.IntervalValues = null;
            }
            else
            {
                CadenceNotationControl.IntervalValues = cadence.DegreeSequence.ToList();
            }

            CadenceNotationControl.ModeName = _modeName;
            CadenceNotationControl.TonicName = _tonicName;
            CadenceNotationControl.FinalName = _finalName;
        }

        private void AddButton_Click(object sender, RoutedEventArgs e)
        {
            var newCadence = new CadencePattern
            {
                Id = $"new_cadence_{_cadencePatterns.Count + 1}",
                Name = "New Cadence",
                DegreeSequence = new List<int>(),
                Weight = 1.0f
            };

            var owner = Window.GetWindow(this);
            var dialog = new CadenceFormulaDialog(newCadence, _modeName, _tonicName, _finalName, isAddMode: true)
            {
                Owner = owner,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = owner.Left + owner.Width - 350 - 40,
                Top = owner.Top + owner.Height - 340 - 60
            };

            if (dialog.ShowDialog() == true)
            {
                _cadencePatterns.Add(dialog.CadencePattern);
                RefreshList();
                RaiseDataChanged();
            }
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            if (CadenceListBox.SelectedItem is CadenceDisplayItem item && item.Pattern != null)
            {
                var owner = Window.GetWindow(this);
                var dialog = new CadenceFormulaDialog(item.Pattern, _modeName, _tonicName, _finalName, isAddMode: false)
                {
                    Owner = owner,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = owner.Left + owner.Width - 350 - 40,
                    Top = owner.Top + owner.Height - 340 - 60
                };

                if (dialog.ShowDialog() == true)
                {
                    int idx = _cadencePatterns.FindIndex(x => x.Id == item.Pattern.Id);
                    if (idx >= 0)
                        _cadencePatterns[idx] = dialog.CadencePattern;

                    RefreshList();
                    UpdateNotationControl(_cadencePatterns[idx]);
                    RaiseDataChanged();
                }
            }
        }

        private void RemoveButton_Click(object sender, RoutedEventArgs e)
        {
            if (CadenceListBox.SelectedItem is CadenceDisplayItem item && item.Pattern != null)
            {
                _cadencePatterns.RemoveAll(p => p.Id == item.Pattern.Id);
                RefreshList();
                UpdateNotationControl(null);
                RaiseDataChanged();
            }
        }

        private void CadenceListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (CadenceListBox.SelectedItem is CadenceDisplayItem item)
                UpdateNotationControl(item.Pattern);
            else
                UpdateNotationControl(null);
        }

        public class CadenceDisplayItem
        {
            public CadencePattern? Pattern { get; set; }
            public string NameText { get; set; } = string.Empty;
            public string SequenceText { get; set; } = string.Empty;
            public string WeightText { get; set; } = string.Empty;
        }

    }
}
