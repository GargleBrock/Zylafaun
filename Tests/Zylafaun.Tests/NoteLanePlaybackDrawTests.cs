using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-11-02: in playback the notes vanished from the piano roll after about
    /// eight bars and came back at once on a click in the roll. The note lane draws only the
    /// notes within a screen-width either side of what its scroller shows, and draws again
    /// when a scroll nears the edge of that span; playback slides the content by a
    /// RenderTransform, which raises no ScrollChanged, so the lane was never told. The lane
    /// is hosted here off screen inside a scroller and slid the same way.
    /// </summary>
    public class NoteLanePlaybackDrawTests
    {
        private const int Ch = 1;

        [Fact]
        public void A_lane_slid_by_a_transform_draws_the_notes_that_come_into_view_when_asked()
        {
            RunOnStaThread(() =>
            {
                var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 64);
                ulong bar = composition.Measures[0].Duration;
                for (int m = 0; m < 64; m++)
                    NotePlacement.PlaceNote(composition.Measures.ToList(), composition.ChannelCount,
                        (ulong)m * bar, 60, new MetricLength(4), 100, Ch);

                var lane = new NoteChannelLane
                {
                    Composition = composition,
                    ChannelIndices = new List<int> { Ch },
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                var slide = new TranslateTransform();
                var content = new Grid { RenderTransform = slide, HorizontalAlignment = HorizontalAlignment.Left };
                content.Children.Add(lane);
                var scroller = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = ScrollBarVisibility.Visible,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                    Content = content
                };
                var window = new Window { Left = -6000, Top = -3000, Width = 600, Height = 400, ShowActivated = false, ShowInTaskbar = false, Content = scroller };
                window.Show();
                try
                {
                    Pump();
                    var canvas = (Canvas)lane.FindName("NotesCanvas");
                    double viewport = scroller.ViewportWidth;
                    Assert.True(viewport > 0);
                    double drawnRight = NoteLefts(canvas).Max();
                    Assert.True(drawnRight < canvas.Width - 2 * viewport,
                        $"the test needs notes past the drawn span: drawn to {drawnRight}, canvas {canvas.Width}");

                    // Slide the content as playback does, to a span lying past what was drawn.
                    double virtualOffset = drawnRight + viewport;
                    slide.X = -virtualOffset;
                    Pump();
                    Assert.DoesNotContain(NoteLefts(canvas), x => x >= virtualOffset && x <= virtualOffset + viewport);

                    lane.RedrawIfScrolledNearEdge();
                    Pump();
                    Assert.Contains(NoteLefts(canvas), x => x >= virtualOffset && x <= virtualOffset + viewport);
                }
                finally
                {
                    window.Close();
                }
            });
        }

        private static IEnumerable<double> NoteLefts(Canvas canvas)
            => canvas.Children.OfType<FrameworkElement>().Where(e => e.Tag is ZyNote).Select(Canvas.GetLeft);

        private static void Pump()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }
    }
}
