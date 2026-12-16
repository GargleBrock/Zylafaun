using System;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The notation window's access to alphaTab's own music font (Bravura, SIL OFL,
    /// embedded in AlphaTab.dll as <c>AlphaTab.Platform.Skia.Bravura.otf</c>). Used to
    /// draw the selected note's marker as the REAL notehead glyph in the selection
    /// color, fitted exactly over the engraved head — the same shape the renderer drew,
    /// so the marking looks engraved while remaining overlay-drawn (no re-render per
    /// click; his 2026-09-08 rulings: no stall, and no ring).
    /// </summary>
    public static class BravuraGlyphs
    {
        // SMuFL notehead codepoints (private use area; escapes keep the source readable).
        private const string NoteheadDoubleWhole = "\uE0A0";
        private const string NoteheadWhole = "\uE0A2";
        private const string NoteheadHalf = "\uE0A3";
        private const string NoteheadBlack = "\uE0A4";

        private static FontFamily? _bravura;
        private static bool _loadTried;

        /// <summary>The Bravura font family, extracted from the alphaTab assembly on
        /// first use; null when extraction or loading failed (callers fall back).</summary>
        public static FontFamily? TryGetBravura()
        {
            if (_loadTried) return _bravura;
            _loadTried = true;
            try
            {
                string dir = Path.Combine(AppContext.BaseDirectory, "Fonts");
                string file = Path.Combine(dir, "Bravura.otf");
                if (!File.Exists(file))
                {
                    Directory.CreateDirectory(dir);
                    var asm = typeof(AlphaTab.Settings).Assembly;
                    using var src = asm.GetManifestResourceStream("AlphaTab.Platform.Skia.Bravura.otf");
                    if (src == null) return null;
                    using var dst = File.Create(file);
                    src.CopyTo(dst);
                }
                _bravura = new FontFamily(new Uri(dir + Path.DirectorySeparatorChar), "./#Bravura");
            }
            catch
            {
                _bravura = null;
            }
            return _bravura;
        }

        /// <summary>
        /// The notehead glyph for a beat duration as filled geometry, scaled and
        /// translated so its ink exactly covers <paramref name="target"/> (the head's
        /// rectangle from the bounds tables). Hollow heads keep their holes — the fill
        /// rule of the glyph outline preserves them. Null when the font is unavailable
        /// or the glyph produced no ink.
        /// </summary>
        public static Geometry? NoteheadGeometry(AlphaTab.Model.Duration duration, Rect target)
        {
            var family = TryGetBravura();
            if (family == null || target.Width <= 0 || target.Height <= 0) return null;
            try
            {
                // His order 2026-09-08: the whole-note mask sat one pixel left of the
                // engraved head — shift it right by one pixel.
                if (duration == AlphaTab.Model.Duration.Whole)
                    target = new Rect(target.X + 1.0, target.Y, target.Width, target.Height);

                string glyph = duration switch
                {
                    AlphaTab.Model.Duration.QuadrupleWhole => NoteheadDoubleWhole,
                    AlphaTab.Model.Duration.DoubleWhole => NoteheadDoubleWhole,
                    AlphaTab.Model.Duration.Whole => NoteheadWhole,
                    AlphaTab.Model.Duration.Half => NoteheadHalf,
                    _ => NoteheadBlack
                };

                var text = new FormattedText(
                    glyph,
                    System.Globalization.CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight,
                    new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
                    100.0,
                    Brushes.Black,
                    1.0);
                var geometry = text.BuildGeometry(new Point(0, 0));
                var ink = geometry.Bounds;
                if (ink.IsEmpty || ink.Width <= 0 || ink.Height <= 0) return null;

                // Map the glyph's ink box onto the target rectangle. The renderer drew
                // this same glyph, so the aspect ratios already agree; the exact-fill
                // mapping guarantees the black head underneath is fully covered.
                var transform = new TransformGroup();
                transform.Children.Add(new TranslateTransform(-ink.X, -ink.Y));
                transform.Children.Add(new ScaleTransform(target.Width / ink.Width, target.Height / ink.Height));
                transform.Children.Add(new TranslateTransform(target.X, target.Y));
                geometry.Transform = transform;
                geometry.Freeze();
                return geometry;
            }
            catch
            {
                return null;
            }
        }
    }
}
