using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// How near a searched text is to what was typed, nearest first (D538 second
    /// amendment: "the nearest matches", those that begin with the letters typed before
    /// those that only contain them).
    /// </summary>
    public static class TextNearness
    {
        /// <summary>The text is what was typed, whole.</summary>
        public const int Whole = 0;

        /// <summary>The text begins with what was typed.</summary>
        public const int Begins = 1;

        /// <summary>A later word of the text begins with it.</summary>
        public const int WordBegins = 2;

        /// <summary>The text contains it elsewhere.</summary>
        public const int Contains = 3;

        /// <summary>The text does not contain it.</summary>
        public const int None = int.MaxValue;

        /// <summary>How near <paramref name="text"/> is to <paramref name="typed"/>, letter case ignored.</summary>
        public static int Of(string text, string typed)
        {
            int at = text.IndexOf(typed, StringComparison.OrdinalIgnoreCase);
            if (at < 0) return None;
            if (at == 0) return text.Length == typed.Length ? Whole : Begins;
            for (; at > 0; at = text.IndexOf(typed, at + 1, StringComparison.OrdinalIgnoreCase))
                if (!char.IsLetterOrDigit(text[at - 1])) return WordBegins;
            return Contains;
        }
    }

    /// <summary>
    /// The table from the text names of the symbols to the symbols (D538 second
    /// amendment, his words 2026-12-13: "we build a table that converts symbol text names
    /// to their enum values"). One row for each symbol an attribute can carry: its name as
    /// the vocabulary writes it (PhrygianHalfCadence), the same in separate words
    /// (Phrygian Half Cadence), and the name of its symbol group (Cadences).
    /// </summary>
    public static class SymbolTextTable
    {
        /// <summary>One symbol and its texts. The group is empty for a symbol of no group.</summary>
        public sealed record Row(ZySymbol Symbol, string Name, string Words, string GroupName)
        {
            /// <summary>How near the symbol's name is to what was typed, in either spelling.</summary>
            public int NearnessOfName(string typed) =>
                Math.Min(TextNearness.Of(Words, typed), TextNearness.Of(Name, typed));

            /// <summary>How near the name of the symbol's group is to what was typed.</summary>
            public int NearnessOfGroup(string typed) => TextNearness.Of(GroupName, typed);
        }

        /// <summary>The rows, in the order of the vocabulary. The markers that bound a symbol group are not symbols an attribute carries, so they have none.</summary>
        public static IReadOnlyList<Row> Rows { get; } = Enum.GetValues<ZySymbol>()
            .Distinct()
            .Where(symbol => symbol != ZySymbol.Undefined && !ZySymbolGroups.IsSentinel(symbol))
            .Select(symbol => new Row(
                symbol,
                symbol.ToString(),
                SymbolWording.SymbolWords(symbol),
                ZySymbolGroups.TopLevelGroupOf(symbol)?.DisplayName ?? ""))
            .ToArray();
    }
}
