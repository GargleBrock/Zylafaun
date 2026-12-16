using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Zylafaun.Models;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// An undoable edit of the stream (D390, 2026-10-21: "there's no undo"). The same
    /// Begin / Commit shape as <see cref="UndoableEdit"/>, over the same channel snapshot
    /// and the same history, with one more thing captured: the BARS themselves. The
    /// stream adds a bar at the end when a length runs past it and drops a bar it empties
    /// (<see cref="StreamPush"/>), and the channel snapshot alone restores events into
    /// whatever bars stand at restore time — an undo of a lengthening would leave the added
    /// bar standing empty, and a redo of it would find no bar to put the tail back into.
    /// So this edit records each bar's number, start, length and meter as well, and a
    /// restore first puts the measure list back to that shape — bars re-added with empty
    /// voice bars on the covered channels, extra bars dropped — and then refills the events.
    ///
    /// <para>As with <see cref="UndoableEdit"/>, an edit belongs to a document, and
    /// beginning one against another document clears the history: the trial window's
    /// edits and the composition's share one history, each clearing the other's.</para>
    ///
    /// <para>A surface with a history of its own passes it to <see cref="Begin"/> (the
    /// Motivic Row Studio's rhythm staff, D423 second amendment): the edit then goes onto
    /// that history and leaves the shared one — and its one-document rule — alone, since
    /// clearing it would take the piano roll's history with it. That history's owner keeps
    /// its documents in step: every change of the bars it edits is itself a step there.</para>
    /// </summary>
    public sealed class StreamUndoableEdit
    {
        // One bar's shape: enough to put the bar back empty.
        private readonly record struct BarShape(int Number, ulong Start, ulong Duration, string? MeterId, int ChannelCount, bool[] AMetric);

        private sealed class Snapshot
        {
            public Snapshot(List<BarShape> shape, ChannelEditSnapshot events)
            {
                Shape = shape;
                Events = events;
            }

            public List<BarShape> Shape { get; }
            public ChannelEditSnapshot Events { get; }

            public string Reading()
            {
                var sb = new StringBuilder();
                foreach (var b in Shape)
                    sb.Append(b.Number).Append('@').Append(b.Start).Append('+').Append(b.Duration).Append(';');
                sb.Append('|').Append(Events.Reading());
                return sb.ToString();
            }
        }

        private readonly string _description;
        private readonly object _document;
        private readonly IList<Measure> _measures;
        private readonly int[] _channels;
        private readonly Snapshot _before;
        private readonly string _beforeReading;
        private readonly Action _afterRestore;
        private readonly UndoRedoManager? _history;
        private bool _finished;

        private StreamUndoableEdit(string description, object document, IList<Measure> measures, int[] channels,
            Snapshot before, Action afterRestore, UndoRedoManager? history)
        {
            _description = description;
            _document = document;
            _measures = measures;
            _channels = channels;
            _before = before;
            _beforeReading = before.Reading();
            _afterRestore = afterRestore;
            _history = history;
        }

        /// <summary>
        /// Captures the bars and the events on <paramref name="channels"/> before the
        /// gesture. Null when there is nothing to record against, and every call on a
        /// null edit is then a no-op. <paramref name="history"/>: a surface's own history,
        /// or null for the application's shared one.
        /// </summary>
        public static StreamUndoableEdit? Begin(string description, object? document, IList<Measure>? measures,
            IEnumerable<int>? channels, Action afterRestore, UndoRedoManager? history = null)
        {
            if (document == null || measures == null || measures.Count == 0) return null;
            var wanted = (channels ?? Array.Empty<int>()).Distinct().ToArray();
            if (wanted.Length == 0) return null;

            try
            {
                if (history == null) EditHistory.EnterDocument(document);
                var before = Capture(measures, wanted);
                return new StreamUndoableEdit(description, document, measures, wanted, before, afterRestore, history);
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' will not be undoable: capturing the state before it failed ({ex.GetType().Name}).");
                return null;
            }
        }

        /// <summary>Records the gesture; nothing when the state is unchanged, or when already committed or abandoned.</summary>
        public void Commit()
        {
            if (_finished) return;
            _finished = true;

            try
            {
                var after = Capture(_measures, _channels);
                if (after.Reading() == _beforeReading) return;

                var description = _description;
                var document = _document;
                var measures = _measures;
                var channels = _channels;
                var before = _before;
                var afterRestore = _afterRestore;
                bool shared = _history == null;

                (_history ?? UndoRedoManager.Instance).Push(description,
                    undo: () => Apply(before, measures, channels, document, afterRestore, "Undone", description, shared),
                    redo: () => Apply(after, measures, channels, document, afterRestore, "Redone", description, shared));
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{_description}' was not recorded for undo ({ex.GetType().Name}).");
            }
        }

        /// <summary>Drops the gesture without recording it.</summary>
        public void Abandon() => _finished = true;

        private static Snapshot Capture(IList<Measure> measures, int[] channels)
        {
            var shape = new List<BarShape>(measures.Count);
            foreach (var m in measures)
            {
                var ametric = new bool[m.ChannelCount];
                for (int ch = 0; ch < m.ChannelCount; ch++)
                    ametric[ch] = m.GetChannelBar(ch) is ChannelBar_AMetricVoice;
                shape.Add(new BarShape(m.MeasureNumber, m.StartTime, m.Duration, m.MeterId, m.ChannelCount, ametric));
            }
            var view = measures as IReadOnlyList<Measure> ?? measures.ToList();
            return new Snapshot(shape, ChannelEditSnapshot.Capture(view, channels));
        }

        private static void Apply(Snapshot snapshot, IList<Measure> measures, int[] channels, object document,
            Action afterRestore, string verb, string description, bool shared)
        {
            // The shared history's one-document rule; a surface's own history keeps its
            // documents in step itself.
            if (shared && !EditHistory.IsCurrentDocument(document))
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' was not {verb.ToLowerInvariant()}: it belongs to material that is no longer open.");
                return;
            }

            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                RestoreShape(snapshot.Shape, measures, channels);
                var view = measures as IReadOnlyList<Measure> ?? measures.ToList();
                snapshot.Events.RestoreInto(view);
                long restoreMs = clock.ElapsedMilliseconds;
                afterRestore();
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"{verb}: {description} ({clock.ElapsedMilliseconds} ms — {restoreMs} restoring, " +
                    $"{clock.ElapsedMilliseconds - restoreMs} redrawing).");
            }
            catch (Exception ex)
            {
                TraceLogger.LogInspectorEvent("EditHistory",
                    $"'{description}' could not be {verb.ToLowerInvariant()} ({ex.GetType().Name}).");
            }
        }

        // The measure list back to the captured shape: bars kept where they stand, re-added
        // empty where the stream dropped them, dropped where it added them.
        private static void RestoreShape(List<BarShape> shape, IList<Measure> measures, int[] channels)
        {
            for (int i = 0; i < shape.Count; i++)
            {
                var s = shape[i];
                Measure m;
                if (i < measures.Count)
                {
                    m = measures[i];
                    m.StartTime = s.Start;
                    m.Duration = s.Duration;
                }
                else
                {
                    m = new Measure(s.Number, s.ChannelCount) { StartTime = s.Start, Duration = s.Duration, MeterId = s.MeterId };
                    measures.Add(m);
                }
                foreach (int ch in channels)
                {
                    if (ch >= m.ChannelCount) m.ResizeChannels(ch + 1);
                    if (m.GetChannelBar(ch) != null) continue;
                    bool ametric = ch < s.AMetric.Length && s.AMetric[ch];
                    m.SetChannelBar(ch, ametric
                        ? new ChannelBar_AMetricVoice(ch, m.MeasureNumber)
                        : new ChannelBar_Voice(ch, m.MeasureNumber));
                }
            }
            while (measures.Count > shape.Count) measures.RemoveAt(measures.Count - 1);
        }
    }
}
