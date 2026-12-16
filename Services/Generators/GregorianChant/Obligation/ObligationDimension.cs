using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// The seven parametrically-orthogonal dimensions of the arsis/thesis obligation
/// model — see <c>Analysis_for_Implementation_docs/ArsisThesis_DimensionalDials.md</c> §2.
/// Each dimension posts obligations under its arsis (impulse) pole and discharges
/// them at its thesis (repose) pole, and each carries exactly one <see cref="Dial"/>.
///
/// <para>Enum order is the canonical iteration and serialization order; do not
/// reorder it (that would change serialized recipes and break the seed-reproducibility
/// invariant). Any future dimension appends at the end.</para>
/// </summary>
public enum ObligationDimension
{
    /// <summary>(1) Rhythmic: a durational impulse (<i>élan</i>) owes its settling (ictus + <i>mora vocis</i>).</summary>
    Rhythmic = 0,

    /// <summary>(2) Registral: an ascent toward the <i>culmen</i> owes a descent to repose.</summary>
    Registral = 1,

    /// <summary>
    /// (3) Modal-centric: departure from the finalis/tenor (incl. the b-fa/b-mi color)
    /// owes a cadential return. Modal-centric, NOT tonal — chant has no functional
    /// harmony; the pull is toward the modal degrees.
    /// </summary>
    ModalCentric = 2,

    /// <summary>(4) Prosodic: the tonic syllable's lift owes a post-tonic <i>clausula</i>.</summary>
    Prosodic = 3,

    /// <summary>(5) Syntactic: an opened division (protasis) owes its close (apodosis).</summary>
    Syntactic = 4,

    /// <summary>(6) Textural: an outpouring (<i>melisma</i>/<i>jubilus</i>) owes a gathering-in at cadence.</summary>
    Textural = 5,

    /// <summary>
    /// (7) Dynamic: a swell toward culmination owes a subsidence. Interpretive;
    /// absorbs the legacy velocity-domain <c>ArsisThesisStrength</c> (Decision 1, §8).
    /// </summary>
    Dynamic = 6,
}

/// <summary>Convenience accessors over <see cref="ObligationDimension"/>.</summary>
public static class ObligationDimensions
{
    /// <summary>All seven dimensions in canonical (enum) order.</summary>
    public static readonly IReadOnlyList<ObligationDimension> All =
    [
        ObligationDimension.Rhythmic,
        ObligationDimension.Registral,
        ObligationDimension.ModalCentric,
        ObligationDimension.Prosodic,
        ObligationDimension.Syntactic,
        ObligationDimension.Textural,
        ObligationDimension.Dynamic,
    ];

    /// <summary>The number of dimensions (7).</summary>
    public const int Count = 7;
}
