using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Cadence;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

public static class MelodicSegmentBehaviorRegistry
{
    private static readonly ImmutableDictionary<MelodicSegmentKind, BehaviorDefinition> Definitions =
        new Dictionary<MelodicSegmentKind, BehaviorDefinition>
        {
            [MelodicSegmentKind.Initium] = Default("Opening segment intentionally uses opening category defaults."),
            [MelodicSegmentKind.HighOpening] = Specialized(
                "High opening uses opening behavior with a higher-register stochastic start.",
                behavior => behavior with
                {
                    StartDegreeOffsetFromFinalis = 2,
                    AscentBiasOverride = 0.45
                }),

            [MelodicSegmentKind.Tenor] = Default("Reciting tone intentionally uses sustained category defaults."),
            [MelodicSegmentKind.Body] = Default("Body intentionally uses body category defaults."),
            [MelodicSegmentKind.WideBody] = Specialized(
                "Wide body keeps body routing with neutralized ascent bias for broad ambitus exploration.",
                behavior => behavior with
                {
                    AscentBiasOverride = 0.0
                }),

            [MelodicSegmentKind.Flexa] = Specialized(
                "Flexa has an explicitly stronger descending inflection bias and lands on the flex tone (one step below the modal tenor).",
                behavior => behavior with
                {
                    AscentBiasOverride = -0.45,
                    // Flex tone — the chant convention is unambiguous: Flexa
                    // closes one degree below the reciting tone. This is the
                    // one Inflection kind whose closing degree is specified
                    // by tradition rather than left as a soft tenor default.
                    PreferredClosingAnchor = MelodicAnchor.TenorMinusOne
                }),
            [MelodicSegmentKind.Mediatio] = Default("Mediatio intentionally uses inflection category defaults."),
            [MelodicSegmentKind.InternalMelisma] = Specialized(
                "Internal melisma routes as melisma without creating an internal cadence.",
                behavior => behavior with
                {
                    FunctionalKind = CantusFunctionalKind.Melisma,
                    StochasticProfileCategory = MelodicSegmentCategory.Appendage,
                    InternalCadence = false,
                    CadentialChrononMultiplier = 0.0,
                    AscentBiasOverride = 0.0
                }),

            [MelodicSegmentKind.Preparatio] = Specialized(
                "Preparatio is terminal-positioned but behaves as a transitional internal cadence; its job is to lead into the next word, not to land on a closing degree.",
                behavior => behavior with
                {
                    StochasticProfileCategory = MelodicSegmentCategory.Inflection,
                    FunctionalKind = CantusFunctionalKind.Mediation,
                    RequiresCadence = false,
                    FinalAccentWeight = null,
                    FinalCadence = false,
                    InternalCadence = true,
                    CadentialChrononMultiplier = 0.5,
                    AscentBiasOverride = -0.35,
                    ClosurePolicy = MelodicClosurePolicy.DeferClosure,
                    // Override the new Inflection-default Tenor anchor back
                    // to None: Preparatio is preparatory by design — its
                    // closing degree should be driven by descent bias plus
                    // the next word's opening hint, not pinned to a target.
                    PreferredClosingAnchor = MelodicAnchor.None
                }),
            [MelodicSegmentKind.Termination] = Default("Termination intentionally uses terminal category defaults."),
            [MelodicSegmentKind.ConjunctiveClosure] = Specialized(
                "Conjunctive closure is terminal-category material whose closure is conjunctive and deferred until explicit handling is implemented.",
                behavior => behavior with
                {
                    ClosurePolicy = MelodicClosurePolicy.DeferClosure
                }),
            [MelodicSegmentKind.SoftDescentClosure] = Specialized(
                "Soft-descent closure keeps terminal cadence behavior with a softened descent.",
                behavior => behavior with
                {
                    AscentBiasOverride = -0.35
                }),
            [MelodicSegmentKind.FinalisLandingClosure] = Specialized(
                "Finalis-landing closure explicitly targets finalis resolution.",
                behavior => behavior with
                {
                    TargetDegreeOffsetFromFinalis = 0,
                    AscentBiasOverride = -0.6,
                    PreferredOpeningAnchor = MelodicAnchor.Finalis
                }),
            [MelodicSegmentKind.EmphaticFinalisLandingClosure] = Specialized(
                "Emphatic finalis-landing closure uses terminal cadence behavior with an explicitly finalis-bound target and stronger ascent-bias parameter than the standard finalis-landing closure.",
                behavior => behavior with
                {
                    TargetDegreeOffsetFromFinalis = 0,
                    AscentBiasOverride = -0.45,
                    PreferredOpeningAnchor = MelodicAnchor.Finalis
                }),

            [MelodicSegmentKind.Cauda] = Default("Cauda intentionally uses appendage category defaults."),
            [MelodicSegmentKind.TerminalMelismaAppendage] = Specialized(
                "Terminal melisma appendage carries terminal cadence weight pinned to the finalis.",
                behavior => behavior with
                {
                    FunctionalKind = CantusFunctionalKind.Melisma,
                    StochasticProfileCategory = MelodicSegmentCategory.Appendage,
                    RequiresCadence = true,
                    FinalAccentWeight = 0.9,
                    FinalCadence = true,
                    CadentialChrononMultiplier = 1.0,
                    StartDegreeOffsetFromFinalis = 0,
                    TargetDegreeOffsetFromFinalis = 0,
                    AscentBiasOverride = 0.0
                }),
            [MelodicSegmentKind.CadentialExtension] = Specialized(
                "Cadential extension is an appendage with explicit terminal cadence weight.",
                behavior => behavior with
                {
                    RequiresCadence = true,
                    FinalAccentWeight = 0.9,
                    FinalCadence = true,
                    CadentialChrononMultiplier = 1.0,
                    StartDegreeOffsetFromFinalis = 0,
                    TargetDegreeOffsetFromFinalis = 0,
                    AscentBiasOverride = 0.0
                }),

            [MelodicSegmentKind.Inventio] = Specialized(
                "Inventio is free generative material using body behavior with neutral stochastic direction.",
                behavior => behavior with
                {
                    FunctionalKind = CantusFunctionalKind.Mediation,
                    StochasticProfileCategory = MelodicSegmentCategory.Body,
                    AscentBiasOverride = 0.0,
                    ClosurePolicy = MelodicClosurePolicy.PreserveGeneratedEnding
                }),
            [MelodicSegmentKind.Transitus] = Specialized(
                "Transitus is bridge material using body behavior with light transitional descent and no cadence.",
                behavior => behavior with
                {
                    FunctionalKind = CantusFunctionalKind.Mediation,
                    StochasticProfileCategory = MelodicSegmentCategory.Body,
                    RequiresCadence = false,
                    FinalAccentWeight = null,
                    FinalCadence = false,
                    InternalCadence = false,
                    CadentialChrononMultiplier = 0.0,
                    AscentBiasOverride = -0.15,
                    ClosurePolicy = MelodicClosurePolicy.DeferClosure
                })
        }.ToImmutableDictionary();

