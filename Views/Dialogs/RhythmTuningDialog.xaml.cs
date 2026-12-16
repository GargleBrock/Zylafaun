using System.Windows;
using System.Windows.Input;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The two pseudo-metric sub-modes the dropdown offers. Each opens this dialog in its
/// own flavour; the mode stands in for the former Intermixed↔Extended gradient
/// slider, pinning <see cref="RhythmRealizationParameters.GradientRealization"/> to
/// an extreme (Pseudo-metric = 0.0 Intermixed, Free Metric = 1.0 Extended/thirty-second
/// graduation). The first was named Strict Quasi-metric until 2026-11-10 (D485).
/// </summary>
public enum PseudoMetricMode
{
    /// <summary>Pseudo-metric: standard metric note lengths (Intermixed; gradient realization 0.0).</summary>
    PseudoMetric,

    /// <summary>Free Metric: graduated by added thirty-seconds (Extended; gradient realization 1.0).</summary>
    FreeMetric
}

/// <summary>
/// Popup dialog for tuning <b>PseudoMetric</b> rhythm parameters (Volpiano blend,
/// note-value ratios, and long-note clustering). Opens in one of two bespoke modes —
/// <see cref="PseudoMetricMode.PseudoMetric"/> or <see cref="PseudoMetricMode.FreeMetric"/> — which pins
/// the metered-gradient realization to its extreme (so the Intermixed↔Extended slider
/// and the enable checkbox are hidden; the mode is the choice). Solesmes has its own
/// bespoke dialog (<see cref="SolesmesRhythmTuningDialog"/>) and shares no sliders.
///
/// The dialog is designed for quick interaction:
/// - Press <b>Space</b> to accept and close (keyboard shortcut for fast
///   acceptance of defaults or last-used values).
/// - Press <b>Escape</b> to cancel.
/// - Slider changes take effect on OK/Space; Cancel reverts to prior state.
/// </summary>
public partial class RhythmTuningDialog : DialogLiteWindow
{
    private readonly PseudoMetricMode _mode;

    // Snapshot of parameters at dialog open (for cancel/revert).
    private readonly RhythmRealizationParameters _originalPseudoMetric;

    // One-time restore from SharedSettings on first dialog open per session.
    private static bool s_pseudoMetricRestoredFromSettings;

    /// <summary>
    /// Marks the one-time per-session SharedSettings restore as already performed,
    /// so a later-opened dialog won't overwrite allocator parameters that another
    /// source deliberately installed — e.g. a rehydrated asset recipe restoring the
    /// tuning active when the asset was generated (the seed-reproducibility path).
    /// </summary>
    public static void SuppressSessionRestore() => s_pseudoMetricRestoredFromSettings = true;

