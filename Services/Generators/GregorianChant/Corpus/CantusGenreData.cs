using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus;

/// <summary>
/// A single melody-to-genre mapping entry.
/// </summary>
/// <param name="MelodyId">The Cantus Index melody identifier.</param>
/// <param name="Genre">The genre string (e.g., "Antiphon", "Responsory"). Empty string if not found.</param>
public sealed record CantusGenreEntry(
    [property: JsonPropertyName("melodyId")] string MelodyId,
    [property: JsonPropertyName("genre")] string Genre);

/// <summary>
/// Container for genre data scraped from Cantus Index.
/// </summary>
/// <param name="Source">Attribution for the data source.</param>
/// <param name="License">License information.</param>
/// <param name="ScrapedAt">UTC timestamp when the scrape was performed.</param>
/// <param name="Entries">The melody-to-genre mappings.</param>
public sealed record CantusGenreCorpus(
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("license")] string License,
    [property: JsonPropertyName("scrapedAt")] string ScrapedAt,
    [property: JsonPropertyName("entries")] ImmutableArray<CantusGenreEntry> Entries);

/// <summary>
/// Loader for Genre.json data.
/// </summary>
public static class CantusGenreLoader
{
    /// <summary>
    /// Loads genre data from the specified JSON file path.
    /// </summary>
    /// <param name="path">Path to Genre.json file.</param>
    /// <returns>Dictionary mapping melody ID to genre code, or empty dictionary if file doesn't exist.</returns>
    public static IReadOnlyDictionary<string, string> LoadGenreMap(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return new Dictionary<string, string>();

        try
        {
            var json = File.ReadAllText(path);
            var corpus = JsonSerializer.Deserialize<CantusGenreCorpus>(json);
            if (corpus == null || corpus.Entries.IsDefaultOrEmpty)
                return new Dictionary<string, string>();

            return corpus.Entries
                .Where(e => !string.IsNullOrWhiteSpace(e.MelodyId))
                .ToDictionary(
                    e => e.MelodyId,
                    e => e.Genre ?? "",
                    StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new Dictionary<string, string>();
        }
    }

    /// <summary>
    /// Tries to find and load Genre.json from the Resources/CantusIndex folder.
    /// </summary>
    /// <param name="repositoryRoot">Root of the repository.</param>
    /// <returns>Dictionary mapping melody ID to genre code.</returns>
    public static IReadOnlyDictionary<string, string> LoadGenreMapFromRepository(string repositoryRoot)
    {
        if (string.IsNullOrWhiteSpace(repositoryRoot))
            return new Dictionary<string, string>();

        var genrePath = Path.Combine(repositoryRoot, "Resources", "CantusIndex", "Genre.json");
        return LoadGenreMap(genrePath);
    }
}
