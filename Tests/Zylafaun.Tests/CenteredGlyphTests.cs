using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Xunit;
using Zylafaun.Views.Controls;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His report 2026-11-03: the "?" in the title bar of the keypads and of every dialog is
    /// not centered in its button. Measured at his 225% before the fix, in a 16x16 box: the
    /// dialogs' "?" 2 screen pixels low, their ⊝ 4 low, the keypad's "?" 16 left of centre.
    /// Each chrome button is drawn here at 216 dpi and its ink must stand within one screen
    /// pixel of the middle both ways. Nothing is shown on screen.
    /// </summary>
    public class CenteredGlyphTests
    {

        [Theory]
        [InlineData("?", true)]
        [InlineData("⊝", false)]
        public void A_glyph_in_the_chrome_box_is_centered_by_its_ink(string text, bool bold)
        {
            RunOnStaThread(() =>
            {
                var box = new Border
                {
                    Width = 16, Height = 16,
                    Background = Brushes.Black, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1),
                    SnapsToDevicePixels = true,
                    Child = new CenteredGlyph
                    {
                        Text = text, FontSize = 10, Foreground = Brushes.White,
                        FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                    },
                };
                box.Measure(new Size(16, 16));
                box.Arrange(new Rect(0, 0, 16, 16));
                AssertCentered(box, text);
            });
        }

        [Fact]
        public void The_keypad_title_bar_buttons_are_centered()
        {
            RunOnStaThread(() =>
            {
                var pad = new KeypadControl();
                pad.Measure(new Size(400, 600));
                pad.Arrange(new Rect(0, 0, 400, 600));
                Pump();
                AssertCentered((FrameworkElement)pad.FindName("KeypadHelpButton"), "keypad ?");
                AssertCentered((FrameworkElement)pad.FindName("KeypadTooltipsButton"), "keypad ⊝");
            });
        }

        [Fact]
        public void The_dialog_title_bar_buttons_are_centered()
        {
            RunOnStaThread(() =>
            {
                // A plain DialogLite: the message boxes hide their "?".
                var dialog = new DialogLiteWindow { DialogTitle = "Test", Width = 300, Height = 120 };
                try
                {
                    dialog.Style = (Style)dialog.FindResource(typeof(DialogLiteWindow));
                    new WindowInteropHelper(dialog).EnsureHandle();
                    dialog.ApplyTemplate();
                    Pump();
                    var frame = (FrameworkElement)VisualTreeHelper.GetChild(dialog, 0);
                    frame.Measure(new Size(dialog.Width, dialog.Height));
                    frame.Arrange(new Rect(frame.DesiredSize));
                    Pump();
                    AssertCentered((FrameworkElement)dialog.Template.FindName("HelpButton", dialog), "dialog ?");
                    AssertCentered((FrameworkElement)dialog.Template.FindName("HelpCardsButton", dialog), "dialog ⊝");
                }
                finally { dialog.Close(); }
            });
        }

        /// <summary>
        /// Draws the button at 216 dpi and checks the lit pixels' margins. The buttons are 16
        /// wide but 18 tall in the program: the house Button style's MinHeight outranks their
        /// Height of 16, and the glyph must be centered in the box as drawn.
        /// </summary>
        private static void AssertCentered(FrameworkElement button, string what)
        {
            double w = button.ActualWidth, h = button.ActualHeight;
            Assert.True(w >= 16 && h >= 16, $"{what}: laid out {w} x {h}");
            int across = (int)Math.Round(w * 2.25), down = (int)Math.Round(h * 2.25);
            // A VisualBrush draws its visual at the visual's offset within its parent.
            var shot = new DrawingVisual();
            using (var dc = shot.RenderOpen())
            {
                dc.DrawRectangle(new VisualBrush(button)
                {
                    Stretch = Stretch.Fill,
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(VisualTreeHelper.GetOffset(button).X, VisualTreeHelper.GetOffset(button).Y, w, h),
                }, null, new Rect(0, 0, w, h));
            }
            var bitmap = new RenderTargetBitmap(across, down, 216, 216, PixelFormats.Pbgra32);
            bitmap.Render(shot);
            var pixels = new byte[across * down * 4];
            bitmap.CopyPixels(pixels, across * 4, 0);

            int left = across, right = -1, top = down, bottom = -1;
            for (int y = 0; y < down; y++)
                for (int x = 0; x < across; x++)
                {
                    int at = (y * across + x) * 4;
                    if (Math.Max(pixels[at], Math.Max(pixels[at + 1], pixels[at + 2])) <= 60) continue;
                    left = Math.Min(left, x); right = Math.Max(right, x);
                    top = Math.Min(top, y); bottom = Math.Max(bottom, y);
                }
            Assert.True(right >= 0, $"{what}: nothing drawn in {across} x {down}");
            int gapLeft = left, gapRight = across - 1 - right, gapTop = top, gapBottom = down - 1 - bottom;
            Assert.True(Math.Abs(gapLeft - gapRight) <= 1 && Math.Abs(gapTop - gapBottom) <= 1,
                $"{what}: gaps left {gapLeft}, right {gapRight}, top {gapTop}, bottom {gapBottom} screen pixels");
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
