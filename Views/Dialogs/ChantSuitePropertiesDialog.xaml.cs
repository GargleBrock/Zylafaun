using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// DialogLite for editing <see cref="ChantSuiteNode"/> properties.
/// Opened by double-clicking the suite node on the structural timeline.
/// The Arsis / Thesis, Rest Lengths, Dynamics, and Realization Vector surfaces each live in a
/// <see cref="Views.Controls.DropdownBar"/> drawer; all values apply to the node
/// together on OK. The Realization Vector is one Stochastic-to-Centonization slider
/// (<see cref="Views.Controls.RealizationMixSlider"/>, D375), no longer the three-point mixer.
/// </summary>
public partial class ChantSuitePropertiesDialog : DialogLiteWindow
{
    private readonly ChantSuiteNode _suiteNode;

    // Guards re-entry while the OK-path velocity recompute is awaited.
    private bool _accepting;

    /// <summary>The chant suite being edited.</summary>
    public ChantSuiteNode Node => _suiteNode;

    /// <summary>
    /// True when the user ticked "Auto-complete structure on close". The caller
    /// (timeline control) completes the suite's subtree when the dialog closes
    /// (ISS-020). Distinct from the creation-time "Autocomplete structure on
    /// creation" checkbox.
    /// </summary>
    public bool AutoCompleteOnClose => AutoCompleteOnCloseCheckBox.IsChecked == true;

