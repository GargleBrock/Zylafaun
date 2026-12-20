using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models.Palettes;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services
{
    /// <summary>
    /// The store of SYSTEM palettes (ruling D252) — the palettes that live under the
    /// System Assets tree and outlive any one composition. Persists to user-local
    /// storage, keyed by <see cref="PaletteDefinition.Name"/>, in the same singleton
    /// shape as <see cref="RhythmAssetRegistry"/> and <see cref="TuningAssetRegistry"/>.
    /// <para>
    /// LOCAL palettes are not here: they belong to the open composition and travel in
    /// the composition file (<c>Composition.Palettes</c>).
    /// </para>
    /// <para>
    /// Nothing is seeded. No palette ships with the program; every system palette is
    /// one the user made in the palette creation studio.
    /// </para>
    /// </summary>
    public sealed class PaletteAssetRegistry
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "Palettes"
        );

        internal static readonly string AssetsFilePath = Path.Combine(StoragePath, "GlobalPaletteAssets.json");

        private readonly Dictionary<string, PaletteDefinition> _palettes = new(StringComparer.Ordinal);

        private static readonly object _lock = new();

        private static PaletteAssetRegistry? _instance;

        public static PaletteAssetRegistry Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new PaletteAssetRegistry();
                }
            }
        }

        private PaletteAssetRegistry()
        {
            EnsureStorageDirectory();
            LoadPalettes();
        }

        /// <summary>The palette stored under this name, or null.</summary>
        public PaletteDefinition? Get(string name)
        {
            lock (_lock)
            {
                return _palettes.TryGetValue(name, out var palette) ? palette : null;
            }
        }

        /// <summary>
        /// Whether a palette already stands under this name. The save surface asks
        /// this before saving: ruling D251 requires the two-choice message box —
        /// Try a Different Name, or Overwrite — rather than a silent replacement.
        /// </summary>
        public bool Contains(string name)
        {
            lock (_lock)
            {
                return _palettes.ContainsKey(name);
            }
        }

        /// <summary>Every system palette, ordered by name.</summary>
        public IReadOnlyList<PaletteDefinition> GetAll()
        {
            lock (_lock)
            {
                return _palettes.Values.OrderBy(p => p.Name, StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Registers or replaces the palette under its <see cref="PaletteDefinition.Name"/>.
        /// The palette is stored by COPY, so a caller still editing its own object
        /// does not change what was saved.
        /// <para>
        /// A palette saved here is a System palette and is stored as one: its scope
        /// is forced to <see cref="PaletteScope.System"/>. Refuses a palette carrying
        /// a local reference, which a System palette may not hold (D252 point 4), and
        /// refuses an unnamed palette.
        /// </para>
        /// </summary>
        public bool Register(PaletteDefinition palette)
        {
            ArgumentNullException.ThrowIfNull(palette);

            var stored = palette.Clone();
            stored.Scope = PaletteScope.System;

            if (stored.Name.Length == 0)
            {
                TraceLogger.LogInspectorEvent("Palettes", "Refused to save a palette with no name.");
                return false;
            }

            var forbidden = stored.ForbiddenReferences();
            if (forbidden.Count > 0)
            {
                TraceLogger.LogInspectorEvent("Palettes",
                    $"Refused to save system palette \"{stored.Name}\": {forbidden.Count} reference(s) are local — " +
                    $"first is {forbidden[0]}.");
                return false;
            }

            lock (_lock)
            {
                _palettes[stored.Name] = stored;
                SavePalettes();
            }

            TraceLogger.LogInspectorEvent("Palettes",
                $"Saved system palette \"{stored.Name}\" ({stored.Buttons.Count} buttons).");
            RaisePalettesChanged();
            return true;
        }

        /// <summary>Deletes the palette under the given name. Returns true if it existed.</summary>
        public bool Delete(string name)
        {
            bool removed;
            lock (_lock)
            {
                removed = _palettes.Remove(name);
                if (removed)
                    SavePalettes();
            }

            if (removed)
            {
                TraceLogger.LogInspectorEvent("Palettes", $"Deleted system palette \"{name}\".");
                RaisePalettesChanged();
            }
            return removed;
        }

        /// <summary>
        /// Takes the buttons of an attribute that is being deleted off every system palette
        /// (D258 fourteenth amendment) and returns how many went. Nothing is written when no
        /// palette holds one. A palette left with no button stays in the store, empty.
        /// </summary>
        public int RemoveButtonsOf(PaletteReference attribute)
        {
            ArgumentNullException.ThrowIfNull(attribute);

            int removed;
            lock (_lock)
            {
                removed = _palettes.Values.Sum(palette => palette.RemoveButtonsOf(attribute));
                if (removed > 0)
                    SavePalettes();
            }

            if (removed > 0) RaisePalettesChanged();
            return removed;
        }

        public event EventHandler? PalettesChanged;

        private void RaisePalettesChanged()
        {
            try
            {
                PalettesChanged?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // UI subscribers must not be able to break registry operations.
            }
        }

        private static void EnsureStorageDirectory()
        {
            if (!Directory.Exists(StoragePath))
                Directory.CreateDirectory(StoragePath);
        }

        private void LoadPalettes()
        {
            lock (_lock)
            {
                if (!File.Exists(AssetsFilePath))
                    return;

                try
                {
                    var loaded = Deserialize(File.ReadAllText(AssetsFilePath));
                    _palettes.Clear();
                    foreach (var palette in loaded)
                        _palettes[palette.Name] = palette;
                    TraceLogger.LogInspectorEvent("Palettes",
                        $"Loaded {_palettes.Count} system palette(s).");
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Palettes",
                        $"Failed to load system palettes: {ex.Message}");
                }
            }
        }

        private void SavePalettes()
        {
            lock (_lock)
            {
                try
                {
                    File.WriteAllText(AssetsFilePath, Serialize(_palettes.Values));
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Palettes",
                        $"Failed to save system palettes: {ex.Message}");
                }
            }
        }

        // ── Serialization (self-contained; internal for unit tests) ──

        private static readonly JsonSerializerOptions StoreOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() },
        };

        internal static string Serialize(IEnumerable<PaletteDefinition> palettes) =>
            JsonSerializer.Serialize(
                new PaletteStoreDto
                {
                    Palettes = palettes.OrderBy(p => p.Name, StringComparer.Ordinal).ToList(),
                },
                StoreOptions);

        /// <summary>
        /// Reads the store back. A palette whose file entry carries a local
        /// reference — which only a hand-edited file could hold — keeps the entry
        /// rather than losing it silently; <see cref="Register"/> is where the scope
        /// rule is enforced.
        /// </summary>
        internal static IReadOnlyList<PaletteDefinition> Deserialize(string json)
        {
            var store = JsonSerializer.Deserialize<PaletteStoreDto>(json, StoreOptions);
            return store?.Palettes ?? new List<PaletteDefinition>();
        }

        private sealed class PaletteStoreDto
        {
            public List<PaletteDefinition> Palettes { get; set; } = new();
        }
    }
}
