using System.Windows;
using System.Windows.Input;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Bespoke tuning dialog for the Solesmes rhythm allocator. Unlike the
/// PseudoMetric <see cref="RhythmTuningDialog"/>, it shares no sliders with it —
/// its controls are organized by Mocquereau's four-dimension taxonomy:
/// <list type="number">
///   <item><b>Subdivision</b> — the indivisibility axiom (no tunable knobs).</item>
///   <item><b>Aggregation</b> — binary/ternary ictus grouping (rhythme ondulant).</item>
///   <item><b>Duration</b> — lengthenings (episema, cadences, mora vocis,
///         neume articulations, closure broadening).</item>
///   <item><b>Pacing</b> — agogics (smoothing, accents). The arsis–thesis contour shaping
///         (ascending runs quicken, descending runs slow) left this page on 2026-11-05
///         (D443): it is set by the Thesis Ritardando and Arsis Urgency of the
///         Arsis / Thesis drawer in Chant Suite Properties, and the four stored values
///         it used to set here are kept as they were but not read by the studio.</item>
/// </list>
///
/// The generic PseudoMetric knobs (<c>ParameterizationBlend</c>,
/// <c>Short/LongToNormalRatio</c>, the four <c>Cluster*</c> controls) are
/// deliberately <b>not</b> surfaced — they stay at their defaults and out of the
/// Solesmes rhythm path. They are preserved across OK via the <c>with</c>
/// expression in <see cref="BuildParameters"/>.
///
/// Interaction mirrors the PseudoMetric dialog: Space accepts, Esc cancels,
/// edits take effect on OK/Space and revert on Cancel.
/// </summary>
public partial class SolesmesRhythmTuningDialog : DialogLiteWindow
{
    // Snapshot at dialog open, for cancel/revert.
    private readonly SolesmesParameters _originalSolesmes;

    // Baseline that BuildParameters layers exposed UI values onto. Starts at the
    // live allocator params; a preset button replaces it wholesale so the
    // preset's non-exposed knobs (e.g. Equalist's structural weights) take hold.
    private SolesmesParameters _baseline;

    // One-time restore from SharedSettings on the first Solesmes dialog open
    // this session, so previous tuning is recovered.
    private static bool s_solesmesRestoredFromSettings;

    /// <summary>
    /// Marks the one-time per-session SharedSettings restore as already performed,
    /// so a later-opened dialog won't overwrite allocator parameters that another
    /// source deliberately installed — e.g. a rehydrated asset recipe restoring the
    /// tuning that was active when the asset was generated (the seed-reproducibility
    /// path). Without this, opening the dialog after editing such an asset would
    /// clobber the recipe's tuning with the global last-used values.
    /// </summary>
    public static void SuppressSessionRestore() => s_solesmesRestoredFromSettings = true;

    public SolesmesRhythmTuningDialog()
    {
        if (!s_solesmesRestoredFromSettings)
        {
            s_solesmesRestoredFromSettings = true;
            RestoreFromSettings();
        }

        _originalSolesmes = SolesmesRhythmAllocator.Parameters;
        _baseline = _originalSolesmes;

        InitializeComponent();

        DialogTitle = "Solesmes Rhythm Tuning";
        TitleLabel.Text = DialogTitle;

        // D479: the crotchet reference, one value for every rhythm; the presets leave it alone.
        CrotchetSlider.Value = ChantTempo.CrotchetMilliseconds;
        LoadFromParameters(_baseline);

        // Attach ValueChanged AFTER initialization to avoid coercion callbacks
        // during XAML parsing (default Value=0 may be below a slider's Minimum).
        CrotchetSlider.ValueChanged += Slider_ValueChanged;
        IctusStrengthSlider.ValueChanged += Slider_ValueChanged;
        BinaryTernarySlider.ValueChanged += Slider_ValueChanged;
        IctusTouchSlider.ValueChanged += Slider_ValueChanged;
        IctusUndulationSlider.ValueChanged += Slider_ValueChanged;
        EpisemaSlider.ValueChanged += Slider_ValueChanged;
        CadenceFinalSlider.ValueChanged += Slider_ValueChanged;
        CadenceConfinalSlider.ValueChanged += Slider_ValueChanged;
        CadenceTenorSlider.ValueChanged += Slider_ValueChanged;
        CadenceInternalSlider.ValueChanged += Slider_ValueChanged;
        MoraVocisRatioSlider.ValueChanged += Slider_ValueChanged;
        QuilismaSlider.ValueChanged += Slider_ValueChanged;
        QuilismaPrepSlider.ValueChanged += Slider_ValueChanged;
        LiquescentSlider.ValueChanged += Slider_ValueChanged;
        OriscusSlider.ValueChanged += Slider_ValueChanged;
        ClosureStrengthSlider.ValueChanged += Slider_ValueChanged;
        ClosureRegionSlider.ValueChanged += Slider_ValueChanged;
        SmoothingSlider.ValueChanged += Slider_ValueChanged;
        WordAccentSlider.ValueChanged += Slider_ValueChanged;
        PhraseAccentSlider.ValueChanged += Slider_ValueChanged;
    }

