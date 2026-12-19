using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Palettes;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Colors;

namespace Zylafaun.Services.Palettes
{
    /// <summary>
    /// The kind of a saved palette, by which the Palette Selector groups the palettes it
    /// lists (D258 thirteenth amendment, his words 2026-12-18: "The palettes should be
    /// grouped by general type, such as that contain only assets or only rhythms etc.
    /// That will be the case for almost all systems' palettes. We would expect
    /// composition palettes to be mixed fairly often").
    /// <para>
    /// A palette's kind is read from its buttons, each time it is asked for, the way a
    /// button's outline color and place are (<see cref="PaletteButtonTypes"/>, D252
    /// fifteenth amendment): the standing of each button's attribute's Sememe, its
    /// symbol group or the Sememe alone. When every button has the same standing the
    /// palette is of that kind ("Rhythm", "Rhythmic Cells", "Modes"); buttons of more
    /// than one standing make it <see cref="MixedHeading"/>. The session's reading,
    /// named in the ruling: his "general type" is the same kind the buttons of a palette
    /// are grouped by, since an asset on a palette is an attribute whose Sememe is its
    /// class (D252 sixteenth to eighteenth amendments).
    /// </para>
    /// </summary>
    public static class PaletteKinds
    {
        /// <summary>The heading of the palettes whose buttons are of more than one kind.</summary>
        public const string MixedHeading = "Mixed";

        /// <summary>The heading of the palettes that hold no buttons.</summary>
        public const string EmptyHeading = "Empty";

        /// <summary>The heading of the palettes whose buttons all have no Sememe, or name attributes that cannot be found.</summary>
        public const string NoSememeHeading = "No Sememe";

        /// <summary>
        /// One kind: the key two palettes share when they are of one kind, the heading
        /// the selector shows over them, and the outline color of their buttons (null for
        /// Mixed and Empty, which have none).
        /// </summary>
        public readonly record struct Kind(string Key, string Heading, RgbColor? Color);

        private static readonly Kind Mixed = new("Mixed", MixedHeading, null);
        private static readonly Kind Empty = new("Empty", EmptyHeading, null);
        private static readonly Kind NoSememe = new(PaletteButtonTypes.NoSememeKey, NoSememeHeading, AttributeTypeColors.PassiveOutline);

        /// <summary>The kind of one button: the standing of its attribute's Sememe.</summary>
        public static Kind KindOf(PaletteReference button, Composition? composition)
        {
            var sememe = PaletteButtonTypes.AttributeOf(button, composition)?.PrimarySymbol ?? ZySymbol.Undefined;
            if (SememeColors.StandingOf(sememe) is not { } standing) return NoSememe;

            string heading = standing.Group is { } group
                ? group.DisplayName
                : SymbolWording.SymbolWords(standing.Symbol);
            return new Kind(standing.Key, heading, SememeColors.Of(sememe));
        }

        /// <summary>
        /// The kind of a palette: the one kind all its buttons share, Mixed when they do
        /// not, Empty when it holds none. A Local palette's attributes are looked for in
        /// <paramref name="composition"/>, a System palette's in the system attribute
        /// library.
        /// </summary>
        public static Kind KindOf(PaletteDefinition palette, Composition? composition)
        {
            ArgumentNullException.ThrowIfNull(palette);
            if (palette.Buttons.Count == 0) return Empty;

            var kinds = palette.Buttons.Select(b => KindOf(b, composition)).Distinct().Take(2).ToList();
            return kinds.Count == 1 ? kinds[0] : Mixed;
        }

        /// <summary>
        /// The palettes grouped by kind, as the selector lists them: the kinds by heading
        /// in alphabetical order, then No Sememe, Mixed and Empty; in each kind the
        /// palettes by name. The session's choice, named in the ruling: alphabetical
        /// headings, so a kind is found where its name says; the three that are not one
        /// kind come last.
        /// </summary>
        public static IReadOnlyList<(Kind Kind, IReadOnlyList<PaletteDefinition> Palettes)> Group(
            IEnumerable<PaletteDefinition> palettes, Composition? composition)
        {
            ArgumentNullException.ThrowIfNull(palettes);

            return palettes
                .GroupBy(p => KindOf(p, composition))
                .OrderBy(g => Rank(g.Key))
                .ThenBy(g => g.Key.Heading, StringComparer.OrdinalIgnoreCase)
                .Select(g => (g.Key, (IReadOnlyList<PaletteDefinition>)g
                    .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(p => p.Name, StringComparer.Ordinal)
                    .ToList()))
                .ToList();
        }

        private static int Rank(Kind kind) =>
            kind == NoSememe ? 1 : kind == Mixed ? 2 : kind == Empty ? 3 : 0;
    }
}
