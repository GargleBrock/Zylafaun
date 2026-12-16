using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// The cached per-melody flat map (ISS-188 Step C, 2026-08-25): which note
    /// indices of a corpus melody a written flat sign governs, derived on demand
    /// from the entry's stored Raw Volpiano string by
    /// <see cref="CantusMelodyParser.FlattedNoteIndices"/> — since D575 (2026-12-12)
    /// with the sign reaching to its staff line's end, and in a melody with no
    /// staff-line ends (the built-in catalogue has none) to the melody's end; before,
    /// under the word-scope rule of 2026-08-25. No schema change and no corpus
    /// regeneration: Raw is already shipped verbatim in every entry.
    /// <para>Indices are positions into <see cref="CantusMelodyEntry.RelativeSteps"/>
    /// and are therefore unaffected by degree re-basing (the D232 mode-0
    /// final-equals-last-note re-derivation shifts values, never positions).</para>
    /// <para>Sparse by nature: only ~10% of corpus entries carry any flat sign,
    /// and the ABSENCE of a flag is NOT evidence of B♮ — transcribers mark only
    /// what their source shows. Callers wanting likely-but-unmarked flats wait
    /// on the ISS-189 inference engine.</para>
    /// </summary>
    public sealed class VolpianoFlatMapService
    {
        /// <summary>Process-wide shared instance with a shared cache.</summary>
        public static VolpianoFlatMapService Instance { get; } = new VolpianoFlatMapService();

        private readonly ConcurrentDictionary<string, CachedFlats> _cache
            = new(StringComparer.Ordinal);

        private readonly record struct CachedFlats(string Raw, ImmutableArray<int> FlattedNoteIndices);

        /// <summary>
        /// The note indices a written flat governs in <paramref name="entry"/>,
        /// empty for the ~90% of melodies with no flat sign. Cached by MelodyId;
        /// per the corpus contract a MelodyId names one Raw string — if two
        /// entries disagree, the map is recomputed against the incoming Raw and
        /// one Inspector-log line reports the contract violation.
        /// </summary>
        public ImmutableArray<int> GetFlattedNoteIndices(CantusMelodyEntry entry)
        {
            if (entry is null) throw new ArgumentNullException(nameof(entry));

            string raw = entry.Raw ?? string.Empty;
            if (string.IsNullOrEmpty(entry.MelodyId))
                return CantusMelodyParser.FlattedNoteIndices(raw);

            var cached = _cache.GetOrAdd(
                entry.MelodyId,
                static (_, state) => new CachedFlats(state, CantusMelodyParser.FlattedNoteIndices(state)),
                raw);

            if (!string.Equals(cached.Raw, raw, StringComparison.Ordinal))
            {
                TraceLogger.LogInspectorEvent("FlatMap",
                    $"MelodyId '{entry.MelodyId}' seen with two different Raw strings; flat map recomputed against the incoming one.");
                var fresh = new CachedFlats(raw, CantusMelodyParser.FlattedNoteIndices(raw));
                _cache[entry.MelodyId] = fresh;
                return fresh.FlattedNoteIndices;
            }

            return cached.FlattedNoteIndices;
        }

        private readonly ConcurrentDictionary<string, CachedClasses> _classCache
            = new(StringComparer.Ordinal);

        private readonly record struct CachedClasses(
            string Raw, ImmutableArray<FlatInference.StoredFlatClass> Classes);

        /// <summary>
        /// The per-note <see cref="FlatInference.StoredFlatClass"/> array for
        /// <paramref name="entry"/> (D235(1)) — marked flats, D233-consumable
        /// inferred flats, Undecided for other B notes, None elsewhere — computed
        /// by <see cref="FlatInference.FlatColorMeasurement.ClassesOf"/> on a
        /// fresh parse of Raw and cached by MelodyId with the same Raw-equality
        /// contract check as the flat map above. Index-aligned with the fresh
        /// parse's note order; callers slicing against a stored degree array
        /// MUST verify the lengths agree and carry no color on a mismatch.
        /// </summary>
        public ImmutableArray<FlatInference.StoredFlatClass> GetFlatClasses(CantusMelodyEntry entry)
        {
            if (entry is null) throw new ArgumentNullException(nameof(entry));

            string raw = entry.Raw ?? string.Empty;
            if (string.IsNullOrEmpty(entry.MelodyId))
                return FlatInference.FlatColorMeasurement.ClassesOf(entry);

            var cached = _classCache.GetOrAdd(
                entry.MelodyId,
                static (_, state) => new CachedClasses(
                    state.Raw ?? string.Empty, FlatInference.FlatColorMeasurement.ClassesOf(state)),
                entry);

            if (!string.Equals(cached.Raw, raw, StringComparison.Ordinal))
            {
                TraceLogger.LogInspectorEvent("FlatMap",
                    $"MelodyId '{entry.MelodyId}' seen with two different Raw strings; flat classes recomputed against the incoming one.");
                var fresh = new CachedClasses(raw, FlatInference.FlatColorMeasurement.ClassesOf(entry));
                _classCache[entry.MelodyId] = fresh;
                return fresh.Classes;
            }

            return cached.Classes;
        }
    }
}
