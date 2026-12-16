using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed class CantusCorpusCandidateProposer
    {
        private readonly CantusMelodyCorpusIndex _index;
        private readonly ConstraintFilter _constraintFilter;

        public CantusCorpusCandidateProposer(CantusMelodyCorpusIndex index, ConstraintFilter constraintFilter)
        {
            _index = index ?? throw new ArgumentNullException(nameof(index));
            _constraintFilter = constraintFilter ?? throw new ArgumentNullException(nameof(constraintFilter));
        }

        public bool TryGetAcceptableMelody(
            int mode,
            int targetNoteCount,
            Random rng,
            out ImmutableArray<int> degrees,
            out string sourceMelodyId,
            int maxCandidatesToConsider = 2048)
        {
            return TryGetAcceptableMelody(
                mode,
                targetNoteCount,
                rng,
                excludeMelodyIds: null,
                out degrees,
                out sourceMelodyId,
                maxCandidatesToConsider);
        }

        public bool TryGetAcceptableMelody(
            int mode,
            int targetNoteCount,
            Random rng,
            ISet<string>? excludeMelodyIds,
            out ImmutableArray<int> degrees,
            out string sourceMelodyId,
            int maxCandidatesToConsider = 2048)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));

            degrees = ImmutableArray<int>.Empty;
            sourceMelodyId = string.Empty;

            var tolerances = new[] { 0, 2, 5, 8, 12, 20 };

            List<(ImmutableArray<int> Degrees, string MelodyId)> acceptable = new();

            foreach (var tol in tolerances)
            {
                acceptable.Clear();

                foreach (var entry in _index.Query(mode, targetNoteCount, tolerance: tol, max: maxCandidatesToConsider))
                {
                    if (excludeMelodyIds != null && excludeMelodyIds.Contains(entry.MelodyId))
                        continue;

                    var abs = ToAbsoluteDegrees(entry.RelativeSteps);
                    if (abs.IsDefaultOrEmpty) continue;

                    if (PassesConstraints(abs))
                        acceptable.Add((abs, entry.MelodyId));
                }

                if (acceptable.Count > 0)
                    break;
            }

            if (acceptable.Count == 0)
                return false;

            var pick = acceptable[rng.Next(acceptable.Count)];
            degrees = pick.Degrees;
            sourceMelodyId = pick.MelodyId;
            return true;
        }

        // Backward-compatible overload for any existing callers.
        public bool TryGetAcceptableMelody(int mode, int targetNoteCount, out ImmutableArray<int> degrees, out string sourceMelodyId)
        {
            return TryGetAcceptableMelody(
                mode,
                targetNoteCount,
                rng: new Random(0),
                out degrees,
                out sourceMelodyId);
        }

        private bool PassesConstraints(ImmutableArray<int> degrees)
        {
            var ctx = new StochasticChantPitchContext
            {
                History = new List<int>()
            };

            foreach (var cand in degrees)
            {
                if (ctx.History.Count == 0)
                {
                    ctx.History.Add(cand);
                    continue;
                }

                if (!_constraintFilter.IsValidCandidate(cand, ctx, out _))
                    return false;

                ctx.History.Add(cand);
            }

            return true;
        }

        private static ImmutableArray<int> ToAbsoluteDegrees(ImmutableArray<int> relativeSteps)
        {
            if (relativeSteps.IsDefaultOrEmpty) return ImmutableArray<int>.Empty;

            var abs = new int[relativeSteps.Length];
            int cur = 0;
            abs[0] = 0;
            for (int i = 1; i < relativeSteps.Length; i++)
            {
                cur += relativeSteps[i];
                abs[i] = cur;
            }
            return abs.ToImmutableArray();
        }
    }
}
