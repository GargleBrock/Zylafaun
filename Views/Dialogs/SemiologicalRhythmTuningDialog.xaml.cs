using System.Windows;
using System.Windows.Input;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Settings;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// The Semiological rhythm's tuning page (D479 first amendment, his "Yes." 2026-11-09 to the
/// page put to him): the crotchet reference at the top, then the seven settings that change a
/// generated chant — the cadence-approach window, the four cadence lengthenings, the mora vocis
/// (on/off and its ratio) and the blend — and the three presets the parameters already held.
///
/// <para>Left off, kept in the parameters unchanged: the plain-note weight (every plain note
/// takes it, so it cancels out when a word's time is shared), the inner-note weight (every
/// generated note is marked as starting a neume, so it never applies) and the quilisma,
/// quilisma-preparation, liquescent, oriscus and episema factors (no generated note carries
/// those marks). They ride through OK untouched on <see cref="_baseline"/>.</para>
///
/// <para>Interaction as the other rhythm pages: Space accepts, Esc cancels, edits take effect
/// on OK/Space and Cancel leaves everything as it was. The accepted values are kept in the
/// shared settings and restored the first time the page opens in a session, unless a melody's
/// recipe has set them first.</para>
/// </summary>
public partial class SemiologicalRhythmTuningDialog : DialogLiteWindow
{
    // Baseline the page's values are layered onto: the live parameters at open, or a preset.
    private SemiologicalParameters _baseline;

    // One-time restore from SharedSettings on the first open this session.
    private static bool s_restoredFromSettings;

    /// <summary>
    /// Marks the one-time per-session SharedSettings restore as already performed, so a
    /// later-opened page won't overwrite parameters a rehydrated recipe installed.
    /// </summary>
    public static void SuppressSessionRestore() => s_restoredFromSettings = true;

    public SemiologicalRhythmTuningDialog()
    {
        if (!s_restoredFromSettings)
        {
            s_restoredFromSettings = true;
            RestoreFromSettings();
        }

        _baseline = SemiologicalRhythmAllocator.Parameters;

        InitializeComponent();

        DialogTitle = "Semiological Rhythm Tuning";
        TitleLabel.Text = DialogTitle;

        CrotchetSlider.Value = ChantTempo.CrotchetMilliseconds;
        LoadFromParameters(_baseline);

        // Attach ValueChanged AFTER initialization: a slider's default Value may lie below its
        // Minimum while the markup is read.
        CrotchetSlider.ValueChanged += Slider_ValueChanged;
        ApproachWindowSlider.ValueChanged += Slider_ValueChanged;
        FinalCadenceSlider.ValueChanged += Slider_ValueChanged;
        MidPhraseCadenceSlider.ValueChanged += Slider_ValueChanged;
        RecitingToneCadenceSlider.ValueChanged += Slider_ValueChanged;
        WordPauseSlider.ValueChanged += Slider_ValueChanged;
        MoraVocisRatioSlider.ValueChanged += Slider_ValueChanged;
        BlendSlider.ValueChanged += Slider_ValueChanged;
    }

    private void LoadFromParameters(SemiologicalParameters p)
    {
        ApproachWindowSlider.Value = p.CadenceApproachWindow;
        FinalCadenceSlider.Value = p.CadenceFinalBroadening;
        MidPhraseCadenceSlider.Value = p.CadenceConfinalBroadening;
        RecitingToneCadenceSlider.Value = p.CadenceTenorBroadening;
        WordPauseSlider.Value = p.CadenceInternalBroadening;
        MoraVocisCheck.IsChecked = p.EnableMoraVocis;
        MoraVocisRatioSlider.Value = p.MoraVocisMinRatio;
        BlendSlider.Value = p.ParameterizationBlend;
        UpdateValueLabels();
    }

    /// <summary>The page's values layered on <see cref="_baseline"/>, so the settings it does
    /// not show are kept as they were.</summary>
    internal SemiologicalParameters BuildParameters() => _baseline with
    {
        CadenceApproachWindow = (int)ApproachWindowSlider.Value,
        CadenceFinalBroadening = FinalCadenceSlider.Value,
        CadenceConfinalBroadening = MidPhraseCadenceSlider.Value,
        CadenceTenorBroadening = RecitingToneCadenceSlider.Value,
        CadenceInternalBroadening = WordPauseSlider.Value,
        EnableMoraVocis = MoraVocisCheck.IsChecked == true,
        MoraVocisMinRatio = MoraVocisRatioSlider.Value,
        ParameterizationBlend = BlendSlider.Value
    };

    private void UpdateValueLabels()
    {
        CrotchetValue.Text = Zylafaun.Services.Settings.TempoUnitSetting.FormatCrotchet(CrotchetSlider.Value);   // D501
        int window = (int)ApproachWindowSlider.Value;
        ApproachWindowValue.Text = window == 1 ? "1 note" : $"{window} notes";
        FinalCadenceValue.Text = FinalCadenceSlider.Value.ToString("F2");
        MidPhraseCadenceValue.Text = MidPhraseCadenceSlider.Value.ToString("F2");
        RecitingToneCadenceValue.Text = RecitingToneCadenceSlider.Value.ToString("F2");
        WordPauseValue.Text = WordPauseSlider.Value.ToString("F2");
        MoraVocisRatioValue.Text = MoraVocisRatioSlider.Value.ToString("F1");
        BlendValue.Text = BlendSlider.Value.ToString("F2");
    }

    private void Slider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        => UpdateValueLabels();

    protected override void Accept()
    {
        // Every accept path — OK, Space, and the corner ✓ (the base AcceptCommand) — lands here.
        var built = BuildParameters();
        SemiologicalRhythmAllocator.Parameters = built;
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
        _baseline = SemiologicalParameters.Default;
        CrotchetSlider.Value = ChantTempo.DefaultCrotchetMilliseconds;
        LoadFromParameters(_baseline);
    }

    private void PresetDefault_Click(object sender, RoutedEventArgs e) => ApplyPreset(SemiologicalParameters.Default);

    private void PresetExpressive_Click(object sender, RoutedEventArgs e) => ApplyPreset(SemiologicalParameters.Expressive);

    private void PresetPureCurrens_Click(object sender, RoutedEventArgs e) => ApplyPreset(SemiologicalParameters.PureCurrens);

    /// <summary>A preset replaces the baseline whole and leaves the crotchet alone.</summary>
    internal void ApplyPreset(SemiologicalParameters preset)
    {
        _baseline = preset;
        LoadFromParameters(_baseline);
    }

    private static void PersistToSettings(SemiologicalParameters p)
    {
        try
        {
            var store = new SharedSettingsStore();
            var settings = store.Load();
            settings.SemiologicalRhythm = p;
            store.Save(settings);
        }
        catch { }
    }

    private static void RestoreFromSettings()
    {
        try
        {
            if (new SharedSettingsStore().Load().SemiologicalRhythm is { } saved)
                SemiologicalRhythmAllocator.Parameters = saved;
        }
        catch { }
    }

    /// <summary>The chrome "?" opens this page's help.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("semiological-rhythm-tuning", this);
}