    public RhythmTuningDialog(PseudoMetricMode mode = PseudoMetricMode.PseudoMetric)
    {
        _mode = mode;

        // On first dialog open this session, seed the allocator from persisted
        // SharedSettings so previous tuning is restored.
        if (!s_pseudoMetricRestoredFromSettings)
        {
            s_pseudoMetricRestoredFromSettings = true;
            RestorePseudoMetricFromSettings();
        }

        // The mode IS the gradient choice: pin the metered gradient on and its
        // realization to this mode's extreme before snapshotting, so Cancel reverts
        // to a mode-consistent state and the dropdown's strict/free reading is stable.
        PseudoMetricRhythmAllocator.Parameters = PseudoMetricRhythmAllocator.Parameters with
        {
            EnableMeteredGradient = true,
            GradientRealization = ModeGradientRealization(_mode)
        };

        _originalPseudoMetric = PseudoMetricRhythmAllocator.Parameters;

        InitializeComponent();

        DialogTitle = _mode == PseudoMetricMode.FreeMetric
            ? "Free Metric Rhythm Tuning"
            : "Pseudo-metric Rhythm Tuning";
        TitleLabel.Text = DialogTitle;

        ConfigureModeUi();
        LoadParametersToUi();

        // Attach ValueChanged AFTER initialization to avoid crashes from
        // slider coercion during XAML parsing (default Value=0 < Minimum).
        CrotchetSlider.ValueChanged += Slider_ValueChanged;
        BlendSlider.ValueChanged += Slider_ValueChanged;
        WeightPrimumSlider.ValueChanged += Slider_ValueChanged;
        WeightDuplexSlider.ValueChanged += Slider_ValueChanged;
        WeightQuadruplexSlider.ValueChanged += Slider_ValueChanged;
        WeightOctuplumSlider.ValueChanged += Slider_ValueChanged;
        WeightSedecuplumSlider.ValueChanged += Slider_ValueChanged;
        MinSpacingSlider.ValueChanged += Slider_ValueChanged;
        ClusterWindowSlider.ValueChanged += Slider_ValueChanged;
        DensityThresholdSlider.ValueChanged += Slider_ValueChanged;
        ThinningSlider.ValueChanged += Slider_ValueChanged;
        RedistributionSlider.ValueChanged += Slider_ValueChanged;
        GradientRealizationSlider.ValueChanged += Slider_ValueChanged;
        CadenceFinalMedialSlider.ValueChanged += Slider_ValueChanged;
        CadenceFinalClosingSlider.ValueChanged += Slider_ValueChanged;
        CadenceFinalChantEndSlider.ValueChanged += Slider_ValueChanged;
        CadenceFinalSpreadSlider.ValueChanged += Slider_ValueChanged;
        CadenceFinalSlopeSlider.ValueChanged += Slider_ValueChanged;
        CadenceFinalLookBackSlider.ValueChanged += Slider_ValueChanged;
    }

    private static double ModeGradientRealization(PseudoMetricMode mode)
        => mode == PseudoMetricMode.FreeMetric ? 1.0 : 0.0;

    /// <summary>One entry of the Granularity list (D441): its name and its denominator.</summary>
    public sealed record GranularityChoice(string Name, int Denominator);

    /// <summary>The Granularity list's entries, coarsest first.</summary>
    public static readonly GranularityChoice[] GranularityChoices =
    {
        new("Sixteenth", 16),
        new("Thirty-second", 32),
        new("Sixty-fourth", 64),
    };

    private static GranularityChoice ChoiceFor(int denominator)
        => GranularityChoices.FirstOrDefault(c => c.Denominator == denominator) ?? GranularityChoices[1];

    /// <summary>
    /// Shows the "Graduation" controls — the amount and the granularity — only for Free
    /// Metric; Pseudo-metric hides them and runs with no graduation. Everything else
    /// (note-value weights, sixteenth sprinkle, clustering) is shared by both.
    /// </summary>
    private void ConfigureModeUi()
    {
        bool free = _mode == PseudoMetricMode.FreeMetric;
        GradientHeader.Visibility = free ? Visibility.Visible : Visibility.Collapsed;
        GradientRow.Visibility = free ? Visibility.Visible : Visibility.Collapsed;
        GranularityRow.Visibility = free ? Visibility.Visible : Visibility.Collapsed;
        GranularityDropList.ItemsSource = GranularityChoices;
        // D443 sixteenth amendment: the tempo switch is Pseudo-metric's alone.
        ArsisThesisTempoToggle.Visibility = free ? Visibility.Collapsed : Visibility.Visible;
        // D443 nineteenth amendment: the cadence's last note is Pseudo-metric's alone.
        CadenceFinalGroup.Visibility = free ? Visibility.Collapsed : Visibility.Visible;
        // D519 second amendment: the Pseudo-metric page's crotchet starts at 290 ms, under the
        // Tempo lane's top (208 a minute), which holds every Pseudo-metric chant.
        CrotchetSlider.Minimum = free ? ChantTempo.MinimumCrotchetMilliseconds : ChantTempo.PseudoMetricMinimumCrotchetMilliseconds;
        if (!free)
            NameWrittenValues();
    }

    /// <summary>The tempo slider's value as the page showed it when it opened; OK writes the
    /// shared crotchet only if the slider was moved, so a value another page set below this
    /// page's range is not changed by opening it.</summary>
    private double _crotchetShown;

