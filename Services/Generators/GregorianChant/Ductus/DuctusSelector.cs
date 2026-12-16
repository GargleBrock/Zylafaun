using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Per-evidence-class multiplicative weights applied during selection.
    /// Per the user's decision, evidence is a weight vector (not a hard policy enum):
    /// callers shape behavior by supplying named presets or custom values.
    /// </summary>
    public sealed class EvidenceWeights
    {
        public double SourceAttested { get; init; } = 1.0;
        public double ScholarlyFunctional { get; init; } = 1.0;
        public double CorpusExpected { get; init; } = 1.0;

        public double For(EvidenceClass evidenceClass) => evidenceClass switch
        {
            EvidenceClass.SourceAttested => SourceAttested,
            EvidenceClass.ScholarlyFunctional => ScholarlyFunctional,
            EvidenceClass.CorpusExpected => CorpusExpected,
            _ => 0.0,
        };

        /// <summary>Hard psalm-tone-style behavior: only source-attested formulae participate.</summary>
        public static EvidenceWeights SourceAttestedOnly => new()
        {
            SourceAttested = 1.0,
            ScholarlyFunctional = 0.0,
            CorpusExpected = 0.0,
        };

        /// <summary>Source-attested entries dominate but functional/corpus entries can appear.</summary>
        public static EvidenceWeights Mixed => new()
        {
            SourceAttested = 1.0,
            ScholarlyFunctional = 0.4,
            CorpusExpected = 0.2,
        };

        /// <summary>All evidence classes treated equally; freer chant generation.</summary>
        public static EvidenceWeights Probabilistic => new()
        {
            SourceAttested = 1.0,
            ScholarlyFunctional = 1.0,
            CorpusExpected = 1.0,
        };
    }

    /// <summary>
    /// Selects one <see cref="Ductus"/> from a (mode × modal-function) bucket subject to
    /// optional genre and evidence-weight shaping. <c>genre</c> may be null when the active
    /// context lacks genre information; the library treats nullable genre as "skip filter."
    /// </summary>
    public interface IDuctusSelector
    {
        Ductus Select(
            int modeNumber,
            ModalFunction function,
            GenreTag? genre,
            EvidenceWeights weights);
    }

    /// <summary>
    /// Weighted-random ductus selector. Each candidate's weight is its
    /// <see cref="Ductus.Weight"/> multiplied by <see cref="EvidenceWeights.For"/> for its
    /// <see cref="Ductus.EvidenceClass"/>. Candidates with effective weight zero are excluded.
    /// </summary>
    public sealed class DefaultDuctusSelector : IDuctusSelector
    {
        private readonly DuctusLibrary _library;
        private readonly Random _rng;

        public DefaultDuctusSelector(DuctusLibrary library, int? seed = null)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            _rng = seed.HasValue ? new Random(seed.Value) : new Random();
        }

        public Ductus Select(int modeNumber, ModalFunction function, GenreTag? genre, EvidenceWeights weights)
        {
            if (weights is null) throw new ArgumentNullException(nameof(weights));

            var candidates = _library.Query(modeNumber, function, genre);
            if (candidates.Count == 0)
                throw new InvalidOperationException(
                    $"No ductus available for mode {modeNumber} / {function}" +
                    (genre is null ? "" : $" / genre={genre}"));

            // Compute effective weights.
            var effectiveWeights = new double[candidates.Count];
            double total = 0.0;
            for (int i = 0; i < candidates.Count; i++)
            {
                var w = candidates[i].Weight * weights.For(candidates[i].EvidenceClass);
                if (w < 0) w = 0;
                effectiveWeights[i] = w;
                total += w;
            }

            if (total <= 0)
                throw new InvalidOperationException(
                    $"All candidate ductus for mode {modeNumber} / {function} have zero effective weight under the given EvidenceWeights.");

            var draw = _rng.NextDouble() * total;
            double running = 0.0;
            for (int i = 0; i < candidates.Count; i++)
            {
                running += effectiveWeights[i];
                if (draw <= running) return candidates[i];
            }
            // Floating-point fallback: return the last positive-weight candidate.
            for (int i = candidates.Count - 1; i >= 0; i--)
                if (effectiveWeights[i] > 0) return candidates[i];

            throw new InvalidOperationException("Selector failed to pick a candidate (unreachable).");
        }

        /// <summary>
        /// β-centonization selection: prefer in-mode candidates but fall back to
        /// cross-mode borrowing if the in-mode bucket is empty. This is the only
        /// behavioral difference from <see cref="Select"/>: β is allowed to draw a
        /// ductus from any other mode's matching function bucket when the requested
        /// mode has none. Genre is honored when supplied; evidence weights apply
        /// uniformly across modes (no mode-borrowing penalty in Phase 2).
        /// </summary>
        public Ductus SelectWithModeRelaxation(
            int modeNumber,
            ModalFunction function,
            GenreTag? genre,
            EvidenceWeights weights)
        {
            if (weights is null) throw new ArgumentNullException(nameof(weights));

            // Try the requested mode first to honor "prefer staying in mode under β."
            var inMode = _library.Query(modeNumber, function, genre);
            if (inMode.Count > 0)
                return WeightedDraw(inMode, weights, modeNumber, function, genre);

            // Cross-mode fallback: collect every other mode's candidates for this function.
            var crossMode = new List<Ductus>();
            foreach (var mode in _library.Modes)
            {
                if (mode.Number == modeNumber) continue;
                crossMode.AddRange(_library.Query(mode.Number, function, genre));
            }

            if (crossMode.Count == 0)
                throw new InvalidOperationException(
                    $"No ductus available in any mode for {function}" +
                    (genre is null ? "" : $" / genre={genre}"));

            return WeightedDraw(crossMode, weights, modeNumber, function, genre);
        }

        // Shared weighted-draw used by both Select and SelectWithModeRelaxation so the
        // β path inherits the same effective-weight semantics (Ductus.Weight × evidence multiplier).
        private Ductus WeightedDraw(
            IReadOnlyList<Ductus> candidates,
            EvidenceWeights weights,
            int requestedMode,
            ModalFunction function,
            GenreTag? genre)
        {
            var effectiveWeights = new double[candidates.Count];
            double total = 0.0;
            for (int i = 0; i < candidates.Count; i++)
            {
                var w = candidates[i].Weight * weights.For(candidates[i].EvidenceClass);
                if (w < 0) w = 0;
                effectiveWeights[i] = w;
                total += w;
            }

            if (total <= 0)
                throw new InvalidOperationException(
                    $"All candidate ductus for mode {requestedMode} / {function}" +
                    (genre is null ? "" : $" / genre={genre}") +
                    " have zero effective weight under the given EvidenceWeights.");

            var draw = _rng.NextDouble() * total;
            double running = 0.0;
            for (int i = 0; i < candidates.Count; i++)
            {
                running += effectiveWeights[i];
                if (draw <= running) return candidates[i];
            }
            for (int i = candidates.Count - 1; i >= 0; i--)
                if (effectiveWeights[i] > 0) return candidates[i];

            throw new InvalidOperationException("Selector failed to pick a candidate (unreachable).");
        }
    }
}
