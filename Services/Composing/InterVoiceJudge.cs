using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>One inter-voice obligation strain between two realized free voices.</summary>
    public sealed record InterVoiceStrain(
        string UpperVoice,
        string LowerVoice,
        RuleViolation Violation);

    /// <summary>
    /// The blackboard-side judging pass over independently realized free voices
    /// (Phase 4, ISS-089 Option B). The obligations are IDIOM-SUPPLIED — each
    /// voice pair is assessed through the idiom's own scorer via
    /// <see cref="CounterpointTechnician"/> — this class is only the venue where
    /// they are checked (the two-layer rule: rules in the idiom, negotiation at
    /// the board). Strains are REPORTED, not enforced: rejection/re-roll is the
    /// negotiation machinery of a later phase.
    ///
    /// Judged rules per pair: parallel fifths/octaves between any two free
    /// voices, and the spacing limit between REGISTER-ADJACENT ones. Vertical
    /// consonance between two upper voices is deliberately NOT judged here — a
    /// fourth between upper voices is legal when the lowest voice supports it,
    /// which needs a lowest-voice-aware dissonance judge (the ISS-090 seam).
    /// </summary>
    public static class InterVoiceJudge
    {
        private static readonly HashSet<string> PairwiseRules = new(StringComparer.Ordinal)
        {
            ModalRuleKeys.NoParallelFifths,
            ModalRuleKeys.NoParallelOctaves,
            ModalRuleKeys.SpacingLimit,
        };

        public static IReadOnlyList<InterVoiceStrain> Judge(
            IReadOnlyList<ComposedVoice> voices,
            IIdiomRuleset idiom,
            RuleWeights weights,
            ModeContext mode)
        {
            if (voices.Count < 2) return Array.Empty<InterVoiceStrain>();

            var technician = new CounterpointTechnician(idiom);
            var strains = new List<InterVoiceStrain>();

            // Register order (lowest first) decides which pairs are adjacent for
            // the spacing rule; parallels are judged between EVERY pair.
            var byRegister = voices
                .OrderBy(v => v.Events.Count == 0 ? int.MinValue : (int)v.Events.Average(e => e.Pitch))
                .ToList();

            for (int lo = 0; lo < byRegister.Count - 1; lo++)
            {
                for (int hi = lo + 1; hi < byRegister.Count; hi++)
                {
                    bool adjacent = hi == lo + 1;
                    JudgePair(byRegister[lo], byRegister[hi], adjacent);
                }
            }

            return strains;

            void JudgePair(ComposedVoice lower, ComposedVoice upper, bool adjacent)
            {
                // 1:1 realization: both voices share the CF's onsets, so align by
                // start position (inner join — divergent onsets are skipped).
                var lowerByOnset = lower.Events.ToDictionary(e => e.StartChronons);
                var uppers = upper.Events.OrderBy(e => e.StartChronons).ToList();

                int? prevLower = null, prevUpper = null;
                for (int i = 0; i < uppers.Count; i++)
                {
                    if (!lowerByOnset.TryGetValue(uppers[i].StartChronons, out var lowerEv))
                        continue;

                    // Mid-span judgment only: boundary rules (begin/end perfect,
                    // cadence approach) bind a voice to the GIVEN line, not free
                    // voices to each other. The technician is the same score-only
                    // meter the engine runs use — one authority, two venues.
                    var verdict = technician.Assess(
                        candidatePitch: uppers[i].Pitch,
                        cfPitch: lowerEv.Pitch,
                        prevCfPitch: prevLower,
                        prevFreePitch: prevUpper,
                        freeIsUpper: true,
                        isFirst: false,
                        isLast: false,
                        isPenultimate: false,
                        mode: mode,
                        weights: weights);

                    foreach (var v in verdict.Violations)
                    {
                        if (!PairwiseRules.Contains(v.RuleId)) continue;
                        if (v.RuleId == ModalRuleKeys.SpacingLimit && !adjacent) continue;
                        strains.Add(new InterVoiceStrain(
                            upper.Name, lower.Name, v with { AtIndex = i }));
                    }

                    prevLower = lowerEv.Pitch;
                    prevUpper = uppers[i].Pitch;
                }
            }
        }
    }
}
