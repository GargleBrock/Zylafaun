using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Cadence;

/// <summary>
/// Resolves the forward target of a <see cref="MelodicSegmentKind.Preparatio"/> —
/// the degree it should hand off to, derived from the KIND of the word that
/// FOLLOWS it (ISS-074 follow-up; user obs 2026-06-21: "I'd like our preparations
/// to literally act as preparations for whatever comes next").
/// </summary>
/// <remarks>
/// <para>
/// A Preparatio's job is to LEAD INTO the next word, not to cadence. Until now the
/// only forward signal a Preparatio had was the next kind's
/// <see cref="MelodicSegmentBehavior.PreferredOpeningAnchor"/>, which is
/// <see cref="MelodicAnchor.None"/> for terminal and appendage kinds — so a
/// Preparatio before a <c>Termination</c> (the canonical pairing) got NO lead-in
/// signal at all and free-walked. This resolver closes that blind spot by mapping
/// the next word's <see cref="MelodicSegmentCategory"/> to a concrete hand-off
/// degree, and the branch IS the manner: a target below the line makes the
/// Preparatio descend, one above makes it rise.
/// </para>
/// <para>
/// The targets are the playground's starting bias, not musical law — tune freely:
/// <list type="bullet">
///   <item><b>Terminal / Appendage</b> → the pre-cadential <b>mediant</b> (a third
///   above the final), where a cadential descent launches. The Preparatio delivers
///   the line here, poised above the final, and the Termination resolves it — the
///   Preparatio itself never lands on the final (FUNC-PREP-01).</item>
///   <item><b>Sustained / Body / Inflection</b> → the <b>tenor</b> (reciting tone),
///   so the Preparatio leads up/into recitation or a medial articulation.</item>
///   <item><b>Opening</b> → the <b>finalis</b>, where an opening gesture rises from.</item>
/// </list>
/// Pure and deterministic; consumes no RNG. Returns <c>null</c> only for an
/// unrecognized category, leaving the Preparatio on its prior behavior.
/// </para>
/// </remarks>
public static class PreparationLeadInResolver
{
    /// <summary>
    /// The degree a Preparatio should hand off to so it genuinely prepares the
    /// <paramref name="nextKind"/> that follows it, resolved against
    /// <paramref name="contract"/>. Null for an unrecognized category.
    /// </summary>
    public static int? Resolve(MelodicSegmentKind nextKind, ModalContract contract)
    {
        ArgumentNullException.ThrowIfNull(contract);

        return nextKind.GetCategory() switch
        {
            // A final cadence launches its descent from around the mediant; deliver
            // the line there, poised a third above the final.
            MelodicSegmentCategory.Terminal => contract.MediantDegree,
            MelodicSegmentCategory.Appendage => contract.MediantDegree,

            // Recitation, body, and medial articulations sit on / fall from the tenor.
            MelodicSegmentCategory.Sustained => contract.TenorDegree,
            MelodicSegmentCategory.Body => contract.TenorDegree,
            MelodicSegmentCategory.Inflection => contract.TenorDegree,

            // An opening gesture rises from the final.
            MelodicSegmentCategory.Opening => contract.FinalisDegree,

            _ => null,
        };
    }
}