    private static readonly ImmutableDictionary<MelodicSegmentKind, MelodicSegmentBehavior> Behaviors =
        Enum.GetValues<MelodicSegmentKind>()
            .Select(kind => Definitions.TryGetValue(kind, out var definition)
                ? CreateBehavior(kind, definition)
                : throw new InvalidOperationException($"Missing melodic segment behavior definition for {kind}."))
            .ToImmutableDictionary(behavior => behavior.Kind);

    public static MelodicSegmentBehavior ForKind(MelodicSegmentKind kind) => Behaviors[kind];

    /// <summary>
    /// Returns the behavior for <paramref name="kind"/>, softened when the
    /// word's structural cadential role has been demoted to
    /// <see cref="CadentialEventRole.InternalCadentialEvent"/>.
    /// <para>
    /// Per the cadential-event spec, only one Mediatio per phrase carries the
    /// principal medial division. Other cadence-shaped words must articulate
    /// without acting as a structural divider — they get neutralized ascent
    /// bias, no internal cadence flag, and their cadential time inflation is
    /// removed so they read as a brief inflection rather than a full
    /// mid-cadence formula. Promoted Mediatios and Terminatios pass through
    /// unchanged.
    /// </para>
    /// </summary>
    public static MelodicSegmentBehavior ForRoleAdjusted(MelodicSegmentKind kind, CadentialEventRole role)
    {
        var behavior = Behaviors[kind];

        // Only demoted cadence-shaped words need softening. A Mediatio or
        // Terminatio role keeps the full behavior; non-cadence kinds (Body,
        // Tenor, Opening, …) carry the default role but were never cadential
        // in the first place, so no change applies.
        if (role != CadentialEventRole.InternalCadentialEvent)
            return behavior;

        bool isCadenceShaped = kind == MelodicSegmentKind.Mediatio
                            || kind == MelodicSegmentKind.Flexa
                            || kind == MelodicSegmentKind.Preparatio;
        if (!isCadenceShaped)
            return behavior;

        return behavior with
        {
            // The word still articulates locally, but it must not divide the
            // phrase: no full cadential ductus, no inflated closure time, no
            // descent bias strong enough to read as a closing gesture.
            InternalCadence = false,
            RequiresCadence = false,
            CadentialChrononMultiplier = 0.0,
            AscentBiasOverride = 0.0,
            ClosurePolicy = MelodicClosurePolicy.DeferClosure,
        };
    }