    /// <summary>
    /// D519 first amendment (his answer 2026-11-17, "rename them to the written values"):
    /// Pseudo-metric writes every note at twice its drawn length (D519), so on its page the
    /// note-value labels name the values as WRITTEN — the weights are Quarter / Half / Whole /
    /// Breve, the sprinkle is of eighths. The sliders and what they set are unchanged; the Free
    /// Metric page keeps the drawn names. D519 second amendment (his order 2026-12-07): the tempo
    /// slider is the written Crotchet here too (it was named Minim, and played at twice its tempo).
    /// </summary>
    private void NameWrittenValues()
    {
        static void Name(System.Windows.Controls.Label label, string name, string help)
        {
            label.Content = name;
            Help.HelpCard.SetTitle(label, name);
            Help.HelpCard.SetText(label, help);
        }

        Name(CrotchetLabel, "Crotchet",
            "How long a crotchet, Pseudo-metric's ordinary note, lasts: 290 to 800 milliseconds, 400 at start. "
            + "Under the milliseconds, the same tempo in crotchets a minute (207 to 75).\n\n"
            + "With Arsis / Thesis tempo on, the chant's crotchets last this long on average, quicker in the arsis and slower into each cadence. "
            + "With it off, every crotchet lasts this long.\n\n"
            + "One value for every rhythm: the Free Metric, Solesmes and Semiological pages show the same slider.");

        NoteValueWeightsHeader.Text = "Note-Value Weights";
        Help.HelpCard.SetTitle(NoteValueWeightsHeader, "Note-Value Weights");
        Help.HelpCard.SetText(NoteValueWeightsHeader,
            "Relative chance of each note value as Pseudo-metric writes it (the rhythm draws each at half this length; the chant is written at twice). "
            + "The same anywhere in the phrase. Tempo across the phrase (slowing into a cadence, a slow start that quickens) is set in the Arsis / Thesis drawer of Chant Suite Properties. "
            + "The quarter is the floor — nothing shorter unless the eighth sprinkle below is dialed in.");

        Name(WeightDuplexLabel, "Quarter", "Weight of the quarter note — the short value, Pseudo-metric's ordinary note.");
        WeightQuadruplexLabel.Content = "Half";
        WeightQuadruplexLabel.ToolTip = "Weight of the half note — the neutral mid value.";
        Name(WeightOctuplumLabel, "Whole", "Weight of the whole note — the long value.");
        Name(WeightSedecuplumLabel, "Breve (final only)",
            "Chance that the last note of each chant of the suite (each antiphon, verse and so on) is lengthened to a breve (a double whole note).\n\n"
            + "It never acts at the end of a phrase inside a chant, nor at a mediatio: those notes keep the length the rhythm draws for them. At 0 no note is lengthened this way.");

        SprinkleHeader.Text = "Eighth Sprinkle (non-liturgical)";
        Name(SprinkleAmountLabel, "8th amount",
            "Sparse eighths dropped in 'here and there' as grid-safe long–short flicks.\n"
            + "0 = none (pure quarter-and-larger vocabulary). Thins toward the cadence; never on accents/cadences. A deliberate non-liturgical experimental.");
        MinSpacingLabel.Content = "Min 8th spacing";
        MinSpacingLabel.ToolTip = "Minimum number of notes between two sprinkled eighths.\nPrevents eighths from clustering.";

        Help.HelpCard.SetText(RedistributionLabel,
            "How many of the long notes in a dense cluster are randomly broken down into shorter values (quarter/half/whole). "
            + "0 = leave them; 1 = break down every eligible long note. Accents and cadences are left long.");
    }

    /// <summary>
    /// D519 second amendment (his order 2026-12-07: "The tempo in beats per minute can be
    /// displayed, but it's not settable. Just display that value with its BPM label close below
    /// the milliseconds value display"): the first line of the reading at the right of the tempo
    /// slider, how long a written crotchet lasts. On both pages; the Settings window's "Tempo
    /// shown as" (D501) no longer acts on this page.
    /// </summary>
    internal static string MillisecondsReading(double sliderMilliseconds) => $"{sliderMilliseconds:0} ms";

