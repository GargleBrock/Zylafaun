using System;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// How the phrase-type contour (ISS-071) and the arsis/thesis registral breath (ISS-070)
/// combine when they both want to steer the walker — ArsisThesis_DimensionalDials.md §13.
/// </summary>
public enum TypeBreathMode
{
    /// <summary>
    /// The default. The phrase type owns the endpoints (entry/target windows) and the
    /// breath's crest is <b>clamped to the type's window ceiling</b> — the breath shapes the
    /// path between the type's endpoints but cannot carry the line past them. "Type =
    /// skeleton, breath = traversal."
    /// </summary>
    Layered,

    /// <summary>
    /// The breath's crest is <b>unclamped</b>: it may rise above the type's window ceiling,
    /// and the type degrades to a default seed. The mode we may switch to after a listening
    /// pass if Layered proves too constraining (§13).
    /// </summary>
    Merged,
}

/// <summary>
/// The resolved walker steering — the four quantities ArsisThesis_DimensionalDials.md §13
/// names ("entry/target windows, AscentBias, apex"). It is both the phrase type's
/// contribution (built by <see cref="TypeBreathResolver.FromType"/>) and the output of
/// <see cref="TypeBreathResolver.Resolve"/>, so the breath modulates a value of the same
/// shape the type produced.
/// </summary>
/// <param name="Entry">The entry window the first word's opening note aims at (the type's; an endpoint).</param>
/// <param name="Target">The target window the last word's closing note lands in (the type's; an endpoint).</param>
/// <param name="AscentBias">The walker's directional lean in [-1,1] (type's, possibly intensified by the breath).</param>
/// <param name="ApexDegree">The crest's peak degree (the <i>culmen</i> height, relative to finalis).</param>
/// <param name="ApexFraction">Where the culmen sits in the phrase, as a fraction in [0,1]; null = auto.</param>
public sealed record ContourSteering(
    PitchConstraint Entry,
    PitchConstraint Target,
    double AscentBias,
    int ApexDegree,
    double? ApexFraction);

/// <summary>
/// The arsis/thesis registral dimension's contribution to walker steering (§11, §13),
/// derived from the resolved Registral <see cref="Dial"/> and the breath apex. It is a
/// pure delta over the type's steering — never an absolute — so that an inert breath is an
/// exact no-op.
/// </summary>
/// <param name="AscentBiasDelta">
/// Added to the type's <see cref="ContourSteering.AscentBias"/>: positive = registral arsis
/// (climb, hold the arc open), negative = thesis (settle sooner). Sourced from the Registral
/// dial's <c>Bias × Weight</c>.
/// </param>
/// <param name="ApexLift">
/// Degrees by which the breath wants the crest to rise above the type's natural window
/// ceiling. In <see cref="TypeBreathMode.Layered"/> this is clamped away; in
/// <see cref="TypeBreathMode.Merged"/> it carries the line above the type's range.
/// </param>
/// <param name="ApexFraction">Where the breath places the culmen in [0,1]; null = leave the type's.</param>
public readonly record struct RegistralBreathDrive(
    double AscentBiasDelta,
    int ApexLift,
    double? ApexFraction)
{
    /// <summary>The inert breath — an exact no-op at the resolver (the byte-identical seam).</summary>
    public static readonly RegistralBreathDrive Neutral = new(0.0, 0, null);

    /// <summary>
    /// D443 twenty-first amendment (<see cref="RegistralCrest"/>): the scale degree (from the
    /// final) this WORD must climb to and not pass — set by the phrase on the one word a rising
    /// breath makes its apex word. Null = none.
    /// </summary>
    public int? CrestDegree { get; init; }

    /// <summary>
    /// D443 twenty-first amendment (<see cref="RegistralCrest"/>): the scale degree (from the
    /// final) a settling breath holds the phrase's walked words under — set by the phrase on
    /// every word. Null = none.
    /// </summary>
    public int? CrestCeiling { get; init; }

    /// <summary>True when this contributes nothing — the resolver returns the type steering untouched.</summary>
    public bool IsNeutral => AscentBiasDelta == 0.0 && ApexLift == 0 && ApexFraction is null
        && CrestDegree is null && CrestCeiling is null;

    /// <summary>
    /// Derives the registral breath from the resolved Registral <see cref="Dial"/>
    /// (ArsisThesis_DimensionalDials.md §11, §13). The ascent lean is the dial's
    /// <c>Bias × Weight</c> — an arsis lean (Bias &gt; 0) climbs, a thesis lean settles, and
    /// the amplitude (Weight, the folded "depth") scales how much. The result is in [-1,1]
    /// because Bias ∈ [-1,1] and Weight ∈ [0,1].
    ///
    /// <para><b>Stage 6 scope:</b> only the ascent lean is derived; the crest lift
    /// (<see cref="ApexLift"/>) and apex placement (<see cref="ApexFraction"/>) stay at their
    /// no-op defaults until Stage 7 coordinates the apex across the rhythm/dynamics dimensions.
    /// So an inert (weight-0 or unbiased) Registral dial yields <see cref="Neutral"/>.</para>
    /// </summary>
    public static RegistralBreathDrive FromDial(Dial registral) =>
        new(AscentBiasDelta: registral.Bias * registral.Weight, ApexLift: 0, ApexFraction: null);
}

