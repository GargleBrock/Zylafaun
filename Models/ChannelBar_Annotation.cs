namespace Zylafaun.Models
{
    /// <summary>
    /// Channel bar for the annotation channel (<see cref="ChannelKind.Annotation"/>). Holds only
    /// <see cref="ChronLine"/> events — durationless tags/markers carrying information about the
    /// composition (e.g. <see cref="ZyResponsorialSection"/> endpoints), placed by hand or derived
    /// from the deep structure. Never holds notes or rests.
    /// </summary>
    public class ChannelBar_Annotation : ChannelBar
    {
        public override string ChannelBarType => "Annotation";

        public ChannelBar_Annotation(int channelIndex, int measureNumber)
            : base(channelIndex, measureNumber)
        {
        }

        /// <summary>
        /// Accepts only <see cref="ChronLine"/> events. Anything else on an annotation channel is a
        /// programming error, so it throws rather than storing silently.
        /// </summary>
        public override void AddEvent(ChannelEvent channelEvent, Composition? composition = null)
        {
            if (channelEvent is not ChronLine)
            {
                throw new ArgumentException(
                    $"An annotation channel bar accepts only ChronLine events; got {channelEvent?.GetType().Name ?? "null"}.",
                    nameof(channelEvent));
            }

            base.AddEvent(channelEvent, composition);
        }
    }
}
