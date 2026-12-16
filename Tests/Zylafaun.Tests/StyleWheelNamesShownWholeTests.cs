using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views;
using Zylafaun.Views.Controls.StyleTimeline;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling C155 fourth amendment (2026-11-24): a style's name is shown whole on the
    /// style-period wheel of the Counterpoint Agent Studio (second bar, "Idiom/Style").
    /// The wheel cuts a name off at the ends of its span when the name is wider than the
    /// span, so every name of the catalog must be no wider than its span at the Studio's
    /// own width. "Late Renaissance polyphony", 26 letters over 50 years, is the name
    /// that set the wheel's present scale.
    /// </summary>
    public class StyleWheelNamesShownWholeTests
    {
        [Fact]
        public void Every_style_name_fits_inside_its_span_at_the_Studios_width()
        {
            RunOnStaThread(() =>
            {
                EnsureApplicationResources();
                var studio = new ContrapuntalStylesWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
                studio.Show();
                try
                {
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(600));   // past the opening fade and any deferred set-up
                    studio.IdiomBar.IsOpen = true;
                    Pump();
                    Wait(TimeSpan.FromMilliseconds(600));   // past the drawer's opening

                    var wheel = studio.StyleTimeline;
                    Assert.True(wheel.ActualWidth > 100, $"The wheel was not laid out (width {wheel.ActualWidth}).");

                    var cutOff = new List<string>();
                    foreach (var span in DiatonicModalityStyleCatalog.All)
                    {
                        var (room, width) = wheel.LabelRoomAndWidth(span);
                        if (width > room)
                            cutOff.Add(string.Format(CultureInfo.InvariantCulture,
                                "\"{0}\" ({1} to {2}): the name takes {3:0.0} pixels, its span gives {4:0.0}",
                                span.Label, span.StartYear, span.EndYear, width, room));
                    }
                    Assert.True(cutOff.Count == 0,
                        string.Format(CultureInfo.InvariantCulture, "Wheel {0:0.0} pixels wide, {1} years in view. Cut off: {2}",
                            wheel.ActualWidth, wheel.VisibleYears, string.Join("; ", cutOff)));
                }
                finally
                {
                    studio.Close();
                }
            });
        }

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

        // Every test that opens a Studio runs on the test run's one Application
        // thread: two Studios on two threads do not go together (TestApplication).
        private static void RunOnStaThread(ThreadStart body) =>
            TestApplication.RunOnApplicationThread(() => body());

        private static void Pump()
        {
            for (int i = 0; i < 6; i++)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
        }

        private static void Wait(TimeSpan time)
        {
            var frame = new DispatcherFrame();
            var stop = new DispatcherTimer { Interval = time };
            stop.Tick += (_, _) => { stop.Stop(); frame.Continue = false; };
            stop.Start();
            Dispatcher.PushFrame(frame);
        }
    }
}