    public static MelodicSegmentBehavior ForCategoryDefault(MelodicSegmentCategory category) =>
        category switch
        {
            MelodicSegmentCategory.Opening => ForKind(MelodicSegmentKind.Initium),
            MelodicSegmentCategory.Sustained => ForKind(MelodicSegmentKind.Tenor),
            MelodicSegmentCategory.Body => ForKind(MelodicSegmentKind.Body),
            MelodicSegmentCategory.Inflection => ForKind(MelodicSegmentKind.Mediatio),
            MelodicSegmentCategory.Terminal => ForKind(MelodicSegmentKind.Termination),
            MelodicSegmentCategory.Appendage => ForKind(MelodicSegmentKind.Cauda),
            _ => ForKind(MelodicSegmentKind.Tenor)
        };

    public static IReadOnlyDictionary<MelodicSegmentKind, MelodicSegmentBehavior> All => Behaviors;

    private static MelodicSegmentBehavior CreateBehavior(MelodicSegmentKind kind, BehaviorDefinition definition)
    {
        var category = kind.GetCategory();
        var behavior = new MelodicSegmentBehavior
        {
            Kind = kind,
            Category = category,
            IsSpecialized = definition.IsSpecialized,
            AuditNote = definition.AuditNote,
            FunctionalKind = GetFunctionalKind(category),
            RequiresCadence = category == MelodicSegmentCategory.Terminal,
            FirstAccentWeight = category switch
            {
                MelodicSegmentCategory.Opening => 0.8,
                MelodicSegmentCategory.Appendage => 0.7,
                _ => null
            },
            FinalAccentWeight = category == MelodicSegmentCategory.Terminal ? 0.9 : null,
            AccentWordOnFirstNote = category == MelodicSegmentCategory.Opening,
            FinalCadence = category == MelodicSegmentCategory.Terminal,
            InternalCadence = category == MelodicSegmentCategory.Inflection,
            CadentialChrononMultiplier = category switch
            {
                MelodicSegmentCategory.Terminal => 1.0,
                MelodicSegmentCategory.Inflection => 0.5,
                _ => 0.0
            },
            ClosurePolicy = category switch
            {
                MelodicSegmentCategory.Terminal => MelodicClosurePolicy.ForceFinalis,
                MelodicSegmentCategory.Inflection => MelodicClosurePolicy.PermitFinalisResolution,
                MelodicSegmentCategory.Appendage => MelodicClosurePolicy.PermitFinalisResolution,
                _ => MelodicClosurePolicy.PreserveGeneratedEnding
            },
            // Conservative per-category opening anchors. These are typical
            // openings derived from per-kind/category metadata, not declared
            // starts. Sustained material recites on the tenor; opening
            // material conventionally rises off the finalis. Body, inflection,
            // terminal, and appendage kinds contribute no lookahead signal by
            // default — specialized entries in the Definitions table override
            // where a kind has a clear preferred opening.
            PreferredOpeningAnchor = category switch
            {
                MelodicSegmentCategory.Sustained => MelodicAnchor.Tenor,
                MelodicSegmentCategory.Opening => MelodicAnchor.Finalis,
                _ => MelodicAnchor.None
            },
            // Conservative per-category closing anchors.
            //   • Terminal   → Finalis (full cadence).
            //   • Inflection → Tenor   (medial cadences — Mediatio,
            //                           PunctuationCadence — typically land
            //                           on the reciting tone as a soft
            //                           default. Flexa overrides to
            //                           TenorMinusOne in its Specialized
            //                           entry; Preparatio overrides back to
            //                           None because its job is to lead, not
            //                           to land.)
            //   • Everything else stays None and contributes no closing
            //     signal. Specialized entries override where a kind has a
            //     clear preferred closing.
            PreferredClosingAnchor = category switch
            {
                MelodicSegmentCategory.Terminal => MelodicAnchor.Finalis,
                MelodicSegmentCategory.Inflection => MelodicAnchor.Tenor,
                _ => MelodicAnchor.None
            }
        };

        return definition.Apply(behavior);
    }

    private static CantusFunctionalKind GetFunctionalKind(MelodicSegmentCategory category) =>
        category switch
        {
            MelodicSegmentCategory.Opening => CantusFunctionalKind.Incipit,
            MelodicSegmentCategory.Sustained => CantusFunctionalKind.Mediation,
            MelodicSegmentCategory.Body => CantusFunctionalKind.Mediation,
            MelodicSegmentCategory.Inflection => CantusFunctionalKind.Mediation,
            MelodicSegmentCategory.Terminal => CantusFunctionalKind.Termination,
            MelodicSegmentCategory.Appendage => CantusFunctionalKind.Melisma,
            _ => CantusFunctionalKind.Mediation
        };

    private static BehaviorDefinition Default(string auditNote) => new(false, auditNote, behavior => behavior);

    private static BehaviorDefinition Specialized(
        string auditNote,
        Func<MelodicSegmentBehavior, MelodicSegmentBehavior> apply) =>
        new(true, auditNote, apply);

    private sealed record BehaviorDefinition(
        bool IsSpecialized,
        string AuditNote,
        Func<MelodicSegmentBehavior, MelodicSegmentBehavior> Apply);
}
