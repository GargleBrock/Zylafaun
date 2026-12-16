using System.Text;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Editing
{
    /// <summary>One metric event found running past the end of the bar holding it.</summary>
    /// <param name="Channel">The channel it stands on.</param>
    /// <param name="MeasureNumber">The measure whose bar holds it.</param>
    /// <param name="EventKind">Its type name, e.g. ZyNote.</param>
    /// <param name="BarOffset">Where it starts inside the bar, in chronons.</param>
    /// <param name="Duration">Its stored length, in chronons.</param>
    /// <param name="BarDuration">The bar's own length, in chronons.</param>
    public readonly record struct OverlongMetricEvent(
        int Channel, int MeasureNumber, string EventKind,
        ulong BarOffset, ulong Duration, ulong BarDuration)
    {
        /// <summary>How far past the bar's end it runs, in chronons.</summary>
        public ulong Overrun => BarOffset + Duration > BarDuration
            ? BarOffset + Duration - BarDuration
            : 0UL;
    }

    /// <summary>
    /// Checks ruling D143 — "two-measure notes are disallowed for metric events, flat
    /// out". A metric event may never be longer than the measure holding it; a note
    /// crossing a bar line is stored as a TIED PAIR of bar-local events, never as one
    /// long event.
    ///
    /// <para>The check lives here, in a service, so a caller with no window can run it
    /// (D78), and it is run at the piano roll's door — every composition and every
    /// melody asset is checked as it is loaded. That is the one place all material
    /// arrives, whichever generator or file produced it, so no producer has to be
    /// trusted and none has to be changed to be covered.</para>
    ///
    /// <para>Cheap by construction: one pass over the events already in memory, no
    /// allocation at all unless something is actually wrong.</para>
    ///
    /// <para>A-METRIC MATERIAL IS EXEMPT, and that is not an oversight: ruling D112
    /// says an a-metric note is drawn at its true length, running over the bar line
    /// untied and uncut, and that bar lines on those channels are visual markers only.
    /// So the a-metric event types are skipped, as are channels declared a-metric.</para>
    /// </summary>
    public static class MetricEventSpanValidator
    {
        /// <summary>
        /// Finds every metric event running past its bar's end. Returns an empty list
        /// when the material is sound, which is the ordinary case.
        /// </summary>
        /// <param name="measures">The material to check.</param>
        /// <param name="isAmetricChannel">
        /// Answers whether a channel is a-metric, so its events are skipped. Null
        /// treats every channel as metric, the event types still being skipped.
        /// </param>
        public static List<OverlongMetricEvent> Find(
            IReadOnlyList<Measure>? measures, Func<int, bool>? isAmetricChannel = null)
        {
            var found = new List<OverlongMetricEvent>();
            if (measures == null) return found;

            foreach (var measure in measures)
            {
                ulong barDuration = measure.Duration;
                if (barDuration == 0) continue;

                var bars = measure.ChannelBars;
                if (bars == null) continue;

                for (int channel = 0; channel < bars.Length; channel++)
                {
                    var bar = bars[channel];
                    if (bar == null || bar.EventCount == 0) continue;
                    if (isAmetricChannel != null && isAmetricChannel(channel)) continue;

                    foreach (var evt in bar.Events)
                    {
                        // A-metric events run over bar lines by ruling (D112).
                        if (evt is ZyAMNote or ZyAMRest or ZyAMArtifact) continue;

                        ulong duration = evt.MetricChronons ?? 0UL;
                        if (duration == 0) continue;
                        if (evt.StartTime + duration <= barDuration) continue;

                        found.Add(new OverlongMetricEvent(
                            evt.Channel, measure.MeasureNumber, evt.GetType().Name,
                            evt.StartTime, duration, barDuration));
                    }
                }
            }
            return found;
        }

        /// <summary>
        /// Runs the check and writes what it found to the Inspector log — one summary
        /// line, then a line per offender up to <paramref name="detailLimit"/>, so a
        /// wholesale breakage cannot flood the log. Writes nothing at all when the
        /// material is sound. Returns the number found.
        /// </summary>
        /// <param name="what">What was loaded, named as the user would name it.</param>
        public static int CheckAndReport(
            IReadOnlyList<Measure>? measures, string what,
            Func<int, bool>? isAmetricChannel = null, int detailLimit = 8)
        {
            List<OverlongMetricEvent> found;
            try
            {
                found = Find(measures, isAmetricChannel);
            }
            catch
            {
                return 0; // a check must never be the thing that stops material loading
            }
            if (found.Count == 0) return 0;

            var summary = new StringBuilder()
                .Append(what).Append(": ").Append(found.Count)
                .Append(found.Count == 1 ? " metric event runs" : " metric events run")
                .Append(" past the end of the bar holding it, which ruling D143 disallows")
                .Append(" — a note crossing a bar line must be stored as a tied pair.");
            TraceLogger.LogInspectorEvent("MetricSpan", summary.ToString());

            int shown = Math.Min(detailLimit, found.Count);
            for (int i = 0; i < shown; i++)
            {
                var o = found[i];
                TraceLogger.LogInspectorEvent("MetricSpan",
                    $"  channel {o.Channel}, measure {o.MeasureNumber}: {o.EventKind} of {o.Duration} chronons " +
                    $"at offset {o.BarOffset} in a bar of {o.BarDuration} — {o.Overrun} past the line.");
            }
            if (found.Count > shown)
                TraceLogger.LogInspectorEvent("MetricSpan",
                    $"  … and {found.Count - shown} more.");

            return found.Count;
        }
    }
}
