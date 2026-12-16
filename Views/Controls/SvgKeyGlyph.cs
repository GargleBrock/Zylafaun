using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Packaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;
using SharpVectors.Converters;
using SharpVectors.Renderers.Wpf;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// A keypad key face drawn from one of his SVG files (D431 first amendment: "On the
    /// keypad 7 key place the glyph TieRight.svg on it").
    ///
    /// The file's SHAPE is used and not its colors: it is the opacity mask of a rectangle
    /// filled with the key's own Foreground, so the glyph is white on the dark key as the
    /// text glyphs are, and goes black-on-white with them in the press flash. The file is
    /// read at run time, so an edit to it reaches the key at the next build without
    /// anything being copied out by hand.
    /// </summary>
    public static class SvgKeyGlyph
    {
        private static readonly Dictionary<string, Drawing?> Loaded = new();

        /// <summary>
        /// The glyph of the SVG at <paramref name="resourcePath"/> (a path inside the
        /// program, such as "Resources/Btn pngs/TieRight.svg"), scaled to
        /// <paramref name="height"/> with its proportions kept. An empty element when the
        /// file cannot be read; the Inspector log says which.
        /// </summary>
        public static FrameworkElement Create(string resourcePath, double height)
        {
            Drawing? drawing = Load(resourcePath);
            if (drawing == null || drawing.Bounds.IsEmpty || drawing.Bounds.Height <= 0)
                return new Border();

            Rect bounds = drawing.Bounds;
            var face = new Rectangle
            {
                Height = height,
                Width = height * bounds.Width / bounds.Height,
                OpacityMask = new DrawingBrush(drawing) { Stretch = Stretch.Uniform },
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            face.SetBinding(Shape.FillProperty, new Binding(nameof(Control.Foreground))
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1),
                FallbackValue = Brushes.White,
            });
            return face;
        }

        /// <summary>
        /// The file's drawing, read once and kept; null when it cannot be read.
        ///
        /// SharpVectors is called directly, not through <c>IconLoader</c>: that loader looks
        /// its reader up by an assembly name the package does not have ("SharpVectors.Wpf";
        /// the reader is in SharpVectors.Converters.Wpf), so it returns null for every file —
        /// found 2026-11-03, left as it is. The path names this program's assembly
        /// (";component"), which resolves with no window open as well as in the program.
        /// </summary>
        internal static Drawing? Load(string resourcePath)
        {
            if (Loaded.TryGetValue(resourcePath, out var known)) return known;

            Drawing? drawing = null;
            try
            {
                _ = PackUriHelper.UriSchemePack;   // registers "pack:" where no Application has
                string assembly = typeof(SvgKeyGlyph).Assembly.GetName().Name!;
                var uri = new Uri($"pack://application:,,,/{assembly};component/{resourcePath}", UriKind.Absolute);
                using Stream? stream = Application.GetResourceStream(uri)?.Stream;
                if (stream != null)
                {
                    var reader = new FileSvgReader(new WpfDrawingSettings { IncludeRuntime = false, TextAsGeometry = true });
                    drawing = reader.Read(stream);
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Keypad", $"Glyph file {resourcePath}: {ex.Message}");
            }

            if (drawing == null)
                TraceLogger.LogInspectorEvent("Keypad", $"Glyph file {resourcePath} could not be read; its key is left blank.");
            else if (drawing.CanFreeze)
                drawing.Freeze();

            Loaded[resourcePath] = drawing;
            return drawing;
        }
    }
}
