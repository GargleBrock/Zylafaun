using System;

namespace Zylafaun.Services.Colors
{
    /// <summary>
    /// The arithmetic of the color window's disk and brightness band (ruling D522). No WPF in
    /// it, so it runs with no window.
    /// <para>
    /// <b>The disk.</b> Hue runs round the disk and saturation along the radius: white at the
    /// center, the hue at full saturation on the rim. The three primaries stand a third of a
    /// turn apart, red at the top, green a third of a turn clockwise from it (lower right),
    /// blue a further third (lower left); the colors between blend them. Angles are measured
    /// in degrees clockwise from the top.
    /// </para>
    /// <para>
    /// <b>The band.</b> A ring round the disk shaded from white at the top to black at the
    /// bottom, falling the same way on both sides, so it has no seam: a full turn of the
    /// band's radius line goes white, down to black at the bottom, and back up to white.
    /// The brightness at an angle is (1 + cos angle) / 2.
    /// </para>
    /// <para>
    /// <b>The color.</b> Hue and saturation from the disk, brightness from the band:
    /// brightness 1 is the disk's own color, 0 is black.
    /// </para>
    /// </summary>
    public static class ColorWheel
    {
        /// <summary>The hue, 0 to 360, at an angle on the disk (clockwise from the top).</summary>
        public static double HueAt(double angleDegrees) => Wrap360(angleDegrees);

        /// <summary>The angle on the disk (clockwise from the top) where a hue stands.</summary>
        public static double AngleOfHue(double hue) => Wrap360(hue);

        /// <summary>The brightness, 0 to 1, at an angle on the band (clockwise from the top).</summary>
        public static double BrightnessAt(double bandAngleDegrees)
            => Math.Clamp((1.0 + Math.Cos(bandAngleDegrees * Math.PI / 180.0)) / 2.0, 0.0, 1.0);

        /// <summary>
        /// Where the band's radius line stands for a brightness: on the right-hand side,
        /// 0 degrees (the top, white) to 180 (the bottom, black). The left-hand side holds the
        /// same brightnesses in mirror.
        /// </summary>
        public static double BandAngleFor(double brightness)
            => Math.Acos(Math.Clamp(2.0 * brightness - 1.0, -1.0, 1.0)) * 180.0 / Math.PI;

        /// <summary>
        /// The angle, clockwise from the top in degrees, of a point given relative to the
        /// center with y growing downward (screen coordinates).
        /// </summary>
        public static double AngleOf(double dx, double dy)
            => Wrap360(Math.Atan2(dx, -dy) * 180.0 / Math.PI);

        /// <summary>The color of hue (0-360), saturation and brightness (0-1).</summary>
        public static RgbColor Compose(double hue, double saturation, double brightness)
        {
            double h = Wrap360(hue) / 60.0;
            double s = Math.Clamp(saturation, 0.0, 1.0);
            double v = Math.Clamp(brightness, 0.0, 1.0);
            double c = v * s;
            double x = c * (1.0 - Math.Abs(h % 2.0 - 1.0));
            double m = v - c;
            (double r, double g, double b) = (int)Math.Floor(h) switch
            {
                0 => (c, x, 0.0),
                1 => (x, c, 0.0),
                2 => (0.0, c, x),
                3 => (0.0, x, c),
                4 => (x, 0.0, c),
                _ => (c, 0.0, x),
            };
            return new RgbColor(ToByte(r + m), ToByte(g + m), ToByte(b + m));
        }

        /// <summary>
        /// The hue (0-360), saturation and brightness (0-1) of a color. A grey has no hue
        /// of its own; it reads as hue 0 (red, the top of the disk) at saturation 0.
        /// </summary>
        public static (double Hue, double Saturation, double Brightness) Decompose(RgbColor color)
        {
            double r = color.R / 255.0, g = color.G / 255.0, b = color.B / 255.0;
            double max = Math.Max(r, Math.Max(g, b));
            double min = Math.Min(r, Math.Min(g, b));
            double delta = max - min;
            double hue = 0.0;
            if (delta > 0)
            {
                if (max == r) hue = 60.0 * (((g - b) / delta) % 6.0);
                else if (max == g) hue = 60.0 * (((b - r) / delta) + 2.0);
                else hue = 60.0 * (((r - g) / delta) + 4.0);
            }
            double saturation = max <= 0 ? 0.0 : delta / max;
            return (Wrap360(hue), saturation, max);
        }

        /// <summary>
        /// Black or white, whichever stands out more on the color: black on a color whose
        /// relative luminance is above 0.179 (where the two give equal contrast), white
        /// otherwise. Used for the channel number standing in a patch.
        /// </summary>
        public static RgbColor TextOn(RgbColor color)
        {
            static double Linear(byte c)
            {
                double s = c / 255.0;
                return s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            }
            double luminance = 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
            return luminance > 0.179 ? new RgbColor(0, 0, 0) : new RgbColor(255, 255, 255);
        }

        private static double Wrap360(double degrees)
        {
            double d = degrees % 360.0;
            return d < 0 ? d + 360.0 : d;
        }

        private static byte ToByte(double unit) => (byte)Math.Clamp((int)Math.Round(unit * 255.0), 0, 255);
    }
}
