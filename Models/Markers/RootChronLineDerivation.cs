using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// One meter-region: a maximal span over which every voice's meter is unchanged, together with the
    /// distinct bar lengths (chronons) active in it. <see cref="EndChronon"/> is exclusive — it is the next
    /// region's start.
    /// </summary>
    public readonly record struct MeterRegion(ulong StartChronon, ulong EndChronon, IReadOnlyList<ulong> BarLengths);

    /// <summary>
    /// The determinate root-ChronLine algorithm (see CONTEXT_META_MARKERS_DESIGN.md, "root ChronLines").
    ///
    /// <para>Given the meters active in a region, the root ChronLine interval is the <b>least common
    /// multiple of the bar lengths in chronons</b> — the smallest span after which every voice's barline
    /// lands on the same chronon again. A root line is therefore a barline in EVERY voice at once; no meter
    /// is chosen as "master". Monometric music is the degenerate case: the LCM of one bar length is that
    /// bar length, so the root ChronLine coincides with the barline.</para>
    ///
    /// <para>Segmentation convention (load-bearing): a meter change starts a new bar in every voice, so all
    /// voices are in phase at each region start and lines fall at regionStart + n·LCM. If the LCM exceeds
    /// the region length, the region simply has no interior root line — the voices genuinely never
    /// resynchronize there; the region boundaries remain the only root lines. Deterministic throughout:
    /// order of voices never matters.</para>
    ///
    /// <para>Everything here is pure arithmetic over the meters, so root lines are Derived — regenerated on
    /// demand, never persisted (only authored root markers persist).</para>
    /// </summary>
    public static class RootChronLineDerivation
    {
        // ─────────── exact bar arithmetic ───────────

        /// <summary>
        /// Exact bar length of a time signature in chronons: wholeNote × numerator / denominator.
        /// The chronon resolution (2^8·3·5·7·11·13·17·19·23 per whole note) divides all standard
        /// denominators; a denominator it cannot divide exactly is rejected rather than rounded.
        /// </summary>
        public static ulong BarLengthChronons(TimeSignature signature)
        {
            if (signature.Numerator <= 0 || signature.Denominator <= 0)
                throw new ArgumentOutOfRangeException(nameof(signature), $"Time signature {signature} must be positive.");

            ulong whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            ulong den = (ulong)signature.Denominator;
            if (whole % den != 0)
                throw new ArgumentException($"Denominator {signature.Denominator} does not divide the chronon whole note exactly.", nameof(signature));

            return checked(whole / den * (ulong)signature.Numerator);
        }

        /// <summary>Greatest common divisor (Euclid). Gcd(x, 0) == x.</summary>
        public static ulong Gcd(ulong a, ulong b)
        {
            while (b != 0)
            {
                (a, b) = (b, a % b);
            }
            return a;
        }

        /// <summary>Least common multiple, overflow-checked.</summary>
        public static ulong Lcm(ulong a, ulong b)
        {
            if (a == 0 || b == 0)
                throw new ArgumentOutOfRangeException(a == 0 ? nameof(a) : nameof(b), "LCM operands must be nonzero.");
            return checked(a / Gcd(a, b) * b);
        }

        /// <summary>
        /// The synchronization interval of a set of bar lengths: the LCM of the distinct values — the
        /// smallest span after which every voice's barline coincides again.
        /// </summary>
        public static ulong SyncIntervalChronons(IEnumerable<ulong> barLengths)
        {
            ulong result = 0;
            foreach (var length in barLengths.Distinct())
            {
                result = result == 0 ? length : Lcm(result, length);
            }
            if (result == 0)
                throw new ArgumentException("At least one bar length is required.", nameof(barLengths));
            return result;
        }

        /// <summary>Convenience: synchronization interval straight from time signatures.</summary>
        public static ulong SyncIntervalChronons(IEnumerable<TimeSignature> signatures)
            => SyncIntervalChronons(signatures.Select(BarLengthChronons));

        // ─────────── region segmentation ───────────

        /// <summary>
        /// Segments the timeline into meter-regions from per-voice meter timelines. Each voice timeline is
        /// a chronologically sorted list of (start chronon, bar length): the bar length governs from its
        /// start until the voice's next entry. Region boundaries fall at every chronon where ANY voice's
        /// meter changes; within a region each voice contributes its active bar length. Voices whose
        /// timeline has not begun yet contribute nothing in that region. Symmetric in voice order.
        /// </summary>
        public static List<MeterRegion> SegmentRegions(
            IReadOnlyList<IReadOnlyList<(ulong StartChronon, ulong BarLengthChronons)>> voiceTimelines,
            ulong endChronon)
        {
            if (voiceTimelines == null || voiceTimelines.Count == 0)
                throw new ArgumentException("At least one voice timeline is required.", nameof(voiceTimelines));

            foreach (var timeline in voiceTimelines)
            {
                if (timeline == null || timeline.Count == 0)
                    throw new ArgumentException("Every voice timeline must have at least one meter entry.", nameof(voiceTimelines));
                for (int i = 1; i < timeline.Count; i++)
                    if (timeline[i].StartChronon <= timeline[i - 1].StartChronon)
                        throw new ArgumentException("Voice timelines must be strictly chronological.", nameof(voiceTimelines));
                foreach (var entry in timeline)
                    if (entry.BarLengthChronons == 0)
                        throw new ArgumentException("Bar lengths must be nonzero.", nameof(voiceTimelines));
            }

            var boundaries = voiceTimelines
                .SelectMany(t => t.Select(e => e.StartChronon))
                .Where(c => c < endChronon)
                .Distinct()
                .OrderBy(c => c)
                .ToList();

            var regions = new List<MeterRegion>(boundaries.Count);
            for (int i = 0; i < boundaries.Count; i++)
            {
                ulong start = boundaries[i];
                ulong end = i + 1 < boundaries.Count ? boundaries[i + 1] : endChronon;

                var active = new List<ulong>();
                foreach (var timeline in voiceTimelines)
                {
                    // The entry in force at `start`: the latest entry starting at or before it.
                    ulong? barLength = null;
                    foreach (var entry in timeline)
                    {
                        if (entry.StartChronon > start) break;
                        barLength = entry.BarLengthChronons;
                    }
                    if (barLength.HasValue)
                        active.Add(barLength.Value);
                }

                if (active.Count > 0)
                    regions.Add(new MeterRegion(start, end, active.Distinct().OrderBy(x => x).ToList()));
            }

            return regions;
        }

        // ─────────── root-line derivation ───────────

        /// <summary>
        /// The root-line chronons of one region: regionStart + n·LCM(bar lengths) for n = 0, 1, 2, …
        /// strictly below the region end (the end is the next region's start and is emitted as that
        /// region's n = 0; the absolute composition end is not a line). If the LCM exceeds the region
        /// length, only the region start is returned — those voices never resynchronize inside the region.
        /// </summary>
        public static List<ulong> DeriveChronons(MeterRegion region)
        {
            ulong interval = SyncIntervalChronons(region.BarLengths);
            var chronons = new List<ulong>();
            for (ulong t = region.StartChronon; t < region.EndChronon; t = checked(t + interval))
                chronons.Add(t);
            return chronons;
        }

        /// <summary>
        /// Full derivation: per-voice meter timelines → segmented regions → <see cref="ZyRootLine"/>
        /// objects on the root channel, in chronological order. Purely derived output — call again after
        /// any meter change; never persist the result.
        /// </summary>
        public static List<ZyRootLine> DeriveRootLines(
            IReadOnlyList<IReadOnlyList<(ulong StartChronon, ulong BarLengthChronons)>> voiceTimelines,
            ulong endChronon,
            int rootChannelIndex)
        {
            var lines = new List<ZyRootLine>();
            foreach (var region in SegmentRegions(voiceTimelines, endChronon))
            {
                ulong interval = SyncIntervalChronons(region.BarLengths);
                foreach (var chronon in DeriveChronons(region))
                {
                    var line = new ZyRootLine(chronon, interval, rootChannelIndex)
                    {
                        AbsoluteStartTime = chronon
                    };
                    lines.Add(line);
                }
            }
            return lines;
        }

        /// <summary>
        /// Convenience for today's monometric document shape: derives root lines from a contiguous measure
        /// list, reading each measure's bar length from its <see cref="Measure.Duration"/> (the meter's
        /// exact chronon length). One voice timeline, segmented where the bar length changes — so the root
        /// lines land on every barline, per the degenerate case.
        /// </summary>
        public static List<ZyRootLine> DeriveRootLines(IReadOnlyList<Measure> measures, int rootChannelIndex)
        {
            if (measures == null || measures.Count == 0)
                return new List<ZyRootLine>();

            var timeline = new List<(ulong StartChronon, ulong BarLengthChronons)>();
            foreach (var measure in measures)
            {
                if (timeline.Count == 0 || timeline[^1].BarLengthChronons != measure.Duration)
                    timeline.Add((measure.StartTime, measure.Duration));
            }

            ulong endChronon = measures[^1].EndTime;
            return DeriveRootLines(new[] { (IReadOnlyList<(ulong, ulong)>)timeline }, endChronon, rootChannelIndex);
        }
    }
}
