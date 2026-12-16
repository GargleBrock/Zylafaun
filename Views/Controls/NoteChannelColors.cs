using System;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// THE per-channel note colors — the golden-angle hue rotation the piano
    /// roll's <see cref="NoteChannelLane"/> has always drawn its note
    /// rectangles with, promoted to a shared helper (2026-08-04, ruling D100)
    /// so other surfaces can mark a note with the color of the channel that
    /// holds it. The first caller outside the lane is the cursor-chord
    /// window's root-position column. Deterministic: the same channel index
    /// always yields the same color everywhere.
    /// </summary>
    public static class NoteChannelColors
    {
        private const double GoldenAngle = 137.508;
        private const double FillLightness = 0.56;
        private const double StrokeLightness = 0.36;
        private const double Saturation = 0.88;

        /// <summary>The fill color the piano roll paints this channel's notes with.</summary>
        public static Color FillColor(int channel)
            => HslToRgb(((channel * GoldenAngle) % 360 + 360) % 360, Saturation, FillLightness);

        /// <summary>The outline color the piano roll strokes this channel's notes with.</summary>
        public static Color StrokeColor(int channel)
            => HslToRgb(((channel * GoldenAngle) % 360 + 360) % 360,
                Math.Min(1.0, Saturation * 0.95), StrokeLightness);

        /// <summary>
        /// THE highlight color (2026-08-07, his ruling): white. A selected note is
        /// drawn solid white with a white outline. A selected rest or artifact keeps
        /// its own vertical-bar pattern and fills the gaps between the bars with this
        /// white, so it still reads as a rest (white bars) or an artifact (grey bars)
        /// while showing that it is selected. Those two bar colors were yellow and
        /// cyan, and the gaps black, until D265 (2026-08-29).
        ///
        /// It replaced yellow, which asset mode could not use as a highlight because
        /// asset-mode notes were themselves drawn white — the two collided. Asset
        /// mode moved off white in the same change; see <see cref="AssetModeNoteFill"/>.
        /// </summary>
        public static Color HighlightColor => Colors.White;

        /// <summary>The default fill for an asset-mode note: channel 0's color.</summary>
        /// <remarks>
        /// Asset mode composes into channel 0 of an input workspace, so channel 0's
        /// own color is the natural stand-in for the white these notes used to be
        /// drawn in. It is a strong red, distinct from the white highlight, from the
        /// white of rest bars, and from the grey of artifact bars.
        /// </remarks>
        public static Color DefaultAssetModeNoteFill => FillColor(0);

        private static Color _assetModeNoteFill = DefaultAssetModeNoteFill;

        /// <summary>
        /// The fill the piano roll paints an asset-mode (input workspace) note with.
        /// Settable, because it is a user preference: Settings ▸ Asset Mode Note
        /// Colour writes it here and persists it as
        /// <c>SharedSettings.AssetModeNoteColor</c>. The border stays the same grey
        /// these notes have always carried, whatever fill is chosen.
        /// </summary>
        public static Color AssetModeNoteFill
        {
            get => _assetModeNoteFill;
            set => _assetModeNoteFill = value;
        }

        /// <summary>The grey border an asset-mode note carries, whatever its fill.</summary>
        public static Color AssetModeNoteStroke => Color.FromRgb(120, 120, 120);

        private static Color HslToRgb(double hDeg, double s, double l)
        {
            double h = (hDeg % 360) / 360.0; double r = l, g = l, b = l;
            if (s > 0.00001)
            {
                double q = l < 0.5 ? l * (1 + s) : l + s - l * s; double p = 2 * l - q;
                r = HueToRgb(p, q, h + 1.0 / 3.0); g = HueToRgb(p, q, h); b = HueToRgb(p, q, h - 1.0 / 3.0);
            }
            return Color.FromRgb((byte)Math.Round(r * 255), (byte)Math.Round(g * 255), (byte)Math.Round(b * 255));
        }

        private static double HueToRgb(double p, double q, double t)
        {
            if (t < 0) t += 1; if (t > 1) t -= 1; if (t < 1.0 / 6.0) return p + (q - p) * 6 * t; if (t < 1.0 / 2.0) return q; if (t < 2.0 / 3.0) return p + (q - p) * (2.0 / 3.0 - t) * 6; return p;
        }
    }
}
