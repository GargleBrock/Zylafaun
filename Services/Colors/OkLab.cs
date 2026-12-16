using System;

namespace Zylafaun.Services.Colors
{
    /// <summary>
    /// One color in the OKLab space: <see cref="L"/> is lightness, 0 for black and
    /// 1 for white; <see cref="A"/> runs green (negative) to red (positive) and
    /// <see cref="B"/> blue (negative) to yellow (positive). The straight-line
    /// distance between two of these is close to how different the two colors look,
    /// which is what the space is for.
    /// </summary>
    public readonly record struct OkLabColor(double L, double A, double B)
    {
        /// <summary>How far the color stands from gray: 0 for every gray, larger the more vivid.</summary>
        public double Chroma => Math.Sqrt(A * A + B * B);
    }

    /// <summary>
    /// The conversion from sRGB into OKLab (Björn Ottosson, 2020) and the distance
    /// in it. Nothing here depends on WPF.
    /// </summary>
    public static class OkLab
    {
        /// <summary>One 8-bit sRGB channel value made linear, for each of the 256 values.</summary>
        private static readonly double[] Linear = BuildLinearTable();

        /// <summary>The OKLab color of an sRGB color.</summary>
        public static OkLabColor FromSrgb(RgbColor color)
        {
            double r = Linear[color.R];
            double g = Linear[color.G];
            double b = Linear[color.B];

            // Linear RGB to the cone responses, then their cube roots.
            double l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
            double m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
            double s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);

            return new OkLabColor(
                0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
                1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
                0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
        }

        /// <summary>The straight-line distance between two OKLab colors.</summary>
        public static double Distance(OkLabColor x, OkLabColor y)
        {
            double dl = x.L - y.L;
            double da = x.A - y.A;
            double db = x.B - y.B;
            return Math.Sqrt(dl * dl + da * da + db * db);
        }

        /// <summary>The distance between two sRGB colors, measured in OKLab.</summary>
        public static double Distance(RgbColor x, RgbColor y) =>
            Distance(FromSrgb(x), FromSrgb(y));

        private static double[] BuildLinearTable()
        {
            var table = new double[256];
            for (int i = 0; i < 256; i++)
            {
                double c = i / 255.0;
                table[i] = c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            }
            return table;
        }
    }
}
