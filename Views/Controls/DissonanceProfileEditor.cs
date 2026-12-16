using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Zylafaun.Services.Analysis.Harmony;
using Zylafaun.Views.Help;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Builds and drives the four parameter-editing drawers of a Harmonic Analyzer
    /// evaluator (ruling D21): interval dissonance weights (+ the max-consonant threshold),
    /// octave-spread damping + register slope, the root finder (analytic bias, enharmonic
    /// thirds, and the per-interval root-assertion ranking), and the resonance table
    /// (ruling D24: departure from the root's overtone series per interval above the root).
    /// It owns the generated <see cref="ZySlider"/>/combo/check controls and moves values in
    /// and out of a <see cref="DissonanceProfile"/> via <see cref="LoadProfile"/> and
    /// <see cref="CollectInto"/>. The host (the analyzer studio; formerly
    /// DissonanceProfileDialog) sets each <see cref="DropdownBar"/>'s DrawerContent from the
    /// four Build methods. Slider rows are generated in code (ZySlider standard).
    /// </summary>
    public sealed class DissonanceProfileEditor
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

        private readonly double _drawerContentWidth;

        private readonly ZySlider[] _weightSliders = new ZySlider[12];
        private readonly TextBlock[] _weightReadouts = new TextBlock[12];
        private readonly ZySlider[] _spreadSliders = new ZySlider[7];
        private readonly TextBlock[] _spreadReadouts = new TextBlock[7];
        private readonly ZySlider[] _dyadFloorSliders = new ZySlider[2]; // 0 = floor, 1 = slope
        private readonly TextBlock[] _dyadFloorReadouts = new TextBlock[2];
        private readonly ZySlider[] _rankSliders = new ZySlider[12];
        private readonly TextBlock[] _rankReadouts = new TextBlock[12];
        private readonly ZySlider[] _resonanceSliders = new ZySlider[12];
        private readonly TextBlock[] _resonanceReadouts = new TextBlock[12];
        private ZySlider _slopeSlider = null!;
        private TextBlock _slopeReadout = null!;
        private ComboBox _maxConsonantCombo = null!;
        private ComboBox _biasCombo = null!;
        private ComboBox _rootMethodCombo = null!;
        private ComboBox _contextCombo = null!;
        private CheckBox _enharmonicCheck = null!;
        private CheckBox _stackedPairReadingCheck = null!;
        private Grid _slopeRowGrid = null!;

        private bool _loading; // suppresses readout churn while a profile loads

        public DissonanceProfileEditor(double drawerContentWidth = 444)
        {
            _drawerContentWidth = drawerContentWidth;
        }

        /// <summary>The analytic bias the user has chosen (read while analyzing).</summary>
        public HarmonicAnalyzer.PreferedAnalysis SelectedBias =>
            _biasCombo?.SelectedItem is HarmonicAnalyzer.PreferedAnalysis b
                ? b : HarmonicAnalyzer.PreferedAnalysis.Triadic;

        /// <summary>Whether "force enharmonic thirds" is checked (read while analyzing).</summary>
        public bool ForceEnharmonicThirds => _enharmonicCheck?.IsChecked == true;

        /// <summary>Raised whenever any editable parameter changes (host re-analyzes live).</summary>
        public event EventHandler? ParametersChanged;

        private void RaiseChanged()
        {
            if (!_loading) ParametersChanged?.Invoke(this, EventArgs.Empty);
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

        public UIElement BuildWeightsDrawer()
        {
            var panel = new StackPanel { Width = _drawerContentWidth, Margin = new Thickness(0, 6, 0, 6) };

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
            _maxConsonantCombo = MakeCombo();
            ElementExplanation.SetLabel(_maxConsonantCombo, "Most dissonant interval still counted consonant");
            ElementExplanation.SetText(_maxConsonantCombo,
                "Sets the consonance threshold: the chosen interval's dissonance weight becomes " +
                "the boundary value, and dissonance at or below it counts as consonant.");
            foreach (var name in IntervalNames)
                _maxConsonantCombo.Items.Add(name);
            _maxConsonantCombo.SelectionChanged += (_, _) => RaiseChanged();
            Grid.SetColumn(_maxConsonantCombo, 1);
            maxRow.Children.Add(_maxConsonantCombo);
            panel.Children.Add(maxRow);

            return panel;
        }

        public UIElement BuildSpreadDrawer()
        {
            var panel = new StackPanel { Width = _drawerContentWidth, Margin = new Thickness(0, 6, 0, 6) };

            _stackedPairReadingCheck = new CheckBox
            {
                Content = "Stacked pair reading",
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 8),
                ToolTip = "Checked: every note pair's interval class is read from the chord " +
                          "stacked in close position over the lowest sounding pitch class, so " +
                          "spacing and octave doublings cannot change a consonant relation, and " +
                          "a dissonant pair is measured at its closest sounding clash. " +
                          "Unchecked: the original reading — pairs measured at their sounding " +
                          "registers, so spacing and doublings move the total.",
            };
            ElementExplanation.SetLabel(_stackedPairReadingCheck, "Stacked pair reading");
            ElementExplanation.SetText(_stackedPairReadingCheck,
                "Checked: pair interval classes come from the chord stacked in close position " +
                "over the lowest sounding pitch class (spacing and octave doublings cannot move " +
                "a consonant relation; a dissonant pair is measured at its closest sounding " +
                "clash). Unchecked: the original sounding-registers reading.");
            _stackedPairReadingCheck.Checked += (_, _) => RaiseChanged();
            _stackedPairReadingCheck.Unchecked += (_, _) => RaiseChanged();
            panel.Children.Add(_stackedPairReadingCheck);

            // Ruling D50.2 — the dissonant-dyad floor's two parameters. Active only
            // under the stacked pair reading.
            var dyadGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            BuildSliderRows(dyadGrid, _dyadFloorSliders, _dyadFloorReadouts,
                new[] { "Dissonant dyad floor", "Dissonant dyad slope" },
                minimum: 0, maximum: 15, tick: 0.1, format: "F1");
            _dyadFloorSliders[1].Maximum = 3; // the slope's own range
            _dyadFloorSliders[1].TickFrequency = 0.05;
            ElementExplanation.SetLabel(dyadGrid, "Dissonant dyad floor and slope");
            ElementExplanation.SetText(dyadGrid,
                "A two-note chord whose interval is dissonant measures floor + slope × its " +
                "interval value, so no dissonant two-note chord rates below the floor while " +
                "spreading still softens it. Only active with the stacked pair reading on; " +
                "consonant two-note chords and larger chords are untouched.");
            panel.Children.Add(dyadGrid);

            var spreadGrid = new Grid();
            BuildSliderRows(spreadGrid, _spreadSliders, _spreadReadouts, SpreadNames,
                minimum: 0, maximum: 1, tick: 0.01, format: "F2");
            ElementExplanation.SetLabel(spreadGrid, "Octave spread sliders");
            ElementExplanation.SetText(spreadGrid,
                "One slider per octave separation, within-one-octave through six octaves apart: " +
                "the damping factor (0-1) applied to an interval's dissonance when its two notes " +
                "lie that far apart.");
            panel.Children.Add(spreadGrid);

            _slopeRowGrid = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            BuildSlopeRow();
            ElementExplanation.SetLabel(_slopeRowGrid, "Register slope");
            ElementExplanation.SetText(_slopeRowGrid,
                "Register tilt of the whole model. 1.0 treats all registers alike (the tested " +
                "default); larger values reduce turbulence higher on the keyboard. Values below 1 " +
                "are not offered - they make the scaling formula blow up mid-register.");
            panel.Children.Add(_slopeRowGrid);

            return panel;
        }

        public UIElement BuildRootFinderDrawer()
        {
            var panel = new StackPanel { Width = _drawerContentWidth, Margin = new Thickness(0, 6, 0, 6) };

            // Ruling D101 (2026-08-04): which root finder answers for the
            // selected root — Hindemith by default, switchable here.
            var methodRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            methodRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            methodRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var methodLabel = GreyLabel("Root method",
                "Which of the analyzer's two root finders answers for the selected root. " +
                "Hindemith — the root of the sonority's strongest interval by the ranking " +
                "sliders below — is the default (ruling D101).");
            Grid.SetColumn(methodLabel, 0);
            methodRow.Children.Add(methodLabel);
            _rootMethodCombo = MakeCombo();
            ElementExplanation.SetLabel(_rootMethodCombo, "Root method");
            ElementExplanation.SetText(_rootMethodCombo,
                "Which root finder answers for the selected root, and so for the root-position " +
                "display and the Resonance part of the tension. Hindemith: the root of the " +
                "sonority's strongest interval by the ranking sliders (the default). " +
                "StackedThirds: the root of the best rectified stack of thirds. " +
                "FewestForeignTones: whichever of the two readings carries fewer tones foreign " +
                "to its stack (the pre-D101 arbitration).");
            _rootMethodCombo.ToolTip =
                "Acts on the evaluator being edited in this studio, and on every analysis run " +
                "with it — the selected root, the root-position display, and the Resonance part " +
                "of the tension all follow the chosen finder. Hindemith (the default, ruling " +
                "D101): the root of the sonority's strongest interval by the ranking sliders " +
                "below. StackedThirds: the root of the best rectified stack of thirds. " +
                "FewestForeignTones: whichever reading carries fewer foreign tones — the old " +
                "arbitration. Takes effect on the next analysis; Save stores it with the evaluator";
            foreach (var method in new[]
                     {
                         RootMethodPreference.Hindemith,
                         RootMethodPreference.StackedThirds,
                         RootMethodPreference.FewestForeignTones,
                     })
                _rootMethodCombo.Items.Add(method);
            _rootMethodCombo.SelectionChanged += (_, _) => RaiseChanged();
            Grid.SetColumn(_rootMethodCombo, 1);
            methodRow.Children.Add(_rootMethodCombo);
            panel.Children.Add(methodRow);

            // ISS-240 (his order 2026-10-14): Hindemith applied to tonality or to
            // non-tonal systems.
            var contextRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            contextRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            contextRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            const string contextText =
                "Hindemith applied to tonality or to non-tonal systems. Tonal (the default): " +
                "a tritone's resolution into the next sonority is read, and a diminished chord " +
                "whose tritone resolves roots on its leading tone - fully when both tones step " +
                "a half step within their own parts, partly when the arrivals come in other " +
                "parts or the two parts move contrary to a consonance. NonTonal: every " +
                "sonority is read alone by Hindemith's interval rule.";
            var contextLabel = GreyLabel("Hindemith context", contextText);
            Grid.SetColumn(contextLabel, 0);
            contextRow.Children.Add(contextLabel);
            _contextCombo = MakeCombo();
            ElementExplanation.SetLabel(_contextCombo, "Hindemith context");
            ElementExplanation.SetText(_contextCombo, contextText);
            _contextCombo.ToolTip = contextText + " Takes effect on the next analysis; Save stores it with the evaluator";
            _contextCombo.Items.Add(HindemithContext.Tonal);
            _contextCombo.Items.Add(HindemithContext.NonTonal);
            _contextCombo.SelectionChanged += (_, _) => RaiseChanged();
            Grid.SetColumn(_contextCombo, 1);
            contextRow.Children.Add(_contextCombo);
            panel.Children.Add(contextRow);

            var biasRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            biasRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
            biasRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var biasLabel = GreyLabel("Analytic bias",
                "Steers ambiguous-tritone placement and root resolution. Only Triadic is fully " +
                "implemented; the others fall back to near-Triadic behavior.");
            Grid.SetColumn(biasLabel, 0);
            biasRow.Children.Add(biasLabel);
            _biasCombo = MakeCombo();
            ElementExplanation.SetLabel(_biasCombo, "Analytic bias");
            ElementExplanation.SetText(_biasCombo,
                "Steers ambiguous-tritone placement and root resolution. Only Triadic is fully " +
                "implemented; the others fall back to near-Triadic behavior.");
            foreach (var bias in new[]
                     {
                         HarmonicAnalyzer.PreferedAnalysis.Triadic,
                         HarmonicAnalyzer.PreferedAnalysis.Tonal,
                         HarmonicAnalyzer.PreferedAnalysis.Modal,
                         HarmonicAnalyzer.PreferedAnalysis.Chromatic,
                     })
                _biasCombo.Items.Add(bias);
            _biasCombo.SelectionChanged += (_, _) => RaiseChanged();
            Grid.SetColumn(_biasCombo, 1);
            biasRow.Children.Add(_biasCombo);
            panel.Children.Add(biasRow);

            _enharmonicCheck = new CheckBox
            {
                Content = "Force enharmonic thirds",
                Foreground = Brushes.White,
                Margin = new Thickness(0, 0, 0, 8),
                ToolTip = "Respell stacked thirds enharmonically (the original app forced this on).",
            };
            ElementExplanation.SetLabel(_enharmonicCheck, "Force enharmonic thirds");
            ElementExplanation.SetText(_enharmonicCheck,
                "Respell stacked thirds enharmonically during root finding (the original app forced this on).");
            _enharmonicCheck.Checked += (_, _) => RaiseChanged();
            _enharmonicCheck.Unchecked += (_, _) => RaiseChanged();
            panel.Children.Add(_enharmonicCheck);

            var rankLabel = GreyLabel("Root-assertion ranking (lower = asserts a root more strongly)");
            rankLabel.Margin = new Thickness(0, 0, 0, 4);
            panel.Children.Add(rankLabel);

            var rankGrid = new Grid();
            BuildSliderRows(rankGrid, _rankSliders, _rankReadouts, IntervalNames,
                minimum: 0, maximum: 12, tick: 0.1, format: "F1");
            ElementExplanation.SetLabel(rankGrid, "Root-assertion ranking sliders");
            ElementExplanation.SetText(rankGrid,
                "One slider per interval class: its rank in root detection, Hindemith-style - " +
                "a LOWER value asserts a root more strongly.");
            panel.Children.Add(rankGrid);

            return panel;
        }

        public UIElement BuildResonanceDrawer()
        {
            var panel = new StackPanel { Width = _drawerContentWidth, Margin = new Thickness(0, 6, 0, 6) };

            var intro = GreyLabel("Departure from the root's overtone series, per interval above the root (0 = in the series)");
            intro.Margin = new Thickness(0, 0, 0, 4);
            panel.Children.Add(intro);

            var resonanceGrid = new Grid();
            BuildSliderRows(resonanceGrid, _resonanceSliders, _resonanceReadouts, IntervalNames,
                minimum: 0, maximum: 3, tick: 0.05, format: "F2");
            ElementExplanation.SetLabel(resonanceGrid, "Resonance sliders");
            ElementExplanation.SetText(resonanceGrid,
                "One slider per interval class, read as the reduced interval a tone forms ABOVE " +
                "the chord's selected root: how far that tone stands from the root's overtone " +
                "series. 0 = the tone lies among the root's low partials (octave, fifth, major " +
                "third); larger values penalize series-foreign tones (the minor third above the " +
                "root, for example — this is what separates minor quality from major). The " +
                "values of the chord's non-root pitch classes sum to the Resonance readout.");
            panel.Children.Add(resonanceGrid);

            return panel;
        }

        // ------------------------------------------------------------------ row generation

        private static ComboBox MakeCombo()
        {
            var combo = new ComboBox
            {
                Width = 130,
                HorizontalAlignment = HorizontalAlignment.Left,
                Tag = "Interactive",
            };
            if (Application.Current?.TryFindResource("ChevronComboBox") is Style chevron)
                combo.Style = chevron;
            return combo;
        }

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
                slider.ValueChanged += (_, e) =>
                {
                    localReadout.Text = e.NewValue.ToString(format);
                    RaiseChanged();
                };

                sliders[i] = slider;
                readouts[i] = readout;
            }
        }

        private void BuildSlopeRow()
        {
            var host = _slopeRowGrid;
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

            _slopeSlider.ValueChanged += (_, e) =>
            {
                _slopeReadout.Text = e.NewValue.ToString("F2");
                RaiseChanged();
            };
        }

        // ------------------------------------------------------------------ load / collect

        public void LoadProfile(DissonanceProfile profile)
        {
            _loading = true;
            for (int i = 0; i < 12; i++)
                _weightSliders[i].Value = profile.IntervalTurbulence[i];
            for (int i = 0; i < 7; i++)
                _spreadSliders[i].Value = profile.OctaveSpreadScalingFactors[i];
            for (int i = 0; i < 12; i++)
                _rankSliders[i].Value = profile.RootIntervalRanking[i];
            for (int i = 0; i < 12; i++)
                _resonanceSliders[i].Value = profile.RootResonance[i];
            _slopeSlider.Value = Math.Max(_slopeSlider.Minimum,
                Math.Min(_slopeSlider.Maximum, profile.TurbulenceScalingSlope));
            _maxConsonantCombo.SelectedIndex = profile.MaxConsonantIntervalIndex;
            _biasCombo.SelectedItem = profile.AnalyticBias;
            _rootMethodCombo.SelectedItem = profile.PreferredRootMethod;
            _contextCombo.SelectedItem = profile.HindemithContext;
            _enharmonicCheck.IsChecked = profile.ForceEnharmonicThirds;
            _stackedPairReadingCheck.IsChecked =
                profile.PairReading == TurbulencePairReading.StackedOverLowest;
            _dyadFloorSliders[0].Value = profile.DissonantDyadFloor;
            _dyadFloorSliders[1].Value = profile.DissonantDyadSlope;
            _dyadFloorReadouts[0].Text = _dyadFloorSliders[0].Value.ToString("F1");
            _dyadFloorReadouts[1].Text = _dyadFloorSliders[1].Value.ToString("F1");

            for (int i = 0; i < 12; i++) _weightReadouts[i].Text = _weightSliders[i].Value.ToString("F1");
            for (int i = 0; i < 7; i++) _spreadReadouts[i].Text = _spreadSliders[i].Value.ToString("F2");
            for (int i = 0; i < 12; i++) _rankReadouts[i].Text = _rankSliders[i].Value.ToString("F1");
            for (int i = 0; i < 12; i++) _resonanceReadouts[i].Text = _resonanceSliders[i].Value.ToString("F2");
            _slopeReadout.Text = _slopeSlider.Value.ToString("F2");
            _loading = false;
        }

        public DissonanceProfile CollectInto(string name)
        {
            var profile = new DissonanceProfile { Name = name };
            for (int i = 0; i < 12; i++)
                profile.IntervalTurbulence[i] = _weightSliders[i].Value;
            for (int i = 0; i < 7; i++)
                profile.OctaveSpreadScalingFactors[i] = _spreadSliders[i].Value;
            for (int i = 0; i < 12; i++)
                profile.RootIntervalRanking[i] = _rankSliders[i].Value;
            for (int i = 0; i < 12; i++)
                profile.RootResonance[i] = _resonanceSliders[i].Value;
            profile.TurbulenceScalingSlope = _slopeSlider.Value;
            profile.MaxConsonantIntervalIndex = Math.Max(0, _maxConsonantCombo.SelectedIndex);
            profile.AnalyticBias = SelectedBias;
            profile.PreferredRootMethod = _rootMethodCombo?.SelectedItem is RootMethodPreference m
                ? m
                : RootMethodPreference.Hindemith;
            profile.HindemithContext = _contextCombo?.SelectedItem is HindemithContext hc
                ? hc
                : HindemithContext.Tonal;
            profile.ForceEnharmonicThirds = ForceEnharmonicThirds;
            profile.PairReading = _stackedPairReadingCheck?.IsChecked == true
                ? TurbulencePairReading.StackedOverLowest
                : TurbulencePairReading.SoundingRegisters;
            if (_dyadFloorSliders[0] != null)
            {
                profile.DissonantDyadFloor = _dyadFloorSliders[0].Value;
                profile.DissonantDyadSlope = _dyadFloorSliders[1].Value;
            }
            return profile;
        }
    }
}
