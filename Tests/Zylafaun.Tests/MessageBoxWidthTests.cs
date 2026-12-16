using System;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Xunit;
using Zylafaun.Views;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D427 (his order 2026-11-02): a message box is a quarter of its screen wide, whatever
    /// its text, and as tall as its text. The boxes get their window handle here without
    /// being shown, so nothing appears on screen.
    /// </summary>
    public class MessageBoxWidthTests
    {
        [Theory]
        [InlineData(1706.67, 427)]   // his 4K screens at 225%
        [InlineData(1920, 480)]
        [InlineData(1000, 280)]      // a quarter would be 250: the floor holds the buttons
        public void The_width_is_a_quarter_of_the_screen_never_under_the_floor(double screen, double expected)
            => Assert.Equal(expected, MessageBoxWidth.WidthFor(screen));

        [Fact]
        public void A_message_box_takes_a_quarter_of_its_screen_whatever_its_text_and_grows_down()
        {
            RunOnStaThread(() =>
            {
                var shortBox = new MessageBoxLite { Message = "Saved.", Caption = "Save" };
                var longBox = new MessageBoxLite { Message = string.Join(" ", new string[120]).Replace(" ", "a long message ") , Caption = "Save" };
                try
                {
                    new WindowInteropHelper(shortBox).EnsureHandle();
                    new WindowInteropHelper(longBox).EnsureHandle();
                    double expected = MessageBoxWidth.WidthFor(MonitorWorkArea.For(shortBox).Width);

                    Assert.Equal(SizeToContent.Height, shortBox.SizeToContent);
                    Assert.Equal(expected, shortBox.Width);
                    Assert.Equal(expected, longBox.Width);
                    Assert.Equal(MonitorWorkArea.For(longBox).Height, longBox.MaxHeight);

                    // A window never shown does not measure itself; its frame inside does.
                    double ShownHeight(MessageBoxLite box)
                    {
                        box.ApplyTemplate();
                        Pump();
                        var frame = (UIElement)System.Windows.Media.VisualTreeHelper.GetChild(box, 0);
                        frame.Measure(new Size(box.Width, double.PositiveInfinity));
                        return frame.DesiredSize.Height;
                    }
                    double shortHeight = ShownHeight(shortBox), longHeight = ShownHeight(longBox);
                    Assert.True(longHeight > shortHeight + 100, $"short {shortHeight}, long {longHeight}");
                    Assert.True(longHeight <= longBox.MaxHeight);
                }
                finally
                {
                    shortBox.Close();
                    longBox.Close();
                }
            });
        }

        [Fact]
        public void The_save_or_discard_box_is_sized_the_same_way()
        {
            RunOnStaThread(() =>
            {
                var box = new SaveClearConfirmDialog();
                try
                {
                    new WindowInteropHelper(box).EnsureHandle();
                    Assert.Equal(SizeToContent.Height, box.SizeToContent);
                    Assert.Equal(MessageBoxWidth.WidthFor(MonitorWorkArea.For(box).Width), box.Width);
                }
                finally { box.Close(); }
            });
        }

        private static void Pump()
        {
            var frame = new System.Windows.Threading.DispatcherFrame();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
                System.Windows.Threading.DispatcherPriority.ContextIdle, new Action(() => frame.Continue = false));
            System.Windows.Threading.Dispatcher.PushFrame(frame);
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
