using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Views.Controls;

/// <summary>
/// The suite/unit dynamics editing surface. Owns the velocity constraint envelope
/// (Min/Mid/Max in integer MIDI 0..127), the arsis/thesis and semiological strength
/// sliders, the phrase/pitch blend slider, a max-delta-between-notes constraint, and
/// the Defaults / @100 presets. Hosted in the Chant Suite Properties dialog's
/// "Dynamics" drop bar (suite mode) and in <see cref="Dialogs.DynamicsDialog"/>
/// (unit-override mode). Nothing is written until the host calls
/// <see cref="ApplyToNode"/>.
/// </summary>
public partial class DynamicsEditorControl : UserControl
{
    private ChantSuiteNode? _suite;
    private ChantUnitNode? _unit;  // null = suite-level mode; non-null = unit-level (override) mode
    private bool _syncing;

    // Snapshot of the effective dynamics values at initialization, used to decide
    // "did anything change" and (in unit mode) to detect which fields the user
    // actually touched.
    private int _initMin, _initMid, _initMax, _initMaxDelta;
    private double _initArsisThesis, _initSemiological, _initPitchContour;
    private bool _initArsisVariability;

    /// <summary>Raised whenever the user changes any value in the editor.</summary>
    public event EventHandler? ValuesChanged;

    public DynamicsEditorControl()
    {
        InitializeComponent();
    }

    /// <summary>Suite-level mode: <see cref="ApplyToNode"/> writes the suite's dynamics fields directly.</summary>
    public void InitializeForSuite(ChantSuiteNode suite) => Initialize(suite, null);

    /// <summary>
    /// Unit-level mode: displays effective values (override ?? suite). On apply, each
    /// field the user actually changed becomes an override on the unit; untouched
    /// fields keep their existing override state (so inherited stays inherited).
    /// </summary>
    public void InitializeForUnit(ChantUnitNode unit, ChantSuiteNode suite) => Initialize(suite, unit);

    private void Initialize(ChantSuiteNode suite, ChantUnitNode? unit)
    {
        _suite = suite ?? throw new ArgumentNullException(nameof(suite));
        _unit = unit;

        int effMin = unit?.IntensityMinOverride ?? suite.IntensityMin;
        int effMid = unit?.IntensityBaseOverride ?? suite.IntensityBase;
        int effMax = unit?.IntensityMaxOverride ?? suite.IntensityMax;
        int effMaxDelta = unit?.MaxDeltaBetweenNotesOverride ?? suite.MaxDeltaBetweenNotes;
        double effArsis = unit?.ArsisThesisStrengthOverride ?? suite.ArsisThesisStrength;
        double effSemiological = unit?.SemiologicalStrengthOverride ?? suite.SemiologicalStrength;
        double effPitch = unit?.PitchContourPercentOverride ?? suite.PitchContourPercent;
        bool effVar = unit?.ArsisThesisStrengthVariabilityByPhraseOverride ?? suite.ArsisThesisStrengthVariabilityByPhrase;

        _syncing = true;

        IntensityMinTextBox.Text = effMin.ToString(CultureInfo.InvariantCulture);
        IntensityBaseTextBox.Text = effMid.ToString(CultureInfo.InvariantCulture);
        IntensityMaxTextBox.Text = effMax.ToString(CultureInfo.InvariantCulture);
        IntensityMinDial.Value = effMin;
        IntensityBaseDial.Value = effMid;
        IntensityMaxDial.Value = effMax;

        ArsisThesisStrengthSlider.Value = effArsis;
        ArsisThesisStrengthValueText.Text = ((int)Math.Round(effArsis)).ToString(CultureInfo.InvariantCulture);
        SemiologicalStrengthSlider.Value = effSemiological;
        SemiologicalStrengthValueText.Text = ((int)Math.Round(effSemiological)).ToString(CultureInfo.InvariantCulture);
        ArsisThesisStrengthVariabilityByPhraseCheckBox.IsChecked = effVar;
        PitchContourSlider.Value = effPitch;
        PitchContourValueText.Text = ((int)Math.Round(effPitch)).ToString(CultureInfo.InvariantCulture);

        MaxDeltaTextBox.Text = effMaxDelta.ToString(CultureInfo.InvariantCulture);
        MaxDeltaDial.Value = effMaxDelta;

        _syncing = false;

        _initMin = effMin;
        _initMid = effMid;
        _initMax = effMax;
        _initMaxDelta = effMaxDelta;
        _initArsisThesis = effArsis;
        _initSemiological = effSemiological;
        _initPitchContour = effPitch;
        _initArsisVariability = effVar;
    }

    private static int ParseOrDefault(string s, int fallback)
    {
        if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
            return Math.Clamp(v, 0, 127);
        return fallback;
    }

