using System.Collections.Generic;

namespace Zylafaun.Models
{
    /// <summary>
    /// Document-agnostic placement of a context/meta marker into a voice channel at an absolute chronon.
    /// Operates on a measure list, so it serves BOTH surfaces that hold voice channels — the live
    /// <see cref="Composition"/> and the asset <see cref="InputWorkspace"/> — without either being
    /// privileged. A marker belongs to whatever document the piano roll currently holds; the caller
    /// resolves which that is (by mode) and hands its measures here.
    ///
    /// <para>Positional ontology (settled 2026-07-07): an event owns only its content; its position is
    /// its placement relative to the containing cut (the measure-relative <see cref="ChannelEvent.StartTime"/>),
    /// and the cut is placed relative to composition start. <see cref="ChannelEvent.AbsoluteStartTime"/> is
    /// the inferred/cached composition of those relative placements, kept for query convenience. The flat
    /// chronological marker line is a VIEW produced by walking the measures in order, not a storage.
    /// See <c>md files/CONTEXT_META_MARKERS_DESIGN.md</c> §7/§10.</para>
    /// </summary>
    public static class MarkerPlacement
    {
        /// <summary>
        /// Finds the measure containing <paramref name="absChronon"/>, stamps the marker's
        /// measure-relative <see cref="ChannelEvent.StartTime"/>, <see cref="ChannelEvent.AbsoluteStartTime"/>,
        /// <see cref="ChannelEvent.MeasureNumber"/>, and <see cref="ChannelEvent.Channel"/>, then stores it
        /// inline in that measure's channel bar. A marker coexists with the notes it annotates
        /// (<see cref="ChannelBar_Voice.AddEvent"/> routes markers past the note guards); no overlap is
        /// resolved. Returns the placed marker, or null if the chronon falls in no measure or the channel
        /// has no bar.
        /// </summary>
        public static ChronLine? PlaceMarker(IReadOnlyList<Measure> measures, ulong absChronon, ChronLine marker, int channel)
        {
            if (measures == null || channel < 0) return null;

            Measure? measure = null;
            foreach (var m in measures)
            {
                if (absChronon >= m.StartTime && absChronon < m.StartTime + m.Duration)
                {
                    measure = m;
                    break;
                }
            }
            if (measure == null) return null;

            var bar = measure.GetChannelBar(channel);
            if (bar == null) return null;

            ulong startInMeasure = absChronon >= measure.StartTime ? absChronon - measure.StartTime : 0;
            marker.StartTime = startInMeasure;         // relative to the measure
            marker.AbsoluteStartTime = absChronon;     // absolute position in the document
            marker.Channel = channel;
            marker.MeasureNumber = measure.MeasureNumber;

            bar.AddEvent(marker);
            return marker;
        }
    }
}
