using System;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;

namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>
    /// Everything a palette's consumer decides about it, given ONCE when the palette
    /// is made and never changed after (ruling D252 point 1 as amended 2026-10-20):
    /// the palette to show, the composition its local references find their targets
    /// in, the width and height the consumer gives it, and the gaps between buttons
    /// and between lanes. The palette definition itself carries the one thing that
    /// is the palette's own and not the consumer's — its button height, set in the
    /// creation studio and stored with the palette (D252 third amendment, which
    /// withdrew the second's attempt to make it the consumer's).
    /// </summary>
    public sealed class PaletteConfiguration
    {
        /// <summary>The default gap between two buttons in a lane, and between two lanes.</summary>
        public const double DefaultSpacing = 4;

        public PaletteConfiguration(
            PaletteDefinition palette,
            Composition? composition,
            double width,
            double height,
            double itemSpacing = DefaultSpacing,
            double laneSpacing = DefaultSpacing)
        {
            Palette = palette ?? throw new ArgumentNullException(nameof(palette));
            Composition = composition;
            Width = Positive(width, nameof(width));
            Height = Positive(height, nameof(height));
            ItemSpacing = NotNegative(itemSpacing, nameof(itemSpacing));
            LaneSpacing = NotNegative(laneSpacing, nameof(laneSpacing));
        }

        /// <summary>The palette to show.</summary>
        public PaletteDefinition Palette { get; }

        /// <summary>
        /// The open composition, in which a LOCAL reference finds its target. Null
        /// leaves every local reference unresolvable, so those buttons vanish.
        /// </summary>
        public Composition? Composition { get; }

        /// <summary>The width the consumer gives the palette. Positive and finite.</summary>
        public double Width { get; }

        /// <summary>The height the consumer gives the palette. Positive and finite.</summary>
        public double Height { get; }

        /// <summary>The gap between two buttons in a lane.</summary>
        public double ItemSpacing { get; }

        /// <summary>The gap between two lanes.</summary>
        public double LaneSpacing { get; }

        private static double Positive(double value, string name) =>
            value > 0 && double.IsFinite(value)
                ? value
                : throw new ArgumentOutOfRangeException(name, value, "A palette's size must be positive and finite.");

        private static double NotNegative(double value, string name) =>
            value >= 0 && double.IsFinite(value)
                ? value
                : throw new ArgumentOutOfRangeException(name, value, "A palette's spacing cannot be negative.");
    }
}
