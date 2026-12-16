using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The Profile / Walker button in the Mode &amp; Mode Framework top lane (D294 ninety-sixth
    /// amendment): it loads between the Mode and Rhythm boxes, starts on Profile with its top
    /// edge lit, and a click sets the studio suite's word maker and its own label and edge.
    /// Built off-screen; no window is shown.
    /// </summary>
    public class WordMakerToggleUiTests
    {
        private static void EnsureApplicationResources()
        {
            if (Application.Current != null) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            foreach (var name in new[] { "Colors", "ButtonStyles", "ComboBoxStyles", "ScrollBarStyles", "DialogLite", "ChantSectionGroupBox" })
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri($"pack://application:,,,/Zylafaun;component/Styles/{name}.xaml", UriKind.Absolute)
                });
            }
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

        [Fact]
        public void TheButton_SitsBetweenModeAndRhythm_AndAClickFlipsTheSuitesWordMaker()
        {
            RunOnStaThread(() =>
            {
                var form = new ChantFormControl();
                var button = Assert.IsType<Button>(form.FindName("WordMakerToggle"));
                var lane = Assert.IsType<StackPanel>(form.FindName("ModeRhythmLane"));
                int at = lane.Children.IndexOf(button);
                Assert.Same(form.FindName("FormModeComboBox"), lane.Children[at - 1]);
                Assert.Equal("Rhythm:", Assert.IsType<TextBlock>(lane.Children[at + 1]).Text);

                Assert.Equal("Profile", button.Content);
                Assert.Equal(SplitBorderToggleState.Initial, SplitBorderToggle.GetState(button));

                var timeline = Assert.IsType<Zylafaun.Views.Controls.StructuralTimeline.StructuralTimelineControl>(form.FindName("StructuralTimeline"));
                var suite = timeline.TimelineViewModel!.ChantSuiteRoot;
                Assert.Equal(ChantWordMaker.Profile, suite.WordMaker);

                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(ChantWordMaker.Walker, suite.WordMaker);
                Assert.Equal("Walker", button.Content);
                Assert.Equal(SplitBorderToggleState.Alternate, SplitBorderToggle.GetState(button));

                button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                Assert.Equal(ChantWordMaker.Profile, suite.WordMaker);
                Assert.Equal("Profile", button.Content);
            });
        }
    }
}