    public ChantSuitePropertiesDialog(ChantSuiteNode suiteNode, string? resourceTitle = null)
    {
        _suiteNode = suiteNode;
        InitializeComponent();

        // Move the drawer surfaces into their DropdownBars. They are declared as
        // SIBLINGS in XAML because WPF forbids x:Name on elements nested inside a
        // UserControl instance (MC3093 — each bar owns its own namescope). Pinning
        // this window's name scope on the moved elements keeps name lookups
        // resolving after the reparent.
        var scope = NameScope.GetNameScope(this);
        NameScope.SetNameScope(ArsisThesisContent, scope);
        NameScope.SetNameScope(ArsisShapeContent, scope);
        NameScope.SetNameScope(RestLengthEditor, scope);
        NameScope.SetNameScope(DynamicsContent, scope);
        NameScope.SetNameScope(RealizationSlider, scope);
        ((Panel)ArsisThesisContent.Parent).Children.Remove(ArsisThesisContent);
        ArsisThesisBar.DrawerContent = ArsisThesisContent;
        ((Panel)ArsisShapeContent.Parent).Children.Remove(ArsisShapeContent);
        ArsisShapeBar.DrawerContent = ArsisShapeContent;
        ((Panel)RestLengthEditor.Parent).Children.Remove(RestLengthEditor);
        RestLengthsBar.DrawerContent = RestLengthEditor;
        ((Panel)DynamicsContent.Parent).Children.Remove(DynamicsContent);
        DynamicsBar.DrawerContent = DynamicsContent;
        ((Panel)RealizationSlider.Parent).Children.Remove(RealizationSlider);
        RealizationBar.DrawerContent = RealizationSlider;

        // Display the asset title (from Configuration Name ID field) if available;
        // fall back to the suite node's own title.
        string displayTitle = !string.IsNullOrWhiteSpace(resourceTitle)
            ? resourceTitle
            : suiteNode.Title == "New Chant Suite" ? string.Empty : suiteNode.Title;

        NameIdTextBlock.Text = displayTitle;

        // Lock against parental reprogramming (ISS-033)
        LockCheckBox.IsChecked = suiteNode.IsLocked;

        // Assemblage selection now lives in the timeline palette (ISS-005), not
        // in this dialog. The "Autocomplete structure on creation" toggle was
        // removed (ISS-020) — structure is built via the palette and filled in
        // via the per-node "Auto-complete structure on close" checkbox.

        // Arsis / Thesis (D443): the suite's breath in pitch and in tempo.
        var breath = suiteNode.ArsisThesisDials;
        RegistralBiasSlider.Value = breath.Registral.Bias;
        RegistralWeightSlider.Value = breath.Registral.Weight;
        ThesisRitardandoSlider.Value = breath.ThesisRitardandoLean;
        RitardandoDepthSlider.Value = breath.RitardandoDepthValue;   // D443 seventh amendment
        ArsisUrgencySlider.Value = breath.ArsisUrgencyLean;
        ArsisMelodicOpeningSlider.Value = breath.MelodicOpeningStrength;
        ArsisMelismaSlider.Value = breath.MelismaStrength;
        // Arsis Shape (D443 sixth amendment): shares shown as percentages, notes as counts.
        var shape = breath.Shape;
        TopSpeedSlider.Value = shape.TopSpeed;
        OpeningHoldSlider.Value = Math.Round(shape.OpeningHold * 100.0);
        RecitationOnsetSlider.Value = shape.RecitationOnset;
        NeighbourSlowingSlider.Value = Math.Round(shape.NeighbourSlowing * 100.0);
        NeighbourRecoverySlider.Value = shape.NeighbourRecovery;
        RecitationEaseOutSlider.Value = Math.Round(shape.RecitationEaseOut * 100.0);
        RiseOnsetSlider.Value = shape.RiseOnset;
        TopEaseSlider.Value = Math.Round(shape.TopEase * 100.0);
        DescentReachSlider.Value = shape.DescentReach;
        DescentSlowingSlider.Value = Math.Round(shape.DescentSlowing * 100.0);
        RhythmicWeightSlider.Value = breath.Rhythmic.Weight;
        UpdateArsisThesisValueTexts();

        // Rest lengths (ISS-073): graded breathing hierarchy, suite mode.
        RestLengthEditor.InitializeForSuite(suiteNode);

        // Dynamics: suite mode; the status line tracks the editor's live values.
        DynamicsEditor.InitializeForSuite(suiteNode);
        DynamicsEditor.ValuesChanged += (_, __) => UpdateDynamicsStatusLabel();
        UpdateDynamicsStatusLabel();

        // Realization (D375): one slider, Stochastic to Centonization. A zero vector
        // ("not yet configured") shows the middle (D375 first amendment).
        RealizationSlider.LoadFrom(suiteNode);

        // Suite-default stochastic-walk dials (units may override per-unit).
        ConjunctDominanceSlider.Value = suiteNode.ConjunctDominanceDial;
        RepercussionSlider.Value = suiteNode.RepercussionDial;
        ConjunctDominanceValueText.Text = suiteNode.ConjunctDominanceDial.ToString("F2", CultureInfo.InvariantCulture);
        RepercussionValueText.Text = suiteNode.RepercussionDial.ToString("F2", CultureInfo.InvariantCulture);

        // Cell-elaboration dials (suite-wide).
        CellElaborationSlider.Value = suiteNode.CellElaborationDial;
        CellElaborationExtentSlider.Value = suiteNode.CellElaborationExtent;
        CellElaborationDegreeSlider.Value = suiteNode.CellElaborationDegree;
        CellElaborationValueText.Text = suiteNode.CellElaborationDial.ToString("F2", CultureInfo.InvariantCulture);
        CellElaborationExtentValueText.Text = suiteNode.CellElaborationExtent.ToString(CultureInfo.InvariantCulture);
        CellElaborationDegreeValueText.Text = suiteNode.CellElaborationDegree.ToString(CultureInfo.InvariantCulture);
        CellElaborationLowerBiasSlider.Value = suiteNode.CellElaborationLowerPreference;
        CellElaborationLowerBiasValueText.Text = suiteNode.CellElaborationLowerPreference.ToString("F2", CultureInfo.InvariantCulture);
        CellElaborationQuickShareSlider.Value = suiteNode.CellElaborationQuickDeliveryShare;
        CellElaborationQuickShareValueText.Text = suiteNode.CellElaborationQuickDeliveryShare.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void ArsisThesisSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => UpdateArsisThesisValueTexts();

    private void UpdateArsisThesisValueTexts()
    {
        if (RegistralBiasValueText != null && RegistralBiasSlider != null)
            RegistralBiasValueText.Text = RegistralBiasSlider.Value.ToString("+0.00;-0.00; 0.00", CultureInfo.InvariantCulture);
        if (RegistralWeightValueText != null && RegistralWeightSlider != null)
            RegistralWeightValueText.Text = RegistralWeightSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        if (ThesisRitardandoValueText != null && ThesisRitardandoSlider != null)
            ThesisRitardandoValueText.Text = ThesisRitardandoSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        if (RitardandoDepthValueText != null && RitardandoDepthSlider != null)
            RitardandoDepthValueText.Text = "×" + RitardandoDepthSlider.Value.ToString("0.0", CultureInfo.InvariantCulture);
        if (ArsisUrgencyValueText != null && ArsisUrgencySlider != null)
            ArsisUrgencyValueText.Text = ArsisUrgencySlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        if (ArsisMelodicOpeningValueText != null && ArsisMelodicOpeningSlider != null)
            ArsisMelodicOpeningValueText.Text = ArsisMelodicOpeningSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        if (ArsisMelismaValueText != null && ArsisMelismaSlider != null)
            ArsisMelismaValueText.Text = ArsisMelismaSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
        static string Percent(Slider s) => s.Value.ToString("0", CultureInfo.InvariantCulture) + "%";
        static string Notes(Slider s, string zero) => s.Value < 0.5 ? zero
            : s.Value.ToString("0", CultureInfo.InvariantCulture) + (s.Value < 1.5 ? " note" : " notes");
        if (TopSpeedValueText != null && TopSpeedSlider != null)
            TopSpeedValueText.Text = "×" + TopSpeedSlider.Value.ToString("0.0", CultureInfo.InvariantCulture);
        if (OpeningHoldValueText != null && OpeningHoldSlider != null)
            OpeningHoldValueText.Text = Percent(OpeningHoldSlider);
        if (RecitationOnsetValueText != null && RecitationOnsetSlider != null)
            RecitationOnsetValueText.Text = Notes(RecitationOnsetSlider, "");
        if (NeighbourSlowingValueText != null && NeighbourSlowingSlider != null)
            NeighbourSlowingValueText.Text = Percent(NeighbourSlowingSlider);
        if (NeighbourRecoveryValueText != null && NeighbourRecoverySlider != null)
            NeighbourRecoveryValueText.Text = Notes(NeighbourRecoverySlider, "");
        if (RecitationEaseOutValueText != null && RecitationEaseOutSlider != null)
            RecitationEaseOutValueText.Text = Percent(RecitationEaseOutSlider);
        if (RiseOnsetValueText != null && RiseOnsetSlider != null)
            RiseOnsetValueText.Text = Notes(RiseOnsetSlider, "entire");
        if (TopEaseValueText != null && TopEaseSlider != null)
            TopEaseValueText.Text = Percent(TopEaseSlider);
        if (DescentReachValueText != null && DescentReachSlider != null)
            DescentReachValueText.Text = Notes(DescentReachSlider, "entire");
        if (DescentSlowingValueText != null && DescentSlowingSlider != null)
            DescentSlowingValueText.Text = Percent(DescentSlowingSlider);
        if (RhythmicWeightValueText != null && RhythmicWeightSlider != null)
            RhythmicWeightValueText.Text = RhythmicWeightSlider.Value.ToString("0.00", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Writes the Arsis / Thesis drawer to the suite (D443): the Registral dial's bias and
    /// weight, the Rhythmic dial's weight, the Thesis Ritardando, the Arsis Urgency (D443 second
    /// amendment), and the Melodic Opening and Melisma strengths (fifth amendment). The
    /// Rhythmic dial's bias, which the sliders replaced, is set to 0 so no value the drawer
    /// does not show is kept. Each dial's phase, the apex and the other five
    /// dimensions are kept.
    /// </summary>
    private void ApplyArsisThesis()
    {
        var dials = _suiteNode.ArsisThesisDials;
        _suiteNode.ArsisThesisDials = dials
            .With(ObligationDimension.Registral,
                new Dial(Weight: RegistralWeightSlider.Value, Bias: RegistralBiasSlider.Value, Phase: dials.Registral.Phase))
            .With(ObligationDimension.Rhythmic,
                new Dial(Weight: RhythmicWeightSlider.Value, Bias: 0.0, Phase: dials.Rhythmic.Phase))
            with
            {
                ThesisRitardando = ThesisRitardandoSlider.Value,
                RitardandoDepth = RitardandoDepthSlider.Value,
                ArsisUrgency = ArsisUrgencySlider.Value,
                ArsisMelodicOpening = ArsisMelodicOpeningSlider.Value,
                ArsisMelisma = ArsisMelismaSlider.Value,
                ArsisShape = new ArsisShapeSettings(
                    TopSpeed: TopSpeedSlider.Value,
                    OpeningHold: OpeningHoldSlider.Value / 100.0,
                    RecitationOnset: (int)Math.Round(RecitationOnsetSlider.Value),
                    NeighbourSlowing: NeighbourSlowingSlider.Value / 100.0,
                    NeighbourRecovery: (int)Math.Round(NeighbourRecoverySlider.Value),
                    RecitationEaseOut: RecitationEaseOutSlider.Value / 100.0,
                    RiseOnset: (int)Math.Round(RiseOnsetSlider.Value),
                    TopEase: TopEaseSlider.Value / 100.0,
                    DescentReach: (int)Math.Round(DescentReachSlider.Value),
                    DescentSlowing: DescentSlowingSlider.Value / 100.0).Clamped(),
            };
    }

    private void ConjunctDominanceSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ConjunctDominanceValueText != null)
            ConjunctDominanceValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void RepercussionSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RepercussionValueText != null)
            RepercussionValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void CellElaborationSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (CellElaborationValueText != null)
            CellElaborationValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void CellElaborationExtentSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (CellElaborationExtentValueText != null)
            CellElaborationExtentValueText.Text = ((int)Math.Round(e.NewValue)).ToString(CultureInfo.InvariantCulture);
    }

