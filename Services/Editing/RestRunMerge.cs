using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// D497 (his order 2026-11-13): "When a note is converted into a rest and there is another
    /// rest to its right, then they should be merged into a single length. In general, whenever
    /// a sequence of rests is encountered, they should be converted into the longest note
    /// lengths that will fit the barlines. The same for artifacts: adjacent artifacts should
    /// merge into the largest lengths that will fit the barlines."
    ///
    /// <para>A RUN is one rest, or several rests standing end to end in one bar of one channel
    /// with nothing between them; likewise for artifacts. A rest and an artifact never join.
    /// A run is rewritten as the rests (or artifacts) the house writes a span with —
    /// <see cref="StreamPush.GlyphPieces"/>: the whole span as one value when that value may
    /// start where the span starts (a plain value anywhere on its own grid, a dotted value where
    /// its smallest dot's unit falls), otherwise the longest plain value that fits and starts on
    /// its own grid counted from the bar line, and so on. Two quarter rests on beats 3 and 4 of
    /// 4/4 become a half rest, and so do two on beats 2 and 3 (a plain value may start anywhere
    /// when it is the whole span); five eighths of rest from the bar line are a half and an
    /// eighth, from the off-beat eighth an eighth and a half.</para>
    ///
    /// <para>Left as they stand: rests and artifacts inside a tuplet's brace; a run that cannot
    /// be written in plain or dotted values (a rest's span finer than a 64th or off every grid).
    /// A key, clef, tempo or time-signature marker standing inside a run cuts it there: each
    /// side is written on its own. Runs never cross a bar line: every event lives in one bar.</para>
    ///
    /// <para>No window (D78): the piano roll calls <see cref="TidyBar"/> on every bar an edit
    /// changed, inside that edit's undo step.</para>
    /// </summary>
    public static class RestRunMerge
    {
        /// <summary>
        /// Rewrites every run of rests and every run of artifacts in the bar of
        /// <paramref name="channel"/> in <paramref name="measure"/> that does not already stand in
        /// the longest values that fit. Returns the events made or kept for the runs rewritten
        /// (empty when nothing changed).
        /// </summary>
        public static List<ChannelEvent> TidyBar(Measure measure, int channel)
        {
            var made = new List<ChannelEvent>();
            var bar = measure?.GetChannelBar(channel);
            if (bar == null) return made;

            var events = bar.Events.ToList();
            var inTuplets = new HashSet<ChannelEvent>(
                TupletGroups.GroupsIn(bar).SelectMany(g => g.Members), ReferenceEqualityComparer.Instance);
            var markerTimes = events.OfType<PointMarker>().Select(m => m.StartTime).Distinct().OrderBy(t => t).ToList();
            var timed = events.Where(TupletGroups.IsMemberKind)
                              .Where(e => (e.MetricChronons ?? 0) > 0)
                              .OrderBy(e => e.StartTime)
                              .ToList();

            var runs = new List<List<ChannelEvent>>();
            for (int i = 0; i < timed.Count; )
            {
                var first = timed[i];
                if (!IsRunKind(first) || inTuplets.Contains(first)) { i++; continue; }
                var run = new List<ChannelEvent> { first };
                ulong end = first.StartTime + first.MetricChronons!.Value;
                int j = i + 1;
                while (j < timed.Count)
                {
                    var next = timed[j];
                    if (!SameKind(first, next) || inTuplets.Contains(next) || next.StartTime != end) break;
                    run.Add(next);
                    end += next.MetricChronons!.Value;
                    j++;
                }
                runs.Add(run);
                i = j;
            }

            foreach (var run in runs)
            {
                var pieces = PiecesFor(run, markerTimes);
                if (pieces == null || StandsAsPieces(run, pieces)) continue;
                made.AddRange(Rewrite(bar, run, pieces));
            }
            return made;
        }

        /// <summary>
        /// The spans (bar-relative start, length) a run is written as, cut at any marker inside
        /// it; null when a rest's span cannot be written in plain or dotted values.
        /// </summary>
        internal static List<(ulong Start, ulong Length)>? PiecesFor(List<ChannelEvent> run, IReadOnlyList<ulong> markerTimes)
        {
            ulong start = run[0].StartTime;
            ulong total = 0;
            foreach (var e in run) total += e.MetricChronons ?? 0;
            ulong end = start + total;

            var cuts = markerTimes.Where(t => t > start && t < end).Append(end).ToList();
            var pieces = new List<(ulong, ulong)>();
            ulong at = start;
            foreach (ulong cut in cuts)
            {
                foreach (ulong length in StreamPush.GlyphPieces(at, cut - at))
                {
                    if (run[0] is ZyRest && !Duration.TryFromChronon((Chronon)length, out _)) return null;
                    pieces.Add((at, length));
                    at += length;
                }
            }
            return pieces;
        }

        private static bool StandsAsPieces(List<ChannelEvent> run, List<(ulong Start, ulong Length)> pieces)
        {
            if (run.Count != pieces.Count) return false;
            for (int k = 0; k < run.Count; k++)
                if (run[k].StartTime != pieces[k].Start || (run[k].MetricChronons ?? 0) != pieces[k].Length) return false;
            return true;
        }

        private static List<ChannelEvent> Rewrite(ChannelBar bar, List<ChannelEvent> run, List<(ulong Start, ulong Length)> pieces)
        {
            var made = new List<ChannelEvent>(pieces.Count);
            var model = run[0];
            using (bar.DeferEventsChanged())
            {
                foreach (var e in run) bar.RemoveEvent(e);
                for (int k = 0; k < pieces.Count; k++)
                {
                    // The run's first event is kept as the first piece, so a selection or a
                    // reference to it still finds it; the others are copies of it.
                    var piece = k == 0 ? model : (ChannelEvent)((ICloneable)model).Clone();
                    piece.StartTime = pieces[k].Start;
                    piece.MetricChronons = pieces[k].Length;
                    if (piece is ZyRest && Duration.TryFromChronon((Chronon)pieces[k].Length, out var value))
                        piece.MetricLength = value.Metric;
                    bar.AddEventDirect(piece);
                    made.Add(piece);
                }
            }
            return made;
        }

        private static bool IsRunKind(ChannelEvent e) => e is ZyRest or ZyArtifact;

        private static bool SameKind(ChannelEvent a, ChannelEvent b)
        {
            if (a is ZyArtifact) return b is ZyArtifact;
            return a is ZyRest ra && b is ZyRest rb && ra.SourceKind == rb.SourceKind;
        }
    }
}