    private void LoadFromParameters(SolesmesParameters p)
    {
        // Aggregation
        EnableIctusCheck.IsChecked = p.EnableIctusGrouping;
        IctusStrengthSlider.Value = p.IctusGroupingStrength;
        BinaryTernarySlider.Value = p.BinaryTernaryBias;
        IctusTouchSlider.Value = p.IctusTouchWeight;
        IctusUndulationSlider.Value = p.IctusUndulation;
        IctusFromCadenceCheck.IsChecked = p.IctusFromCadence;

        // Duration
        EpisemaSlider.Value = p.EpisemaFactor;
        CadenceFinalSlider.Value = p.CadenceFinalWeight;
        CadenceConfinalSlider.Value = p.CadenceConfinalWeight;
        CadenceTenorSlider.Value = p.CadenceTenorWeight;
        CadenceInternalSlider.Value = p.CadenceInternalWeight;
        MoraVocisCheck.IsChecked = p.EnableMoraVocis;
        MoraVocisRatioSlider.Value = p.MoraVocisMinRatio;
        QuilismaSlider.Value = p.QuilismaFactor;
        QuilismaPrepSlider.Value = p.QuilismaPreparationFactor;
        LiquescentSlider.Value = p.LiquescentFactor;
        OriscusSlider.Value = p.OriscusFactor;
        ClosureCheck.IsChecked = p.EnableClosureBroadening;
        ClosureStrengthSlider.Value = p.ClosureBroadeningStrength;
        ClosureRegionSlider.Value = p.ClosureRegionFraction;

        // Pacing
        SmoothingSlider.Value = p.SmoothingStrength;
        WordAccentSlider.Value = p.WordAccentBoost;
        PhraseAccentSlider.Value = p.PhraseAccentBoost;

        UpdateValueLabels();
    }

    /// <summary>
    /// Builds a parameter set from the UI, layered on <see cref="_baseline"/> so
    /// the non-exposed pseudo-metric-shared knobs (blend / ratios / clustering) are
    /// preserved untouched, out of the Solesmes rhythm path.
    /// </summary>
    private SolesmesParameters BuildParameters() => _baseline with
    {
        // Aggregation
        EnableIctusGrouping = EnableIctusCheck.IsChecked == true,
        IctusGroupingStrength = IctusStrengthSlider.Value,
        BinaryTernaryBias = BinaryTernarySlider.Value,
        IctusTouchWeight = IctusTouchSlider.Value,
        IctusUndulation = IctusUndulationSlider.Value,
        IctusFromCadence = IctusFromCadenceCheck.IsChecked == true,

        // Duration
        EpisemaFactor = EpisemaSlider.Value,
        CadenceFinalWeight = CadenceFinalSlider.Value,
        CadenceConfinalWeight = CadenceConfinalSlider.Value,
        CadenceTenorWeight = CadenceTenorSlider.Value,
        CadenceInternalWeight = CadenceInternalSlider.Value,
        EnableMoraVocis = MoraVocisCheck.IsChecked == true,
        MoraVocisMinRatio = MoraVocisRatioSlider.Value,
        QuilismaFactor = QuilismaSlider.Value,
        QuilismaPreparationFactor = QuilismaPrepSlider.Value,
        LiquescentFactor = LiquescentSlider.Value,
        OriscusFactor = OriscusSlider.Value,
        EnableClosureBroadening = ClosureCheck.IsChecked == true,
        ClosureBroadeningStrength = ClosureStrengthSlider.Value,
        ClosureRegionFraction = ClosureRegionSlider.Value,

        // Pacing
        SmoothingStrength = SmoothingSlider.Value,
        WordAccentBoost = WordAccentSlider.Value,
        PhraseAccentBoost = PhraseAccentSlider.Value
    };

