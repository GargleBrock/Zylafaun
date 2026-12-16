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

        private static readonly object Gate = new();
        private static StyleValueMeanings? _current;
        private static DateTime _currentWritten;

        /// <summary>The meanings in the page beside the program, read again when the
        /// page has been written since it was last read. No page: no meanings.</summary>
        public static StyleValueMeanings Current
        {
            get
            {
                lock (Gate)
                {
                    string path = DefaultFilePath;
                    DateTime written = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
                    if (_current is null || written != _currentWritten)
                    {
                        _current = Load(path);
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

        /// <summary>The meaning's text as the card shows it: the lines of a paragraph
        /// joined, paragraphs apart by one empty line.</summary>
        private static string Paragraphs(string text)
        {
            var paragraphs = Regex.Split(text.Trim(), @"\n\s*\n")
                .Select(p => string.Join(" ", p.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)))
                .Where(p => p.Length > 0);
            return string.Join("\n\n", paragraphs);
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
