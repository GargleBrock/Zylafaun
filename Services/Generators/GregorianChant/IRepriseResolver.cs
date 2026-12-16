using System.Collections.Immutable;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Encapsulates all reprise-handling concerns: detecting bookend pairs in the
/// suite tree, inheriting differentia from a source unit, and cloning a finished
/// surface emission so the source and reprise copies remain independent.
/// </summary>
public interface IRepriseResolver
{
    /// <summary>
    /// Walks <paramref name="root"/> and stamps <see cref="ChantUnitNode.IsReprise"/>
    /// / <see cref="ChantUnitNode.RepriseSourceIndex"/> on units that form bookend
    /// pairs (exactly two non-reprise units of the same <see cref="ChantLevelKind"/>).
    /// Already-stamped flags are left untouched.
    /// </summary>
    void DetectAndStamp(ChantSuiteNode root);

    /// <summary>
    /// Copies the differentia ID from the source unit (identified via
    /// <see cref="ChantUnitNode.RepriseSourceIndex"/>) onto
    /// <paramref name="repriseNode"/> so both share the same conjunction context.
    /// </summary>
    void InheritDifferentiaFromSource(ChantUnitNode repriseNode, ChantSuiteNode root);

    /// <summary>
    /// Returns a deep copy of <paramref name="source"/> with fresh
    /// <see cref="ChannelBar"/> instances, so source and clone can be
    /// iterated and merged independently by downstream consumers.
    /// </summary>
    SurfaceEmission CloneEmission(SurfaceEmission source);
}
