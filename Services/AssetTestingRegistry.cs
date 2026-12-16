using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services
{
    /// <summary>
    /// One recorded audit result: the composed voices and their provenance, under
    /// a name the user sees in the Asset Testing lane of the asset explorer.
    /// </summary>
    /// <param name="Name">Unique key and display name in the Asset Testing lane.</param>
    /// <param name="RecordedUtc">When the audit ran, round-trip ("O") format.</param>
    /// <param name="Composition">The composed piece, voice by voice, plus the agent,
    /// seed, cantus firmus and judge that produced it.</param>
    /// <param name="Agent">A frozen, complete copy of the counterpoint style agent
    /// that produced this audit, so the record can be reloaded and the exact agent
    /// examined alongside its output. Null for records written before agents were
    /// embedded (they still load; only the agent is absent).</param>
    /// <param name="StudioState">The studio's full control state at the moment the
    /// Audit ran (ruling D71, 2026-07-31, for debugging): loading the record
    /// restores the studio exactly as it stood. Null for records written before
    /// this field existed (they fall back to the embedded-agent restore).</param>
    public sealed record AssetTestRecord(
        string Name,
        string RecordedUtc,
        LastCompositionSnapshot Composition,
        CounterpointStyleAgentDto? Agent = null,
        CounterpointStudioStateDto? StudioState = null);

    /// <summary>
    /// The store behind the "Asset Testing" lane: a LIBRARY of audit results, one
    /// entry per Audit run in the Counterpoint Agent Studio. It differs from
    /// <see cref="LastCompositionStore"/>, which holds a single slot always
    /// replaced by the next composition — here every audited result is kept until
    /// the user deletes it, so results can be compared against each other.
    /// Same singleton shape as <see cref="RhythmAssetRegistry"/>, keyed by
    /// <see cref="AssetTestRecord.Name"/>.
    /// </summary>
    public sealed class AssetTestingRegistry
    {
        private static readonly string DefaultStorageDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "AssetTesting");

        private const string FileName = "AssetTestingResults.json";

        /// <summary>The file the app-wide store reads and writes.</summary>
        public static string DefaultFilePath =>
            Serialization.ChrononScaleMigration.CurrentScalePath(Path.Combine(DefaultStorageDirectory, FileName));

        /// <summary>
        /// True when the store's file was saved under names this build no longer
        /// reads (Serialization.OlderSavedNames; his rule, 2026-11-20). Such a
        /// file is not read as if it were today's, so the store stands empty;
        /// and it is never written over, so no record reaches the disk until
        /// the file has been rewritten at his word.
        /// </summary>
        public bool HoldsOlderNames { get; private set; }

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        private static readonly object _lock = new();
        private static AssetTestingRegistry? _instance;

        /// <summary>The app-wide store at the default storage location.</summary>
        public static AssetTestingRegistry Instance
        {
            get
            {
                lock (_lock)
                    return _instance ??= new AssetTestingRegistry(DefaultStorageDirectory);
            }
        }

        private readonly string _filePath;
        private readonly string _formerFilePath;
        private readonly Dictionary<string, AssetTestRecord> _records = new(StringComparer.Ordinal);

        /// <summary>
        /// A store over an explicit storage directory (tests point this at a
        /// temporary directory; the app uses <see cref="Instance"/>).
        /// </summary>
        public AssetTestingRegistry(string storageDirectory)
        {
            // D458 third amendment: saves go to the file named for today's whole note;
            // the former file is read, rescaled, while that one does not exist yet.
            _formerFilePath = Path.Combine(storageDirectory, FileName);
            _filePath = Serialization.ChrononScaleMigration.CurrentScalePath(_formerFilePath);
            Load();
        }

        /// <summary>Raised after any add or delete, so the asset explorer can rebuild its lane.</summary>
        public event EventHandler? AssetsChanged;

        /// <summary>Every recorded result, newest first.</summary>
        public IReadOnlyList<AssetTestRecord> GetAll()
        {
            lock (_lock)
                return _records.Values
                    .OrderByDescending(r => r.RecordedUtc, StringComparer.Ordinal)
                    .ToList();
        }

        /// <summary>The record under this name, or null when there is none.</summary>
        public AssetTestRecord? Get(string name)
        {
            lock (_lock)
                return _records.TryGetValue(name, out var record) ? record : null;
        }

        /// <summary>
        /// Adds an audit result under <paramref name="preferredName"/>, appending
        /// " (2)", " (3)" … when that name is already taken, so no earlier result
        /// is ever overwritten. Returns the name actually used. <paramref name="agent"/>
        /// is a frozen copy of the agent that produced the result, stored with it so
        /// the record can be reloaded and the agent examined; null omits it.
        /// </summary>
        public string Add(string preferredName, LastCompositionSnapshot composition,
            CounterpointStyleAgentDto? agent = null,
            CounterpointStudioStateDto? studioState = null)
        {
            ArgumentNullException.ThrowIfNull(composition);
            if (string.IsNullOrWhiteSpace(preferredName))
                preferredName = "audit";

            string name;
            lock (_lock)
            {
                name = preferredName.Trim();
                int suffix = 2;
                while (_records.ContainsKey(name))
                    name = $"{preferredName.Trim()} ({suffix++})";

                _records[name] = new AssetTestRecord(
                    name, DateTimeOffset.Now.ToString("O"), composition, agent, studioState);
                Save();
            }

            RaiseAssetsChanged();
            return name;
        }

        /// <summary>Deletes the record under the given name, and the companion
        /// .zycomp file it points at, if any (C50 fourth amendment — the file
        /// belongs to the record and has no other owner). True when the record
        /// existed.</summary>
        public bool Delete(string name)
        {
            bool removed;
            string? companionPath = null;
            lock (_lock)
            {
                if (_records.TryGetValue(name, out var record))
                    companionPath = record.Composition.CompositionFilePath;
                removed = _records.Remove(name);
                if (removed) Save();
            }

            if (removed)
            {
                AuditCompositionFileStore.Instance.Delete(companionPath);
                RaiseAssetsChanged();
            }
            return removed;
        }

        private void RaiseAssetsChanged()
        {
            try
            {
                AssetsChanged?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // UI subscribers must not be able to break store operations.
            }
        }

        private void Load()
        {
            try
            {
                string? readPath = Serialization.ChrononScaleMigration.PathToRead(_formerFilePath, out bool rescale);
                if (readPath is null) return;
                string json = File.ReadAllText(readPath);
                if (Serialization.OlderSavedNames.Holds(json))
                {
                    // Saved under names this build no longer reads: not read as
                    // today's. Where it is the very file a save would replace, no
                    // save reaches the disk until it is rewritten.
                    HoldsOlderNames = string.Equals(readPath, _filePath, StringComparison.OrdinalIgnoreCase);
                    TraceLogger.LogInspectorEvent("AssetTesting",
                        $"The audit records ({Path.GetFileName(readPath)}) were saved under older names and were not read"
                        + (HoldsOlderNames ? "; nothing is saved to that file until it is rewritten (the box at the program's start offers that)." : "."));
                    return;
                }
                var loaded = JsonSerializer.Deserialize<List<AssetTestRecord>>(json, SerializerOptions);
                if (loaded is null) return;
                foreach (var record in loaded)
                    if (!string.IsNullOrWhiteSpace(record.Name))
                        _records[record.Name] = rescale ? Serialization.ChrononScaleMigration.Rescale(record) : record;
                if (rescale)
                {
                    Save();
                    TraceLogger.LogInspectorEvent("Chronons",
                        $"Asset testing results rescaled to the 2026-11-06 whole note: {_records.Count} record(s), saved as {Path.GetFileName(_filePath)}.");
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Asset testing results could not be read ({ex.Message}).");
            }
        }

        private void Save()
        {
            if (HoldsOlderNames)
            {
                // The file on disk holds records this build did not read: writing
                // now would lose them.
                TraceLogger.LogInspectorEvent("AssetTesting",
                    "Not saved: the audit records on disk were saved under older names and have not been rewritten.");
                return;
            }
            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(_filePath,
                    JsonSerializer.Serialize(_records.Values.ToList(), SerializerOptions));
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("AssetTesting",
                    $"Asset testing results could not be written ({ex.Message}).");
            }
        }
    }
}
