using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Unified properties dialog for <see cref="ChantUnitNode"/> nodes.
/// Used by both the structural timeline and the 3D navigator.
/// </summary>
public partial class ChantUnitPropertiesDialog : DialogLiteWindow
{
    private readonly ChantUnitNode _node;
    private readonly ChantSuiteNode? _suite;
    private readonly DeepStructureNode? _deepNode;

    // Accent (customized) vs dim (default) brushes for the Dimensions button highlight.
    private static readonly Brush DimensionAccentBrush = new SolidColorBrush(Color.FromRgb(0x02, 0xD1, 0xD4));
    private static readonly Brush DimensionDimmedBrush = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0));

    /// <summary>
    /// The unit's profile as currently edited in this dialog (preset selection +
    /// dimension-editor results). Committed to the node on OK. The Dimensions button highlights
    /// while this diverges from the selected preset's dimensions.
    /// </summary>
    private MelodicMorphologyProfile _pendingProfile = null!;

    /// <summary>The chant unit being edited.</summary>
    public ChantUnitNode Node => _node;

    /// <summary>
    /// True when the user ticked "Auto-complete structure on close". The caller
    /// (timeline control) completes this unit's subtree on OK (ISS-005).
    /// </summary>
    public bool AutoCompleteOnClose => AutoCompleteCheckBox.IsChecked == true;

    /// <summary>
    /// Creates the dialog for a <see cref="ChantUnitNode"/>.
    /// </summary>
    /// <param name="node">The chant unit node to edit.</param>
    /// <param name="suite">
    /// Owning suite, used as the inheritance source for the Dynamics dialog.
    /// When null, the Dynamics row hides itself.
    /// </param>
    /// <param name="deepNode">
    /// Optional deep-structure node for sheaf info display.
    /// Pass non-null when opened from the 3D navigator.
    /// </param>
    public ChantUnitPropertiesDialog(ChantUnitNode node, ChantSuiteNode? suite = null, DeepStructureNode? deepNode = null)
    {
        _node = node;
        _suite = suite;
        _deepNode = deepNode;
        InitializeComponent();

        if (suite == null)
        {
            // No inheritance source → hide the whole Dynamics row (label, button,
            // status) so we never show an orphaned "Dynamics" entry with no button.
            DynamicsRow.Visibility = Visibility.Collapsed;
            // Rest-length override needs the suite for inherited values — hide it too.
            RestLengthsRow.Visibility = Visibility.Collapsed;
        }
        else
        {
            UpdateDynamicsStatusLabel();
            UpdateRestLengthsStatusLabel();
        }

        HeaderLabel.Text = $"Chant Unit: {node.Label}";

        // Show sheaf info when opened from navigator
        if (deepNode != null)
        {
            SheafInfoLabel.Text = $"Role: {deepNode.Role ?? "(none)"}  |  Offset: {deepNode.Offset}  |  Length: {deepNode.Length}";
            SheafInfoLabel.Visibility = Visibility.Visible;
        }

        // Morphology Preset (descriptive names only; corpus tag stays internal)
        var presets = MorphologyPresetRegistry.All.ToList();
        MorphologyPresetCombo.ItemsSource = presets;
        MorphologyPresetCombo.SelectedItem =
            presets.FirstOrDefault(p => p.Preset == node.MorphologyProfile.Preset)
            ?? presets.FirstOrDefault();

        // Duration
        DurationTextBox.Text = node.Duration.ToString("F3", CultureInfo.InvariantCulture);

        // Mode: "(inherit)" + "Mode 1" through "Mode 9" (9 = Aeolian)
        ModeCombo.Items.Add("(inherit)");
        for (int m = 1; m <= 9; m++)
            ModeCombo.Items.Add(m == 9 ? "Mode 9 (Aeolian)" : $"Mode {m}");
        ModeCombo.SelectedIndex = node.Mode is int md && md >= 1 && md <= 9 ? md : 0;

        // Ornamentation sliders (pure per-unit). The two tenor axes load from the
        // unit's own values; the General/Density slider is the front-end for the
        // unit's TextureState (loaded from the band centre so it reflects the stored
        // texture even for older recipes).
        TenorPitchSlider.Value = node.TenorPitchOrnament;
        TenorRhythmSlider.Value = node.TenorRhythmOrnament;
        GeneralOrnamentSlider.Value = TextureDensity.ToValue(node.TextureState ?? TextureState.SemiOrnate);
        UpdateOrnamentValueTexts();

        // Cento Reference
        CentoReferenceTextBox.Text = node.CentoReference ?? string.Empty;

        // Mora Voci
        MoraVociCheckBox.IsChecked = node.HasMoraVoci;

        // Lock against parental reprogramming (ISS-033)
        LockCheckBox.IsChecked = node.IsLocked;

        // Per-unit stochastic-walk dial overrides (inherit suite default when off)
        InitializeWalkDialOverrides();

        // Realization (D375): one slider, Stochastic to Centonization; an unset unit
        // shows the middle (D375 first amendment).
        RealizationSlider.LoadFrom(node);

        // Dimension editing lives in its own dialog (DimensionEditorButton). Track the unit's
        // current profile; the button highlights while it diverges from the selected
        // preset's dimensions. Attach the preset handler AFTER the initial SelectedItem set
        // above so a Custom node's profile isn't reset to a preset on open.
        _pendingProfile = node.MorphologyProfile;
        MorphologyPresetCombo.SelectionChanged += MorphologyPresetCombo_SelectionChanged;
        UpdateDimensionButtonHighlight();
    }

    // Opens the standalone dimension editor seeded from the unit's current profile, with
    // the selected preset as the baseline for "Defaults" and the customized check.
    private void DimensionEditorButton_Click(object sender, RoutedEventArgs e)
    {
        var baseline = MorphologyPresetCombo.SelectedItem as MelodicMorphologyProfile
                       ?? MorphologyPresetRegistry.Default;

        var dialog = new DimensionEditorDialog(_pendingProfile, baseline)
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        if (dialog.ShowDialog() == true)
        {
            _pendingProfile = dialog.Result;
            UpdateDimensionButtonHighlight();
        }
    }

    // Picking a preset is a deliberate template switch: it discards any prior dimension
    // tuning and clears the customized highlight.
    private void MorphologyPresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (MorphologyPresetCombo.SelectedItem is MelodicMorphologyProfile preset)
        {
            _pendingProfile = preset;
            UpdateDimensionButtonHighlight();
        }
    }

    // Highlights the Dimensions button (teal) and labels it "Custom" while the pending
    // profile's dimensions differ from the selected preset; otherwise dim + "Default".
    private void UpdateDimensionButtonHighlight()
    {
        var baseline = MorphologyPresetCombo.SelectedItem as MelodicMorphologyProfile;
        bool customized = baseline != null && !_pendingProfile.HasSameDimensions(baseline);

        DimensionEditorButton.Foreground = customized ? DimensionAccentBrush : Brushes.White;
        DimensionStatusLabel.Text = customized ? "Custom" : "Default";
        DimensionStatusLabel.Foreground = customized ? DimensionAccentBrush : DimensionDimmedBrush;
    }

    // Seeds the override sliders from the unit's override (when set) or the suite
    // default (so enabling the override starts from the inherited value), and shows
    // the panel enabled only when an override already exists.
    private void InitializeWalkDialOverrides()
    {
        double suiteConjunct = _suite?.ConjunctDominanceDial ?? 1.0;
        double suiteRepercussion = _suite?.RepercussionDial ?? RepercussionParameters.Default;

        bool hasOverride = _node.ConjunctDominanceDialOverride is not null
                        || _node.RepercussionDialOverride is not null;

        UnitConjunctSlider.Value = _node.ConjunctDominanceDialOverride ?? suiteConjunct;
        UnitRepercussionSlider.Value = _node.RepercussionDialOverride ?? suiteRepercussion;
        UnitConjunctValueText.Text = UnitConjunctSlider.Value.ToString("F2", CultureInfo.InvariantCulture);
        UnitRepercussionValueText.Text = UnitRepercussionSlider.Value.ToString("F2", CultureInfo.InvariantCulture);

        OverrideWalkDialsCheckBox.IsChecked = hasOverride;
        WalkDialOverridePanel.IsEnabled = hasOverride;
    }

    private void OverrideWalkDialsCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (WalkDialOverridePanel != null)
            WalkDialOverridePanel.IsEnabled = OverrideWalkDialsCheckBox.IsChecked == true;
    }

    private void UnitConjunctSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (UnitConjunctValueText != null)
            UnitConjunctValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void UnitRepercussionSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (UnitRepercussionValueText != null)
            UnitRepercussionValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void TenorPitchSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TenorPitchValueText != null)
            TenorPitchValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void TenorRhythmSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TenorRhythmValueText != null)
            TenorRhythmValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void GeneralOrnamentSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (GeneralOrnamentValueText != null)
            GeneralOrnamentValueText.Text = DensityBandName(e.NewValue);
    }

    // The General/Density slider reads out the texture BAND it falls in (it is the
    // continuous front-end for the discrete TextureState), not a bare number.
    private static string DensityBandName(double value) => TextureDensity.ToTexture(value) switch
    {
        TextureState.Recitative => "Syllabic",
        TextureState.Ornate => "Melismatic",
        _ => "Neumatic"
    };

    private void UpdateOrnamentValueTexts()
    {
        TenorPitchValueText.Text = TenorPitchSlider.Value.ToString("F2", CultureInfo.InvariantCulture);
        TenorRhythmValueText.Text = TenorRhythmSlider.Value.ToString("F2", CultureInfo.InvariantCulture);
        GeneralOrnamentValueText.Text = DensityBandName(GeneralOrnamentSlider.Value);
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (!double.TryParse(DurationTextBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out var duration) || duration <= 0)
        {
            Zylafaun.Views.Dialogs.HouseMessageBox.Show("Duration must be a positive number.", "Chant Unit Properties", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _node.Duration = duration;

        _node.MorphologyProfile = _pendingProfile;

        // Index 0 = "(inherit)" → null; 1–9 = Mode 1–9
        _node.Mode = ModeCombo.SelectedIndex >= 1 ? ModeCombo.SelectedIndex : null;

        // Ornamentation sliders: the two tenor axes store directly; the General
        // slider stores its raw position AND derives the unit's TextureState (the
        // discrete value the generation pipeline consumes) from its band.
        _node.TenorPitchOrnament = TenorPitchSlider.Value;
        _node.TenorRhythmOrnament = TenorRhythmSlider.Value;
        _node.GeneralOrnament = GeneralOrnamentSlider.Value;
        _node.TextureState = TextureDensity.ToTexture(GeneralOrnamentSlider.Value);

        RealizationSlider.WriteTo(_node);

        _node.CentoReference = string.IsNullOrWhiteSpace(CentoReferenceTextBox.Text)
            ? null
            : CentoReferenceTextBox.Text.Trim();

        _node.HasMoraVoci = MoraVociCheckBox.IsChecked == true;
        _node.IsLocked = LockCheckBox.IsChecked == true;

        // Walk-dial overrides: checked → unit-specific values; unchecked → inherit suite.
        if (OverrideWalkDialsCheckBox.IsChecked == true)
        {
            _node.ConjunctDominanceDialOverride = UnitConjunctSlider.Value;
            _node.RepercussionDialOverride = UnitRepercussionSlider.Value;
        }
        else
        {
            _node.ConjunctDominanceDialOverride = null;
            _node.RepercussionDialOverride = null;
        }

        // Sync deep-structure display name if present
        if (_deepNode != null)
            _deepNode.Name = _node.Label;

        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private async void DynamicsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_suite == null) return;

        var dialog = new DynamicsDialog(_node, _suite)
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        bool? result = dialog.ShowDialog();
        UpdateDynamicsStatusLabel();

        if (result == true && dialog.HasChanges)
        {
            DynamicsSpinner.Visibility = Visibility.Visible;
            try
            {
                await DynamicsDialog.RaiseIntensityApplyRequestedAsync(_suite);
            }
            finally
            {
                DynamicsSpinner.Visibility = Visibility.Collapsed;
            }
        }
    }

    private void RestLengthsButton_Click(object sender, RoutedEventArgs e)
    {
        if (_suite == null) return;

        var dialog = new RestLengthDialog(_node, _suite)
        {
            Owner = this,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        dialog.ShowDialog();
        UpdateRestLengthsStatusLabel();
    }

    private void UpdateRestLengthsStatusLabel()
    {
        bool overridden = _node.RestLengthOverrides is { IsEmpty: false };
        RestLengthsStatusLabel.Text = overridden ? "Override" : "Inherit";
    }

    private void UpdateDynamicsStatusLabel()
    {
        if (_suite == null) return;

        // Effective values: per-unit override falls back to the suite's value.
        int effMin = _node.IntensityMinOverride ?? _suite.IntensityMin;
        int effMax = _node.IntensityMaxOverride ?? _suite.IntensityMax;
        int effMaxDelta = _node.MaxDeltaBetweenNotesOverride ?? _suite.MaxDeltaBetweenNotes;
        double effArsis = _node.ArsisThesisStrengthOverride ?? _suite.ArsisThesisStrength;
        double effPitch = _node.PitchContourPercentOverride ?? _suite.PitchContourPercent;

        bool isOff = (effMax - effMin) <= 2
                  && effArsis == 0
                  && effPitch == 0
                  && effMaxDelta == 0;
        DynamicsStatusLabel.Text = isOff ? "Off" : "Engaged";
    }
}
