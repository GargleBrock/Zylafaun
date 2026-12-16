using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Tests for voice and a-metric channel bar normalization (overlap subtraction,
    /// measure-boundary clamping, NormalizeEvents).
    /// All durations and start times use chronon-scale values via ChrononTime constants.
    /// </summary>
    public class ChannelBarNormalizationTests
    {
        // Chronon-scale helpers — short aliases for readability.
        // These are genuine chronon durations, never ticks.
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;       // whole
        private const ulong H = ChrononTime.CHRONONS_PER_HALF_NOTE;        // half
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;     // quarter
        private const ulong E = ChrononTime.CHRONONS_PER_EIGHTH_NOTE;      // eighth
        private const ulong S = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;   // sixteenth
        private const ulong T = ChrononTime.CHRONONS_PER_32ND_NOTE;        // thirty-second

        // ─────────── Voice: Overlap on AddEvent ───────────

        [Fact]
        public void Voice_AddNote_FullyCoversShorterExisting_RemovesIt()
        {
            var bar = new ChannelBar_Voice(0, 1);

            bar.AddEvent(new ZyNote(startTime: Q, duration: E, pitch: 60, velocity: 80));
            Assert.Equal(1, bar.EventCount);

            // New note fully covers the existing one
            bar.AddEvent(new ZyNote(startTime: E, duration: Q, pitch: 62, velocity: 80));

            // Existing note [Q, Q+E) is fully covered by [E, E+Q); should be removed
            Assert.Equal(1, bar.EventCount);
            var only = bar.Events.OfType<ZyNote>().Single();
            Assert.Equal(62, only.MidiNoteNum);
            Assert.Equal(E, only.StartTime);
        }

        [Fact]
        public void Voice_AddNote_PartialOverlap_TrimsExistingLeft()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // Existing note [0, Q)
            bar.AddEvent(new ZyNote(startTime: 0, duration: Q, pitch: 60, velocity: 80));

            // New note [E, E+Q) overlaps the right half
            bar.AddEvent(new ZyNote(startTime: E, duration: Q, pitch: 64, velocity: 80));

            Assert.Equal(2, bar.EventCount);
            var notes = bar.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ToList();

            // Left remainder of original: [0, E)
            Assert.Equal(60, notes[0].MidiNoteNum);
            Assert.Equal(0UL, notes[0].StartTime);
            Assert.Equal(E, notes[0].MetricChronons);

            // New note: [E, E+Q)
            Assert.Equal(64, notes[1].MidiNoteNum);
            Assert.Equal(E, notes[1].StartTime);
        }

        [Fact]
        public void Voice_AddNote_PartialOverlap_TrimsExistingRight()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // Existing note [E, E+Q)
            bar.AddEvent(new ZyNote(startTime: E, duration: Q, pitch: 60, velocity: 80));

            // New note [0, Q) overlaps the left half of existing
            bar.AddEvent(new ZyNote(startTime: 0, duration: Q, pitch: 64, velocity: 80));

            Assert.Equal(2, bar.EventCount);
            var notes = bar.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ToList();

            // New note: [0, Q)
            Assert.Equal(64, notes[0].MidiNoteNum);
            Assert.Equal(0UL, notes[0].StartTime);
            Assert.Equal(Q, notes[0].MetricChronons);

            // Right remainder of original: [Q, E+Q)
            Assert.Equal(60, notes[1].MidiNoteNum);
            Assert.Equal(Q, notes[1].StartTime);
            Assert.Equal(E, notes[1].MetricChronons);
        }

        [Fact]
        public void Voice_AddNote_InsideExisting_SplitsIntoTwo()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // Existing note [0, H+E)  (three eighths)
            bar.AddEvent(new ZyNote(startTime: 0, duration: Q + E, pitch: 60, velocity: 80));

            // New note [E, Q) is inside existing (one eighth in the middle)
            bar.AddEvent(new ZyNote(startTime: E, duration: E, pitch: 64, velocity: 80));

            Assert.Equal(3, bar.EventCount);
            var notes = bar.Events.OfType<ZyNote>().OrderBy(n => n.StartTime).ToList();

            // Left remainder: [0, E)
            Assert.Equal(60, notes[0].MidiNoteNum);
            Assert.Equal(0UL, notes[0].StartTime);
            Assert.Equal(E, notes[0].MetricChronons);

            // New note: [E, Q)
            Assert.Equal(64, notes[1].MidiNoteNum);
            Assert.Equal(E, notes[1].StartTime);
            Assert.Equal(E, notes[1].MetricChronons);

            // Right remainder: [Q, Q+E)
            Assert.Equal(60, notes[2].MidiNoteNum);
            Assert.Equal(Q, notes[2].StartTime);
            Assert.Equal(E, notes[2].MetricChronons);
        }

        [Fact]
        public void Voice_AddNote_Coincident_ReplacesExisting()
        {
            var bar = new ChannelBar_Voice(0, 1);

            bar.AddEvent(new ZyNote(startTime: E, duration: Q, pitch: 60, velocity: 80));
            bar.AddEvent(new ZyNote(startTime: E, duration: Q, pitch: 65, velocity: 80));

            // Second note at exact same range should replace the first
            Assert.Equal(1, bar.EventCount);
            Assert.Equal(65, bar.Events.OfType<ZyNote>().Single().MidiNoteNum);
        }

        [Fact]
        public void Voice_AddNote_ZeroDuration_IsRejected()
        {
            var bar = new ChannelBar_Voice(0, 1);
            // Duration = null signals "no duration" and should be rejected by AddEvent
            bar.AddEvent(new ZyNote { StartTime = 0, MetricChronons = null, MidiNoteNum = 60 });
            Assert.Equal(0, bar.EventCount);
        }

        [Fact]
        public void Voice_CloneEvent_PreservesCorrectDurationOnRemnants()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // Add a note [0, Q+E) — three eighth notes long
            var original = new ZyNote(startTime: 0, duration: Q + E, pitch: 60, velocity: 80);
            bar.AddEvent(original);

            // Add a new note that splits the original: [E, Q) — one eighth in the middle
            bar.AddEvent(new ZyNote(startTime: E, duration: E, pitch: 64, velocity: 80));

            var remnants = bar.Events.OfType<ZyNote>().Where(n => n.MidiNoteNum == 60).OrderBy(n => n.StartTime).ToList();
            Assert.Equal(2, remnants.Count);

            // Left remnant [0, E) — duration should be exactly one eighth, not inflated
            Assert.Equal(0UL, remnants[0].StartTime);
            Assert.Equal(E, remnants[0].MetricChronons);

            // Right remnant [Q, Q+E) — duration should be exactly one eighth
            Assert.Equal(Q, remnants[1].StartTime);
            Assert.Equal(E, remnants[1].MetricChronons);

            // MetricLength should be null (not carried from the original, since duration changed)
            foreach (var r in remnants)
            {
                Assert.Null(r.MetricLength);
            }
        }

        // ─────────── Voice: Measure Boundary Clamping ───────────

        [Fact]
        public void Voice_AddNote_ClampsDurationToMeasureBoundary()
        {
            // Create a minimal composition to provide measure duration context
            var composition = new Composition();
            var meter = new ZyMeter(new TimeSignature(4, 4));
            var measure = new Measure(1, 1, meter, composition);
            measure.StartTime = 0;
            measure.Duration = W; // one whole note measure (4/4)
            measure.SetChannelBar(0, new ChannelBar_Voice(0, 1));
            composition.Measures.Add(measure);

            var bar = (ChannelBar_Voice)measure.GetChannelBar(0)!;

            // Add a note at 3/4 of the measure with duration H (would extend past measure end)
            var note = new ZyNote(startTime: H + Q, duration: H, pitch: 60, velocity: 80);
            bar.AddEvent(note, composition);

            Assert.Equal(1, bar.EventCount);
            var added = bar.Events.OfType<ZyNote>().Single();
            Assert.Equal(H + Q, added.StartTime);
            // Duration should be clamped to Q (W - (H+Q) = Q)
            Assert.Equal(Q, added.MetricChronons);
        }

        // ─────────── Voice: NormalizeEvents ───────────

        [Fact]
        public void Voice_NormalizeEvents_RemovesZeroDurationEvents()
        {
            var bar = new ChannelBar_Voice(0, 1);

            var note1 = new ZyNote(startTime: 0, duration: Q, pitch: 60, velocity: 80);
            var note3 = new ZyNote(startTime: H, duration: E, pitch: 64, velocity: 80);

            bar.AddEvent(note1);
            bar.AddEvent(note3);

            // Force a null-duration event (simulating a post-load corruption)
            note1.MetricChronons = null;

            bar.NormalizeEvents();

            // Null-duration note should be removed
            Assert.DoesNotContain(bar.Events, e => !e.HasDuration || (e.MetricChronons ?? 0) == 0);
            Assert.Equal(1, bar.EventCount);
            Assert.Equal(64, bar.Events.OfType<ZyNote>().Single().MidiNoteNum);
        }

        [Fact]
        public void Voice_NormalizeEvents_ClampsToMeasureBoundary()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // Add a note that extends past the measure boundary
            bar.AddEvent(new ZyNote(startTime: H + Q, duration: H, pitch: 60, velocity: 80));

            bar.NormalizeEvents(measureDuration: W);

            Assert.Equal(1, bar.EventCount);
            var note = bar.Events.OfType<ZyNote>().Single();
            Assert.Equal(Q, note.MetricChronons); // clamped: W - (H+Q) = Q
        }

        [Fact]
        public void Voice_NormalizeEvents_RemovesEventsStartingPastMeasure()
        {
            var bar = new ChannelBar_Voice(0, 1);

            bar.AddEvent(new ZyNote(startTime: 0, duration: E, pitch: 60, velocity: 80));
            bar.AddEvent(new ZyNote(startTime: W + H, duration: E, pitch: 62, velocity: 80));

            bar.NormalizeEvents(measureDuration: W);

            // Only the note within the measure should survive
            Assert.Equal(1, bar.EventCount);
            Assert.Equal(60, bar.Events.OfType<ZyNote>().Single().MidiNoteNum);
        }

        [Fact]
        public void Voice_NormalizeEvents_ResolvesExistingOverlaps()
        {
            var bar = new ChannelBar_Voice(0, 1);

            // Create non-overlapping notes first
            var n1 = new ZyNote(startTime: 0, duration: E, pitch: 60, velocity: 80);
            var n2 = new ZyNote(startTime: Q, duration: E, pitch: 62, velocity: 80);
            bar.AddEvent(n1);
            bar.AddEvent(n2);

            // Mutate n1 duration to create overlap: [0, H) overlaps [Q, Q+E)
            n1.MetricChronons = H;

            bar.NormalizeEvents();

            // After normalization, no two events should overlap
            var sorted = bar.Events.OrderBy(e => e.StartTime).ToList();
            for (int i = 0; i < sorted.Count - 1; i++)
            {
                ulong currEnd = sorted[i].StartTime + (sorted[i].MetricChronons ?? 0);
                Assert.True(currEnd <= sorted[i + 1].StartTime,
                    $"Event at {sorted[i].StartTime} (end {currEnd}) overlaps event at {sorted[i + 1].StartTime}");
            }
        }

        // ─────────── AMetric: Overlap on AddEvent ───────────

        [Fact]
        public void AMetric_AddNote_FullyCoversShorterExisting_RemovesIt()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);

            bar.AddEvent(new ZyAMNote(startTime: Q, duration: E, pitch: 60));
            Assert.Equal(1, bar.EventCount);

            bar.AddEvent(new ZyAMNote(startTime: E, duration: Q, pitch: 62));

            Assert.Equal(1, bar.EventCount);
            var only = bar.Events.OfType<ZyAMNote>().Single();
            Assert.Equal(62, only.MidiNoteNum);
        }

        [Fact]
        public void AMetric_AddNote_PartialOverlap_TrimsExisting()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);

            bar.AddEvent(new ZyAMNote(startTime: 0, duration: Q, pitch: 60));
            bar.AddEvent(new ZyAMNote(startTime: E, duration: Q, pitch: 64));

            Assert.Equal(2, bar.EventCount);
            var notes = bar.Events.OfType<ZyAMNote>().OrderBy(n => n.StartTime).ToList();

            // Left remainder: [0, E)
            Assert.Equal(60, notes[0].MidiNoteNum);
            Assert.Equal(0UL, notes[0].StartTime);
            Assert.Equal(E, notes[0].MetricChronons);

            // New note: [E, E+Q)
            Assert.Equal(64, notes[1].MidiNoteNum);
            Assert.Equal(E, notes[1].StartTime);
        }

        [Fact]
        public void AMetric_AddNote_InsideExisting_SplitsIntoTwo()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);

            bar.AddEvent(new ZyAMNote(startTime: 0, duration: Q + E, pitch: 60));
            bar.AddEvent(new ZyAMNote(startTime: E, duration: E, pitch: 64));

            Assert.Equal(3, bar.EventCount);
            var notes = bar.Events.OfType<ZyAMNote>().OrderBy(n => n.StartTime).ToList();

            Assert.Equal(60, notes[0].MidiNoteNum);
            Assert.Equal(0UL, notes[0].StartTime);
            Assert.Equal(E, notes[0].MetricChronons);

            Assert.Equal(64, notes[1].MidiNoteNum);
            Assert.Equal(E, notes[1].StartTime);
            Assert.Equal(E, notes[1].MetricChronons);

            Assert.Equal(60, notes[2].MidiNoteNum);
            Assert.Equal(Q, notes[2].StartTime);
            Assert.Equal(E, notes[2].MetricChronons);
        }

        [Fact]
        public void AMetric_AddNote_Coincident_ReplacesExisting()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);

            bar.AddEvent(new ZyAMNote(startTime: E, duration: Q, pitch: 60));
            bar.AddEvent(new ZyAMNote(startTime: E, duration: Q, pitch: 65));

            Assert.Equal(1, bar.EventCount);
            Assert.Equal(65, bar.Events.OfType<ZyAMNote>().Single().MidiNoteNum);
        }

        [Fact]
        public void AMetric_AddNote_ZeroDuration_IsRejected()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);
            // ZyAMNote constructor clamps duration 0 → 1; the AddEvent check catches dur==0
            // but 1UL passes. Use a note with Duration explicitly set to null after construction.
            var note = new ZyAMNote(startTime: 0, duration: 1, pitch: 60);
            note.MetricChronons = null;
            bar.AddEvent(note);
            Assert.Equal(0, bar.EventCount);
        }

        [Fact]
        public void AMetric_AddRest_TrimsOverlappingNote()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);

            bar.AddEvent(new ZyAMNote(startTime: 0, duration: Q, pitch: 60));
            bar.AddEvent(new ZyAMRest(startTime: E, duration: S));

            Assert.Equal(3, bar.EventCount);
            var events = bar.Events.OrderBy(e => e.StartTime).ToList();

            // Left remainder note: [0, E)
            Assert.IsType<ZyAMNote>(events[0]);
            Assert.Equal(E, events[0].MetricChronons);

            // Rest: [E, E+S)
            Assert.IsType<ZyAMRest>(events[1]);
            Assert.Equal(E, events[1].StartTime);

            // Right remainder note: [E+S, Q)
            Assert.IsType<ZyAMNote>(events[2]);
            Assert.Equal(E + S, events[2].StartTime);
            Assert.Equal(Q - E - S, events[2].MetricChronons);
        }

        // ─────────── Voice: Rest interaction ───────────

        [Fact]
        public void Voice_AddNote_TrimsOverlappingRest()
        {
            var bar = new ChannelBar_Voice(0, 1);

            bar.AddEvent(new ZyRest(startTime: 0, duration: Q, channel: 0));
            bar.AddEvent(new ZyNote(startTime: S, duration: E, pitch: 60, velocity: 80));

            Assert.Equal(3, bar.EventCount);
            var events = bar.Events.OrderBy(e => e.StartTime).ToList();

            // Left rest remainder: [0, S)
            Assert.IsType<ZyRest>(events[0]);
            Assert.Equal(0UL, events[0].StartTime);
            Assert.Equal(S, events[0].MetricChronons);

            // Note: [S, S+E)
            Assert.IsType<ZyNote>(events[1]);

            // Right rest remainder: [S+E, Q)
            Assert.IsType<ZyRest>(events[2]);
            Assert.Equal(S + E, events[2].StartTime);
            Assert.Equal(Q - S - E, events[2].MetricChronons);
        }

        [Fact]
        public void Voice_AddRest_TrimsOverlappingNote()
        {
            var bar = new ChannelBar_Voice(0, 1);

            bar.AddEvent(new ZyNote(startTime: 0, duration: Q, pitch: 60, velocity: 80));
            bar.AddEvent(new ZyRest(startTime: S, duration: E, channel: 0));

            Assert.Equal(3, bar.EventCount);
            var events = bar.Events.OrderBy(e => e.StartTime).ToList();

            // Left note remainder: [0, S)
            Assert.IsType<ZyNote>(events[0]);
            Assert.Equal(S, events[0].MetricChronons);

            // Rest: [S, S+E)
            Assert.IsType<ZyRest>(events[1]);

            // Right note remainder: [S+E, Q)
            Assert.IsType<ZyNote>(events[2]);
            Assert.Equal(S + E, events[2].StartTime);
            Assert.Equal(Q - S - E, events[2].MetricChronons);
        }

        // ─────────── Voice: Multiple overlapping events ───────────

        [Fact]
        public void Voice_AddNote_CoverMultipleExisting_RemovesAll()
        {
            var bar = new ChannelBar_Voice(0, 1);

            bar.AddEvent(new ZyNote(startTime: 0, duration: E, pitch: 60, velocity: 80));
            bar.AddEvent(new ZyNote(startTime: E, duration: E, pitch: 62, velocity: 80));
            bar.AddEvent(new ZyNote(startTime: Q, duration: E, pitch: 64, velocity: 80));
            Assert.Equal(3, bar.EventCount);

            // Cover all three with one big note
            bar.AddEvent(new ZyNote(startTime: 0, duration: Q + E, pitch: 66, velocity: 80));

            Assert.Equal(1, bar.EventCount);
            Assert.Equal(66, bar.Events.OfType<ZyNote>().Single().MidiNoteNum);
        }

        // ─────────── Voice: Non-overlapping events coexist ───────────

        [Fact]
        public void Voice_AddNote_NoOverlap_BothSurvive()
        {
            var bar = new ChannelBar_Voice(0, 1);

            bar.AddEvent(new ZyNote(startTime: 0, duration: E, pitch: 60, velocity: 80));
            bar.AddEvent(new ZyNote(startTime: E, duration: E, pitch: 62, velocity: 80));

            Assert.Equal(2, bar.EventCount);
        }
    }
}
