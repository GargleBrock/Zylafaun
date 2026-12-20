using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Zylafaun.Models.Sketch;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Services
{
    /// <summary>
    /// The system attribute library, in its INTERIM form (ruling D260, 2026-08-28):
    /// a singleton holding one FLAT list of attributes, persisted to user-local
    /// storage in the same shape as <see cref="PaletteAssetRegistry"/>. His words:
    /// "What we will do for the time being is just make it a flat list and create a
    /// singleton Attribute library class to hold it. It will need to be a kind of
    /// simple database, so we're just not going to address that at this time."
    /// <para>
    /// So: no categories, no structure, no editing surface — the flat list and a
    /// name-keyed lookup, nothing more. The real library is ISS-107's question, and
    /// whatever it becomes inherits or migrates this file.
    /// </para>
    /// <para>
    /// LOCAL attributes are not here: they belong to the open composition and travel
    /// in the composition file (<c>Composition.Attributes</c>).
    /// </para>
    /// </summary>
    public sealed class SystemAttributeLibrary : IAttributeStore
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "Attributes"
        );

        internal static readonly string LibraryFilePath = Path.Combine(StoragePath, "SystemAttributeLibrary.json");

        /// <summary>
        /// The flat list. <see cref="AttributeIndex"/> already enforces the one rule
        /// there is — a name is an attribute's identity and appears at most once.
        /// </summary>
        private readonly AttributeIndex _attributes = new();

        private static readonly object _lock = new();

        private static SystemAttributeLibrary? _instance;

        public static SystemAttributeLibrary Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new SystemAttributeLibrary();
                }
            }
        }

        private SystemAttributeLibrary()
        {
            _keptOnDisk = true;
            EnsureStorageDirectory();
            LoadAttributes();
        }

        /// <summary>False for a test's stand-in, which neither reads nor writes the library's file.</summary>
        private readonly bool _keptOnDisk;

        /// <summary>
        /// True for a test's stand-in (<see cref="UseStandIn"/>). The studio's Library
        /// Attribute list then shows no asset of the user's own either, since a stand-in
        /// stands for the whole library (<c>PaletteCandidateCatalog.UseAssetStandIn</c>).
        /// </summary>
        internal bool IsStandIn => !_keptOnDisk;

        private SystemAttributeLibrary(IEnumerable<ZyAttribute> attributes)
        {
            foreach (var attribute in attributes) _attributes.TryAdd(attribute);
        }

        /// <summary>
        /// For the tests: a library of these attributes stands in for the user's own until
        /// the returned object is disposed, so no test reads or writes his.
        /// </summary>
        internal static IDisposable UseStandIn(params ZyAttribute[] attributes)
        {
            lock (_lock)
            {
                var own = _instance;
                _instance = new SystemAttributeLibrary(attributes);
                return new StandIn(own);
            }
        }

        private sealed class StandIn : IDisposable
        {
            private readonly SystemAttributeLibrary? _own;
            public StandIn(SystemAttributeLibrary? own) => _own = own;
            public void Dispose() { lock (_lock) _instance = _own; }
        }

        /// <summary>The attribute of this name, or null when the library has none.</summary>
        public ZyAttribute? Get(string name)
        {
            lock (_lock)
            {
                return _attributes[name];
            }
        }

        /// <summary>True when the library already holds an attribute of this name.</summary>
        public bool Contains(string name)
        {
            lock (_lock)
            {
                return _attributes.Contains(name);
            }
        }

        /// <summary>Every attribute in the library, ordered by display name.</summary>
        public IReadOnlyList<ZyAttribute> GetAll()
        {
            lock (_lock)
            {
                return _attributes.OrderBy(a => a.DisplayName, StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// Adds the attribute unless its name is already taken, or it has no name,
        /// and persists the list. Returns false in either refusal case, having
        /// changed nothing — the caller says why to the user.
        /// </summary>
        public bool TryAdd(ZyAttribute attribute)
        {
            lock (_lock)
            {
                if (!_attributes.TryAdd(attribute)) return false;
                SaveAttributes();
            }

            TraceLogger.LogInspectorEvent("Attributes",
                $"Added \"{attribute.Name}\" to the system attribute library.");
            return true;
        }

        /// <summary>
        /// Adds the attributes whose names are free, in the order given, and persists the
        /// list once. Returns how many went in.
        /// </summary>
        public int AddAll(IReadOnlyList<ZyAttribute> attributes)
        {
            ArgumentNullException.ThrowIfNull(attributes);

            int added;
            lock (_lock)
            {
                added = attributes.Count(attribute => _attributes.TryAdd(attribute));
                if (added > 0) SaveAttributes();
            }
            return added;
        }

        /// <summary>
        /// Writes changes into the attribute of this name and persists the list (D258
        /// fifth amendment: an attribute reopened from a palette button in the Palette
        /// Creation Studio). The attribute keeps its place in the list and its name — a
        /// name is an attribute's identity, and the palettes find their buttons by it, so
        /// a changed name (other than in letter case) is refused here, as it is in the
        /// studio. Returns false, having changed nothing, when the library holds no
        /// attribute of this name or the name differs.
        /// </summary>
        public bool TryApplyChanges(string name, ZyAttribute changed)
        {
            ArgumentNullException.ThrowIfNull(changed);
            if (!string.Equals(name, changed.Name, StringComparison.OrdinalIgnoreCase)) return false;

            lock (_lock)
            {
                if (_attributes[name] is not { } held) return false;
                held.CopyFrom(changed);
                SaveAttributes();
            }

            TraceLogger.LogInspectorEvent("Attributes",
                $"Changed \"{changed.Name}\" in the system attribute library.");
            return true;
        }

        /// <summary>
        /// Takes the attribute of this name out of the library and persists the list (D258
        /// fourteenth amendment). Returns false, having changed nothing, when the library
        /// holds none. The palettes are not looked at here:
        /// <see cref="Palettes.AttributeDeletion.Delete"/> does both.
        /// </summary>
        public bool Remove(string name)
        {
            lock (_lock)
            {
                if (!_attributes.Remove(name)) return false;
                SaveAttributes();
            }
            return true;
        }

        private static void EnsureStorageDirectory()
        {
            if (!Directory.Exists(StoragePath))
                Directory.CreateDirectory(StoragePath);
        }

        private void LoadAttributes()
        {
            lock (_lock)
            {
                if (!File.Exists(LibraryFilePath))
                    return;

                try
                {
                    foreach (var attribute in Deserialize(File.ReadAllText(LibraryFilePath)))
                        _attributes.TryAdd(attribute);
                    TraceLogger.LogInspectorEvent("Attributes",
                        $"Loaded {_attributes.Count} system attribute(s).");
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Attributes",
                        $"Failed to load the system attribute library: {ex.Message}");
                }
            }
        }

        private void SaveAttributes()
        {
            if (!_keptOnDisk) return;

            lock (_lock)
            {
                try
                {
                    File.WriteAllText(LibraryFilePath, Serialize(_attributes));
                }
                catch (Exception ex)
                {
                    TraceLogger.LogInspectorEvent("Attributes",
                        $"Failed to save the system attribute library: {ex.Message}");
                }
            }
        }

        // ── Serialization (the composition file's own attribute DTO, so the two
        //    forms cannot drift apart; internal for unit tests) ──

        private static readonly JsonSerializerOptions StoreOptions = new()
        {
            WriteIndented = true,
        };

        internal static string Serialize(IEnumerable<ZyAttribute> attributes) =>
            JsonSerializer.Serialize(
                new LibraryDto
                {
                    Attributes = attributes.Select(CompositionMapper.ToDto).ToList(),
                },
                StoreOptions);

        internal static IReadOnlyList<ZyAttribute> Deserialize(string json)
        {
            var store = JsonSerializer.Deserialize<LibraryDto>(json, StoreOptions);
            return store is null
                ? Array.Empty<ZyAttribute>()
                : store.Attributes.Select(CompositionMapper.FromDto).ToList();
        }

        private sealed class LibraryDto
        {
            public List<ZyAttributeDto> Attributes { get; set; } = new();
        }
    }
}
