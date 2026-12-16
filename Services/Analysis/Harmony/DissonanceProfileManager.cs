using System.Text.Json;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>
    /// System-wide registry for dissonance profiles (the configurable tables behind the
    /// Turbulence model). Persists to user-local storage
    /// (LocalApplicationData/Zylafaun/DissonanceProfiles.json) — same pattern as
    /// MelodyAssetManager. The active profile is applied to <see cref="Intervals"/> at load
    /// and whenever it is changed or edited. The "Default" profile always exists and cannot
    /// be deleted (its values are the original analyzer's tested defaults).
    /// </summary>
    public sealed class DissonanceProfileManager
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zylafaun");

        private static readonly string ProfilesFilePath = Path.Combine(StoragePath, "DissonanceProfiles.json");

        private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

        private static readonly object _lock = new();
        private static DissonanceProfileManager _instance;

        private readonly Dictionary<string, DissonanceProfile> _profiles = new(StringComparer.Ordinal);
        private string _activeProfileName = DissonanceProfile.DefaultName;

        public static DissonanceProfileManager Instance
        {
            get
            {
                lock (_lock)
                {
                    return _instance ??= new DissonanceProfileManager();
                }
            }
        }

        /// <summary>Raised after any profile add/edit/remove or active-profile switch.</summary>
        public event Action ProfilesChanged;

        private DissonanceProfileManager()
        {
            Load();
            ApplyActiveProfile();
        }

        public string ActiveProfileName
        {
            get { lock (_lock) { return _activeProfileName; } }
        }

        public DissonanceProfile ActiveProfile
        {
            get
            {
                lock (_lock)
                {
                    if (_profiles.TryGetValue(_activeProfileName, out var p))
                        return p.Clone();
                    return _profiles[DissonanceProfile.DefaultName].Clone();
                }
            }
        }

        /// <summary>
        /// The active profile's enharmonic-thirds setting, read in place. For the callers
        /// that want only this flag (the analysis service, once per analyzer made):
        /// <see cref="ActiveProfile"/> hands out a copy, three arrays and all, and the
        /// counterpoint search's oracle was taking one per sonority it had not seen
        /// (2026-11-05).
        /// </summary>
        public bool ActiveForceEnharmonicThirds
        {
            get
            {
                lock (_lock)
                {
                    return (_profiles.TryGetValue(_activeProfileName, out var p)
                        ? p : _profiles[DissonanceProfile.DefaultName]).ForceEnharmonicThirds;
                }
            }
        }

        public IReadOnlyList<string> ProfileNames
        {
            get { lock (_lock) { return _profiles.Keys.OrderBy(n => n, StringComparer.Ordinal).ToArray(); } }
        }

        public DissonanceProfile GetProfile(string name)
        {
            lock (_lock)
            {
                return _profiles.TryGetValue(name, out var p) ? p.Clone() : null;
            }
        }

        /// <summary>
        /// All stored profiles as Harmonic Analyzer assets (clones), Default first then the
        /// rest by name. The uniform GetAll() the Assets panel consumes (ruling D21).
        /// </summary>
        public IReadOnlyList<DissonanceProfile> GetAllProfiles()
        {
            lock (_lock)
            {
                return _profiles.Values
                    .Select(p => p.Clone())
                    .OrderByDescending(p => p.IsDefault)
                    .ThenBy(p => p.Name, StringComparer.Ordinal)
                    .ToList();
            }
        }

        /// <summary>
        /// Adds or overwrites a profile. If it is (or becomes) the active profile its values
        /// are applied to the Turbulence engine immediately.
        /// </summary>
        public void SaveProfile(DissonanceProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            profile.Validate();

            lock (_lock)
            {
                _profiles[profile.Name] = profile.Clone();
                Persist();
                if (profile.Name == _activeProfileName)
                {
                    Intervals.ApplyProfile(_profiles[_activeProfileName]);
                }
            }
            TraceLogger.LogInspectorEvent("DissonanceProfile", $"Saved profile '{profile.Name}'");
            ProfilesChanged?.Invoke();
        }

        /// <summary>Switches the active profile and applies it to the Turbulence engine.</summary>
        public void SetActiveProfile(string name)
        {
            lock (_lock)
            {
                if (!_profiles.ContainsKey(name))
                    throw new HarmonicAnalysisException($"No dissonance profile named '{name}'.");
                _activeProfileName = name;
                Intervals.ApplyProfile(_profiles[name]);
                Persist();
            }
            TraceLogger.LogInspectorEvent("DissonanceProfile", $"Active profile is now '{name}'");
            ProfilesChanged?.Invoke();
        }

        /// <summary>Removes a profile. The Default profile cannot be removed.</summary>
        public bool RemoveProfile(string name)
        {
            lock (_lock)
            {
                if (name == DissonanceProfile.DefaultName)
                    return false;
                if (!_profiles.Remove(name))
                    return false;
                if (_activeProfileName == name)
                {
                    _activeProfileName = DissonanceProfile.DefaultName;
                    Intervals.ApplyProfile(_profiles[_activeProfileName]);
                }
                Persist();
            }
            TraceLogger.LogInspectorEvent("DissonanceProfile", $"Removed profile '{name}'");
            ProfilesChanged?.Invoke();
            return true;
        }

        /// <summary>Re-applies the active profile to the Turbulence engine.</summary>
        public void ApplyActiveProfile()
        {
            lock (_lock)
            {
                Intervals.ApplyProfile(_profiles[_activeProfileName]);
            }
        }

        // ----------------------------------------------------------------- persistence

        private sealed class StoreDto
        {
            public string ActiveProfileName { get; set; } = DissonanceProfile.DefaultName;
            public List<DissonanceProfile> Profiles { get; set; } = new();
        }

        private void Load()
        {
            try
            {
                if (File.Exists(ProfilesFilePath))
                {
                    var json = File.ReadAllText(ProfilesFilePath);
                    var dto = JsonSerializer.Deserialize<StoreDto>(json, JsonOptions);
                    if (dto?.Profiles != null)
                    {
                        foreach (var p in dto.Profiles)
                        {
                            try
                            {
                                p.Validate();
                                _profiles[p.Name] = p;
                            }
                            catch (HarmonicAnalysisException ex)
                            {
                                TraceLogger.LogInspectorEvent("DissonanceProfile",
                                    $"Skipping invalid stored profile: {ex.Message}");
                            }
                        }
                        _activeProfileName = dto.ActiveProfileName ?? DissonanceProfile.DefaultName;
                    }
                }
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("DissonanceProfile", $"Failed to load profiles: {ex.Message}");
            }

            // The Default profile always exists; re-seed if missing or damaged.
            if (!_profiles.ContainsKey(DissonanceProfile.DefaultName))
            {
                _profiles[DissonanceProfile.DefaultName] = DissonanceProfile.CreateDefault();
            }
            if (!_profiles.ContainsKey(_activeProfileName))
            {
                _activeProfileName = DissonanceProfile.DefaultName;
            }
        }

        private void Persist()
        {
            try
            {
                Directory.CreateDirectory(StoragePath);
                var dto = new StoreDto
                {
                    ActiveProfileName = _activeProfileName,
                    Profiles = _profiles.Values.Select(p => p.Clone()).ToList(),
                };
                File.WriteAllText(ProfilesFilePath, JsonSerializer.Serialize(dto, JsonOptions));
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("DissonanceProfile", $"Failed to save profiles: {ex.Message}");
            }
        }
    }
}