    private void CellElaborationDegreeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (CellElaborationDegreeValueText != null)
            CellElaborationDegreeValueText.Text = ((int)Math.Round(e.NewValue)).ToString(CultureInfo.InvariantCulture);
    }

    private void CellElaborationLowerBiasSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (CellElaborationLowerBiasValueText != null)
            CellElaborationLowerBiasValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void CellElaborationQuickShareSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (CellElaborationQuickShareValueText != null)
            CellElaborationQuickShareValueText.Text = e.NewValue.ToString("F2", CultureInfo.InvariantCulture);
    }

    private void UpdateDynamicsStatusLabel()
    {
        // "Off" mirrors the @100 preset: a flat (or near-flat) velocity envelope
        // with no arsis/thesis, no pitch-contour blend, and no inter-note delta.
        DynamicsStatusLabel.Text = DynamicsEditor.CurrentValuesAreFlat() ? "Off" : "Engaged";
    }

    /// <summary>
    /// Writes every edited value to the suite node. Returns true when the dynamics
    /// values changed, so the caller can run the velocity recompute.
    /// </summary>
    private bool ApplyToNode()
    {
        // "Autocomplete structure on creation" was removed (ISS-020); assemblage
        // selection moved to the timeline palette (ISS-005). Neither is set here.

        RealizationSlider.WriteTo(_suiteNode);
        ApplyArsisThesis();
        RestLengthEditor.ApplyToNode();
        bool dynamicsChanged = DynamicsEditor.ApplyToNode();
        _suiteNode.ConjunctDominanceDial = ConjunctDominanceSlider.Value;
        _suiteNode.RepercussionDial = RepercussionSlider.Value;
        _suiteNode.CellElaborationDial = CellElaborationSlider.Value;
        _suiteNode.CellElaborationExtent = (int)Math.Round(CellElaborationExtentSlider.Value);
        _suiteNode.CellElaborationDegree = (int)Math.Round(CellElaborationDegreeSlider.Value);
        _suiteNode.CellElaborationLowerPreference = CellElaborationLowerBiasSlider.Value;
        _suiteNode.CellElaborationQuickDeliveryShare = CellElaborationQuickShareSlider.Value;
        _suiteNode.IsLocked = LockCheckBox.IsChecked == true;
        return dynamicsChanged;
    }

    // OK / Cancel work whether the dialog is shown modally (the chant-creation
    // gate uses ShowDialog) or modeless (the properties editor uses Show). Setting
    // DialogResult throws on a modeless window, so it is guarded; modeless callers
    // react via the Closed event instead of a DialogResult.
    //
    // When the dynamics values changed, the heavy velocity recompute (PianoRollView
    // subscribes to DynamicsDialog.IntensityApplyRequested) runs before the close,
    // with the gear spinner beside OK showing progress; unchanged dynamics close
    // instantly as before.
    protected override async void Accept()
    {
        if (!IsVisible || _accepting) return;
        bool dynamicsChanged = ApplyToNode();

        if (dynamicsChanged)
        {
            _accepting = true;
            DynamicsSpinner.Visibility = Visibility.Visible;
            try
            {
                await DynamicsDialog.RaiseIntensityApplyRequestedAsync(_suiteNode);
            }
            finally
            {
                DynamicsSpinner.Visibility = Visibility.Collapsed;
                _accepting = false;
            }
        }

        TrySetDialogResult(true);
        Close();
    }

    protected override void Cancel()
    {
        if (!IsVisible || _accepting) return;
        TrySetDialogResult(false);
        Close();
    }

    private void OK_Click(object sender, RoutedEventArgs e) => Accept();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Cancel();
}
