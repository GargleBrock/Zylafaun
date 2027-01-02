using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Styles
{
    /// <summary>What one value of a style means: the words it is shown under, the
    /// key it is written under in the meanings file, and the meaning.</summary>
    public sealed record StyleValueMeaning(string Key, string Heading, string Text);

    /// <summary>
    /// What each value of the Style Library means (ruling C155, sixth amendment,
    /// 2026-11-25: "help cards first"). The meanings are written in ONE file, the
    /// help page <see cref="FileName"/> under Help\Content, which is also a page of
    /// the help window: the page and the cards cannot say different things. In the
    /// page each value is a heading, then its key alone on a line in backticks, then
    /// its meaning; a group of values is written the same way one heading level up.
    ///
    /// A key is a value's path with the numbers of a list's members and the names of
    /// modes left out: the value at "ByLengthPitchTogether/Dorian/MovePrices/Leap" is
    /// written under "ByLengthPitchTogether/MovePrices/Leap", the one at
    /// "CadenceProfile/LastBassWaysPhrygian/FifthFalls" under
    /// "CadenceProfile/LastBassWays/FifthFalls". A value with no meaning of its own
    /// takes the meaning of the table it stands in (the path one name shorter), but
    /// never the meaning of its group.
    /// </summary>
    public sealed class StyleValueMeanings
    {
        /// <summary>The help page that holds the meanings.</summary>
        public const string FileName = "style-library-values.md";

        /// <summary>The page beside the program: Help\Content under the program's folder.</summary>
        public static string DefaultFilePath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Help", "Content", FileName);

        [ThreadStatic] private static string? _filePathOnThisThread;

        /// <summary>The page the cards read: the one beside the program. A test may name
        /// another, a copy it may write into; the name holds on the test's own thread only.</summary>
        public static string FilePath
        {
            get => _filePathOnThisThread ?? DefaultFilePath;
            internal set => _filePathOnThisThread = value == DefaultFilePath ? null : value;
        }

        private static readonly object Gate = new();
        private static StyleValueMeanings? _current;
        private static string? _currentPath;
        private static DateTime _currentWritten;

        /// <summary>The meanings in the page the cards read, read again when the page has
        /// been written since it was last read. No page: no meanings.</summary>
        public static StyleValueMeanings Current
        {
            get
            {
                lock (Gate)
                {
                    string path = FilePath;
                    DateTime written = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
                    if (_current is null || written != _currentWritten || path != _currentPath)
                    {
                        _current = Load(path);
                        _currentPath = path;
                        _currentWritten = written;
                    }
                    return _current;
                }
            }
        }

        private readonly Dictionary<string, StyleValueMeaning> _entries;

        private StyleValueMeanings(Dictionary<string, StyleValueMeaning> entries) => _entries = entries;

        /// <summary>Every meaning written, by its key.</summary>
        public IReadOnlyDictionary<string, StyleValueMeaning> Entries => _entries;

        /// <summary>The meanings in the page at that path; none when it cannot be read.</summary>
        public static StyleValueMeanings Load(string path)
        {
            try
            {
                return File.Exists(path) ? Parse(File.ReadAllText(path)) : new(new(StringComparer.Ordinal));
            }
            catch (IOException)
            {
                return new(new(StringComparer.Ordinal));
            }
            catch (UnauthorizedAccessException)
            {
                return new(new(StringComparer.Ordinal));
            }
        }

        private static readonly Regex KeyLine = new(@"^`([A-Za-z0-9/\-]+)`\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex HeadingLine = new(@"^(#{1,6})\s+(.*?)\s*$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The meanings in a page's text. An entry is a heading line, its key line
        /// right under it (blank lines between are allowed), and the lines that
        /// follow up to the next heading. A heading with no key line under it (the
        /// page's title, a section of notes) holds no meaning.
        /// </summary>
        public static StyleValueMeanings Parse(string markdown)
        {
            var entries = new Dictionary<string, StyleValueMeaning>(StringComparer.Ordinal);
            string? heading = null;
            string? key = null;
            var text = new StringBuilder();

            void Close()
            {
                if (key is not null && heading is not null)
                    entries[key] = new StyleValueMeaning(key, heading, Paragraphs(text.ToString()));
                key = null;
                text.Clear();
            }

            foreach (string raw in markdown.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                var headingMatch = HeadingLine.Match(line);
                if (headingMatch.Success)
                {
                    Close();
                    heading = headingMatch.Groups[2].Value;
                    continue;
                }
                if (key is null)
                {
                    var keyMatch = KeyLine.Match(line);
                    if (keyMatch.Success && heading is not null)
                    {
                        key = keyMatch.Groups[1].Value;
                        continue;
                    }
                    if (line.Length > 0) heading = null; // text under a heading that has no key
                    continue;
                }
                text.Append(line).Append('\n');
            }
            Close();
            return new StyleValueMeanings(entries);
        }

        /// <summary>
        /// The meaning's text as the card shows it: every line as it is written, the
        /// spaces before it kept (a line with two spaces before it is drawn indented on a
        /// card), and one empty line between paragraphs. Until 2026-12-19 the lines of a
        /// paragraph were joined, so a list written one entry a line ran together on the
        /// card, and words edited on a card did not come back as they were typed.
        /// </summary>
        private static string Paragraphs(string text)
        {
            var kept = new List<string>();
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimEnd();
                if (line.Length == 0 && (kept.Count == 0 || kept[^1].Length == 0)) continue;
                kept.Add(line);
            }
            if (kept.Count > 0 && kept[^1].Length == 0) kept.RemoveAt(kept.Count - 1);
            return string.Join("\n", kept);
        }

        // ── Writing a meaning back into the page ────────────────────────────────

        /// <summary>
        /// Writes new words for the meaning under that key into the page at that path (his
        /// order 2026-12-19: the Style Library's help cards are to be editable). Only that
        /// meaning's lines change; the page's line ends and its byte-order mark stay as
        /// they are. Throws with a plain message, and writes nothing, when the page has no
        /// such key or the words cannot stand under one.
        /// </summary>
        public static void Write(string path, string key, string words)
        {
            byte[] bytes = File.ReadAllBytes(path);
            bool mark = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string page = Encoding.UTF8.GetString(bytes, mark ? 3 : 0, bytes.Length - (mark ? 3 : 0));
            string written = WithWords(page, key, words);
            if (written != page) File.WriteAllText(path, written, new UTF8Encoding(mark));
        }

        /// <summary>The page's text with new words under that key; see <see cref="Write"/>.</summary>
        public static string WithWords(string markdown, string key, string words)
        {
            string newWords = Paragraphs(words);
            if (newWords.Length == 0)
                throw new InvalidOperationException("A card's words cannot be empty.");
            if (newWords.Split('\n').Any(l => HeadingLine.IsMatch(l)))
                throw new InvalidOperationException(
                    "A line of the card begins with the sign # and a space, which marks a heading in the help page. Take the sign away, or put a word before it.");

            string lineEnd = markdown.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var lines = markdown.Replace("\r\n", "\n").Split('\n').ToList();

            // The key's line counts only where Parse would take it for one: the first line
            // with words in it under a heading.
            int keyLine = -1;
            bool underAHeading = false;
            for (int i = 0; i < lines.Count && keyLine < 0; i++)
            {
                string line = lines[i].TrimEnd();
                if (HeadingLine.IsMatch(line)) underAHeading = true;
                else if (line.Length > 0)
                {
                    if (underAHeading && KeyLine.Match(line) is { Success: true } m && m.Groups[1].Value == key) keyLine = i;
                    underAHeading = false;
                }
            }
            if (keyLine < 0)
                throw new InvalidOperationException($"The help page {FileName} holds no words under the name {key}, so nothing was written.");

            int next = keyLine + 1;
            while (next < lines.Count && !HeadingLine.IsMatch(lines[next].TrimEnd())) next++;

            // The empty lines before and after the old words stay as they stand.
            int first = keyLine + 1, last = next - 1;
            while (first < next && lines[first].Trim().Length == 0) first++;
            while (last > first && lines[last].Trim().Length == 0) last--;
            if (first == next) // a key with no words under it yet
                lines.InsertRange(keyLine + 1, newWords.Split('\n').Prepend("").Append(""));
            else
            {
                lines.RemoveRange(first, last - first + 1);
                lines.InsertRange(first, newWords.Split('\n'));
            }
            return string.Join(lineEnd, lines);
        }

        // ── From a value's path to its key ──────────────────────────────────────

        private static readonly Regex WholeModeName = new(
            "^(Hypo)?(dorian|phrygian|lydian|mixolydian|aeolian|ionian)$|^AllModes$",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        private static readonly Regex ModeNameAtTheEnd = new(
            "(?<=.)(Dorian|Phrygian|Lydian|Mixolydian|Aeolian|Ionian)$", RegexOptions.CultureInvariant);

        /// <summary>
        /// The key a value's meaning is written under: its path without the
        /// numbers of a list's members and without the names of modes, whether a
        /// mode is a name of its own in the path ("Dorian", "AllModes") or the
        /// end of a name ("LastBassWaysDorian").
        /// </summary>
        public static string KeyOf(string path)
        {
            // A value's figure for a number of voices means what the value means (ruling C224).
            StyleLibrary.IsVoicesPath(path, out _, out path);
            var names = new List<string>();
            foreach (string name in path.Split(StyleValueTree.Separator))
            {
                if (name.Length == 0 || name.All(char.IsDigit) || WholeModeName.IsMatch(name)) continue;
                names.Add(ModeNameAtTheEnd.Replace(name, ""));
            }
            return string.Join(StyleValueTree.Separator, names);
        }

        /// <summary>
        /// The meaning of the value at that path: the meaning written under its key,
        /// or else under the key of the table it stands in, one name shorter at a
        /// time, down to the name under the group. Null when none is written.
        /// </summary>
        public StyleValueMeaning? Of(string path)
        {
            string key = KeyOf(path);
            bool single = !key.Contains(StyleValueTree.Separator);
            while (true)
            {
                if (_entries.TryGetValue(key, out var meaning)) return meaning;
                int last = key.LastIndexOf(StyleValueTree.Separator);
                if (single || last < 0) return null;
                key = key.Substring(0, last);
                if (!key.Contains(StyleValueTree.Separator)) return null; // never the group's meaning
            }
        }

        /// <summary>The meaning of a group of values (the first name of their paths).</summary>
        public StyleValueMeaning? OfGroup(string groupName) =>
            _entries.TryGetValue(groupName, out var meaning) ? meaning : null;

        // ── What the window's bars and boxes say ────────────────────────────────

        /// <summary>The key, in the page, of the words on every category's bar.</summary>
        public const string CategoryBarKey = "StyleLibraryWindow/CategoryBar";

        /// <summary>The key of the words on every section's bar.</summary>
        public const string SectionBarKey = "StyleLibraryWindow/SectionBar";

        /// <summary>The key of the words on a section's bar that stands at the very top of the list
        /// (<see cref="StyleValueSections.AtTheTopIn"/>): "Chromatic writing" is under
        /// "StyleLibraryWindow/ChromaticWriting".</summary>
        public static string TopBarKey(string section) =>
            "StyleLibraryWindow/" + string.Concat(section.Split(' ').Select(w => char.ToUpperInvariant(w[0]) + w[1..]));

        /// <summary>The key of the words that stand last on every value's box.</summary>
        public const string ValueBoxKey = "StyleLibraryWindow/ValueBox";

        /// <summary>The key of the words on the button that restores one bar's values.</summary>
        public const string RestoreBarKey = "StyleLibraryWindow/RestoreTheseDefaults";

        /// <summary>The words written under exactly that key; null when none are.</summary>
        public StyleValueMeaning? Under(string key) => _entries.TryGetValue(key, out var meaning) ? meaning : null;

        // ── The rules of a style's dissonance grammar ───────────────────────────

        /// <summary>The group of a style's values that holds one weight a rule.</summary>
        public const string RuleWeightGroup = "RuleWeightSettings";

        /// <summary>What the rule of that id means, as written under its rule weight;
        /// null when nothing is written for it.</summary>
        public StyleValueMeaning? OfRule(string ruleId) =>
            _entries.TryGetValue(RuleWeightGroup + StyleValueTree.Separator + ruleId, out var meaning) ? meaning : null;

        /// <summary>
        /// Ruling C153 first amendment (2026-11-22): the three rules of the weak
        /// minim, whose number is the SHARE of weak minims, in percent, where the
        /// rule withholds its figure — neither a cost nor a hardness.
        /// </summary>
        private static readonly HashSet<string> WithheldShareRules = new(StringComparer.Ordinal)
        {
            ModalRuleKeys.ConsonantFourth,
            ModalRuleKeys.PassingCrotchetOnWeakMinim,
            ModalRuleKeys.AscendingPassingMinim,
        };

        /// <summary>
        /// The device-license rules: their number is the COST OF USING the device
        /// (0 = freely licensed, 100 = effectively banned), read inverted from the
        /// enforcement rules around them. The 9-8 and escape rows were missing once
        /// (found 2026-08-06): both ARE cost-of-use licenses.
        /// </summary>
        private static readonly HashSet<string> LicenseRules = new(StringComparer.Ordinal)
        {
            ModalRuleKeys.PassingTone,
            ModalRuleKeys.NeighborTone,
            ModalRuleKeys.Suspension76,
            ModalRuleKeys.Suspension43,
            ModalRuleKeys.Suspension23,
            ModalRuleKeys.Suspension98,
            ModalRuleKeys.EscapeTone,
            ModalRuleKeys.Cambiata,
            ModalRuleKeys.Anticipation,
        };

        /// <summary>What a rule's number, 0 to 100, measures: one line.</summary>
        public static string RuleWeightScale(string ruleId) =>
            WithheldShareRules.Contains(ruleId)
                ? "Share of weak minims where it is withheld: 0 = none · 100 = all"
            : LicenseRules.Contains(ruleId)
                ? "Cost of using this device: 0 = freely licensed · 100 = effectively banned"
                : "0 = rule off · 1 = default hardness · 100 = effectively hard";
    }
}
