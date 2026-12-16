using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// DialogLite editor for <see cref="DissonanceProfile"/>s — the configurable resource behind
/// the harmonic analyzer. Three stacked <see cref="DropdownBar"/>s hold the parameter groups:
/// interval dissonance weights; octave-spread damping + register slope; root-finder
/// parameters (analytic bias, enharmonic thirds, root-assertion ranking). Profiles are
/// stored via <see cref="DissonanceProfileManager"/> and the active one drives all analysis.
/// OK saves the selected profile (and applies it if Active); Cancel discards control edits
/// (Create/Delete act immediately). Slider rows are generated in code (ZySlider standard).
/// </summary>
public partial class DissonanceProfileDialog : DialogLiteWindow
{
    private static readonly string[] IntervalNames =
    {
        "Unison", "Minor 2nd", "Major 2nd", "Minor 3rd", "Major 3rd", "Perfect 4th",
        "Tritone", "Perfect 5th", "Minor 6th", "Major 6th", "Minor 7th", "Major 7th",
    };
    private static readonly string[] SpreadNames =
    {
        "Within one octave", "1 octave apart", "2 octaves apart", "3 octaves apart",
        "4 octaves apart", "5 octaves apart", "6 octaves apart",
    };

    private const double DrawerContentWidth = 444; // DropdownBar centers its drawer content,
                                                   // so panels carry an explicit width

    private readonly ZySlider[] _weightSliders = new ZySlider[12];
    private readonly TextBlock[] _weightReadouts = new TextBlock[12];
    private readonly ZySlider[] _spreadSliders = new ZySlider[7];
    private readonly TextBlock[] _spreadReadouts = new TextBlock[7];
    private readonly ZySlider[] _rankSliders = new ZySlider[12];
    private readonly TextBlock[] _rankReadouts = new TextBlock[12];
    private ZySlider _slopeSlider = null!;
    private TextBlock _slopeReadout = null!;
    private ComboBox MaxConsonantCombo = null!;
    private ComboBox BiasCombo = null!;
    private CheckBox EnharmonicCheck = null!;
    private Grid SlopeRowGrid = null!;

    private bool _loadingProfile; // suppresses readout churn while a profile loads

    public DissonanceProfileDialog()
    {
        InitializeComponent();

        HelpButtonToolTipText =
            "Edits the harmonic analyzer's tunable tables, grouped into three drop-down " +
            "bars: interval dissonance weights (the Turbulence model's core table), octave " +
            "spread and register slope, and the root finder's parameters. Profiles are " +
            "named and stored; the Active profile is the one all analysis uses. The " +
            "Default profile keeps the original tested values and cannot be deleted.";

        WeightsBar.DrawerContent = BuildWeightsDrawer();
        SpreadBar.DrawerContent = BuildSpreadDrawer();
        RootBar.DrawerContent = BuildRootFinderDrawer();

        RefreshProfileList(DissonanceProfileManager.Instance.ActiveProfileName);
    }

    // ------------------------------------------------------------------ drawer panels

