namespace Zylafaun.Models
{
    /// <summary>
    /// Channel bar for tempo/timing channels (deep structure).
    /// Contains tempo changes and timing events.
    /// </summary>
    public class ChannelBar_Tempo : ChannelBar
    {
        #region Public Properties

        public override string ChannelBarType => "Tempo";

        #endregion

        #region Constructors

        public ChannelBar_Tempo(int channelIndex, int measureNumber) 
            : base(channelIndex, measureNumber)
        {
        }

        #endregion

        #region Public Methods

        /// <summary>
        /// Validates that the event is appropriate for a tempo channel. This is also the bar type the
        /// root (Foundation) channel gets, so AUTHORED root markers (ChronLines placed via
        /// Composition.PlaceRootMarker) are stored here — any future restriction to tempo-related
        /// events must keep accepting ChronLine.
        /// </summary>
        public override void AddEvent(ChannelEvent channelEvent, Composition? composition = null)
        {
            // Tempo channels should only accept tempo-related events
            // TODO: Create ZyTempoChange event type
            // For now, accept any event (will be restricted later)

            base.AddEvent(channelEvent, composition);
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Gets the active tempo at a specific time in this bar
        /// </summary>
        public int GetTempoAtTime(long time)
        {
            // TODO: Implement when ZyTempoChange is created
            // For now, return default tempo
            return 120;
        }

        #endregion
    }
}