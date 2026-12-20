using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls.ContrapuntalStyleSelector;

/// <summary>
/// The Configure Style drawer's content: the controls that refine the selected
/// style of the agent. First section (2026-07-07): DISSONANCE TREATMENT — the
/// dissonance method, the interval table it reads (ruling C149, 2026-11-20:
/// two values of the style, where one list of "judges" stood), plus the
/// treatment-group sliders from the modal rule catalogue (device licenses read
/// as cost-of-use; the rest as enforcement hardness). Settings apply live: the
/// window reads <see cref="SelectedMethodId"/>,
/// <see cref="SelectedIntervalTableId"/> and <see cref="MergeInto"/> at
/// Save/Compose time — no OK/Cancel.
///
/// The treatment sliders bite only under the GrammarParser; with the
/// SimpleLookup selected they gray (never hidden).
/// </summary>
public partial class StyleRefinementPanel : UserControl
{
    private static readonly SolidColorBrush LabelBrush = new(Color.FromRgb(0xB0, 0xB0, 0xB0));
    private static readonly SolidColorBrush DisabledBrush = new(Color.FromRgb(0x70, 0x70, 0x70));
    private static readonly SolidColorBrush ValueBrush = new(Colors.White);

    static StyleRefinementPanel()
    {
        LabelBrush.Freeze();
        DisabledBrush.Freeze();
        ValueBrush.Freeze();
    }

    /// <summary>Said on the card of a rule that the program does not apply yet.</summary>
    internal const string NotWired = "Not wired into the modal ruleset yet — shown as the target rule set.";

    private readonly Dictionary<string, ZySlider> _sliders = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBlock> _rowLabels = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TextBlock> _rowValues = new(StringComparer.Ordinal);

    // True while LoadFrom writes values into the controls, so programmatic
    // changes never count as the user touching the drawer.
    private bool _loading;

    /// <summary>
    /// Whether the user has changed anything here since the last agent load.
    /// Compose applies the drawer's values over a saved agent only when true,
    /// so typing a saved name without loading never clobbers that agent's
    /// stored refinement with the drawer's stale display.
    /// </summary>
    public bool Touched { get; private set; }

    /// <summary>
    /// Re-asserts <see cref="Touched"/> when the studio restores its retained
    /// session (user ruling 2026-07-09): a restored-but-unsaved edit is still a
    /// user edit — it must keep overriding a saved agent at Compose exactly as
    /// it did before the restart.
    /// </summary>
    public void MarkTouched() => Touched = true;

    // ── Realization manner (RULINGS C10-5/9/10/11, 2026-08-01) ──

    /// <summary>The manner combo's entries, in display order. "Fux (pedagogical)"
    /// is ruling C10-9's verbatim label; "Style approximation" is the working
    /// label for the other manner (C10-10 names its job, not its final text).
    /// The SPECIES under the Fux manner is per voice on each texture unit
    /// (C10-13) — this drawer carries only the manner.</summary>
    private static readonly (string Display, RealizationManner Manner)[] MannerEntries =
    {
        ("Style approximation", RealizationManner.StyleApproximation),
        ("Fux (pedagogical)", RealizationManner.Fux),
    };

    /// <summary>Raised whenever the picked manner changes — programmatically or
    /// by the user. The studio window forwards it to the texture panel, whose
    /// per-voice species rows are live only under the Fux manner.</summary>
    public event EventHandler? RealizationMannerChanged;

    /// <summary>Whether the picked manner is Fux (pedagogical) — what the
    /// texture panel's species rows key their enabled state on.</summary>
    public bool SelectedMannerIsFux =>
        MannerEntries[Math.Max(0, RealizationMannerCombo.SelectedIndex)].Manner
            == RealizationManner.Fux;

    /// <summary>
    /// Whether the user has changed the realization-manner section since the
    /// last agent load — its own flag, separate from <see cref="Touched"/>, so
    /// changing the manner never drags stale slider values onto a saved agent
    /// at Audit, and vice versa.
    /// </summary>
    public bool RealizationTouched { get; private set; }

    /// <summary>Re-asserts <see cref="RealizationTouched"/> on a studio-state
    /// restore, the same way <see cref="MarkTouched"/> serves the sliders.</summary>
    public void MarkRealizationTouched() => RealizationTouched = true;

