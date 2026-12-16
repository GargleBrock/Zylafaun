using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Dialogs
{
    public partial class ModeProfileEditorDialog : Window
    {
        private ModeProfile _modeProfile;
        private string _tonicName = "D"; // Default tonic for modes (can be configured)

        public ModeProfileEditorDialog(ModeProfile modeProfile, string tonicName = "D")
        {
            InitializeComponent();
            _modeProfile = modeProfile;
            _tonicName = tonicName;
            LoadData();
        }

        public ModeProfile ModeProfile => _modeProfile;

        private void LoadData()
        {
            ModeNameTextBox.Text = _modeProfile.ModeName;
            FinalTextBox.Text = _modeProfile.Final.ToString();
            DominantTextBox.Text = _modeProfile.Dominant.ToString();
            AmbitusLowTextBox.Text = _modeProfile.AmbitusLow.ToString();
            AmbitusHighTextBox.Text = _modeProfile.AmbitusHigh.ToString();

            // Load participating tones (comma-separated). Per spec, these are SECONDARY
            // modal degrees available for local generator emphasis; not a single override
            // and not an alternative reciting tone.
            ParticipatingTonesTextBox.Text = _modeProfile.ParticipatingTones != null && _modeProfile.ParticipatingTones.Count > 0
                ? string.Join(", ", _modeProfile.ParticipatingTones.OrderBy(d => d))
                : "";

            PreferredDegreesEditor.LoadData(_modeProfile.PreferredDegrees);
            AvoidedDegreesEditor.LoadData(_modeProfile.AvoidedDegrees);
            
            // Set mode context before loading data
            string finalNoteName = CalculateNoteName(_modeProfile.Final, _tonicName);
            FinalApproachSetEditor.SetModeContext(_modeProfile.ModeName, _tonicName, finalNoteName);
            FinalApproachSetEditor.LoadData(_modeProfile.FinalApproachPatterns);

            MediationCadenceSetEditor.SetModeContext(_modeProfile.ModeName, _tonicName, finalNoteName);
            MediationCadenceSetEditor.LoadData(_modeProfile.MediationCadencePatterns);
            
            RecitingTonePolicyEditor.LoadData(_modeProfile.RecitingTonePolicy);
        }

        /// <summary>
        /// Calculate note name from interval relative to tonic (matches ChantIntervalNotationControl logic).
        /// </summary>
        private static string CalculateNoteName(int interval, string tonicName)
        {
            string[] noteNames = { "C", "D", "E", "F", "G", "A", "B" };

            int tonicIndex = 0;
            for (int i = 0; i < noteNames.Length; i++)
            {
                if (noteNames[i].Equals(tonicName, System.StringComparison.OrdinalIgnoreCase))
                {
                    tonicIndex = i;
                    break;
                }
            }

            int targetIndex = (tonicIndex + interval) % noteNames.Length;
            if (targetIndex < 0)
                targetIndex += noteNames.Length;

            return noteNames[targetIndex];
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateAndSave())
                return;

            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private bool ValidateAndSave()
        {
            _modeProfile.ModeName = ModeNameTextBox.Text;

            if (!int.TryParse(FinalTextBox.Text, out int final))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Final must be a valid integer.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            _modeProfile.Final = final;

            if (!int.TryParse(DominantTextBox.Text, out int dominant))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Dominant must be a valid integer.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            _modeProfile.Dominant = dominant;

            if (!int.TryParse(AmbitusLowTextBox.Text, out int ambitusLow))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Ambitus Low must be a valid integer.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            _modeProfile.AmbitusLow = ambitusLow;

            if (!int.TryParse(AmbitusHighTextBox.Text, out int ambitusHigh))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show("Ambitus High must be a valid integer.", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
            _modeProfile.AmbitusHigh = ambitusHigh;

            // Parse Participating Tone (single integer; empty = none).
            // Data model is HashSet<int> for spec-fidelity, but the UI is
            // intentionally restricted to at most ONE specifier per user preference.
            string ptText = ParticipatingTonesTextBox.Text?.Trim() ?? "";
            var participatingTones = new HashSet<int>();
            if (ptText.Length > 0)
            {
                if (!int.TryParse(ptText, out int degree))
                {
                    Zylafaun.Views.Dialogs.HouseMessageBox.Show("Participating tone must be a single integer (or empty).", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }
                participatingTones.Add(degree);
            }
            _modeProfile.ParticipatingTones = participatingTones;

            _modeProfile.PreferredDegrees = PreferredDegreesEditor.GetData();
            _modeProfile.AvoidedDegrees = AvoidedDegreesEditor.GetData();
            _modeProfile.FinalApproachPatterns = FinalApproachSetEditor.GetData();
            _modeProfile.MediationCadencePatterns = MediationCadenceSetEditor.GetData();
            _modeProfile.RecitingTonePolicy = RecitingTonePolicyEditor.GetData();

            if (!_modeProfile.Validate(out string error))
            {
                Zylafaun.Views.Dialogs.HouseMessageBox.Show($"ModeProfile validation failed:\n{error}", "Validation Error", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }

            return true;
        }
    }
}
