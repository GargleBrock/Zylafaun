using System;
using System.Collections.Generic;
using System.IO;

namespace Zylafaun.Services.Playback
{
    /// <summary>Which kind of location a patch file came from.</summary>
    public enum PluginPatchSourceKind
    {
        Factory = 0,    // installed with the plugin
        ThirdParty = 1, // the plugin's third-party library folder
        User = 2,       // the user's own saves
    }

    /// <summary>One folder a plugin's preset files live in.</summary>
    public sealed record PluginPatchFolder(string Path, PluginPatchSourceKind Kind);

    /// <summary>
    /// One plugin the patch catalog knows: the plugin library to load, the folders
    /// its preset files live in, and the file extension that counts as a preset.
    /// The registry below holds one of these per supported plugin — Surge XT alone
    /// today; adding a plugin is adding an entry (D238 discussion, 2026-08-25).
    /// </summary>
    public sealed record PluginPatchPlugin(
        string PluginName,
        string ClapPath,
        IReadOnlyList<PluginPatchFolder> Folders,
        string Extension);

    /// <summary>One preset file found on disk.</summary>
    /// <param name="DisplayName">The file name without its extension.</param>
    /// <param name="Category">The folder path under the scanned root ("Pads",
    /// "MPE"); when the file sits directly in the scanned root, the kind's own
    /// name ("User").</param>
    /// <param name="FullPath">The absolute path handed to preset loading.</param>
    public sealed record PluginPatchRecord(
        string DisplayName,
        string Category,
        string FullPath,
        PluginPatchSourceKind Source,
        string PluginName);

    /// <summary>
    /// Finds the preset files of the plugins the app can host. No window involved;
    /// the Plugin Patch Picker dialog is one caller (ruling D78).
    /// </summary>
    public static class PluginPatchCatalog
    {
        /// <summary>The supported plugins. One entry today: Surge XT.</summary>
        public static IReadOnlyList<PluginPatchPlugin> Registry { get; } = new[]
        {
            new PluginPatchPlugin(
                "Surge XT",
                @"C:\Program Files\Common Files\CLAP\Surge Synth Team\Surge XT.clap",
                new[]
                {
                    new PluginPatchFolder(@"C:\ProgramData\Surge XT\patches_factory",
                                          PluginPatchSourceKind.Factory),
                    new PluginPatchFolder(@"C:\ProgramData\Surge XT\patches_3rdparty",
                                          PluginPatchSourceKind.ThirdParty),
                    new PluginPatchFolder(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                                     "Surge XT", "Patches"),
                        PluginPatchSourceKind.User),
                },
                ".fxp"),
        };

        /// <summary>
        /// Scans one plugin's folders and returns every preset file found, ordered
        /// by source kind, then category, then name. A folder that does not exist
        /// is skipped silently — the user folder, for one, exists only after the
        /// first save in the plugin's own editor.
        /// </summary>
        public static List<PluginPatchRecord> Scan(PluginPatchPlugin plugin)
        {
            var records = new List<PluginPatchRecord>();
            foreach (var folder in plugin.Folders)
            {
                if (!Directory.Exists(folder.Path))
                    continue;
                foreach (string file in Directory.EnumerateFiles(
                             folder.Path, "*" + plugin.Extension, SearchOption.AllDirectories))
                {
                    // Category = the TOP folder under the scanned root only. Surge's
                    // third-party library nests 329 directories under 32 author
                    // folders; one category per directory made 314 categories, a
                    // list no drop list can usefully offer. The full path still
                    // separates the files; only the grouping is flattened.
                    string relativeDir = Path.GetDirectoryName(
                        Path.GetRelativePath(folder.Path, file)) ?? "";
                    string category = relativeDir.Length == 0
                        ? folder.Kind.ToString()
                        : relativeDir.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
                    records.Add(new PluginPatchRecord(
                        Path.GetFileNameWithoutExtension(file),
                        category,
                        Path.GetFullPath(file),
                        folder.Kind,
                        plugin.PluginName));
                }
            }
            records.Sort((a, b) =>
            {
                int byKind = a.Source.CompareTo(b.Source);
                if (byKind != 0) return byKind;
                int byCategory = string.Compare(a.Category, b.Category, StringComparison.OrdinalIgnoreCase);
                if (byCategory != 0) return byCategory;
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.OrdinalIgnoreCase);
            });
            return records;
        }
    }
}