    /// <summary>
    /// The second line: the tempo written on the melody, in crotchets a minute; under Pseudo-metric
    /// held at the Tempo lane's top, as the merges hold it.
    /// </summary>
    internal static string BpmReading(double sliderMilliseconds, PseudoMetricMode mode)
    {
        if (!(sliderMilliseconds > 0)) return "";
        double bpm = 60000.0 / sliderMilliseconds;
        if (mode == PseudoMetricMode.PseudoMetric) bpm = Math.Min(bpm, ChantTempoCurve.TempoLaneTopBpm);
        return $"{Math.Round(bpm):0} BPM";
    }

    private void LoadParametersToUi()
    {
        var p = PseudoMetricRhythmAllocator.Parameters;
        CrotchetSlider.Value = ChantTempo.CrotchetMilliseconds;
        _crotchetShown = CrotchetSlider.Value;
        BlendSlider.Value = p.ParameterizationBlend;
        WeightPrimumSlider.Value = p.UsageWeightPrimum;
        WeightDuplexSlider.Value = p.UsageWeightDuplex;
        WeightQuadruplexSlider.Value = p.UsageWeightQuadruplex;
        WeightOctuplumSlider.Value = p.UsageWeightOctuplum;
        WeightSedecuplumSlider.Value = p.UsageWeightSedecuplum;
        MinSpacingSlider.Value = p.MinSixteenthSpacing;
        ClusterWindowSlider.Value = p.ClusterWindowSize;
        DensityThresholdSlider.Value = p.ClusterDensityThreshold;
        ThinningSlider.Value = p.ClusterThinningStrength;
        RedistributionSlider.Value = p.ClusterRedistributionStrength;
        GradientRealizationSlider.Value = p.GradientRealization;
        GranularityDropList.SelectedItem = ChoiceFor(p.FreeMetricGranularity);
        ArsisThesisTempoToggle.IsChecked = p.ArsisThesisShapesTempo;
        BreathingPlacesToggle.IsChecked = p.BreathingPlaces;
        CadenceFinalMedialSlider.Value = p.CadenceFinalMedialRatio;
        CadenceFinalClosingSlider.Value = p.CadenceFinalClosingRatio;
        CadenceFinalChantEndSlider.Value = p.CadenceFinalChantEndRatio;
        CadenceFinalSpreadSlider.Value = p.CadenceFinalSpreadWeight;
        CadenceFinalSlopeSlider.Value = p.CadenceFinalNearSlope;
        CadenceFinalLookBackSlider.Value = p.CadenceFinalLookBackBars;

        UpdateValueLabels();
    }

