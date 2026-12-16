namespace Zylafaun.Models
{
    /// <summary>
    /// A-metric rest for free-meter chant.
    /// StartTime and Duration are chronons (composition mode).
    /// </summary>
    public class ZyAMRest : ChannelEvent, ICloneable
    {
        public override ChannelEventMidi EventType => ChannelEventMidi.AmetricRest;

        public ZyAMRest(ulong startTime = 0, ulong duration = 1, int channel = 0)
            : base(startTime, channel)
        {
            MetricChronons = Math.Max(1UL, duration);
        }

        public ZyAMRest(long startTime, long duration, int channel = 0)
            : base(startTime, channel)
        {
            MetricChronons = (ulong?)Math.Max(1L, duration);
        }

        /// <summary>
        /// Creates a deep copy of this a-metric rest.
        /// </summary>
        public object Clone()
        {
            return new ZyAMRest(
                startTime: StartTime,
                duration: MetricChronons ?? 1UL,
                channel: Channel)
            {
                AbsoluteStartTime = this.AbsoluteStartTime,
                MeasureNumber = this.MeasureNumber,
                IsMuted = this.IsMuted,
                SourceKind = this.SourceKind,
                AlteredByUser = this.AlteredByUser, // D141: travels with the copy
                // Preserve the link back to the word this rest breathes for
                // (ISS-075) — mirrors ZyNote.Clone / ZyRest.Clone.
                ProgenitorLink = this.ProgenitorLink
            };
        }
    }
}
