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
        /// so it answers over the character and over the track alike. Its words stand under
        /// <paramref name="cardKey"/> in the help page of the lanes' sliders.
        /// </summary>
        public static FrameworkElement Over(UIElement slider, string glyph, Brush foreground,
            string helpTitle, string cardKey, string suppressionKey)
        {
            var column = new StackPanel { Orientation = Orientation.Vertical, Background = Brushes.Transparent };
            column.Children.Add(Band(glyph, foreground));
            column.Children.Add(slider);
            Help.HelpCard.SetSuppressionKey(column, suppressionKey);
            Help.HelpPageCardWords.GiveCard(column, helpTitle, "lane-slider-cards.md", cardKey);
            return column;
        }

        /// <summary>The help card of a line lane's range-scale slider (Δ, Alt+click).</summary>
        public const string LaneRangeScaleTitle = "Range scale (Δ)";

        /// <summary>The help card of a line lane's level slider (↕, Shift+click).</summary>
        public const string LaneLevelTitle = "Level (↕)";

        /// <summary>The help card of a voice's velocity range-scale slider (Δ, Alt+click on its circle).</summary>
        public const string VelocityRangeScaleTitle = "Velocity range scale (Δ)";
    }
}
