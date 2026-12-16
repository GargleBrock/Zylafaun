using System.Collections.Immutable;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

/// <summary>
/// JSON persistence for user-defined <see cref="FunctionalCellSet"/>s.
/// Stored under <c>%AppData%\Zylafaun\Cells\functional_cell_sets.json</c>,
/// matching the pattern used by <c>ChannelSetStore</c>.
/// </summary>
/// <remarks>
/// Only user sets (those whose <see cref="FunctionalCellSet.Id"/> does not start with
/// the system <c>M*</c> prefix, or whose <see cref="FunctionalCellSet.Provenance"/> is
/// not <c>"system"</c>) are persisted. System sets come from
/// <see cref="BuiltInFunctionalCellSets"/> on every startup, so writing them to disk
/// would just create stale duplicates.
/// </remarks>
public sealed class FunctionalCellSetStore
{
    private readonly string _folder;
    private readonly string _filePath;

    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new ImmutableArrayJsonConverterFactory() }
    };

    public FunctionalCellSetStore(string? folder = null)
    {
        _folder = folder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Zylafaun",
            "Cells");
        Directory.CreateDirectory(_folder);
        _filePath = Path.Combine(_folder, "functional_cell_sets.json");
    }

    public string FilePath => _filePath;

    /// <summary>
    /// Load all persisted user cell sets. Returns an empty array if the file is missing
    /// or unreadable; never throws on read.
    /// </summary>
    public ImmutableArray<FunctionalCellSet> LoadUserSets()
    {
        if (!File.Exists(_filePath))
        {
            TraceLogger.LogInspectorEvent("CellSetStore",
                $"LoadUserSets: file not found at {_filePath}");
            return ImmutableArray<FunctionalCellSet>.Empty;
        }

        try
        {
            using var fs = File.OpenRead(_filePath);
            var dtos = JsonSerializer.Deserialize<List<FunctionalCellSetDto>>(fs, _jsonOptions);
            if (dtos is null)
            {
                TraceLogger.LogInspectorEvent("CellSetStore",
                    $"LoadUserSets: deserialized null from {_filePath}");
                return ImmutableArray<FunctionalCellSet>.Empty;
            }

            var loaded = dtos.Select(d => d.ToModel()).ToImmutableArray();
            return loaded;
        }
        catch (Exception ex)
        {
            // Don't silently lose the user's saved cells. If the on-disk file is
            // unreadable for any reason, copy it aside as .corrupt-<timestamp> so
            // it isn't overwritten by the next save, and surface the error to the
            // Inspector log so the user sees it without leaving the running app.
            string? backup = null;
            try
            {
                var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                backup = _filePath + ".corrupt-" + stamp;
                File.Copy(_filePath, backup, overwrite: true);
            }
            catch { /* best-effort backup; ignore */ }

            TraceLogger.LogInspectorEvent("CellSetStore",
                $"LoadUserSets FAILED for {_filePath}: {ex.GetType().Name}: {ex.Message}"
                + (backup is null ? "" : $"  (backed up to {backup})"));
            return ImmutableArray<FunctionalCellSet>.Empty;
        }
    }

    /// <summary>
    /// Persist the user-provenance subset of <paramref name="sets"/>. Built-in system
    /// sets are filtered out so the file only contains the user's edits/additions.
    /// </summary>
    public void SaveUserSets(IEnumerable<FunctionalCellSet> sets)
    {
        if (sets is null) throw new ArgumentNullException(nameof(sets));

        var userOnly = sets
            .Where(s => s is not null && !IsSystemSet(s))
            .Select(FunctionalCellSetDto.FromModel)
            .ToList();

        try
        {
            Directory.CreateDirectory(_folder);
            using var fs = File.Create(_filePath);
            JsonSerializer.Serialize(fs, userOnly, _jsonOptions);
            TraceLogger.LogInspectorEvent("CellSetStore",
                $"SaveUserSets: wrote {userOnly.Count} user set(s) to {_filePath}");
        }
        catch (Exception ex)
        {
            TraceLogger.LogInspectorEvent("CellSetStore",
                $"SaveUserSets FAILED for {_filePath}: {ex.GetType().Name}: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Combine the built-in system sets with the persisted user sets. User sets with the
    /// same <see cref="FunctionalCellSet.Id"/> as a system set override the system entry
    /// (case-insensitive comparison).
    /// </summary>
    public ImmutableArray<FunctionalCellSet> LoadAllMerged()
    {
        var userSets = LoadUserSets();
        var userIds = new HashSet<string>(userSets.Select(s => s.Id), StringComparer.OrdinalIgnoreCase);

        var merged = ImmutableArray.CreateBuilder<FunctionalCellSet>();
        foreach (var sys in BuiltInFunctionalCellSets.All)
        {
            if (!userIds.Contains(sys.Id))
                merged.Add(sys.Clone());
        }
        foreach (var user in userSets)
            merged.Add(user);

        return merged.ToImmutable();
    }

    private static bool IsSystemSet(FunctionalCellSet set)
        => string.Equals(set.Provenance, "system", StringComparison.OrdinalIgnoreCase);

    // --- DTOs ----------------------------------------------------------------
    // We round-trip through DTOs so the on-disk JSON shape is stable even if the
    // model gains computed members or non-serializable fields later.

    private sealed class FunctionalCellSetDto
    {
        public string Id { get; set; } = string.Empty;
        public string CellKind { get; set; } = nameof(Syllabic.CellKind.Unknown);
        public int Mode { get; set; }
        public string ModeFinal { get; set; } = string.Empty;
        public string Function { get; set; } = nameof(CellFunction.Unknown);
        public string TargetRole { get; set; } = nameof(CellTargetRole.Unknown);
        public string TargetPitch { get; set; } = string.Empty;
        public int TargetOffsetFromFinal { get; set; }
        public string Provenance { get; set; } = "user";
        public double Weight { get; set; } = 1.0;
        public List<SyllableCellDto> Cells { get; set; } = new();

        public static FunctionalCellSetDto FromModel(FunctionalCellSet s) => new()
        {
            Id = s.Id,
            CellKind = s.CellKind.ToString(),
            Mode = s.Mode,
            ModeFinal = s.ModeFinal,
            Function = s.Function.ToString(),
            TargetRole = s.TargetRole.ToString(),
            TargetPitch = s.TargetPitch,
            TargetOffsetFromFinal = s.TargetOffsetFromFinal,
            Provenance = s.Provenance,
            Weight = s.Weight,
            Cells = s.Cells.Select(SyllableCellDto.FromModel).ToList()
        };

        public FunctionalCellSet ToModel() => new()
        {
            Id = Id ?? string.Empty,
            CellKind = Enum.TryParse<CellKind>(CellKind, out var k) ? k : Syllabic.CellKind.Unknown,
            Mode = Mode,
            ModeFinal = ModeFinal ?? string.Empty,
            Function = Enum.TryParse<CellFunction>(Function, out var f) ? f : CellFunction.Unknown,
            TargetRole = Enum.TryParse<CellTargetRole>(TargetRole, out var r) ? r : CellTargetRole.Unknown,
            TargetPitch = TargetPitch ?? string.Empty,
            TargetOffsetFromFinal = TargetOffsetFromFinal,
            Provenance = string.IsNullOrWhiteSpace(Provenance) ? "user" : Provenance,
            Weight = Weight,
            Cells = (Cells ?? new List<SyllableCellDto>())
                .Select(c => c.ToModel()).ToImmutableArray()
        };
    }

    private sealed class SyllableCellDto
    {
        public List<int> FinalRelative { get; set; } = new();
        public List<string> PitchSequence { get; set; } = new();
        public double Weight { get; set; } = 1.0;

        // D462 fifth amendment: the notes on each syllable (absent or empty: the cell does not
        // say), and which of those syllables carries the accent (absent: the cell does not say).
        public List<int>? SyllableGroups { get; set; }
        public int? AccentedGroup { get; set; }

        public static SyllableCellDto FromModel(SyllableCell c) => new()
        {
            FinalRelative = c.FinalRelative.IsDefaultOrEmpty ? new List<int>() : c.FinalRelative.ToList(),
            PitchSequence = c.PitchSequence.IsDefaultOrEmpty ? new List<string>() : c.PitchSequence.ToList(),
            Weight = c.Weight,
            SyllableGroups = c.SyllableGroups.IsDefaultOrEmpty ? null : c.SyllableGroups.ToList(),
            AccentedGroup = c.SyllableGroups.IsDefaultOrEmpty ? null : c.AccentedGroup
        };

        public SyllableCell ToModel() => new()
        {
            FinalRelative = (FinalRelative ?? new List<int>()).ToImmutableArray(),
            PitchSequence = (PitchSequence ?? new List<string>()).ToImmutableArray(),
            Weight = Weight,
            SyllableGroups = (SyllableGroups ?? new List<int>()).ToImmutableArray(),
            AccentedGroup = SyllableGroups is { Count: > 0 } ? AccentedGroup : null
        };
    }

    // System.Text.Json doesn't natively round-trip ImmutableArray<T>; we already
    // sidestep that by going through DTOs that use List<T>, but a converter
    // factory is registered defensively in case future fields hold them directly.
    private sealed class ImmutableArrayJsonConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert)
            => typeToConvert.IsGenericType
            && typeToConvert.GetGenericTypeDefinition() == typeof(ImmutableArray<>);

        public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options)
        {
            var elementType = typeToConvert.GetGenericArguments()[0];
            var converterType = typeof(ImmutableArrayJsonConverter<>).MakeGenericType(elementType);
            return (JsonConverter?)Activator.CreateInstance(converterType);
        }
    }

    private sealed class ImmutableArrayJsonConverter<T> : JsonConverter<ImmutableArray<T>>
    {
        public override ImmutableArray<T> Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var list = JsonSerializer.Deserialize<List<T>>(ref reader, options) ?? new List<T>();
            return list.ToImmutableArray();
        }

        public override void Write(Utf8JsonWriter writer, ImmutableArray<T> value, JsonSerializerOptions options)
        {
            JsonSerializer.Serialize(writer, value.IsDefaultOrEmpty ? new List<T>() : value.ToList(), options);
        }
    }
}
