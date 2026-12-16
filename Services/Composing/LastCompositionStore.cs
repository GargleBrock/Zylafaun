using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Composing
{
    /// <summary>One note of a retained voice, in absolute chronons.</summary>
    public sealed record RetainedVoiceEvent(long Start, long Length, int Pitch);

    /// <summary>One voice of the retained composition, in performance order.</summary>
    public sealed record RetainedVoice(string Name, IReadOnlyList<RetainedVoiceEvent> Events);

    /// <summary>
    /// The retained Compose result: enough to read the piece back note-for-note
    /// (voices in absolute chronons) plus the provenance that identifies it
    /// (agent, seed, cantus firmus, judge, textures).
    /// <para><paramref name="CompositionFilePath"/> (C50 fourth amendment,
    /// 2026-08-17): the full path of the companion .zycomp file the Audit wrote
    /// alongside this snapshot — the file carries what these bare voices cannot
    /// (per-note annotation records, roles, provenance, the theme table, the
    /// frozen cantus source, the derived tension tags), and reloading the
    /// snapshot prefers it. Null in every snapshot written before the
    /// amendment, and when the companion write failed; such a snapshot reloads
    /// from its voices exactly as before.</para>
    /// </summary>
    public sealed record LastCompositionSnapshot(
        string ComposedAt,
        string AgentName,
        long Seed,
        string? CantusFirmusName,
        bool CantusFirmusCommissioned,
        string DissonanceMethodId,
        // Ruling C149 (2026-11-20): the interval table the agent's dissonance
        // method read.
        string IntervalTableId,
        IReadOnlyList<string> TextureKeys,
        string DeployMessage,
        IReadOnlyList<RetainedVoice> Voices,
        string? CompositionFilePath = null);

    /// <summary>
    /// Retains the MOST RECENT composed piece across app restarts (user ruling
    /// 2026-07-11): a Compose result is kept the moment it is generated and
    /// discarded when the next result supersedes it — the next composition
    /// replaces the snapshot, and creating any new melody asset deletes it
    /// (<see cref="MelodyAssetManager.Register"/> calls <see cref="Discard"/>).
    /// One slot, not a library: this is "the last thing that was made", so an
    /// audition is never lost with the window, nothing more.
    /// </summary>
    public sealed class LastCompositionStore
    {
        private static readonly string DefaultStorageDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun");

        private const string FileName = "LastComposition.json";

        /// <summary>The file the app-wide store reads and writes.</summary>
        public static string DefaultFilePath =>
            Serialization.ChrononScaleMigration.CurrentScalePath(Path.Combine(DefaultStorageDirectory, FileName));

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        private static readonly object _instanceLock = new();
        private static LastCompositionStore? _instance;

        /// <summary>The app-wide store at the default storage location.</summary>
        public static LastCompositionStore Instance
        {
            get
            {
                lock (_instanceLock)
                    return _instance ??= new LastCompositionStore(DefaultStorageDirectory);
            }
        }

        private readonly string _filePath;

        /// <summary>The file counted in the former whole note (D458 third amendment), read
        /// only while today's file does not exist yet.</summary>
        private readonly string _formerFilePath;

        /// <summary>
        /// A store over an explicit storage directory (tests point this at a
        /// temporary directory; the app uses <see cref="Instance"/>).
        /// </summary>
        public LastCompositionStore(string storageDirectory)
        {
            _formerFilePath = Path.Combine(storageDirectory, FileName);
            _filePath = Serialization.ChrononScaleMigration.CurrentScalePath(_formerFilePath);
        }

        /// <summary>Retain <paramref name="snapshot"/>, replacing any earlier
        /// retained composition. Best effort: a failure is logged and never
        /// blocks the compose.</summary>
        public void Save(LastCompositionSnapshot snapshot)
        {
            if (snapshot is null) throw new ArgumentNullException(nameof(snapshot));
            try
            {
                var directory = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(_filePath, JsonSerializer.Serialize(snapshot, SerializerOptions));
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Composition retained ({FileName}): '{snapshot.AgentName}', seed {snapshot.Seed}, "
                    + $"{snapshot.Voices.Count} voice(s).");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Composition could not be retained ({ex.Message}).");
            }
        }

        /// <summary>The retained composition, or null when none exists (no
        /// file, or an unreadable one).</summary>
        public LastCompositionSnapshot? Load()
        {
            try
            {
                string? readPath = Serialization.ChrononScaleMigration.PathToRead(_formerFilePath, out bool rescale);
                if (readPath is null) return null;
                string json = File.ReadAllText(readPath);
                // Saved under names this build no longer reads (his rule,
                // 2026-11-20): not read as today's. The next composition kept
                // replaces it, as it replaces any other.
                if (Serialization.OlderSavedNames.Holds(json)) return null;
                var snapshot = JsonSerializer.Deserialize<LastCompositionSnapshot>(json, SerializerOptions);
                return rescale && snapshot is not null
                    ? Serialization.ChrononScaleMigration.Rescale(snapshot)
                    : snapshot;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Deletes the retained composition, if any. Called when a new
        /// asset supersedes it. <paramref name="supersededBy"/> names the new
        /// thing for the Inspector line; silent when nothing was retained.</summary>
        public void Discard(string supersededBy)
        {
            try
            {
                // Both files: the former one would otherwise be read again once today's is gone.
                bool any = false;
                foreach (var path in new[] { _filePath, _formerFilePath })
                    if (File.Exists(path)) { File.Delete(path); any = true; }
                if (!any) return;
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Retained composition discarded — superseded by {supersededBy}.");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("CounterpointAgents",
                    $"Retained composition could not be discarded ({ex.Message}).");
            }
        }
    }
}
