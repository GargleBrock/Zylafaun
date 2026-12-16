using System.Windows;
using System.Windows.Controls;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    public partial class RecitingTonePolicyEditor : UserControl
    {
        private RecitingTonePolicy? _policy;

        public RecitingTonePolicyEditor()
        {
            InitializeComponent();
        }

        public void LoadData(RecitingTonePolicy policy)
        {
            _policy = policy;

            DominantAttractionSlider.Value = policy.DominantAttractionWeight;
            RecitationDeviationSlider.Value = policy.AllowedRecitationDeviation;
            RecitationStabilitySlider.Value = policy.RecitationStabilityBonus;
            RecitationDeviationPenaltySlider.Value = policy.RecitationDeviationPenalty;
        }

        public RecitingTonePolicy GetData()
        {
            if (_policy == null)
                _policy = new RecitingTonePolicy();

            _policy.DominantAttractionWeight = (float)DominantAttractionSlider.Value;
            _policy.AllowedRecitationDeviation = (int)RecitationDeviationSlider.Value;
            _policy.RecitationStabilityBonus = (float)RecitationStabilitySlider.Value;
            _policy.RecitationDeviationPenalty = (float)RecitationDeviationPenaltySlider.Value;

            return _policy;
        }

        private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            // Real-time update if needed
        }
    }
}
