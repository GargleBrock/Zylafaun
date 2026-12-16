using System;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public static class CantusModeInferenceApplier
    {
        public readonly record struct CantusModeInferenceStats(int ProcessedUnknownModes, int AssignedModes);

        public static CantusMelodyCorpus ApplyInferredModes(
            CantusMelodyCorpus corpus,
            ICantusModeInferenceService modeInference,
            double confidenceThreshold)
        {
            return ApplyInferredModesWithStats(corpus, modeInference, confidenceThreshold).Corpus;
        }

        public static (CantusMelodyCorpus Corpus, CantusModeInferenceStats Stats) ApplyInferredModesWithStats(
            CantusMelodyCorpus corpus,
            ICantusModeInferenceService modeInference,
            double confidenceThreshold)
        {
            if (corpus == null) throw new ArgumentNullException(nameof(corpus));
            if (modeInference == null) throw new ArgumentNullException(nameof(modeInference));

            confidenceThreshold = Math.Clamp(confidenceThreshold, 0.0, 1.0);

            if (corpus.Melodies.IsDefaultOrEmpty)
                return (corpus, new CantusModeInferenceStats(0, 0));

            int processed = 0;
            int assigned = 0;

            var updated = corpus.Melodies
                .Select(m => ApplyOne(m, modeInference, confidenceThreshold, ref processed, ref assigned))
                .ToImmutableArray();

            return (corpus with { Melodies = updated }, new CantusModeInferenceStats(processed, assigned));
        }

        private static CantusMelodyEntry ApplyOne(
            CantusMelodyEntry melody,
            ICantusModeInferenceService modeInference,
            double confidenceThreshold,
            ref int processed,
            ref int assigned)
        {
            if (melody.Mode is >= 1 and <= 8)
                return melody;

            processed++;

            var inferred = modeInference.TryInferMode(melody.MelodyId, melody.Raw);
            if (inferred is not { IsKnown: true })
                return melody;

            if (inferred.Value.Confidence < confidenceThreshold)
                return melody;

            assigned++;
            return melody with { Mode = inferred.Value.Mode };
        }
    }
}
