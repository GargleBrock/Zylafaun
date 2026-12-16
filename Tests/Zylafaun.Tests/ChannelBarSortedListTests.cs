using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Tier 2 storage contract (Design, etc/TIER2_SINGLE_BAR_STRUCTURE_PLAN.md §8):
    /// each bar keeps ONE authoritative sorted list; Events is a read view of it;
    /// EventsChanged fires once per completed operation (once per batch under
    /// DeferEventsChanged); in-place StartTime edits re-seat the event.
    /// </summary>
    public class ChannelBarSortedListTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static ZyNote Note(ulong start, ulong dur = 1, int pitch = 60) =>
            new(start, dur, pitch, 80, 0, EventSourceKind.Generated);

        [Fact]
        public void OutOfOrderInserts_YieldSortedEvents()
        {
            var bar = new ChannelBar_Voice(0, 1);
            bar.AddEventDirect(Note(3 * Q));
            bar.AddEventDirect(Note(0));
            bar.AddEventDirect(Note(2 * Q));
            bar.AddEventDirect(Note(Q));

            Assert.Equal(new ulong[] { 0, Q, 2 * Q, 3 * Q },
                bar.Events.Select(e => e.StartTime).ToArray());
        }

        [Fact]
        public void SameInstanceReAdd_IsRejected_DistinctInstanceAtSameKey_IsKept()
        {
            var bar = new ChannelBar_Voice(0, 1);
            var a = Note(Q);
            bar.AddEventDirect(a);
            bar.AddEventDirect(a); // same instance again
            Assert.Equal(1, bar.EventCount);

            var b = Note(Q); // distinct instance, identical StartTime/Channel
            bar.AddEventDirect(b);
            Assert.Equal(2, bar.EventCount);

            // Tie order is creation order (SequenceId).
            Assert.Same(a, bar.Events[0]);
            Assert.Same(b, bar.Events[1]);
        }

        [Fact]
        public void RemoveByInstance_FirstMiddleLast_AndDetachSemantics()
        {
            var bar = new ChannelBar_Voice(0, 5);
            var first = Note(0);
            var middle = Note(Q);
            var last = Note(2 * Q);
            bar.AddEventDirect(first);
            bar.AddEventDirect(middle);
            bar.AddEventDirect(last);

            Assert.True(bar.RemoveEvent(middle));
            Assert.True(bar.RemoveEvent(first));
            Assert.True(bar.RemoveEvent(last));
            Assert.False(bar.RemoveEvent(middle)); // already gone
            Assert.Equal(0, bar.EventCount);

            // A removed event keeps its last owned measure number (A16 fallback sync).
            Assert.Equal(5, middle.MeasureNumber);
        }

        [Fact]
        public void StartTimeMutationOnOwnedEvent_RepositionsIt()
        {
            var bar = new ChannelBar_Voice(0, 1);
            var a = Note(0);
            var b = Note(Q);
            var c = Note(2 * Q);
            bar.AddEventDirect(a);
            bar.AddEventDirect(b);
            bar.AddEventDirect(c);

            // Move the first event past the last one, in place.
            a.StartTime = 3 * Q;

            Assert.Equal(new[] { b, c, a }, bar.Events.ToArray());

            // And the bar can still remove it (order was healed, not corrupted).
            Assert.True(bar.RemoveEvent(a));
            Assert.Equal(2, bar.EventCount);
        }

        [Fact]
        public void AddEventsBulk_MatchesSequentialAdds()
        {
            var starts = new ulong[] { 5 * Q, Q, 4 * Q, 0, 2 * Q, 3 * Q };

            var sequential = new ChannelBar_Voice(0, 1);
            foreach (var s in starts) sequential.AddEventDirect(Note(s));

            var bulk = new ChannelBar_Voice(0, 1);
            bulk.AddEventsBulk(starts.Select(s => (ChannelEvent)Note(s)));

            Assert.Equal(
                sequential.Events.Select(e => e.StartTime).ToArray(),
                bulk.Events.Select(e => e.StartTime).ToArray());
            Assert.Equal(starts.Length, bulk.EventCount);
        }

        [Fact]
        public void EventsChanged_FiresOncePerOperation()
        {
            var bar = new ChannelBar_Voice(0, 1);
            int raised = 0;
            bar.EventsChanged += (_, _) => raised++;

            var n = Note(0);
            bar.AddEventDirect(n);
            Assert.Equal(1, raised);

            bar.RemoveEvent(n);
            Assert.Equal(2, raised);

            bar.AddEventsBulk(new ChannelEvent[] { Note(0), Note(Q), Note(2 * Q) });
            Assert.Equal(3, raised);

            bar.ClearEvents();
            Assert.Equal(4, raised);

            bar.ClearEvents(); // already empty: nothing changed, nothing raised
            Assert.Equal(4, raised);
        }

        [Fact]
        public void EventsChanged_FiresOnceAcrossASubtractCascade()
        {
            // A voice-bar AddEvent that overlaps an existing note removes it, adds
            // back trimmed remainders, and inserts the new note — several internal
            // mutations, ONE notification.
            var bar = new ChannelBar_Voice(0, 1);
            bar.AddEvent(Note(0, 4 * Q), null);

            int raised = 0;
            bar.EventsChanged += (_, _) => raised++;

            bar.AddEvent(Note(Q, Q, 64), null); // splits the long note into left + right
            Assert.Equal(1, raised);

            // The split really happened: left remainder, new note, right remainder.
            Assert.Equal(3, bar.EventCount);
        }

        [Fact]
        public void GetEventsInRange_MatchesReferenceFilter()
        {
            var bar = new ChannelBar_Voice(0, 1);
            var starts = new ulong[] { 0, Q, 2 * Q, 3 * Q, 5 * Q, 8 * Q };
            foreach (var s in starts) bar.AddEventDirect(Note(s));

            var got = bar.GetEventsInRange(Q, 5 * Q).Select(e => e.StartTime).ToArray();
            var expected = starts.Where(s => s >= Q && s < 5 * Q).ToArray();
            Assert.Equal(expected, got);

            Assert.Empty(bar.GetEventsInRange(6 * Q, 8 * Q));
            Assert.Equal(starts, bar.GetEventsInRange(0, ulong.MaxValue).Select(e => e.StartTime).ToArray());
        }

        [Fact]
        public void AMetricBar_KeepsStartTimeSequenceOrder()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);
            bar.AddEvent(new ZyAMNote(2 * Q, Q, 60, 80, 64, 0), null);
            bar.AddEvent(new ZyAMNote(0, Q, 62, 80, 64, 0), null);
            bar.AddEvent(new ZyAMNote(4 * Q, Q, 64, 80, 64, 0), null);

            Assert.Equal(new ulong[] { 0, 2 * Q, 4 * Q },
                bar.Events.Select(e => e.StartTime).ToArray());
        }
    }
}
