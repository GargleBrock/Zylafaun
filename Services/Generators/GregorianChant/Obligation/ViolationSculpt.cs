using System;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// The per-dimension sculpt of a thesis-violation (ArsisThesis_DimensionalDials.md §10):
/// one weight in <c>[0,1]</c> for each of the seven dimensions, saying how much that
/// dimension participates when the thesis violates the inverse coupling. A violation is
/// not monolithic — it is sculptable across the abstractions.
///
/// <para>Read from the other end, the same number is that dimension's <i>coupling
/// preference</i>: <c>0</c> = the dimension always honours the coupling (strong
/// preference); <c>1</c> = free to depart (no preference). So the "tunable preference
/// rule" is subsumed here, not a separate control. This is also where the old
/// per-dimension <c>ViolationTolerance</c> (removed from <see cref="Dial"/>) now lives.</para>
///
/// <para>A value type: <c>default</c> is all-zero = <see cref="Neutral"/> (no
/// participation, full coupling preference, behaviour-preserving). Immutable,
/// value-equal, deterministically serialised (named fields, fixed order).</para>
/// </summary>
public readonly record struct ViolationSculpt
{
    /// <summary>(1) Rhythmic participation weight, <c>[0,1]</c>.</summary>
    public double Rhythmic { get; init; }
    /// <summary>(2) Registral participation weight, <c>[0,1]</c>.</summary>
    public double Registral { get; init; }
    /// <summary>(3) Modal-centric participation weight, <c>[0,1]</c>.</summary>
    public double ModalCentric { get; init; }
    /// <summary>(4) Prosodic participation weight, <c>[0,1]</c>.</summary>
    public double Prosodic { get; init; }
    /// <summary>(5) Syntactic participation weight, <c>[0,1]</c>.</summary>
    public double Syntactic { get; init; }
    /// <summary>(6) Textural participation weight, <c>[0,1]</c>.</summary>
    public double Textural { get; init; }
    /// <summary>(7) Dynamic participation weight, <c>[0,1]</c>.</summary>
    public double Dynamic { get; init; }

    /// <summary>No participation in any dimension (all zero) — full coupling preference.</summary>
    public static readonly ViolationSculpt Neutral = default;

    /// <summary>The participation weight for one dimension.</summary>
    public double this[ObligationDimension dimension] => dimension switch
    {
        ObligationDimension.Rhythmic => Rhythmic,
        ObligationDimension.Registral => Registral,
        ObligationDimension.ModalCentric => ModalCentric,
        ObligationDimension.Prosodic => Prosodic,
        ObligationDimension.Syntactic => Syntactic,
        ObligationDimension.Textural => Textural,
        ObligationDimension.Dynamic => Dynamic,
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, "Unknown dimension"),
    };

    /// <summary>A copy with one dimension's weight replaced.</summary>
    public ViolationSculpt With(ObligationDimension dimension, double weight) => dimension switch
    {
        ObligationDimension.Rhythmic => this with { Rhythmic = weight },
        ObligationDimension.Registral => this with { Registral = weight },
        ObligationDimension.ModalCentric => this with { ModalCentric = weight },
        ObligationDimension.Prosodic => this with { Prosodic = weight },
        ObligationDimension.Syntactic => this with { Syntactic = weight },
        ObligationDimension.Textural => this with { Textural = weight },
        ObligationDimension.Dynamic => this with { Dynamic = weight },
        _ => throw new ArgumentOutOfRangeException(nameof(dimension), dimension, "Unknown dimension"),
    };

    /// <summary>A copy with every weight clamped to <c>[0,1]</c>.</summary>
    public ViolationSculpt Clamped() => new()
    {
        Rhythmic = Math.Clamp(Rhythmic, 0.0, 1.0),
        Registral = Math.Clamp(Registral, 0.0, 1.0),
        ModalCentric = Math.Clamp(ModalCentric, 0.0, 1.0),
        Prosodic = Math.Clamp(Prosodic, 0.0, 1.0),
        Syntactic = Math.Clamp(Syntactic, 0.0, 1.0),
        Textural = Math.Clamp(Textural, 0.0, 1.0),
        Dynamic = Math.Clamp(Dynamic, 0.0, 1.0),
    };
}
