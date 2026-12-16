using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;

namespace Zylafaun.Services
{
    /// <summary>
    /// Manages system-wide hand-authored rhythm assets (see <see cref="RhythmAsset"/>).
    /// Persists to user-local storage for retrieval across sessions. Same singleton
    /// shape as <see cref="MeterRegistry"/>; keyed by <see cref="RhythmAsset.ResourceNameId"/>,
    /// so registering under an existing name replaces that asset.
    /// </summary>
    public sealed class RhythmAssetRegistry
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "Rhythms"
        );

        private static readonly string AssetsFilePath = Path.Combine(StoragePath, "GlobalRhythmAssets.json");

        private readonly Dictionary<string, RhythmAsset> _assets = new(StringComparer.Ordinal);

        // Names of system cells already seeded once (whether or not they still exist):
        // a system cell the user deleted or replaced must not come back at the next
        // launch. Persisted beside the assets, same as TuningAssetRegistry does it.
        private readonly HashSet<string> _seededSystemRhythms = new(StringComparer.Ordinal);

        private static readonly object _lock = new();

        private static RhythmAssetRegistry? _instance;

        public static RhythmAssetRegistry Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new RhythmAssetRegistry();
                }
            }
        }

        private RhythmAssetRegistry()
        {
            EnsureStorageDirectory();
            LoadAssets();
            SeedSystemRhythms();
        }

        /// <summary>
        /// Puts each compiled system cell (<see cref="SystemTraditionalRhythms"/>, plan phase
        /// 8a) into the store the FIRST time its name is seen; after that the user's
        /// copy stands — an edited cell keeps its edits, a deleted one stays deleted.
        /// </summary>
        private void SeedSystemRhythms()
        {
            bool changed = false;
            lock (_lock)
            {
                changed = ApplySystemRhythmSeeding(
                    _assets, _seededSystemRhythms, SystemTraditionalRhythms.All, SystemTraditionalRhythms.Retired);
                if (changed)
                    SaveAssets();
            }

            if (changed)
                RaiseAssetsChanged();
        }

        /// <summary>The seeding step alone, pure over its arguments (internal for unit tests).</summary>
        internal static bool ApplySystemRhythmSeeding(
            Dictionary<string, RhythmAsset> assets,
            HashSet<string> seededNames,
            IReadOnlyList<RhythmAsset> systemCells,
            IReadOnlyList<string>? retiredNames = null)
        {
            bool changed = false;

            // A cell an earlier build shipped and this one does not: its copy goes,
            // and its name leaves the seeded set so a later build could ship it
            // again. Only an UNTOUCHED copy is removed — one carrying the user's own
            // provenance is his work under that name and is left exactly as it is.
            foreach (var retired in retiredNames ?? Array.Empty<string>())
            {
                if (assets.TryGetValue(retired, out var stale) && stale.IsSystemRhythm)
                {
                    assets.Remove(retired);
                    changed = true;
                }
                if (seededNames.Remove(retired))
                    changed = true;
            }

            foreach (var cell in systemCells)
            {
                if (seededNames.Add(cell.ResourceNameId))
                {
                    if (!assets.ContainsKey(cell.ResourceNameId))
                        assets[cell.ResourceNameId] = cell;
                    changed = true;
                    continue;
                }

                // Seeded before. An UNTOUCHED system copy is refreshed when the
                // compiled definition has changed, so a corrected geometry reaches a
                // store seeded by an earlier build (Son Clave 3-2 was seeded as one
                // 4/4 bar of sixteenths and is two bars of eighths). The user's own
                // work is still untouchable: saving over a cell's name in the studio
                // produces an asset with IsSystemRhythm false, and a deleted cell is
                // absent from the store and stays absent.
                if (assets.TryGetValue(cell.ResourceNameId, out var existing)
                    && existing.IsSystemRhythm
                    && !SameGrid(existing, cell))
                {
                    assets[cell.ResourceNameId] = cell;
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>
        /// Whether two rhythms carry the same grid — the asset's whole definition:
        /// signature, bar count, lattice resolution, and the attacks with their
        /// levels and written durations. Record equality will not serve, because
        /// <see cref="RhythmAsset.Onsets"/> is an ImmutableArray, whose equality is
        /// by reference.
        /// </summary>
        private static bool SameGrid(RhythmAsset a, RhythmAsset b)
        {
            if (a.Signature != b.Signature
                || a.BarCount != b.BarCount
                || a.GridResolution != b.GridResolution
                || a.UpbeatPositions != b.UpbeatPositions
                || a.Onsets.Length != b.Onsets.Length)
                return false;

            for (int i = 0; i < a.Onsets.Length; i++)
                if (a.Onsets[i] != b.Onsets[i])
                    return false;

            return true;
        }

        public RhythmAsset? Get(string resourceNameId)
        {
            lock (_lock)
            {
                return _assets.TryGetValue(resourceNameId, out var asset) ? asset : null;
            }
        }

        public IReadOnlyList<RhythmAsset> GetAll()
        {
            lock (_lock)
            {
                return _assets.Values.ToList();
            }
        }

        /// <summary>
        /// Registers or replaces the asset under its <see cref="RhythmAsset.ResourceNameId"/>.
        /// </summary>
        public void Register(RhythmAsset asset)
        {
            ArgumentNullException.ThrowIfNull(asset);

            lock (_lock)
            {
                _assets[asset.ResourceNameId] = asset;
                SaveAssets();
            }

            RaiseAssetsChanged();
        }

        /// <summary>Deletes the asset under the given name. Returns true if it existed.</summary>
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
                    _seededSystemRhythms.Clear();
                    foreach (var name in seeded)
                        _seededSystemRhythms.Add(name);
                    System.Diagnostics.Debug.WriteLine($"[RhythmAssetRegistry] Loaded {_assets.Count} rhythm assets");
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[RhythmAssetRegistry] Failed to load rhythm assets: {ex.Message}");
                }
            }
        }

        private void SaveAssets()
        {
            lock (_lock)
            {
                try
                {
                    File.WriteAllText(AssetsFilePath, SerializeAssets(_assets.Values, _seededSystemRhythms));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[RhythmAssetRegistry] Failed to save rhythm assets: {ex.Message}");
                }
            }
        }

        // ── Serialization (self-contained; internal for unit tests) ──

        internal static string SerializeAssets(
            IEnumerable<RhythmAsset> assets, IEnumerable<string>? seededSystemCells = null)
        {
            var dto = new RhythmStoreDto
            {
                SeededSystemCells = seededSystemCells?.OrderBy(n => n, StringComparer.Ordinal).ToList(),
                Rhythms = assets.Select(ToDto).ToList()
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };
            return JsonSerializer.Serialize(dto, options);
        }

        internal static List<RhythmAsset> DeserializeAssets(string json) => DeserializeStore(json).Assets;

        /// <summary>
        /// One rhythm as text, in the store's own form on one line: what an attribute
        /// holding a copy of the rhythm carries as its atom's value (D252 sixteenth
        /// amendment).
        /// </summary>
        internal static string WriteOne(RhythmAsset asset)
        {
            ArgumentNullException.ThrowIfNull(asset);
            return JsonSerializer.Serialize(ToDto(asset), new JsonSerializerOptions
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            });
        }

        /// <summary>The rhythm <see cref="WriteOne"/> wrote, or null when the text is not a rhythm's.</summary>
        internal static RhythmAsset? ReadOne(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                return JsonSerializer.Deserialize<RhythmAssetDto>(text) is { } dto ? FromDto(dto) : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static RhythmAssetDto ToDto(RhythmAsset a) => new()
        {
            Name = a.ResourceNameId,
            Numerator = a.Signature.Numerator,
            Denominator = a.Signature.Denominator,
            MeterId = a.MeterId,
            MeterLabel = a.MeterLabel,
            BarCount = a.BarCount,
            GridResolution = a.GridResolution,
            // Written only when the rhythm begins on the upbeat (D276 second
            // amendment), so downbeat rhythms' files stay as they were.
            UpbeatPositions = a.UpbeatPositions > 0 ? a.UpbeatPositions : null,
            // Flat [index, level, index, level, …] keeps the file compact.
            Onsets = a.Onsets.SelectMany(o => new[] { o.Index, o.Level }).ToArray(),
            // Aligned per onset; -1 = no written duration (to next attack).
            // Omitted entirely when no onset carries one (older files simply
            // lack the field).
            Durations = a.Onsets.Any(o => o.DurationPositions.HasValue)
                ? a.Onsets.Select(o => o.DurationPositions ?? -1).ToArray()
                : null,
            // The generation recipe rides along as its own JSON text (null for
            // hand-authored rhythms), so the store DTO stays independent of the
            // recipe's shape.
            RecipeJson = a.Recipe == null
                ? null
                : Generators.Periodicity.RhythmRecipeSerializer.ToJson(a.Recipe),
            // The template recipe rides the same way (D242): its own JSON
            // text, null for anything not realized from a template.
            TemplateRecipeJson = a.TemplateRecipe == null
                ? null
                : Generators.Periodicity.RhythmTemplateRecipeSerializer.ToJson(a.TemplateRecipe),
            // Written only when true, so hand-authored files stay as they were.
            IsSystemRhythm = a.IsSystemRhythm ? true : null,
            CreatedUtc = a.CreatedUtc
        };

        internal static (List<RhythmAsset> Assets, List<string> SeededSystemCells) DeserializeStore(string json)
        {
            var result = new List<RhythmAsset>();
            var dto = JsonSerializer.Deserialize<RhythmStoreDto>(json);
            var seeded = dto?.SeededSystemCells ?? new List<string>();
            if (dto?.Rhythms == null)
                return (result, seeded);

            foreach (var r in dto.Rhythms)
                if (FromDto(r) is { } asset)
                    result.Add(asset);

            return (result, seeded);
        }

        /// <summary>The rhythm a saved entry says, or null for an entry with no name, bars or grid.</summary>
        private static RhythmAsset? FromDto(RhythmAssetDto r)
        {
            if (string.IsNullOrWhiteSpace(r.Name) || r.BarCount < 1 || r.GridResolution < 1)
                return null;

            var onsets = ImmutableArray.CreateBuilder<RhythmOnset>();
            var pairs = r.Onsets ?? Array.Empty<int>();
            int onsetCount = pairs.Length / 2;
            bool hasDurations = r.Durations != null && r.Durations.Length == onsetCount;
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                int? written = hasDurations && r.Durations![i / 2] > 0 ? r.Durations[i / 2] : null;
                onsets.Add(new RhythmOnset(pairs[i], pairs[i + 1], written));
            }

            // A recipe that fails to parse (malformed, or holding an operation no
            // longer in the closed table) is dropped alone: the grid IS the asset's
            // definition, so the asset itself still loads.
            Generators.Periodicity.RhythmRecipe? recipe = null;
            if (!string.IsNullOrWhiteSpace(r.RecipeJson))
            {
                try
                {
                    recipe = Generators.Periodicity.RhythmRecipeSerializer.FromJson(r.RecipeJson);
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[RhythmAssetRegistry] Recipe of '{r.Name}' failed to load and was dropped: {ex.Message}");
                }
            }

            // Same dropped-alone rule as the generator recipe: the grid IS the
            // asset's definition, so a template recipe that fails to parse costs
            // only itself.
            Generators.Periodicity.RhythmTemplateRecipe? templateRecipe = null;
            if (!string.IsNullOrWhiteSpace(r.TemplateRecipeJson))
            {
                try
                {
                    templateRecipe = Generators.Periodicity.RhythmTemplateRecipeSerializer.FromJson(r.TemplateRecipeJson);
                }
                catch (Exception ex) when (ex is JsonException or NotSupportedException)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[RhythmAssetRegistry] Template recipe of '{r.Name}' failed to load and was dropped: {ex.Message}");
                }
            }

            return new RhythmAsset
            {
                ResourceNameId = r.Name,
                Signature = new TimeSignature(r.Numerator, r.Denominator),
                MeterId = r.MeterId,
                MeterLabel = r.MeterLabel,
                BarCount = r.BarCount,
                GridResolution = r.GridResolution,
                UpbeatPositions = r.UpbeatPositions is > 0 ? r.UpbeatPositions.Value : 0,
                Onsets = onsets.ToImmutable(),
                Recipe = recipe,
                TemplateRecipe = templateRecipe,
                IsSystemRhythm = r.IsSystemRhythm == true,
                CreatedUtc = r.CreatedUtc
            };
        }

        private sealed class RhythmStoreDto
        {
            /// <summary>Names of system cells seeded at least once; null in files from before phase 8a.</summary>
            // Kept under its original on-disk name. Renaming this property would rename the
            // JSON key, and a store written by an earlier build would lose its record of
            // what has been seeded — every system rhythm the user deleted would return.
            public List<string>? SeededSystemCells { get; set; }

            public List<RhythmAssetDto> Rhythms { get; set; } = new();
        }

        private sealed class RhythmAssetDto
        {
            public string? Name { get; set; }
            public int Numerator { get; set; }
            public int Denominator { get; set; }
            public string? MeterId { get; set; }
            public string? MeterLabel { get; set; }
            public int BarCount { get; set; }
            public int GridResolution { get; set; }

            /// <summary>The upbeat length in lattice positions (D276 second amendment); null/absent = begins on the downbeat.</summary>
            public int? UpbeatPositions { get; set; }

            public int[]? Onsets { get; set; }
            public int[]? Durations { get; set; }
            public string? RecipeJson { get; set; }

            /// <summary>The template recipe's JSON (D242); null when the rhythm was not realized from a template.</summary>
            public string? TemplateRecipeJson { get; set; }
            // The on-disk name stays "IsSystemCell": the model property was renamed on
            // 2026-08-22 when D213 made a cell a different kind, and a store written by an
            // earlier build must keep its provenance flags readable.
            [JsonPropertyName("IsSystemCell")]
            public bool? IsSystemRhythm { get; set; }
            public DateTime? CreatedUtc { get; set; }
        }
    }
}
