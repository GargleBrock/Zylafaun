using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The technician: the idiom's rule-scoring, surfaced as a DIRECT, single-note
    // evaluator.
    //
    // The technician knows technique and nothing else. It has no aesthetics, no
    // sense of beauty, no notion of the phrase as a whole, and — crucially — it
    // NEVER CHOOSES a note. You hand it a context and one candidate note; it hands
    // back the verdict: how much that note strains the given contrapuntal system,
    // and exactly which rules it strains and by how much.
    //
    // Choosing which note to actually use is an aesthetic act. It lives ABOVE the
    // technician (with the composer, a taste-less caller, or a future taste model),
    // never inside it. The technician only ever answers about one note at a time.
    //
    // This is deliberately a thin, honest wrapper over IIdiomRuleset.Score — the
    // same call the engine makes internally per candidate. Exposing it as a
    // first-class evaluator is the whole point: the score is a METER, not a judge.
    // A high penalty means "technically strained under THIS system and THESE
    // tunings," never "musically wrong."
    //
    // Pure: no UI, no blackboard, no asset I/O. Pitch + position only; timing is
    // carried in chronons by the note types the caller operates on.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The technician's verdict on ONE candidate note: the total weighted penalty
    /// under the idiom and per-rule tunings, plus the individual rule strains that
    /// produced it. Lower is technically cleaner. A zero penalty means the note
    /// strains no rule the tunings care about — not that it is "good."
    /// </summary>
    public readonly record struct TechnicalVerdict(
        double TotalPenalty,
        IReadOnlyList<RuleViolation> Violations)
    {
        /// <summary>True when the note strains no weighted rule at all.</summary>
        public bool IsClean => TotalPenalty <= 0;
    }

    /// <summary>
    /// A single-note technique evaluator over a fixed idiom. Ask it what the
    /// technician thinks of placing a candidate note in a given context; it never
    /// chooses a note itself.
    /// </summary>
    public sealed class CounterpointTechnician
    {
        private readonly IIdiomRuleset _idiom;

        /// <summary>Create a technician that judges strictly on <paramref name="idiom"/>'s terms.</summary>
        public CounterpointTechnician(IIdiomRuleset idiom) => _idiom = idiom;

        /// <summary>The idiom this technician judges by (its "terms of reference").</summary>
        public IIdiomRuleset Idiom => _idiom;

        /// <summary>
        /// Evaluate one already-built candidate context under the given per-rule
        /// tunings. This is the raw transaction: context + candidate in, verdict out.
        /// </summary>
        public TechnicalVerdict Assess(in CandidateContext context, RuleWeights weights)
        {
            var assessment = _idiom.Score(in context, weights);
            return new TechnicalVerdict(assessment.TotalPenalty, assessment.Violations);
        }

        /// <summary>
        /// Convenience overload: evaluate placing <paramref name="candidatePitch"/>
        /// against the given-voice pitch at one onset, without the caller having to
        /// assemble a <see cref="CandidateContext"/>. Supply the previous pair and
        /// the boundary flags so the relational and cadence rules can fire, and the
        /// two-back free pitch so the treatment grammar can recognize a held
        /// suspension strike and bill its resolution obligation. Supply the next
        /// given-voice pitch when it is known so the strike license can refuse a
        /// suspension with no consonant down-by-step resolution (ISS-119).
        /// </summary>
        public TechnicalVerdict Assess(
            int candidatePitch,
            int cfPitch,
            int? prevCfPitch,
            int? prevFreePitch,
            bool freeIsUpper,
            bool isFirst,
            bool isLast,
            bool isPenultimate,
            ModeContext mode,
            RuleWeights weights,
            int? prevPrevFreePitch = null,
            int? nextCfPitch = null,
            bool isFirstSpecies = false)
        {
            var ctx = new CandidateContext(
                CfPitch: cfPitch,
                CandidatePitch: candidatePitch,
                PrevCfPitch: prevCfPitch,
                PrevFreePitch: prevFreePitch,
                FreeIsUpper: freeIsUpper,
                IsFirst: isFirst,
                IsLast: isLast,
                IsPenultimate: isPenultimate,
                Mode: mode,
                PrevPrevFreePitch: prevPrevFreePitch,
                NextCfPitch: nextCfPitch,
                IsFirstSpecies: isFirstSpecies);
            return Assess(in ctx, weights);
        }
    }
}
