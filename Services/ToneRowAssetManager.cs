using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Services
{
    /// <summary>
    /// System-wide registry for tone row assets (his ruling 2026-08-05: a tone
    /// row is its own object, and it REPLACES the melody asset the Row Studio's
    /// Save used to write). Holds <see cref="ToneRowResource"/> instances
    /// independent of any composition, persisted to
    /// LocalApplicationData/Zylafaun/ToneRowAssets/GlobalToneRowAssets.json.
    ///
    /// MIGRATION: the first access sweeps <see cref="MelodyAssetManager"/> for
    /// rows saved in the legacy melody format (GeneratorProvenance
    /// "TwelveToneRow"), converts each to a row object, registers it here, and
    /// REMOVES the melody-format copy — his order: convert on load and save in
    /// the new format, replacing the note-event form. A legacy asset that is
    /// not a well-formed row (not twelve notes, a repeated pitch class) is left
    /// in the melody store untouched.
    /// </summary>
    public sealed class ToneRowAssetManager
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "ToneRowAssets");

        private static readonly string AssetsFilePath = Path.Combine(StoragePath, "GlobalToneRowAssets.json");

        private static readonly object _lock = new();
        private static ToneRowAssetManager? _instance;
        private static bool _migrated;

        private readonly Dictionary<string, ToneRowResource> _assets = new(StringComparer.Ordinal);

        public static ToneRowAssetManager Instance
        {
            get
            {
                ToneRowAssetManager instance;
                lock (_lock)
                {
                    instance = _instance ??= new ToneRowAssetManager();
                }

                // Outside the lock: migration touches MelodyAssetManager, whose
                // change events reach UI subscribers that may call back into
                // this Instance getter. The _migrated flag is set BEFORE the
                // sweep so a re-entrant call cannot start a second one.
                if (!_migrated)
                {
                    _migrated = true;
                    instance.MigrateLegacyRows();
                }

                return instance;
            }
        }

        private ToneRowAssetManager()
        {
            EnsureStorageDirectory();
            LoadAssets();
        }

        /// <summary>Registers (or overwrites) a row by its <see cref="ToneRowResource.ResourceNameId"/>.</summary>
        public void Register(ToneRowResource row)
        {
            if (row is null)
                throw new ArgumentNullException(nameof(row));
            if (string.IsNullOrWhiteSpace(row.ResourceNameId))
                throw new ArgumentException("ResourceNameId must not be empty.", nameof(row));

            lock (_lock)
            {
                _assets[row.ResourceNameId] = row;
                SaveAssets();
            }

            RaiseAssetsChanged();
        }

        public bool Remove(string nameId)
        {
            if (string.IsNullOrWhiteSpace(nameId))
                return false;

            bool removed;
            lock (_lock)
            {
                removed = _assets.Remove(nameId);
                if (removed)
                    SaveAssets();
            }

            if (removed)
                RaiseAssetsChanged();

            return removed;
        }

        public ToneRowResource? Get(string nameId)
        {
            lock (_lock)
            {
                return _assets.TryGetValue(nameId, out var row) ? row : null;
            }
        }

        public IReadOnlyList<ToneRowResource> GetAll()
        {
            lock (_lock)
            {
                return _assets.Values.ToList();
            }
        }

        /// <summary>Raised when the row collection changes (add/remove/migrate).</summary>
        public event EventHandler? AssetsChanged;

        // ───────────────────── Legacy migration ─────────────────────

        private void MigrateLegacyRows()
        {
            var melodyStore = MelodyAssetManager.Instance;
            int converted = 0;

            foreach (var melody in melodyStore.GetAll())
            {
                if (!string.Equals(melody.GeneratorProvenance,
                        Models.Resources.Melodies.MelodyAsset.GeneratorTwelveToneRow, StringComparison.Ordinal))
                    continue;

                var row = ToneRowResource.FromLegacyMelody(melody);
                if (row == null)
                {
                    Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("ToneRows",
                        $"Legacy row '{melody.ResourceNameId}' is not a well-formed twelve-tone row; left in the melody store.");
                    continue;
                }

                // An existing row object under the same name wins: it is the
                // newer format and may already have been edited.
                if (Get(row.ResourceNameId) == null)
                    Register(row);

                melodyStore.Remove(melody.ResourceNameId);
                converted++;
            }

            if (converted > 0)
                Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("ToneRows",
                    $"{converted} tone row(s) converted from the legacy melody format into the tone row store.");
        }

        // ───────────────────── Persistence ─────────────────────

        private void EnsureStorageDirectory()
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
                    string json = File.ReadAllText(AssetsFilePath);
                    var dtos = JsonSerializer.Deserialize<List<ToneRowResourceDto>>(json, SerializerOptions);

                    if (dtos is { Count: > 0 })
                    {
                        _assets.Clear();
                        foreach (var dto in dtos)
                        {
                            try
                            {
                                var row = CompositionMapper.FromDto(dto);
                                if (!string.IsNullOrWhiteSpace(row.ResourceNameId))
                                    _assets[row.ResourceNameId] = row;
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine(
                                    $"[ToneRowAssetManager] Skipping invalid row '{dto.ResourceNameId}': {ex.Message}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[ToneRowAssetManager] Failed to load rows: {ex.Message}");
                }
            }
        }

        private void SaveAssets()
        {
            // Caller must hold _lock
            try
            {
                var dtos = _assets.Values
                    .Select(CompositionMapper.ToDto)
                    .ToList();

                string json = JsonSerializer.Serialize(dtos, SerializerOptions);
                File.WriteAllText(AssetsFilePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ToneRowAssetManager] Failed to save rows: {ex.Message}");
            }
        }

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private void RaiseAssetsChanged()
        {
            try
            {
                AssetsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // UI subscribers should not break registry operations
            }
        }
    }
}