    private void UpdateValueLabels()
    {
        CrotchetValue.Text = Zylafaun.Services.Settings.TempoUnitSetting.FormatCrotchet(CrotchetSlider.Value);   // D501
        IctusStrengthValue.Text = IctusStrengthSlider.Value.ToString("F2");
        BinaryTernaryValue.Text = BinaryTernarySlider.Value.ToString("F2");
        IctusTouchValue.Text = IctusTouchSlider.Value.ToString("F2");
        IctusUndulationValue.Text = IctusUndulationSlider.Value.ToString("F2");

        EpisemaValue.Text = EpisemaSlider.Value.ToString("F2");
        CadenceFinalValue.Text = CadenceFinalSlider.Value.ToString("F2");
        CadenceConfinalValue.Text = CadenceConfinalSlider.Value.ToString("F2");
        CadenceTenorValue.Text = CadenceTenorSlider.Value.ToString("F2");
        CadenceInternalValue.Text = CadenceInternalSlider.Value.ToString("F2");
        MoraVocisRatioValue.Text = MoraVocisRatioSlider.Value.ToString("F1");
        QuilismaValue.Text = QuilismaSlider.Value.ToString("F2");
        QuilismaPrepValue.Text = QuilismaPrepSlider.Value.ToString("F2");
        LiquescentValue.Text = LiquescentSlider.Value.ToString("F2");
        OriscusValue.Text = OriscusSlider.Value.ToString("F2");
        ClosureStrengthValue.Text = ClosureStrengthSlider.Value.ToString("F2");
        ClosureRegionValue.Text = ClosureRegionSlider.Value.ToString("F2");

        SmoothingValue.Text = SmoothingSlider.Value.ToString("F2");
        WordAccentValue.Text = WordAccentSlider.Value.ToString("F2");
        PhraseAccentValue.Text = PhraseAccentSlider.Value.ToString("F2");
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => UpdateValueLabels();

    protected override void Accept()
    {
        // Save on every accept path — the OK button, Space, and the corner ✓
        // chrome (which routes through the base AcceptCommand) all land here.
        var built = BuildParameters();
        SolesmesRhythmAllocator.Parameters = built;
        PersistToSettings(built);
        ChantTempo.CrotchetMilliseconds = CrotchetSlider.Value;
        ChantTempoSettings.Persist();
        TrySetDialogResult(true);
        Close();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            e.Handled = true;
            Accept();
        }
    }

    private void OkButton_Click(object sender, RoutedEventArgs e) => Accept();

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        _baseline = SolesmesParameters.Default;
        CrotchetSlider.Value = ChantTempo.DefaultCrotchetMilliseconds;
        LoadFromParameters(_baseline);
    }

    private void PresetDefault_Click(object sender, RoutedEventArgs e)
    {
        _baseline = SolesmesParameters.Default;
        LoadFromParameters(_baseline);
    }

    private void PresetExpressive_Click(object sender, RoutedEventArgs e)
    {
        _baseline = SolesmesParameters.Expressive;
        LoadFromParameters(_baseline);
    }

    private void PresetEqualist_Click(object sender, RoutedEventArgs e)
    {
        _baseline = SolesmesParameters.Equalist;
        LoadFromParameters(_baseline);
    }

    private static void PersistToSettings(SolesmesParameters p)
    {
        try
        {
            var store = new SharedSettingsStore();
            var settings = store.Load();
            settings.SolesmesRhythm = p;
            store.Save(settings);
        }
        catch { }
    }

    private static void RestoreFromSettings()
    {
        try
        {
            var settings = new SharedSettingsStore().Load();
            if (settings.SolesmesRhythm is { } saved)
                SolesmesRhythmAllocator.Parameters = saved;
        }
        catch { }
    }

    protected override void Cancel()
    {
        // Revert to the snapshot taken at dialog open.
        SolesmesRhythmAllocator.Parameters = _originalSolesmes;
        base.Cancel();
    }

    /// <summary>The chrome "?" opens this dialog's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("solesmes-rhythm-tuning", this);
}
