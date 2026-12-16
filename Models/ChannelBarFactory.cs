namespace Zylafaun.Models
{
    /// <summary>
    /// Factory for creating channel bars of the appropriate type
    /// </summary>
    public static class ChannelBarFactory
    {
        /// <summary>
        /// Creates a channel bar of the appropriate type based on the channel metadata
        /// </summary>
        public static ChannelBar CreateChannelBar(ChannelMetadata metadata, int measureNumber)
        {
            // Annotation channels hold only ChronLine tags/markers
            if (metadata.ChannelKind == ChannelKind.Annotation)
            {
                return new ChannelBar_Annotation(metadata.ChannelIndex, measureNumber);
            }

            // Surface channels get voice channel bars
            if (metadata.IsSurface)
            {
                if (metadata.ChannelKind == ChannelKind.AmetricPitchSurface)
                {
                    return new ChannelBar_AMetricVoice(metadata.ChannelIndex, measureNumber);
                }
                return new ChannelBar_Voice(metadata.ChannelIndex, measureNumber);
            }

            // Deep structure channels based on hierarchy level and parameters
            // Foundation level (0) might contain tempo
            if (metadata.IsFoundation)
            {
                // Check if this is a tempo channel
                if (metadata.HasParameter("ChannelFunction") && 
                    metadata.GetParameter<string>("ChannelFunction") == "Tempo")
                {
                    return new ChannelBar_Tempo(metadata.ChannelIndex, measureNumber);
                }
            }

            // Default: Voice channel bar (for now, until we implement more types)
            return new ChannelBar_Voice(metadata.ChannelIndex, measureNumber);
        }

        /// <summary>
        /// Fills an EMPTY pitch-surface channel bar with ONE artifact covering the whole
        /// bar (ruling D265, 2026-08-29). A channel has no empty spaces: every chronon of
        /// it is occupied by an event that can be drawn in the score and the piano roll,
        /// and where nothing else has been written yet that event is an artifact. This is
        /// the creation-time half of the rule D107 states for edits (no space may be left
        /// unfilled in a channel's visual representation).
        /// <para>Does nothing when the bar already holds an event, when the bar length is
        /// zero, or when the bar is not a METRIC voice bar. An annotation or tempo bar
        /// holds durationless markers and has no time to fill. An A-METRIC voice bar is
        /// left alone deliberately: its events run over bar lines (D112), so a per-bar
        /// artifact would double up underneath a note spanning in from the bar before —
        /// a-metric bars are filled by the pipeline that writes them.</para>
        /// <para>The artifact is added through <see cref="ChannelBar.AddEvent"/>, so every
        /// later note, rest or chord placed in the bar carves it by the ordinary
        /// temporal-exclusivity rule and leaves artifact on either side of itself.</para>
        /// </summary>
        /// <param name="bar">The bar to fill.</param>
        /// <param name="barStartTime">The owning measure's absolute start, in chronons.</param>
        /// <param name="barDuration">The owning measure's length, in chronons.</param>
        /// <param name="composition">The owning composition, or null for a detached bar.</param>
        public static void FillEmptyBarWithArtifact(
            ChannelBar bar,
            ulong barStartTime,
            ulong barDuration,
            Composition? composition = null)
        {
            if (bar == null || barDuration == 0 || bar.EventCount > 0)
                return;

            if (bar is not ChannelBar_Voice)
                return;

            var artifact = new ZyArtifact(0UL, barDuration, bar.ChannelIndex);

            artifact.AbsoluteStartTime = barStartTime;
            artifact.MeasureNumber = bar.MeasureNumber;
            artifact.Composition = composition;
            bar.AddEvent(artifact, composition);
        }

        /// <summary>
        /// Legacy method for backward compatibility
        /// </summary>
        [Obsolete("Use CreateChannelBar(ChannelMetadata, int) instead")]
        public static ChannelBar CreateChannelBar(int channelIndex, int measureNumber, ChannelEventMidi channelType)
        {
            // For now, everything creates a voice channel bar
            return new ChannelBar_Voice(channelIndex, measureNumber);
        }
    }
}