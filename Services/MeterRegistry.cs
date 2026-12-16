using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Models;

namespace Zylafaun.Services
{
    /// <summary>
    /// Manages system-wide meter resources (time signatures with meter maps).
    /// Persists to user-local storage for retrieval across sessions.
    /// </summary>
    public class MeterRegistry
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun",
            "Meters"
        );

        private static readonly string MetersFileName = "SystemMeters.json";
        private static readonly string MetersFilePath = Path.Combine(StoragePath, MetersFileName);

        // Changed: Use meter.Id (GUID) as key instead of time signature string
        private readonly Dictionary<string, ZyMeter> _meters = new();
        private static readonly object _lock = new();
        
        // Singleton instance
        private static MeterRegistry? _instance;
        
        /// <summary>
        /// Gets the singleton instance of the MeterRegistry.
        /// </summary>
        public static MeterRegistry Instance
        {
            get
            {
                lock (_lock)
                {
                    if (_instance == null)
                    {
                        _instance = new MeterRegistry();
                    }
                    return _instance;
                }
            }
        }

        private MeterRegistry()
        {
            EnsureStorageDirectory();
            LoadMeters();
            SaveMeters();
            // Don't create default meters - only show user-created meters
        }

        /// <summary>
        /// Gets a meter by its unique Id.
        /// </summary>
        public ZyMeter? GetMeter(string id)
        {
            lock (_lock)
            {
                return _meters.TryGetValue(id, out var meter) ? meter : null;
            }
        }
        
        /// <summary>
        /// Gets all meters matching a specific time signature.
        /// </summary>
        public IReadOnlyList<ZyMeter> GetMetersBySignature(int numerator, int denominator)
        {
            lock (_lock)
            {
                return _meters.Values
                    .Where(m => m.Signature.Numerator == numerator && m.Signature.Denominator == denominator)
                    .ToList();
            }
        }

        /// <summary>
        /// Gets a meter by time signature, or creates a default one if not found.
        /// </summary>
        public ZyMeter GetOrCreateMeter(int numerator, int denominator)
        {
            lock (_lock)
            {
                // Find first meter matching this signature
                var existing = _meters.Values
                    .FirstOrDefault(m => m.Signature.Numerator == numerator && m.Signature.Denominator == denominator);
                
                if (existing != null)
                    return existing;

                // Create default meter with no accents
                var signature = new TimeSignature(numerator, denominator);
                var meter = new ZyMeter(signature);
                _meters[meter.Id] = meter;
                SaveMeters();
                return meter;
            }
        }

        private static string? TryExtractGroupingFromLabel(string? label)
        {
            if (string.IsNullOrWhiteSpace(label))
                return null;

            int underscoreIndex = label.IndexOf('_');
            if (underscoreIndex < 0 || underscoreIndex >= label.Length - 1)
                return null;

            var groupingPart = label[(underscoreIndex + 1)..].Trim();

            if (groupingPart.Equals("Standard", StringComparison.OrdinalIgnoreCase) ||
                groupingPart.Equals("Compound", StringComparison.OrdinalIgnoreCase) ||
                groupingPart.Equals("Irregular", StringComparison.OrdinalIgnoreCase))
                return null;

            // Convert "2plus3" -> "2+3".
            var grouping = groupingPart.Replace("plus", "+", StringComparison.OrdinalIgnoreCase);

            // Basic validation: must be N+N(+N...)
            var parts = grouping.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length < 2) return null;

            var nums = new List<int>(parts.Length);
            foreach (var p in parts)
            {
                if (!int.TryParse(p, out var n) || n <= 0)
                    return null;
                nums.Add(n);
            }

            return string.Join('+', nums);
        }

        private static string? TryInferGroupingFromBeatLevelAccents(TimeSignature sig, BeatMap beatMap)
        {
            // Only attempt inference for irregular-like signatures where beat-level accents exist.
            // This is intentionally conservative to avoid mislabeling arbitrary custom meters.
            if (sig.Numerator <= 0)
                return null;

            var accents = beatMap.GetAccents(1);
            if (accents == null || accents.Length != sig.Numerator)
                return null;

            // Treat any beat with >= 0.9 as a group start.
            var starts = new List<int>();
            for (int i = 0; i < accents.Length; i++)
            {
                if (accents[i] >= 0.9)
                    starts.Add(i);
            }

            if (starts.Count < 2)
                return null;

            // Convert start indices into group sizes.
            starts.Sort();
            if (starts[0] != 0)
            {
                // If the first beat isn't marked as a start, treat beat 1 as the start.
                starts.Insert(0, 0);
            }

            var groups = new List<int>();
            for (int i = 0; i < starts.Count; i++)
            {
                int start = starts[i];
                int end = (i + 1 < starts.Count) ? starts[i + 1] : sig.Numerator;
                int size = end - start;
                if (size <= 0) return null;
                groups.Add(size);
            }

            if (groups.Sum() != sig.Numerator)
                return null;

            // Reject degenerate "all 1s".
            if (groups.All(g => g == 1))
                return null;

            return string.Join('+', groups);
        }

        private static string CanonicalKey(TimeSignature sig, string? label, BeatMap? beatMap = null)
        {
            var grouping = TryExtractGroupingFromLabel(label);

            if (grouping == null && beatMap != null)
                grouping = TryInferGroupingFromBeatLevelAccents(sig, beatMap);

            // Use grouping when available; otherwise fall back to normalized label.
            // This keeps simple/compound meters stable while keeping irregular groupings distinct.
            var normalizedLabel = (label ?? string.Empty).Trim().ToLowerInvariant();
            var suffix = grouping != null ? $"g:{grouping}" : $"l:{normalizedLabel}";
            return $"{sig.Numerator}/{sig.Denominator}|{suffix}";
        }

        /// <summary>
        /// Registers or updates a meter in the registry.
        /// If a meter already exists with the same canonical key (signature + grouping/label), returns the existing meter Id.
        /// </summary>
        public string RegisterMeter(ZyMeter meter)
        {
            if (meter?.Signature == null)
                throw new ArgumentNullException(nameof(meter));

            string effectiveId;

            lock (_lock)
            {
                // If editing an existing meter (by Id), just update it.
                if (_meters.ContainsKey(meter.Id))
                {
                    effectiveId = meter.Id;
                }
                else
                {
                    var incomingKey = CanonicalKey(meter.Signature, meter.Label, meter.BeatMap);

                    // Creating a new meter: if duplicate exists by canonical key, reuse existing.
                    var existing = _meters.Values.FirstOrDefault(m =>
                        CanonicalKey(m.Signature, m.Label, m.BeatMap) == incomingKey);

                    if (existing != null)
                    {
                        effectiveId = existing.Id;
                        return effectiveId;
                    }

                    effectiveId = meter.Id;
                }

                _meters[effectiveId] = meter;
                int accentMapCount = meter.BeatMap.AccentsBySubdivision.Count;
                System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Registering meter: Id={effectiveId}, Signature={meter.Signature}, Label={meter.Label ?? "(none)"}, Accent maps: {accentMapCount}, Total meters: {_meters.Count}");

                if (accentMapCount == 0)
                {
                    System.Diagnostics.Debug.WriteLine($"  WARNING: Meter {effectiveId} has no accent data!");
                }

                SaveMeters();
            }

            RaiseMetersChanged();
            return effectiveId;
        }

        /// <summary>
        /// Deletes a meter from the registry.
        /// </summary>
        public void DeleteMeter(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                throw new ArgumentException("Id cannot be null or empty", nameof(id));

            bool removed;
            lock (_lock)
            {
                removed = _meters.Remove(id);
                if (removed)
                {
                    System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Deleted meter: {id}, Total meters: {_meters.Count}");
                    SaveMeters();
                }
            }

            if (removed)
            {
                RaiseMetersChanged();
            }
        }

        /// <summary>
        /// Gets all registered meters.
        /// </summary>
        public IReadOnlyList<ZyMeter> GetAllMeters()
        {
            lock (_lock)
            {
                return _meters.Values.ToList();
            }
        }

        /// <summary>
        /// Gets the default meter for resource mode (4/4 with no accents).
        /// </summary>
        public ZyMeter GetDefaultResourceMeter()
        {
            return GetOrCreateMeter(4, 4);
        }

        /// <summary>
        /// Clears all persisted system meters and removes them from the in-memory registry.
        /// </summary>
        public void ClearAllMeters()
        {
            lock (_lock)
            {
                _meters.Clear();

                try
                {
                    if (File.Exists(MetersFilePath))
                    {
                        File.Delete(MetersFilePath);
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Failed to delete meters file: {ex.Message}");
                }
            }

            RaiseMetersChanged();
        }

        private void EnsureStorageDirectory()
        {
            if (!Directory.Exists(StoragePath))
            {
                Directory.CreateDirectory(StoragePath);
            }
        }

        private void LoadMeters()
        {
            lock (_lock)
            {
                if (!File.Exists(MetersFilePath))
                {
                    System.Diagnostics.Debug.WriteLine($"[MeterRegistry] No meters file found at: {MetersFilePath}");
                    return;
                }

                try
                {
                    string json = File.ReadAllText(MetersFilePath);
                    System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Loading meters from: {MetersFilePath}");
                    var dto = JsonSerializer.Deserialize<MeterRegistryDto>(json);

                    if (dto?.Meters != null)
                    {
                        _meters.Clear();

                        // Prevent duplicates from older files: keep the first meter per canonical key.
                        var seen = new HashSet<string>(StringComparer.Ordinal);

                        foreach (var meterDto in dto.Meters)
                        {
                            try
                            {
                                var signature = new TimeSignature(meterDto.Numerator, meterDto.Denominator);
                                var beatMap = new BeatMap(signature);

                                // Restore accent map if present
                                if (meterDto.AccentMaps != null)
                                {
                                    foreach (var subdivision in meterDto.AccentMaps)
                                    {
                                        if (subdivision.Value != null && subdivision.Value.Length > 0)
                                        {
                                            beatMap.SetAccents(subdivision.Key, subdivision.Value);
                                        }
                                    }
                                }

                                var key = CanonicalKey(signature, meterDto.Label, beatMap);
                                if (!seen.Add(key))
                                {
                                    // Skip duplicates
                                    continue;
                                }

                                // Restore Id and Label from DTO
                                var meter = new ZyMeter(signature, beatMap, meterDto.Id, meterDto.Label);
                                _meters[meter.Id] = meter;
                            }
                            catch
                            {
                                // Skip invalid meters
                            }
                        }

                        System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Loaded {_meters.Count} meters (deduplicated)");
                    }
                }
                catch (Exception ex)
                {
                    // If loading fails, start fresh with defaults
                    System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Failed to load meters: {ex.Message}");
                }
            }
        }

        private void SaveMeters()
        {
            lock (_lock)
            {
                try
                {
                    // Only save meters that have accent data (user-created meters)
                    var metersToSave = _meters.Values
                        .Where(m => m.BeatMap.AccentsBySubdivision.Count > 0)
                        .ToList();
                    
                    var dto = new MeterRegistryDto
                    {
                        Meters = metersToSave.Select(m => new MeterDto
                        {
                            Id = m.Id,
                            Label = m.Label,
                            Numerator = m.Signature.Numerator,
                            Denominator = m.Signature.Denominator,
                            AccentMaps = m.BeatMap.AccentsBySubdivision.ToDictionary(
                                kvp => kvp.Key,
                                kvp => kvp.Value)
                        }).ToList()
                    };

                    var options = new JsonSerializerOptions
                    {
                        WriteIndented = true,
                        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                    };

                    string json = JsonSerializer.Serialize(dto, options);
                    File.WriteAllText(MetersFilePath, json);
                    System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Saved {dto.Meters.Count} meters with accent data to: {MetersFilePath}");
                    
                    // Debug: log each saved meter
                    foreach (var m in metersToSave)
                    {
                        int accentMapCount = m.BeatMap.AccentsBySubdivision.Count;
                        System.Diagnostics.Debug.WriteLine($"  - {m.Signature} (Id={m.Id}, Label={m.Label ?? "(none)"}): {accentMapCount} subdivision level(s)");
                    }
                }
                catch (Exception ex)
                {
                    // Ignore save errors - meters will be recreated on next load
                    System.Diagnostics.Debug.WriteLine($"[MeterRegistry] Failed to save meters: {ex.Message}");
                }
            }
        }

        private void RaiseMetersChanged()
        {
            try
            {
                MetersChanged?.Invoke(this, EventArgs.Empty);
            }
            catch
            {
                // UI subscribers should not be able to break registry operations
            }
        }

        public event EventHandler? MetersChanged;

        /// <summary>
        /// One meter as text, in the store's own form on one line: what an attribute
        /// holding a copy of the meter carries as its atom's value (D252 seventeenth
        /// amendment).
        /// </summary>
        internal static string WriteOne(ZyMeter meter)
        {
            ArgumentNullException.ThrowIfNull(meter);
            return JsonSerializer.Serialize(new MeterDto
            {
                Id = meter.Id,
                Label = meter.Label,
                Numerator = meter.Signature.Numerator,
                Denominator = meter.Signature.Denominator,
                AccentMaps = meter.BeatMap.AccentsBySubdivision.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            }, new JsonSerializerOptions { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull });
        }

        /// <summary>The meter <see cref="WriteOne"/> wrote, or null when the text is not a meter's.</summary>
        internal static ZyMeter? ReadOne(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            try
            {
                if (JsonSerializer.Deserialize<MeterDto>(text) is not { } dto || dto.Numerator <= 0 || dto.Denominator <= 0)
                    return null;
                var signature = new TimeSignature(dto.Numerator, dto.Denominator);
                var beatMap = new BeatMap(signature);
                foreach (var subdivision in dto.AccentMaps ?? new Dictionary<int, double[]>())
                    if (subdivision.Value is { Length: > 0 })
                        beatMap.SetAccents(subdivision.Key, subdivision.Value);
                return new ZyMeter(signature, beatMap, dto.Id, dto.Label);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        #region DTOs for Serialization

        private class MeterRegistryDto
        {
            public List<MeterDto> Meters { get; set; } = new();
        }

        private class MeterDto
        {
            public string? Id { get; set; }
            public string? Label { get; set; }
            public int Numerator { get; set; }
            public int Denominator { get; set; }
            public Dictionary<int, double[]> AccentMaps { get; set; } = new();
        }

        #endregion
    }
}
