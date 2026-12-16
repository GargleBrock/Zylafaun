namespace Zylafaun.Models
{
    /// <summary>
    /// A-metric artifact placeholder (free-meter annotation event).
    /// StartTime and Duration are chronons (composition mode).
    /// </summary>
    public class ZyAMArtifact : ChannelEvent, ICloneable
    {
        public string Label { get; set; }

        public override ChannelEventMidi EventType => ChannelEventMidi.AmetricArtifact;

        /// <summary>An artifact carries no event number (D448 third amendment).</summary>
        public override bool TakesEventId => false;

        public ZyAMArtifact(string label, ulong startTime = 0, ulong duration = 1, int channel = 0)
            : base(startTime, channel)
        {
            Label = label;
            MetricChronons = Math.Max(1UL, duration);
        }

        public ZyAMArtifact(string label, long startTime, long duration, int channel = 0)
            : base(startTime, channel)
        {
            Label = label;
            MetricChronons = (ulong?)Math.Max(1L, duration);
        }

        /// <summary>
        /// Creates a deep copy of this a-metric artifact.
        /// </summary>
        public object Clone()
        {
            return new ZyAMArtifact(
                label: Label,
                startTime: StartTime,
                duration: MetricChronons ?? 1UL,
                channel: Channel)
            {
                AbsoluteStartTime = this.AbsoluteStartTime,
                MeasureNumber = this.MeasureNumber,
                IsMuted = this.IsMuted,
                SourceKind = this.SourceKind,
                AlteredByUser = this.AlteredByUser // D141: travels with the copy
            };
        }
    }
}
