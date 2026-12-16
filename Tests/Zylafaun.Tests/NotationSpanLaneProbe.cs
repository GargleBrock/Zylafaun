using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// A probe, not a check: with SPAN_PICTURE_OUT naming a folder it writes the Notation's
    /// line geometry (each system's real and visual top, its top staff's lines, its tile) and a
    /// picture of the view, so a session can see where the span lane (D566) stands. Nothing
    /// is written, and nothing asserted, without the variable.
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class NotationSpanLaneProbe
    {
        [Fact]
        public void Probe_LineGeometry()
        {
            string? folder = Environment.GetEnvironmentVariable("SPAN_PICTURE_OUT");
            if (string.IsNullOrEmpty(folder)) return;
            NotationSpanLaneTests.RunOnStaThread(() =>
            {
                var vm = new PianoRollViewModel();
                var composition = Composition.CreateTestComposition();
                vm.Composition = composition;
                var view = new NotationView();
                var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                void Layout() { view.Measure(new Size(900, 600)); view.Arrange(new Rect(0, 0, 900, 600)); view.UpdateLayout(); }
                Layout();
                view.LoadFromPianoRoll(vm);
                NotationSpanLaneTests.PumpUntil(() => { Layout(); return host.Bounds != null && view.IsDrawn; }, 20000);
                var sb = new StringBuilder();
                var bl = host.Bounds!;
                foreach (var sys in bl.StaffSystems.Take(4))
                {
                    var top = sys.Bars[0].Bars.First(b => b?.Bar != null);
                    sb.AppendLine($"system real Y {sys.RealBounds.Y:0.0} H {sys.RealBounds.H:0.0}; visual Y {sys.VisualBounds.Y:0.0} H {sys.VisualBounds.H:0.0}; " +
                                  $"first master bar visual Y {sys.Bars[0].VisualBounds.Y:0.0}; top staff visual Y {top.VisualBounds.Y:0.0} H {top.VisualBounds.H:0.0}");
                }
                foreach (var band in host.Systems.Take(4))
                    sb.AppendLine($"tile bars {band.FirstBar}-{band.LastBar} top {band.Top:0.0} bottom {band.Bottom:0.0}");
                System.IO.Directory.CreateDirectory(folder);
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "geometry.txt"), sb.ToString());
                NotationSpanLaneTests.Picture(view, folder, "view");
                var span = Zylafaun.Models.Spans.MarkedSpans.EditSpan;
                try
                {
                    // A span from beat 2 of bar 3 to the start of bar 8: across two lines.
                    span.Set(composition.Measures[2].StartTime + ChrononTime.CHRONONS_PER_QUARTER_NOTE, composition.Measures[7].StartTime);
                    NotationSpanLaneTests.PumpUntil(() => false, 300);
                    Layout();
                    NotationSpanLaneTests.Picture(view, folder, "span");
                    span.SetChannels(new[] { 2, 4 });
                    NotationSpanLaneTests.PumpUntil(() => false, 300);
                    Layout();
                    NotationSpanLaneTests.Picture(view, folder, "span-channels");
                    span.Clear();
                    span.SetStart(composition.Measures[11].StartTime);
                    NotationSpanLaneTests.PumpUntil(() => false, 300);
                    Layout();
                    NotationSpanLaneTests.Picture(view, folder, "lone-end");
                    // Playing: the page render, whose bar numbers the view draws over the lanes.
                    var feed = Zylafaun.Services.Playback.PlaybackPositionFeed.Instance;
                    var source = Zylafaun.Services.Playback.PlaybackContentSource.Composition;
                    span.Set(composition.Measures[1].StartTime, composition.Measures[3].StartTime);
                    NotationSpanLaneTests.PumpUntil(() =>
                    {
                        feed.Publish(composition.Measures[1].StartTime + 1, source);
                        Layout();
                        return false;
                    }, 3000);
                    NotationSpanLaneTests.Picture(view, folder, "page");
                    feed.PublishStopped();
                    foreach (var lane in view.SpanLanes)
                        sb.AppendLine($"lane bars {lane.FirstBar}-{lane.LastBar} x {lane.Left:0.0}-{lane.Right:0.0} y {lane.Top:0.0}-{lane.Bottom:0.0} time {lane.StartChronon}-{lane.EndChronon}");
                    System.IO.File.WriteAllText(System.IO.Path.Combine(folder, "geometry.txt"), sb.ToString());
                }
                finally
                {
                    span.Clear();
                }
                view.Shutdown();
            });
        }
    }
}
