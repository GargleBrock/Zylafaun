using System;
using System.IO;
using Zylafaun.Services.Settings;

namespace Zylafaun.Services.Playback
{
    public sealed class PlaybackEngine : IDisposable
    {
        private readonly SharedSettingsStore _settingsStore;

        public PlaybackEngine(SharedSettingsStore? settingsStore = null)
        {
            _settingsStore = settingsStore ?? new SharedSettingsStore();
            Player = new SoundfontPlayer();
        }

        public SoundfontPlayer Player { get; }

        public SharedSettings CurrentSettings { get; private set; } = new();

        public bool TryApplySettings()
        {
            CurrentSettings = _settingsStore.Load();

            var stopSet = ResolveStopSet();
            if (stopSet == null || stopSet.IsEmpty)
                return false;

            if (!Player.Initialize(stopSet))
                return false;

            Player.SetProgram(0, CurrentSettings.DefaultProgram);
            return true;
        }

        /// <summary>
        /// The stops the settings describe. When that comes back empty — every stop
        /// off, or every stop's file missing — the old behavior stands in: find any
        /// .sf2 near the application and sound that one alone, recording it as the
        /// default path so later sessions start from it.
        ///
        /// <para>The discovered path is written to
        /// <see cref="SharedSettings.DefaultSoundfontPath"/> ONLY on this fallback
        /// route. Writing it from a resolved stop set would be wrong: that field is
        /// the 8' stop's own file, so saving (say) the 4's path into it while the 8'
        /// was switched off would silently repoint the 8' at the 4' file.</para>
        /// </summary>
        private SoundfontStopSet? ResolveStopSet()
        {
            var fromSettings = SoundfontStopSet.FromSharedSettings(CurrentSettings);
            if (!fromSettings.IsEmpty)
                return fromSettings;

            var path = ResolveUsableSoundfontPath();
            if (string.IsNullOrWhiteSpace(path))
                return null;

            if (!string.Equals(CurrentSettings.DefaultSoundfontPath, path, StringComparison.OrdinalIgnoreCase))
            {
                CurrentSettings.DefaultSoundfontPath = path;
                _settingsStore.Save(CurrentSettings);
            }

            return SoundfontStopSet.Single(path);
        }

        public IMelodyPlayer GetMelodyPlayer()
        {
            CurrentSettings = _settingsStore.Load();
            EnsureSoundfontInitializedIfPossible();
            return new SoundfontMelodyPlayer(Player);
        }

        private void EnsureSoundfontInitializedIfPossible()
        {
            if (Player.IsInitialized)
                return;

            var stopSet = ResolveStopSet();
            if (stopSet == null || stopSet.IsEmpty)
                return;

            if (Player.Initialize(stopSet))
                Player.SetProgram(0, CurrentSettings.DefaultProgram);
        }

        private string? ResolveUsableSoundfontPath()
        {
            var configuredPath = CurrentSettings.DefaultSoundfontPath;
            if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
                return configuredPath;

            foreach (var dir in EnumerateCandidateSoundfontDirectories())
            {
                if (!Directory.Exists(dir))
                    continue;

                try
                {
                    var sf2 = Directory.EnumerateFiles(dir, "*.sf2", SearchOption.TopDirectoryOnly)
                        .FirstOrDefault();
                    if (!string.IsNullOrWhiteSpace(sf2))
                        return sf2;
                }
                catch
                {
                    // Ignore inaccessible directories and continue fallback search.
                }
            }

            return null;
        }

        private static IEnumerable<string> EnumerateCandidateSoundfontDirectories()
        {
            // Runtime output folder candidates.
            var baseDir = AppContext.BaseDirectory;
            yield return Path.Combine(baseDir, "SoundFonts");

            // Walk up a few levels to support dev-run scenarios where assets are in project root.
            var cursor = new DirectoryInfo(baseDir);
            for (int i = 0; i < 6 && cursor != null; i++)
            {
                yield return Path.Combine(cursor.FullName, "SoundFonts");
                cursor = cursor.Parent;
            }

            // Current working directory fallback.
            yield return Path.Combine(Environment.CurrentDirectory, "SoundFonts");
        }

        public void Dispose()
        {
            Player.Dispose();
        }
    }
}
