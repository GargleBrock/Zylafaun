using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    // ─────────────────────────────────────────────────────────────────────────
    // The free voice's OWN phrase partition (ISS-087 — larger temporal structures).
    //
    // Until now the composed side's phrase division was an INCIDENTAL byproduct of the
    // commissioning loop: the caller was handed one CF form-leaf at a time, and each
    // commissioned span became a phrase. So the free voice's phrase boundaries WERE the
    // cantus firmus's leaf boundaries — borrowed geometry, not the free voice's own.
    //
    // This planner relocates that authority to the free voice. The phrase boundaries are
    // now a FORWARD decision made HERE, on the composed side, and the realized notes are
    // merely ASSIGNED to phrases by onset position. That distinction is the whole point:
    //   • Deciding boundaries forward, then placing notes = generation provenance (allowed).
    //   • Reading the realized notes to INFER where phrases fall = surface inference,
    //     which IDIOM_FORM_SURFACE_MODEL §0 forbids. This planner never does that — the
    //     notes never decide a boundary, they only land inside boundaries already owned.
    //
    // TODAY the only policy is MIRROR: the boundaries are taken from the CF's own phrase
    // spans, so the partition still coincides with the given side's. Output is unchanged.
    // But the partition is no longer welded to the commissioning grid — it is a first-class
    // object on the free voice, and THIS is the single seam where the spans will later
    // diverge (the Palestrina seamless join: a free-voice phrase launching before the CF's
    // cadence lands, so its boundary crosses the CF's). Divergence = a new policy here; it
    // needs nothing else in the pipeline to move.
    //
    // Pure: no UI, no generation, no playback. Chronons throughout.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Decides the free voice's own phrase partition and groups its realized notes into
    /// phrases accordingly. The boundaries are chosen forward (today: mirror the cantus
    /// firmus's phrase spans); notes are assigned to a phrase by which boundary span their
    /// onset falls in. This is the seam where the free voice's division will later diverge
    /// from the given voice's.
    /// </summary>
    public static class FreeVoicePhrasePlanner
    {
        /// <summary>An owned phrase boundary in absolute chronons: <c>[Start, End)</c>.</summary>
        public readonly record struct PhraseBoundary(ulong Start, ulong End);

        /// <summary>
        /// Group <paramref name="freeVoice"/> (the realized free-voice events, absolute
        /// chronons) into the free voice's own phrases, one group per boundary in
        /// <paramref name="boundaries"/> that catches at least one note's onset. Boundaries
        /// are consumed in order; each note is assigned to the boundary whose half-open span
        /// contains its onset. Empty boundaries yield no group (they are not phrases of the
        /// realized voice). Returns groups in boundary order, each internally ordered by onset.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<VoiceEvent>> Plan(
            IReadOnlyList<VoiceEvent> freeVoice,
            IReadOnlyList<PhraseBoundary> boundaries)
        {
            if (freeVoice is null) throw new ArgumentNullException(nameof(freeVoice));
            if (boundaries is null) throw new ArgumentNullException(nameof(boundaries));

            var ordered = freeVoice.OrderBy(e => e.StartChronons).ToList();
            var phrases = new List<IReadOnlyList<VoiceEvent>>(boundaries.Count);

            foreach (var b in boundaries)
            {
                var group = ordered
                    .Where(ev => ev.StartChronons >= 0
                                 && (ulong)ev.StartChronons >= b.Start
                                 && (ulong)ev.StartChronons < b.End)
                    .ToList();
                if (group.Count > 0)
                    phrases.Add(group);
            }

            return phrases;
        }

        /// <summary>
        /// The MIRROR policy: take the free voice's phrase boundaries to be exactly the
        /// given voice's phrase spans (<paramref name="cfPhraseSpans"/>). This is the current
        /// default — the two sides' divisions coincide — and the point at which a divergent
        /// policy (dovetailed joins that cross the CF's cadence) will replace it.
        /// </summary>
        public static IReadOnlyList<PhraseBoundary> MirrorBoundaries(
            IReadOnlyList<PhraseBoundary> cfPhraseSpans)
        {
            if (cfPhraseSpans is null) throw new ArgumentNullException(nameof(cfPhraseSpans));
            return cfPhraseSpans.ToList();
        }
    }
}
