using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Zylafaun.Models.Sketch;

namespace Zylafaun.Services.Palettes
{
    /// <summary>
    /// The System palettes saved while a palette could hold assets, put into today's form
    /// once (D252 sixteenth amendment, point 5a of the plan he approved 2026-12-13: "Your
    /// two saved palettes, All Rhythm Cells and Rhythms, are converted once, with names
    /// and order kept. I copy both files first").
    /// <para>
    /// A button saved then names an asset by the key of its type (TypeKey "Rhythms",
    /// "RhythmicCells") and its name. Each such asset is made into an attribute and
    /// entered into the system attribute library (<see cref="AssetAttributes.PutInto"/>),
    /// and the button names that attribute instead. This class is the only place that
    /// knows the older form; a store with no asset in it is left alone, so the step runs
    /// at every start and does something once. Local palettes have no such step: no
    /// composition held a palette on the day (229 files looked at).
    /// </para>
    /// </summary>
    internal static class SavedPaletteConversion
    {
        /// <summary>What a conversion did; <paramref name="NotFound"/> names the assets that no longer exist.</summary>
        public sealed record Outcome(int Palettes, int Buttons, IReadOnlyList<string> NotFound);

        /// <summary>
        /// Converts the palette store's file, when a palette in it holds an asset. Both
        /// files are copied first, beside themselves ("….before-attributes-date_time.json").
        /// The palettes are rewritten only once every attribute they will name is in the
        /// library's own file. Returns null when there was nothing to convert, or when the
        /// library could not be written, the palettes then being as they were.
        /// </summary>
        public static Outcome? ConvertFile(
            string palettesPath, string libraryPath, IAttributeStore library, Func<string?, string, object?> find)
        {
            if (!File.Exists(palettesPath)) return null;
            string json = File.ReadAllText(palettesPath);
            if (AssetButtons(Parse(json)).Count == 0) return null;

            string stamp = $".before-attributes-{DateTime.Now:yyyy-MM-dd_HHmmss}";
            CopyBeside(palettesPath, stamp);
            if (File.Exists(libraryPath)) CopyBeside(libraryPath, stamp);

            var (converted, outcome, names) = Convert(json, library, find);

            var written = File.Exists(libraryPath)
                ? SystemAttributeLibrary.Deserialize(File.ReadAllText(libraryPath))
                    .Select(a => a.Name).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>();
            if (!names.All(written.Contains)) return null;

            File.WriteAllText(palettesPath, converted);
            return outcome;
        }

        /// <summary>
        /// The store's text with every asset button naming the attribute its asset became.
        /// The palettes, their order and the order of their buttons are untouched. A button
        /// whose asset no longer exists keeps its name and, as before, makes no button.
        /// </summary>
        public static (string Json, Outcome Outcome, IReadOnlyList<string> Names) Convert(
            string json, IAttributeStore library, Func<string?, string, object?> find)
        {
            var root = Parse(json);
            var buttons = AssetButtons(root);

            var notFound = new List<string>();
            var found = new List<JsonObject>();
            var made = new List<ZyAttribute>();
            foreach (var button in buttons)
            {
                string? kind = KindOf(button);
                string name = Text(button, "TargetId") ?? "";
                if (AssetAttributes.SymbolOf(kind) != Models.ZySymbol.Undefined && find(kind, name) is { } asset)
                {
                    found.Add(button);
                    made.Add(AssetAttributes.Make(kind!, name, asset));
                }
                else
                {
                    notFound.Add($"{kind}: {name}");
                }
            }

            // No one is there to answer at the program's start: an attribute that already
            // stands for an asset is used as it is.
            var names = AssetAttributes.PutInto(library, made, _ => false);
            for (int i = 0; i < found.Count; i++)
                found[i]["TargetId"] = names[i];

            foreach (var button in AllButtons(root))
                foreach (string older in OlderFields)
                    button.Remove(older);

            int palettes = buttons.Select(b => b.Parent?.Parent).Distinct().Count();
            return (root?.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) ?? json,
                new Outcome(palettes, found.Count, notFound), names);
        }

        /// <summary>What a button carried then and does not now.</summary>
        private static readonly string[] OlderFields = { "Kind", "TypeKey", "AssetCategoryName", "IsComplete" };

        private static JsonNode? Parse(string json)
        {
            try { return JsonNode.Parse(json); }
            catch (JsonException) { return null; }
        }

        private static List<JsonObject> AllButtons(JsonNode? root) =>
            ((root as JsonObject)?["Palettes"] as JsonArray ?? new JsonArray())
                .OfType<JsonObject>()
                .SelectMany(palette => (palette["Buttons"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
                .ToList();

        private static List<JsonObject> AssetButtons(JsonNode? root) =>
            AllButtons(root).Where(button => !string.IsNullOrEmpty(KindOf(button))).ToList();

        /// <summary>The asset type a button names; null for an attribute's button, which names none.</summary>
        private static string? KindOf(JsonObject button) =>
            Text(button, "TypeKey") is { Length: > 0 } key ? key : Text(button, "AssetCategoryName");

        private static string? Text(JsonObject node, string field) =>
            node[field] is JsonValue value && value.TryGetValue(out string? text) ? text : null;

        private static void CopyBeside(string path, string stamp) =>
            File.Copy(path, Path.Combine(
                Path.GetDirectoryName(path) ?? "",
                Path.GetFileNameWithoutExtension(path) + stamp + Path.GetExtension(path)));
    }
}
