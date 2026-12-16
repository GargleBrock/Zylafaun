using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// The FULL modal rule catalogue the parameter dialog exposes as sliders
    /// (design decision: expose all of it). Only the Stage-1 subset — the ids in
    /// <see cref="ModalRuleKeys"/> — is actually wired into <see cref="ModalRuleset"/>;
    /// the rest appear disabled in the UI as the visible target set, and each id
    /// here becomes the ModalRuleKeys constant when its rule is wired (keep them
    /// in sync — a test pins that every wired key appears in this catalogue).
    ///
    /// Rules marked <see cref="CatalogueRule.MultiVoiceOnly"/> only bite with
    /// three or more voices and stay inert for the two-voice cut.
    /// </summary>
    public static class ModalRuleCatalogue
    {
        /// <summary>Display grouping for the parameter dialog's slider groups.</summary>
        public enum RuleGroup
        {
            Vertical,
            Melodic,
            Motion,
            Cadence,
            Modal,
            DissonanceTreatment,
        }

        /// <summary>One catalogue row: stable rule id, UI name, group, and flags.</summary>
        public sealed record CatalogueRule(
            string RuleId,
            string DisplayName,
            RuleGroup Group,
            bool Wired,
            bool MultiVoiceOnly = false);

        public static IReadOnlyList<CatalogueRule> All { get; } = new CatalogueRule[]
        {
            // ── Vertical ────────────────────────────────────────────────────
            new(ModalRuleKeys.ConsonantDownbeat, "Consonance on strong beats", RuleGroup.Vertical, Wired: true),
            new("limit-consecutive-perfects", "Limit consecutive perfect consonances", RuleGroup.Vertical, Wired: false),
            new(ModalRuleKeys.NoParallelFifths, "No parallel fifths", RuleGroup.Vertical, Wired: true),
            new(ModalRuleKeys.NoParallelOctaves, "No parallel octaves/unisons", RuleGroup.Vertical, Wired: true),
            new("no-direct-fifths", "No direct (hidden) fifths", RuleGroup.Vertical, Wired: false),
            new("no-direct-octaves", "No direct (hidden) octaves", RuleGroup.Vertical, Wired: false),
            new("no-voice-crossing", "No voice crossing", RuleGroup.Vertical, Wired: false),
            new("no-voice-overlap", "No voice overlap", RuleGroup.Vertical, Wired: false),
            new(ModalRuleKeys.SpacingLimit, "Spacing limit between adjacent voices", RuleGroup.Vertical, Wired: true),
            new("avoid-interior-unison", "Avoid unisons inside the span", RuleGroup.Vertical, Wired: false),
            new(ModalRuleKeys.AvoidHarmonicTritone, "Avoid the harmonic tritone", RuleGroup.Vertical, Wired: true),
            new("doubling-rules", "Doubling preferences", RuleGroup.Vertical, Wired: false, MultiVoiceOnly: true),

            // ── Melodic (per voice) ─────────────────────────────────────────
            new(ModalRuleKeys.StepwisePreference, "Prefer stepwise motion", RuleGroup.Melodic, Wired: true),
            new(ModalRuleKeys.MaxLeap, "Maximum leap size", RuleGroup.Melodic, Wired: true),
            new(ModalRuleKeys.NoMelodicTritone, "No augmented/diminished intervals (tritone)", RuleGroup.Melodic, Wired: true),
            new(ModalRuleKeys.LeapRecovery, "Recover a leap by step in the other direction", RuleGroup.Melodic, Wired: true),
            new(ModalRuleKeys.SuccessiveLeapLimit, "Limit successive leaps", RuleGroup.Melodic, Wired: true),
            new(ModalRuleKeys.IntervalByValue, "Melodic interval conditioned on note value", RuleGroup.Melodic, Wired: true),
            new("no-outlined-dissonance", "No outlined dissonance", RuleGroup.Melodic, Wired: false),
            new("single-climax", "Single melodic climax", RuleGroup.Melodic, Wired: false),
            new("ambitus-limit", "Ambitus limit", RuleGroup.Melodic, Wired: false),
            new("anti-stasis", "Avoid melodic stasis", RuleGroup.Melodic, Wired: false),
            new(ModalRuleKeys.AvoidImmediateRepetition, "Avoid immediate note repetition", RuleGroup.Melodic, Wired: true),

            // ── Motion (relational) ─────────────────────────────────────────
            new(ModalRuleKeys.PreferContraryMotion, "Prefer contrary motion", RuleGroup.Motion, Wired: true),
            new(ModalRuleKeys.LimitParallelImperfects, "Limit consecutive parallel imperfects", RuleGroup.Motion, Wired: true),
            new("oblique-motion-allowance", "Oblique-motion allowance", RuleGroup.Motion, Wired: false),
            new("avoid-simultaneous-leaps", "Avoid simultaneous same-direction leaps", RuleGroup.Motion, Wired: false),
            new(ModalRuleKeys.HiddenPerfects, "Hidden perfects (similar motion into a perfect)", RuleGroup.Motion, Wired: true),

            // ── Cadence / boundary ──────────────────────────────────────────
            new(ModalRuleKeys.BeginPerfect, "Begin on a perfect consonance", RuleGroup.Cadence, Wired: true),
            new(ModalRuleKeys.EndPerfect, "End on a perfect consonance", RuleGroup.Cadence, Wired: true),
            new(ModalRuleKeys.StepwiseCadenceApproach, "Approach the penultimate by step (clausula)", RuleGroup.Cadence, Wired: true),
            new("cadential-ficta", "Cadential leading-tone treatment (ficta)", RuleGroup.Cadence, Wired: false),
            new("contrary-stepwise-final", "Approach the final by contrary stepwise motion", RuleGroup.Cadence, Wired: false),
            new(ModalRuleKeys.CloseOnFinal, "Close the phrase on the final (or its fifth)", RuleGroup.Cadence, Wired: true),
            new(ModalRuleKeys.CadenceSemitoneArrival, "Cadence carries a rising-semitone arrival in some voice", RuleGroup.Cadence, Wired: true),

            // ── Modal identity ──────────────────────────────────────────────
            new(ModalRuleKeys.ModeMembership, "Mode membership", RuleGroup.Modal, Wired: true),
            new(ModalRuleKeys.CrossRelation, "Cross-relation (re-inflected tone against its other form)", RuleGroup.Modal, Wired: true),
            new("modal-degree-weighting", "Favor finalis / tenor / confinalis", RuleGroup.Modal, Wired: false),
            new(ModalRuleKeys.MiContraFa, "Mi-contra-fa mitigation", RuleGroup.Modal, Wired: true),

            // ── Dissonance treatment (ISS-100) ──────────────────────────────
            // Licenses read INVERTED from their neighbors: the slider is the cost
            // of USING the device — 0 = freely licensed, 100 = effectively banned.
            // They bite only when the GrammarParser is the configured method.
            new(ModalRuleKeys.PassingTone, "Passing tone (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.NeighborTone, "Neighbor tone (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.Suspension76, "Suspension 7-6 (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.Suspension43, "Suspension 4-3 (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.Suspension23, "Suspension 2-3, bass (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.Suspension98, "Suspension 9-8 (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.Cambiata, "Cambiata (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.Anticipation, "Anticipation (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.EscapeTone, "Escape figure (license: cost of use)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.UnlicensedDissonance, "Unlicensed dissonance (master rule)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.SuspensionPreparation, "Suspension preparation must be consonant", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.ResolutionDownByStep, "Resolve dissonance down by step", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.ResolutionImmediacy, "Resolve without delay", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.DissonanceDuration, "Dissonance duration limit", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.WeakBeatStruckDissonance, "Struck dissonance on the weak minim", RuleGroup.DissonanceTreatment, Wired: true),
            // Ruling C153 first amendment (2026-11-22): the three rules of the weak minim.
            new(ModalRuleKeys.ConsonantFourth, "Consonant fourth (share withheld)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.PassingCrotchetOnWeakMinim, "Passing crotchet, weak minim (share withheld)", RuleGroup.DissonanceTreatment, Wired: true),
            new(ModalRuleKeys.AscendingPassingMinim, "Ascending passing minim (share refused)", RuleGroup.DissonanceTreatment, Wired: true),
            new("dissonance-density", "Dissonance density ceiling (per phrase)", RuleGroup.DissonanceTreatment, Wired: false),
            new(ModalRuleKeys.SuspensionChains, "Suspension chain tolerance", RuleGroup.DissonanceTreatment, Wired: true),
        };

        /// <summary>The rows of one display group, in catalogue order.</summary>
        public static IEnumerable<CatalogueRule> InGroup(RuleGroup group) =>
            All.Where(r => r.Group == group);
    }
}
