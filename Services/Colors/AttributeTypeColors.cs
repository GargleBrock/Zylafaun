using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Colors
{
    /// <summary>
    /// One color per <see cref="AttributeType"/> (his order 2026-10-23, D252 seventh
    /// amendment): a palette button's outline is drawn in the color of its type, so
    /// the buttons of one type can be told from the next without any band behind
    /// them. The colors are not hand-picked: <see cref="DistinctColorPicker"/> picks
    /// them, in the enum's order, each the farthest in OKLab from the colors the
    /// palette already shows — the window background, the black plate, the passive
    /// gray outline and the white selection outline — and from the types before it.
    /// <para>
    /// <see cref="AttributeType.Undefined"/> takes no pick: an attribute with no
    /// type keeps the passive gray outline every plate had before, so "no type" and
    /// "a type" never look alike. Because the picker never changes an earlier pick
    /// when more are asked for, a type appended to the enum later gets a new color
    /// and every existing type keeps its own.
    /// </para>
    /// </summary>
    public static class AttributeTypeColors
    {
        // The first three mirror Styles/Colors.xaml (ZyWndBackground, the black plate,
        // ZyPassiveOutline). The Views layer cannot be reached from here, so the
        // values are repeated; change them together.

        /// <summary>ZyWndBackground, the surface every palette stands on.</summary>
        public static readonly RgbColor Background = new(0x2D, 0x2D, 0x30);

        /// <summary>The black plate every button visual draws on.</summary>
        public static readonly RgbColor Plate = new(0x00, 0x00, 0x00);

        /// <summary>ZyPassiveOutline — the outline of an attribute with no type.</summary>
        public static readonly RgbColor PassiveOutline = new(0x5A, 0x5A, 0x5A);

        /// <summary>
        /// WHITE — the outline of a selected button (D252 ninth amendment, his order
        /// 2026-10-23: "it should just be white, and reject white as a color if it's
        /// suggested as an outline color"), drawn along the outer pixel of the type
        /// outline. Counted as taken, so no type color comes near it; the chroma floor
        /// on the candidates already keeps every gray and white out.
        /// </summary>
        public static readonly RgbColor SelectionOutline = new(0xFF, 0xFF, 0xFF);

        /// <summary>The grid step through the sRGB cube: 52 values per channel. A knob.</summary>
        public const int GridStep = 5;

        /// <summary>
        /// The least OKLab lightness a type color may have. A one-pixel line on the
        /// dark background must be light enough to see. A knob.
        /// </summary>
        public const double MinLightness = 0.6;

        /// <summary>The least OKLab chroma a type color may have: no grays, no near-whites. A knob.</summary>
        public const double MinChroma = 0.1;

        private static readonly Lazy<IReadOnlyDictionary<AttributeType, RgbColor>> Table = new(Build);

        /// <summary>The colors the picks keep their distance from.</summary>
        public static IReadOnlyList<RgbColor> Taken { get; } =
            new[] { Background, Plate, PassiveOutline, SelectionOutline };

        /// <summary>
        /// The outline color of a type. Undefined gives <see cref="PassiveOutline"/>;
        /// every named member gives its own pick.
        /// </summary>
        public static RgbColor Of(AttributeType type) =>
            Table.Value.TryGetValue(type, out var color) ? color : PassiveOutline;

        /// <summary>Every named type with its color, in the enum's order.</summary>
        public static IReadOnlyList<KeyValuePair<AttributeType, RgbColor>> All() =>
            NamedTypes().Select(t => KeyValuePair.Create(t, Of(t))).ToList();

        /// <summary>
        /// The type an asset reference's type key names: the key is the asset
        /// category's member name ("Rhythms", "RhythmicCells", …), and the
        /// <see cref="AttributeType"/> members carry the same names. A key that
        /// names no member — "Attribute", an unknown type, a number, nothing —
        /// is Undefined.
        /// </summary>
        public static AttributeType TypeOfKey(string? typeKey)
        {
            if (string.IsNullOrEmpty(typeKey) || char.IsDigit(typeKey[0]) || typeKey[0] == '-')
                return AttributeType.Undefined;

            return Enum.TryParse<AttributeType>(typeKey, ignoreCase: false, out var type) && Enum.IsDefined(type)
                ? type
                : AttributeType.Undefined;
        }

        private static IEnumerable<AttributeType> NamedTypes() =>
            Enum.GetValues<AttributeType>()
                .Where(t => t != AttributeType.Undefined)
                .OrderBy(t => (int)t);

        private static IReadOnlyDictionary<AttributeType, RgbColor> Build()
        {
            var types = NamedTypes().ToList();
            var picks = DistinctColorPicker.Pick(types.Count, Taken,
                DistinctColorPicker.CandidateGrid(GridStep, MinLightness, MinChroma));

            var table = new Dictionary<AttributeType, RgbColor>(types.Count);
            for (int i = 0; i < types.Count && i < picks.Count; i++)
                table[types[i]] = picks[i];
            return table;
        }
    }
}
