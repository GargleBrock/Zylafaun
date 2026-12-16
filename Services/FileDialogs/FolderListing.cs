using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Runtime.InteropServices;

namespace Zylafaun.Services.FileDialogs
{
    /// <summary>
    /// One entry of a file dialog's "file type" list (D504): the words shown and the name
    /// patterns ("*.zycomp", "*.mid") a file must match one of to be listed.
    /// </summary>
    public sealed record FileTypeChoice(string Label, IReadOnlyList<string> Patterns)
    {
        /// <summary>True when the type lists every file ("*.*" or "*").</summary>
        public bool ListsEveryFile => Patterns.Count == 0 || Patterns.Any(p => p is "*.*" or "*");

        /// <summary>True when <paramref name="fileName"/> matches one of the patterns, ignoring case.</summary>
        public bool Matches(string fileName)
            => ListsEveryFile || Patterns.Any(p => FileSystemName.MatchesSimpleExpression(p, fileName, ignoreCase: true));

        /// <summary>The extensions the patterns name outright (".mid" from "*.mid"), in order.</summary>
        public IReadOnlyList<string> Extensions
            => Patterns.Where(p => p.StartsWith("*.", StringComparison.Ordinal) && p.Length > 2
                                   && p.IndexOfAny(new[] { '*', '?' }, 2) < 0)
                       .Select(p => p.Substring(1))
                       .ToList();

        public override string ToString() => Label;

        /// <summary>
        /// Reads a filter written the way the Windows file box takes it:
        /// "Label|pattern;pattern|Label|pattern". An empty filter gives one type listing every file.
        /// </summary>
        public static IReadOnlyList<FileTypeChoice> ParseFilter(string? filter)
        {
            var choices = new List<FileTypeChoice>();
            var parts = (filter ?? string.Empty).Split('|');
            for (int i = 0; i + 1 < parts.Length; i += 2)
            {
                var patterns = parts[i + 1].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                if (patterns.Length == 0) continue;
                choices.Add(new FileTypeChoice(parts[i].Trim(), patterns));
            }
            if (choices.Count == 0)
                choices.Add(new FileTypeChoice("All Files (*.*)", new[] { "*.*" }));
            return choices;
        }
    }

    public enum FolderEntryKind { Folder, File }

    /// <summary>One row of a file dialog's file list: a folder or a file of the folder shown.</summary>
    public sealed record FolderEntry(FolderEntryKind Kind, string Name, string FullPath, DateTime Modified, long Size)
    {
        public bool IsFolder => Kind == FolderEntryKind.Folder;

        /// <summary>The date and time last written, as the list shows it.</summary>
        public string ModifiedText => Modified == default ? string.Empty : Modified.ToString("yyyy-MM-dd  HH:mm", CultureInfo.InvariantCulture);

        /// <summary>The size as the list shows it; blank for a folder.</summary>
        public string SizeText => IsFolder ? string.Empty : FolderListing.SizeText(Size);
    }

    public enum FolderSortColumn { Name, Modified, Size }

    /// <summary>One row of a file dialog's left-hand list: a folder to go to, by a short name.</summary>
    public sealed record FolderPlace(string Label, string FolderPath, FolderPlaceKind Kind);

    public enum FolderPlaceKind { Recent, Standard, Drive }

