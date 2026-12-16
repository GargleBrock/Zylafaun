using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zylafaun.Services
{
    /// <summary>
    /// File ▸ Open Recent's list (D426): the files last opened or saved, most recent first,
    /// at most <see cref="Capacity"/>, kept in <c>RecentFiles.json</c> beside the shared
    /// settings, so every build he runs shows the same list. A path is listed once, whatever
    /// its letter case; using it again moves it to the top. Best effort: a list that cannot
    /// be read is empty, and one that cannot be written is left as it was.
    /// </summary>
    public sealed class RecentFilesStore
    {
        /// <summary>How many files the list holds.</summary>
        public const int Capacity = 10;

        private const string FileName = "RecentFiles.json";

        private static readonly string DefaultStorageDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zylafaun");

        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

        private static readonly object _instanceLock = new();
        private static RecentFilesStore? _instance;

        /// <summary>The app-wide list at the default storage location.</summary>
        public static RecentFilesStore Instance
        {
            get
            {
                lock (_instanceLock)
                    return _instance ??= new RecentFilesStore(DefaultStorageDirectory);
            }
        }

        private readonly string _filePath;

        /// <summary>A list over an explicit storage directory (tests point this at a
        /// temporary directory; the app uses <see cref="Instance"/>).</summary>
        public RecentFilesStore(string storageDirectory)
        {
            _filePath = Path.Combine(storageDirectory, FileName);
        }

        /// <summary>The listed paths, most recent first.</summary>
        public IReadOnlyList<string> Load()
        {
            try
            {
                if (!File.Exists(_filePath)) return Array.Empty<string>();
                var paths = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(_filePath), SerializerOptions);
                return paths?.Where(p => !string.IsNullOrWhiteSpace(p)).Take(Capacity).ToList()
                       ?? (IReadOnlyList<string>)Array.Empty<string>();
            }
            catch
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>Puts <paramref name="path"/> at the top of the list, dropping an earlier
        /// entry for the same file and the oldest past <see cref="Capacity"/>.</summary>
        public void Add(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string full;
            try { full = Path.GetFullPath(path); }
            catch { return; }
            var paths = Load().Where(p => !SamePath(p, full)).ToList();
            paths.Insert(0, full);
            Write(paths.Take(Capacity).ToList());
        }

        /// <summary>Takes <paramref name="path"/> off the list.</summary>
        public void Remove(string path)
        {
            var paths = Load().ToList();
            if (paths.RemoveAll(p => SamePath(p, path)) > 0) Write(paths);
        }

        /// <summary>Empties the list.</summary>
        public void Clear() => Write(new List<string>());

        private static bool SamePath(string a, string b)
            => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        private void Write(List<string> paths)
        {
            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);
                File.WriteAllText(_filePath, JsonSerializer.Serialize(paths, SerializerOptions));
            }
            catch
            {
                // Best effort: the list is a convenience, never a reason for an open or a save to fail.
            }
        }
    }
}
