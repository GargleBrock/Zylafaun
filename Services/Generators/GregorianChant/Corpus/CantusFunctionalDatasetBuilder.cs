using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public static class CantusFunctionalDatasetBuilder
    {
        private static readonly JsonSerializerOptions JsonWriteOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        private static readonly JsonSerializerOptions JsonReadOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true
        };

        public static (CantusAnnotatedMelodyCorpus Annotated, CantusFunctionalIndex Index) Build(CantusMelodyCorpus corpus)
        {
            return BuildWithStats(corpus, modeInference: null, confidenceThreshold: 0.0) is var built
                ? (built.Annotated, built.Index)
                : throw new InvalidOperationException();
        }

        public static void WriteToFiles(
            string sourceCorpusPath,
            string annotatedOutputPath,
            string indexOutputPath)
        {
            _ = WriteToFiles(sourceCorpusPath, annotatedOutputPath, indexOutputPath, modeInference: null, confidenceThreshold: 0.0);
        }

        public static CantusDerivedBuildStats WriteToFiles(
            string sourceCorpusPath,
            string annotatedOutputPath,
            string indexOutputPath,
            ICantusModeInferenceService? modeInference,
            double confidenceThreshold)
        {
            if (string.IsNullOrWhiteSpace(sourceCorpusPath)) throw new ArgumentException("path required", nameof(sourceCorpusPath));
            if (string.IsNullOrWhiteSpace(annotatedOutputPath)) throw new ArgumentException("path required", nameof(annotatedOutputPath));
            if (string.IsNullOrWhiteSpace(indexOutputPath)) throw new ArgumentException("path required", nameof(indexOutputPath));

            var json = File.ReadAllText(sourceCorpusPath);
            var corpus = JsonSerializer.Deserialize<CantusMelodyCorpus>(json, JsonReadOptions)
                         ?? throw new InvalidOperationException($"Failed to deserialize corpus JSON at '{sourceCorpusPath}'.");

            corpus = corpus with
            {
                Melodies = corpus.Melodies.IsDefault ? ImmutableArray<CantusMelodyEntry>.Empty : corpus.Melodies
            };

            var built = BuildWithStats(corpus, modeInference, confidenceThreshold);

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(annotatedOutputPath))!);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(indexOutputPath))!);

            File.WriteAllText(annotatedOutputPath, JsonSerializer.Serialize(built.Annotated, JsonWriteOptions));
            File.WriteAllText(indexOutputPath, JsonSerializer.Serialize(built.Index, JsonWriteOptions));

            return built.Stats;
        }

        public readonly record struct CantusDerivedBuildStats(int SegmentationFailures, CantusModeInferenceApplier.CantusModeInferenceStats ModeInference);

        public static (CantusAnnotatedMelodyCorpus Annotated, CantusFunctionalIndex Index, CantusDerivedBuildStats Stats) BuildWithStats(
            CantusMelodyCorpus corpus,
            ICantusModeInferenceService? modeInference,
            double confidenceThreshold)
        {
            if (corpus == null) throw new ArgumentNullException(nameof(corpus));

            var applied = modeInference == null
                ? (Corpus: corpus, Stats: new CantusModeInferenceApplier.CantusModeInferenceStats(0, 0))
                : CantusModeInferenceApplier.ApplyInferredModesWithStats(corpus, modeInference, confidenceThreshold);

            int failures = 0;

            var sourceMelodies = applied.Corpus.Melodies
                .Where(m => m.Mode is >= 1 and <= 8)
                .Where(m => !IsDuctusRaw(m.Raw))
                .ToImmutableArray();

            var annotated = new List<CantusAnnotatedMelodyEntry>(sourceMelodies.Length);
            var indexBuckets = new Dictionary<(int Mode, CantusFunctionalKind Kind), List<CantusFunctionalIndexItem>>();

            foreach (var m in sourceMelodies)
            {
                var pitches = CantusPitchExtractor.ExpandToPitchIndices(m.Raw);
                var pitchArray = pitches.ToImmutableArray();

                if (!CantusFunctionalSegmenter.TryAnalyze(m.Mode, pitches, out var segments))
                {
                    failures++;
                    segments = ImmutableArray<CantusFunctionalSegment>.Empty;
                }

                annotated.Add(new CantusAnnotatedMelodyEntry(
                    m.MelodyId,
                    m.Mode,
                    m.Raw,
                    pitchArray,
                    segments));

                foreach (var seg in segments)
                {
                    var key = (m.Mode, seg.Kind);
                    if (!indexBuckets.TryGetValue(key, out var list))
                    {
                        list = new List<CantusFunctionalIndexItem>();
                        indexBuckets[key] = list;
                    }

                    list.Add(new CantusFunctionalIndexItem(m.MelodyId, seg.Range, seg.Confidence));
                }
            }

            var annotatedCorpus = new CantusAnnotatedMelodyCorpus(
                applied.Corpus.Source,
                applied.Corpus.License,
                annotated.ToImmutableArray());

            var modes = Enumerable.Range(1, 8)
                .Select(mode =>
                {
                    var functions = Enum.GetValues<CantusFunctionalKind>()
                        .Select(kind =>
                        {
                            var key = (mode, kind);
                            var items = indexBuckets.TryGetValue(key, out var list)
                                ? list.ToImmutableArray()
                                : ImmutableArray<CantusFunctionalIndexItem>.Empty;

                            return new CantusFunctionalIndexFunctionBucket(kind, items);
                        })
                        .ToImmutableArray();

                    return new CantusFunctionalIndexModeBucket(mode, functions);
                })
                .ToImmutableArray();

            var index = new CantusFunctionalIndex(applied.Corpus.Source, applied.Corpus.License, modes);
            return (annotatedCorpus, index, new CantusDerivedBuildStats(failures, applied.Stats));
        }

        /// <summary>
        /// Local ductus predicate (mirrors DataAnalytics.Analysis.VolpianoParser.IsDuctus)
        /// to avoid pulling the DataAnalytics layer into the generator service.
        /// Ductus entries start with "1-" and never contain "--" (single-dash-separated single pitches).
        /// Historically these corpus entries were called "schematics"; renamed here so the
        /// term "schematic" can be reserved for ChantSchematic (the word→surface interface).
        /// </summary>
        private static bool IsDuctusRaw(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            return raw.StartsWith("1-", StringComparison.Ordinal) && !raw.Contains("--");
        }
    }
}
