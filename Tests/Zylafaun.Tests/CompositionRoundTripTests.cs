using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Round-trip coverage for whole-composition save/load (.zycomp path:
    /// ToFileDto → FromFileDto), plus the derived-ownership invariant (RULINGS.md A16):
    /// MeasureNumber on bars and events is derived through owner references, so measure
    /// renumbering can never leave stale numbers on events.
    /// </summary>
    public class CompositionRoundTripTests
    {
        private static Composition BuildCompositionWithNotes()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 3);

            var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).ToList();
            Assert.True(surface.Count >= 2);

            int ch0 = surface[0].ChannelIndex;
            int ch1 = surface[1].ChannelIndex;

            var m1 = comp.GetMeasure(1)!;
            var m2 = comp.GetMeasure(2)!;

            m1.GetChannelBar(ch0)!.AddEvent(
                new ZyNote(0UL, 480UL, 60, 90, ch0, EventSourceKind.User), comp);
            m1.GetChannelBar(ch1)!.AddEvent(
                new ZyNote(480UL, 480UL, 64, 80, ch1, EventSourceKind.User), comp);
            m2.GetChannelBar(ch0)!.AddEvent(
                new ZyNote(0UL, 960UL, 67, 70, ch0, EventSourceKind.Generated), comp);

            return comp;
        }

        [Fact]
        public void FileRoundTrip_PreservesEvents()
        {
            var comp = BuildCompositionWithNotes();
            var savedEvents = comp.Measures.SelectMany(m => m.GetAllEvents()).ToList();
            Assert.Equal(3, savedEvents.OfType<ZyNote>().Count());

            // D265: every surface bar is occupied from the moment it exists, so the
            // three notes sit among the artifacts holding the rest of each bar's time.
            // The whole event population must survive the round trip, artifacts included.
            Assert.NotEmpty(savedEvents.OfType<ZyArtifact>());

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            var restoredEvents = restored.Measures.SelectMany(m => m.GetAllEvents()).ToList();
            Assert.Equal(savedEvents.Count, restoredEvents.Count);
            Assert.Equal(savedEvents.OfType<ZyArtifact>().Count(), restoredEvents.OfType<ZyArtifact>().Count());

            var notes = restoredEvents.OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
            Assert.Equal(new[] { 60, 64, 67 }, notes.Select(n => n.MidiNoteNum).ToArray());
            Assert.Equal(new[] { 1, 1, 2 }, notes.Select(n => n.MeasureNumber).ToArray());
        }

        [Fact]
        public void EventMeasureNumber_IsDerivedFromOwningBar()
        {
            var comp = BuildCompositionWithNotes();

            var m2 = comp.GetMeasure(2)!;
            var note = m2.GetAllEvents().OfType<ZyNote>().Single();
            Assert.Equal(2, note.MeasureNumber);

            // Renumber the measure directly: the bar and its events must follow
            // without any per-event update.
            m2.MeasureNumber = 7;
            Assert.Equal(7, m2.GetChannelBar(note.Channel)!.MeasureNumber);
            Assert.Equal(7, note.MeasureNumber);
        }

        [Fact]
        public void InsertMeasure_KeepsEventMeasureNumbersAndAbsoluteTimesFresh()
        {
            var comp = BuildCompositionWithNotes();

            var noteInM2 = comp.GetMeasure(2)!.GetAllEvents().OfType<ZyNote>().Single();
            ulong absBefore = noteInM2.AbsoluteStartTime;
            ulong m1Duration = comp.GetMeasure(1)!.Duration;

            comp.InsertMeasure(0);

            // The note's owning measure is now number 3; both the derived number and
            // the derived absolute time must reflect the shift.
            Assert.Equal(3, noteInM2.MeasureNumber);
            Assert.Equal(absBefore + m1Duration, noteInM2.AbsoluteStartTime);
        }

        [Fact]
        public void RemovedEvent_KeepsLastKnownMeasureNumber()
        {
            var comp = BuildCompositionWithNotes();

            var m2 = comp.GetMeasure(2)!;
            var note = m2.GetAllEvents().OfType<ZyNote>().Single();
            var bar = m2.GetChannelBar(note.Channel)!;

            Assert.True(bar.RemoveEvent(note));
            Assert.Equal(2, note.MeasureNumber);
        }

        /// <summary>
        /// ISS-160: before the mapper's ZyChord branch existed, a chord fell through
        /// every type test, was written under the DTO's default "ZyNote" discriminator,
        /// and came back as ONE pitchless phantom note — the tones never written at all.
        /// This pins the whole round trip: the chord returns as a chord, every tone with
        /// its pitch, velocity and spelling, the readings (root, inversion, strength,
        /// tension) intact, and the tones stay INSIDE the chord — not in the bar.
        /// </summary>
        [Fact]
        public void FileRoundTrip_PreservesAChordWholly()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            int ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).First().ChannelIndex;

            var chord = new ZyChord
            {
                StartTime = 480UL,
                MetricChronons = 960UL,
                Channel = ch,
                RootMidiNoteNum = 60,
                Inversion = 1,
                RootStrength = 0.75,
                HarmonicTension = 0.4,
            };
            chord.AddNote(new ZyNote { MidiNoteNum = 60, Velocity = 90, Accidental = Accidental.Natural });
            chord.AddNote(new ZyNote { MidiNoteNum = 63, Velocity = 80, Accidental = Accidental.Flat });
            chord.AddNote(new ZyNote { MidiNoteNum = 67, Velocity = 70, Accidental = Accidental.Natural });
            comp.GetMeasure(1)!.GetChannelBar(ch)!.AddEvent(chord, comp);

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            var events = restored.Measures.SelectMany(m => m.GetAllEvents()).ToList();
            var back = Assert.Single(events.OfType<ZyChord>());
            // The tones came back inside the chord, not as notes in the bar.
            Assert.Empty(events.OfType<ZyNote>());

            Assert.Equal(chord.StartTime, back.StartTime);
            Assert.Equal(chord.MetricChronons, back.MetricChronons);
            Assert.Equal(ch, back.Channel);
            Assert.Equal(60, back.RootMidiNoteNum);
            Assert.Equal(1, back.Inversion);
            Assert.Equal(0.75, back.RootStrength);
            Assert.Equal(0.4, back.HarmonicTension);

            Assert.Equal(new[] { 60, 63, 67 },
                back.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p).ToArray());
            var flatTone = back.Notes.Single(n => n.MidiNoteNum == 63);
            Assert.Equal(80, flatTone.Velocity);
            Assert.Equal(Accidental.Flat, flatTone.Accidental);

            // And what sounds is what sounded: the playback gather sees the same tones
            // at the chord's own time after the round trip.
            var sounding = restored.Measures.SelectMany(m => m.GetAllEvents())
                .SoundingNotes().ToList();
            Assert.Equal(3, sounding.Count);
            Assert.All(sounding, n => Assert.Equal(back.AbsoluteStartTime, n.AbsoluteStartTime));
        }
    }
}
