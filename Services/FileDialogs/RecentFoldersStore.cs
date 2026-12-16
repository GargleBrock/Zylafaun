using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zylafaun.Services.FileDialogs
{
    /// <summary>
    /// The folders the house file dialog (D504) was last used in: one list, most recent
    /// first, at most <see cref="Capacity"/>, shown at the top of the dialog's left-hand list;
    /// and, for each kind of file (".zycomp", ".mid", ".sf2"), the folder a file of that kind
    /// was last opened from or saved to, which is where the dialog opens for that kind. Kept
    /// in <c>RecentFolders.json</c> beside the shared settings, so every build he runs shows
    /// the same folders. Best effort, as <see cref="RecentFilesStore"/>: what cannot be read
    /// is empty, what cannot be written is left as it was.
    /// </summary>
    public sealed class RecentFoldersStore
    {
        /// <summary>How many folders the list holds.</summary>
        public const int Capacity = 8;

        private const string FileName = "RecentFolders.json";

        private static readonly string DefaultStorageDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zylafaun");

        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

        private static readonly object _instanceLock = new();
        private static RecentFoldersStore? _instance;

        /// <summary>The app-wide store at the default storage location.</summary>
        public static RecentFoldersStore Instance
        {
            get
            {
                lock (_instanceLock)
                    return _instance ??= new RecentFoldersStore(DefaultStorageDirectory);
            }
        }

        private sealed class Contents
        {
            public List<string> Folders { get; set; } = new();
            public Dictionary<string, string> LastFolderByKind { get; set; } = new();
        }

        private readonly string _filePath;

        /// <summary>A store over an explicit storage directory (tests point this at a
        /// temporary directory; the app uses <see cref="Instance"/>).</summary>
        public RecentFoldersStore(string storageDirectory)
        {
            _filePath = Path.Combine(storageDirectory, FileName);
        }

        /// <summary>The listed folders, most recent first.</summary>
        public IReadOnlyList<string> Load() => Read().Folders.Take(Capacity).ToList();

        /// <summary>The folder a file of <paramref name="kind"/> was last opened from or saved
        /// to, or null when there is none.</summary>
        public string? LastFolderFor(string? kind)
        {
            if (string.IsNullOrWhiteSpace(kind)) return null;
            return Read().LastFolderByKind.TryGetValue(kind.ToLowerInvariant(), out var folder) ? folder : null;
        }

        /// <summary>Puts <paramref name="folder"/> at the top of the list, and records it as
        /// the last folder used for <paramref name="kind"/>.</summary>
        public void Note(string folder, string? kind)
        {
            if (string.IsNullOrWhiteSpace(folder)) return;
            string full;
            try { full = Path.GetFullPath(folder); }
            catch { return; }

            var contents = Read();
            contents.Folders.RemoveAll(f => string.Equals(f, full, StringComparison.OrdinalIgnoreCase));
            contents.Folders.Insert(0, full);
            if (contents.Folders.Count > Capacity)
                contents.Folders.RemoveRange(Capacity, contents.Folders.Count - Capacity);
            if (!string.IsNullOrWhiteSpace(kind))
                contents.LastFolderByKind[kind.ToLowerInvariant()] = full;
            Write(contents);
        }

        private Contents Read()
        {
            try
            {
                if (!File.Exists(_filePath)) return new Contents();
                var contents = JsonSerializer.Deserialize<Contents>(File.ReadAllText(_filePath), SerializerOptions) ?? new Contents();
                contents.Folders = (contents.Folders ?? new()).Where(f => !string.IsNullOrWhiteSpace(f)).ToList();
                contents.LastFolderByKind ??= new();
                return contents;
            }
            catch
            {
                return new Contents();
            }
        }

        private void Write(Contents contents)
        {
            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);
                File.WriteAllText(_filePath, JsonSerializer.Serialize(contents, SerializerOptions));
            }
            catch
            {
                // Best effort: the folders are a convenience, never a reason for an open or a save to fail.
            }
        }
    }
}
