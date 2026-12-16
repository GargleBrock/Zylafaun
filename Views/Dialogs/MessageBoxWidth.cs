using System;
using System.Windows;

namespace Zylafaun.Views.Dialogs
{
    /// <summary>
    /// A message box's size (D427, his order 2026-11-02): its width fixed at a quarter of
    /// the width of the screen it appears on, its height following the text. Until then a
    /// box grew sideways with its text, from 280 to 560 wide, and the text scrolled past
    /// 420 high. Called from each message box's OnSourceInitialized, when the window has a
    /// handle (so its DIP scale can be read) and before its first layout.
    /// </summary>
    internal static class MessageBoxWidth
    {
        /// <summary>The share of the screen's width a message box takes.</summary>
        internal const double ScreenShare = 0.25;

        /// <summary>The narrowest a box is made, on a screen too small for a quarter of it
        /// to hold a box's buttons.</summary>
        internal const double Floor = 280;

        internal static void Apply(Window box)
        {
            Rect area = ScreenOf(box);
            if (area.Width <= 0 || area.Height <= 0) return;
            box.SizeToContent = SizeToContent.Height;
            box.Width = WidthFor(area.Width);
            box.MinWidth = 0;
            box.MaxWidth = double.PositiveInfinity;
            // The height follows the text up to the screen's own; past that the text scrolls.
            box.MaxHeight = area.Height;
        }

        /// <summary>A quarter of <paramref name="screenWidth"/>, never under <see cref="Floor"/>.</summary>
        internal static double WidthFor(double screenWidth)
            => Math.Max(Floor, Math.Round(screenWidth * ScreenShare));

        /// <summary>The working area of the screen the box will stand on: the cursor's,
        /// for a box placed by the cursor (NearInvocationPlacement), otherwise its owner's,
        /// otherwise its own.</summary>
        private static Rect ScreenOf(Window box)
        {
            if (box.WindowStartupLocation == WindowStartupLocation.Manual
                && NearInvocationPlacement.TryGetCursorPos(out var cursor))
                return MonitorWorkArea.ForPhysicalPoint(cursor, box);
            return MonitorWorkArea.For(box.Owner ?? box);
        }
    }
}
