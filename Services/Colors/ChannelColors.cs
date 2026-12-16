using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Zylafaun.Services.Colors
{
    /// <summary>
    /// The display color a NEW channel starts with (D484, his order 2026-11-10: "look
    /// at currently assigned colors and select a color that is differentiated from
    /// those"). The pick is <see cref="DistinctColorPicker"/>'s, the method built for the
    /// attribute-type outlines (D252 seventh amendment): of the bright, vivid colors on
    /// a grid through the sRGB cube, the one whose nearest color already in use is the
    /// farthest away in OKLab. "In use" is every color the composition's channels
    /// already carry and the window background the channel list stands on.
    /// <para>
    /// The color is only where a channel STARTS: Choose Color… in the channel's
    /// initialization still sets any color he likes, and a color he chose is one the
    /// next new channel keeps its distance from.
    /// </para>
    /// </summary>
    public static class ChannelColors
    {
        /// <summary>ZyWndBackground (Styles/Colors.xaml), the surface the channel list and its color squares stand on.</summary>
        public static readonly RgbColor Background = AttributeTypeColors.Background;

        // The same candidates as the attribute-type outlines: light enough to show
        // on the dark surfaces, vivid enough not to read as gray. Built once.
        private static readonly Lazy<IReadOnlyList<RgbColor>> Candidates = new(() =>
            DistinctColorPicker.CandidateGrid(
                AttributeTypeColors.GridStep, AttributeTypeColors.MinLightness, AttributeTypeColors.MinChroma));

        /// <summary>
        /// The color for a new channel, as "#RRGGBB": the candidate farthest from every
        /// color in <paramref name="inUse"/> and from the background. Entries that are
        /// not colors (blank, unreadable) are passed over. Deterministic: the same
        /// colors in use always give the same pick.
        /// </summary>
        public static string NextDistinct(IEnumerable<string?> inUse)
        {
            ArgumentNullException.ThrowIfNull(inUse);

            var taken = new List<RgbColor> { Background };
            foreach (var text in inUse)
            {
                if (TryRead(text, out var color)) taken.Add(color);
            }

            var pick = DistinctColorPicker.Pick(1, taken, Candidates.Value);
            return (pick.Count > 0 ? pick[0] : new RgbColor(0xFF, 0xFF, 0xFF)).ToString();
        }

        /// <summary>
        /// Reads a stored channel color: "#RRGGBB", or "#AARRGGBB" as WPF writes a
        /// <c>Color</c> (the alpha dropped). False for anything else.
        /// </summary>
        public static bool TryRead(string? text, out RgbColor color)
        {
            color = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string digits = text.Trim();
            if (digits.StartsWith('#')) digits = digits[1..];
            if (digits.Length == 8) digits = digits[2..];
            if (digits.Length != 6 || !digits.All(Uri.IsHexDigit)) return false;

            color = new RgbColor(
                byte.Parse(digits[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(digits[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                byte.Parse(digits[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            return true;
        }
    }
}
