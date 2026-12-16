using System.Collections.Immutable;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Standard implementation of <see cref="IDifferentiaCoordinator"/>.
/// </summary>
public sealed class DefaultDifferentiaCoordinator : IDifferentiaCoordinator
{
    /// <inheritdoc/>
    public void SelectForConjunction(
        ChantUnitNode antiphonNode,
        int mode,
        ImmutableArray<int> openingDegrees,
        ChantSuiteNode root)
    {
        if (openingDegrees.IsDefaultOrEmpty)
            return;

        int openingDegree = openingDegrees[0];

        string? openingPitchName = DifferentiaLibrary.DegreeToPitchName(openingDegree, mode);
        if (openingPitchName is null)
            return;

        var bestDifferentia = DifferentiaLibrary.SelectForConjunction(mode, openingPitchName);
        if (bestDifferentia is not { } diff)
            return;

        antiphonNode.DifferentiaId = diff.Id;

        // Stamp the differentia onto adjacent psalm-tone unit nodes so
        // they know which ending to use for the EUOUAE termination.
        // Always overwrite — on re-generation the antiphon opening pitch
        // may have changed, so stale differentia IDs must be replaced.
        foreach (var sibling in root.Children.OfType<ChantUnitNode>())
        {
            if (sibling != antiphonNode
                && sibling.ChantLevelKind is ChantLevelKind.PsalmTone or ChantLevelKind.GloriaPatri)
            {
                sibling.DifferentiaId = diff.Id;
            }
        }
    }
}
