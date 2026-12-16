using System.Collections.Immutable;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Provenance describing how a <see cref="FormulaMotive"/> was realized when it
/// was first stored in <see cref="FormulaMemory"/>.
/// </summary>
public enum FormulaMotiveProvenance
{
    Unknown,
    Centonized,
    Corpus,
    Stochastic,
    Differentia,
}

/// <summary>
/// Immutable description of a recurring melodic motive captured by
/// <see cref="FormulaMemory"/>. Identified together with its key as the
/// canonical degree shape for a given <see cref="MelodicSegmentKind"/> /
/// role pair within a single chant generation run.
///
/// <para>The motive stores finalis-relative degrees only; surface synthesis
/// (accent weights, note flags, chronon estimation) remains owned by
/// <see cref="ChantWordProjector"/> and is naturally identical when the
/// degree shape is identical. No transposition is required because the
/// memory key includes <see cref="Mode"/>, so degree semantics stay stable
/// across hits.</para>
/// </summary>
public sealed record FormulaMotive
{
    public required MelodicSegmentKind Kind { get; init; }

    public required int Mode { get; init; }

    public required ImmutableArray<int> Degrees { get; init; }

    /// <summary>
    /// Per-note repercussion (strophic) counts paralleling <see cref="Degrees"/>, or empty.
    /// Memorized so a recurring recitation role replays its collapsed skeleton WITH its
    /// strophic counts (otherwise the replay would lose the recitation's repeated soundings).
    /// </summary>
    public ImmutableArray<int> RepercussionCounts { get; init; } = ImmutableArray<int>.Empty;

    public MelodicClosurePolicy ClosurePolicy { get; init; } = MelodicClosurePolicy.PreserveGeneratedEnding;

    /// <summary>Cento reference echoed onto the produced schematic, when applicable.</summary>
    public string? CentoReference { get; init; }

    public FormulaMotiveProvenance Provenance { get; init; } = FormulaMotiveProvenance.Unknown;
}
