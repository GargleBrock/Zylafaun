using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Zylafaun.Services.Help
{
    // (CaptureOnScreen, below, is the reliable path: it grabs the control's actual pixels
    // from the screen, matching exactly what the user sees, for every control type.)
    /// <summary>
    /// Renders a live WPF <see cref="FrameworkElement"/> (typically a toolbar control) to a PNG file.
    /// Built as a reusable utility because help content across the project illustrates individual
    /// controls with their own rendered image. Rendering is on-demand and cached: if the target PNG
    /// already exists it is left untouched unless <paramref name="force"/> is set.
    /// </summary>
    public static class ControlImageRenderer
    {
        /// <summary>
        /// Render <paramref name="element"/> to a PNG at <paramref name="targetPath"/>.
        /// Returns true if a file exists at the path afterwards (freshly written or already cached).
        /// </summary>
        /// <param name="element">The element to capture. Must be part of a loaded visual tree, or
        /// sized/arranged enough to have a non-zero render size.</param>
        /// <param name="targetPath">Absolute path of the PNG to write.</param>
        /// <param name="scale">Pixel scale (DPI multiplier). 2.0 gives a crisp image on high-DPI displays.</param>
        /// <param name="background">Optional background painted behind the element (PNG is otherwise transparent).</param>
        /// <param name="force">When true, re-render even if the target file already exists.</param>
        public static bool Render(
            FrameworkElement element,
            string targetPath,
            double scale = 2.0,
            Brush? background = null,
            bool force = false,
            double padding = 6.0)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            if (string.IsNullOrWhiteSpace(targetPath)) throw new ArgumentException("Target path required.", nameof(targetPath));

            try
            {
                if (!force && File.Exists(targetPath))
                    return true;

                // Ensure the element has a render size. If it is already in a loaded visual tree
                // its ActualWidth/Height are valid; otherwise measure/arrange against its desired size.
                double width = element.ActualWidth;
                double height = element.ActualHeight;

                if (width <= 0 || height <= 0)
                {
                    element.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    element.Arrange(new Rect(element.DesiredSize));
                    element.UpdateLayout();
                    width = element.ActualWidth;
                    height = element.ActualHeight;
                }

                if (width <= 0 || height <= 0)
                    return false;

                // Pad around the control so it reads as a distinct chip against the help page,
                // and so its own (often dark) background does not bleed to the image edge.
                double totalW = width + padding * 2;
                double totalH = height + padding * 2;

                int pxW = (int)Math.Ceiling(totalW * scale);
                int pxH = (int)Math.Ceiling(totalH * scale);

                var bitmap = new RenderTargetBitmap(pxW, pxH, 96 * scale, 96 * scale, PixelFormats.Pbgra32);

                // Render through a VisualBrush rather than RenderTargetBitmap.Render(element) directly.
                // A direct Render captures only the element's own drawing layer, which comes out blank
                // or partial for templated controls (ComboBox, ToggleButton, TextBox) whose visible
                // appearance is produced by template/child layers. A VisualBrush captures the element's
                // complete composited appearance, so every control type renders faithfully.
                var fullBounds = new Rect(0, 0, totalW, totalH);
                var controlBounds = new Rect(padding, padding, width, height);
                var brush = new VisualBrush(element)
                {
                    Stretch = Stretch.None,
                    AlignmentX = AlignmentX.Left,
                    AlignmentY = AlignmentY.Top,
                    ViewboxUnits = BrushMappingMode.Absolute,
                    Viewbox = new Rect(0, 0, width, height)
                };

                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    if (background != null)
                        dc.DrawRectangle(background, null, fullBounds);
                    dc.DrawRectangle(brush, null, controlBounds);
                }

                bitmap.Render(visual);

                var dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var stream = File.Create(targetPath);
                encoder.Save(stream);

                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Captures <paramref name="element"/> by copying its actual pixels from the screen, exactly
        /// as the user sees it. This is the reliable path for templated controls (ComboBox, ToggleButton,
        /// styled Buttons) that an off-screen <see cref="Render"/> can leave blank. The element MUST be
        /// loaded, visible, and on-screen at the moment of capture, and not covered by another window.
        /// On-demand and cached: an existing PNG is reused unless <paramref name="force"/> is set.
        /// </summary>
        /// <param name="element">The on-screen control to capture.</param>
        /// <param name="targetPath">Absolute path of the PNG to write.</param>
        /// <param name="padding">Margin (in DIPs) added around the control in the saved image.</param>
        /// <param name="paddingColor">Fill colour of that margin. When null (the default) the padding is
        /// left transparent, so the control sits directly on whatever background shows it.</param>
        /// <param name="force">When true, re-capture even if the target file already exists.</param>
        public static bool CaptureOnScreen(
            FrameworkElement element,
            string targetPath,
            double padding = 6.0,
            System.Drawing.Color? paddingColor = null,
            bool force = false)
        {
            if (element == null) throw new ArgumentNullException(nameof(element));
            if (string.IsNullOrWhiteSpace(targetPath)) throw new ArgumentException("Target path required.", nameof(targetPath));

            try
            {
                if (!force && File.Exists(targetPath))
                    return true;

                if (!element.IsVisible || element.ActualWidth <= 0 || element.ActualHeight <= 0)
                    return false;

                // Top-left and bottom-right of the element in physical screen pixels.
                Point topLeft = element.PointToScreen(new Point(0, 0));
                Point bottomRight = element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight));

                int sx = (int)Math.Floor(Math.Min(topLeft.X, bottomRight.X));
                int sy = (int)Math.Floor(Math.Min(topLeft.Y, bottomRight.Y));
                int sw = (int)Math.Ceiling(Math.Abs(bottomRight.X - topLeft.X));
                int sh = (int)Math.Ceiling(Math.Abs(bottomRight.Y - topLeft.Y));
                if (sw <= 0 || sh <= 0) return false;

                int pad = (int)Math.Round(padding);

                using var bmp = new System.Drawing.Bitmap(sw + pad * 2, sh + pad * 2);
                using (var g = System.Drawing.Graphics.FromImage(bmp))
                {
                    // Only paint a padding background when a colour is given; otherwise the padding
                    // stays transparent so the control sits directly on the help page.
                    if (paddingColor is System.Drawing.Color bg)
                    {
                        using var fill = new System.Drawing.SolidBrush(bg);
                        g.FillRectangle(fill, 0, 0, bmp.Width, bmp.Height);
                    }
                    // Copy the control's pixels from the screen into the padded image.
                    g.CopyFromScreen(sx, sy, pad, pad, new System.Drawing.Size(sw, sh));
                }

                var dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                bmp.Save(targetPath, System.Drawing.Imaging.ImageFormat.Png);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
