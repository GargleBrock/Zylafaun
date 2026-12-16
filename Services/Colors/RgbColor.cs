using System;

namespace Zylafaun.Services.Colors
{
    /// <summary>
    /// One color as the screen stores it: three 8-bit sRGB channels. A plain value
    /// with no WPF in it, so the color arithmetic in this folder can run with no
    /// window; the Views layer makes a brush from it where one is needed.
    /// </summary>
    public readonly record struct RgbColor(byte R, byte G, byte B)
    {
        /// <summary>The color as "#RRGGBB".</summary>
        public override string ToString() => $"#{R:X2}{G:X2}{B:X2}";

        /// <summary>Reads "#RRGGBB" or "RRGGBB".</summary>
        public static RgbColor Parse(string hex)
        {
            ArgumentNullException.ThrowIfNull(hex);
            string digits = hex.StartsWith('#') ? hex[1..] : hex;
            if (digits.Length != 6)
                throw new FormatException($"\"{hex}\" is not a six-digit color.");

            return new RgbColor(
                Convert.ToByte(digits[..2], 16),
                Convert.ToByte(digits[2..4], 16),
                Convert.ToByte(digits[4..6], 16));
        }
    }
}
