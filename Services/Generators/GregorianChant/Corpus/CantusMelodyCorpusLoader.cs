using System;
using System.Collections.Immutable;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Loads melody corpus from JSON files. Used by the codegen/rebuild process.
    /// For runtime access to generated corpus, use CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus() instead.
    /// </summary>
    public static class CantusMelodyCorpusLoader
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        /// <summary>
        /// Loads a melody corpus from a JSON file. Used by rebuild/codegen tools.
        /// </summary>
        public static CantusMelodyCorpus LoadFromJsonFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("Path required", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException("Corpus file not found", path);

            var json = File.ReadAllText(path);
            var dto = JsonSerializer.Deserialize<MelodyCorpusDto>(json, JsonOptions)
                ?? throw new InvalidOperationException("Failed to deserialize corpus");

            var entries = dto.Melodies?.Select(m => new CantusMelodyEntry(
                m.MelodyId ?? "",
                m.Genre ?? "",
                m.Mode,
                m.Raw ?? "",
                m.RelativeSteps.IsDefault ? ImmutableArray<int>.Empty : m.RelativeSteps
            )).ToImmutableArray() ?? ImmutableArray<CantusMelodyEntry>.Empty;

            return new CantusMelodyCorpus(
                dto.Source ?? "cantusindex.org",
                dto.License ?? "CC BY-NC-SA 4.0",
                entries);
        }

        public static CantusMelodyCorpus LoadFromEmbeddedResource(string resourceName, Assembly? assembly = null)
            => throw new NotSupportedException("Embedded JSON loading is not supported. Use CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus() instead.");

        public static CantusMelodyCorpus LoadFromEmbeddedBestAvailable(Assembly? assembly = null)
            => throw new NotSupportedException("Embedded JSON loading is not supported. Use CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus() instead.");

        public static CantusMelodyCorpus LoadFromEmbeddedSample(Assembly? assembly = null)
            => throw new NotSupportedException("Embedded JSON loading is not supported. Use CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus() instead.");

        // DTO for JSON deserialization (matches the JSON structure from original scraping)
        private sealed class MelodyCorpusDto
        {
            public string? Source { get; set; }
            public string? License { get; set; }
            public MelodyEntryDto[]? Melodies { get; set; }
        }

        private sealed class MelodyEntryDto
        {
            public string? MelodyId { get; set; }
            public string? Genre { get; set; }
            public int Mode { get; set; }
            public string? Raw { get; set; }
            public ImmutableArray<int> RelativeSteps { get; set; }
        }
    }
}
