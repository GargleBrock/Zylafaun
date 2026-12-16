using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D579 (2026-12-13): the crosshair pointers of the piano roll and of the Notation. Each has
    /// the length and the width of the Windows crosshair at the screen's scale, so the pointer
    /// changes its colours and not its size when Ctrl goes down.
    /// </summary>
    internal static class CrosshairCursors
    {
        private static readonly Dictionary<(Color Vertical, Color Horizontal, Color? Edge, int Size), Cursor> Built = new();

        /// <summary>The red of the horizontal line while Ctrl is held.</summary>
        internal static readonly Color CreateRed = Color.FromRgb(0xFF, 0x20, 0x20);

        /// <summary>
        /// Ctrl is held and a click writes a note: the vertical line in the house highlight
        /// colour, the horizontal line red. A thin black edge keeps the teal readable on the
        /// Notation's light ground; on the roll's dark ground it does not show.
        /// </summary>
        internal static Cursor CreateNote(FrameworkElement on)
            => Get(on, HighlightColor(on), CreateRed, Colors.Black);

        /// <summary>
        /// The plain crosshair for a light ground. The Windows crosshair is near white
        /// (#F2F4F3, measured 2026-12-13) and does not show on the Notation's #F7F7F7.
        /// </summary>
        internal static Cursor OnLightGround(FrameworkElement on) => Get(on, Colors.Black, Colors.Black, null);

        private static Color HighlightColor(FrameworkElement on)
            => on.TryFindResource("ZySplitBorderHighlightColor") is Color c ? c : Color.FromRgb(0x02, 0xD1, 0xD4);

        private static Cursor Get(FrameworkElement on, Color vertical, Color horizontal, Color? edge)
        {
            // The pointer's side in screen pixels: 32 at 100%, 64 at 225%.
            int size = (int)Math.Round(SystemParameters.CursorWidth * VisualTreeHelper.GetDpi(on).DpiScaleX);
            size = Math.Clamp(size, 32, 256) & ~1;
            var key = (vertical, horizontal, edge, size);
            lock (Built)
            {
                if (!Built.TryGetValue(key, out var cursor))
                {
                    try { cursor = FromPicture(Draw(vertical, horizontal, edge, size), size / 2); }
                    catch { cursor = Cursors.Cross; }
                    Built[key] = cursor;
                }
                return cursor;
            }
        }

        /// <summary>The crosshair's picture, <paramref name="size"/> screen pixels square, every edge on a pixel.</summary>
        internal static BitmapSource Draw(Color vertical, Color horizontal, Color? edge, int size)
        {
            double centre = size / 2;
            double half = Math.Round(size * 0.3125);              // 20 of 64, as the Windows crosshair
            double thick = Math.Max(2, Math.Round(size / 32.0) * 2);   // 4 of 64
            var down = new Rect(centre - thick / 2, centre - half, thick, 2 * half);
            var across = new Rect(centre - half, centre - thick / 2, 2 * half, thick);

            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                if (edge is { } outline)
                {
                    var brush = new SolidColorBrush(outline);
                    dc.DrawRectangle(brush, null, Rect.Inflate(down, 1, 1));
                    dc.DrawRectangle(brush, null, Rect.Inflate(across, 1, 1));
                }
                dc.DrawRectangle(new SolidColorBrush(horizontal), null, across);
                dc.DrawRectangle(new SolidColorBrush(vertical), null, down);
            }
            var picture = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            picture.Render(visual);
            return picture;
        }

        /// <summary>
        /// A pointer from a square picture: a .cur file in memory (one entry, its picture a PNG,
        /// as Windows has read since Vista), shown at the picture's own size in screen pixels.
        /// </summary>
        internal static Cursor FromPicture(BitmapSource picture, int hotSpot)
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(picture));
            using var png = new MemoryStream();
            encoder.Save(png);
            byte[] bytes = png.ToArray();
            byte side = (byte)(picture.PixelWidth >= 256 ? 0 : picture.PixelWidth);   // 0 says 256

            using var cur = new MemoryStream();
            using (var w = new BinaryWriter(cur, System.Text.Encoding.Default, leaveOpen: true))
            {
                w.Write((ushort)0);                                  // reserved
                w.Write((ushort)2);                                  // a cursor
                w.Write((ushort)1);                                  // one picture
                w.Write(side); w.Write(side);                        // width, height
                w.Write((byte)0);                                    // no palette
                w.Write((byte)0);                                    // reserved
                w.Write((ushort)hotSpot); w.Write((ushort)hotSpot);  // the point it points with
                w.Write((uint)bytes.Length);
                w.Write((uint)22);                                   // where the picture begins
                w.Write(bytes);
            }
            cur.Position = 0;
            return new Cursor(cur);
        }
    }
}