    /// <summary>
    /// What the house file dialog (D504) shows and decides, with no window: the folders and
    /// files of a folder, the left-hand list of folders to go to, and the full path a typed
    /// name stands for.
    /// </summary>
    public static class FolderListing
    {
        /// <summary>
        /// The folders of <paramref name="folder"/>, then its files matching
        /// <paramref name="type"/>, each group in the order asked. Hidden and system entries
        /// are left out. A folder that cannot be read gives an empty list and says why in
        /// <paramref name="error"/>.
        /// </summary>
        public static IReadOnlyList<FolderEntry> List(string folder, FileTypeChoice? type,
            FolderSortColumn sort, bool descending, out string? error)
        {
            error = null;
            var folders = new List<FolderEntry>();
            var files = new List<FolderEntry>();
            try
            {
                var directory = new DirectoryInfo(folder);
                foreach (var info in directory.EnumerateFileSystemInfos())
                {
                    if ((info.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                    if (info is DirectoryInfo)
                        folders.Add(new FolderEntry(FolderEntryKind.Folder, info.Name, info.FullName, info.LastWriteTime, 0));
                    else if (info is FileInfo file && (type == null || type.Matches(file.Name)))
                        files.Add(new FolderEntry(FolderEntryKind.File, file.Name, file.FullName, file.LastWriteTime, file.Length));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or NotSupportedException)
            {
                error = ex.Message;
                return Array.Empty<FolderEntry>();
            }

            Comparison<FolderEntry> byName = (a, b) => CompareNames(a.Name, b.Name);
            Comparison<FolderEntry> order = sort switch
            {
                FolderSortColumn.Modified => (a, b) => a.Modified != b.Modified ? a.Modified.CompareTo(b.Modified) : byName(a, b),
                FolderSortColumn.Size => (a, b) => a.Size != b.Size ? a.Size.CompareTo(b.Size) : byName(a, b),
                _ => byName,
            };
            Comparison<FolderEntry> asked = descending ? (a, b) => order(b, a) : order;
            // Folders hold no size: by size they stay in name order.
            folders.Sort(sort == FolderSortColumn.Size ? byName : asked);
            files.Sort(asked);
            folders.AddRange(files);
            return folders;
        }

        /// <summary>The folder holding <paramref name="folder"/>, or null for a drive's top folder.</summary>
        public static string? ParentOf(string folder)
        {
            try { return new DirectoryInfo(folder).Parent?.FullName; }
            catch { return null; }
        }

        /// <summary>
        /// The left-hand list: the recent folders that still exist, then Desktop, Documents,
        /// Downloads and Music, then every drive that is ready.
        /// </summary>
        public static IReadOnlyList<FolderPlace> Places(IEnumerable<string> recentFolders)
        {
            var places = new List<FolderPlace>();
            foreach (var recent in recentFolders ?? Enumerable.Empty<string>())
            {
                if (!SafeDirectoryExists(recent)) continue;
                string name = Path.GetFileName(recent.TrimEnd('\\', '/'));
                places.Add(new FolderPlace(string.IsNullOrEmpty(name) ? recent : name, recent, FolderPlaceKind.Recent));
            }

            void Standard(string label, string path)
            {
                if (!string.IsNullOrEmpty(path) && SafeDirectoryExists(path))
                    places.Add(new FolderPlace(label, path, FolderPlaceKind.Standard));
            }
            Standard("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Standard("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            Standard("Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            Standard("Music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));

            try
            {
                foreach (var drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (!drive.IsReady) continue;
                        string label = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                            ? drive.Name.TrimEnd('\\')
                            : $"{drive.Name.TrimEnd('\\')}  {drive.VolumeLabel}";
                        places.Add(new FolderPlace(label, drive.RootDirectory.FullName, FolderPlaceKind.Drive));
                    }
                    catch { }
                }
            }
            catch { }
            return places;
        }

        /// <summary>What a typed name came to.</summary>
        public enum TypedNameKind
        {
            /// <summary>Nothing usable was typed, or the name holds a character no file name may.</summary>
            Refused,
            /// <summary>The name is a folder that exists: the dialog goes there.</summary>
            Folder,
            /// <summary>The name is a file's full path.</summary>
            File,
        }

        /// <summary>
        /// The full path the text of the File name box stands for, read against the folder
        /// shown. A name that is an existing folder is a folder to go to. For a save, a name
        /// with no extension takes the chosen type's first extension, else
        /// <paramref name="defaultExtension"/>. For an open, a name with no extension that is
        /// not itself a file is tried with each of those extensions.
        /// </summary>
        public static TypedNameKind ResolveTypedName(string folder, string? typed, bool forSave,
            FileTypeChoice? type, string? defaultExtension, out string fullPath, out string? refusal)
        {
            fullPath = string.Empty;
            refusal = null;
            string text = (typed ?? string.Empty).Trim().Trim('"');
            if (text.Length == 0)
            {
                refusal = "No file name is entered.";
                return TypedNameKind.Refused;
            }

            try
            {
                fullPath = Path.GetFullPath(Path.Combine(folder, text));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
            {
                refusal = $"\"{text}\" is not a usable file name.";
                return TypedNameKind.Refused;
            }

            if (SafeDirectoryExists(fullPath)) return TypedNameKind.Folder;

            string name = Path.GetFileName(fullPath);
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                refusal = $"\"{text}\" is not a usable file name.";
                return TypedNameKind.Refused;
            }

            var extensions = new List<string>();
            if (type != null) extensions.AddRange(type.Extensions);
            string? fallback = NormalizedExtension(defaultExtension);
            if (fallback != null && !extensions.Contains(fallback, StringComparer.OrdinalIgnoreCase)) extensions.Add(fallback);

            // A name is "without an extension" when its ending is none of the extensions in
            // play: a title such as "Op. 5 No. 2" then still takes its extension.
            bool hasKnownExtension = extensions.Any(e => name.EndsWith(e, StringComparison.OrdinalIgnoreCase))
                                     || (extensions.Count == 0 && Path.HasExtension(name));
            if (forSave)
            {
                if (!hasKnownExtension && !(type?.ListsEveryFile == true && Path.HasExtension(name)) && extensions.Count > 0)
                    fullPath += extensions[0];
            }
            else if (!File.Exists(fullPath) && !hasKnownExtension)
            {
                foreach (var extension in extensions)
                {
                    if (!File.Exists(fullPath + extension)) continue;
                    fullPath += extension;
                    break;
                }
            }
            return TypedNameKind.File;
        }

        /// <summary>".mid" from ".mid", "mid" or "*.mid"; null from nothing.</summary>
        public static string? NormalizedExtension(string? extension)
        {
            string text = (extension ?? string.Empty).Trim().TrimStart('*');
            if (text.Length == 0 || text == ".") return null;
            return text.StartsWith('.') ? text : "." + text;
        }

        /// <summary>A size in the largest unit that keeps it at 1 or more: "812 bytes", "3.4 KB", "12.0 MB".</summary>
        public static string SizeText(long bytes)
        {
            if (bytes < 1024) return bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
            double value = bytes / 1024.0;
            foreach (var unit in new[] { "KB", "MB", "GB" })
            {
                if (value < 1024 || unit == "GB")
                    return value.ToString(value < 100 ? "0.0" : "0", CultureInfo.InvariantCulture) + " " + unit;
                value /= 1024.0;
            }
            return string.Empty;
        }

        /// <summary>Name order as Windows Explorer shows it: digits by their number, case ignored.</summary>
        public static int CompareNames(string a, string b)
        {
            try { return StrCmpLogicalW(a, b); }
            catch { return string.Compare(a, b, StringComparison.OrdinalIgnoreCase); }
        }

        private static bool SafeDirectoryExists(string path)
        {
            try { return Directory.Exists(path); }
            catch { return false; }
        }

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int StrCmpLogicalW(string a, string b);
    }
}
