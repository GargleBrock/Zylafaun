using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>How a symbol search box reads its text.</summary>
    public enum ZySymbolSearchMode
    {
        /// <summary>The text is part of a symbol's name.</summary>
        Alphabetic,

        /// <summary>The text is the name of a symbol group (modes, scales, clefs …).
        /// Called Types until 2026-11-21 (D521 third amendment).</summary>
        Groups,
    }

    /// <summary>What a search found: the names to list, and whether they are symbol
    /// names (choosable) or group names (each a request to show that group's symbols).</summary>
    public sealed class ZySymbolSearchResult
    {
        internal ZySymbolSearchResult(IReadOnlyList<string> names, bool areGroupNames, ZySymbolGroup? group)
        {
            Names = names;
            AreGroupNames = areGroupNames;
            Group = group;
        }

        public IReadOnlyList<string> Names { get; }

        /// <summary>True when <see cref="Names"/> are group names, not symbols.</summary>
        public bool AreGroupNames { get; }

        /// <summary>The group whose symbols <see cref="Names"/> are, when the text named one.</summary>
        public ZySymbolGroup? Group { get; }
    }

    /// <summary>
    /// The symbol search behind every symbol list box (his orders 2026-11-17), kept
    /// apart from any window so that every box searches the same way.
    /// </summary>
    public static class ZySymbolSearch
    {
        /// <summary>
        /// Finds the names a box's text asks for among the choosable symbol names.
        ///
        /// Alphabetic: the names STARTING with the text come first, in the order given
        /// (alphabetic), then the names holding it elsewhere; "h" puts the H names at
        /// the top of the list ("it should start with a H at the very top of the list
        /// box so you can see as many entries that start with H as will fit"). An
        /// empty text finds every name.
        ///
        /// Groups: a text that is a whole top-level group name ("modes") finds all and
        /// only that group's symbols, in the order given; so does the whole name of a
        /// symbol belonging to a group ("Dorian" finds the modes). Any other text finds
        /// the group NAMES it begins or is part of — every group name for an empty text —
        /// so the groups that exist can be seen while one is typed.
        /// </summary>
        /// <param name="choosable">The symbol names a box offers, in its display order.</param>
        public static ZySymbolSearchResult Find(string? text, ZySymbolSearchMode mode, IReadOnlyList<string> choosable)
        {
            text = (text ?? string.Empty).Trim();
            return mode == ZySymbolSearchMode.Groups ? FindByGroup(text, choosable) : FindByName(text, choosable);
        }

        private static ZySymbolSearchResult FindByName(string text, IReadOnlyList<string> choosable)
        {
            if (text.Length == 0) return new ZySymbolSearchResult(choosable, false, null);
            var starting = choosable.Where(n => n.StartsWith(text, StringComparison.OrdinalIgnoreCase));
            var holding = choosable.Where(n => !n.StartsWith(text, StringComparison.OrdinalIgnoreCase)
                                               && n.Contains(text, StringComparison.OrdinalIgnoreCase));
            return new ZySymbolSearchResult(starting.Concat(holding).ToArray(), false, null);
        }

        private static ZySymbolSearchResult FindByGroup(string text, IReadOnlyList<string> choosable)
        {
            if (ZySymbolGroups.Named(text) is { } group)
            {
                var members = ZySymbolGroups.MembersOf(group).Select(s => s.ToString()).ToHashSet();
                return new ZySymbolSearchResult(choosable.Where(members.Contains).ToArray(), false, group);
            }

            // A box holding a symbol's whole name — one just clicked in the list, or
            // one chosen before the setting was switched to Groups — shows that
            // symbol's group, so the list stays on the group it was chosen from.
            if (choosable.FirstOrDefault(n => n.Equals(text, StringComparison.OrdinalIgnoreCase)) is { } symbolName
                && Enum.TryParse<ZySymbol>(symbolName, out var symbol)
                && ZySymbolGroups.TopLevelGroupOf(symbol) is { } symbolGroup)
            {
                var members = ZySymbolGroups.MembersOf(symbolGroup).Select(s => s.ToString()).ToHashSet();
                return new ZySymbolSearchResult(choosable.Where(members.Contains).ToArray(), false, symbolGroup);
            }

            // The group names in their window form ("Tempo Markings", not TEMPO_MARKINGS;
            // his order 2026-11-19); one clicked back into the box still names its group.
            string key = ZySymbolGroups.Key(text);
            var names = ZySymbolGroups.TopLevel.Select(g => g.DisplayName)
                                      .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                                      .ToArray();
            if (key.Length == 0) return new ZySymbolSearchResult(names, true, null);
            var starting = names.Where(n => ZySymbolGroups.Key(n).StartsWith(key, StringComparison.Ordinal));
            var holding = names.Where(n => !ZySymbolGroups.Key(n).StartsWith(key, StringComparison.Ordinal)
                                           && ZySymbolGroups.Key(n).Contains(key, StringComparison.Ordinal));
            return new ZySymbolSearchResult(starting.Concat(holding).ToArray(), true, null);
        }
    }
}
