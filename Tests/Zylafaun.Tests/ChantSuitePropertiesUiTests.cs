using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.ViewModels.ChantStudio;
using Zylafaun.Views;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-11-04 on the Chant Suite Properties window: (1) the rest-length lists
    /// are drop lists; (2) in every help page's title bar the help-cards button (⊝) sat under
    /// the title text — the help window's window-wide Button style gave the title-bar buttons
    /// a 6-pixel left margin. Built off-screen; nothing is shown.
    /// </summary>
    public class ChantSuitePropertiesUiTests
    {
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite" })
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { EnsureApplicationResources(); body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void AssertButtonsClearTheTitle(DialogLiteWindow w)
        {
            new WindowInteropHelper(w).EnsureHandle();
            w.ApplyTemplate();
            var frame = (FrameworkElement)VisualTreeHelper.GetChild(w, 0);
            frame.Measure(new Size(500, 200));
            frame.Arrange(new Rect(0, 0, 500, 200));
            var help = (FrameworkElement)w.Template.FindName("HelpButton", w);
            var cards = (FrameworkElement)w.Template.FindName("HelpCardsButton", w);
            var title = (FrameworkElement)w.Template.FindName("TitleLabel", w);
            double helpLeft = help.TransformToAncestor(frame).Transform(new Point(0, 0)).X;
            double cardsRight = cards.TransformToAncestor(frame).Transform(new Point(cards.ActualWidth, 0)).X;
            double titleLeft = title.TransformToAncestor(frame).Transform(new Point(0, 0)).X;
            Assert.True(helpLeft <= 2, $"the ? starts at {helpLeft}");
            Assert.True(cardsRight <= titleLeft, $"the ⊝ ends at {cardsRight}, the title starts at {titleLeft}");
        }

        [Fact]
        public void A_help_pages_title_bar_buttons_stand_left_of_its_title()
        {
            RunOnStaThread(() =>
            {
                var w = new HelpWindow { Width = 500, Height = 200 };
                try { w.LoadContent("# Page\n\ntext", null); AssertButtonsClearTheTitle(w); }
                finally { w.Close(); }
            });
        }

        [Fact]
        public void A_window_wide_button_margin_does_not_move_the_title_bar_buttons()
        {
            RunOnStaThread(() =>
            {
                var w = new DialogLiteWindow { DialogTitle = "Title", Width = 500, Height = 200 };
                try
                {
                    w.Style = (Style)w.FindResource(typeof(DialogLiteWindow));
                    var wide = new Style(typeof(Button));
                    wide.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(6, 0, 0, 0)));
                    w.Resources.Add(typeof(Button), wide);
                    AssertButtonsClearTheTitle(w);
                }
                finally { w.Close(); }
            });
        }

        [Fact]
        public void The_Arsis_Thesis_drawer_sits_above_the_rest_lengths_and_every_bar_spans_the_window()
        {
            RunOnStaThread(() =>
            {
                {
                    // A breath saved before D443: the Rhythmic Bias at −0.6, the weight 0.5.
                    var suite = new ChantSuiteNode();
                    suite.ArsisThesisDials = suite.ArsisThesisDials.With(ObligationDimension.Rhythmic, new Dial(0.5, -0.6));
                    var w = new ChantSuitePropertiesDialog(suite);
                    try
                    {
                        var bars = new[] { "ArsisThesisBar", "ArsisShapeBar", "RestLengthsBar", "DynamicsBar", "RealizationBar" }
                            .Select(n => Assert.IsType<DropdownBar>(w.FindName(n))).ToArray();
                        var rows = bars.Select(Grid.GetRow).ToArray();
                        Assert.Equal(rows.OrderBy(r => r).ToArray(), rows);
                        Assert.Equal("Arsis / Thesis", bars[0].Title);

                        // Side to side: no window content margin, no grid margin, no bar margin.
                        Assert.Equal(new Thickness(0), w.ContentMargin);
                        Assert.Equal(new Thickness(0), ((Grid)bars[0].Parent).Margin);
                        Assert.All(bars, b =>
                        {
                            Assert.Equal(0, b.Margin.Left);
                            Assert.Equal(0, b.Margin.Right);
                            Assert.Equal(HorizontalAlignment.Stretch, b.HorizontalAlignment);
                        });

                        // The old breath's lean toward thesis shows as the Thesis Ritardando.
                        Assert.Equal(0.6, Assert.IsAssignableFrom<Slider>(w.FindName("ThesisRitardandoSlider")).Value, 6);
                        Assert.Equal(0.0, Assert.IsAssignableFrom<Slider>(w.FindName("ArsisUrgencySlider")).Value, 6);
                        // D443 fifth amendment: no Arsis Extent; the two strengths start at half.
                        Assert.Null(w.FindName("ArsisExtentSlider"));
                        Assert.Equal(0.5, Assert.IsAssignableFrom<Slider>(w.FindName("ArsisMelodicOpeningSlider")).Value, 6);
                        Assert.Equal("0.50", Assert.IsType<TextBlock>(w.FindName("ArsisMelodicOpeningValueText")).Text);
                        Assert.Equal(0.5, Assert.IsAssignableFrom<Slider>(w.FindName("ArsisMelismaSlider")).Value, 6);
                        Assert.Equal(0.5, Assert.IsAssignableFrom<Slider>(w.FindName("RhythmicWeightSlider")).Value, 6);

                        Assert.IsAssignableFrom<Slider>(w.FindName("ArsisUrgencySlider")).Value = 0.4;
                        Assert.IsAssignableFrom<Slider>(w.FindName("ArsisMelodicOpeningSlider")).Value = 0.35;
                        Assert.IsAssignableFrom<Slider>(w.FindName("ArsisMelismaSlider")).Value = 0.8;

                        // D443 sixth amendment: the Arsis Shape drawer, at the fifth amendment's values.
                        Assert.Equal("Arsis Shape", bars[1].Title);
                        Assert.Equal(2.0, Assert.IsAssignableFrom<Slider>(w.FindName("TopSpeedSlider")).Value, 6);
                        Assert.Equal("×2.0", Assert.IsType<TextBlock>(w.FindName("TopSpeedValueText")).Text);
                        Assert.Equal("25%", Assert.IsType<TextBlock>(w.FindName("OpeningHoldValueText")).Text);
                        Assert.Equal("3 notes", Assert.IsType<TextBlock>(w.FindName("RecitationOnsetValueText")).Text);
                        Assert.Equal("50%", Assert.IsType<TextBlock>(w.FindName("NeighbourSlowingValueText")).Text);
                        Assert.Equal("entire", Assert.IsType<TextBlock>(w.FindName("RiseOnsetValueText")).Text);
                        Assert.Equal("0%", Assert.IsType<TextBlock>(w.FindName("DescentSlowingValueText")).Text);
                        Assert.IsAssignableFrom<Slider>(w.FindName("TopSpeedSlider")).Value = 3.0;
                        Assert.IsAssignableFrom<Slider>(w.FindName("RecitationOnsetSlider")).Value = 1;
                        Assert.Equal("1 note", Assert.IsType<TextBlock>(w.FindName("RecitationOnsetValueText")).Text);
                        Assert.IsAssignableFrom<Slider>(w.FindName("NeighbourSlowingSlider")).Value = 120;
                        Assert.IsAssignableFrom<Slider>(w.FindName("DescentReachSlider")).Value = 2;
                        Assert.IsAssignableFrom<Slider>(w.FindName("DescentSlowingSlider")).Value = 40;
                        // D463: the Contour gate box is gone; the contour path is always on.
                        Assert.Null(w.FindName("ContourGateCheckBox"));
                        // Only the drawer's part of OK: the whole OK also saves the rest lengths
                        // as this machine's remembered defaults, which a test must not touch.
                        typeof(ChantSuitePropertiesDialog)
                            .GetMethod("ApplyArsisThesis", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                            .Invoke(w, null);
                        Assert.Equal(0.6, suite.ArsisThesisDials.ThesisRitardando!.Value, 6);
                        Assert.Equal(0.4, suite.ArsisThesisDials.ArsisUrgency!.Value, 6);
                        Assert.Equal(0.35, suite.ArsisThesisDials.ArsisMelodicOpening!.Value, 6);
                        Assert.Equal(0.8, suite.ArsisThesisDials.ArsisMelisma!.Value, 6);
                        Assert.Equal(new ArsisShapeSettings(TopSpeed: 3.0, RecitationOnset: 1, NeighbourSlowing: 1.2,
                            DescentReach: 2, DescentSlowing: 0.4), suite.ArsisThesisDials.ArsisShape);
                        Assert.Equal(0.5, suite.ArsisThesisDials.Rhythmic.Weight, 6);
                        Assert.Equal(0.0, suite.ArsisThesisDials.Rhythmic.Bias);
                    }
                    finally { w.Close(); }
                }
            });
        }

        [Fact]
        public void The_Realization_Vector_is_one_Stochastic_to_Centonization_slider()
        {
            // D375: the three-point mixer (Stochastic / Centonization / Corpus Fitting) is
            // replaced by one slider; an unset suite shows the middle (first amendment); a stored
            // triple reads its centonization share as (β + γ) over the sum (item 4).
            RunOnStaThread(() =>
            {
                var unset = new ChantSuiteNode();
                var w = new ChantSuitePropertiesDialog(unset);
                try
                {
                    Assert.Null(w.FindName("MixerControl"));
                    var bar = Assert.IsType<DropdownBar>(w.FindName("RealizationBar"));
                    var inDialog = Assert.IsType<RealizationMixSlider>(w.FindName("RealizationSlider"));
                    Assert.Same(inDialog, bar.DrawerContent);
                    Assert.Equal(0.5, inDialog.CentonizationShare, 6);
                }
                finally { w.Close(); }

                // The slider itself: its rail and readout, and what it writes.
                var slider = new RealizationMixSlider();
                Assert.Equal("Stochastic 50% · Centonization 50%",
                    Assert.IsType<TextBlock>(slider.FindName("ReadoutText")).Text);
                // Moving the rail writes (1 − share, share, 0): never (0, 0, 0), no corpus fitting.
                Assert.IsAssignableFrom<Slider>(slider.FindName("ShareSlider")).Value = 30;
                Assert.Equal(0.3, slider.CentonizationShare, 6);
                Assert.Equal("Stochastic 70% · Centonization 30%",
                    Assert.IsType<TextBlock>(slider.FindName("ReadoutText")).Text);
                slider.WriteTo(unset);
                Assert.Equal((0.7, 0.3, 0.0), (Math.Round(unset.RealizationAlpha, 6),
                    Math.Round(unset.RealizationBeta, 6), unset.RealizationGamma));
                slider.CentonizationShare = 0.0;
                slider.WriteTo(unset);
                Assert.Equal((1.0, 0.0, 0.0), (unset.RealizationAlpha, unset.RealizationBeta, unset.RealizationGamma));

                // A suite saved with the old triangle: its corpus-fitting share counts as centonization.
                var old = new ChantSuiteNode { RealizationAlpha = 0.5, RealizationBeta = 0.2, RealizationGamma = 0.3 };
                var w2 = new ChantSuitePropertiesDialog(old);
                try
                {
                    Assert.Equal(0.5, Assert.IsType<RealizationMixSlider>(w2.FindName("RealizationSlider")).CentonizationShare, 6);
                }
                finally { w2.Close(); }
            });
        }

        [Fact]
        public void The_Unit_Phrase_and_Word_dialogs_carry_the_same_slider()
        {
            // D375, "the lot": every place the three-point mixer stood now holds the one
            // Stochastic-to-Centonization slider. Unset shows the middle; a node saved with
            // the old triangle reads (β + γ) over the sum; Save/OK writes (1 − share, share, 0).
            RunOnStaThread(() =>
            {
                var unit = new ChantUnitNode(Zylafaun.Services.Generators.GregorianChant.Structure.ChantLevelKind.Antiphon);
                var unitDialog = new ChantUnitPropertiesDialog(unit);
                try
                {
                    Assert.Null(unitDialog.FindName("MixerControl"));
                    Assert.Equal(0.5, Assert.IsType<RealizationMixSlider>(unitDialog.FindName("RealizationSlider")).CentonizationShare, 6);
                }
                finally { unitDialog.Close(); }

                var phrase = new PhraseNode(Zylafaun.Views.Controls.StructuralTimeline.PhraseComponentKind.Cadential)
                {
                    RealizationAlpha = 0.2, RealizationBeta = 0.3, RealizationGamma = 0.5
                };
                var phraseDialog = new PhrasePropertiesDialog(phrase);
                try
                {
                    Assert.Null(phraseDialog.FindName("MixerControl"));
                    var slider = Assert.IsType<RealizationMixSlider>(phraseDialog.FindName("RealizationSlider"));
                    Assert.Equal(0.8, slider.CentonizationShare, 6);
                    // Moving the slider lights Save, as the mixer did.
                    var save = Assert.IsAssignableFrom<UIElement>(phraseDialog.FindName("SaveButton"));
                    Assert.False(save.IsEnabled);
                    slider.CentonizationShare = 0.25;
                    Assert.True(save.IsEnabled);
                }
                finally { phraseDialog.Close(); }

                var word = new Zylafaun.ViewModels.ChantStudio.WordNode(
                    Zylafaun.Views.Controls.StructuralTimeline.MelodicSegmentKind.Initium);
                var wordDialog = new WordEditorDialog(new DeepStructureNode { Id = word.Id.ToString("N"), Name = word.Label }, word);
                try
                {
                    Assert.Null(wordDialog.FindName("MixerControl"));
                    var slider = Assert.IsType<RealizationMixSlider>(wordDialog.FindName("RealizationSlider"));
                    Assert.Equal(0.5, slider.CentonizationShare, 6);
                    slider.WriteTo(word);
                    Assert.Equal((0.5, 0.5, 0.0), (word.RealizationAlpha, word.RealizationBeta, word.RealizationGamma));
                }
                finally { wordDialog.Close(); }

                // The triangle itself is gone from the program.
                Assert.Null(typeof(RealizationMixSlider).Assembly.GetType("Zylafaun.Views.Controls.ThreePointMixerControl"));
                Assert.Null(typeof(RealizationMixSlider).Assembly.GetType("Zylafaun.Views.Dialogs.ThreePointMixer"));
            });
        }

        [Fact]
        public void The_Solesmes_page_no_longer_carries_the_contour_shaping()
        {
            // The page's merged style path resolves only inside the program, so its named
            // controls are read from the fields the markup compiler makes for them.
            const System.Reflection.BindingFlags Named =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var page = typeof(SolesmesRhythmTuningDialog);
            foreach (var gone in new[] { "ContourCheck", "ArsisSlider", "ThesisSlider", "ContourMinRunSlider" })
                Assert.Null(page.GetField(gone, Named));
            Assert.NotNull(page.GetField("SmoothingSlider", Named));
        }

        [Fact]
        public void Every_rhythm_tuning_page_opens_on_the_crotchet_reference_and_the_Rhythm_box_is_a_drop_list()
        {
            // D479. The Strict / Free page is opened; the Solesmes page's merged style path
            // resolves only inside the program, so its control is read from its field, as is the
            // studio lane's Rhythm list.
            RunOnStaThread(() =>
            {
                var prior = Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters;
                double priorCrotchet = Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds;
                RhythmTuningDialog.SuppressSessionRestore();   // never read this machine's settings
                try
                {
                    Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds = 330;
                    var strict = new RhythmTuningDialog(PseudoMetricMode.PseudoMetric);
                    var slider = Assert.IsType<ZySlider>(strict.FindName("CrotchetSlider"));
                    // D519 second amendment: on the Pseudo-metric page the slider is the written
                    // crotchet, 290 to 800 ms; milliseconds, and crotchets a minute under them.
                    Assert.Equal(290, slider.Minimum);
                    Assert.Equal(800, slider.Maximum);
                    Assert.Equal(330, slider.Value);
                    Assert.Equal("Crotchet", ((Label)strict.FindName("CrotchetLabel")).Content);
                    Assert.Equal("330 ms", ((TextBlock)strict.FindName("CrotchetValue")).Text);
                    Assert.Equal("182 BPM", ((TextBlock)strict.FindName("CrotchetBpmValue")).Text);
                    // At the top: the first slider of the page.
                    var panel = (StackPanel)((Grid)slider.Parent).Parent;
                    var firstSlider = panel.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<ZySlider>()).First();
                    Assert.Same(slider, firstSlider);
                    // The beats-per-minute reading stands under the milliseconds, in one column.
                    var ms = (TextBlock)strict.FindName("CrotchetValue");
                    var bpm = (TextBlock)strict.FindName("CrotchetBpmValue");
                    Assert.Same(ms.Parent, bpm.Parent);
                    var column = Assert.IsType<StackPanel>(ms.Parent);
                    Assert.Equal(Orientation.Vertical, column.Orientation);
                    Assert.Equal(1, column.Children.IndexOf(bpm) - column.Children.IndexOf(ms));
                    strict.Close();

                    var free = new RhythmTuningDialog(PseudoMetricMode.FreeMetric);
                    Assert.Equal(200, ((ZySlider)free.FindName("CrotchetSlider")).Minimum);
                    Assert.Equal("Crotchet", ((Label)free.FindName("CrotchetLabel")).Content);
                    Assert.Equal("330 ms", ((TextBlock)free.FindName("CrotchetValue")).Text);
                    Assert.Equal("182 BPM", ((TextBlock)free.FindName("CrotchetBpmValue")).Text);
                    free.Close();
                }
                finally
                {
                    Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters = prior;
                    Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds = priorCrotchet;
                }
            });

            const System.Reflection.BindingFlags Named =
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            Assert.Equal(typeof(ZySlider), typeof(SolesmesRhythmTuningDialog).GetField("CrotchetSlider", Named)?.FieldType);
            Assert.Equal(typeof(DropList), typeof(ChantFormControl).GetField("RhythmDropList", Named)?.FieldType);
            Assert.Null(typeof(ChantFormControl).GetField("RhythmComboBox", Named));
        }

        [Fact]
        public void The_Pseudo_metric_page_names_the_written_values_and_Free_Metric_the_drawn()
        {
            // D519 first amendment (his answer 2026-11-17, "rename them to the written values");
            // second amendment (2026-12-07): the tempo slider is the Crotchet on both pages.
            RunOnStaThread(() =>
            {
                var prior = Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters;
                RhythmTuningDialog.SuppressSessionRestore();   // never read this machine's settings
                try
                {
                    string[] names = { "CrotchetLabel", "WeightDuplexLabel", "WeightQuadruplexLabel", "WeightOctuplumLabel",
                                       "WeightSedecuplumLabel", "SprinkleAmountLabel", "MinSpacingLabel" };
                    string[] Read(RhythmTuningDialog page) =>
                        names.Select(n => (string)((Label)page.FindName(n)).Content)
                             .Append(((TextBlock)page.FindName("SprinkleHeader")).Text).ToArray();

                    var strict = new RhythmTuningDialog(PseudoMetricMode.PseudoMetric);
                    Assert.Equal(new[] { "Crotchet", "Quarter", "Half", "Whole", "Breve (final only)", "8th amount", "Min 8th spacing",
                                         "Eighth Sprinkle (non-liturgical)" }, Read(strict));
                    strict.Close();

                    var free = new RhythmTuningDialog(PseudoMetricMode.FreeMetric);
                    Assert.Equal(new[] { "Crotchet", "Eighth", "Quarter", "Half", "Whole (final only)", "16th amount", "Min 16th spacing",
                                         "Sixteenth Sprinkle (non-liturgical)" }, Read(free));
                    free.Close();
                }
                finally
                {
                    Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters = prior;
                }
            });

            // The reading (D519 second amendment): how long the written crotchet lasts, and under it
            // the tempo written on the melody in crotchets a minute, held at the Tempo lane's top
            // under Pseudo-metric.
            Assert.Equal("400 ms", RhythmTuningDialog.MillisecondsReading(400));
            Assert.Equal("150 BPM", RhythmTuningDialog.BpmReading(400, PseudoMetricMode.PseudoMetric));
            Assert.Equal("75 BPM", RhythmTuningDialog.BpmReading(800, PseudoMetricMode.PseudoMetric));
            Assert.Equal("207 BPM", RhythmTuningDialog.BpmReading(290, PseudoMetricMode.PseudoMetric));
            Assert.Equal("208 BPM", RhythmTuningDialog.BpmReading(250, PseudoMetricMode.PseudoMetric));
            Assert.Equal("240 BPM", RhythmTuningDialog.BpmReading(250, PseudoMetricMode.FreeMetric));
        }

        [Fact]
        public void The_rhythm_page_has_the_Breathing_places_switch_off_at_start_on_both_pages()
        {
            // D462 second amendment (his "1, build it." 2026-12-07).
            RunOnStaThread(() =>
            {
                var prior = Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters;
                RhythmTuningDialog.SuppressSessionRestore();   // never read this machine's settings
                try
                {
                    var start = Zylafaun.Services.Generators.GregorianChant.Structure.RhythmRealizationParameters.PlaygroundDefault;
                    foreach (var mode in new[] { PseudoMetricMode.PseudoMetric, PseudoMetricMode.FreeMetric })
                    {
                        Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters = start;
                        var page = new RhythmTuningDialog(mode);
                        var toggle = Assert.IsAssignableFrom<System.Windows.Controls.Primitives.ToggleButton>(page.FindName("BreathingPlacesToggle"));
                        Assert.Equal("Breathing places", toggle.Content);
                        Assert.Equal(System.Windows.Visibility.Visible, toggle.Visibility);
                        Assert.False(toggle.IsChecked == true);
                        page.Close();

                        Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters = start with { BreathingPlaces = true };
                        page = new RhythmTuningDialog(mode);
                        toggle = Assert.IsAssignableFrom<System.Windows.Controls.Primitives.ToggleButton>(page.FindName("BreathingPlacesToggle"));
                        Assert.True(toggle.IsChecked == true);
                        page.Close();
                    }
                }
                finally
                {
                    Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters = prior;
                }
            });
        }

        [Fact]
        public void The_Semiological_page_shows_the_seven_settings_that_act_and_keeps_the_rest()
        {
            // D501: the reading follows the Settings window's tempo unit; milliseconds here.
            Zylafaun.Services.Settings.TempoUnitSetting.Current = Zylafaun.Services.Settings.TempoUnit.MillisecondsPerCrotchet;
            // D479 first amendment. OK is not pressed: it also writes this machine's remembered
            // values, which a test must not touch; the page's built parameters are read instead.
            RunOnStaThread(() =>
            {
                var prior = Zylafaun.Services.Generators.GregorianChant.Structure.SemiologicalRhythmAllocator.Parameters;
                double priorCrotchet = Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds;
                SemiologicalRhythmTuningDialog.SuppressSessionRestore();   // never read this machine's settings
                try
                {
                    var live = Zylafaun.Services.Generators.GregorianChant.Structure.SemiologicalParameters.Default
                        with { CadenceApproachWindow = 5, CadenceFinalBroadening = 2.55, InternalNoteWeight = 0.7, QuilismaFactor = 0.5 };
                    Zylafaun.Services.Generators.GregorianChant.Structure.SemiologicalRhythmAllocator.Parameters = live;
                    Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds = 450;

                    var page = new SemiologicalRhythmTuningDialog();
                    ZySlider S(string name) => Assert.IsType<ZySlider>(page.FindName(name));
                    string V(string name) => ((TextBlock)page.FindName(name)).Text;

                    // The Crotchet at the top, then the seven, each with the range put to him.
                    Assert.Equal(450, S("CrotchetSlider").Value);
                    Assert.Equal("450 ms", V("CrotchetValue"));
                    Assert.Equal((1, 6), ((int)S("ApproachWindowSlider").Minimum, (int)S("ApproachWindowSlider").Maximum));
                    Assert.Equal("5 notes", V("ApproachWindowValue"));
                    Assert.Equal((1.0, 3.0), (S("FinalCadenceSlider").Minimum, S("FinalCadenceSlider").Maximum));
                    Assert.Equal(2.55, S("FinalCadenceSlider").Value, 9);
                    Assert.Equal((1.0, 2.5), (S("MidPhraseCadenceSlider").Minimum, S("MidPhraseCadenceSlider").Maximum));
                    Assert.Equal((1.0, 2.0), (S("RecitingToneCadenceSlider").Minimum, S("RecitingToneCadenceSlider").Maximum));
                    Assert.Equal((1.0, 2.0), (S("WordPauseSlider").Minimum, S("WordPauseSlider").Maximum));
                    Assert.True(((CheckBox)page.FindName("MoraVocisCheck")).IsChecked);
                    Assert.Equal((1.0, 3.0), (S("MoraVocisRatioSlider").Minimum, S("MoraVocisRatioSlider").Maximum));
                    Assert.Equal((0.0, 1.0), (S("BlendSlider").Minimum, S("BlendSlider").Maximum));
                    var panel = (StackPanel)((Grid)S("CrotchetSlider").Parent).Parent;
                    Assert.Same(S("CrotchetSlider"), panel.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<ZySlider>()).First());
                    // The settings left off are not on the page.
                    foreach (var gone in new[] { "QuilismaSlider", "LiquescentSlider", "OriscusSlider", "EpisemaSlider", "CurrensSlider", "InternalNoteSlider" })
                        Assert.Null(page.FindName(gone));

                    // A moved slider lands; the settings not shown ride through unchanged.
                    S("WordPauseSlider").Value = 1.75;
                    var built = page.BuildParameters();
                    Assert.Equal(1.75, built.CadenceInternalBroadening, 9);
                    Assert.Equal(5, built.CadenceApproachWindow);
                    Assert.Equal(0.7, built.InternalNoteWeight);
                    Assert.Equal(0.5, built.QuilismaFactor);

                    // A preset sets the seven and leaves the Crotchet alone.
                    page.ApplyPreset(Zylafaun.Services.Generators.GregorianChant.Structure.SemiologicalParameters.PureCurrens);
                    Assert.Equal(2, (int)S("ApproachWindowSlider").Value);
                    Assert.Equal(1.6, S("FinalCadenceSlider").Value, 9);
                    Assert.Equal(450, S("CrotchetSlider").Value);
                    Assert.Equal("Semiological Rhythm Tuning", page.DialogTitle);
                    page.Close();

                    // Cancel wrote nothing.
                    Assert.Equal(live, Zylafaun.Services.Generators.GregorianChant.Structure.SemiologicalRhythmAllocator.Parameters);
                    Assert.Equal(450, Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds);
                }
                finally
                {
                    Zylafaun.Services.Generators.GregorianChant.Structure.SemiologicalRhythmAllocator.Parameters = prior;
                    Zylafaun.Services.Generators.GregorianChant.ChantTempo.CrotchetMilliseconds = priorCrotchet;
                }
            });
        }

        [Fact]
        public void The_Free_Metric_page_offers_the_granularity_and_the_Strict_page_does_not()
        {
            RunOnStaThread(() =>
            {
                var prior = Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters;
                RhythmTuningDialog.SuppressSessionRestore();   // never read this machine's settings
                try
                {
                    var free = new RhythmTuningDialog(PseudoMetricMode.FreeMetric);
                    var list = Assert.IsType<DropList>(free.FindName("GranularityDropList"));
                    Assert.Equal(Visibility.Visible, ((FrameworkElement)free.FindName("GranularityRow")).Visibility);
                    Assert.Equal(new[] { 16, 32, 64 },
                        list.Items.Cast<RhythmTuningDialog.GranularityChoice>().Select(c => c.Denominator).ToArray());
                    Assert.Equal(32, Assert.IsType<RhythmTuningDialog.GranularityChoice>(list.SelectedItem).Denominator);
                    Assert.Equal("Free Metric Rhythm Tuning", free.DialogTitle);
                    free.Close();

                    var strict = new RhythmTuningDialog(PseudoMetricMode.PseudoMetric);
                    Assert.Equal(Visibility.Collapsed, ((FrameworkElement)strict.FindName("GranularityRow")).Visibility);
                    Assert.Equal("Pseudo-metric Rhythm Tuning", strict.DialogTitle);
                    strict.Close();
                }
                finally { Zylafaun.Services.Generators.GregorianChant.Structure.PseudoMetricRhythmAllocator.Parameters = prior; }
            });
        }

        [Fact]
        public void The_rest_lengths_are_drop_lists_and_OK_writes_the_picked_values()
        {
            RunOnStaThread(() =>
            {
                // Suite mode: three drop lists of the six rest values and the breath mark's list of
                // three (D468: Quarter, Eighth, Sixteenth), each showing the suite's value.
                // (Its OK is not pressed here: it also saves the values as this machine's remembered
                // defaults, which a test must not touch.)
                var suite = new ChantSuiteNode { RestLengths = RestLengthControls.Default };
                var suiteEditor = new RestLengthEditorControl();
                suiteEditor.InitializeForSuite(suite);
                var names = new[] { "ChantUnitCombo", "FinalCombo", "MedialCombo", "SubordinateCombo" };
                var suiteLists = names.Select(n => Assert.IsType<DropList>(suiteEditor.FindName(n))).ToArray();
                Assert.All(suiteLists.Take(3), l => Assert.Equal(6, l.Items.Count));
                Assert.Equal(new[] { "Quarter", "Eighth", "Sixteenth" },
                    suiteLists[3].Items.Cast<RestLengthEditorControl.RestChoice>().Select(c => c.Name).ToArray());
                Assert.Equal(suite.RestLengths.ChantUnit,
                    Assert.IsType<RestLengthEditorControl.RestChoice>(suiteLists[0].SelectedItem).Chronons);
                Assert.Equal(ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE,
                    Assert.IsType<RestLengthEditorControl.RestChoice>(suiteLists[3].SelectedItem).Chronons);

                // Unit mode: an unticked row is greyed and writes nothing; a ticked row writes its pick.
                var unit = new ChantUnitNode(Zylafaun.Services.Generators.GregorianChant.Structure.Morphology
                    .MorphologyPresetRegistry.Get(Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.MorphologyPresetKind.CompactModal));
                var editor = new RestLengthEditorControl();
                editor.InitializeForUnit(unit, suite);
                var lists = names.Select(n => Assert.IsType<DropList>(editor.FindName(n))).ToArray();
                Assert.All(lists, l => Assert.False(l.IsEnabled));
                Assert.IsType<CheckBox>(editor.FindName("ChantUnitOverride")).IsChecked = true;
                Assert.IsType<CheckBox>(editor.FindName("FinalOverride")).IsChecked = true;
                Assert.True(lists[0].IsEnabled);
                lists[0].SelectedItem = lists[0].Items.Cast<RestLengthEditorControl.RestChoice>()
                    .Single(c => c.Chronons == ChrononTime.CHRONONS_PER_WHOLE_NOTE);
                lists[1].SelectedItem = lists[1].Items.Cast<RestLengthEditorControl.RestChoice>()
                    .Single(c => c.Name == "Dotted quarter");
                editor.ApplyToNode();
                Assert.Equal(ChrononTime.CHRONONS_PER_WHOLE_NOTE, unit.RestLengthOverrides!.ChantUnit);
                Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE + ChrononTime.CHRONONS_PER_EIGHTH_NOTE,
                    unit.RestLengthOverrides.PhraseFinalCadence);
                Assert.Null(unit.RestLengthOverrides.PhraseMedialCadence);
                Assert.Null(unit.RestLengthOverrides.PhraseSubordinate);
            });
        }
    }
}
