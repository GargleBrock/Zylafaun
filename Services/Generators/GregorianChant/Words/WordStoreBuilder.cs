using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.CorpusMeasurement;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Words;

/// <summary>
/// Builds the word store from the corpus (development time only; the app reads the shipped
/// file). The rules, every one a ruling:
/// <list type="bullet">
///   <item>Words are the corpus's text words (morphemes, by the melody parser's walk, D465),
///         over the same melodies the word tables measure (full, untruncated, on the final,
///         known mode), positioned by the same classifier.</item>
///   <item>Each word is stored loose: degrees from the final, syllable grouping, one of four
///         position labels, the mode — no source melody, no order, no neighbour; identical
///         words merged into one entry with a count (D288 first and second amendments).</item>
///   <item>The opening is stored one text word at a time, each labelled Initium (third amendment).</item>
///   <item>No word that is a quarter or more of its chant's notes is stored; the quarter is a
///         knob, an integer percent (fourth amendment).</item>
///   <item>Session's choices, his to change: only melodies whose words have readable positions
///         (enough words for the classifier's roles) contribute; melodies of unknown mode are
///         left out of this first store (D366's semitone-pattern words are a later step); no
///         flat is stored — the modal-color pass colors a stored word by its rules, as it does
///         a walker word.</item>
/// </list>
/// </summary>
public static class WordStoreBuilder
{
    /// <summary>Environment variable naming the path a development run writes the store to.</summary>
    public const string OutputPathVariable = "ZYLAFAUN_WORD_STORE";

    /// <summary>The quarter rule's default: 25 percent (D288 fourth amendment).</summary>
    public const int DefaultMaxSharePercent = 25;

    public static WordStore Build(CantusChantCorpus catalogue, int maxSharePercent = DefaultMaxSharePercent)
    {
        ArgumentNullException.ThrowIfNull(catalogue);
        var opt = WordMorphologyMeasurementOptions.Default;
        var population = WordMorphologyMeasurementService.PopulationOf(catalogue, opt);
        var segOptions = CorpusMeasurementOptions.Default;
        var cadenceTable = CadenceDetectionTable.CreateDefault();

        var counts = new Dictionary<string, (WordStorePosition Position, int Mode, int[] Degrees, int[] Syllables, int Count, HashSet<int> Chants)>();

        for (int chant = 0; chant < population.KnownMode.Count; chant++)
        {
            var melody = population.KnownMode[chant];
            var classified = CorpusMorphemeKindClassifier.Classify(melody, opt, segOptions, cadenceTable);
            if (!classified.PositionallyClassified) continue;

            var degrees = melody.DegreesFromFinal;
            int total = degrees.Length;

            // Each note's word kind, from the classifier's word units (the melisma overlays
            // are not words and are skipped).
            var kindAt = new Dictionary<int, (MelodicSegmentKind Kind, bool Interior)>();
            foreach (var unit in classified.Units)
            {
                if (unit.ChainPosition is not null) continue;
                if (unit.Kind is not (MelodicSegmentKind.Initium or MelodicSegmentKind.Tenor
                    or MelodicSegmentKind.Body or MelodicSegmentKind.Mediatio or MelodicSegmentKind.Termination))
                    continue;
                foreach (int i in unit.NoteIndices) kindAt[i] = (unit.Kind, unit.Interior);
            }

            foreach (var morpheme in CorpusMorphemeTokenizer.MorphemesOf(melody))
            {
                if (!kindAt.TryGetValue(morpheme.FirstNoteIndex, out var role)) continue;
                int notes = morpheme.NoteCount;
                if (notes == 0) continue;
                // The quarter rule, counted in notes against the whole chant (fourth amendment (i)).
                if ((long)notes * 100 >= (long)maxSharePercent * total) continue;

                WordStorePosition position = role.Kind switch
                {
                    MelodicSegmentKind.Initium => WordStorePosition.Initium,
                    MelodicSegmentKind.Mediatio => WordStorePosition.Mediation,
                    MelodicSegmentKind.Termination => role.Interior ? WordStorePosition.Mediation : WordStorePosition.Cadence,
                    _ => WordStorePosition.Internal,
                };

                int[] wordDegrees = [.. morpheme.NoteIndices.Select(i => degrees[i])];
                int[] syllables = [.. morpheme.Syllables.Select(s => s.Length)];
                string key = $"{position}|{melody.Mode}|{string.Join(",", wordDegrees)}|{string.Join(",", syllables)}";
                if (counts.TryGetValue(key, out var e))
                {
                    e.Chants.Add(chant);
                    counts[key] = e with { Count = e.Count + 1 };
                }
                else
                {
                    counts[key] = (position, melody.Mode, wordDegrees, syllables, 1, [chant]);
                }
            }
        }

        var entries = counts.Values
            .Select(e => new WordStoreEntry(e.Position, e.Mode, [.. e.Degrees], [.. e.Syllables], e.Count, e.Chants.Count))
            .OrderBy(e => e.Position).ThenBy(e => e.Mode)
            .ThenBy(e => string.Join(",", e.Degrees)).ThenBy(e => string.Join(",", e.Syllables));
        return new WordStore(entries, maxSharePercent);
    }

    // ── File form: compact, generated, never edited by hand ─────────────────

    private sealed class FileDto
    {
        [JsonPropertyName("maxSharePercent")] public int MaxSharePercent { get; set; }
        [JsonPropertyName("words")] public List<WordDto> Words { get; set; } = [];
    }

    private sealed class WordDto
    {
        [JsonPropertyName("p")] public string Position { get; set; } = "";
        [JsonPropertyName("m")] public int Mode { get; set; }
        [JsonPropertyName("d")] public int[] Degrees { get; set; } = [];
        [JsonPropertyName("s")] public int[] Syllables { get; set; } = [];
        [JsonPropertyName("n")] public int Count { get; set; }
        [JsonPropertyName("c")] public int Chants { get; set; }
    }

    private static readonly JsonSerializerOptions FileJson = new() { WriteIndented = false };

    public static string Serialize(WordStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        var dto = new FileDto
        {
            MaxSharePercent = store.MaxSharePercent,
            Words = [.. store.Entries.Select(e => new WordDto
            {
                Position = e.Position.ToString(),
                Mode = e.Mode,
                Degrees = [.. e.Degrees],
                Syllables = [.. e.Syllables],
                Count = e.Count,
                Chants = e.Chants,
            })],
        };
        return JsonSerializer.Serialize(dto, FileJson);
    }

    public static WordStore Deserialize(string json)
    {
        var dto = JsonSerializer.Deserialize<FileDto>(json, FileJson)
            ?? throw new InvalidOperationException("the word store file is empty");
        var entries = dto.Words.Select(w => new WordStoreEntry(
            Enum.Parse<WordStorePosition>(w.Position),
            w.Mode,
            [.. w.Degrees],
            [.. w.Syllables],
            w.Count,
            w.Chants));
        return new WordStore(entries, dto.MaxSharePercent);
    }
}
