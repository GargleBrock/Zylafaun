using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using Xunit;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The Motivic Row Studio's span box (D453): it opens showing the span's tag,
    /// repetitions, transposition and direction; the toggle reports at once; a pick on
    /// the list closes the box first and then reports; Esc closes it discarded.
    /// </summary>
    public class SpanEditBoxTests
    {
        [Fact]
        public void TheBoxShowsTheSpan_TheToggleReportsAtOnce_AndAPickClosesThenReports()
        {
            RunOnStaThread(() =>
            {
                var box = new SpanEditBox("Fred", 2, 3, isPlayReversed: true)
                {
                    Left = -20000, Top = -20000, ShowActivated = false,
                };
                Assert.Equal("Fred", box.TagText);
                Assert.Equal("2", box.RepsText);
                Assert.Equal("+3", box.TransText);
                Assert.True(box.IsPlayReversed);
                Assert.False(box.ShowTitleBar);
                Assert.Equal(SpanEditBox.BoxWidth, box.Width);

                var order = new List<string>();
                box.DirectionToggled += (_, __) => order.Add("toggled " + (box.IsPlayReversed ? "←" : "→"));
                box.Closed += (_, __) => order.Add("closed " + box.TagText);
                box.ActionPicked += (_, a) => order.Add("picked " + a);

                box.Show();
                try
                {
                    box.TagText = "Fred edited";
                    box.Pick(SpanBoxAction.ApplyRhythm);
                }
                finally
                {
                    if (box.IsLoaded) box.Close();
                }

                Assert.Equal(new[] { "closed Fred edited", "picked ApplyRhythm" }, order);
                Assert.False(box.Discarded);
            });
        }

        [Fact]
        public void EscClosesTheBoxDiscarded_AndTheTransFieldShowsSignedDigits()
        {
            RunOnStaThread(() =>
            {
                Assert.Equal("-2", SpanEditBox.TransGlyph(-2));
                Assert.Equal("0", SpanEditBox.TransGlyph(0));
                Assert.Equal("→", SpanEditBox.DirectionGlyph(false));
                Assert.Equal("←", SpanEditBox.DirectionGlyph(true));

                var box = new SpanEditBox("", 1, 0, isPlayReversed: false)
                {
                    Left = -20000, Top = -20000, ShowActivated = false,
                };
                bool picked = false;
                box.ActionPicked += (_, __) => picked = true;
                box.Show();
                try
                {
                    var source = PresentationSource.FromVisual(box);
                    Assert.NotNull(source);
                    box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source!, 0, Key.Escape)
                    {
                        RoutedEvent = Keyboard.PreviewKeyDownEvent,
                    });
                    Assert.True(box.Discarded, "Esc did not discard the box");
                    Assert.False(box.IsVisible, "Esc did not close the box");
                    Assert.False(picked);
                }
                finally
                {
                    if (box.IsVisible) box.Close();
                }
            });
        }

        private static void RunOnStaThread(ThreadStart body)
        {
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try { body(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
