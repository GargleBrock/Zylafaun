using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services
{
    /// <summary>
    /// What is typed in a Search box, read as up to three entries with spaces between
    /// them (D538 third amendment, his words 2026-12-14): "The first space after the first
    /// text entry is taken to indicate that the next consecutive set of characters is to
    /// search only the sememe tags. Another space indicates that the third sequence of
    /// characters should only match the atom tags. The text box can have three positions.
    /// A question mark in any of those space-delimited positions acts as a wildcard. More
    /// than three entries or three wildcards is an error."
    /// <para>
    /// Until a space follows the first entry, that entry is read against all three kinds
    /// of tag at once (<see cref="IsOneEntryForAll"/>). From the first space on, the first
    /// entry is the name's, the second the Sememe's and the third the atoms'. A null text
    /// asks for nothing of its kind: the entry is "?", or it has not been typed.
    /// </para>
    /// </summary>
    public sealed record AttributeSearchEntries(string? Name, string? Sememe, string? Atom, bool IsOneEntryForAll, bool IsError)
    {
        /// <summary>The entry that stands for any tag.</summary>
        public const string Wildcard = "?";

        /// <summary>The most entries a Search box takes.</summary>
        public const int MostEntries = 3;

        /// <summary>Nothing typed: every attribute and every tag.</summary>
        public static AttributeSearchEntries Nothing { get; } = new(null, null, null, false, false);

        /// <summary>More than three entries, or three wildcards.</summary>
        public static AttributeSearchEntries Error { get; } = new(null, null, null, false, true);

        /// <summary>Whether nothing is asked of any kind.</summary>
        public bool AsksNothing => Name is null && Sememe is null && Atom is null;

        /// <summary>Reads what was typed. Spaces before the first entry, and more than one space between two entries, count for nothing.</summary>
        public static AttributeSearchEntries Read(string? typed)
        {
            string text = (typed ?? "").TrimStart();
            var entries = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (entries.Length == 0) return Nothing;
            if (entries.Length > MostEntries) return Error;
            if (entries.Length == MostEntries && entries.All(entry => entry == Wildcard)) return Error;

            // One entry with no space after it yet is read against every kind of tag.
            if (entries.Length == 1 && !char.IsWhiteSpace(text[^1]))
            {
                string? all = entries[0] == Wildcard ? null : entries[0];
                return new AttributeSearchEntries(all, all, all, IsOneEntryForAll: true, IsError: false);
            }

            string? At(int position) =>
                position < entries.Length && entries[position] != Wildcard ? entries[position] : null;

            return new AttributeSearchEntries(At(0), At(1), At(2), IsOneEntryForAll: false, IsError: false);
        }
    }

    /// <summary>
    /// What a search finds (D538 third amendment): the attributes, by their places in the
    /// list the index was made of; the Sememe tags; and the atom tags. Each list holds the
    /// nearest first. <see cref="IsError"/> is true, and the lists that follow the Search
    /// box are empty, when what was typed cannot be read.
    /// </summary>
    public sealed record AttributeSearchResult(
        IReadOnlyList<int> Attributes,
        IReadOnlyList<string> SememeTags,
        IReadOnlyList<string> AtomTags,
        bool IsError);

    /// <summary>
    /// Which of the three lists follow the Search box (D538 sixth amendment, his words
    /// 2026-12-19: "When the X is selected, that particular list box does not respond to
    /// the search text box"). A list that does not holds nothing until a tag is picked in
    /// another list, and then what matches the pick (D538 seventh amendment, his words the
    /// same day: "It should display nothing until an element is clicked in an unchecked
    /// box, and then it should display matches").
    /// </summary>
    public readonly record struct ListsFollowingSearch(bool Names, bool Sememes, bool Atoms)
    {
        /// <summary>Every list follows the Search box, as each does when the window opens.</summary>
        public static ListsFollowingSearch All { get; } = new(true, true, true);
    }

    /// <summary>
    /// The search tags of a list of attributes, indexed (D538 second amendment,
    /// 2026-12-13; ISS-107). His words: "We have a text name, a sememe, and 0 or more
    /// atoms as search tags, we build a table that converts symbol text names to their
    /// enum values. As the user types, the nearest matches in the attribute name index and
    /// the attribute Sememe index. Ideally, we would index each atom in each attribute";
    /// and, the cost of that measured: "yes, build it with meter and number of bars as tags".
    /// <para>
    /// THE THREE KINDS OF TAG (D538 third amendment, 2026-12-14). The NAME of the
    /// attribute. Its SEMEME, written as the vocabulary writes it (PhrygianHalfCadence);
    /// it also answers to the name of its symbol group. Its ATOM tags: each atom's symbol,
    /// its value where that is a symbol, the name of the asset it holds where that is not
    /// the attribute's own name, and, for an atom that holds a rhythm, the rhythm's meter
    /// ("3/4") and number of bars ("2bars", "1bar"), which are inside the copy. A rhythmic
    /// cell has neither. An entry holds no space, so every tag the program writes is one
    /// run of characters.
    /// </para>
    /// <para>
    /// HOW IT IS HELD: for each symbol, the attributes that carry it. A typed entry is
    /// looked up once in the table of symbol names (<see cref="SymbolTextTable"/>), and
    /// the symbols it finds give their attributes, however many atoms those have. The
    /// index is kept in memory only. It is made from the attributes as they stand and does
    /// not follow a later change: whoever holds it makes a new one.
    /// </para>
    /// </summary>
    public sealed class AttributeSearchIndex
    {
        private readonly string[] _names;

        /// <summary>For each symbol, the places of the attributes whose Sememe it is.</summary>
        private readonly Dictionary<ZySymbol, List<int>> _bySememe = new();

        /// <summary>For each symbol, the places of the attributes with an atom that carries it, as its symbol or as its value.</summary>
        private readonly Dictionary<ZySymbol, List<int>> _byAtom = new();

        /// <summary>For each asset name an atom holds that is not its attribute's own name, the places of the attributes that hold it.</summary>
        private readonly Dictionary<string, List<int>> _byAssetName = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>For each meter ("3/4"), the places of the attributes that hold a rhythm in it.</summary>
        private readonly Dictionary<string, List<int>> _byMeter = new(StringComparer.Ordinal);

        /// <summary>For each number of bars, the places of the attributes that hold a rhythm of that length.</summary>
        private readonly Dictionary<int, List<int>> _byBars = new();

        /// <summary>Indexes the attributes. Their order here is the order a search with nothing typed gives.</summary>
        public AttributeSearchIndex(IReadOnlyList<ZyAttribute> attributes)
        {
            ArgumentNullException.ThrowIfNull(attributes);

            _names = new string[attributes.Count];
            for (int place = 0; place < attributes.Count; place++)
            {
                var attribute = attributes[place];
                _names[place] = attribute.Name;
                if (attribute.PrimarySymbol != ZySymbol.Undefined) Enter(_bySememe, attribute.PrimarySymbol, place);

                foreach (var atom in attribute.Atoms)
                {
                    if (atom.Symbol != ZySymbol.Undefined) Enter(_byAtom, atom.Symbol, place);

                    if (atom.ValueType == "Symbol" && Enum.TryParse<ZySymbol>(atom.Value, out var value))
                        Enter(_byAtom, value, place);

                    if (atom.ValueType != "Asset") continue;

                    if (!string.IsNullOrEmpty(atom.AssetName)
                        && !string.Equals(atom.AssetName, attribute.Name, StringComparison.OrdinalIgnoreCase))
                        Enter(_byAssetName, atom.AssetName, place);

                    if (atom.AssetKind == AssetAttributes.RhythmKind
                        && AssetAttributes.Read(atom.AssetKind, atom.Value) is RhythmAsset rhythm)
                    {
                        Enter(_byMeter, rhythm.Signature.ToString(), place);
                        Enter(_byBars, rhythm.BarCount, place);
                    }

                    // A meter made an attribute (D252 seventeenth amendment) is found by
                    // its signature as a rhythm is.
                    if (atom.AssetKind == AssetAttributes.MeterKind
                        && AssetAttributes.Read(atom.AssetKind, atom.Value) is ZyMeter meter)
                        Enter(_byMeter, $"{meter.Signature.Numerator}/{meter.Signature.Denominator}", place);
                }
            }
        }

        /// <summary>Enters the place once: an attribute's places come together, so one entered already is the last.</summary>
        private static void Enter<TKey>(Dictionary<TKey, List<int>> index, TKey key, int place) where TKey : notnull
        {
            if (!index.TryGetValue(key, out var places)) index[key] = places = new List<int>();
            if (places.Count == 0 || places[^1] != place) places.Add(place);
        }

        /// <summary>The tag of a number of bars, as it is listed and typed: "1bar", "2bars".</summary>
        public static string BarsTag(int bars) =>
            bars.ToString(CultureInfo.InvariantCulture) + (bars == 1 ? "bar" : "bars");

        /// <summary>
        /// What the typed text finds (D538 third amendment), narrowed by a Sememe tag and
        /// an atom tag picked in the lists (D538 fourth amendment, his words 2026-12-14:
        /// "When I click on that, only those attributes whose sememes are rhythm should
        /// show in the names list, all the atoms that belong to all attributes with that
        /// sememe show in the atoms list. Similarly, if I click on a particular atom, we
        /// filter for those attributes that contain that atom").
        /// <para>
        /// THE SEMEME TAGS are the Sememes of the indexed attributes that answer to the
        /// Sememe's entry; with no entry of its kind, or "?", every Sememe. A pick does not
        /// change this list, so the picked tag stays in it.
        /// </para>
        /// <para>
        /// THE ATOM TAGS, with no Sememe picked, are the atom tags that answer to the
        /// atoms' entry, or every atom tag. With a Sememe picked they are the atom tags of
        /// the attributes whose Sememe is the picked one, and of no others.
        /// </para>
        /// <para>
        /// THE ATTRIBUTES, with nothing picked, are those that answer to every entry
        /// given: the name to the first, the Sememe to the second, one atom tag at least
        /// to the third; while one entry is read against all three kinds (no space typed
        /// yet), those whose NAME answers to it. With a tag picked they are the attributes
        /// whose Sememe is the picked Sememe and that hold the picked atom tag; a picked
        /// tag stands in place of the entry of its kind, and one entry read against all
        /// three kinds, which found the tag to pick, narrows nothing further. Nothing
        /// typed and nothing picked finds every attribute, in the order of the list the
        /// index was made of.
        /// </para>
        /// <para>
        /// NEAREST: a tag that is what was typed, then one that begins with it, then one
        /// in which a later word begins with it, then one that contains it elsewhere; a
        /// Sememe found by the name of its group comes after one found by its own name at
        /// the same nearness. Equally near ones stand alphabetically, a number in a tag
        /// read as a number.
        /// </para>
        /// <para>
        /// A LIST THAT DOES NOT FOLLOW THE SEARCH BOX (D538 sixth and seventh amendments)
        /// takes nothing from what is typed. It holds what matches the tags picked in the
        /// OTHER lists, and nothing while none is picked: the attributes those of the picked
        /// Sememe that hold the picked atom tag; the Sememe tags those of the attributes
        /// that hold the picked atom tag; the atom tags those of the attributes of the
        /// picked Sememe. A tag picked in the list itself stays in it. The places of the
        /// entries do not change: the second is the Sememe's whether the Sememes list
        /// follows or not, and the attributes, while their list follows, answer to every
        /// entry. One entry read against all three kinds gives way to a picked tag only
        /// where the tag's own list follows, since only there can the entry have been typed
        /// to find the tag.
        /// </para>
        /// </summary>
        /// <param name="typed">What the Search box holds.</param>
        /// <param name="pickedSememe">A Sememe tag as <see cref="AttributeSearchResult.SememeTags"/> gives it, or null.</param>
        /// <param name="pickedAtom">An atom tag as <see cref="AttributeSearchResult.AtomTags"/> gives it, or null.</param>
        /// <param name="following">The lists that follow the Search box; null for all three.</param>
        public AttributeSearchResult Search(string? typed, string? pickedSememe = null, string? pickedAtom = null,
            ListsFollowingSearch? following = null)
        {
            var lists = following ?? ListsFollowingSearch.All;
            var entries = AttributeSearchEntries.Read(typed);

            bool picked = pickedSememe is not null || pickedAtom is not null;
            bool sememeFoundByTyping = pickedSememe is not null && lists.Sememes;
            bool atomFoundByTyping = pickedAtom is not null && lists.Atoms;

            // An entry narrows the attributes as the entry of its own kind when it was
            // typed in that kind's place. One entry read against all three kinds narrows
            // them by their names, until a tag it may have been typed to find is picked.
            string? nameEntry = !lists.Names || (entries.IsOneEntryForAll && (sememeFoundByTyping || atomFoundByTyping))
                ? null : entries.Name;
            string? sememeEntry = !lists.Names || entries.IsOneEntryForAll ? null : entries.Sememe;
            string? atomEntry = !lists.Names || entries.IsOneEntryForAll ? null : entries.Atom;

            HashSet<int>? ofPickedSememe = pickedSememe is null ? null
                : Enum.TryParse<ZySymbol>(pickedSememe, out var symbol) && _bySememe.TryGetValue(symbol, out var carriers)
                    ? new HashSet<int>(carriers)
                    : new HashSet<int>();

            HashSet<int>? ofPickedAtom = pickedAtom is null ? null
                : new HashSet<int>(AtomTagsAnswering(null)
                    .Where(tag => string.Equals(tag.Tag, pickedAtom, StringComparison.OrdinalIgnoreCase))
                    .SelectMany(tag => tag.Places));

            // The Sememe tags: what was typed for them, or, where their list does not
            // follow the Search box, what matches the atom tag picked beside it.
            var sememes = SememesAnswering(lists.Sememes ? entries.Sememe : null);
            if (!lists.Sememes)
                sememes = sememes.Where(found => ofPickedAtom is not null
                    ? _bySememe[found.Symbol].Any(ofPickedAtom.Contains)
                    : found.Symbol.ToString() == pickedSememe).ToList();

            // The atom tags, the same way; a picked Sememe narrows them either way.
            var atomTags = AtomTagsAnswering(
                !lists.Atoms || (entries.IsOneEntryForAll && sememeFoundByTyping) ? null : entries.Atom);
            if (ofPickedSememe is not null)
                atomTags = atomTags.Where(tag => tag.Places.Any(ofPickedSememe.Contains)).ToList();
            else if (!lists.Atoms)
                atomTags = atomTags.Where(tag => string.Equals(tag.Tag, pickedAtom, StringComparison.OrdinalIgnoreCase)).ToList();

            IReadOnlyList<int> attributes;
            if (!picked && nameEntry is null && sememeEntry is null && atomEntry is null)
            {
                attributes = lists.Names ? Enumerable.Range(0, _names.Length).ToArray() : Array.Empty<int>();
            }
            else
            {
                var total = new int[_names.Length];
                if (nameEntry is not null)
                    for (int place = 0; place < total.Length; place++)
                        total[place] = TextNearness.Of(_names[place], nameEntry);

                if (ofPickedSememe is not null)
                {
                    for (int place = 0; place < total.Length; place++)
                        if (!ofPickedSememe.Contains(place)) total[place] = TextNearness.None;
                }
                else if (sememeEntry is not null)
                {
                    var distances = NoneEverywhere();
                    foreach (var (carried, distance) in SememesAnswering(sememeEntry))
                        foreach (int place in _bySememe[carried])
                            if (distance < distances[place]) distances[place] = distance;
                    AddInto(total, distances);
                }

                if (ofPickedAtom is not null)
                {
                    for (int place = 0; place < total.Length; place++)
                        if (!ofPickedAtom.Contains(place)) total[place] = TextNearness.None;
                }
                else if (atomEntry is not null)
                {
                    var distances = NoneEverywhere();
                    foreach (var (_, distance, places) in AtomTagsAnswering(atomEntry))
                        foreach (int place in places)
                            if (distance < distances[place]) distances[place] = distance;
                    AddInto(total, distances);
                }

                attributes = Enumerable.Range(0, total.Length)
                    .Where(place => total[place] != TextNearness.None)
                    .OrderBy(place => total[place])
                    .ThenBy(place => _names[place], TagOrder)
                    .ToArray();
            }

            // Text that cannot be read empties the lists that follow it, and those alone.
            return new AttributeSearchResult(
                entries.IsError && lists.Names ? Array.Empty<int>() : attributes,
                entries.IsError && lists.Sememes ? Array.Empty<string>()
                    : sememes.OrderBy(found => found.Distance).ThenBy(found => found.Symbol.ToString(), TagOrder)
                        .Select(found => found.Symbol.ToString()).ToArray(),
                entries.IsError && lists.Atoms ? Array.Empty<string>()
                    : atomTags.OrderBy(found => found.Distance).ThenBy(found => found.Tag, TagOrder)
                        .Select(found => found.Tag).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                entries.IsError);
        }

        /// <summary>
        /// The tags of the attributes at the given places and of no others (D538 fifth
        /// amendment, his words 2026-12-14: "I single-click a name in the names list box.
        /// It's sememe, and atoms should show."): their Sememes and their atom tags, each
        /// list alphabetical, a number in a tag read as a number. The attributes of the
        /// result are the places given.
        /// </summary>
        public AttributeSearchResult TagsOf(IReadOnlyCollection<int> places)
        {
            ArgumentNullException.ThrowIfNull(places);
            var asked = new HashSet<int>(places);

            return new AttributeSearchResult(
                places.ToArray(),
                SememesAnswering(null)
                    .Where(found => _bySememe[found.Symbol].Any(asked.Contains))
                    .Select(found => found.Symbol.ToString())
                    .OrderBy(tag => tag, TagOrder).ToArray(),
                AtomTagsAnswering(null)
                    .Where(found => found.Places.Any(asked.Contains))
                    .Select(found => found.Tag).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(tag => tag, TagOrder).ToArray(),
                IsError: false);
        }

        /// <summary>The Sememes of the indexed attributes that answer to an entry, each with its distance; with no entry, all of them.</summary>
        private List<(ZySymbol Symbol, int Distance)> SememesAnswering(string? entry)
        {
            var sememes = new List<(ZySymbol Symbol, int Distance)>();
            foreach (var row in SymbolTextTable.Rows)
            {
                if (!_bySememe.ContainsKey(row.Symbol)) continue;
                int distance = entry is null ? 0 : SememeDistance(row, entry);
                if (distance != TextNearness.None) sememes.Add((row.Symbol, distance));
            }
            return sememes;
        }

        /// <summary>The atom tags that answer to an entry, each with its distance and the places of the attributes that hold it; with no entry, all of them.</summary>
        private List<(string Tag, int Distance, List<int> Places)> AtomTagsAnswering(string? entry)
        {
            var atomTags = new List<(string Tag, int Distance, List<int> Places)>();
            foreach (var row in SymbolTextTable.Rows)
            {
                if (!_byAtom.TryGetValue(row.Symbol, out var places)) continue;
                int distance = entry is null ? 0 : row.NearnessOfName(entry);
                if (distance != TextNearness.None) atomTags.Add((row.Name, distance, places));
            }
            foreach (var (name, places) in _byAssetName)
            {
                int distance = entry is null ? 0 : TextNearness.Of(name, entry);
                if (distance != TextNearness.None) atomTags.Add((name, distance, places));
            }
            foreach (var (meter, places) in _byMeter)
            {
                int distance = entry is null ? 0 : MeterNearness(meter, entry);
                if (distance != TextNearness.None) atomTags.Add((meter, distance, places));
            }
            foreach (var (bars, places) in _byBars)
            {
                int distance = entry is null ? 0 : BarsNearness(bars, entry);
                if (distance != TextNearness.None) atomTags.Add((BarsTag(bars), distance, places));
            }
            return atomTags;
        }

        private int[] NoneEverywhere()
        {
            var distances = new int[_names.Length];
            Array.Fill(distances, TextNearness.None);
            return distances;
        }

        /// <summary>The order of equally near tags: alphabetical, letter case ignored, a number read as a number (2/4 before 13/4).</summary>
        private static readonly StringComparer TagOrder =
            StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.IgnoreCase | CompareOptions.NumericOrdering);

        /// <summary>How far a Sememe is from an entry: by its own name, or, one step further at the same nearness, by the name of its group.</summary>
        private static int SememeDistance(SymbolTextTable.Row row, string entry)
        {
            int byName = row.NearnessOfName(entry);
            int byGroup = row.NearnessOfGroup(entry);
            return Math.Min(
                byName == TextNearness.None ? TextNearness.None : 2 * byName,
                byGroup == TextNearness.None ? TextNearness.None : 2 * byGroup + 1);
        }

        /// <summary>
        /// A meter is read from its first figure and only once its stroke is typed: "4"
        /// alone asks for no meter, and "3/4" must not find 13/4.
        /// </summary>
        private static int MeterNearness(string meter, string entry) =>
            entry.Contains('/') && meter.StartsWith(entry, StringComparison.Ordinal)
                ? TextNearness.Of(meter, entry)
                : TextNearness.None;

        /// <summary>
        /// A number of bars is read from the whole number and at least the "b" of "bars":
        /// "2" alone asks for no number of bars, and "2bars" must not find 12 bars. "2b",
        /// "2bar" and "2bars" all ask for two bars.
        /// </summary>
        private static int BarsNearness(int bars, string entry)
        {
            int digits = 0;
            while (digits < entry.Length && char.IsAsciiDigit(entry[digits])) digits++;
            if (digits == 0 || digits == entry.Length) return TextNearness.None;
            if (!"bars".StartsWith(entry[digits..], StringComparison.OrdinalIgnoreCase)) return TextNearness.None;
            if (!int.TryParse(entry.AsSpan(0, digits), NumberStyles.None, CultureInfo.InvariantCulture, out int asked) || asked != bars)
                return TextNearness.None;
            return entry.Length - digits >= (bars == 1 ? 3 : 4) ? TextNearness.Whole : TextNearness.Begins;
        }

        /// <summary>Adds the distances of one more entry; an attribute that does not answer to it is out.</summary>
        private static void AddInto(int[] total, int[] distances)
        {
            for (int place = 0; place < total.Length; place++)
                total[place] = total[place] == TextNearness.None || distances[place] == TextNearness.None
                    ? TextNearness.None
                    : total[place] + distances[place];
        }
    }
}