    private void SaveParametersFromUi()
    {
        // D479: the crotchet reference, one value for every rhythm. D519 second amendment: only
        // when the slider moved, so a value below the Pseudo-metric page's 290 stays as set.
        if (CrotchetSlider.Value != _crotchetShown)
            ChantTempo.CrotchetMilliseconds = CrotchetSlider.Value;
        ChantTempoSettings.Persist();

        PseudoMetricRhythmAllocator.Parameters = PseudoMetricRhythmAllocator.Parameters with
        {
            ParameterizationBlend = BlendSlider.Value,
            UsageWeightPrimum = WeightPrimumSlider.Value,
            UsageWeightDuplex = WeightDuplexSlider.Value,
            UsageWeightQuadruplex = WeightQuadruplexSlider.Value,
            UsageWeightOctuplum = WeightOctuplumSlider.Value,
            UsageWeightSedecuplum = WeightSedecuplumSlider.Value,
            MinSixteenthSpacing = (int)MinSpacingSlider.Value,
            ClusterWindowSize = (int)ClusterWindowSlider.Value,
            ClusterDensityThreshold = DensityThresholdSlider.Value,
            ClusterThinningStrength = ThinningSlider.Value,
            ClusterRedistributionStrength = RedistributionSlider.Value,
            // Gradient is always on for a pseudo-metric mode. Strict forces the graduation
            // (thirty-seconds) off; Free reads the dialog's Graduation amount.
            EnableMeteredGradient = true,
            GradientRealization = _mode == PseudoMetricMode.FreeMetric ? GradientRealizationSlider.Value : 0.0,
            // D441: only Free Metric shows the list; Strict leaves the stored value alone.
            FreeMetricGranularity = _mode == PseudoMetricMode.FreeMetric && GranularityDropList.SelectedItem is GranularityChoice g
                ? g.Denominator
                : PseudoMetricRhythmAllocator.Parameters.FreeMetricGranularity,
            // D443 sixteenth amendment: only Pseudo-metric shows the switch; Free Metric
            // leaves the stored value alone.
            ArsisThesisShapesTempo = _mode == PseudoMetricMode.PseudoMetric
                ? ArsisThesisTempoToggle.IsChecked == true
                : PseudoMetricRhythmAllocator.Parameters.ArsisThesisShapesTempo,
            // D462 second amendment: breathing places inside long phrases (both pages).
            BreathingPlaces = BreathingPlacesToggle.IsChecked == true
        };
        // D443 nineteenth amendment: only Pseudo-metric shows the group; Free Metric leaves the
        // stored values alone.
        if (_mode == PseudoMetricMode.PseudoMetric)
            PseudoMetricRhythmAllocator.Parameters = PseudoMetricRhythmAllocator.Parameters with
            {
                CadenceFinalMedialRatio = CadenceFinalMedialSlider.Value,
                CadenceFinalClosingRatio = CadenceFinalClosingSlider.Value,
                CadenceFinalChantEndRatio = CadenceFinalChantEndSlider.Value,
                CadenceFinalSpreadWeight = CadenceFinalSpreadSlider.Value,
                CadenceFinalNearSlope = CadenceFinalSlopeSlider.Value,
                CadenceFinalLookBackBars = CadenceFinalLookBackSlider.Value
            };
    }

