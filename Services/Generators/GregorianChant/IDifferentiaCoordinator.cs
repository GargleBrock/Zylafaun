using System.Collections.Immutable;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Selects and stamps the differentia (psalm-tone termination) that best
/// conjoins a psalm-tone unit with its adjacent antiphon.
/// </summary>
public interface IDifferentiaCoordinator
{
    /// <summary>
    /// Selects the differentia that best conjoins <paramref name="antiphonNode"/>
    /// with its adjacent psalm-tone units and stamps the ID onto all affected nodes.
    /// </summary>
    /// <param name="antiphonNode">The antiphon unit whose opening pitch drives selection.</param>
    /// <param name="mode">Chant mode (1–8) of the antiphon.</param>
    /// <param name="openingDegrees">
    /// Scale degrees of the antiphon's first word. The first element is used as
    /// the opening pitch for differentia matching.
    /// </param>
    /// <param name="root">Suite root whose psalm-tone children receive the stamped ID.</param>
    void SelectForConjunction(
        ChantUnitNode antiphonNode,
        int mode,
        ImmutableArray<int> openingDegrees,
        ChantSuiteNode root);
}
