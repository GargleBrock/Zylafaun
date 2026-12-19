using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Notation;
using Zylafaun.ViewModels;
using Zylafaun.Views;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D515 fourth amendment (his words 2026-12-19: "I want the notation roll to scroll the
    /// selected note into view with its entire set of staves to which it belongs shown.").
    /// </summary>
    [Collection(PianoRollWindowAloneCollection.Name)]
    public class NotationLineInViewTests
    {
        [Theory]
        // Whole in view, at its very edges too: nothing moves.
        [InlineData(300, 500, 310, 320, 250, 400, 250)]
        [InlineData(300, 500, 310, 320, 300, 200, 300)]
        // Cut at the foot, cut at the top, or out of view altogether: brought to the middle.
        [InlineData(300, 500, 310, 320, 0, 400, 200)]
        [InlineData(300, 500, 480, 490, 350, 400, 200)]
        [InlineData(3000, 3200, 3010, 3020, 0, 400, 2900)]
        // The first and the last line go no farther than the score's ends.
        [InlineData(40, 240, 50, 60, 900, 400, 0)]
        [InlineData(4800, 4990, 4900, 4910, 0, 400, 4600)]
        // Taller than the view: from its top, or as far down as its note needs.
        [InlineData(1000, 1600, 1050, 1060, 0, 400, 1000)]
        [InlineData(1000, 1600, 1500, 1510, 0, 400, 1134)]
        // A view already full of that line, the note in it: nothing moves.
        [InlineData(1000, 1600, 1500, 1510, 1150, 400, 1150)]
        public void The_whole_line_is_brought_into_view(double top, double bottom, double noteTop, double noteBottom,
            double offset, double viewport, double expected)
            => Assert.Equal(expected, NotationLineInView.OffsetFor(top, bottom, noteTop, noteBottom, offset, viewport, 4600), 6);

        /// <summary>
        /// The steps of a click on a note's sphere in the Navigator: the score is loaded into
        /// the Notation again, the note selected, the cursor moved to it. In a window just
        /// opened the score is laid out twice (its scroll bar narrows the view), which used to
        /// leave the view at the top of the score.
        /// </summary>
        [Fact]
        public void A_note_chosen_elsewhere_is_shown_with_every_staff_of_its_line()
        {
            RunOnStaThread(() =>
            {
                var piece = Composition.CreateTestComposition();
                var vm = new PianoRollViewModel { Composition = piece };
                var view = new NotationView();
                var window = new Window
                {
                    Left = -4000, Top = -4000, Width = 900, Height = 420,
                    ShowActivated = false, ShowInTaskbar = false, Content = view
                };
                window.Show();
                try
                {
                    var host = (AlphaTabEngineHost)view.FindName("NotationHost");
                    var scroll = (ScrollViewer)view.FindName("NotationScroll");
                    var channels = piece.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
                    ZyNote NoteAt(int measure, int voice)
                        => piece.Measures.Skip(measure).Select(m => m.GetChannelBar(channels[voice])?.Events.OfType<ZyNote>().LastOrDefault())
                                .First(n => n != null)!;

                    string Place(ZyNote note, out bool whole)
                    {
                        whole = false;
                        int bar = piece.Measures.ToList().FindIndex(m => channels.Any(c => m.GetChannelBar(c)?.Events.Contains(note) == true));
                        var line = host.Bounds?.StaffSystems.FirstOrDefault(s => s.Bars.Any(b => (int)b.Index == bar));
                        if (line == null) return $"bar {bar + 1} is not drawn";
                        double top = line.VisualBounds.Y - NotationSpanLanes.Height - NotationSpanLanes.MeasureLaneHeight + 12;
                        double bottom = line.VisualBounds.Y + line.VisualBounds.H + 12;
                        whole = top >= scroll.VerticalOffset - 1 && bottom <= scroll.VerticalOffset + scroll.ViewportHeight + 1;
                        return $"bar {bar + 1}: its line {top:0}..{bottom:0}, the view {scroll.VerticalOffset:0}..{scroll.VerticalOffset + scroll.ViewportHeight:0}";
                    }

                    void ClickInTheNavigator(ZyNote note)
                    {
                        var before = host.Bounds;
                        view.LoadFromPianoRoll(vm);
                        vm.SelectedNote = note;
                        view.BringSelectionIntoView();
                        view.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => vm.CursorChronon = note.AbsoluteStartTime));
                        PumpUntil(() => host.Bounds != null && !ReferenceEquals(host.Bounds, before) && host.IsSettled, 20000);
                        for (int i = 0; i < 4; i++) PumpIdle();
                        string place = Place(note, out bool whole);
                        Assert.True(host.IsSettled, "the score should be laid out");
                        Assert.True(whole, place);
                    }

                    ClickInTheNavigator(NoteAt(30, 1));   // a window just opened
                    ClickInTheNavigator(NoteAt(8, 0));    // standing open, back toward the start
                    var last = NoteAt(45, 1);
                    ClickInTheNavigator(last);
                    scroll.ScrollToVerticalOffset(0);     // the user scrolls away, and clicks the same note again
                    PumpIdle();
                    Place(last, out bool stillWhole);
                    Assert.False(stillWhole, "scrolled to the top, the last line should be out of view");
                    ClickInTheNavigator(last);

                    // Once shown, the place is the user's: his own scroll stands.
                    scroll.ScrollToVerticalOffset(0);
                    for (int i = 0; i < 4; i++) PumpIdle();
                    Assert.Equal(0, scroll.VerticalOffset, 3);
                }
                finally
                {
                    view.Shutdown();
                    window.Close();
                }
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? error = null;
            var t = new Thread(() =>
            {
                try { EnsureApplicationResources(); body(); }
                catch (Exception ex) { error = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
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

        private static void PumpIdle()
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
            Dispatcher.PushFrame(frame);
        }

        private static bool PumpUntil(Func<bool> done, int timeoutMs)
        {
            var clock = Stopwatch.StartNew();
            while (!done() && clock.ElapsedMilliseconds < timeoutMs)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(5);
            }
            return done();
        }
    }
}
