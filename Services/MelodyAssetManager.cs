using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Services
{
    /// <summary>
    /// System-wide registry for melody assets.
    /// Holds <see cref="MelodyAsset"/> instances produced by the chant pipeline,
    /// independent of any composition.  Persists to user-local storage
    /// (LocalApplicationData/Zylafaun/MelodyAssets) for retrieval across sessions.
    /// </summary>
    public sealed class MelodyAssetManager
    {
        private static readonly string DefaultStoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "MelodyAssets");

        private readonly string StoragePath;

        private readonly string AssetsFilePath;

        /// <summary>The file counted in today's whole note (D458 third amendment), where every save goes.</summary>
        private readonly string CurrentAssetsFilePath;

        /// <summary>False only for a store a test opens on a scratch folder: a save there must
        /// not discard the program's retained last composition.</summary>
        private readonly bool _savingDiscardsTheLastComposition;

        private static readonly object _lock = new();
        private static MelodyAssetManager? _instance;

        private readonly Dictionary<string, MelodyAsset> _assets = new(StringComparer.Ordinal);

        /// <summary>
        /// An asset the file holds that this program cannot read (ISS-282): its name, why, and
        /// the text it is stored as, which every save writes back unchanged.
        /// </summary>
        public sealed record UnreadableAsset(string Name, string Why, JsonElement Stored);

        private List<UnreadableAsset> _unreadable = new();

        /// <summary>
        /// Set while the file as a whole could not be read. A save then keeps a copy of the file
        /// beside it before writing over it, since this list does not hold what the file does.
        /// </summary>
        private bool _fileNotRead;

        // 2026-11-13 (found when a melody drawn in one running copy of the program vanished
        // from the library at a save in another): several copies run at once, all on this one
        // file. Each copy read the file once, at its start, and every save wrote its whole list,
        // so a save in one copy undid what the others had added or deleted since it started,
        // and no copy saw another's melodies. Now the file is read again whenever another copy
        // has written it (its write time differs from the one this copy last read or wrote), a
        // save changes only the melody concerned in what the file holds at that moment, and a
        // write by another copy is announced through AssetsChanged.
        private DateTime _knownWriteUtc = DateTime.MinValue;
        private bool _reloadedUnannounced;
        private FileSystemWatcher? _watcher;
        private System.Threading.Timer? _watchDelay;

        /// <summary>One save at a time across all running copies: read, change one melody, write.</summary>
        private static readonly System.Threading.Mutex _fileMutex = new(false, @"Local\Zylafaun.MelodyAssets");

        /// <summary>
        /// Gets the singleton instance.
        /// </summary>
        public static MelodyAssetManager Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new MelodyAssetManager();
                }
            }
        }

        private MelodyAssetManager() : this(DefaultStoragePath, savingDiscardsTheLastComposition: true) { }

        /// <summary>A store on <paramref name="storagePath"/>. The program has one, on its own
        /// folder (<see cref="Instance"/>); tests open others on scratch folders, standing for
        /// several running copies of the program.</summary>
        internal MelodyAssetManager(string storagePath, bool savingDiscardsTheLastComposition = false)
        {
            StoragePath = storagePath;
            AssetsFilePath = Path.Combine(StoragePath, "GlobalMelodyAssets.json");
            CurrentAssetsFilePath = ChrononScaleMigration.CurrentScalePath(AssetsFilePath);
            _savingDiscardsTheLastComposition = savingDiscardsTheLastComposition;
            EnsureStorageDirectory();
            LoadAssets();
            WatchTheFile();
        }

        /// <summary>
        /// Registers (or overwrites) a melody asset by its <see cref="MelodyAsset.ResourceNameId"/>.
        /// </summary>
        public void Register(MelodyAsset resource)
        {
            if (resource is null)
                throw new ArgumentNullException(nameof(resource));
            if (string.IsNullOrWhiteSpace(resource.ResourceNameId))
                throw new ArgumentException("ResourceNameId must not be empty.", nameof(resource));

            lock (_lock)
            {
                bool held = TakeFile();
                try
                {
                    ReloadIfChangedOnDisk();
                    _assets[resource.ResourceNameId] = resource;
                    System.Diagnostics.Debug.WriteLine(
                        $"[MelodyAssetManager] Registered '{resource.ResourceNameId}' " +
                        $"({resource.BarKind}, {resource.EventCount} events, {resource.TotalChronons} chronons)");
                    SaveAssets();
                    _reloadedUnannounced = false;              // announced below
                }
                finally
                {
                    if (held) _fileMutex.ReleaseMutex();
                }
            }

            // A newly created asset supersedes the retained last composition
            // (user ruling 2026-07-11: keep the newest result only until the
            // next composition or asset is made). Loading the store at startup
            // does NOT pass through here, so it never discards.
            if (_savingDiscardsTheLastComposition)
                Composing.LastCompositionStore.Instance.Discard(
                    $"new melody asset '{resource.ResourceNameId}'");

            RaiseAssetsChanged();
        }

        /// <summary>
        /// Removes a melody asset by name ID.
        /// </summary>
        public bool Remove(string nameId)
        {
            if (string.IsNullOrWhiteSpace(nameId))
                return false;

            bool removed;
            lock (_lock)
            {
                bool held = TakeFile();
                try
                {
                    ReloadIfChangedOnDisk();
                    removed = _assets.Remove(nameId);
                    if (removed)
                    {
                        SaveAssets();
                        _reloadedUnannounced = false;          // announced below
                    }
                }
                finally
                {
                    if (held) _fileMutex.ReleaseMutex();
                }
            }

            if (removed)
                RaiseAssetsChanged();

            return removed;
        }

        /// <summary>
        /// Gets a melody asset by name ID, or null if not found.
        /// </summary>
        public MelodyAsset? Get(string nameId)
        {
            lock (_lock)
            {
                ReloadIfChangedOnDisk();
                return _assets.TryGetValue(nameId, out var resource) ? resource : null;
            }
        }

        /// <summary>
        /// True when a saved asset already carries <paramref name="name"/> — spaces at
        /// its ends ignored, and letter case ignored, so "Theme" is taken when "theme"
        /// is saved. The piano roll's new-asset name dialog refuses such a name
        /// (ruling D422). The store itself keys by the exact name.
        /// </summary>
        public bool HasAssetNamed(string name)
        {
            string wanted = (name ?? string.Empty).Trim();
            if (wanted.Length == 0) return false;
            lock (_lock)
            {
                ReloadIfChangedOnDisk();
                return _assets.Keys.Concat(_unreadable.Select(u => u.Name))
                    .Any(k => string.Equals(k.Trim(), wanted, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Returns all registered melody assets.
        /// </summary>
        public IReadOnlyList<MelodyAsset> GetAll()
        {
            lock (_lock)
            {
                ReloadIfChangedOnDisk();
                return _assets.Values.ToList();
            }
        }

        /// <summary>
        /// The assets the file holds that could not be read. They are in no list the program
        /// shows and cannot be opened, but they stay in the file (ISS-282: until 2026-12-31 the
        /// next save of any melody wrote the file without them, and nothing said so).
        /// </summary>
        public IReadOnlyList<UnreadableAsset> UnreadableAssets
        {
            get { lock (_lock) { ReloadIfChangedOnDisk(); return _unreadable.ToList(); } }
        }

        /// <summary>
        /// Returns the number of registered melody assets.
        /// </summary>
        public int Count
        {
            get
            {
                lock (_lock) { ReloadIfChangedOnDisk(); return _assets.Count; }
            }
        }

        /// <summary>
        /// Removes all registered melody assets. Those that could not be read stay in the file.
        /// </summary>
        public void Clear()
        {
            lock (_lock)
            {
                _assets.Clear();
                SaveAssets();
            }
            RaiseAssetsChanged();
        }

        /// <summary>
        /// Raised when the asset collection changes (add/remove/clear).
        /// </summary>
        public event EventHandler? AssetsChanged;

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
                // D458 third amendment: today's file carries the whole note of 2026-11-06 in
                // its name; the former file, read when today's does not exist yet, is
                // rescaled and saved under today's name, and left untouched itself.
                string? readPath = ChrononScaleMigration.PathToRead(AssetsFilePath, out bool rescale);
                if (readPath is null)
                {
                    System.Diagnostics.Debug.WriteLine($"[MelodyAssetManager] No assets file found at: {CurrentAssetsFilePath}");
                    return;
                }

                try
                {
                    // The write time is taken BEFORE the read: a write by another copy in
                    // between leaves the stamp older than the file, so the next look reads again.
                    DateTime stamp = File.GetLastWriteTimeUtc(readPath);
                    string json = File.ReadAllText(readPath);
                    System.Diagnostics.Debug.WriteLine($"[MelodyAssetManager] Loading assets from: {readPath}");
                    var read = Read(json, rescale, out var unreadable);
                    if (!rescale) _knownWriteUtc = stamp;
                    _fileNotRead = false;

                    if (read.Count > 0 || unreadable.Count > 0)
                    {
                        _assets.Clear();
                        foreach (var (name, asset) in read) _assets[name] = asset;
                        _unreadable = unreadable;
                        System.Diagnostics.Debug.WriteLine($"[MelodyAssetManager] Loaded {_assets.Count} melody assets");
                        if (rescale)
                        {
                            SaveAssets();
                            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Chronons",
                                $"Melody assets rescaled to the 2026-11-06 whole note: {_assets.Count} asset(s), saved as {Path.GetFileName(CurrentAssetsFilePath)}.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _fileNotRead = true;
                    LogInspector($"The melody library could not be read: {ex.Message} ({readPath})");
                }
            }
        }

        /// <summary>
        /// The assets the file's text holds, by name, and those that could not be read, each kept
        /// as the text it is stored as.
        /// </summary>
        /// <param name="rescale">The text counts in the former whole note (D458 third amendment).</param>
        /// <exception cref="JsonException">The text as a whole is not a list of assets.</exception>
        private static Dictionary<string, MelodyAsset> Read(string json, bool rescale, out List<UnreadableAsset> unreadable)
        {
            var read = new Dictionary<string, MelodyAsset>(StringComparer.Ordinal);
            unreadable = new List<UnreadableAsset>();
            foreach (var stored in JsonSerializer.Deserialize<List<JsonElement>>(json, SerializerOptions)
                     ?? throw new JsonException("The file holds no list of assets."))
            {
                string name = stored.ValueKind == JsonValueKind.Object
                              && stored.TryGetProperty(nameof(MelodyAssetDto.ResourceNameId), out var named)
                              && named.ValueKind == JsonValueKind.String
                    ? named.GetString()! : string.Empty;
                var keep = stored;
                try
                {
                    var dto = stored.Deserialize<MelodyAssetDto>(SerializerOptions)
                        ?? throw new JsonException("The entry is empty.");
                    if (rescale)
                    {
                        ChrononScaleMigration.Rescale(dto);
                        keep = JsonSerializer.SerializeToElement(dto, SerializerOptions);
                    }
                    var asset = CompositionMapper.FromDto(dto);
                    if (string.IsNullOrWhiteSpace(asset.ResourceNameId)) throw new JsonException("The asset has no name.");
                    read[asset.ResourceNameId] = asset;
                }
                catch (Exception ex)
                {
                    unreadable.Add(new UnreadableAsset(name, ex.Message, keep));
                    LogInspector($"The melody asset '{name}' could not be read and stays in the file as it is: {ex.Message}");
                }
            }
            return read;
        }

        private static void LogInspector(string message) =>
            Infrastructure.StochasticChant.Core.TraceLogger.LogInspectorEvent("Assets", message);

        private void SaveAssets()
        {
            // Caller must hold _lock
            try
            {
                var dtos = _assets.Values
                    .Select(CompositionMapper.ToDto)
                    .ToList();

                string json = _unreadable.Count == 0
                    ? JsonSerializer.Serialize(dtos, SerializerOptions)
                    : JsonSerializer.Serialize(
                        dtos.Select(d => JsonSerializer.SerializeToElement(d, SerializerOptions))
                            .Concat(_unreadable.Select(u => u.Stored)).ToList(),
                        SerializerOptions);
                if (_fileNotRead && File.Exists(CurrentAssetsFilePath))
                {
                    // This list does not hold what the file does: the file is kept before it is written over.
                    string kept = Path.ChangeExtension(CurrentAssetsFilePath, null)
                        + $".not-read-{DateTime.Now:yyyy-MM-dd-HHmmss-fff}.json";
                    File.Copy(CurrentAssetsFilePath, kept);
                    _fileNotRead = false;
                    LogInspector($"The melody library could not be read; it was kept as {kept} before this save.");
                }
                File.WriteAllText(CurrentAssetsFilePath, json);
                _knownWriteUtc = File.GetLastWriteTimeUtc(CurrentAssetsFilePath);
                System.Diagnostics.Debug.WriteLine(
                    $"[MelodyAssetManager] Saved {dtos.Count} melody assets to: {CurrentAssetsFilePath}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[MelodyAssetManager] Failed to save assets: {ex.Message}");
            }
        }

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// Reads the file again when another copy of the program has written it since this copy
        /// last read or wrote it. Caller holds <see cref="_lock"/>. A file caught half-written
        /// (it does not parse) or held open is left for the next look; the list stands as it was.
        /// True when the list was read again.
        /// </summary>
        private bool ReloadIfChangedOnDisk()
        {
            try
            {
                if (!File.Exists(CurrentAssetsFilePath)) return false;
                DateTime stamp = File.GetLastWriteTimeUtc(CurrentAssetsFilePath);
                if (stamp == _knownWriteUtc) return false;
                string json = File.ReadAllText(CurrentAssetsFilePath);
                var read = Read(json, rescale: false, out var unreadable);
                _assets.Clear();
                foreach (var (name, asset) in read) _assets[name] = asset;
                _unreadable = unreadable;
                _fileNotRead = false;
                _knownWriteUtc = stamp;
                _reloadedUnannounced = true;
                System.Diagnostics.Debug.WriteLine(
                    $"[MelodyAssetManager] Read again after another copy wrote the file: {_assets.Count} melody assets");
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _fileNotRead = true;
                return false;
            }
        }

        /// <summary>Takes the cross-copy save lock; false (and the save goes ahead unguarded)
        /// when another copy holds it for more than two seconds.</summary>
        private static bool TakeFile()
        {
            try
            {
                return _fileMutex.WaitOne(TimeSpan.FromSeconds(2));
            }
            catch (System.Threading.AbandonedMutexException)
            {
                return true;                                   // a copy closed while saving; the lock is ours
            }
        }

        /// <summary>Watches the file for writes by other copies; a write is read and announced
        /// once things are quiet for a third of a second (a save arrives as several notices).</summary>
        private void WatchTheFile()
        {
            try
            {
                _watchDelay = new System.Threading.Timer(_ => AnnounceAWriteByAnotherCopy());
                _watcher = new FileSystemWatcher(StoragePath, Path.GetFileName(CurrentAssetsFilePath))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                };
                FileSystemEventHandler noticed = (_, _) => _watchDelay?.Change(330, System.Threading.Timeout.Infinite);
                _watcher.Changed += noticed;
                _watcher.Created += noticed;
                _watcher.Renamed += (_, _) => _watchDelay?.Change(330, System.Threading.Timeout.Infinite);
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[MelodyAssetManager] Cannot watch the file: {ex.Message}");
            }
        }

        /// <summary>Stops watching the file (a test's store, when the test ends).</summary>
        internal void StopWatching()
        {
            _watcher?.Dispose();
            _watcher = null;
            _watchDelay?.Dispose();
            _watchDelay = null;
        }

        private void AnnounceAWriteByAnotherCopy()
        {
            bool announce;
            lock (_lock)
            {
                ReloadIfChangedOnDisk();
                announce = _reloadedUnannounced;
                _reloadedUnannounced = false;
            }
            if (!announce) return;
            var dispatcher = System.Windows.Application.Current?.Dispatcher;
            if (dispatcher is null || dispatcher.HasShutdownStarted) RaiseAssetsChanged();
            else dispatcher.BeginInvoke(RaiseAssetsChanged);
        }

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
