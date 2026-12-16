using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Views;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D212 third amendment: an open Counterpoint Agent Studio is empty only while it is
    /// completely as it opened — nothing loaded, nothing entered.
    /// </summary>
    public class EmptyStudioTests
    {
        [Fact]
        public void A_studio_is_empty_as_it_opens_and_not_after_any_input()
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
                    Assert.True(studio.HoldsNoAgent);

                    studio.AgentNameBox.Text = "A name";
                    Assert.False(studio.HoldsNoAgent);
                }
                finally
                {
                    studio.Close();
                }

                // A studio that had an asset loaded before it showed is never empty.
                var loaded = new ContrapuntalStylesWindow { Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false };
                var state = loaded.CaptureStudioState();
                loaded.RestoreStudioState(state);
                loaded.Show();
                try
                {
                    Pump();
                    Assert.False(loaded.HoldsNoAgent);
                }
                finally
                {
                    loaded.Close();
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
