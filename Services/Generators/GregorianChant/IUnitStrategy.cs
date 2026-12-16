namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Strategy for realizing the melodic content of a single chant unit.
/// Returns <c>null</c> when the strategy does not apply to the unit or produces no output;
/// the caller falls back to the next strategy or an empty result.
/// </summary>
public interface IUnitStrategy
{
    ChantMelodyGenerator.ChantUnitResult? Generate(
        ChantUnitStrategyRequest req,
        CancellationToken cancellationToken = default);
}
