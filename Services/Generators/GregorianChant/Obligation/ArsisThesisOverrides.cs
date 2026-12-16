using System.Text.Json.Serialization;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// A sparse, per-dimension override of <see cref="ArsisThesisControls"/>, stored on a
/// unit or phrase node. Each dimension is nullable; <c>null</c> means "inherit the
/// resolved value from the nearest ancestor that set it"
/// (ArsisThesis_DimensionalDials.md §9). An empty bag (all null) is indistinguishable
/// from no override — the inherit-everything, byte-identical case.
///
/// <para>Override is per-dimension (the <see cref="Dial"/> is the unit of policy), not
/// per-field — matching the per-group override idiom of <c>PhraseContourOverrides</c>.
/// Immutable and value-equal.</para>
/// </summary>
public sealed record ArsisThesisOverrides
{
    /// <summary>Rhythmic dial override ([1]); null = inherit.</summary>
    public Dial? Rhythmic { get; init; }

    /// <summary>Registral dial override ([2]); null = inherit.</summary>
    public Dial? Registral { get; init; }

    /// <summary>Modal-centric dial override ([3]); null = inherit.</summary>
    public Dial? ModalCentric { get; init; }

    /// <summary>Prosodic dial override ([4]); null = inherit.</summary>
    public Dial? Prosodic { get; init; }

    /// <summary>Syntactic dial override ([5]); null = inherit.</summary>
    public Dial? Syntactic { get; init; }

    /// <summary>Textural dial override ([6]); null = inherit.</summary>
    public Dial? Textural { get; init; }

    /// <summary>Dynamic dial override ([7]); null = inherit.</summary>
    public Dial? Dynamic { get; init; }

    /// <summary>
    /// Breath-layer apex override (ArsisThesis_DimensionalDials.md §12): where the shared
    /// <i>culmen</i> sits, as a fraction in <c>[0,1]</c>. <c>null</c> = inherit. This is
    /// the one override that is not a per-dimension <see cref="Dial"/> — the apex is a
    /// property of the whole breath, not of a single dimension.
    /// </summary>
    public double? ApexPosition { get; init; }

    /// <summary>True when nothing is overridden — equivalent to no override at all.</summary>
    [JsonIgnore]
    public bool IsEmpty =>
        Rhythmic is null && Registral is null && ModalCentric is null
        && Prosodic is null && Syntactic is null && Textural is null && Dynamic is null
        && ApexPosition is null;

    /// <summary>The override dial for one dimension, or null if that dimension inherits.</summary>
    public Dial? this[ObligationDimension dimension] => dimension switch
    {
        ObligationDimension.Rhythmic => Rhythmic,
        ObligationDimension.Registral => Registral,
        ObligationDimension.ModalCentric => ModalCentric,
        ObligationDimension.Prosodic => Prosodic,
        ObligationDimension.Syntactic => Syntactic,
        ObligationDimension.Textural => Textural,
        ObligationDimension.Dynamic => Dynamic,
        _ => null,
    };
}
