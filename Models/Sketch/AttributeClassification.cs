using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// How an attribute is placed in a list (ruling D538, his word 2026-11-21: "yes,
    /// record that as the direction"; "yes, build and run it"). How it is found by a
    /// search is <c>Services.AttributeSearchIndex</c> (D538 second amendment).
    /// An attribute is classified by its own symbol (<see cref="ZyAttribute.PrimarySymbol"/>,
    /// D533) and that symbol's group (<see cref="ZySymbolGroups"/>, D521 and its third
    /// amendment), and described by its name. Everything here is computed from the attribute each time it is asked:
    /// nothing is stored and nothing is asked of the user.
    /// </summary>
    public static class AttributeClassification
    {
        /// <summary>
        /// The top-level symbol group of the attribute's own symbol (Modes, Meters, Tempo
        /// Markings ...), or null: for an attribute with no symbol of its own, and for one
        /// whose symbol stands in no bracketed section of the vocabulary (Mode, Cadence,
        /// TextureDensity stand in none today).
        /// </summary>
        public static ZySymbolGroup? SymbolGroupOf(ZyAttribute attribute)
            => attribute.PrimarySymbol == ZySymbol.Undefined
                ? null
                : ZySymbolGroups.TopLevelGroupOf(attribute.PrimarySymbol);

        /// <summary>
        /// The order of an attribute list (D538 (1)):
        /// <list type="number">
        /// <item>attributes whose own symbol has a symbol group, the groups in alphabetic
        /// order of the names a window shows (Barlines, Clefs, ... Tunings);</item>
        /// <item>then attributes whose own symbol stands in no symbol group;</item>
        /// <item>last, attributes with no symbol of their own (saved before 2026-11-19).
        /// By D537 they are not read as if they had one: no symbol is taken from their
        /// atoms for them.</item>
        /// </list>
        /// Within each, by the symbol's words, then by the attribute's name, letter case
        /// ignored, then letter case observed so the order never depends on the input.
        /// A <see cref="Comparer{T}"/>, so a window's list view can sort by it too (it is
        /// also the non-generic comparer a WPF <c>ListCollectionView.CustomSort</c> takes).
        /// </summary>
        public static Comparer<ZyAttribute> ListOrder { get; } = Comparer<ZyAttribute>.Create(Compare);

        /// <summary>The given attributes in <see cref="ListOrder"/>, as a new list.</summary>
        public static List<ZyAttribute> InListOrder(IEnumerable<ZyAttribute> attributes)
            => attributes.OrderBy(a => a, ListOrder).ToList();

        private static int Compare(ZyAttribute? x, ZyAttribute? y)
        {
            if (ReferenceEquals(x, y)) return 0;
            if (x is null) return 1;
            if (y is null) return -1;

            int byTier = Tier(x).CompareTo(Tier(y));
            if (byTier != 0) return byTier;

            int byGroup = string.Compare(SymbolGroupOf(x)?.DisplayName, SymbolGroupOf(y)?.DisplayName,
                                         StringComparison.OrdinalIgnoreCase);
            if (byGroup != 0) return byGroup;

            int bySymbol = string.Compare(SymbolWordsOrEmpty(x), SymbolWordsOrEmpty(y),
                                          StringComparison.OrdinalIgnoreCase);
            if (bySymbol != 0) return bySymbol;

            int byName = string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase);
            return byName != 0 ? byName : string.Compare(x.Name, y.Name, StringComparison.Ordinal);
        }

        /// <summary>The three parts of a list, in order: 0, own symbol in a group; 1, own
        /// symbol in no group; 2, no own symbol.</summary>
        private static int Tier(ZyAttribute attribute)
            => attribute.PrimarySymbol == ZySymbol.Undefined ? 2
             : SymbolGroupOf(attribute) is null ? 1
             : 0;

        private static string SymbolWordsOrEmpty(ZyAttribute attribute)
            => attribute.PrimarySymbol == ZySymbol.Undefined
                ? ""
                : SymbolWording.SymbolWords(attribute.PrimarySymbol);
    }
}
