using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The idiot caller: the most mindless possible client of the technician.
    //
    // It knows NO music theory of its own — not consonance, not motion, not mode,
    // not cadence. Its entire contribution is to PROPOSE candidate notes (every
    // pitch in the free voice's ambitus) and submit each to the technician. Having
    // no aesthetic basis on which to choose, it falls back on the one crude
    // stand-in available to something with no taste: "lowest technical penalty
    // wins." It keeps the technically cleanest note at each onset and moves on.
    //
    // Two things to be honest about:
    //   • The "lowest penalty wins" rule is itself the only aesthetic decision in
    //     the whole thing, and it lives HERE, in the caller — not in the
    //     technician, which merely scores. Swap this caller for one with taste and
    //     the same technician serves a very different musician.
    //   • This is greedy and local (left-to-right, one onset at a time). It does
    //     not look ahead or shape the line as a whole — it just picks the cleanest
    //     next note given what came before. That is deliberate: it mirrors exactly
    //     how the pure engine walks, so it is a faithful "idiot" baseline.
    //
    // Pure: no UI, no blackboard, no asset I/O. Chronons for timing, MIDI pitches
    // for notes. Deterministic for a fixed seed.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A taste-less generator that produces a free voice by submitting every
    /// ambitus pitch to a <see cref="CounterpointTechnician"/> at each onset and
    /// keeping the lowest-penalty one. All musical judgement is the technician's;
    /// the only "aesthetic" here is the tie-break rule "cleanest wins."
    /// </summary>
    public sealed class IdiotCaller
    {
        private readonly CounterpointTechnician _technician;

        /// <summary>Create an idiot caller that defers every judgement to <paramref name="technician"/>.</summary>
        public IdiotCaller(CounterpointTechnician technician) => _technician = technician;

        /// <summary>
        /// Generate a free voice against <paramref name="given"/> by asking the
        /// technician, at each onset, which ambitus pitch strains the rules least.
        /// Deterministic for a fixed <paramref name="seed"/>; ties are broken by a
        /// tiny seeded jitter so equal-penalty candidates resolve consistently.
        /// </summary>
        public GenerationOutcome Generate(
            GivenVoice given,
            TextureTopology topology,
            RuleWeights weights,
            ModeContext mode,
            long seed)
        {
            var violations = new List<RuleViolation>();
            var cf = given.Notes;
            if (cf.Count == 0)
                return new GenerationOutcome(new List<VoiceEvent>(), violations);

            // Where the free voice lives — same resolution the engine uses.
            var freeNode = topology.Voices.FirstOrDefault(v => v.Kind == VoiceKind.Free);
            Ambitus ambitus = freeNode is not null
                ? freeNode.Range
                : _technician.Idiom.AmbitusFor(VoiceKind.Free, mode);

            int ambitusCentre = (ambitus.Lowest + ambitus.Highest) / 2;
            bool freeIsUpper = ambitusCentre >= cf[0].Pitch;

            var rng = new System.Random(unchecked((int)seed));
            var result = new List<VoiceEvent>(cf.Count);
            int? prevFreePitch = null;
            int? prevPrevFreePitch = null; // treatment grammar: device identification looks two back
            int? prevCfPitch = null;

            for (int i = 0; i < cf.Count; i++)
            {
                var cfNote = cf[i];
                int bestPitch = ProposeAndPick(
                    cfPitch: cfNote.Pitch,
                    prevCfPitch: prevCfPitch,
                    prevFreePitch: prevFreePitch,
                    prevPrevFreePitch: prevPrevFreePitch,
                    nextCfPitch: i + 1 < cf.Count ? cf[i + 1].Pitch : null,
                    freeIsUpper: freeIsUpper,
                    isFirst: i == 0,
                    isLast: i == cf.Count - 1,
                    isPenultimate: i == cf.Count - 2,
                    ambitus: ambitus,
                    mode: mode,
                    weights: weights,
                    rng: rng,
                    atIndex: i,
                    incurred: out var incurred);

                violations.AddRange(incurred);
                result.Add(new VoiceEvent(cfNote.StartChronons, cfNote.LengthChronons, bestPitch));
                prevPrevFreePitch = prevFreePitch;
                prevFreePitch = bestPitch;
                prevCfPitch = cfNote.Pitch;
            }

            return new GenerationOutcome(result, violations);
        }

        /// <summary>
        /// Propose every pitch in the ambitus, ask the technician what it thinks of
        /// each, and keep the lowest-penalty one. The strains attributed to the
        /// winner are returned via <paramref name="incurred"/> with their onset
        /// index stamped in. This is the whole "generator": enumerate and defer.
        /// </summary>
        private int ProposeAndPick(
            int cfPitch, int? prevCfPitch, int? prevFreePitch, int? prevPrevFreePitch,
            int? nextCfPitch,
            bool freeIsUpper, bool isFirst, bool isLast, bool isPenultimate,
            Ambitus ambitus, ModeContext mode, RuleWeights weights,
            System.Random rng, int atIndex, out List<RuleViolation> incurred)
        {
            double bestScore = double.PositiveInfinity;
            int bestPitch = ambitus.Lowest;
            IReadOnlyList<RuleViolation> bestViolations = System.Array.Empty<RuleViolation>();
            const double tieBreak = 1e-6;

            for (int candidate = ambitus.Lowest; candidate <= ambitus.Highest; candidate++)
            {
                var verdict = _technician.Assess(
                    candidatePitch: candidate,
                    cfPitch: cfPitch,
                    prevCfPitch: prevCfPitch,
                    prevFreePitch: prevFreePitch,
                    prevPrevFreePitch: prevPrevFreePitch,
                    nextCfPitch: nextCfPitch,
                    freeIsUpper: freeIsUpper,
                    isFirst: isFirst,
                    isLast: isLast,
                    isPenultimate: isPenultimate,
                    mode: mode,
                    weights: weights,
                    // The idiot caller writes one note per given note — 1:1 by
                    // construction, so the first-species license refusal applies
                    // (ISS-127 fix (a), D70).
                    isFirstSpecies: true);

                double jittered = verdict.TotalPenalty + rng.NextDouble() * tieBreak;
                if (jittered < bestScore)
                {
                    bestScore = jittered;
                    bestPitch = candidate;
                    bestViolations = verdict.Violations;
                }
            }

            incurred = new List<RuleViolation>(bestViolations.Count);
            foreach (var v in bestViolations)
                incurred.Add(v with { AtIndex = atIndex });
            return bestPitch;
        }
    }
}
