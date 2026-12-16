namespace Zylafaun.Models
{
    /// <summary>
    /// A point (open-ended) context marker: a single position that governs forward until the next
    /// same-kind marker supersedes it. Point markers are durationless —
    /// <see cref="ChannelEvent.MetricChronons"/> stays null (HasDuration == false), which is precisely
    /// why the span machinery must exempt markers by type.
    ///
    /// <para>Concrete kinds: <see cref="ZyTimeSignature"/>, <see cref="ZyKeySignature"/>,
    /// <see cref="ZyTempoChange"/>, <see cref="ZyClef"/>.</para>
    /// </summary>
    public abstract class PointMarker : ChronLine
    {
        protected PointMarker() : base()
        {
            // Durationless by nature: leave MetricChronons null (the base ctor already does).
        }
    }
}
