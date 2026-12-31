using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;

namespace Zylafaun.Services.Settings
{
    /// <summary>
    /// Reads and writes settings.json, which every copy of the program shares.
    /// <para>Ruling D619 (2026-12-31, "Settings in the Inspector should be remembered from run to
    /// run"): <see cref="Save"/> writes only what was changed since <see cref="Load"/>. A window
    /// that has held its settings for an hour, or a copy built before a setting existed, then
    /// leaves every other setting in the file as it stands.</para>
    /// </summary>
    public sealed class SharedSettingsStore
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
        };

        /// <summary>How long a save waits for another copy's save, and a read for a file in use.</summary>
        private const int WaitMs = 2000;

        /// <summary>How long a file that holds no settings is read again: a copy built before D619
        /// may be in the middle of writing it.</summary>
        private const int HalfWrittenMs = 200;

        /// <summary>A file of a test's own, never the user's.</summary>
        internal static string? PathOverride;

        public string SettingsPath { get; }

        public SharedSettingsStore(string? settingsPath = null)
        {
            SettingsPath = settingsPath ?? PathOverride ?? GetDefaultSettingsPath();
        }

        public SharedSettings Load()
        {
            SharedSettings settings;
            try
            {
                settings = ReadFile()?.Deserialize<SharedSettings>(_jsonOptions) ?? new SharedSettings();
            }
            catch
            {
                settings = new SharedSettings();
            }
            settings.AsLoaded = AsJson(settings);
            // D458 third amendment: the chant rest-length default is saved under a new
            // name in today's whole note; a file holding only the former value has it
            // rescaled here, and the former value is kept as read for older builds.
            if (settings.ChantRestLengthDefault is null && settings.FormerChantRestLengthDefault is { } former)
                settings.ChantRestLengthDefault = Serialization.ChrononScaleMigration.Rescale(former);
            return settings;
        }

        /// <summary>
        /// Writes the settings changed since they were loaded into the file as it stands now.
        /// Settings that were not loaded from a file are written whole.
        /// </summary>
        public void Save(SharedSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath) ?? ".");
            JsonObject now = AsJson(settings);

            using var oneAtATime = new Mutex(false, "Zylafaun-settings-" + StableName(SettingsPath));
            bool mine = false;
            try
            {
                try { mine = oneAtATime.WaitOne(WaitMs); }
                catch (AbandonedMutexException) { mine = true; }   // the copy that held it has ended

                JsonObject file;
                try
                {
                    file = ReadFile() ?? new JsonObject();
                }
                catch (JsonException)
                {
                    // Not settings any more: kept beside, never written over.
                    File.Copy(SettingsPath, SettingsPath + ".unreadable", overwrite: true);
                    file = new JsonObject();
                }

                foreach (var (name, value) in now)
                    if (settings.AsLoaded is not { } loaded || !file.ContainsKey(name)
                        || !JsonNode.DeepEquals(value, loaded[name]))
                        file[name] = value?.DeepClone();

                // Written beside and moved into place, so no copy ever reads half a file.
                string next = $"{SettingsPath}.{Environment.ProcessId}.{Environment.CurrentManagedThreadId}.next";
                File.WriteAllText(next, file.ToJsonString(_jsonOptions));
                Retry(() => { File.Move(next, SettingsPath, overwrite: true); return true; });
                settings.AsLoaded = now;
            }
            finally
            {
                if (mine) oneAtATime.ReleaseMutex();
            }
        }

        /// <summary>The file's settings; null when there is no file.</summary>
        private JsonObject? ReadFile() => Retry(() =>
        {
            try
            {
                return JsonNode.Parse(File.ReadAllText(SettingsPath)) as JsonObject
                    ?? throw new JsonException("The settings file does not hold settings.");
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        });

        private static JsonObject AsJson(SharedSettings settings) =>
            JsonSerializer.SerializeToNode(settings, _jsonOptions)!.AsObject();

        /// <summary>Tries again for a moment while another program has the file open or is writing it.</summary>
        private static T Retry<T>(Func<T> act)
        {
            for (int waited = 0; ; waited += 20)
            {
                try { return act(); }
                catch (Exception ex) when (waited < WaitMs && ex is IOException or UnauthorizedAccessException) { }
                catch (JsonException) when (waited < HalfWrittenMs) { }
                Thread.Sleep(20);
            }
        }

        /// <summary>The path as a name a mutex can have, the same in every copy.</summary>
        private static string StableName(string path) =>
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())))[..16];

        private static string GetDefaultSettingsPath()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zylafaun");
            return Path.Combine(dir, "settings.json");
        }
    }
}
