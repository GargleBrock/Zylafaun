using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-12-23: the program hung while he moved the tree in the Navigator during
    /// playback. The divider between the piano roll and the Navigator had been dragged until the
    /// roll was no wider than its keys, so the visible width of its lanes was 0. The tempo lane
    /// then took its own width for the visible width, came out 2 pixels wider at every layout,
    /// and was drawn again without end, which left the mouse and the keyboard no time.
    /// </summary>
    public class LanesInANarrowRollTests
    {
        [Fact]
        public void PlaybackInARollWithNoVisibleWidth_ComesToRest_AndTheLanesKeepTheirWidth()
            => InARoll((roll, scroller, host) =>
            {
                Assert.True(ComesToRest());
                double width = host.ActualWidth;
                Assert.True(width > scroller.ViewportWidth, "the piece is to be wider than the window");
                Assert.Single(Lanes<FunctionChannelLane>(host));

                roll.Width = new GridLength(0);
                Assert.True(ComesToRest());
                host.SetPlaybackScrollOffset(120); // the notes scroll during playback
                bool rests = ComesToRest();
                Assert.Equal(0, scroller.ViewportWidth);
                Assert.Equal(width, host.ActualWidth, 3);
                Assert.True(rests, "the lanes are drawn again without end");
            });

        [Fact]
        public void ARollMadeWideAgain_HasItsLanesDrawn_WithTheirBarsAsWideAsTheWindow()
            => InARoll((roll, scroller, host) =>
            {
                Assert.True(ComesToRest());
                roll.Width = new GridLength(0);
                Assert.True(ComesToRest());

                foreach (double wide in new[] { 500.0, 320.0 })
                {
                    roll.Width = new GridLength(wide);
                    Assert.True(ComesToRest());
                    Assert.Equal(wide, scroller.ViewportWidth, 3);

                    var tempo = Lanes<FunctionChannelLane>(host).First();
                    Assert.Equal(wide, tempo.HeaderBorder.ActualWidth, 3);
                    Assert.NotEmpty(tempo.CurveCanvas.Children);

                    var velocity = Lanes<VelocityAftertouchLane>(host).First();
                    Assert.Equal(wide, velocity.HeaderBorder.ActualWidth, 3);
                }
            });

        // ── The roll: a column that can be made narrow, with the lanes in a scroller ──

        private static void InARoll(Action<ColumnDefinition, ScrollViewer, ChannelSetHost> check)
            => TestApplication.RunOnApplicationThread(() =>
            {
                var host = new ChannelSetHost();
                var content = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
                content.Children.Add(host);
                var scroller = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    Content = content,
                };
                var roll = new ColumnDefinition { Width = new GridLength(600) };
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 700, ShowActivated = false, ShowInTaskbar = false,
                    WindowStartupLocation = WindowStartupLocation.Manual, WindowStyle = WindowStyle.None,
                    Content = new Grid { ColumnDefinitions = { roll, new ColumnDefinition() }, Children = { scroller } },
                };
                window.Show();
                try
                {
                    var piece = new Composition(surfaceChannelCount: 2, initialMeasureCount: 24);
                    var whole = new MeasureSpanEx(StartPositionEx.Create(1, 1), StartPositionEx.Create(25, 1));
                    double tempo = Composition.CurveYFromTempoBpm(80);
                    piece.SetFunctionCurve(piece.GetFoundationChannel()!.ChannelIndex, Composition.TempoCurveName, new PiecewiseCurve(whole, new[]
                    {
                        new MeteredAnchor(StartPositionEx.Create(1, 1, 0, 1), tempo),
                        new MeteredAnchor(StartPositionEx.Create(25, 1, 0, 1), tempo),
                    }));
                    host.Composition = piece;
                    check(roll, scroller, host);
                }
                finally { window.Close(); }
            });

        /// <summary>
        /// Runs the window's work until nothing is left to do. False when that point is not
        /// reached within three seconds.
        /// </summary>
        private static bool ComesToRest()
        {
            var dispatcher = Dispatcher.CurrentDispatcher;
            for (int i = 0; i < 4; i++)
            {
                bool rests = false;
                var frame = new DispatcherFrame();
                var idle = dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => { rests = true; frame.Continue = false; }));
                using (new Timer(_ => dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() => frame.Continue = false)), null, 3000, Timeout.Infinite))
                    Dispatcher.PushFrame(frame);
                if (rests) continue;
                idle.Abort();
                return false;
            }
            return true;
        }

        private static IEnumerable<T> Lanes<T>(ChannelSetHost host) where T : DependencyObject
            => Descendants(host.PART_Stack).OfType<T>();

        private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var below in Descendants(child)) yield return below;
            }
        }
    }
}
