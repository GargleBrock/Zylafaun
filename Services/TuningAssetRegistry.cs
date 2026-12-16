using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models.Resources.Tunings;

namespace Zylafaun.Services
{
    /// <summary>
    /// The library of preferred tunings — the Tunings lane under System Assets in the
    /// Assets panel (ruling D135 part 3). Persists to user-local storage so the library
    /// survives between sessions. Same singleton shape as
    /// <see cref="RhythmAssetRegistry"/>; keyed by
    /// <see cref="TuningAsset.ResourceNameId"/>, so registering under an existing name
    /// replaces that entry.
    ///
    /// <para><b>This library is not where a composition's tuning lives.</b> A
    /// composition carries its own frozen copy, taken at the moment the tuning was
    /// chosen (D135 part 2). Renaming or deleting an entry here therefore cannot change
    /// or silence any composition already written.</para>
    /// </summary>
    public sealed class TuningAssetRegistry
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "Tunings"
        );

        private static readonly string AssetsFilePath = Path.Combine(StoragePath, "GlobalTuningAssets.json");

        /// <summary>
        /// Where the tunings that ship with the program live, beside the exe. Set by
        /// tests to a folder of their own; never null in a real run.
        /// </summary>
        internal static string BuiltInTuningsFolder { get; set; } =
            Path.Combine(AppContext.BaseDirectory, "Resources", "Tunings");

        private readonly Dictionary<string, TuningAsset> _assets = new(StringComparer.Ordinal);
        private readonly HashSet<string> _seededBuiltIns = new(StringComparer.Ordinal);
        private static readonly object _lock = new();

        private static TuningAssetRegistry? _instance;

        public static TuningAssetRegistry Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new TuningAssetRegistry();
                }
            }
        }

        private TuningAssetRegistry()
        {
            EnsureStorageDirectory();
            LoadAssets();
            SeedBuiltInTunings();
        }

        public TuningAsset? Get(string resourceNameId)
        {
            lock (_lock)
            {
                return _assets.TryGetValue(resourceNameId, out var asset) ? asset : null;
            }
        }

        public IReadOnlyList<TuningAsset> GetAll()
        {
            lock (_lock)
            {
                return _assets.Values.ToList();
            }
        }

        /// <summary>
        /// Registers or replaces the entry under its
        /// <see cref="TuningAsset.ResourceNameId"/>.
        /// </summary>
        public void Register(TuningAsset asset)
        {
            ArgumentNullException.ThrowIfNull(asset);
            if (string.IsNullOrWhiteSpace(asset.ResourceNameId))
                throw new ArgumentException("A tuning needs a name.", nameof(asset));

            lock (_lock)
            {
                _assets[asset.ResourceNameId] = asset;
                SaveAssets();
            }

            RaiseAssetsChanged();
        }

        /// <summary>Deletes the entry under the given name. Returns true if it existed.</summary>
        public bool Delete(string resourceNameId)
        {
            bool removed;
            lock (_lock)
            {
                removed = _assets.Remove(resourceNameId);
                if (removed)
                    SaveAssets();
            }

            if (removed)
                RaiseAssetsChanged();
            return removed;
        }

        public event EventHandler? AssetsChanged;

        private void RaiseAssetsChanged()
        {
            try
            {
                AssetsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // UI subscribers should not be able to break registry operations.
            }
        }

        /// <summary>
        /// Puts the tunings that ship with the program into the library — the files
        /// under <see cref="BuiltInTuningsFolder"/>, each a Scala scale file with its
        /// keyboard mapping file beside it where it has one, paired by file name.
        ///
        /// <para><b>Each one is seeded once and once only.</b> The library records the
        /// names it has already seeded, so a tuning the user deletes stays deleted and
        /// one he edits keeps his edit — the shipped file does not come back and
        /// overwrite either. A tuning added to the program in a later version is not in
        /// that record yet, so it does arrive.</para>
        ///
        /// <para>A shipped file that cannot be read is skipped and logged rather than
        /// stopping the rest of the library from loading.</para>
        /// </summary>
        private void SeedBuiltInTunings()
        {
            var folder = BuiltInTuningsFolder;
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            {
                System.Diagnostics.Debug.WriteLine($"[TuningAssetRegistry] No built-in tunings folder at {folder}");
                return;
            }

            var seededAnything = false;

            foreach (var (name, asset) in ReadBuiltInTunings(folder))
            {
                lock (_lock)
                {
                    if (!_seededBuiltIns.Add(name))
                        continue; // already seeded once; his copy stands

                    if (asset is not null)
                    {
                        _assets[name] = asset;
                    }
                    seededAnything = true;
                }
            }

            if (!seededAnything)
                return;

            lock (_lock)
                SaveAssets();

            System.Diagnostics.Debug.WriteLine($"[TuningAssetRegistry] Library now holds {_assets.Count} tuning(s)");
            RaiseAssetsChanged();
        }

        /// <summary>
        /// Reads the tunings that ship with the program out of a folder: every
        /// <c>.scl</c> file, each paired with the <c>.kbm</c> file of the same base name
        /// where one is there, since a scale and its keyboard mapping belong in one
        /// asset (D135 amendment). Returns the entry's name and the asset, or the name
        /// and null when that file could not be read — the caller decides what to do
        /// about a bad one, and one bad file never costs the rest of the library.
        /// <para>Separate from the seeding above so it can be checked against the real
        /// shipped folder without touching anyone's stored library.</para>
        /// </summary>
        internal static List<(string Name, TuningAsset? Asset)> ReadBuiltInTunings(string folder)
        {
            var found = new List<(string, TuningAsset?)>();
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                return found;

            foreach (var scalePath in Directory.EnumerateFiles(folder, "*.scl", SearchOption.TopDirectoryOnly)
                         .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                var name = Path.GetFileNameWithoutExtension(scalePath);
                try
                {
                    var mappingPath = Path.ChangeExtension(scalePath, ".kbm");
                    found.Add((name, TuningAsset.FromFiles(name, scalePath, File.Exists(mappingPath) ? mappingPath : null)));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[TuningAssetRegistry] Built-in tuning '{name}' could not be read: {ex.Message}");
                    found.Add((name, null));
                }
            }

            return found;
        }

        private static void EnsureStorageDirectory()
        {
            if (!Directory.Exists(StoragePath))
                Directory.CreateDirectory(StoragePath);
        }

        private void LoadAssets()
        {
            lock (_lock)
            {
                if (!File.Exists(AssetsFilePath))
                    return;

                try
                {
                    var (loaded, seeded) = DeserializeStore(File.ReadAllText(AssetsFilePath));
                    _assets.Clear();
                    foreach (var asset in loaded)
                        _assets[asset.ResourceNameId] = asset;
                    _seededBuiltIns.Clear();
                    foreach (var name in seeded)
                        _seededBuiltIns.Add(name);
                    System.Diagnostics.Debug.WriteLine($"[TuningAssetRegistry] Loaded {_assets.Count} tuning assets");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[TuningAssetRegistry] Failed to load tuning assets: {ex.Message}");
                }
            }
        }

        private void SaveAssets()
        {
            lock (_lock)
            {
                try
                {
                    File.WriteAllText(AssetsFilePath, SerializeAssets(_assets.Values, _seededBuiltIns));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[TuningAssetRegistry] Failed to save tuning assets: {ex.Message}");
                }
            }
        }

        // ── Serialization (self-contained; internal for unit tests) ──

        internal static string SerializeAssets(IEnumerable<TuningAsset> assets, IEnumerable<string>? seededBuiltIns = null)
        {
            var dto = new TuningStoreDto
            {
                Tunings = assets.Select(TuningAssetDto.From).ToList(),
                SeededBuiltIns = seededBuiltIns?.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList()
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
            return JsonSerializer.Serialize(dto, options);
        }

        internal static List<TuningAsset> DeserializeAssets(string json) => DeserializeStore(json).Assets;

        internal static (List<TuningAsset> Assets, List<string> SeededBuiltIns) DeserializeStore(string json)
        {
            var assets = new List<TuningAsset>();
            var seeded = new List<string>();

            var dto = JsonSerializer.Deserialize<TuningStoreDto>(json);
            if (dto is null)
                return (assets, seeded);

            foreach (var entry in dto.Tunings ?? new List<TuningAssetDto>())
            {
                var asset = entry.ToAsset();
                if (asset is not null)
                    assets.Add(asset);
            }

            if (dto.SeededBuiltIns is not null)
                seeded.AddRange(dto.SeededBuiltIns.Where(n => !string.IsNullOrWhiteSpace(n)));

            return (assets, seeded);
        }

        private sealed class TuningStoreDto
        {
            public List<TuningAssetDto>? Tunings { get; set; }

            /// <summary>
            /// Names of the tunings that ship with the program which have already been
            /// put into this library. A name here is never seeded again, so a deleted
            /// built-in stays deleted and an edited one keeps its edit.
            /// </summary>
            public List<string>? SeededBuiltIns { get; set; }
        }
    }

    /// <summary>
    /// The stored form of a <see cref="TuningAsset"/>: the two Scala files' text and
    /// the names they came from. Shared by the tuning library's own file and by the
    /// copy embedded in a saved composition, so the two can never drift apart.
    /// </summary>
    public sealed class TuningAssetDto
    {
        public string? Name { get; set; }
        public string? ScaleFileText { get; set; }
        public string? KeyboardMappingFileText { get; set; }
        public string? ScaleFileName { get; set; }
        public string? KeyboardMappingFileName { get; set; }
        public DateTime? CreatedUtc { get; set; }

        public static TuningAssetDto From(TuningAsset asset) => new()
        {
            Name = asset.ResourceNameId,
            ScaleFileText = asset.ScaleFileText,
            KeyboardMappingFileText = asset.KeyboardMappingFileText,
            ScaleFileName = asset.ScaleFileName,
            KeyboardMappingFileName = asset.KeyboardMappingFileName,
            CreatedUtc = asset.CreatedUtc
        };

        /// <summary>
        /// The asset this entry describes, or null when the entry carries no name or no
        /// scale text — the two things without which it is not a tuning at all. A file
        /// hand-edited into that state loses the entry rather than the whole library.
        /// </summary>
        public TuningAsset? ToAsset()
        {
            if (string.IsNullOrWhiteSpace(Name) || string.IsNullOrWhiteSpace(ScaleFileText))
                return null;

            return new TuningAsset
            {
                ResourceNameId = Name,
                ScaleFileText = ScaleFileText,
                KeyboardMappingFileText = string.IsNullOrWhiteSpace(KeyboardMappingFileText) ? null : KeyboardMappingFileText,
                ScaleFileName = ScaleFileName,
                KeyboardMappingFileName = KeyboardMappingFileName,
                CreatedUtc = CreatedUtc
            };
        }
    }
}