    private static TextBlock GreyLabel(string text, string? toolTip = null) => new()
    {
        Text = text,
        Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0)),
        VerticalAlignment = VerticalAlignment.Center,
        Margin = new Thickness(0, 0, 8, 0),
        ToolTip = toolTip,
    };

    private UIElement BuildWeightsDrawer()
    {
        var panel = new StackPanel { Width = DrawerContentWidth, Margin = new Thickness(0, 6, 0, 6) };

        var weightsGrid = new Grid();
        BuildSliderRows(weightsGrid, _weightSliders, _weightReadouts, IntervalNames,
            minimum: 0, maximum: 12, tick: 0.1, format: "F1");
        ElementExplanation.SetLabel(weightsGrid, "Interval weight sliders");
        ElementExplanation.SetText(weightsGrid,
            "One slider per interval class, unison through major seventh: how dissonant that " +
            "interval is, 0 (perfectly consonant) to 12. This is the Turbulence model's core " +
            "table; the number at the right is the slider's current value.");
        panel.Children.Add(weightsGrid);

        var maxRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        maxRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        maxRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var maxLabel = GreyLabel("Most dissonant interval still counted consonant");
        Grid.SetColumn(maxLabel, 0);
        maxRow.Children.Add(maxLabel);
        MaxConsonantCombo = new ComboBox { Width = 120, HorizontalAlignment = HorizontalAlignment.Left, Tag = "Interactive" };
        ElementExplanation.SetLabel(MaxConsonantCombo, "Most dissonant interval still counted consonant");
        ElementExplanation.SetText(MaxConsonantCombo,
            "Sets the consonance threshold: the chosen interval's dissonance weight becomes " +
            "the boundary value, and dissonance at or below it counts as consonant.");
        foreach (var name in IntervalNames)
            MaxConsonantCombo.Items.Add(name);
        Grid.SetColumn(MaxConsonantCombo, 1);
        maxRow.Children.Add(MaxConsonantCombo);
        panel.Children.Add(maxRow);

        return panel;
    }

    private UIElement BuildSpreadDrawer()
    {
        var panel = new StackPanel { Width = DrawerContentWidth, Margin = new Thickness(0, 6, 0, 6) };

        var spreadGrid = new Grid();
        BuildSliderRows(spreadGrid, _spreadSliders, _spreadReadouts, SpreadNames,
            minimum: 0, maximum: 1, tick: 0.01, format: "F2");
        ElementExplanation.SetLabel(spreadGrid, "Octave spread sliders");
        ElementExplanation.SetText(spreadGrid,
            "One slider per octave separation, within-one-octave through six octaves apart: " +
            "the damping factor (0–1) applied to an interval's dissonance when its two notes " +
            "lie that far apart.");
        panel.Children.Add(spreadGrid);

        SlopeRowGrid = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        BuildSlopeRow();
        ElementExplanation.SetLabel(SlopeRowGrid, "Register slope");
        ElementExplanation.SetText(SlopeRowGrid,
            "Register tilt of the whole model. 1.0 treats all registers alike (the tested " +
            "default); larger values reduce turbulence higher on the keyboard. Values below 1 " +
            "are not offered — they make the scaling formula blow up mid-register.");
        panel.Children.Add(SlopeRowGrid);

        return panel;
    }

    private UIElement BuildRootFinderDrawer()
    {
        var panel = new StackPanel { Width = DrawerContentWidth, Margin = new Thickness(0, 6, 0, 6) };

        var biasRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        biasRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        biasRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var biasLabel = GreyLabel("Analytic bias",
            "Steers ambiguous-tritone placement and root resolution. Only Triadic is fully " +
            "implemented; the others fall back to near-Triadic behavior.");
        Grid.SetColumn(biasLabel, 0);
        biasRow.Children.Add(biasLabel);
        BiasCombo = new ComboBox { Width = 120, HorizontalAlignment = HorizontalAlignment.Left, Tag = "Interactive" };
        ElementExplanation.SetLabel(BiasCombo, "Analytic bias");
        ElementExplanation.SetText(BiasCombo,
            "Steers ambiguous-tritone placement and root resolution. Only Triadic is fully " +
            "implemented; the others fall back to near-Triadic behavior.");
        foreach (var bias in new[]
                 {
                     HarmonicAnalyzer.PreferedAnalysis.Triadic,
                     HarmonicAnalyzer.PreferedAnalysis.Tonal,
                     HarmonicAnalyzer.PreferedAnalysis.Modal,
                     HarmonicAnalyzer.PreferedAnalysis.Chromatic,
                 })
            BiasCombo.Items.Add(bias);
        Grid.SetColumn(BiasCombo, 1);
        biasRow.Children.Add(BiasCombo);
        panel.Children.Add(biasRow);

        EnharmonicCheck = new CheckBox
        {
            Content = "Force enharmonic thirds",
            Foreground = Brushes.White,
            Margin = new Thickness(0, 0, 0, 8),
            ToolTip = "Respell stacked thirds enharmonically (the original app forced this on).",
        };
        ElementExplanation.SetLabel(EnharmonicCheck, "Force enharmonic thirds");
        ElementExplanation.SetText(EnharmonicCheck,
            "Respell stacked thirds enharmonically during root finding (the original app forced this on).");
        panel.Children.Add(EnharmonicCheck);

        var rankLabel = GreyLabel("Root-assertion ranking (lower = asserts a root more strongly)");
        rankLabel.Margin = new Thickness(0, 0, 0, 4);
        panel.Children.Add(rankLabel);

        var rankGrid = new Grid();
        BuildSliderRows(rankGrid, _rankSliders, _rankReadouts, IntervalNames,
            minimum: 0, maximum: 12, tick: 0.1, format: "F1");
        ElementExplanation.SetLabel(rankGrid, "Root-assertion ranking sliders");
        ElementExplanation.SetText(rankGrid,
            "One slider per interval class: its rank in root detection, Hindemith-style — " +
            "a LOWER value asserts a root more strongly.");
        panel.Children.Add(rankGrid);

        return panel;
    }

    // ------------------------------------------------------------------ row generation

    private void BuildSliderRows(Grid host, ZySlider[] sliders, TextBlock[] readouts,
        string[] names, double minimum, double maximum, double tick, string format)
    {
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });

        for (int i = 0; i < names.Length; i++)
        {
            host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var label = new TextBlock
            {
                Text = names[i],
                Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 8, 2),
            };
            Grid.SetRow(label, i);
            Grid.SetColumn(label, 0);
            host.Children.Add(label);

            var slider = new ZySlider
            {
                Minimum = minimum,
                Maximum = maximum,
                TickFrequency = tick,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 8, 2),
                Tag = "Interactive",
            };
            Grid.SetRow(slider, i);
            Grid.SetColumn(slider, 1);
            host.Children.Add(slider);

            var readout = new TextBlock
            {
                Foreground = Brushes.White,
                FontFamily = new FontFamily("Consolas"),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right,
            };
            Grid.SetRow(readout, i);
            Grid.SetColumn(readout, 2);
            host.Children.Add(readout);

            var localReadout = readout;
            slider.ValueChanged += (_, e) => localReadout.Text = e.NewValue.ToString(format);

            sliders[i] = slider;
            readouts[i] = readout;
        }
    }

    private void BuildSlopeRow()
    {
        var host = SlopeRowGrid;
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        host.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(38) });
        host.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var label = new TextBlock
        {
            Text = "Register slope",
            Foreground = new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0)),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 2, 8, 2),
            ToolTip = "Register tilt of the whole model. 1.0 treats all registers alike (the " +
                      "tested default); larger values reduce turbulence higher on the keyboard. " +
                      "Values below 1 are not offered — they make the scaling formula blow up " +
                      "mid-register.",
        };
        Grid.SetColumn(label, 0);
        host.Children.Add(label);

        _slopeSlider = new ZySlider
        {
            Minimum = 1.0,
            Maximum = 3.0,
            TickFrequency = 0.05,
            IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 2, 8, 2),
            Tag = "Interactive",
        };
        Grid.SetColumn(_slopeSlider, 1);
        host.Children.Add(_slopeSlider);

        _slopeReadout = new TextBlock
        {
            Foreground = Brushes.White,
            FontFamily = new FontFamily("Consolas"),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        Grid.SetColumn(_slopeReadout, 2);
        host.Children.Add(_slopeReadout);

        _slopeSlider.ValueChanged += (_, e) => _slopeReadout.Text = e.NewValue.ToString("F2");
    }

    // ------------------------------------------------------------------ profile plumbing

    private void RefreshProfileList(string selectName)
    {
        _loadingProfile = true;
        ProfileCombo.Items.Clear();
        foreach (var name in DissonanceProfileManager.Instance.ProfileNames)
            ProfileCombo.Items.Add(name);
        _loadingProfile = false;

        ProfileCombo.SelectedItem = ProfileCombo.Items.Contains(selectName)
            ? selectName
            : DissonanceProfile.DefaultName;
    }

    private void LoadProfileIntoControls(DissonanceProfile profile)
    {
        _loadingProfile = true;
        for (int i = 0; i < 12; i++)
            _weightSliders[i].Value = profile.IntervalTurbulence[i];
        for (int i = 0; i < 7; i++)
            _spreadSliders[i].Value = profile.OctaveSpreadScalingFactors[i];
        for (int i = 0; i < 12; i++)
            _rankSliders[i].Value = profile.RootIntervalRanking[i];
        _slopeSlider.Value = Math.Max(_slopeSlider.Minimum, Math.Min(_slopeSlider.Maximum, profile.TurbulenceScalingSlope));
        MaxConsonantCombo.SelectedIndex = profile.MaxConsonantIntervalIndex;
        BiasCombo.SelectedItem = profile.AnalyticBias;
        EnharmonicCheck.IsChecked = profile.ForceEnharmonicThirds;
        ActiveCheck.IsChecked = profile.Name == DissonanceProfileManager.Instance.ActiveProfileName;

        // Ensure readouts reflect values even when a slider's Value didn't change.
        for (int i = 0; i < 12; i++) _weightReadouts[i].Text = _weightSliders[i].Value.ToString("F1");
        for (int i = 0; i < 7; i++) _spreadReadouts[i].Text = _spreadSliders[i].Value.ToString("F2");
        for (int i = 0; i < 12; i++) _rankReadouts[i].Text = _rankSliders[i].Value.ToString("F1");
        _slopeReadout.Text = _slopeSlider.Value.ToString("F2");
        _loadingProfile = false;
    }

    private DissonanceProfile CollectProfileFromControls(string name)
    {
        var profile = new DissonanceProfile { Name = name };
        for (int i = 0; i < 12; i++)
            profile.IntervalTurbulence[i] = _weightSliders[i].Value;
        for (int i = 0; i < 7; i++)
            profile.OctaveSpreadScalingFactors[i] = _spreadSliders[i].Value;
        for (int i = 0; i < 12; i++)
            profile.RootIntervalRanking[i] = _rankSliders[i].Value;
        profile.TurbulenceScalingSlope = _slopeSlider.Value;
        profile.MaxConsonantIntervalIndex = Math.Max(0, MaxConsonantCombo.SelectedIndex);
        profile.AnalyticBias = BiasCombo.SelectedItem is HarmonicAnalyzer.PreferedAnalysis bias
            ? bias
            : HarmonicAnalyzer.PreferedAnalysis.Triadic;
        profile.ForceEnharmonicThirds = EnharmonicCheck.IsChecked == true;
        return profile;
    }

    private string? SelectedProfileName => ProfileCombo.SelectedItem as string;

    // ------------------------------------------------------------------ event handlers

    private void ProfileCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile) return;
        var name = SelectedProfileName;
        if (name == null) return;
        var profile = DissonanceProfileManager.Instance.GetProfile(name);
        if (profile != null)
            LoadProfileIntoControls(profile);
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        var name = NewNameBox.Text.Trim();
        if (name.Length == 0)
        {
            NewNameBox.Text = "";
            NewNameBox.ToolTip = "Type a name first.";
            return;
        }
        if (DissonanceProfileManager.Instance.GetProfile(name) != null)
        {
            NewNameBox.ToolTip = $"A profile named '{name}' already exists.";
            return;
        }
        DissonanceProfileManager.Instance.SaveProfile(CollectProfileFromControls(name));
        NewNameBox.Text = "";
        RefreshProfileList(name);
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        var name = SelectedProfileName;
        if (name == null) return;
        if (!DissonanceProfileManager.Instance.RemoveProfile(name))
            return; // Default is not deletable
        RefreshProfileList(DissonanceProfileManager.Instance.ActiveProfileName);
    }

    private void OK_Click(object sender, RoutedEventArgs e) => Accept();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Cancel();

    protected override void Accept()
    {
        var name = SelectedProfileName;
        if (name != null)
        {
            var manager = DissonanceProfileManager.Instance;
            manager.SaveProfile(CollectProfileFromControls(name));
            if (ActiveCheck.IsChecked == true && manager.ActiveProfileName != name)
                manager.SetActiveProfile(name);
        }
        base.Accept();
    }

    /// <summary>The chrome "?" opens this dialog's help page.</summary>
    protected override void OnHelpRequested() =>
        Zylafaun.Views.Help.HelpService.Show("dissonance-profiles", this);
}
