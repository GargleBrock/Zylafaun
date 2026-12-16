using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Services
{
    /// <summary>
    /// One idiom as it was installed in the Composition Initialization window, recorded
    /// as a SYSTEM asset (ruling D576, his order 2026-12-12: "When we install an idiom,
    /// it should be recorded in system assets"). It is the idiom ID's record without the
    /// ID: the name (the identifier), the base idiom, the style, the weight and the
    /// attributes, whole, in the forms the composition file uses for them.
    /// </summary>
    public sealed class IdiomAsset
    {
        /// <summary>The name typed in the idiom editor's Name box: the asset's identifier.</summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>The base idiom as the Idiom list names it ("Diatonic Modal").</summary>
        public string IdiomName { get; set; } = string.Empty;

        /// <summary>The base idiom itself.</summary>
        public IdiomDto Idiom { get; set; } = new();

        /// <summary>The style the idiom is built as.</summary>
        public string StyleName { get; set; } = string.Empty;

        /// <summary>The weight it was installed with, 0.0 to 1.0.</summary>
        public double Weight { get; set; }

        /// <summary>The idiom's attributes, whole.</summary>
        public List<ZyAttributeDto> Attributes { get; set; } = [];

        /// <summary>When this record was written.</summary>
        public DateTime RecordedUtc { get; set; }

        /// <summary>
        /// The asset form of an installed idiom ID's record. <paramref name="idiomName"/>
        /// is the base idiom's name as the Idiom list shows it.
        /// </summary>
        public static IdiomAsset From(IdiomIdRecord record, string idiomName)
        {
            ArgumentNullException.ThrowIfNull(record);
            if (record.Idiom is null)
                throw new ArgumentException("The idiom ID holds no idiom.", nameof(record));

            return new IdiomAsset
            {
                Name = record.Name,
                IdiomName = idiomName ?? string.Empty,
                Idiom = CompositionMapper.ToDto(record.Idiom),
                StyleName = record.StyleName,
                Weight = record.Weight,
                Attributes = [.. record.Attributes.Select(CompositionMapper.ToDto)],
                RecordedUtc = DateTime.UtcNow,
            };
        }

        /// <summary>The line shown after the name in the Assets panel.</summary>
        public string DescribeBriefly()
        {
            string style = string.IsNullOrWhiteSpace(StyleName) || StyleName == IdiomName
                ? string.Empty
                : $"  ·  {StyleName}";
            string attributes = Attributes.Count == 1 ? "1 attribute" : $"{Attributes.Count} attributes";
            return $"{IdiomName}{style}  ·  {attributes}";
        }

        /// <summary>
        /// True when the two hold the same idiom: everything but the time of recording.
        /// </summary>
        public bool SameContentAs(IdiomAsset? other)
        {
            if (other is null) return false;
            return IdiomAssetRegistry.ContentText(this) == IdiomAssetRegistry.ContentText(other);
        }
    }

    /// <summary>
    /// The store of idioms recorded as SYSTEM assets (ruling D576), keyed by the idiom's
    /// name, in the same singleton shape as <see cref="PaletteAssetRegistry"/>. An idiom
    /// is recorded here when it is installed in the Composition Initialization window.
    /// <para>
    /// The idiom asset type occurs ONLY here (his words: "only as a system asset, not in
    /// user assets"): the composition keeps its installed idioms in its own idiom set,
    /// and the Assets panel shows no Idioms lane among the composition's assets.
    /// </para>
    /// <para>Nothing is seeded, and nothing reads a recorded idiom back into a
    /// composition yet.</para>
    /// </summary>
    public sealed class IdiomAssetRegistry
    {
        /// <summary>
        /// A folder to keep the store in, in place of the user's own; read once, when
        /// the store is first used. The test run sets it, so no test writes into the
        /// user's System Assets.
        /// </summary>
        internal static string? StorageFolderOverride { get; set; }

        private readonly string _assetsFilePath;

        private readonly Dictionary<string, IdiomAsset> _idioms = new(StringComparer.Ordinal);

        private static readonly object _lock = new();

        private static IdiomAssetRegistry? _instance;

        public static IdiomAssetRegistry Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new IdiomAssetRegistry();
                }
            }
        }

        private IdiomAssetRegistry()
        {
            string folder = StorageFolderOverride ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Zylafaun",
                "Idioms");
            _assetsFilePath = Path.Combine(folder, "SystemIdiomAssets.json");

            try
            {
                if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Idioms", $"Could not make the idiom store's folder: {ex.Message}");
            }

            Load();
        }

        /// <summary>The idiom recorded under this name, or null.</summary>
        public IdiomAsset? Get(string name)
        {
            lock (_lock)
            {
                return _idioms.TryGetValue(name, out var idiom) ? idiom : null;
            }
        }

        /// <summary>Whether an idiom stands recorded under this name.</summary>
        public bool Contains(string name)
        {
            lock (_lock)
            {
                return _idioms.ContainsKey(name);
            }
        }

        /// <summary>Every recorded idiom, ordered by name.</summary>
        public IReadOnlyList<IdiomAsset> GetAll()
        {
            lock (_lock)
            {
                return _idioms.Values.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
        }

        /// <summary>
        /// Records the idiom under its name, replacing what stood there. Whether a
        /// different idiom of the same name may be replaced is the caller's question
        /// to ask (the Composition Initialization window asks it). Refuses an idiom
        /// with no name.
        /// </summary>
        public bool Record(IdiomAsset idiom)
        {
            ArgumentNullException.ThrowIfNull(idiom);
            if (string.IsNullOrWhiteSpace(idiom.Name))
            {
                TraceLogger.LogInspectorEvent("Idioms", "Refused to record an idiom with no name.");
                return false;
            }

            lock (_lock)
            {
                _idioms[idiom.Name] = idiom;
                Save();
            }

            TraceLogger.LogInspectorEvent("Idioms",
                $"Recorded the idiom \"{idiom.Name}\" in System Assets ({idiom.DescribeBriefly()}).");
            RaiseIdiomsChanged();
            return true;
        }

        /// <summary>Deletes the idiom recorded under the name. True if it existed.</summary>
        public bool Delete(string name)
        {
            bool removed;
            lock (_lock)
            {
                removed = _idioms.Remove(name);
                if (removed) Save();
            }

            if (removed)
            {
                TraceLogger.LogInspectorEvent("Idioms", $"Deleted the idiom \"{name}\" from System Assets.");
                RaiseIdiomsChanged();
            }
            return removed;
        }

        public event EventHandler? IdiomsChanged;

        private void RaiseIdiomsChanged()
        {
            try
            {
                IdiomsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // A panel listening must not be able to break the store.
            }
        }

        private void Load()
        {
            lock (_lock)
            {
                if (!File.Exists(_assetsFilePath)) return;

                try
                {
                    var loaded = Deserialize(File.ReadAllText(_assetsFilePath));
                    _idioms.Clear();
                    foreach (var idiom in loaded)
                        if (!string.IsNullOrWhiteSpace(idiom.Name)) _idioms[idiom.Name] = idiom;
                    TraceLogger.LogInspectorEvent("Idioms", $"Loaded {_idioms.Count} recorded idiom(s).");
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Idioms", $"Failed to load the recorded idioms: {ex.Message}");
                }
            }
        }

        private void Save()
        {
            try
            {
                File.WriteAllText(_assetsFilePath, Serialize(_idioms.Values));
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("Idioms", $"Failed to save the recorded idioms: {ex.Message}");
            }
        }

        // ── The file's form (internal for the tests) ──

        private static readonly JsonSerializerOptions StoreOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() },
        };

        internal static string Serialize(IEnumerable<IdiomAsset> idioms) =>
            JsonSerializer.Serialize(
                new IdiomStoreDto { Idioms = idioms.OrderBy(i => i.Name, StringComparer.Ordinal).ToList() },
                StoreOptions);

        internal static IReadOnlyList<IdiomAsset> Deserialize(string json) =>
            JsonSerializer.Deserialize<IdiomStoreDto>(json, StoreOptions)?.Idioms ?? new List<IdiomAsset>();

        /// <summary>
        /// One recorded idiom as text, in the store's own form on one line: what an
        /// attribute holding a copy of the idiom carries as its atom's value (D252
        /// seventeenth amendment).
        /// </summary>
        internal static string WriteOne(IdiomAsset idiom)
        {
            ArgumentNullException.ThrowIfNull(idiom);
            return JsonSerializer.Serialize(idiom, OneLineOptions);
        }

        /// <summary>The idiom <see cref="WriteOne"/> wrote, or null when the text is not an idiom's.</summary>
        internal static IdiomAsset? ReadOne(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                return JsonSerializer.Deserialize<IdiomAsset>(text, OneLineOptions) is { } idiom
                       && !string.IsNullOrWhiteSpace(idiom.Name) ? idiom : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static readonly JsonSerializerOptions OneLineOptions = new()
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() },
        };

        /// <summary>An idiom's content as text, the time of recording left out: what
        /// <see cref="IdiomAsset.SameContentAs"/> compares.</summary>
        internal static string ContentText(IdiomAsset idiom) =>
            JsonSerializer.Serialize(
                new IdiomAsset
                {
                    Name = idiom.Name,
                    IdiomName = idiom.IdiomName,
                    Idiom = idiom.Idiom,
                    StyleName = idiom.StyleName,
                    Weight = idiom.Weight,
                    Attributes = idiom.Attributes,
                    RecordedUtc = default,
                },
                StoreOptions);

        private sealed class IdiomStoreDto
        {
            public List<IdiomAsset> Idioms { get; set; } = new();
        }
    }
}
