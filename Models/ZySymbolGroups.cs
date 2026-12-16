using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Zylafaun.Models
{
    /// <summary>
    /// One group of symbols: a bracketed section of <see cref="ZySymbol"/>, read from its
    /// two sentinels. <see cref="Name"/> is the begin sentinel's own name (MODES,
    /// TEMPO_MARKINGS). A group nested inside another has that one as its
    /// <see cref="Parent"/>; a group with no parent is a top-level group.
    /// <para>
    /// Called a GROUP since 2026-11-21 (D521 third amendment, his order: "Change the name
    /// of the ZySymbol partitions name from 'type' to 'group'"). "Type" is the word of
    /// the attribute's own Type, the drop list of the attribute create bar.
    /// </para>
    /// </summary>
    public sealed class ZySymbolGroup
    {
        internal ZySymbolGroup(string name, ZySymbol begin, ZySymbol end)
        {
            Name = name;
            Begin = begin;
            End = end;
        }

        /// <summary>The begin sentinel's name, all in capitals: the group's name.</summary>
        public string Name { get; }

        /// <summary>
        /// The name as a window shows it: each word capitalized, the underscores turned to
        /// spaces (TEMPO_MARKINGS shows as "Tempo Markings"). His order 2026-11-19: the
        /// capitals mark the group delimiters for whoever reads the symbol file, "however,
        /// in the UI, that's kind of ugly … translate those to capitalized text rather than
        /// all caps." A display name typed or clicked back into a box still names its group
        /// (<see cref="ZySymbolGroups.Named"/> ignores case and spacing).
        /// </summary>
        public string DisplayName => ZySymbolGroups.DisplayNameOf(Name);

        /// <summary>The begin sentinel: the first number of the range.</summary>
        public ZySymbol Begin { get; }

        /// <summary>The end sentinel: the last number of the range.</summary>
        public ZySymbol End { get; }

        /// <summary>The group this one nests in, or null for a top-level group.</summary>
        public ZySymbolGroup? Parent { get; internal set; }

        public bool IsTopLevel => Parent == null;

        /// <summary>True when the symbol's number lies in the range, the sentinels included.</summary>
        public bool Spans(ZySymbol symbol) => symbol >= Begin && symbol <= End;

        public override string ToString() => Name;
    }

    /// <summary>
    /// The symbol groups, read once from the <see cref="ZySymbol"/> enum itself (his order
    /// 2026-11-17: "We have type ranges as embedded parsings within the symbol file …
    /// when 'modes' is entered in the toggle setting 'types', the system should recognize
    /// that as a request to display all and only symbols within the 'modes' type
    /// section" — his word then was "type"; it is "group" since 2026-11-21). Nothing is
    /// listed here by hand: a section bracketed in the enum by a capital begin sentinel
    /// and its XxxRangeEnd is a group.
    ///
    /// The naming rule (ZySymbol's RANGE CONVENTION): a member whose letters are all
    /// capitals is a begin sentinel and its name is the group's name; its end sentinel
    /// is the same words, underscores dropped and letter case ignored, followed by
    /// "RangeEnd" (TEMPO_MARKINGS and TempoMarkingsRangeEnd).
    /// </summary>
    public static class ZySymbolGroups
    {
        private const string EndSuffix = "RangeEnd";

        private static readonly ZySymbolGroup[] _all = Build(
            Enum.GetValues<ZySymbol>().Select(s => (s.ToString(), (int)s)));

        private static readonly HashSet<ZySymbol> _sentinels =
            _all.SelectMany(g => new[] { g.Begin, g.End }).ToHashSet();

        /// <summary>Every group, top-level and nested, in the order of their first numbers.</summary>
        public static IReadOnlyList<ZySymbolGroup> All => _all;

        /// <summary>The groups that answer to typed text: those nested in no other.
        /// Nested groups (tonal scales inside scales) are for the system's use.</summary>
        public static IReadOnlyList<ZySymbolGroup> TopLevel { get; } =
            _all.Where(g => g.IsTopLevel).ToArray();

        /// <summary>True for a begin or end sentinel: a boundary, never a choosable symbol.</summary>
        public static bool IsSentinel(ZySymbol symbol) => _sentinels.Contains(symbol);

        /// <summary>True when the name is a begin or end sentinel's.</summary>
        public static bool IsSentinel(string name)
            => Enum.TryParse<ZySymbol>(name, out var symbol) && IsSentinel(symbol);

        /// <summary>
        /// The top-level group the text names, or null. Letter case, spaces, underscores
        /// and hyphens are ignored, so "modes", "Tempo markings" and "TEMPO_MARKINGS"
        /// all name their groups. The whole name is wanted, not its beginning.
        /// </summary>
        public static ZySymbolGroup? Named(string? text)
        {
            string key = Key(text);
            return key.Length == 0 ? null : TopLevel.FirstOrDefault(g => Key(g.Name) == key);
        }

        /// <summary>
        /// All and only the symbols of a group, in number order: every member numbered
        /// inside its range, the members of its nested groups included, every sentinel
        /// left out.
        /// </summary>
        public static IReadOnlyList<ZySymbol> MembersOf(ZySymbolGroup group)
            => Enum.GetValues<ZySymbol>()
                   .Where(s => group.Spans(s) && !IsSentinel(s))
                   .Distinct()
                   .OrderBy(s => (int)s)
                   .ToArray();

        /// <summary>The innermost group holding the symbol; null for a sentinel and for
        /// a symbol in no bracketed section.</summary>
        public static ZySymbolGroup? GroupOf(ZySymbol symbol)
            => IsSentinel(symbol)
                ? null
                : _all.Where(g => g.Spans(symbol))
                      .OrderBy(g => (int)g.End - (int)g.Begin)
                      .FirstOrDefault();

        /// <summary>The top-level group holding the symbol, or null.</summary>
        public static ZySymbolGroup? TopLevelGroupOf(ZySymbol symbol)
        {
            var group = GroupOf(symbol);
            while (group?.Parent != null) group = group.Parent;
            return group;
        }

        /// <summary>A group name as a window shows it: "TEMPO_MARKINGS" becomes "Tempo
        /// Markings" — each word's first letter a capital, the rest small, a space for
        /// each underscore.</summary>
        public static string DisplayNameOf(string name)
            => string.Join(" ", name.Split('_', StringSplitOptions.RemoveEmptyEntries)
                                    .Select(w => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));

        /// <summary>The form a name is compared in: capitals, with spaces, underscores
        /// and hyphens removed.</summary>
        public static string Key(string? text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var key = new StringBuilder(text.Length);
            foreach (char c in text)
                if (c != '_' && c != '-' && !char.IsWhiteSpace(c))
                    key.Append(char.ToUpperInvariant(c));
            return key.ToString();
        }

        /// <summary>True when the name has a letter and every letter in it is a capital.</summary>
        internal static bool IsBeginSentinelName(string name)
            => name.Any(char.IsLetter) && !name.Any(char.IsLower);

        /// <summary>
        /// Reads the groups from a list of member names and numbers. Refuses a
        /// vocabulary whose brackets do not pair or do not nest: a begin sentinel
        /// without its end, an end without its begin, an end numbered below its begin,
        /// two ranges that overlap without one holding the other. Internal so the
        /// refusals can be tested against made-up vocabularies.
        /// </summary>
        internal static ZySymbolGroup[] Build(IEnumerable<(string Name, int Number)> members)
        {
            var list = members.ToList();
            var begins = list.Where(m => IsBeginSentinelName(m.Name)).ToList();
            var ends = list.Where(m => m.Name.EndsWith(EndSuffix, StringComparison.Ordinal))
                           .ToDictionary(m => Key(m.Name[..^EndSuffix.Length]), m => m);

            var groups = new List<ZySymbolGroup>();
            foreach (var begin in begins)
            {
                if (!ends.Remove(Key(begin.Name), out var end))
                    throw new InvalidOperationException(
                        $"ZySymbol: the group {begin.Name} has no end sentinel (a member named for it and ending in {EndSuffix}).");
                if (end.Number <= begin.Number)
                    throw new InvalidOperationException(
                        $"ZySymbol: the end sentinel {end.Name} is not numbered above its begin sentinel {begin.Name}.");
                groups.Add(new ZySymbolGroup(begin.Name, (ZySymbol)begin.Number, (ZySymbol)end.Number));
            }
            if (ends.Count > 0)
                throw new InvalidOperationException(
                    $"ZySymbol: the end sentinel {ends.Values.First().Name} has no begin sentinel (a capital group name).");

            groups.Sort((a, b) => ((int)a.Begin).CompareTo((int)b.Begin));
            foreach (var group in groups)
            {
                foreach (var other in groups)
                {
                    if (ReferenceEquals(group, other)) continue;
                    bool inside = other.Begin < group.Begin && group.End < other.End;
                    bool apart = group.End < other.Begin || other.End < group.Begin;
                    bool holds = group.Begin < other.Begin && other.End < group.End;
                    if (!inside && !apart && !holds)
                        throw new InvalidOperationException(
                            $"ZySymbol: the ranges of {group.Name} and {other.Name} overlap without one lying strictly inside the other.");
                    // The parent is the smallest range holding this one.
                    if (inside && (group.Parent == null ||
                                   (int)other.End - (int)other.Begin < (int)group.Parent.End - (int)group.Parent.Begin))
                        group.Parent = other;
                }
            }
            return groups.ToArray();
        }
    }
}
