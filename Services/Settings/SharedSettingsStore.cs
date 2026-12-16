using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Settings
{
    public sealed class SharedSettingsStore
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals
        };

        public string SettingsPath { get; }

        public SharedSettingsStore(string? settingsPath = null)
        {
            SettingsPath = settingsPath ?? GetDefaultSettingsPath();
        }

        public SharedSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return new SharedSettings();

                var json = File.ReadAllText(SettingsPath);
                var settings = JsonSerializer.Deserialize<SharedSettings>(json, _jsonOptions) ?? new SharedSettings();
                // D458 third amendment: the chant rest-length default is saved under a new
                // name in today's whole note; a file holding only the former value has it
                // rescaled here, and the former value is kept as read for older builds.
                if (settings.ChantRestLengthDefault is null && settings.FormerChantRestLengthDefault is { } former)
                    settings.ChantRestLengthDefault = Serialization.ChrononScaleMigration.Rescale(former);
                return settings;
            }
            catch
            {
                return new SharedSettings();
            }
        }

        public void Save(SharedSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath) ?? ".");
            var json = JsonSerializer.Serialize(settings, _jsonOptions);
            File.WriteAllText(SettingsPath, json);
        }

        private static string GetDefaultSettingsPath()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zylafaun");
            return Path.Combine(dir, "settings.json");
        }
    }
}
