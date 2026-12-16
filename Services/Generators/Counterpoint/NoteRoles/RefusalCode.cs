using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.NoteRoles
{
    /// <summary>
    /// The persisted numbering of the joint voice search's refusal gates and
    /// relief causes (ruling C106 first amendment, 2026-11-02): the reason an
    /// imitation entry was abandoned, carried on the entry's notes in six bits
    /// of the D124 role record. Part of the SAVED-FILE format from this build
    /// on: append-only, never renumber. 0 = no reason recorded; 63 = a gate
    /// this table does not name (a gate added to the engine without a code
    /// here reads as Unknown until it is appended).
    /// </summary>
    public enum RefusalCode : byte
    {
        None = 0,
        CadenceLeap = 1,
        CadencePlanAbandoned = 2,
        CantusSide = 3,
        ChromaticStep = 4,
        DissonanceOverlong = 5,
        FigureExtensionRefused = 6,
        FigureHandoffSeamless = 7,
        FigureMustStrike = 8,
        FigurePinUnhostable = 9,
        FigurePlannedFirst = 10,
        FigureRunIntent = 11,
        FigureTieHoldImpossible = 12,
        FigureTieMustHold = 13,
        FigureTieUnholdable = 14,
        FuturePinClash = 15,
        HeldSuspensionObligation = 16,
        HighNoteLaw = 17,
        ImitationEntryAbandoned = 18,
        MelodicBan = 19,
        ModeBan = 20,
        ObligationConflict = 21,
        ObligationUnmeetable = 22,
        OscillationForbidden = 23,
        PairCategorical = 24,
        PairSpanned = 25,
        PieceFinal = 26,
        SonorityBoundary = 27,
        SonorityDroneCulprit = 28,
        SonorityFixedUnresolved = 29,
        SonorityHeldSuspension = 30,
        SonorityUnprepared = 31,
        SonorityUnresolvable = 32,
        SuspensionFigure = 33,
        SuspensionFigureAbandoned = 34,
        TensionOutlier = 35,
        WindowedFallbackLinear = 36,
        // Ruling C113 (2026-11-04): the striking voice of a suspension may not
        // take the resolution tone in unison at the resolution.
        AgentOnResolutionTone = 37,
        // Ruling C114 (2026-11-04): a note held against a written striker whose
        // exit from the dissonance, at the held note's end, no device licenses.
        StrikeExitUnlicensed = 38,
        // Ruling C185 (2026-12-13): a leap to a sharpened tone other than by a third, or from
        // one by an augmented second or a diminished fourth.
        SharpenedToneLeap = 39,
        // The relief sweep: the entry was given up after the search died, to
        // free the phrase — the code names the death cause (40-45).
        ReliefSearchSpaceExhausted = 40,
        ReliefStepBudgetExhausted = 41,
        ReliefVisitCapExhausted = 42,
        ReliefPhraseWorkBudgetExhausted = 43,
        ReliefTimeAllotmentDeclined = 44,
        ReliefOther = 45,
        // Ruling C187 (2026-12-13): two leaps in a row the same way that the style does not make.
        TwoLeapsOneWay = 46,
        Unknown = 63,
    }

    /// <summary>Reads the engine's abandonment reasons into <see cref="RefusalCode"/>
    /// values and renders a code back into words for the Annotations tab.</summary>
    public static class RefusalCodes
    {
        private static readonly Dictionary<string, RefusalCode> ByGateName = new(StringComparer.Ordinal)
        {
            ["cadence-leap"] = RefusalCode.CadenceLeap,
            ["cadence-plan-abandoned"] = RefusalCode.CadencePlanAbandoned,
            ["cantus-side"] = RefusalCode.CantusSide,
            ["chromatic-step"] = RefusalCode.ChromaticStep,
            ["dissonance-overlong"] = RefusalCode.DissonanceOverlong,
            ["figure-extension-refused"] = RefusalCode.FigureExtensionRefused,
            ["figure-handoff-seamless"] = RefusalCode.FigureHandoffSeamless,
            ["figure-must-strike"] = RefusalCode.FigureMustStrike,
            ["figure-pin-unhostable"] = RefusalCode.FigurePinUnhostable,
            ["figure-planned-first"] = RefusalCode.FigurePlannedFirst,
            ["figure-run-intent"] = RefusalCode.FigureRunIntent,
            ["figure-tie-hold-impossible"] = RefusalCode.FigureTieHoldImpossible,
            ["figure-tie-must-hold"] = RefusalCode.FigureTieMustHold,
            ["figure-tie-unholdable"] = RefusalCode.FigureTieUnholdable,
            ["future-pin-clash"] = RefusalCode.FuturePinClash,
            ["held-suspension-obligation"] = RefusalCode.HeldSuspensionObligation,
            ["high-note-law"] = RefusalCode.HighNoteLaw,
            ["imitation-entry-abandoned"] = RefusalCode.ImitationEntryAbandoned,
            ["melodic-ban"] = RefusalCode.MelodicBan,
            ["mode-ban"] = RefusalCode.ModeBan,
            ["obligation-conflict"] = RefusalCode.ObligationConflict,
            ["obligation-unmeetable"] = RefusalCode.ObligationUnmeetable,
            ["oscillation-forbidden"] = RefusalCode.OscillationForbidden,
            ["pair-categorical"] = RefusalCode.PairCategorical,
            ["pair-spanned"] = RefusalCode.PairSpanned,
            ["piece-final"] = RefusalCode.PieceFinal,
            ["sonority-boundary"] = RefusalCode.SonorityBoundary,
            ["sonority-drone-culprit"] = RefusalCode.SonorityDroneCulprit,
            ["sonority-fixed-unresolved"] = RefusalCode.SonorityFixedUnresolved,
            ["sonority-held-suspension"] = RefusalCode.SonorityHeldSuspension,
            ["sonority-unprepared"] = RefusalCode.SonorityUnprepared,
            ["sonority-unresolvable"] = RefusalCode.SonorityUnresolvable,
            ["suspension-figure"] = RefusalCode.SuspensionFigure,
            ["suspension-figure-abandoned"] = RefusalCode.SuspensionFigureAbandoned,
            ["tension-outlier"] = RefusalCode.TensionOutlier,
            ["windowed-fallback-linear"] = RefusalCode.WindowedFallbackLinear,
            ["agent-on-resolution-tone"] = RefusalCode.AgentOnResolutionTone,
            ["strike-exit-unlicensed"] = RefusalCode.StrikeExitUnlicensed,
            ["sharpened-tone-leap"] = RefusalCode.SharpenedToneLeap,
            ["two-leaps-one-way"] = RefusalCode.TwoLeapsOneWay,
        };

        /// <summary>The code for one of the engine's refusal gate names;
        /// <see cref="RefusalCode.Unknown"/> for a name this table lacks.</summary>
        public static RefusalCode FromGateName(string gate)
            => ByGateName.TryGetValue(gate.Trim(), out var code) ? code : RefusalCode.Unknown;

        /// <summary>The code for an abandonment reason as the engine records it:
        /// "own-pin[gate]" (the entry's own pinned tone refused by that gate),
        /// "relief[Cause, own|successor]" (given up after a death of that cause),
        /// or a bare gate name. Null or empty = <see cref="RefusalCode.None"/>.</summary>
        public static RefusalCode FromAbandonReason(string? reason)
        {
            if (string.IsNullOrWhiteSpace(reason)) return RefusalCode.None;
            string r = reason.Trim();
            if (r.StartsWith("own-pin[", StringComparison.Ordinal) && r.EndsWith("]", StringComparison.Ordinal))
                return FromGateName(r[8..^1]);
            if (r.StartsWith("relief[", StringComparison.Ordinal))
            {
                string inner = r[7..].TrimEnd(']');
                int comma = inner.IndexOf(',');
                string cause = (comma < 0 ? inner : inner[..comma]).Trim();
                return cause switch
                {
                    "SearchSpaceExhausted" => RefusalCode.ReliefSearchSpaceExhausted,
                    "StepBudgetExhausted" => RefusalCode.ReliefStepBudgetExhausted,
                    "VisitCapExhausted" => RefusalCode.ReliefVisitCapExhausted,
                    "PhraseWorkBudgetExhausted" => RefusalCode.ReliefPhraseWorkBudgetExhausted,
                    "TimeAllotmentDeclined" => RefusalCode.ReliefTimeAllotmentDeclined,
                    _ => RefusalCode.ReliefOther,
                };
            }
            return FromGateName(r);
        }

        /// <summary>Words for the Annotations tab: the gate's own name with its
        /// hyphens read as spaces, or the relief cause.</summary>
        public static string DisplayName(RefusalCode code) => code switch
        {
            RefusalCode.None => "no reason recorded",
            RefusalCode.Unknown => "a gate this build does not name",
            RefusalCode.ReliefSearchSpaceExhausted => "given up after the search ran out of candidates",
            RefusalCode.ReliefStepBudgetExhausted => "given up after the search's step budget ran out",
            RefusalCode.ReliefVisitCapExhausted => "given up after the search's visit cap was reached",
            RefusalCode.ReliefPhraseWorkBudgetExhausted => "given up after the phrase's work budget ran out",
            RefusalCode.ReliefTimeAllotmentDeclined => "given up after the time allotment was declined",
            RefusalCode.ReliefOther => "given up after the search died",
            _ => "pinned tone refused by the " + GateName(code) + " gate",
        };

        /// <summary>The engine's gate name for a gate code (its Count name), or
        /// the enum name in lower case for a code that is not a gate.</summary>
        public static string GateName(RefusalCode code)
        {
            foreach (var (name, c) in ByGateName)
                if (c == code) return name.Replace('-', ' ');
            return code.ToString().ToLowerInvariant();
        }
    }
}
