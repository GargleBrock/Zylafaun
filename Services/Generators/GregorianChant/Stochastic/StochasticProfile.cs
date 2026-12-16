using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>
/// Behavioral parameters that drive the <see cref="StochasticWordGenerator"/> for a
/// particular combination of <see cref="MelodicSegmentCategory"/> and <see cref="TextureState"/>.
///
/// <para>Each profile defines where the walker starts, where it converges, what directional
/// bias it carries, and how many notes to emit. These parameters encode historically-informed
/// defaults (e.g., Initium ascends toward the Tenor; Termination descends to the Finalis)
/// without being prescriptive — the stochastic nature preserves creative variety.</para>
/// </summary>
public sealed record StochasticProfile
{
    /// <summary>Ideal starting pitch (scale degree position relative to finalis).</summary>
    public required int StartDegree { get; init; }

    /// <summary>Ideal ending pitch (target gravity, scale degree position). The walk converges here.</summary>
    public required int TargetDegree { get; init; }

    /// <summary>
    /// Directional bias in [-1, 1]. Positive favors ascending motion; negative favors
    /// descending. Zero is neutral.
    /// </summary>
    public required double AscentBias { get; init; }

    /// <summary>Minimum note count for the generated sequence.</summary>
    public required int MinNotes { get; init; }

    /// <summary>Maximum note count for the generated sequence.</summary>
    public required int MaxNotes { get; init; }

    /// <summary>
    /// ISS-071 Stage 3a — overrides this profile's directional bias from the fine phrase
    /// type's BEHAVIOR (the manner axis the coarse segment category can't express). The
    /// walker's existing glide-path / target-seeking machinery then realizes the trajectory;
    /// only the directional lean changes here. The Start/Target windows are NOT applied at
    /// this stage (they interact with the delicate opening plan — Stage 3a-2/3a-3).
    ///
    /// <para>Returns this profile unchanged for the NON-trajectory behaviors
    /// (Melismatic/Formulaic/Iterative/Metric/Virtuosic), whose manner is texture or source,
    /// not direction — those are Stage 3b/3c. So a phrase whose behavior is one of those is
    /// byte-identical to today even with the contract present.</para>
    /// </summary>
    public StochasticProfile WithContourContract(PhraseRealizationContract contract)
    {
        double? bias = contract.Behavior switch
        {
            PhraseBehavior.Ascent => 0.6,        // matches the historical Opening default
            PhraseBehavior.Descent => -0.6,
            PhraseBehavior.Progressive => 0.25,  // a gentle outward/upward drift, not a climb
            PhraseBehavior.Recitation => 0.0,    // flat hover (degenerate trajectory)
            PhraseBehavior.Cadential => -0.5,    // settle down to the close
            PhraseBehavior.HalfCadence => -0.25, // a gentler, open settle
            _ => null,                            // texture/source manner — no directional override
        };
        return bias is double b ? this with { AscentBias = b } : this;
    }

    /// <summary>
    /// Creates a profile appropriate for the given segment kind, texture, and modal contract.
    /// </summary>
    /// <param name="kind">The melodic segment kind whose behavior should drive the profile.</param>
    /// <param name="texture">The texture state controlling note density.</param>
    /// <param name="contract">The modal contract providing structural pitch targets.</param>
    public static StochasticProfile ForSegment(
        MelodicSegmentKind kind,
        TextureState texture,
        ModalContract contract) =>
        ForSegment(MelodicSegmentBehaviorRegistry.ForKind(kind), texture, contract);

    /// <summary>
    /// Creates a profile appropriate for the given segment behavior, texture, and modal contract.
    /// </summary>
    /// <param name="behavior">The per-kind behavior metadata for the melodic segment.</param>
    /// <param name="texture">The texture state controlling note density.</param>
    /// <param name="contract">The modal contract providing structural pitch targets.</param>
    public static StochasticProfile ForSegment(
        MelodicSegmentBehavior behavior,
        TextureState texture,
        ModalContract contract)
    {
        var profile = ForCategory(behavior.StochasticProfileCategory ?? behavior.Category, texture, contract);

        if (behavior.StartDegreeOffsetFromFinalis is not null
            || behavior.TargetDegreeOffsetFromFinalis is not null
            || behavior.AscentBiasOverride is not null)
        {
            profile = profile with
            {
                StartDegree = behavior.StartDegreeOffsetFromFinalis ?? profile.StartDegree,
                TargetDegree = behavior.TargetDegreeOffsetFromFinalis ?? profile.TargetDegree,
                AscentBias = behavior.AscentBiasOverride ?? profile.AscentBias
            };
        }

        return profile;
    }

    /// <summary>
    /// Creates a profile appropriate for the given segment category, texture, and modal contract.
    /// </summary>
    /// <param name="category">The functional category of the melodic segment.</param>
    /// <param name="texture">The texture state controlling note density.</param>
    /// <param name="contract">The modal contract providing structural pitch targets.</param>
    public static StochasticProfile ForSegment(
        MelodicSegmentCategory category,
        TextureState texture,
        ModalContract contract) =>
        ForCategory(category, texture, contract);

