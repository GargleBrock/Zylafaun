using System.Collections.Immutable;
using Zylafaun.DataAnalytics.Generated.Cantus;

namespace Zylafaun.DataAnalytics.Analysis;

/// <summary>
/// Processes the entire Cantus melody corpus through <see cref="VolpianoParser"/>
/// and produces aggregate statistics partitioned by entry type (full Volpiano vs ductus).
/// </summary>
public static class CorpusAnalyzer
{
    /// <summary>
    /// Analyze every entry in <see cref="GeneratedCantusMelodyCorpus"/> and return
    /// a comprehensive report with per-entry analyses and aggregate statistics.
    /// </summary>
    public static CorpusAnalysisReport AnalyzeCorpus()
    {
        var corpus = GeneratedCantusMelodyCorpus.Get();
        return AnalyzeCorpus(corpus.Melodies);
    }

    /// <summary>
    /// Extract per-pitch scale degree sequences for all full Volpiano chants in the corpus.
    /// Ductus entries are excluded.
    /// </summary>
    public static ImmutableArray<ChantExtract> ExtractAllChants()
    {
        var corpus = GeneratedCantusMelodyCorpus.Get();
        return ExtractAllChants(corpus.Melodies);
    }

    /// <summary>
    /// Extract per-pitch scale degree sequences from the supplied entries,
    /// skipping ductus entries.
    /// </summary>
    public static ImmutableArray<ChantExtract> ExtractAllChants(ImmutableArray<CantusMelodyEntryDto> entries)
    {
        var results = new List<ChantExtract>(entries.Length);
        foreach (var entry in entries)
        {
            var extract = VolpianoParser.ExtractChant(entry);
            if (extract is not null)
                results.Add(extract);
        }
        return results.ToImmutableArray();
    }

    /// <summary>
    /// Analyze a supplied collection of melody entries.
    /// </summary>
    public static CorpusAnalysisReport AnalyzeCorpus(ImmutableArray<CantusMelodyEntryDto> entries)
    {
        var analyses = new List<VolpianoAnalysis>(entries.Length);
        var fullVolpiano = new List<VolpianoAnalysis>();
        var ductusEntries = new List<VolpianoAnalysis>();

        foreach (var entry in entries)
        {
            var analysis = VolpianoParser.Analyze(entry);
            analyses.Add(analysis);

            if (analysis.IsDuctus)
                ductusEntries.Add(analysis);
            else
                fullVolpiano.Add(analysis);
        }

        return new CorpusAnalysisReport(
            TotalEntries: entries.Length,
            FullVolpianoEntries: fullVolpiano.Count,
            DuctusEntries: ductusEntries.Count,
            Analyses: analyses.ToImmutableArray(),
            FullVolpianoStats: ComputeAggregateStats(fullVolpiano),
            DuctusStats: ComputeAggregateStats(ductusEntries));
    }

    private static CorpusAggregateStats ComputeAggregateStats(List<VolpianoAnalysis> analyses)
    {
        if (analyses.Count == 0)
        {
            return new CorpusAggregateStats(
                MeanMelodyLength: 0,
                MeanSyllabicWeight: 0,
                MeanMelismaRatio: 0,
                MaxMelismaLength: 0,
                ModeDistribution: ImmutableArray.Create(new int[9]),
                ModalFinalDistribution: ImmutableArray<KeyValuePair<int, int>>.Empty,
                GenreDistribution: ImmutableArray<KeyValuePair<string, int>>.Empty);
        }

        double totalLength = 0;
        double totalSyllabicWeight = 0;
        double totalMelismaRatio = 0;
        int maxMelisma = 0;

        var modeCount = new int[9]; // index 0 = mode 0/unknown, 1–8 = modes 1–8
        var finalCount = new Dictionary<int, int>();
        var genreCount = new Dictionary<string, int>();

        foreach (var a in analyses)
        {
            totalLength += a.AbsolutePitches.Length;
            totalSyllabicWeight += a.MeanSyllabicWeight;
            totalMelismaRatio += a.MelismaRatio;
            if (a.MaxMelismaLength > maxMelisma) maxMelisma = a.MaxMelismaLength;

            int modeIdx = a.Mode is >= 0 and <= 8 ? a.Mode : 0;
            modeCount[modeIdx]++;

            if (a.ModalFinal.HasValue)
            {
                int f = a.ModalFinal.Value;
                finalCount[f] = finalCount.GetValueOrDefault(f) + 1;
            }

            string genre = string.IsNullOrEmpty(a.Genre) ? "(none)" : a.Genre;
            genreCount[genre] = genreCount.GetValueOrDefault(genre) + 1;
        }

        int n = analyses.Count;

        var sortedFinals = finalCount
            .OrderByDescending(kv => kv.Value)
            .Select(kv => new KeyValuePair<int, int>(kv.Key, kv.Value))
            .ToImmutableArray();

        var sortedGenres = genreCount
            .OrderByDescending(kv => kv.Value)
            .Select(kv => new KeyValuePair<string, int>(kv.Key, kv.Value))
            .ToImmutableArray();

        return new CorpusAggregateStats(
            MeanMelodyLength: totalLength / n,
            MeanSyllabicWeight: totalSyllabicWeight / n,
            MeanMelismaRatio: totalMelismaRatio / n,
            MaxMelismaLength: maxMelisma,
            ModeDistribution: ImmutableArray.Create(modeCount),
            ModalFinalDistribution: sortedFinals,
            GenreDistribution: sortedGenres);
    }
}