    private void UpdateValueLabels()
    {
        CrotchetValue.Text = MillisecondsReading(CrotchetSlider.Value);         // D519 second amendment
        CrotchetBpmValue.Text = BpmReading(CrotchetSlider.Value, _mode);
        BlendValue.Text = BlendSlider.Value.ToString("F2");
        WeightPrimumValue.Text = WeightPrimumSlider.Value.ToString("F2");
        WeightDuplexValue.Text = WeightDuplexSlider.Value.ToString("F2");
        WeightQuadruplexValue.Text = WeightQuadruplexSlider.Value.ToString("F2");
        WeightOctuplumValue.Text = WeightOctuplumSlider.Value.ToString("F2");
        WeightSedecuplumValue.Text = WeightSedecuplumSlider.Value.ToString("F2");
        MinSpacingValue.Text = ((int)MinSpacingSlider.Value).ToString();
        ClusterWindowValue.Text = ((int)ClusterWindowSlider.Value) == 0
            ? "off"
            : ((int)ClusterWindowSlider.Value).ToString();
        DensityThresholdValue.Text = DensityThresholdSlider.Value.ToString("F2");
        ThinningValue.Text = ThinningSlider.Value.ToString("F2");
        RedistributionValue.Text = RedistributionSlider.Value.ToString("F2");
        GradientRealizationValue.Text = GradientRealizationSlider.Value.ToString("F2");
        CadenceFinalMedialValue.Text = CadenceFinalMedialSlider.Value > 0 ? CadenceFinalMedialSlider.Value.ToString("F2") : "off";
        CadenceFinalClosingValue.Text = CadenceFinalClosingSlider.Value > 0 ? CadenceFinalClosingSlider.Value.ToString("F2") : "off";
        CadenceFinalChantEndValue.Text = CadenceFinalChantEndSlider.Value > 0 ? CadenceFinalChantEndSlider.Value.ToString("F2") : "off";
        CadenceFinalSpreadValue.Text = CadenceFinalSpreadSlider.Value.ToString("F1");
        CadenceFinalSlopeValue.Text = CadenceFinalSlopeSlider.Value.ToString("F2");
        CadenceFinalLookBackValue.Text = CadenceFinalLookBackSlider.Value.ToString("0.#");
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateValueLabels();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            // Space = quick accept (same as OK).
            e.Handled = true;
            SaveParametersFromUi();
            PersistPseudoMetricToSettings();
            DialogResult = true;
            Close();
        }
    }

    private void OkButton_Click(object sender, RoutedEventArgs e)
    {
        SaveParametersFromUi();
        PersistPseudoMetricToSettings();
        DialogResult = true;
        Close();
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        var defaults = RhythmRealizationParameters.PlaygroundDefault;
        CrotchetSlider.Value = ChantTempo.DefaultCrotchetMilliseconds;
        BlendSlider.Value = defaults.ParameterizationBlend;
        WeightPrimumSlider.Value = defaults.UsageWeightPrimum;
        WeightDuplexSlider.Value = defaults.UsageWeightDuplex;
        WeightQuadruplexSlider.Value = defaults.UsageWeightQuadruplex;
        WeightOctuplumSlider.Value = defaults.UsageWeightOctuplum;
        WeightSedecuplumSlider.Value = defaults.UsageWeightSedecuplum;
        MinSpacingSlider.Value = defaults.MinSixteenthSpacing;
        ClusterWindowSlider.Value = defaults.ClusterWindowSize;
        DensityThresholdSlider.Value = defaults.ClusterDensityThreshold;
        ThinningSlider.Value = defaults.ClusterThinningStrength;
        RedistributionSlider.Value = defaults.ClusterRedistributionStrength;
        // Reset leaves the mode itself intact: the gradient stays on; the Graduation
        // amount resets to the mode's default (Strict = 0, Free = full).
        GradientRealizationSlider.Value = ModeGradientRealization(_mode);
        GranularityDropList.SelectedItem = ChoiceFor(defaults.FreeMetricGranularity);
        ArsisThesisTempoToggle.IsChecked = defaults.ArsisThesisShapesTempo;
        BreathingPlacesToggle.IsChecked = defaults.BreathingPlaces;
        CadenceFinalMedialSlider.Value = defaults.CadenceFinalMedialRatio;
        CadenceFinalClosingSlider.Value = defaults.CadenceFinalClosingRatio;
        CadenceFinalChantEndSlider.Value = defaults.CadenceFinalChantEndRatio;
        CadenceFinalSpreadSlider.Value = defaults.CadenceFinalSpreadWeight;
        CadenceFinalSlopeSlider.Value = defaults.CadenceFinalNearSlope;
        CadenceFinalLookBackSlider.Value = defaults.CadenceFinalLookBackBars;

        UpdateValueLabels();
    }

    private void PersistPseudoMetricToSettings()
    {
        try
        {
            var store = new SharedSettingsStore();
            var settings = store.Load();
            var p = PseudoMetricRhythmAllocator.Parameters;
            settings.RhythmParameterizationBlend = p.ParameterizationBlend;
            settings.RhythmShortToNormalRatio = p.ShortToNormalRatio;
            settings.RhythmLongToNormalRatio = p.LongToNormalRatio;
            settings.RhythmClusterWindowSize = p.ClusterWindowSize;
            settings.RhythmClusterDensityThreshold = p.ClusterDensityThreshold;
            settings.RhythmClusterThinningStrength = p.ClusterThinningStrength;
            settings.RhythmClusterRedistributionStrength = p.ClusterRedistributionStrength;
            settings.RhythmEnableMeteredGradient = p.EnableMeteredGradient;
            settings.RhythmGradientRealization = p.GradientRealization;
            settings.RhythmFreeMetricGranularity = p.FreeMetricGranularity;
            settings.RhythmArsisThesisShapesTempo = p.ArsisThesisShapesTempo;
            settings.RhythmBreathingPlaces = p.BreathingPlaces;
            settings.RhythmUsageWeightPrimum = p.UsageWeightPrimum;
            settings.RhythmUsageWeightDuplex = p.UsageWeightDuplex;
            settings.RhythmUsageWeightQuadruplex = p.UsageWeightQuadruplex;
            settings.RhythmUsageWeightOctuplum = p.UsageWeightOctuplum;
            settings.RhythmUsageWeightSedecuplum = p.UsageWeightSedecuplum;
            settings.RhythmMinSixteenthSpacing = p.MinSixteenthSpacing;
            settings.RhythmCadenceFinalMedialRatio = p.CadenceFinalMedialRatio;
            settings.RhythmCadenceFinalClosingRatio = p.CadenceFinalClosingRatio;
            settings.RhythmCadenceFinalChantEndRatio = p.CadenceFinalChantEndRatio;
            settings.RhythmCadenceFinalSpreadWeight = p.CadenceFinalSpreadWeight;
            settings.RhythmCadenceFinalNearSlope = p.CadenceFinalNearSlope;
            settings.RhythmCadenceFinalLookBackBars = p.CadenceFinalLookBackBars;
            store.Save(settings);
        }
        catch { }
    }

    private static void RestorePseudoMetricFromSettings()
    {
        try
        {
            var settings = new SharedSettingsStore().Load();
            if (settings.RhythmParameterizationBlend is null)
                return; // No saved tuning — keep current defaults.

            PseudoMetricRhythmAllocator.Parameters = RhythmRealizationParameters.PlaygroundDefault with
            {
                ParameterizationBlend = settings.RhythmParameterizationBlend ?? 1.0,
                ShortToNormalRatio = settings.RhythmShortToNormalRatio ?? 1.0,
                LongToNormalRatio = settings.RhythmLongToNormalRatio ?? 2.0,
                ClusterWindowSize = settings.RhythmClusterWindowSize ?? 0,
                ClusterDensityThreshold = settings.RhythmClusterDensityThreshold ?? 0.75,
                ClusterThinningStrength = settings.RhythmClusterThinningStrength ?? 0.5,
                ClusterRedistributionStrength = settings.RhythmClusterRedistributionStrength ?? 0.5,
                EnableMeteredGradient = settings.RhythmEnableMeteredGradient ?? false,
                GradientRealization = settings.RhythmGradientRealization ?? 0.0,
                FreeMetricGranularity = settings.RhythmFreeMetricGranularity ?? 32,
                ArsisThesisShapesTempo = settings.RhythmArsisThesisShapesTempo ?? true,
                BreathingPlaces = settings.RhythmBreathingPlaces ?? false,
                UsageWeightPrimum = settings.RhythmUsageWeightPrimum ?? 0.0,
                UsageWeightDuplex = settings.RhythmUsageWeightDuplex ?? 0.45,
                UsageWeightQuadruplex = settings.RhythmUsageWeightQuadruplex ?? 0.35,
                UsageWeightOctuplum = settings.RhythmUsageWeightOctuplum ?? 0.12,
                UsageWeightSedecuplum = settings.RhythmUsageWeightSedecuplum ?? 0.0,
                MinSixteenthSpacing = settings.RhythmMinSixteenthSpacing ?? 3,
                CadenceFinalMedialRatio = settings.RhythmCadenceFinalMedialRatio ?? RhythmRealizationParameters.PlaygroundDefault.CadenceFinalMedialRatio,
                CadenceFinalClosingRatio = settings.RhythmCadenceFinalClosingRatio ?? RhythmRealizationParameters.PlaygroundDefault.CadenceFinalClosingRatio,
                CadenceFinalChantEndRatio = settings.RhythmCadenceFinalChantEndRatio ?? RhythmRealizationParameters.PlaygroundDefault.CadenceFinalChantEndRatio,
                CadenceFinalSpreadWeight = settings.RhythmCadenceFinalSpreadWeight ?? RhythmRealizationParameters.PlaygroundDefault.CadenceFinalSpreadWeight,
                CadenceFinalNearSlope = settings.RhythmCadenceFinalNearSlope ?? RhythmRealizationParameters.PlaygroundDefault.CadenceFinalNearSlope,
                CadenceFinalLookBackBars = settings.RhythmCadenceFinalLookBackBars ?? RhythmRealizationParameters.PlaygroundDefault.CadenceFinalLookBackBars
            };
        }
        catch { }
    }

    protected override void Cancel()
    {
        // Revert to snapshot taken at dialog open.
        PseudoMetricRhythmAllocator.Parameters = _originalPseudoMetric;
        base.Cancel();
    }

    /// <summary>The chrome "?" opens this dialog's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("rhythm-tuning", this);
}