    private static StochasticProfile ForCategory(
        MelodicSegmentCategory category,
        TextureState texture,
        ModalContract contract)
    {
        var (minNotes, maxNotes) = GetNoteRange(texture, category);

        return category switch
        {
            // Opening: Start at/near finalis (or subfinal), ascend toward tenor
            MelodicSegmentCategory.Opening => new()
            {
                StartDegree = contract.SubfinalPermitted ? contract.SubfinalDegree : 0,
                TargetDegree = contract.TenorDegree,
                AscentBias = 0.6,
                MinNotes = minNotes,
                MaxNotes = maxNotes
            },

            // Sustained: Hover near the tenor (reciting tone)
            MelodicSegmentCategory.Sustained => new()
            {
                StartDegree = contract.TenorDegree,
                TargetDegree = contract.TenorDegree,
                AscentBias = 0.0,
                MinNotes = minNotes,
                MaxNotes = maxNotes
            },

            // Body: Move between mediant and tenor regions
            MelodicSegmentCategory.Body => new()
            {
                StartDegree = contract.MediantDegree,
                TargetDegree = contract.TenorDegree,
                AscentBias = 0.1,
                MinNotes = minNotes,
                MaxNotes = maxNotes
            },

            // Inflection: Dip from tenor toward mediant and return
            MelodicSegmentCategory.Inflection => new()
            {
                StartDegree = contract.TenorDegree,
                TargetDegree = contract.MediantDegree,
                AscentBias = -0.3,
                MinNotes = minNotes,
                MaxNotes = maxNotes
            },

            // Terminal: Descend from mediant region toward finalis
            MelodicSegmentCategory.Terminal => new()
            {
                StartDegree = contract.MediantDegree,
                TargetDegree = 0,
                AscentBias = -0.5,
                MinNotes = minNotes,
                MaxNotes = maxNotes
            },

            // Appendage: Ornamental motion near the finalis
            MelodicSegmentCategory.Appendage => new()
            {
                StartDegree = 0,
                TargetDegree = 0,
                AscentBias = 0.0,
                MinNotes = minNotes,
                MaxNotes = maxNotes
            },

            _ => new()
            {
                StartDegree = 0,
                TargetDegree = 0,
                AscentBias = 0.0,
                MinNotes = minNotes,
                MaxNotes = maxNotes
            }
        };
    }

    /// <summary>
    /// Computes the note count range based on segment category and texture.
    /// Ranges are category-driven (each functional segment has its own typical
    /// note count) with texture providing a density modifier. This reflects
    /// historical chant practice: a Tenor recitation hovers on the reciting
    /// tone for many notes (typically 8–15), an Intonation rises to the tenor
    /// in just 2–3 notes, and a Mediant/Termination cadence resolves in 3–5.
    /// </summary>
    private static (int min, int max) GetNoteRange(
        TextureState texture, MelodicSegmentCategory category)
    {
        // Category-specific base ranges informed by recitation analysis:
        //   Intonation   (Opening)   : 2–4 notes ascending to the tenor (4 gives
        //                              the stepwise climb room; 2 is the rare
        //                              direct-fifth initium gesture — see the weighted
        //                              draw in StochasticWordGenerator.Generate)
        //   Tenor        (Sustained) : 8–15 notes repeated on the reciting tone
        //   Mediant/Termination      : 3–5 notes melodic formula
        //   Body / Inflection / Appendage: bridging/ornamental ranges
        var (baseMin, baseMax) = category switch
        {
            MelodicSegmentCategory.Opening => (2, 4),
            MelodicSegmentCategory.Sustained => (8, 15),
            MelodicSegmentCategory.Body => (3, 6),
            MelodicSegmentCategory.Inflection => (3, 5),
            MelodicSegmentCategory.Terminal => (3, 5),
            MelodicSegmentCategory.Appendage => (4, 8),
            _ => (2, 4)
        };

        // Texture density modifier: Recitative compresses, Ornate expands.
        // Sustained (Tenor recitation) gets a stronger expansion under Ornate
        // since melismatic recitations historically grow significantly longer.
        return texture switch
        {
            TextureState.Recitative => (
                Math.Max(1, (int)Math.Round(baseMin * 0.75)),
                Math.Max(1, (int)Math.Round(baseMax * 0.75))),
            TextureState.SemiOrnate => (baseMin, baseMax),
            TextureState.Ornate => category == MelodicSegmentCategory.Sustained
                ? ((int)Math.Round(baseMin * 1.5), (int)Math.Round(baseMax * 1.5))
                : (baseMin + 1, baseMax + 2),
            _ => (baseMin, baseMax)
        };
    }
}
