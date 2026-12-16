namespace Zylafaun.Models
{
    /// <summary>
    /// Which end of a paired span an endpoint is. A span is stored as two point-events — an
    /// <see cref="Open"/> end and a <see cref="Close"/> end — linked by a shared span id.
    /// </summary>
    public enum SpanBoundary
    {
        Open,
        Close
    }

    /// <summary>
    /// A span (bounded) context marker: governs only between a start and an end. Per the agreed design a
    /// span is stored as PAIRED point-events linked by a shared <see cref="SpanId"/> — so this class
    /// represents ONE endpoint of that pair, with <see cref="Boundary"/> saying which end. The span's
    /// extent is implicit (the distance between the two endpoints), which is why an endpoint is itself
    /// durationless and, like a point marker, exempt from the zero-duration sweep.
    ///
    /// <para>Each concrete kind declares an <see cref="OverlapPolicy"/> — HAS-A, not IS-A — governing how
    /// two spans of that kind may coincide. Concrete kinds: <see cref="ZyTuplet"/>, <see cref="ZySlur"/>,
    /// <see cref="ZyHairpin"/>, <see cref="ZyOttava"/>, <see cref="ZyPedal"/>.
    /// See CONTEXT_META_MARKERS_DESIGN.md.</para>
    /// </summary>
    public abstract class SpanMarker : ChronLine
    {
        /// <summary>Shared id linking the two endpoints of one span. Both ends carry the same value.</summary>
        public string SpanId { get; set; } = Guid.NewGuid().ToString();

        /// <summary>Which end of the span this endpoint is.</summary>
        public SpanBoundary Boundary { get; set; } = SpanBoundary.Open;

        /// <summary>
        /// The overlap/nesting policy for this span kind (a shared, stateless singleton). Declared per kind.
        /// </summary>
        public abstract OverlapPolicy Policy { get; }
    }
}