/// <summary>
/// The single seam where the phrase-type contour and the registral breath combine into one
/// walker steering (ArsisThesis_DimensionalDials.md §13). It exists so the layering rule
/// lives in exactly one place: reversing it (Layered ⇄ Merged after a listening pass) is a
/// one-argument change here, never a rewrite spread across call sites.
///
/// <para><b>Stage 5 is inert by construction:</b> nothing calls <see cref="Resolve"/> yet,
/// and when Stage 6 does it passes <see cref="RegistralBreathDrive.Neutral"/> until the
/// registral breath is authored and the contour gate is on — and a neutral breath is an
/// exact pass-through, so realization stays byte-identical.</para>
/// </summary>
public static class TypeBreathResolver
{
    /// <summary>
    /// Combines the phrase type's steering with the registral breath's contribution under the
    /// given <paramref name="mode"/>. The type always owns the endpoints (entry/target); the
    /// breath modulates the ascent lean and the crest. A neutral breath returns
    /// <paramref name="type"/> unchanged.
    /// </summary>
    public static ContourSteering Resolve(
        ContourSteering type, RegistralBreathDrive breath, TypeBreathMode mode)
    {
        ArgumentNullException.ThrowIfNull(type);

        // The byte-identical seam: an inert breath never alters the type's steering.
        if (breath.IsNeutral)
            return type;

        double ascent = Math.Clamp(type.AscentBias + breath.AscentBiasDelta, -1.0, 1.0);

        // The type owns the endpoints in BOTH modes (entry/target are the skeleton). Only the
        // crest differs: Layered clamps it to the type's window ceiling — the highest degree
        // the entry/target windows themselves reach — so the breath can lift the line up to,
        // but not past, the type's range. Merged lets the lift carry it above that ceiling.
        int typeCeiling = Math.Max(type.ApexDegree, Math.Max(type.Entry.MaxPitch, type.Target.MaxPitch));
        int desiredApex = type.ApexDegree + breath.ApexLift;
        int apexDegree = mode == TypeBreathMode.Merged
            ? desiredApex
            : Math.Min(desiredApex, typeCeiling);

        // The apex placement is the breath's when it sets one; otherwise the type's.
        double? apexFraction = breath.ApexFraction ?? type.ApexFraction;

        return type with
        {
            AscentBias = ascent,
            ApexDegree = apexDegree,
            ApexFraction = apexFraction,
        };
    }

    /// <summary>
    /// Builds the type-side steering from a resolved phrase contour contract and the walker's
    /// category/behavior ascent bias. The crest defaults to the top of the type's own windows,
    /// so an unlifted breath leaves it exactly there.
    /// </summary>
    public static ContourSteering FromType(PhraseRealizationContract contract, double ascentBias)
    {
        ArgumentNullException.ThrowIfNull(contract);
        int ceiling = Math.Max(contract.Entry.MaxPitch, contract.Target.MaxPitch);
        return new ContourSteering(
            contract.Entry, contract.Target, ascentBias, ApexDegree: ceiling, ApexFraction: null);
    }
}
