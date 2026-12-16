using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D388 fifth amendment (2026-10-25): the row staff engraves on the engine host, the Notation tab's own
    /// element, not the stock alphaTab control. The staff is put in a real window off
    /// screen, a row written out as quarters, and the layout awaited: every note must be
    /// engraved, its notehead must stand inside the staff, and a point at a notehead must
    /// read back that note's pitch — the click path the selection and the keypad rely on.
    /// </summary>
    public class EngravedStaffEngineHostTests
    {
        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() => { try { body(); } catch (Exception ex) { error = ex; } });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static bool PumpUntil(Func<bool> done, int timeoutMs)
        {
            var sw = Stopwatch.StartNew();
            while (!done() && sw.ElapsedMilliseconds < timeoutMs)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(5);
            }
            return done();
        }

        [Fact]
        public void TheRowStaff_EngravesOnTheEngineHost_AndItsNoteheadsReadBack()
        {
            RunOnStaThread(() =>
            {
                var staff = new EngravedStaffControl();
                var window = new Window
                {
                    Width = 700, Height = 220, Left = -20000, Top = -20000,
                    ShowInTaskbar = false, ShowActivated = false, WindowStyle = WindowStyle.None,
                    Content = staff,
                };
                try
                {
                    window.Show();
                    int completed = 0;
                    staff.RedrawCompleted += (_, _) => completed++;

                    int[] row = { 61, 59, 63, 65, 62, 64, 60, 57, 67, 58, 56, 66 };
                    var bars = RowRhythmBars.FromPitches(row);
                    staff.SetSource(bars, 0);

                    Assert.True(PumpUntil(() => completed > 0, 15000), "the engine host never reported a layout");
                    Assert.Equal(row.Length, staff.RenderedNoteCount);

                    var host = (AlphaTabEngineHost)staff.FindName("Tab");
                    Assert.NotNull(host.Bounds);

                    var notes = bars.SelectMany(m => m.GetChannelBar(0)?.Events ?? Enumerable.Empty<ChannelEvent>())
                        .OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
                    Assert.Equal(row.Length, notes.Count);

                    // The first bar's noteheads stand inside the staff, left to right.
                    double lastX = double.NegativeInfinity;
                    foreach (var note in notes.Take(4))
                    {
                        Assert.True(staff.TryNoteheadCenter(note, out double x, out double y), "a notehead was not engraved");
                        var c = staff.RenderToControlPoint(x, y);
                        Assert.InRange(c.X, 0, staff.ActualWidth);
                        Assert.InRange(c.Y, 0, staff.ActualHeight);
                        Assert.True(c.X > lastX);
                        lastX = c.X;

                        // The staff position's NATURAL pitch: a sharp or flat reads a step off.
                        Assert.True(staff.TryPitchAt(c, out int midi, out _), "no pitch read at a notehead");
                        Assert.InRange(midi, note.MidiNoteNum - 2, note.MidiNoteNum + 2);
                    }
                }
                finally
                {
                    window.Close();
                }
            });
        }
    }
}
