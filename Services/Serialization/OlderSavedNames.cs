using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Zylafaun.Services.Serialization
{
    // ─────────────────────────────────────────────────────────────────────────
    // Files saved under names the program no longer uses (his rule, 2026-11-20).
    //
    // His words: "No, no mappings to hidden names or different names. I want
    // everything to be as clear, clean, crisp and consistent as we can get ...
    // We don't have to be backwards compatible with older user-generated data
    // files until it's made public. Just give me a message box warning of what
    // I am about to do, and a count of the number of files or assets, etc.,
    // that are affected."
    //
    // So a name has one form everywhere: in the code, on screen and in a saved
    // file. When a name changes, the stores read the new name only. A file
    // saved under the older name is NOT read as if it were the new one, and is
    // never written over; at the program's start a message box says what was
    // found and how many saved things it touches, and rewrites them under
    // today's names at his word (App.OnStartup).
    //
    // This class is the ONE place an older name is spelled. The changes it
    // knows:
    //   Ruling C149 (2026-11-20). The counterpoint agent's "dissonance judge"
    //   (file name "DissonanceJudgeId") became its dissonance method
    //   ("DissonanceMethodId") and its interval table ("IntervalTableId"); the
    //   methods' own names changed with it.
    //   Ruling C155 fourth amendment (2026-11-24). The style named "Classical
    //   polyphony" became "Late Renaissance polyphony": the entry that holds
    //   Palestrina, Byrd and Lassus. A saved agent, an audit record's agent
    //   and the Studio's kept window state hold a style's name under
    //   "StyleLabel", "StyleComboSelection" and "LastStyleLabel".
    //   Ruling D599 third amendment (2026-12-26). "Late Renaissance polyphony"
    //   is a collection of styles, a name to find a style by, and no style; an
    //   agent is saved under its style's own name. Every agent saved under the
    //   collection's name (or, before that, "Classical polyphony") was made
    //   with Palestrina picked: Lassus and Gesualdo were saved under their own
    //   names from the day each could be picked.
    //   Ruling D601 (2026-12-26). The melody the voices imitate is the soggetto:
    //   an agent's settings "SubjectSource" and "SubjectToneCount" became
    //   "SoggettoSource" and "SoggettoToneCount".
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Finds, counts and rewrites saved files that hold names the program no
    /// longer uses.
    /// </summary>
    public static class OlderSavedNames
    {
        /// <summary>The name files saved before 2026-11-20 gave the dissonance method.</summary>
        public const string OlderMethodName = "DissonanceJudgeId";

        private const string MethodName = "DissonanceMethodId";
        private const string TableName = "IntervalTableId";

        /// <summary>The name files saved before 2026-11-24 gave the style that
        /// holds Palestrina, Byrd and Lassus (ruling C155 fourth amendment).</summary>
        public const string OlderStyleName = "Classical polyphony";

        /// <summary>The collection's name, under which agents made with Palestrina picked
        /// were saved until 2026-12-26 (ruling D599 third amendment).</summary>
        public const string CollectionName = Generators.Counterpoint.StyleSettingsPresets.LateRenaissancePolyphony;

        private const string StyleNameOfToday = Generators.Counterpoint.StyleSettingsPresets.Palestrina;

        /// <summary>The names under which a saved file holds a style's name.</summary>
        private static readonly string[] StyleNameKeys = { "StyleLabel", "StyleComboSelection", "LastStyleLabel" };

        /// <summary>A style's name saved under one of <see cref="StyleNameKeys"/>
        /// as <paramref name="name"/>. A saved thing that merely bears the
        /// words as its own name (an agent he named so) does not match.</summary>
        private static System.Text.RegularExpressions.Regex StyleSavedAs(string name) => new(
            "\"(?:" + string.Join("|", StyleNameKeys) + ")\"\\s*:\\s*\""
            + System.Text.RegularExpressions.Regex.Escape(name) + "\"",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        private static readonly System.Text.RegularExpressions.Regex OlderStyleNameSaved = StyleSavedAs(OlderStyleName);
        private static readonly System.Text.RegularExpressions.Regex CollectionNameSaved = StyleSavedAs(CollectionName);

        /// <summary>The names an agent's settings saved before 2026-12-26 gave the
        /// soggetto's source and its number of tones, each with today's (ruling D601).</summary>
        private static readonly Dictionary<string, string> SoggettoNames = new(StringComparer.Ordinal)
        {
            ["SubjectSource"] = nameof(Generators.Counterpoint.CounterpointPlanSettingsDto.SoggettoSource),
            ["SubjectToneCount"] = nameof(Generators.Counterpoint.CounterpointPlanSettingsDto.SoggettoToneCount),
        };

        /// <summary>One of those names where a setting stands under it; the same words in a
        /// saved thing's own name do not match.</summary>
        private static readonly System.Text.RegularExpressions.Regex OlderSoggettoNameSaved = new(
            "\"(?:" + string.Join("|", SoggettoNames.Keys) + ")\"\\s*:",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>The first change, in the words the message box uses.</summary>
        public const string MethodChange =
            "20 November 2026: the counterpoint agent's dissonance method and interval table took new names.";

        /// <summary>The second change, in the words the message box uses.</summary>
        public const string StyleChange =
            "24 November 2026: the name \"" + OlderStyleName + "\" was given up; the style is \"" + StyleNameOfToday + "\".";

        /// <summary>The third change, in the words the message box uses.</summary>
        public const string CollectionChange =
            "26 December 2026: \"" + CollectionName + "\" is a collection of styles, not a style; the style is \"" + StyleNameOfToday + "\".";

        /// <summary>The fourth change, in the words the message box uses.</summary>
        public const string SoggettoChange =
            "26 December 2026: in an agent's settings, the melody the voices imitate is now named the soggetto, not the subject.";

        /// <summary>One file that holds older names: where it is, what it holds
        /// in plain words, and how many of those hold an older name.</summary>
        public sealed record AffectedFile(string Path, string What, int Count)
        {
            /// <summary>Which of the changes this file's older names come from
            /// (<see cref="MethodChange"/>, <see cref="StyleChange"/>, <see cref="CollectionChange"/>, <see cref="SoggettoChange"/>).</summary>
            public IReadOnlyList<string> Changes { get; init; } = Array.Empty<string>();
        }

        private static bool HoldsOlderMethodName(string json) =>
            json.Contains("\"" + OlderMethodName + "\"", StringComparison.Ordinal);

        private static bool HoldsOlderStyleName(string json) =>
            json.Contains(OlderStyleName, StringComparison.Ordinal) && OlderStyleNameSaved.IsMatch(json);

        private static bool HoldsCollectionName(string json) =>
            json.Contains(CollectionName, StringComparison.Ordinal) && CollectionNameSaved.IsMatch(json);

        private static bool HoldsOlderSoggettoName(string json) => OlderSoggettoNameSaved.IsMatch(json);

        /// <summary>True when a saved file's text holds a name this build no longer reads.</summary>
        public static bool Holds(string? json) =>
            json is not null && (HoldsOlderMethodName(json) || HoldsOlderStyleName(json) || HoldsCollectionName(json)
                || HoldsOlderSoggettoName(json));

        /// <summary>The changes a saved file's older names come from, earliest first.</summary>
        public static IReadOnlyList<string> ChangesIn(string? json)
        {
            var changes = new List<string>();
            if (json is null) return changes;
            if (HoldsOlderMethodName(json)) changes.Add(MethodChange);
            if (HoldsOlderStyleName(json)) changes.Add(StyleChange);
            if (HoldsCollectionName(json)) changes.Add(CollectionChange);
            if (HoldsOlderSoggettoName(json)) changes.Add(SoggettoChange);
            return changes;
        }

        /// <summary>
        /// How many saved things in a file's text hold an older name. A file that
        /// is a list (the audit records), or that holds a list named Agents (the
        /// agent library), counts the entries of the list that hold one; any
        /// other file that holds one counts as one.
        /// </summary>
        public static int CountIn(string json)
        {
            if (!Holds(json)) return 0;
            JsonNode? root;
            try { root = JsonNode.Parse(json); }
            catch (JsonException) { return 1; }

            JsonArray? entries = root as JsonArray ?? (root as JsonObject)?["Agents"] as JsonArray;
            if (entries is null) return 1;
            int count = entries.Count(entry => entry is not null && Holds(entry.ToJsonString()));
            return Math.Max(count, 1);
        }

        /// <summary>Of the files given, those that exist and hold an older name,
        /// each with its count.</summary>
        public static IReadOnlyList<AffectedFile> Scan(IEnumerable<(string Path, string What)> files)
        {
            var affected = new List<AffectedFile>();
            foreach (var (path, what) in files)
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    string text = File.ReadAllText(path);
                    int count = CountIn(text);
                    if (count > 0) affected.Add(new AffectedFile(path, what, count) { Changes = ChangesIn(text) });
                }
                catch (IOException) { /* a file that cannot be read is not counted */ }
                catch (UnauthorizedAccessException) { }
            }
            return affected;
        }

        /// <summary>The files the program reads at their usual places: the agent
        /// library, the audit records and the last composition kept.</summary>
        public static IReadOnlyList<(string Path, string What)> LiveFiles() => new[]
        {
            (Generators.Counterpoint.CounterpointAgentLibrary.DefaultFilePath, "counterpoint agents (the agent library)"),
            (AssetTestingRegistry.DefaultFilePath, "audit records (Asset Testing)"),
            (Composing.LastCompositionStore.DefaultFilePath, "last composition kept"),
        };

        /// <summary>What the message box says: what changed, what was found and
        /// how many, and what each answer does.</summary>
        public static string Describe(IReadOnlyList<AffectedFile> affected)
        {
            // The changes found in these files, earliest first; a list that names
            // none (files not scanned by this class) is told all of them.
            var known = new[] { MethodChange, StyleChange, CollectionChange, SoggettoChange };
            var changes = known
                .Where(change => affected.Any(f => f.Changes.Contains(change)))
                .ToList();
            if (changes.Count == 0) changes = known.ToList();

            var lines = new List<string>
            {
                "This copy of Zylafaun reads only the names it uses today. "
                + (changes.Count == 1 ? "The change found in your saved files:" : "The changes found in your saved files:"),
            };
            lines.AddRange(changes.Select(change => "    " + change));
            lines.Add("");
            lines.Add("Saved under the older names:");
            lines.AddRange(affected.Select(f => $"    {f.Count}  {f.What}"));
            lines.Add("");
            lines.Add($"Rewrite them under the new names? ({affected.Count} file{(affected.Count == 1 ? "" : "s")}, "
                + $"{affected.Sum(f => f.Count)} saved thing{(affected.Sum(f => f.Count) == 1 ? "" : "s")}.)");
            lines.Add("");
            lines.Add("Rewritten, they hold what they held, under the new names; a copy of Zylafaun built before the change "
                + "will not read them. Not rewritten, they stay as they are and this copy closes: it does not read them, "
                + "and it will not start without them.");
            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// The same file text under today's names: every "DissonanceJudgeId" is
        /// replaced, where it stood, by "DissonanceMethodId" with the method's
        /// name of today, followed by "IntervalTableId" with the table the older
        /// name carried. A texture unit (an entry with a "TextureKey") names a
        /// method only: the table is the agent's. And a style's name saved as the
        /// older style name, or as the collection's (under "StyleLabel",
        /// "StyleComboSelection" or "LastStyleLabel"), takes today's; a saved
        /// thing's own name is left alone. And an agent's two settings of the
        /// soggetto stand where they stood, under today's names.
        /// </summary>
        public static string Rewrite(string json)
        {
            var root = JsonNode.Parse(json)
                ?? throw new InvalidDataException("The file is empty.");
            var rewritten = RewriteNode(root)!;
            string text = rewritten.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
            if (Holds(text))
                throw new InvalidDataException("An older name was left after the rewriting.");
            return text;
        }

        private static JsonNode? RewriteNode(JsonNode? node)
        {
            switch (node)
            {
                case JsonObject obj:
                {
                    var result = new JsonObject();
                    bool isTextureUnit = obj.ContainsKey("TextureKey");
                    bool namesItsTable = obj.ContainsKey(TableName);
                    foreach (var (name, value) in obj)
                    {
                        // A style's name saved as the older style name takes today's.
                        if (Array.IndexOf(StyleNameKeys, name) >= 0
                            && value is JsonValue styleName
                            && styleName.TryGetValue<string>(out var savedStyle)
                            && savedStyle is OlderStyleName or CollectionName)
                        {
                            result[name] = StyleNameOfToday;
                            continue;
                        }
                        if (SoggettoNames.TryGetValue(name, out string? soggettoName))
                        {
                            result[soggettoName] = RewriteNode(value);
                            continue;
                        }
                        if (name != OlderMethodName)
                        {
                            result[name] = RewriteNode(value);
                            continue;
                        }
                        // A null method was "inherit the agent's": it is left out.
                        if (value is null) continue;
                        var (method, table) = TodaysNames(value.GetValue<string>());
                        result[MethodName] = method;
                        if (!isTextureUnit && !namesItsTable) result[TableName] = table;
                    }
                    return result;
                }
                case JsonArray array:
                {
                    var result = new JsonArray();
                    foreach (var item in array) result.Add(RewriteNode(item));
                    return result;
                }
                default:
                    return node?.DeepClone();
            }
        }

        /// <summary>The method and the interval table an older name stood for.
        /// The older names are spelled here and nowhere else in the program.</summary>
        private static (string Method, string Table) TodaysNames(string older) => older switch
        {
            "species-table" => ("simple-lookup", "renaissance"),
            "treatment-grammar" => ("grammar-parser", "renaissance"),
            "treatment-grammar-medieval" => ("grammar-parser", "medieval"),
            "treatment-grammar-enchiriadis" => ("grammar-parser", "enchiriadis"),
            "treatment-grammar-franconian" => ("grammar-parser", "franconian"),
            _ => (older, "renaissance"),
        };

        /// <summary>
        /// Rewrites each file in place under today's names. The new text is
        /// written beside the file first and put in its place only when it is
        /// whole, so a failure leaves the file as it was. Returns the files
        /// rewritten; <paramref name="failures"/> names any that could not be.
        /// </summary>
        public static int RewriteFiles(IEnumerable<AffectedFile> files, out IReadOnlyList<string> failures)
        {
            int done = 0;
            var failed = new List<string>();
            foreach (var file in files)
            {
                string beside = file.Path + ".rewriting";
                try
                {
                    string text = Rewrite(File.ReadAllText(file.Path));
                    File.WriteAllText(beside, text);
                    File.Move(beside, file.Path, overwrite: true);
                    done++;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                    or JsonException or InvalidDataException or InvalidOperationException)
                {
                    failed.Add($"{file.Path}: {ex.Message}");
                    try { if (File.Exists(beside)) File.Delete(beside); } catch (IOException) { }
                }
            }
            failures = failed;
            return done;
        }
    }
}
