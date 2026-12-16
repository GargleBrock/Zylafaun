using System;
using System.Collections.Immutable;
using System.IO;
using System.Text.Json;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Loads functional index from JSON files. Used by the codegen/rebuild process.
    /// For runtime access to generated index, use CantusGeneratedDataAccess.TryGetGeneratedFunctionalIndex() instead.
    /// </summary>
    public static class CantusFunctionalIndexLoader
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        /// <summary>
        /// Loads a functional index from a JSON file. Used by rebuild/codegen tools.
        /// </summary>
        public static CantusFunctionalIndex LoadFromJsonFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path required", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException("Functional index file not found", path);

            var json = File.ReadAllText(path);
            var dto = JsonSerializer.Deserialize<FunctionalIndexDto>(json, JsonOptions)
                ?? throw new InvalidOperationException("Failed to deserialize functional index");

            var modes = dto.Modes?.Select(m => new CantusFunctionalIndexModeBucket(
                m.Mode,
                m.Functions?.Select(f => new CantusFunctionalIndexFunctionBucket(
                    Enum.IsDefined(typeof(CantusFunctionalKind), f.Kind) ? (CantusFunctionalKind)f.Kind : CantusFunctionalKind.Incipit,
                    f.Items?.Select(i => new CantusFunctionalIndexItem(
                        i.MelodyId ?? "",
                        new PitchIndexRange(i.Range?.StartIndex ?? 0, i.Range?.EndIndex ?? 0),
                        i.Confidence
                    )).ToImmutableArray() ?? ImmutableArray<CantusFunctionalIndexItem>.Empty
                )).ToImmutableArray() ?? ImmutableArray<CantusFunctionalIndexFunctionBucket>.Empty
            )).ToImmutableArray() ?? ImmutableArray<CantusFunctionalIndexModeBucket>.Empty;

            return new CantusFunctionalIndex(
                dto.Source ?? "cantusindex.org",
                dto.License ?? "CC BY-NC-SA 4.0",
                modes);
        }

        // DTOs for JSON deserialization
        private sealed class FunctionalIndexDto
        {
            public string? Source { get; set; }
            public string? License { get; set; }
            public FunctionalIndexModeBucketDto[]? Modes { get; set; }
        }

        private sealed class FunctionalIndexModeBucketDto
        {
            public int Mode { get; set; }
            public FunctionalIndexFunctionBucketDto[]? Functions { get; set; }
        }

        private sealed class FunctionalIndexFunctionBucketDto
        {
            public int Kind { get; set; }
            public FunctionalIndexItemDto[]? Items { get; set; }
        }

        private sealed class FunctionalIndexItemDto
        {
            public string? MelodyId { get; set; }
            public IndexRangeDto? Range { get; set; }
            public double Confidence { get; set; }
        }

        private sealed class IndexRangeDto
        {
            public int StartIndex { get; set; }
            public int EndIndex { get; set; }
        }
    }
}