    // Push a new value into both the textbox and the dial without re-entering
    // the change handlers.
    private void SetSynced(TextBox tb, ScrollWheelThumbDial dial, int value)
    {
        _syncing = true;
        tb.Text = value.ToString(CultureInfo.InvariantCulture);
        dial.Value = value;
        _syncing = false;
    }

    private enum IntensityField { Min, Mid, Max }

    // Strict ordering: Min < Mid < Max. Each control clamps itself so it does
    // not violate that relationship with the OTHER two values; Mid is never
    // pushed by edits to Min or Max — the offending edit gets clamped instead.
    private void EnforceConstraints(IntensityField changed)
    {
        if (_syncing || _suite == null) return;
        int min = ParseOrDefault(IntensityMinTextBox.Text, _suite.IntensityMin);
        int mid = ParseOrDefault(IntensityBaseTextBox.Text, _suite.IntensityBase);
        int max = ParseOrDefault(IntensityMaxTextBox.Text, _suite.IntensityMax);

        switch (changed)
        {
            case IntensityField.Min:
            {
                int upper = Math.Min(126, mid - 1);
                int clamped = Math.Clamp(min, 0, Math.Max(0, upper));
                if (clamped != min)
                    SetSynced(IntensityMinTextBox, IntensityMinDial, clamped);
                break;
            }
            case IntensityField.Max:
            {
                int lower = Math.Max(1, mid + 1);
                int clamped = Math.Clamp(max, Math.Min(127, lower), 127);
                if (clamped != max)
                    SetSynced(IntensityMaxTextBox, IntensityMaxDial, clamped);
                break;
            }
            case IntensityField.Mid:
            {
                int lo = min + 1;
                int hi = max - 1;
                if (lo > hi)
                {
                    // Min and Max are adjacent or inverted — no valid Mid. Park
                    // it at the midpoint so the UI stays consistent until the
                    // user widens the range.
                    lo = hi = Math.Clamp((min + max) / 2, 0, 127);
                }
                int clamped = Math.Clamp(mid, lo, hi);
                if (clamped != mid)
                    SetSynced(IntensityBaseTextBox, IntensityBaseDial, clamped);
                break;
            }
        }
    }

    private void RaiseValuesChanged()
    {
        if (!_syncing) ValuesChanged?.Invoke(this, EventArgs.Empty);
    }

    // ===== Velocity Constraints — text box <-> dial sync =====

    private void IntensityMinTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        if (int.TryParse(IntensityMinTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            _syncing = true;
            IntensityMinDial.Value = Math.Clamp(v, 0, 127);
            _syncing = false;
            EnforceConstraints(IntensityField.Min);
        }
        RaiseValuesChanged();
    }

    private void IntensityBaseTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        if (int.TryParse(IntensityBaseTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            _syncing = true;
            IntensityBaseDial.Value = Math.Clamp(v, 0, 127);
            _syncing = false;
            EnforceConstraints(IntensityField.Mid);
        }
        RaiseValuesChanged();
    }

    private void IntensityMaxTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        if (int.TryParse(IntensityMaxTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            _syncing = true;
            IntensityMaxDial.Value = Math.Clamp(v, 0, 127);
            _syncing = false;
            EnforceConstraints(IntensityField.Max);
        }
        RaiseValuesChanged();
    }

