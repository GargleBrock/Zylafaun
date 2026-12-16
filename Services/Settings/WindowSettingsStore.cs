using System;
using System.IO;
using System.Text.Json;

namespace Zylafaun.Services.Settings
{
    public sealed class WindowSettingsStore
    {
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true
        };

        public string SettingsPath { get; }

        public WindowSettingsStore(string? settingsPath = null)
        {
            SettingsPath = settingsPath ?? GetDefaultSettingsPath();
        }

        public WindowSettings Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return new WindowSettings();

                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<WindowSettings>(json, _jsonOptions) ?? new WindowSettings();
            }
            catch
            {
                return new WindowSettings();
            }
        }

        public void Save(WindowSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath) ?? ".");
            var json = JsonSerializer.Serialize(settings, _jsonOptions);
            File.WriteAllText(SettingsPath, json);
        }

        private static string GetDefaultSettingsPath()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zylafaun");
            return Path.Combine(dir, "window.json");
        }
    }
}