    public StyleRefinementPanel()
    {
        InitializeComponent();

        // Guarded like LoadFrom: the SelectedItem assignment fires
        // SelectionChanged, which must not count as the user touching the drawer.
        _loading = true;
        try
        {
            MethodPicker.ItemsSource = DissonanceMethods.All;
            // The drawer opens on the GRAMMARPARSER — the method these sliders
            // belong to — so the section arrives editable (under the registry
            // default, the SimpleLookup, every row grays and the drawer looked
            // dead on arrival; user, 2026-07-08). The SimpleLookup remains
            // pickable, and loading an agent still mirrors that agent's method.
            MethodPicker.SelectedItem =
                DissonanceMethods.ById(GrammarParser.Id) ?? DissonanceMethods.Default;

            // The interval table: a value of the style (ruling C149). The drawer
            // opens on the Renaissance table, the one the GrammarParser read
            // here before the ruling.
            IntervalTablePicker.ItemsSource = IntervalTables.All;
            IntervalTablePicker.SelectedItem = IntervalTables.Default;

            // The manner opens on Style approximation — the committed option of
            // C10-5 and the D61 build's point ("time to move on to actual
            // styles", D67). A style with no researched fabric still realizes
            // as before under it, so nothing changes until a style that HAS one
            // is chosen.
            RealizationMannerCombo.ItemsSource = MannerEntries.Select(e => e.Display).ToList();
            RealizationMannerCombo.SelectedIndex = 0;

            BuildTreatmentRows();
            UpdateRowEnabledStates();
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>The picked manner as its stored enum name ("Fux" |
    /// "StyleApproximation") — what Save and Audit write onto the agent.</summary>
    public string SelectedRealizationMannerStored =>
        MannerEntries[Math.Max(0, RealizationMannerCombo.SelectedIndex)].Manner.ToString();

    /// <summary>
    /// Sets the manner combo from an agent's stored value (or a studio state's)
    /// and clears <see cref="RealizationTouched"/>. Null manner — every agent
    /// predating the field — shows the drawer's default manner.
    /// </summary>
    public void LoadRealization(string? storedManner)
    {
        _loading = true;
        try
        {
            var manner = RealizationMannerPolicy.ParseManner(storedManner)
                ?? RealizationManner.StyleApproximation;
            RealizationMannerCombo.SelectedIndex =
                Array.FindIndex(MannerEntries, e => e.Manner == manner);
        }
        finally
        {
            _loading = false;
            RealizationTouched = false;
        }
        RealizationMannerChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RealizationMannerCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading)
        {
            RealizationTouched = true;
            RealizationMannerChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>The dissonance method currently picked.</summary>
    public string SelectedMethodId =>
        (MethodPicker.SelectedItem as IDissonanceMethod)?.MethodId ?? DissonanceMethods.Default.MethodId;

    /// <summary>The interval table currently picked.</summary>
    public string SelectedIntervalTableId =>
        (IntervalTablePicker.SelectedItem as IntervalTable)?.Id ?? IntervalTables.Default.Id;

    /// <summary>
    /// Sets every control from an agent definition's stored values (absent weight
    /// keys show the engine default) and clears <see cref="Touched"/>. A method
    /// or table name this build does not know shows the default.
    /// </summary>
    public void LoadFrom(string methodId, string intervalTableId, IReadOnlyDictionary<string, double> weights)
    {
        _loading = true;
        try
        {
            MethodPicker.SelectedItem = DissonanceMethods.ById(methodId) ?? DissonanceMethods.Default;
            IntervalTablePicker.SelectedItem = IntervalTables.ById(intervalTableId) ?? IntervalTables.Default;
            foreach (var (ruleId, slider) in _sliders)
                slider.Value = weights.TryGetValue(ruleId, out double w) ? w : RuleWeights.DefaultWeight;
            UpdateRowEnabledStates();
        }
        finally
        {
            _loading = false;
            Touched = false;
        }
    }

    /// <summary>
    /// The baseline weight bag with this panel's section applied over it: every
    /// treatment-group key is replaced by its slider (values at the engine
    /// default are omitted — an absent key already means that value); keys from
    /// other groups pass through untouched.
    /// </summary>
    public IReadOnlyDictionary<string, double> MergeInto(IReadOnlyDictionary<string, double> baseline)
    {
        var merged = baseline
            .Where(kv => !_sliders.ContainsKey(kv.Key))
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        foreach (var (ruleId, slider) in _sliders)
        {
            if (slider.Value != RuleWeights.DefaultWeight)
                merged[ruleId] = slider.Value;
        }
        return merged;
    }

    /// <summary>
    /// This panel's section as DEVIATIONS from a style preset's baseline bag
    /// (2026-07-27 preset integration): each slider whose value differs from
    /// the baseline's value for that rule (absent key = the engine default) is
    /// recorded; everything else is omitted — the agent then stores only what
    /// the user changed, and a later correction to the preset reaches every
    /// agent that never deviated from it. Only this panel's rows can deviate;
    /// a baseline key without a slider (a non-treatment rule) is never listed.
    /// </summary>
    public IReadOnlyDictionary<string, double> DeviationsFrom(IReadOnlyDictionary<string, double> baseline)
    {
        var deviations = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var (ruleId, slider) in _sliders)
        {
            double baseValue = baseline.TryGetValue(ruleId, out double b) ? b : RuleWeights.DefaultWeight;
            if (slider.Value != baseValue)
                deviations[ruleId] = slider.Value;
        }
        return deviations;
    }

    // ───────────────────── Rows ─────────────────────

    private void BuildTreatmentRows()
    {
        foreach (var rule in ModalRuleCatalogue.InGroup(ModalRuleCatalogue.RuleGroup.DissonanceTreatment))
            TreatmentRulesPanel.Children.Add(MakeRuleRow(rule));
    }

    private Grid MakeRuleRow(ModalRuleCatalogue.CatalogueRule rule)
    {
        var row = new Grid { Margin = new Thickness(8, 0, 0, 5) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });

        // The label carries what the rule MEANS musically; the slider's plain
        // tooltip keeps the scale semantics (what the number does). D105
        // (2026-08-06): the musical descriptions all run past 12 words, so
        // the label takes the house help card — setting the text
        // also turns the plain tooltip off. The scale legends stay at or
        // under 12 words and remain plain tooltips.
        // C155 sixth amendment (2026-11-25): what a rule means is written once,
        // under its weight in the help page of the Style Library's values
        // (StyleValueMeanings), which the Style Library's cards read as well.
        // Its words can be edited on this card as on those (his order 2026-12-19).
        IReadOnlyList<HelpCardPart> RuleCard()
        {
            var parts = new List<HelpCardPart>
            {
                StyleValueMeanings.Current.OfRule(rule.RuleId) is { } meaning
                    ? StyleValueCardWords.Part(meaning)
                    : HelpCardPart.Made(rule.DisplayName),
            };
            if (!rule.Wired) parts.Add(HelpCardPart.Made(NotWired));
            return parts;
        }

        string scaleTip = !rule.Wired
            ? "Not wired into the ruleset yet — shown as the target rule set."
            : StyleValueMeanings.RuleWeightScale(rule.RuleId);

        var label = new TextBlock
        {
            Text = rule.DisplayName,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        HelpCard.SetTitle(label, rule.DisplayName);
        HelpCard.SetParts(label, RuleCard);
        HelpCard.SetSuppressionKey(label, "StyleRefinement.Rule." + rule.RuleId);
        Grid.SetColumn(label, 0);
        row.Children.Add(label);
        _rowLabels[rule.RuleId] = label;

        var slider = new ZySlider
        {
            Minimum = 0,
            Maximum = 100,
            Value = RuleWeights.DefaultWeight,
            VerticalAlignment = VerticalAlignment.Center,
            // Held clear of the label column on the left and the value readout
            // on the right (the thumb triangle also draws 4px past the rail ends).
            Margin = new Thickness(12, 0, 10, 0),
            ToolTip = scaleTip,
            Tag = rule, // enabled-state refresh reads Wired back off the row
        };
        // Grayed rows (unwired, or the SimpleLookup chosen) still explain themselves.
        ToolTipService.SetShowOnDisabled(slider, true);
        Grid.SetColumn(slider, 1);
        row.Children.Add(slider);
        _sliders[rule.RuleId] = slider;

        var valueText = new TextBlock
        {
            Text = FormatWeight(slider.Value),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };
        Grid.SetColumn(valueText, 2);
        row.Children.Add(valueText);
        _rowValues[rule.RuleId] = valueText;

        // Wired in code, so the XAML attached-event pitfall does not apply here.
        slider.ValueChanged += (_, e) =>
        {
            valueText.Text = FormatWeight(e.NewValue);
            if (!_loading) Touched = true;
        };
        return row;
    }

    private static string FormatWeight(double value) => value.ToString("0.#");

    /// <summary>
    /// The treatment sliders bite only under the GrammarParser: with the
    /// SimpleLookup selected every row grays (never hidden); unwired rows stay
    /// gray under either method. The interval table chosen does not gray them:
    /// the GrammarParser parses under every table.
    /// </summary>
    private void UpdateRowEnabledStates()
    {
        bool grammarParser = DissonanceMethods.ById(SelectedMethodId) is GrammarParser;

        foreach (var (ruleId, slider) in _sliders)
        {
            bool enabled = grammarParser && ((ModalRuleCatalogue.CatalogueRule)slider.Tag).Wired;
            slider.IsEnabled = enabled;
            _rowLabels[ruleId].Foreground = enabled ? LabelBrush : DisabledBrush;
            _rowValues[ruleId].Foreground = enabled ? ValueBrush : DisabledBrush;
        }
    }

    private void MethodPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateRowEnabledStates();
        if (!_loading) Touched = true;
    }

    private void IntervalTablePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) Touched = true;
    }
}
