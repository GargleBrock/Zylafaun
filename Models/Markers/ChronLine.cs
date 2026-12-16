namespace Zylafaun.Models
{
    /// <summary>
    /// A ChronLine's rank in the division hierarchy — its structural weight. Barlines are the measure-level
    /// ChronLines in metric music; the chant divisiones are this same ladder without metric content.
    /// Refinable (beat / measure / phrase-section for now).
    /// </summary>
    public enum ChronLevel
    {
        /// <summary>Sub-measure — beat / subdivision reference.</summary>
        Fine,

        /// <summary>Measure-level — the barline level in metric music.</summary>
        Measure,

        /// <summary>Super-measure — phrase / section / hypermeasure.</summary>
        Coarse
    }

    /// <summary>
    /// How a ChronLine came to exist. Load-bearing: a meter change regenerates <see cref="Derived"/> lines
    /// (e.g. barlines derived from a time signature) but must never disturb <see cref="Authored"/> lines
    /// (hand-placed or imported), and only authored lines are hand-editable.
    /// </summary>
    public enum ChronOrigin
    {
        /// <summary>Placed or imported by hand; stable across meter changes; hand-editable.</summary>
        Authored,

        /// <summary>Regenerated from a meter (e.g. a barline); moved/replaced when the meter changes.</summary>
        Derived
    }

    /// <summary>
    /// A <b>ChronLine</b> — a distinguished instant on the chronon axis, a vertical cut across the timeline.
    /// The general positional-division primitive: a <b>barline</b> is the special case (a metric ChronLine
    /// at <see cref="ChronLevel.Measure"/>), a <b>marker</b> is a ChronLine carrying content
    /// (<see cref="PointMarker"/> / <see cref="SpanMarker"/>), and a <b>span</b> is two linked ChronLines.
    /// A ChronLine is neutral by itself; what it MEANS is carried by <see cref="Tags"/>.
    ///
    /// <para>A ChronLine is a <see cref="ChannelEvent"/> so it lives inline in the channel's event stream,
    /// score-native, exactly where a note would (as in MusicXML / MIDI / AlphaTab). Its true anchor is
    /// <see cref="ChannelEvent.AbsoluteStartTime"/>; the measure + within-measure position is a derived
    /// bucket over the current grid, not its identity. Every ChronLine is durationless in storage (a point
    /// is open-ended; a span endpoint's extent is implicit) — this is the single type the span machinery
    /// (NormalizeEvents / resize / split) must exempt BY TYPE so a durationless division is not swept away
    /// as if it were a zero-duration note.</para>
    ///
    /// <para><b>Scope</b> (master vs voice) is <b>positional</b> — decided by which channel holds the
    /// ChronLine (the master / Foundation channel vs a voice channel), not stored here. See
    /// CONTEXT_META_MARKERS_DESIGN.md.</para>
    /// </summary>
    public abstract class ChronLine : ChannelEvent
    {
        /// <summary>This ChronLine's rank in the division hierarchy (beat / measure / phrase). Default measure.</summary>
        public ChronLevel Level { get; set; } = ChronLevel.Measure;

        /// <summary>Authored (hand-placed / imported) vs Derived (regenerated from a meter). Default authored.</summary>
        public ChronOrigin Origin { get; set; } = ChronOrigin.Authored;

        /// <summary>
        /// Open-ended classification tags (tag-name → object). The load-bearing ones — <see cref="Role"/>
        /// and <see cref="Visibility"/> — are read via the typed accessors below; anything else is general
        /// metadata. Values may be shared stateless singletons or per-instance owned objects.
        /// </summary>
        public DataTagSet Tags { get; } = new DataTagSet();

        /// <summary>
        /// The reading role that governs consumption (notation / structurally-expressive / meta), or null
        /// if unclassified. Read from the <c>role</c> DataTag.
        /// </summary>
        public IReadingRole? Role => Tags.Get<IReadingRole>(DataTagKeys.Role);

        /// <summary>
        /// Whether this appears in the printed score, and its MarkerLane color token, or null if
        /// unclassified. Read from the <c>score-visibility</c> DataTag.
        /// </summary>
        public IScoreVisibility? Visibility => Tags.Get<IScoreVisibility>(DataTagKeys.ScoreVisibility);
    }
}
