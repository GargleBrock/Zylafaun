using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Converts one <see cref="ChantMelodyGenerator.ChantUnitResult"/> into a
/// <see cref="SurfaceEmission"/> using a specific rhythmic rendering strategy
/// (metric bar-stream or legacy a-metric one-bar-per-word).
/// </summary>
public interface ISurfaceEmissionStrategy
{
    /// <summary>
    /// Renders <paramref name="unit"/> to a surface emission, or returns
    /// <c>null</c> when the unit produces no output (e.g. empty word list).
    /// </summary>
    /// <param name="restLengths">The unit's resolved graded rest lengths (ISS-073),
    /// driving the cadence/breath terminator durations. The metric strategy consumes them;
    /// the a-metric one-bar-per-word strategy inserts no boundary rests and ignores them.</param>
    /// <param name="originChronon">Where the unit begins on the piece's timeline (D441): Free
    /// Metric lengthens a rest so it ends on a beat or bar line, which needs the unit's place
    /// against the piece's bar lines. 0 = the unit begins on the piece's first bar line.</param>
    SurfaceEmission? Emit(
        ChantMelodyGenerator.ChantUnitResult unit,
        RhythmApproach approach,
        string resourceNameId,
        Random rng,
        RestLengthControls restLengths,
        ulong originChronon = 0);
}
