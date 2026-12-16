using System.Windows;
using System.Windows.Input;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Per-phrase tuning dialog for the pitch-contour/shape knobs (stepwise dominance,
/// recitation, obligation continuity bias). Unlike the global rhythm tuning dialogs,
/// this edits a per-node <see cref="PhraseContourOverrides"/> value: each knob has an
/// "Override" checkbox, and an unchecked knob INHERITS the global default (shown for
/// reference) rather than pinning a value. The dialog touches no global statics, so
/// there is no SharedSettings persistence and no session-restore guard.
///
/// <para>On OK, <see cref="Result"/> holds the assembled overrides, or <c>null</c>
/// when nothing is overridden (fully inherited). On Cancel, <see cref="Result"/> is
/// left untouched and <see cref="Window.DialogResult"/> is false.</para>
/// </summary>
public partial class ContourShapeTuningDialog : DialogLiteWindow
{
    /// <summary>The assembled overrides on OK (null = inherit everything). Untouched on cancel.</summary>
    public PhraseContourOverrides? Result { get; private set; }

    // True once the constructor has finished wiring, so programmatic initial slider sets
    // don't trip the "dragging a slider auto-enables its override" behavior.
    private bool _loaded;

    public ContourShapeTuningDialog(
        PhraseContourOverrides? current,
        double globalConjunctDominance,
        double globalRepercussion,
        ObligationBiasParameters globalObligationBias)
    {
        InitializeComponent();

        DialogTitle = "Contour & Shape";
        TitleLabel.Text = DialogTitle;

        // ── Stepwise dominance ──
        bool hasConjunct = current?.ConjunctDominanceDial is double;
        OverrideConjunctCheck.IsChecked = hasConjunct;
        ConjunctSlider.Value = current?.ConjunctDominanceDial ?? globalConjunctDominance;
        ConjunctInherit.Text = $"inherits global: {globalConjunctDominance:F2}";

        // ── Recitation (repercussion) ──
        bool hasRepercussion = current?.RepercussionDial is double;
        OverrideRepercussionCheck.IsChecked = hasRepercussion;
        RepercussionSlider.Value = current?.RepercussionDial ?? globalRepercussion;
        RepercussionInherit.Text = $"inherits global: {globalRepercussion:F2}";

        // ── Obligation continuity bias ──
        var ob = current?.ObligationBias;
        OverrideObligationCheck.IsChecked = ob is not null;
        var seed = ob ?? globalObligationBias;
        ObligationEnabledCheck.IsChecked = seed.Enabled;
        FinalCapSlider.Value = seed.FinalAccentNudgeCap;
        FinalScaleSlider.Value = seed.FinalAccentNudgeScale;
        OpeningCapSlider.Value = seed.OpeningAccentNudgeCap;
        OpeningScaleSlider.Value = seed.OpeningAccentNudgeScale;

        // ── Triad-outline suppression ──
        var triad = current?.TriadSuppression;
        OverrideTriadCheck.IsChecked = triad is { IsEmpty: false };
        TriadBeginningSlider.Value = triad?.Beginning ?? TriadOutlineParameters.DefaultBeginning;
        TriadMediatioSlider.Value = triad?.Mediatio ?? TriadOutlineParameters.DefaultMediatio;
        TriadFinalSlider.Value = triad?.Final ?? TriadOutlineParameters.DefaultFinal;

        UpdateValueLabels();
        UpdateOverrideVisuals();

        // Wire AFTER initial values are set, to avoid coercion churn during load.
        OverrideConjunctCheck.Checked += OverrideChanged;
        OverrideConjunctCheck.Unchecked += OverrideChanged;
        OverrideRepercussionCheck.Checked += OverrideChanged;
        OverrideRepercussionCheck.Unchecked += OverrideChanged;
        OverrideObligationCheck.Checked += OverrideChanged;
        OverrideObligationCheck.Unchecked += OverrideChanged;
        ObligationEnabledCheck.Checked += OverrideChanged;
        ObligationEnabledCheck.Unchecked += OverrideChanged;
        OverrideTriadCheck.Checked += OverrideChanged;
        OverrideTriadCheck.Unchecked += OverrideChanged;

        ConjunctSlider.ValueChanged += Slider_ValueChanged;
        RepercussionSlider.ValueChanged += Slider_ValueChanged;
        FinalCapSlider.ValueChanged += Slider_ValueChanged;
        FinalScaleSlider.ValueChanged += Slider_ValueChanged;
        OpeningCapSlider.ValueChanged += Slider_ValueChanged;
        OpeningScaleSlider.ValueChanged += Slider_ValueChanged;
        TriadBeginningSlider.ValueChanged += Slider_ValueChanged;
        TriadMediatioSlider.ValueChanged += Slider_ValueChanged;
        TriadFinalSlider.ValueChanged += Slider_ValueChanged;

        _loaded = true;
    }

    private void UpdateValueLabels()
    {
        ConjunctValue.Text = ConjunctSlider.Value.ToString("F2");
        RepercussionValue.Text = RepercussionSlider.Value.ToString("F2");
        FinalCapValue.Text = FinalCapSlider.Value.ToString("F2");
        FinalScaleValue.Text = FinalScaleSlider.Value.ToString("F2");
        OpeningCapValue.Text = OpeningCapSlider.Value.ToString("F2");
        OpeningScaleValue.Text = OpeningScaleSlider.Value.ToString("F2");
        TriadBeginningValue.Text = TriadBeginningSlider.Value.ToString("F2");
        TriadMediatioValue.Text = TriadMediatioSlider.Value.ToString("F2");
        TriadFinalValue.Text = TriadFinalSlider.Value.ToString("F2");
    }

    /// <summary>
    /// Dims a knob's controls when its Override box is unchecked (inherited). We DIM rather
    /// than disable: a disabled WPF control is not hit-test-visible for input, so clicking it
    /// would fall through to the window background and start a window drag (the base
    /// DialogLiteWindow drags on any non-interactive press). Keeping every control enabled
    /// avoids that; the override checkbox still governs whether the value is applied.
    /// </summary>
    private void UpdateOverrideVisuals()
    {
        ConjunctSlider.Opacity = OverrideConjunctCheck.IsChecked == true ? 1.0 : 0.5;
        RepercussionSlider.Opacity = OverrideRepercussionCheck.IsChecked == true ? 1.0 : 0.5;

        double obOpacity = OverrideObligationCheck.IsChecked == true ? 1.0 : 0.5;
        ObligationEnabledCheck.Opacity = obOpacity;
        FinalCapSlider.Opacity = obOpacity;
        FinalScaleSlider.Opacity = obOpacity;
        OpeningCapSlider.Opacity = obOpacity;
        OpeningScaleSlider.Opacity = obOpacity;

        double triadOpacity = OverrideTriadCheck.IsChecked == true ? 1.0 : 0.5;
        TriadBeginningSlider.Opacity = triadOpacity;
        TriadMediatioSlider.Opacity = triadOpacity;
        TriadFinalSlider.Opacity = triadOpacity;
    }

    private void OverrideChanged(object sender, RoutedEventArgs e) => UpdateOverrideVisuals();

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateValueLabels();
        if (!_loaded) return;

        // Dragging a slider is an explicit intent to set that knob, so auto-enable its
        // Override. The user can still untick to revert to inherited.
        if (sender == ConjunctSlider)
            OverrideConjunctCheck.IsChecked = true;
        else if (sender == RepercussionSlider)
            OverrideRepercussionCheck.IsChecked = true;
        else if (sender == FinalCapSlider || sender == FinalScaleSlider
                 || sender == OpeningCapSlider || sender == OpeningScaleSlider)
        {
            OverrideObligationCheck.IsChecked = true;
            ObligationEnabledCheck.IsChecked = true;
        }
        else if (sender == TriadBeginningSlider || sender == TriadMediatioSlider
                 || sender == TriadFinalSlider)
            OverrideTriadCheck.IsChecked = true;
    }

    private PhraseContourOverrides? BuildResult()
    {
        double? conjunct = OverrideConjunctCheck.IsChecked == true ? ConjunctSlider.Value : null;
        double? repercussion = OverrideRepercussionCheck.IsChecked == true ? RepercussionSlider.Value : null;

        ObligationBiasParameters? obligation = OverrideObligationCheck.IsChecked == true
            ? new ObligationBiasParameters
            {
                Enabled = ObligationEnabledCheck.IsChecked == true,
                FinalAccentNudgeCap = FinalCapSlider.Value,
                FinalAccentNudgeScale = FinalScaleSlider.Value,
                OpeningAccentNudgeCap = OpeningCapSlider.Value,
                OpeningAccentNudgeScale = OpeningScaleSlider.Value
            }
            : null;

        TriadSuppressionOverride? triad = OverrideTriadCheck.IsChecked == true
            ? new TriadSuppressionOverride
            {
                Beginning = TriadBeginningSlider.Value,
                Mediatio = TriadMediatioSlider.Value,
                Final = TriadFinalSlider.Value
            }
            : null;

        var overrides = new PhraseContourOverrides
        {
            ConjunctDominanceDial = conjunct,
            RepercussionDial = repercussion,
            ObligationBias = obligation,
            TriadSuppression = triad
        };

        return overrides.IsEmpty ? null : overrides;
    }

    // Override the base virtual so the chrome accept button and the right-click
    // context-menu "OK" also assemble Result, not just the explicit OK button.
    protected override void Accept()
    {
        Result = BuildResult();
        base.Accept();
    }

    private void OkButton_Click(object sender, RoutedEventArgs e) => Accept();

    private void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        OverrideConjunctCheck.IsChecked = false;
        OverrideRepercussionCheck.IsChecked = false;
        OverrideObligationCheck.IsChecked = false;
        OverrideTriadCheck.IsChecked = false;
        UpdateOverrideVisuals();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            e.Handled = true;
            Accept();
        }
    }

    /// <summary>The chrome "?" opens this dialog's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("contour-shape-tuning", this);
}
