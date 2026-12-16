using System;
using System.IO;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services
{
    /// <summary>
    /// The companion composition files behind the Asset Testing lane (ruling C50
    /// fourth amendment, 2026-08-17). An Audit run's retained snapshot and Asset
    /// Testing record store each note as three numbers (start, length, pitch),
    /// which loses everything else the composition carries — the C50 per-note
    /// annotation records, the D124 roles and provenance, the D141 theme table,
    /// the frozen cantus source, and the derived harmonic-tension tags. This
    /// store writes the whole assembled composition as a real .zycomp file
    /// beside the record; the snapshot carries the file's path
    /// (<see cref="LastCompositionSnapshot.CompositionFilePath"/>), and
    /// <see cref="Recall"/> loads the file instead of rebuilding bare voices,
    /// falling back to the bare rebuild when the file is gone. Deleting an
    /// Asset Testing record deletes its companion file with it.
    /// </summary>
    public sealed class AuditCompositionFileStore
    {
        private static readonly string DefaultStorageDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "AssetTesting",
            "Compositions");

        private static readonly object _lock = new();
        private static AuditCompositionFileStore? _instance;

        /// <summary>The app-wide store at the default storage location.</summary>
        public static AuditCompositionFileStore Instance
        {
            get
            {
                lock (_lock)
                    return _instance ??= new AuditCompositionFileStore(DefaultStorageDirectory);
            }
        }

        private readonly string _directory;

        /// <summary>
        /// A store over an explicit storage directory (tests point this at a
        /// temporary directory; the app uses <see cref="Instance"/>).
        /// </summary>
        public AuditCompositionFileStore(string storageDirectory)
        {
            _directory = storageDirectory;
        }

        /// <summary>
        /// Writes <paramref name="composition"/> as a .zycomp companion file named
        /// for <paramref name="preferredName"/> (invalid filename characters
        /// replaced, " (2)", " (3)" … appended when the name is taken). Returns the
        /// file's full path, or null when the write failed — logged, and the audit
        /// itself is never blocked. Derived annotations are always written here,
        /// whatever the D137 preference says: the companion file IS the record of
        /// the run, and the tension lane on reload depends on the stored tags. The
        /// preference keeps governing the user's own File ▸ Save.
        /// </summary>
        public string? Save(Composition composition, string preferredName)
        {
            if (composition is null) throw new ArgumentNullException(nameof(composition));
            try
            {
                Directory.CreateDirectory(_directory);

                var invalid = Path.GetInvalidFileNameChars();
                string safe = new string(
                    (preferredName ?? string.Empty)
                        .Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
                if (safe.Length == 0) safe = "audit";

                string path = Path.Combine(
                    _directory, safe + Serialization.CompositionFileService.FileExtension);
                int suffix = 2;
                while (File.Exists(path))
                    path = Path.Combine(
                        _directory,
                        $"{safe} ({suffix++}){Serialization.CompositionFileService.FileExtension}");

                Serialization.CompositionFileService.Save(
                    composition, path, storeDerivedAnnotations: true);
                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Audit composition written to '{Path.GetFileName(path)}' "
                    + "(note annotations, roles, theme table and tension tags included).");
                return path;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Audit composition file could not be written ({ex.Message}); "
                    + "the record keeps bare voices only.");
                return null;
            }
        }

        /// <summary>
        /// The composition a snapshot names: the companion .zycomp when the
        /// snapshot carries a live path — annotations, theme table, source layer
        /// and tension tags intact — otherwise the bare-voice rebuild through
        /// <see cref="PieceAssembler.AssembleSnapshot"/>, exactly what every
        /// pre-amendment record always got. Null when the snapshot holds no
        /// voices and no readable file. <paramref name="title"/> becomes the
        /// composition's title either way.
        /// </summary>
        public Composition? Recall(LastCompositionSnapshot snapshot, string title)
        {
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));

            if (!string.IsNullOrEmpty(snapshot.CompositionFilePath))
            {
                var fromFile = Load(snapshot.CompositionFilePath!, title);
                if (fromFile is not null) return fromFile;
                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Companion composition file '{snapshot.CompositionFilePath}' is gone — "
                    + "rebuilding from the retained voices (annotations absent).");
            }

            return PieceAssembler.AssembleSnapshot(snapshot, title)?.Composition;
        }

        /// <summary>Loads one companion file; null (logged) when it is missing or
        /// unreadable, so the caller can fall back to the bare voices.</summary>
        private static Composition? Load(string path, string title)
        {
            try
            {
                if (!File.Exists(path)) return null;
                var (composition, _) = Serialization.CompositionFileService.Load(path);
                composition.Title = title;
                return composition;
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Audit composition file '{path}' could not be read ({ex.Message}).");
                return null;
            }
        }

        /// <summary>Deletes a companion file, if any. Called when its Asset
        /// Testing record is deleted; silent on null and best-effort on failure —
        /// an undeletable file never blocks the record's own deletion.</summary>
        public void Delete(string? path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Audit composition file '{path}' could not be deleted ({ex.Message}).");
            }
        }
    }
}
