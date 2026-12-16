using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// D520 sixth amendment (his order 2026-11-18): "Give the dynamic range slider a character at
    /// the top of the slider to indicate its purpose. Use U+0394. For the level slider, use
    /// U+2195." The character stands centered above the slider, inside its border: Δ on every
    /// range-scale slider (Alt+click: a line lane's, a voice's velocities), ↕ on every slider
    /// that moves all the values together (Shift+click: a line lane's, each voice's on the
    /// velocity lane). Laid out by its ink (<see cref="CenteredGlyph"/>), so it is centered as seen.
    /// </summary>
    internal static class SliderPurposeGlyph
    {
        /// <summary>Δ, GREEK CAPITAL LETTER DELTA: the range-scale ("dynamic range") slider.</summary>
        public const string RangeScale = "Δ";

        /// <summary>↕, UP DOWN ARROW: the level slider, every value moved together.</summary>
        public const string Level = "↕";

        /// <summary>The height of the band the character stands in, above the slider.</summary>
        public const double BandHeight = 16.0;

        /// <summary>
        /// D520 seventh amendment (his words 2026-11-18): a drag within this many units of the
        /// slider's reference mark — where it stood when it opened — is pulled onto it. "3.3
        /// pixels" read as 3.3 units of the program's layout (7.4 screen pixels at his 225%).
        /// </summary>
        public const double ReferenceSnapDistance = 3.3;

        private const double GlyphSize = 13.0;

        /// <summary>The band holding <paramref name="glyph"/>, centered, in <paramref name="foreground"/>.</summary>
        public static FrameworkElement Band(string glyph, Brush foreground)
            => new Border
            {
                Height = BandHeight,
                Background = Brushes.Transparent,
                Child = new CenteredGlyph
                {
                    Text = glyph,
                    FontSize = GlyphSize,
                    Foreground = foreground,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };

        /// <summary>
        /// <paramref name="slider"/> with the band holding <paramref name="glyph"/> above it.
        /// D520 sixth amendment, his word 2026-11-18 ("Both forms need standard tooltips"): the
        /// house help card (D95; a tooltip over twelve words is a help card) on the whole column,
        /// so it answers over the character and over the track alike.
        /// </summary>
        public static FrameworkElement Over(UIElement slider, string glyph, Brush foreground,
            string helpTitle, string helpText, string suppressionKey)
        {
            var column = new StackPanel { Orientation = Orientation.Vertical, Background = Brushes.Transparent };
            column.Children.Add(Band(glyph, foreground));
            column.Children.Add(slider);
            Help.HelpCard.SetTitle(column, helpTitle);
            Help.HelpCard.SetSuppressionKey(column, suppressionKey);
            Help.HelpCard.SetText(column, helpText);
            return column;
        }

        /// <summary>The help card of a line lane's range-scale slider (Δ, Alt+click).</summary>
        public const string LaneRangeScaleTitle = "Range scale (Δ)";
        public const string LaneRangeScaleText =
            "Squeezes or spreads every point of this lane about the average of all its points. " +
            "A point that was higher than another stays higher.\n\n" +
            "**Bottom**\n  every point at the average.\n" +
            "**Middle**\n  every point as it was set.\n" +
            "**Top**\n  spread until the first point reaches the top or the bottom of the lane.\n\n" +
            "The border is green at the middle, red toward the bottom, violet toward the top. " +
            "The white triangle beside the rail marks where the slider opened; a drag that comes near it settles on it. " +
            "Click outside the slider to close it; its whole stay on screen is one undo step.";

        /// <summary>The help card of a line lane's level slider (↕, Shift+click).</summary>
        public const string LaneLevelTitle = "Level (↕)";
        public const string LaneLevelText =
            "Moves every point of this lane up or down by the same amount, so the line keeps its shape. " +
            "It stops when the highest point reaches the top of the lane or the lowest reaches the bottom.\n\n" +
            "The white triangle beside the rail marks where the slider opened; a drag that comes near it settles on it. " +
            "Click outside the slider to close it; its whole stay on screen is one undo step.";

        /// <summary>The help card of a voice's velocity range-scale slider (Δ, Alt+click on its circle).</summary>
        public const string VelocityRangeScaleTitle = "Velocity range scale (Δ)";
        public const string VelocityRangeScaleText =
            "Squeezes or spreads the velocities of every note of this voice about the voice's average. " +
            "A note that was louder than another stays louder.\n\n" +
            "**Bottom**\n  every note at the voice's average velocity.\n" +
            "**Middle**\n  every note at the velocity it was set to.\n" +
            "**Top**\n  spread until the first note reaches 0 or 127.\n\n" +
            "The white triangle beside the rail marks where the slider opened; a drag that comes near it settles on it. " +
            "The setting is saved with the composition or the asset. Click outside the slider to close it; " +
            "its whole stay on screen is one undo step.";
    }
}
