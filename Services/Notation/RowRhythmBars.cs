using System.Collections.Generic;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// The bars the Motivic Row Studio's RHYTHM STAFF starts from (slice 3 of the ROW
    /// STUDIO build order, 2026-10-22): a run of pitches — a completed span sequence read
    /// in its direction of play — written out as even quarters in 4/4, one channel, the
    /// last bar padded to its meter. The session's guess at "what the row staff starts
    /// from" (the ROW STUDIO card), flagged for his word; the row keypad then gives the
    /// notes their lengths.
    /// </summary>
    public static class RowRhythmBars
    {
        /// <summary>Four quarters a bar, in 4/4.</summary>
        public const int NotesPerBar = 4;

        /// <summary>
        /// Bars of even quarters holding <paramref name="pitches"/> in order on
        /// <paramref name="channel"/>, with their absolute times set — the stream reads a
        /// note's position through its bar — and the last bar padded to its meter. An empty
        /// run gives an empty list.
        /// </summary>
        public static List<Measure> FromPitches(IReadOnlyList<int> pitches, int channel = 0)
        {
            var bars = new List<Measure>();
            if (pitches == null || pitches.Count == 0) return bars;
            ulong quarter = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
            int barCount = (pitches.Count + NotesPerBar - 1) / NotesPerBar;
            for (int mi = 0; mi < barCount; mi++)
            {
                var m = new Measure(mi + 1, channel + 1) { StartTime = (ulong)mi * ChrononTime.CHRONONS_PER_WHOLE_NOTE };
                var bar = new ChannelBar_Voice(channel, mi + 1);
                m.SetChannelBar(channel, bar);
                for (int k = 0; k < NotesPerBar; k++)
                {
                    int index = mi * NotesPerBar + k;
                    if (index >= pitches.Count) break;
                    bar.AddEventDirect(new ZyNote((ulong)k * quarter, quarter, pitches[index], 80, channel, EventSourceKind.User)
                    {
                        MetricLength = MetricLength.Quarter
                    });
                }
                bars.Add(m);
            }
            StreamPush.FillBars(bars);
            return bars;
        }
    }
}
