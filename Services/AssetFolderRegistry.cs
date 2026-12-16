using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zylafaun.Services
{
    /// <summary>
    /// System-wide registry for the user's asset sub-folders.
    /// <para>
    /// Sub-folders are a presentation-only grouping layer: each asset type
    /// (Meters, Cadences, Melodies) may contain named sub-folders, and each
    /// asset may be assigned to one of them. The underlying asset stores
    /// (<see cref="MeterRegistry"/>, <see cref="MelodyAssetManager"/>) are left
    /// untouched — this registry only records folder names and the
    /// asset-id → folder-name assignment, persisted to a small side-car file.
    /// </para>
    /// <para>
    /// Folder names are kept here (not derived from the assets) so that an
    /// empty sub-folder survives across sessions even before any asset is
    /// moved into it.
    /// </para>
    /// </summary>
    public sealed class AssetFolderRegistry
    {
        /// <summary>Folder name used to represent "no sub-folder" (lives directly under the type).</summary>
        public const string Unfiled = "";

        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun");

        private static readonly string FoldersFilePath = Path.Combine(StoragePath, "AssetFolders.json");

        private static readonly object _lock = new();
        private static AssetFolderRegistry? _instance;

        // category -> ordered set of folder names
        private readonly Dictionary<string, List<string>> _folders = new(StringComparer.Ordinal);

        // category -> (assetId -> folderName)
        private readonly Dictionary<string, Dictionary<string, string>> _assignments = new(StringComparer.Ordinal);

        public static AssetFolderRegistry Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new AssetFolderRegistry();
                }
            }
        }

        private AssetFolderRegistry()
        {
            EnsureStorageDirectory();
            Load();
        }

        /// <summary>Raised whenever folders or assignments change.</summary>
        public event EventHandler? Changed;

        // ───────────────────── Folders ─────────────────────

        /// <summary>
        /// Returns the sub-folder names defined for a category, sorted alphabetically.
        /// </summary>
        public IReadOnlyList<string> GetFolders(string category)
        {
            // Musica Semina is the one category whose sub-folders are fixed and
            // whose ORDER is the user's rather than alphabetical (his ruling
            // 2026-08-04). It answers from the definition, never from the stored set.
            if (string.Equals(category, SententiaeMusicae.CategoryKey, StringComparison.Ordinal))
                return SententiaeMusicae.Subfolders;

            lock (_lock)
            {
                return _folders.TryGetValue(category, out var list)
                    ? list.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList()
                    : new List<string>();
            }
        }

        /// <summary>
        /// How many assets are assigned to a sub-folder right now. Used to apply a
        /// folder's capacity before an assignment is allowed.
        /// </summary>
        public int CountAssetsIn(string category, string folder)
        {
            lock (_lock)
            {
                if (!_assignments.TryGetValue(category, out var map)) return 0;
                return map.Count(kv => string.Equals(kv.Value, folder, StringComparison.CurrentCultureIgnoreCase));
            }
        }

        /// <summary>
        /// Whether <paramref name="assetId"/> may be put into <paramref name="folder"/>
        /// of <paramref name="category"/>. Answers for every category; only
        /// Musica Semina currently refuses anything. <paramref name="refusal"/>
        /// carries the reason to show the user, and is empty when the answer is true.
        ///
        /// Call this BEFORE <see cref="SetAssetFolder"/> wherever the user can be told
        /// why an assignment did not happen — <see cref="SetAssetFolder"/> applies the
        /// same rules but has no way to report them.
        /// </summary>
        public bool CanAssign(string category, string assetId, string folder, out string refusal)
        {
            refusal = string.Empty;
            if (!string.Equals(category, SententiaeMusicae.CategoryKey, StringComparison.Ordinal))
                return true;

            string target = (folder ?? string.Empty).Trim();

            // It holds only sub-folders: an asset cannot sit directly under it.
            if (target.Length == 0)
            {
                refusal = $"{SententiaeMusicae.DisplayName} holds only its sub-folders. " +
                          "Put the asset in one of them.";
                return false;
            }

            if (!SententiaeMusicae.IsSubfolder(target))
            {
                refusal = $"{SententiaeMusicae.DisplayName} has only the sub-folders it was given: " +
                          string.Join(", ", SententiaeMusicae.Subfolders) + ".";
                return false;
            }

            // Already there — a move onto its own folder is not a new occupant.
            if (string.Equals(GetAssetFolder(category, assetId), target, StringComparison.CurrentCultureIgnoreCase))
                return true;

            return SententiaeMusicae.CanAcceptOneMore(target, CountAssetsIn(category, target), out refusal);
        }

        /// <summary>
        /// Adds a new sub-folder to a category. Returns false if the name is
        /// blank or a folder with the same name (case-insensitive) already exists.
        /// </summary>
        public bool AddFolder(string category, string name)
        {
            // Musica Semina's four sub-folders are fixed; none may be added.
            if (string.Equals(category, SententiaeMusicae.CategoryKey, StringComparison.Ordinal))
                return false;

            string trimmed = (name ?? string.Empty).Trim();
            if (trimmed.Length == 0)
                return false;

            bool added = false;
            lock (_lock)
            {
                if (!_folders.TryGetValue(category, out var list))
                {
                    list = new List<string>();
                    _folders[category] = list;
                }

                if (!list.Any(f => string.Equals(f, trimmed, StringComparison.CurrentCultureIgnoreCase)))
                {
                    list.Add(trimmed);
                    added = true;
                    Save();
                }
            }

            if (added)
                RaiseChanged();
            return added;
        }

        /// <summary>
        /// Removes a sub-folder from a category and unfiles any assets assigned to it.
        /// </summary>
        public bool RemoveFolder(string category, string name)
        {
            // Musica Semina's four sub-folders are fixed; none may be removed.
            if (string.Equals(category, SententiaeMusicae.CategoryKey, StringComparison.Ordinal))
                return false;

            bool removed = false;
            lock (_lock)
            {
                if (_folders.TryGetValue(category, out var list))
                {
                    int idx = list.FindIndex(f => string.Equals(f, name, StringComparison.CurrentCultureIgnoreCase));
                    if (idx >= 0)
                    {
                        list.RemoveAt(idx);
                        removed = true;
                    }
                }

                if (removed && _assignments.TryGetValue(category, out var map))
                {
                    foreach (var assetId in map.Where(kvp =>
                                 string.Equals(kvp.Value, name, StringComparison.CurrentCultureIgnoreCase))
                                 .Select(kvp => kvp.Key).ToList())
                    {
                        map.Remove(assetId);
                    }
                }

                if (removed)
                    Save();
            }

            if (removed)
                RaiseChanged();
            return removed;
        }

        // ───────────────────── Assignments ─────────────────────

        /// <summary>
        /// Returns the sub-folder an asset is assigned to, or <see cref="Unfiled"/>
        /// if it is not in any sub-folder.
        /// </summary>
        public string GetAssetFolder(string category, string assetId)
        {
            lock (_lock)
            {
                if (_assignments.TryGetValue(category, out var map) &&
                    map.TryGetValue(assetId, out var folder))
                {
                    // Guard against assignments to folders that were since removed.
                    if (_folders.TryGetValue(category, out var list) &&
                        list.Any(f => string.Equals(f, folder, StringComparison.CurrentCultureIgnoreCase)))
                    {
                        return folder;
                    }
                }
                return Unfiled;
            }
        }

        /// <summary>
        /// The ids of the assets assigned to one sub-folder of a category, in
        /// no particular order. Added for the capped folders — Idée Fixe under
        /// Musica Semina takes a limited number of assets, so the count
        /// standing in it has to be known before another is filed there. The
        /// same guard against assignments to a since-removed folder applies as
        /// in <see cref="GetAssetFolder"/>.
        /// </summary>
        public IReadOnlyList<string> GetAssetsInFolder(string category, string folder)
        {
            if (string.IsNullOrWhiteSpace(folder))
                return Array.Empty<string>();

            lock (_lock)
            {
                if (!_assignments.TryGetValue(category, out var map))
                    return Array.Empty<string>();
                if (!_folders.TryGetValue(category, out var list) ||
                    !list.Any(f => string.Equals(f, folder, StringComparison.CurrentCultureIgnoreCase)))
                    return Array.Empty<string>();

                return map.Where(pair =>
                        string.Equals(pair.Value, folder, StringComparison.CurrentCultureIgnoreCase))
                    .Select(pair => pair.Key)
                    .ToList();
            }
        }

        /// <summary>
        /// Assigns an asset to a sub-folder, or unfiles it when
        /// <paramref name="folder"/> is <see cref="Unfiled"/>/blank. A non-blank
        /// folder that does not yet exist is created.
        /// </summary>
        public void SetAssetFolder(string category, string assetId, string folder)
        {
            if (string.IsNullOrWhiteSpace(assetId))
                return;

            // The same rules CanAssign reports on, applied silently here because this
            // method cannot tell anyone why it refused. Callers that can show a reason
            // should ask CanAssign first.
            if (!CanAssign(category, assetId, folder, out _))
                return;

            string target = (folder ?? string.Empty).Trim();
            lock (_lock)
            {
                if (!_assignments.TryGetValue(category, out var map))
                {
                    map = new Dictionary<string, string>(StringComparer.Ordinal);
                    _assignments[category] = map;
                }

                if (target.Length == 0)
                {
                    map.Remove(assetId);
                }
                else
                {
                    // Ensure the folder exists in the known set.
                    if (!_folders.TryGetValue(category, out var list))
                    {
                        list = new List<string>();
                        _folders[category] = list;
                    }
                    var existing = list.FirstOrDefault(f =>
                        string.Equals(f, target, StringComparison.CurrentCultureIgnoreCase));
                    if (existing == null)
                        list.Add(target);
                    else
                        target = existing; // normalise to the stored casing

                    map[assetId] = target;
                }

                Save();
            }

            RaiseChanged();
        }

        /// <summary>
        /// Drops whatever sub-folder assignment <paramref name="assetId"/> holds in
        /// <paramref name="category"/>, with no rule applied. For an asset that no longer
        /// exists under that name — deleted, or renamed — so that its old assignment
        /// neither counts against a capped folder (Idée Fixe holds one) nor claims a
        /// later asset given the same name. <see cref="SetAssetFolder"/> cannot do this
        /// for Musica Semina, which refuses an asset no sub-folder. Returns whether there
        /// was an assignment to drop.
        /// </summary>
        public bool ForgetAsset(string category, string assetId)
        {
            if (string.IsNullOrWhiteSpace(assetId)) return false;

            lock (_lock)
            {
                if (!_assignments.TryGetValue(category, out var map) || !map.Remove(assetId))
                    return false;
                Save();
            }

            RaiseChanged();
            return true;
        }

        // ───────────────────── Persistence ─────────────────────

        private void EnsureStorageDirectory()
        {
            if (!Directory.Exists(StoragePath))
                Directory.CreateDirectory(StoragePath);
        }

        private void Load()
        {
            lock (_lock)
            {
                if (!File.Exists(FoldersFilePath))
                    return;

                try
                {
                    string json = File.ReadAllText(FoldersFilePath);
                    var dto = JsonSerializer.Deserialize<FolderStoreDto>(json);
                    if (dto == null)
                        return;

                    _folders.Clear();
                    _assignments.Clear();

                    if (dto.Folders != null)
                    {
                        foreach (var kvp in dto.Folders)
                            _folders[kvp.Key] = kvp.Value?.ToList() ?? new List<string>();
                    }

                    if (dto.Assignments != null)
                    {
                        foreach (var kvp in dto.Assignments)
                        {
                            _assignments[kvp.Key] = kvp.Value != null
                                ? new Dictionary<string, string>(kvp.Value, StringComparer.Ordinal)
                                : new Dictionary<string, string>(StringComparer.Ordinal);
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[AssetFolderRegistry] Failed to load: {ex.Message}");
                }
            }
        }

        private void Save()
        {
            // Caller must hold _lock.
            try
            {
                var dto = new FolderStoreDto
                {
                    Folders = _folders.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.ToList()),
                    Assignments = _assignments.ToDictionary(
                        kvp => kvp.Key,
                        kvp => new Dictionary<string, string>(kvp.Value, StringComparer.Ordinal))
                };

                string json = JsonSerializer.Serialize(dto, SerializerOptions);
                File.WriteAllText(FoldersFilePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AssetFolderRegistry] Failed to save: {ex.Message}");
            }
        }

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private void RaiseChanged()
        {
            try
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // UI subscribers must not break registry operations.
            }
        }

        private sealed class FolderStoreDto
        {
            public Dictionary<string, List<string>>? Folders { get; set; }
            public Dictionary<string, Dictionary<string, string>>? Assignments { get; set; }
        }
    }
}
