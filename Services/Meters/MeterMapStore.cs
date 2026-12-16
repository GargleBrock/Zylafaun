using System.IO;
using System.Text.Json;
using System.Collections.ObjectModel;
using Zylafaun.Models;

namespace Zylafaun.Services.Meters
{
    /// <summary>
    /// Manages persistent storage and retrieval of meter accent maps.
    /// Similar architecture to ChannelSetStore - stores as JSON files in AppData.
    /// </summary>
    public sealed class MeterMapStore
    {
        private readonly string _storageDirectory;
        private readonly ObservableCollection<MeterMapDefinition> _loadedMaps = new();
        private readonly object _lock = new();

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public IReadOnlyCollection<MeterMapDefinition> LoadedMaps => _loadedMaps;

        public MeterMapStore(string? customDirectory = null)
        {
            _storageDirectory = customDirectory ?? GetDefaultStorageDirectory();
            Directory.CreateDirectory(_storageDirectory);
            LoadAllMaps();
        }

        private static string GetDefaultStorageDirectory()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, "Zylafaun", "MeterMaps");
        }

        /// <summary>
        /// Saves a meter map to persistent storage.
        /// </summary>
        public void SaveMap(MeterMapDefinition map)
        {
            lock (_lock)
            {
                string fileName = SanitizeFileName(map.Name) + ".json";
                string filePath = Path.Combine(_storageDirectory, fileName);

                string json = JsonSerializer.Serialize(map, SerializerOptions);
                File.WriteAllText(filePath, json);

                // Update in-memory collection
                var existing = _loadedMaps.FirstOrDefault(m => m.Id == map.Id);
                if (existing != null)
                {
                    _loadedMaps.Remove(existing);
                }
                _loadedMaps.Add(map);
            }
        }

        /// <summary>
        /// Loads a meter map by ID.
        /// </summary>
        public MeterMapDefinition? LoadMap(string id)
        {
            lock (_lock)
            {
                return _loadedMaps.FirstOrDefault(m => m.Id == id);
            }
        }

        /// <summary>
        /// Loads a meter map by name.
        /// </summary>
        public MeterMapDefinition? LoadMapByName(string name)
        {
            lock (_lock)
            {
                return _loadedMaps.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Loads all meter maps matching a specific time signature.
        /// </summary>
        public IEnumerable<MeterMapDefinition> LoadMapsForSignature(TimeSignature signature)
        {
            lock (_lock)
            {
                return _loadedMaps
                    .Where(m => m.Signature.BeatsPerMeasure == signature.BeatsPerMeasure 
                             && m.Signature.BeatUnit == signature.BeatUnit)
                    .ToList();
            }
        }

        /// <summary>
        /// Deletes a meter map from storage.
        /// </summary>
        public bool DeleteMap(string id)
        {
            lock (_lock)
            {
                var map = _loadedMaps.FirstOrDefault(m => m.Id == id);
                if (map == null) return false;

                string fileName = SanitizeFileName(map.Name) + ".json";
                string filePath = Path.Combine(_storageDirectory, fileName);

                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }

                _loadedMaps.Remove(map);
                return true;
            }
        }

        /// <summary>
        /// Deletes all persisted meter maps and clears the in-memory collection.
        /// </summary>
        public void ClearAllMaps()
        {
            lock (_lock)
            {
                if (Directory.Exists(_storageDirectory))
                {
                    foreach (string filePath in Directory.GetFiles(_storageDirectory, "*.json"))
                    {
                        try
                        {
                            File.Delete(filePath);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"Failed to delete meter map file {filePath}: {ex.Message}");
                        }
                    }
                }

                _loadedMaps.Clear();
            }
        }

        /// <summary>
        /// Loads all meter maps from the storage directory.
        /// </summary>
        private void LoadAllMaps()
        {
            lock (_lock)
            {
                _loadedMaps.Clear();

                if (!Directory.Exists(_storageDirectory))
                    return;

                foreach (string filePath in Directory.GetFiles(_storageDirectory, "*.json"))
                {
                    try
                    {
                        string json = File.ReadAllText(filePath);
                        var map = JsonSerializer.Deserialize<MeterMapDefinition>(json, SerializerOptions);
                        if (map != null)
                        {
                            _loadedMaps.Add(map);
                        }
                    }
                    catch (Exception ex)
                    {
                        // Log error but continue loading other maps
                        System.Diagnostics.Debug.WriteLine($"Failed to load meter map from {filePath}: {ex.Message}");
                    }
                }
            }
        }

        /// <summary>
        /// Refreshes the in-memory collection from disk.
        /// </summary>
        public void Refresh()
        {
            LoadAllMaps();
        }

        /// <summary>
        /// Sanitizes a file name by removing invalid characters.
        /// </summary>
        private static string SanitizeFileName(string fileName)
        {
            char[] invalidChars = Path.GetInvalidFileNameChars();
            string sanitized = new string(fileName.Select(c => invalidChars.Contains(c) ? '_' : c).ToArray());
            return sanitized;
        }

        /// <summary>
        /// Gets the full file path for a meter map.
        /// </summary>
        public string GetMapFilePath(string name)
        {
            string fileName = SanitizeFileName(name) + ".json";
            return Path.Combine(_storageDirectory, fileName);
        }

        /// <summary>
        /// Checks if a meter map with the given name already exists.
        /// </summary>
        public bool MapExists(string name)
        {
            lock (_lock)
            {
                return _loadedMaps.Any(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            }
        }

        /// <summary>
        /// Generates a unique name by appending a number if the base name already exists.
        /// </summary>
        public string GenerateUniqueName(string baseName)
        {
            lock (_lock)
            {
                if (!MapExists(baseName))
                    return baseName;

                int counter = 1;
                string uniqueName;
                do
                {
                    uniqueName = $"{baseName}_{counter}";
                    counter++;
                } while (MapExists(uniqueName));

                return uniqueName;
            }
        }
    }
}
