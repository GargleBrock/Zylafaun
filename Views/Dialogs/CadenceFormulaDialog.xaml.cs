using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Dialogs
{
    public partial class CadenceFormulaDialog : DialogLiteWindow
    {
        private CadencePattern _cadence;
        private List<int> _degreeSequence = new();
        private string _modeName;
        private string _tonicName;
        private string _finalName;
        private bool _isAddMode;

        public CadenceFormulaDialog(CadencePattern cadencePattern, string modeName = "Unknown Mode", string tonicName = "D", string finalName = "D", bool isAddMode = false)
        {
            InitializeComponent();
            _cadence = cadencePattern;
            _modeName = modeName;
            _tonicName = tonicName;
            _finalName = finalName;
            _isAddMode = isAddMode;
            DialogTitle = _isAddMode ? "New Cadence Formula" : "Edit Cadence Formula";
            LoadData();
        }

        public CadencePattern CadencePattern => _cadence;

        private void LoadData()
        {
            NameTextBox.Text = _cadence.Name;
            WeightTextBox.Text = _cadence.Weight.ToString();
            OrnamentPrefixTextBox.Text = _cadence.AllowedOrnamentPrefixLength.ToString();

            ApproachDirectionComboBox.SelectedIndex = _cadence.PreferredApproachDirection switch
            {
                1 => 0,
                0 => 1,
                -1 => 2,
                _ => 1
            };

            if (_isAddMode)
            {
                _degreeSequence = new List<int>();
                DegreeSequenceTextBox.Text = string.Empty;
            }
            else
            {
                _degreeSequence = _cadence.DegreeSequence.ToList();
                DegreeSequenceTextBox.Text = string.Join(", ", _degreeSequence);
            }

            UpdateNotationControl();
        }

        private void UpdateNotationControl()
        {
            CadenceNotationControl.IntervalValues = _degreeSequence;
            CadenceNotationControl.ModeName = _modeName;
            CadenceNotationControl.TonicName = _tonicName;
            CadenceNotationControl.FinalName = _finalName;
        }

        private void DegreeSequenceTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _degreeSequence = ParseDegreeSequence(DegreeSequenceTextBox.Text);
            UpdateNotationControl();
        }

        private static List<int> ParseDegreeSequence(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return new List<int>();

            var degrees = new List<int>();
            var parts = input.Split(',');
            foreach (var part in parts)
            {
                if (int.TryParse(part.Trim(), out int degree))
                    degrees.Add(degree);
            }
            return degrees;
        }

        protected override void Accept()
        {
            if (!ValidateAndSave())
                return;

            base.Accept();
        }

        private bool ValidateAndSave()
        {
            var name = NameTextBox.Text;
            var id = _isAddMode
                ? name.Trim().Replace(' ', '_').ToLowerInvariant()
                : _cadence.Id;

            if (!float.TryParse(WeightTextBox.Text, out float weight) || weight <= 0)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Weight must be a positive number.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            if (!int.TryParse(OrnamentPrefixTextBox.Text, out int ornamentPrefix) || ornamentPrefix < 0)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Ornament prefix length must be a non-negative integer.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            int approachDirection = 0;
            if (ApproachDirectionComboBox.SelectedItem is ComboBoxItem item && item.Tag is string tag)
                approachDirection = int.Parse(tag);

            _degreeSequence = ParseDegreeSequence(DegreeSequenceTextBox.Text);

            if (_degreeSequence.Count < 2)
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Degree sequence must contain at least 2 degrees.\nEnter comma-separated integers (e.g., 2, 1, 0)", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            var updated = new CadencePattern
            {
                Id = id,
                Name = name,
                DegreeSequence = _degreeSequence.ToArray(),
                AllowedOrnamentPrefixLength = ornamentPrefix,
                PreferredApproachDirection = approachDirection,
                Weight = weight
            };

            if (!updated.Validate(out string error))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"Cadence validation failed:\n{error}", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            _cadence = updated;
            return true;
        }
    }
}
