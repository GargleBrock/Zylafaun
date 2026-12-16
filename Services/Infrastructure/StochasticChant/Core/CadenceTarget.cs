namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    /// <summary>
    /// Classifies which modal structural tone a cadence pattern resolves to.
    /// Used by <see cref="CadenceDetectionTable"/> to separate cadence patterns
    /// into independently loadable tables for finals and tenors.
    /// </summary>
    public enum CadenceTarget : byte
    {
        /// <summary>Cadence resolves to the modal final (scale degree 0).</summary>
        Final,

        /// <summary>Cadence resolves to the modal tenor/dominant.</summary>
        Tenor,

        /// <summary>
        /// Cadence resolves to a participatory pitch (non-structural tone permitted
        /// as a fallback terminal). Used only when no Final or Tenor cadence can be
        /// fitted within the configured reparse window. Patterns in this list are
        /// data-driven; if the list is empty, the allocator falls back to the
        /// hardcoded participatory rule (default quarter, match-if-longer).
        /// </summary>
        Participatory
    }
}
