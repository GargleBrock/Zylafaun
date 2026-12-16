using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.DataAnalytics.Analysis;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Corpus.FlatInference;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    public sealed class CantusIndexCentoFragmentSource : ICentoFragmentSource
    {
        private readonly CantusFunctionalIndex _index;
        private readonly CantusMelodyCorpusIndex _melodyIndex;
        private readonly CantusMelodyCorpus _melodies;

        // Built once at construction time. GetFragments is called on every
        // descriptor-ranked centonization lookup, so rebuilding this dictionary
        // on each call would dominate hot-path cost as call volume grows.
        private readonly ImmutableDictionary<string, CantusMelodyEntry> _melodiesById;

        public CantusIndexCentoFragmentSource(CantusFunctionalIndex index, CantusMelodyCorpus melodies)
        {
            _index = index ?? throw new ArgumentNullException(nameof(index));
            _melodies = melodies ?? throw new ArgumentNullException(nameof(melodies));
            _melodyIndex = new CantusMelodyCorpusIndex(melodies);
            _melodiesById = _melodies.Melodies.ToImmutableDictionary(m => m.MelodyId, StringComparer.Ordinal);
        }

        public IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind)
        {
            var modeBucket = _index.Modes.FirstOrDefault(m => m.Mode == mode);
            if (modeBucket == null) return Enumerable.Empty<CentoFragment>();

            var funcBucket = modeBucket.Functions.FirstOrDefault(f => f.Kind == kind);
            if (funcBucket == null || funcBucket.Items.IsDefaultOrEmpty)
                return Enumerable.Empty<CentoFragment>();

            var byId = _melodiesById;

            return funcBucket.Items
                .Select(item => TryMakeFragment(mode, kind, item, byId))
                .Where(f => f != null)!
                .Select(f => f!);
        }

        // CONTRACT: This is a corpus-backed construction path, so it MUST go through
        // VolpianoIndexMapService.Instance to convert the PitchIndexRange into a
        // VolpianoCharRange. The shared singleton's per-MelodyId cache is what keeps
        // index-map construction amortized across the many fragment lookups that
        // centonization performs at runtime — bypassing it (e.g. by slicing
        // melody.Raw directly using PitchIndexRange offsets) would both be incorrect
        // (pitch indices ≠ char indices) AND would defeat the cache.
        //
        // NOTE on cache key safety: VolpianoIndexMapService keys its cache by MelodyId.
        // If two CantusAnnotatedMelodyEntry instances ever shared a MelodyId but
        // differed in Raw, the cache would serve a stale map. The current corpus
        // does not allow that, but the assumption is documented here for posterity.
        private static CentoFragment? TryMakeFragment(
            int mode,
            CantusFunctionalKind kind,
            CantusFunctionalIndexItem item,
            ImmutableDictionary<string, CantusMelodyEntry> byId)
        {
            if (!byId.TryGetValue(item.MelodyId, out var melody)) return null;
            if (!item.Range.IsValid) return null;

            int start = item.Range.StartIndex;
            int end = item.Range.EndIndex;

            if (start < 0 || end > melody.RelativeSteps.Length || end <= start) return null;

            var fragment = melody.RelativeSteps.Skip(start).Take(end - start).ToImmutableArray();
            if (fragment.IsDefaultOrEmpty) return null;

            // Build an ephemeral CantusAnnotatedMelodyEntry view so we can use the
            // index-map service. MelodyId/Mode/Raw/Pitches are the only fields the
            // service touches; Segments are irrelevant for range conversion.
            var annotated = new CantusAnnotatedMelodyEntry(
                MelodyId: melody.MelodyId,
                Mode: melody.Mode,
                Raw: melody.Raw ?? string.Empty,
                Pitches: melody.RelativeSteps,
                Segments: ImmutableArray<CantusFunctionalSegment>.Empty);

            var pitchRange = new PitchIndexRange(start, end);

            string volpianoSlice = string.Empty;
            ImmutableArray<byte> leadingDashCounts = ImmutableArray<byte>.Empty;

            // MUST go through VolpianoIndexMapService.Instance — see contract above.
            var indexMap = VolpianoIndexMapService.Instance;
            if (indexMap.TryConvert(annotated, pitchRange, out var charRange)
                && charRange.IsValid
                && charRange.EndIndex <= annotated.Raw.Length)
            {
                volpianoSlice = annotated.Raw.Substring(charRange.StartIndex, charRange.Length);
                // Derive dash counts directly from the span table — no second walk
                // of the slice. spans[i].CharStart already includes the leading dash
                // run, so (CharEnd - CharStart - pitchGlyphWidth) is the dash count.
                var spans = indexMap.GetPitchToCharSpanMap(annotated);
                leadingDashCounts = ComputeLeadingDashCountsFromSpans(spans, pitchRange, fragment.Length);
            }
            else
            {
                // Fall back to a length-aligned zero-filled array so the 1:1 invariant
                // with Degrees is preserved even when Volpiano slicing fails.
                leadingDashCounts = ImmutableArray.Create(new byte[fragment.Length]);
            }

            // D235(1): per-note stored color, sliced from the WHOLE source
            // melody's class array (the inference window crosses the fragment's
            // boundaries, so it cannot be recomputed from the slice later).
            // Sliceable only when the class array is index-aligned with
            // RelativeSteps; on a mismatch (the recovered punctuated-clef
            // entries until corpus regeneration) the fragment carries no color.
            var sourceClasses = VolpianoFlatMapService.Instance.GetFlatClasses(melody);
            var flatClasses = sourceClasses.Length == melody.RelativeSteps.Length
                ? ImmutableArray.CreateRange(sourceClasses.Skip(start).Take(end - start))
                : ImmutableArray.Create(new StoredFlatClass[fragment.Length]);

            return new CentoFragment(
                Mode: mode,
                Kind: kind,
                Id: $"cantus:{item.MelodyId}:{item.Range}",
                Label: item.MelodyId,
                Degrees: fragment,
                Volpiano: volpianoSlice,
                LeadingDashCounts: leadingDashCounts,
                SourceMelodyId: melody.MelodyId,
                SourcePitchRange: pitchRange,
                FlatClasses: flatClasses);
        }

        /// <summary>
        /// Derive per-note leading-dash counts from the parser's span table for the
        /// given pitch range. Result is length-aligned 1:1 with <paramref name="pitchCount"/>.
        /// Each <see cref="VolpianoPitchCharSpan"/> carries the dash run the melody
        /// parser's walk counted before its note (<see cref="VolpianoPitchCharSpan.LeadingDashes"/>,
        /// D465 third amendment: a division mark counts three, a flat sign inside the run
        /// does not break it). Bytes saturate at 255 (in practice dash runs are tiny).
        /// Falls back to zero for any out-of-bounds index.
        /// </summary>
        private static ImmutableArray<byte> ComputeLeadingDashCountsFromSpans(
            ImmutableArray<VolpianoPitchCharSpan> spans,
            PitchIndexRange pitchRange,
            int pitchCount)
        {
            var builder = ImmutableArray.CreateBuilder<byte>(pitchCount);

            for (int i = 0; i < pitchCount; i++)
            {
                int pitchIdx = pitchRange.StartIndex + i;
                if (pitchIdx < 0 || pitchIdx >= spans.Length)
                {
                    builder.Add(0);
                    continue;
                }

                int dashRun = spans[pitchIdx].LeadingDashes;
                if (dashRun < 0) dashRun = 0;
                if (dashRun > 255) dashRun = 255;
                builder.Add((byte)dashRun);
            }

            return builder.MoveToImmutable();
        }
    }
}