    private void IntensityMinTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suite == null) return;
        SetSynced(IntensityMinTextBox, IntensityMinDial, ParseOrDefault(IntensityMinTextBox.Text, _suite.IntensityMin));
        EnforceConstraints(IntensityField.Min);
        RaiseValuesChanged();
    }

    private void IntensityBaseTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suite == null) return;
        SetSynced(IntensityBaseTextBox, IntensityBaseDial, ParseOrDefault(IntensityBaseTextBox.Text, _suite.IntensityBase));
        EnforceConstraints(IntensityField.Mid);
        RaiseValuesChanged();
    }

    private void IntensityMaxTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suite == null) return;
        SetSynced(IntensityMaxTextBox, IntensityMaxDial, ParseOrDefault(IntensityMaxTextBox.Text, _suite.IntensityMax));
        EnforceConstraints(IntensityField.Max);
        RaiseValuesChanged();
    }

    private void IntensityMinDial_ValueChangedWhileActive(object? sender, EventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        IntensityMinTextBox.Text = ((int)Math.Round(IntensityMinDial.Value)).ToString(CultureInfo.InvariantCulture);
        _syncing = false;
        EnforceConstraints(IntensityField.Min);
        RaiseValuesChanged();
    }

    private void IntensityBaseDial_ValueChangedWhileActive(object? sender, EventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        IntensityBaseTextBox.Text = ((int)Math.Round(IntensityBaseDial.Value)).ToString(CultureInfo.InvariantCulture);
        _syncing = false;
        EnforceConstraints(IntensityField.Mid);
        RaiseValuesChanged();
    }

    private void IntensityMaxDial_ValueChangedWhileActive(object? sender, EventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        IntensityMaxTextBox.Text = ((int)Math.Round(IntensityMaxDial.Value)).ToString(CultureInfo.InvariantCulture);
        _syncing = false;
        EnforceConstraints(IntensityField.Max);
        RaiseValuesChanged();
    }

    // ===== Sliders =====

    private void ArsisThesisStrengthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing) return;
        ArsisThesisStrengthValueText.Text = ((int)Math.Round(e.NewValue)).ToString(CultureInfo.InvariantCulture);
        RaiseValuesChanged();
    }

    private void SemiologicalStrengthSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing) return;
        SemiologicalStrengthValueText.Text = ((int)Math.Round(e.NewValue)).ToString(CultureInfo.InvariantCulture);
        RaiseValuesChanged();
    }

    private void PitchContourSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing) return;
        PitchContourValueText.Text = ((int)Math.Round(e.NewValue)).ToString(CultureInfo.InvariantCulture);
        RaiseValuesChanged();
    }

    private void AnyToggle_Changed(object sender, RoutedEventArgs e) => RaiseValuesChanged();

    // ===== Max delta — textbox <-> dial sync =====

    private void MaxDeltaTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncing) return;
        if (int.TryParse(MaxDeltaTextBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v))
        {
            _syncing = true;
            MaxDeltaDial.Value = Math.Clamp(v, 0, 127);
            _syncing = false;
        }
        RaiseValuesChanged();
    }

    private void MaxDeltaTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suite == null) return;
        SetSynced(MaxDeltaTextBox, MaxDeltaDial, ParseOrDefault(MaxDeltaTextBox.Text, _suite.MaxDeltaBetweenNotes));
        RaiseValuesChanged();
    }

    private void MaxDeltaDial_ValueChangedWhileActive(object? sender, EventArgs e)
    {
        if (_syncing) return;
        _syncing = true;
        MaxDeltaTextBox.Text = ((int)Math.Round(MaxDeltaDial.Value)).ToString(CultureInfo.InvariantCulture);
        _syncing = false;
        RaiseValuesChanged();
    }

    // ===== Current-state summary =====

    /// <summary>
    /// True when the current editor values describe a flat (or near-flat) envelope
    /// with no arsis/thesis, no pitch-contour blend, and no inter-note delta — the
    /// @100-preset shape. Apply-time widening keeps Min &lt; Mid &lt; Max with a span
    /// of up to 2, so a span of 2 still counts as flat.
    /// </summary>
    public bool CurrentValuesAreFlat()
    {
        int min = ParseOrDefault(IntensityMinTextBox.Text, 0);
        int max = ParseOrDefault(IntensityMaxTextBox.Text, 127);
        return (max - min) <= 2
               && ArsisThesisStrengthSlider.Value == 0
               && PitchContourSlider.Value == 0
               && ParseOrDefault(MaxDeltaTextBox.Text, 0) == 0;
    }

    // ===== Apply =====

    /// <summary>
    /// Writes the edited values to the node given at initialization. Returns true when
    /// at least one dynamics field actually changed since initialization, so the caller
    /// can skip the velocity recompute on no-op applies.
    /// </summary>
    public bool ApplyToNode()
    {
        if (_suite == null) return false;

        int min = ParseOrDefault(IntensityMinTextBox.Text, _suite.IntensityMin);
        int max = ParseOrDefault(IntensityMaxTextBox.Text, _suite.IntensityMax);
        int mid = ParseOrDefault(IntensityBaseTextBox.Text, _suite.IntensityBase);

        // Strict ordering: Min < Mid < Max. Sort then squeeze Mid between them.
        if (min > max) (min, max) = (max, min);
        if (max - min < 2)
        {
            // Need at least one integer slot between Min and Max for Mid.
            if (max < 127) max = Math.Min(127, min + 2);
            else min = Math.Max(0, max - 2);
        }
        mid = Math.Clamp(mid, min + 1, max - 1);

        int maxDelta = ParseOrDefault(MaxDeltaTextBox.Text, _initMaxDelta);
        double arsis = ArsisThesisStrengthSlider.Value;
        double semiological = SemiologicalStrengthSlider.Value;
        bool arsisVar = ArsisThesisStrengthVariabilityByPhraseCheckBox.IsChecked == true;
        double pitch = PitchContourSlider.Value;

        if (_unit == null)
        {
            // Suite-level: write directly.
            _suite.IntensityMin = min;
            _suite.IntensityMax = max;
            _suite.IntensityBase = mid;
            _suite.ArsisThesisStrength = arsis;
            _suite.SemiologicalStrength = semiological;
            _suite.ArsisThesisStrengthVariabilityByPhrase = arsisVar;
            _suite.PitchContourPercent = pitch;
            _suite.MaxDeltaBetweenNotes = maxDelta;
        }
        else
        {
            // Unit-level: record an override only for fields the user actually
            // changed. Untouched fields keep their existing override state, so
            // an inherited field stays inherited unless the user edits it.
            if (min != _initMin) _unit.IntensityMinOverride = min;
            if (mid != _initMid) _unit.IntensityBaseOverride = mid;
            if (max != _initMax) _unit.IntensityMaxOverride = max;
            if (maxDelta != _initMaxDelta) _unit.MaxDeltaBetweenNotesOverride = maxDelta;
            if (arsis != _initArsisThesis) _unit.ArsisThesisStrengthOverride = arsis;
            if (semiological != _initSemiological) _unit.SemiologicalStrengthOverride = semiological;
            if (pitch != _initPitchContour) _unit.PitchContourPercentOverride = pitch;
            if (arsisVar != _initArsisVariability) _unit.ArsisThesisStrengthVariabilityByPhraseOverride = arsisVar;
        }

        bool hasChanges = min != _initMin
                       || mid != _initMid
                       || max != _initMax
                       || maxDelta != _initMaxDelta
                       || arsis != _initArsisThesis
                       || semiological != _initSemiological
                       || pitch != _initPitchContour
                       || arsisVar != _initArsisVariability;

        // Remember these as the last-used dynamics so they're restored for new
        // chants and across app restarts (the suite/unit node already keeps them
        // for this chant within the session).
        ChantDynamicsDefaults.Save(min, mid, max, arsis, semiological, pitch, maxDelta, arsisVar);

        return hasChanges;
    }

    // ===== Presets =====

    private void Defaults_Click(object sender, RoutedEventArgs e)
    {
        _syncing = true;
        IntensityMinTextBox.Text = ChantDynamicsDefaults.FactoryMin.ToString(CultureInfo.InvariantCulture);
        IntensityMinDial.Value = ChantDynamicsDefaults.FactoryMin;
        IntensityBaseTextBox.Text = ChantDynamicsDefaults.FactoryBase.ToString(CultureInfo.InvariantCulture);
        IntensityBaseDial.Value = ChantDynamicsDefaults.FactoryBase;
        IntensityMaxTextBox.Text = ChantDynamicsDefaults.FactoryMax.ToString(CultureInfo.InvariantCulture);
        IntensityMaxDial.Value = ChantDynamicsDefaults.FactoryMax;

        ArsisThesisStrengthSlider.Value = ChantDynamicsDefaults.FactoryArsisThesis;
        ArsisThesisStrengthValueText.Text = ((int)Math.Round(ChantDynamicsDefaults.FactoryArsisThesis)).ToString(CultureInfo.InvariantCulture);
        SemiologicalStrengthSlider.Value = ChantDynamicsDefaults.FactorySemiological;
        SemiologicalStrengthValueText.Text = ((int)Math.Round(ChantDynamicsDefaults.FactorySemiological)).ToString(CultureInfo.InvariantCulture);
        ArsisThesisStrengthVariabilityByPhraseCheckBox.IsChecked = ChantDynamicsDefaults.FactoryVariabilityByPhrase;
        PitchContourSlider.Value = ChantDynamicsDefaults.FactoryPitchContour;
        PitchContourValueText.Text = ((int)Math.Round(ChantDynamicsDefaults.FactoryPitchContour)).ToString(CultureInfo.InvariantCulture);

        MaxDeltaTextBox.Text = ChantDynamicsDefaults.FactoryMaxDelta.ToString(CultureInfo.InvariantCulture);
        MaxDeltaDial.Value = ChantDynamicsDefaults.FactoryMaxDelta;
        _syncing = false;
        ValuesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void At100_Click(object sender, RoutedEventArgs e)
    {
        _syncing = true;
        IntensityMinTextBox.Text = "100";
        IntensityMinDial.Value = 100;
        IntensityBaseTextBox.Text = "100";
        IntensityBaseDial.Value = 100;
        IntensityMaxTextBox.Text = "100";
        IntensityMaxDial.Value = 100;

        ArsisThesisStrengthSlider.Value = 0;
        ArsisThesisStrengthValueText.Text = "0";
        SemiologicalStrengthSlider.Value = 0;
        SemiologicalStrengthValueText.Text = "0";
        ArsisThesisStrengthVariabilityByPhraseCheckBox.IsChecked = false;

        PitchContourSlider.Value = 0;
        PitchContourValueText.Text = "0";

        MaxDeltaTextBox.Text = "0";
        MaxDeltaDial.Value = 0;
        _syncing = false;
        ValuesChanged?.Invoke(this, EventArgs.Empty);
    }
}
