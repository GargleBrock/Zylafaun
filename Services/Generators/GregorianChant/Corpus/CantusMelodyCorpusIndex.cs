using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public sealed class CantusMelodyCorpusIndex
    {
        private readonly ImmutableArray<CantusMelodyEntry> _melodies;
        private readonly ImmutableDictionary<int, ImmutableArray<CantusMelodyEntry>> _byMode;

        public CantusMelodyCorpusIndex(CantusMelodyCorpus corpus)
        {
            if (corpus == null) throw new ArgumentNullException(nameof(corpus));
            _melodies = corpus.Melodies;

            _byMode = corpus.Melodies
                .GroupBy(m => m.Mode)
                .ToImmutableDictionary(g => g.Key, g => g.ToImmutableArray());
        }

        public int Count => _melodies.Length;

        public IEnumerable<CantusMelodyEntry> Query(int mode, int? targetLength = null, int tolerance = 8, int max = 256)
        {
            if (mode < 1 || mode > 8) return Enumerable.Empty<CantusMelodyEntry>();
            if (!_byMode.TryGetValue(mode, out var list) || list.IsDefaultOrEmpty)
                return Enumerable.Empty<CantusMelodyEntry>();

            IEnumerable<CantusMelodyEntry> q = list;

            if (targetLength.HasValue && targetLength.Value > 0)
            {
                int t = targetLength.Value;
                int tol = Math.Max(0, tolerance);
                q = q.Where(m => Math.Abs(m.RelativeSteps.Length - t) <= tol)
                     .OrderBy(m => Math.Abs(m.RelativeSteps.Length - t));
            }

            return q.Take(Math.Max(1, max));
        }
    }
}
