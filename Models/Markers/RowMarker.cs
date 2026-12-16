namespace Zylafaun.Models
{
    /// <summary>
    /// The two marker types a tone row carries (his spec 2026-07-27, D36).
    /// Numeric positions are load-bearing for persisted assets — append only,
    /// never reorder.
    /// </summary>
    public enum RowMarkerKind
    {
        /// <summary>Names ONE order position.</summary>
        Point,

        /// <summary>Names a contiguous run of order positions.</summary>
        Span,
    }

    /// <summary>
    /// A marker on a tone row (his spec 2026-07-27, D36): a POINT marker names
    /// one order position (FirstColumn == LastColumn), a SPAN marker a
    /// contiguous run of them; every marker carries the text ID the user
    /// entered at creation.
    ///
    /// Markers attach to ORDER POSITIONS (0-based indices into the row), not to
    /// the notes standing in them, so they survive generation, edits, and block
    /// moves. Because a position is an index into the row and not a moment in
    /// time, a marker is independent of whatever rhythm a row is later given.
    ///
    /// A marker is PART OF THE ROW DATA (his ruling 2026-07-28, D42): it rides
    /// with the row into a Trials entry and into a saved melody asset, where it
    /// is stored as order positions and round-tripped to disk.
    /// </summary>
    public sealed record RowMarker(RowMarkerKind Kind, int FirstColumn, int LastColumn, string TextId);
}
