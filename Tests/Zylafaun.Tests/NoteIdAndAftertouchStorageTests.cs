using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His orders 2026-11-05: the event ID is a ulong ("A ulong should be God's plenty for
    /// the ID"; "do not remove the note ID. Just change it to a ulong"), numbered in
    /// sequence by its composition ("Let's use sequential numbers. The Composition will
    /// store the next available number, starting with 0, at its creation"), and a note with
    /// no aftertouch holds no aftertouch lists ("Fix the creation of empty lists for
    /// aftertouch when it has none").
    /// </summary>
    public class NoteIdAndAftertouchStorageTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static object? Field(ZyNote note, string name) =>
            typeof(ZyNote).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(note);

        private static (Composition Comp, ChannelBar Bar) OneVoice()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            int ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).First().ChannelIndex;
            return (comp, comp.GetMeasure(1)!.GetChannelBar(ch)!);
        }

        private static ZyNote Note(int pitch, ulong start) =>
            new() { MidiNoteNum = pitch, Velocity = 80, StartTime = start, MetricChronons = Q };

        // ── The ID ────────────────────────────────────────────────────────────────

        [Fact]
        public void ANote_IsNumberedWhenPlaced_InTheCompositionsSequence()
        {
            var (comp, bar) = OneVoice();
            ulong first = comp.NextEventId;

            var a = Note(60, 0);
            var b = Note(62, Q);
            Assert.Equal(ChannelEvent.NoEventId, a.EventId);   // not placed yet

            bar.AddEvent(a, comp);
            bar.AddEvent(b, comp);
            // A voice bar may write rests of its own as a note goes in; they are numbered
            // too, so the notes' numbers rise but need not be adjacent.
            Assert.True(a.EventId >= first);
            Assert.True(b.EventId > a.EventId);
            Assert.True(comp.NextEventId > b.EventId);
            AssertNumbersUnique(comp);
        }

        private static void AssertNumbersUnique(Composition comp)
        {
            var ids = AllNumbers(comp);
            Assert.DoesNotContain(ChannelEvent.NoEventId, ids);
            Assert.Equal(ids.Count, ids.Distinct().Count());
            Assert.All(ids, id => Assert.True(id < comp.NextEventId));
        }

        private static List<ulong> AllNumbers(Composition comp) =>
            comp.Measures.SelectMany(m => m.GetAllEvents())
                .SelectMany(e => e is ZyChord c ? new[] { e }.Concat(c.Notes) : new[] { e })
                .Where(e => e.TakesEventId)
                .Select(e => e.EventId).ToList();

        // ── His order the same evening: "artifacts do not need numbers." ─────────

        [Fact]
        public void AnArtifact_CarriesNoNumber_AndANotePlacedUsesExactlyOne()
        {
            var (comp, bar) = OneVoice();
            Assert.All(bar.Events.OfType<ZyArtifact>(), a => Assert.Equal(ChannelEvent.NoEventId, a.EventId));
            ulong before = comp.NextEventId;

            // Four quarters written left to right cut the bar's artifact each time.
            for (int k = 0; k < 4; k++) bar.AddEvent(Note(60 + k, (ulong)k * Q), comp);
            Assert.Equal(before + 4, comp.NextEventId);
            AssertNumbersUnique(comp);
        }

        [Fact]
        public void Reopening_UsesNoNumbers()
        {
            var (comp, bar) = OneVoice();
            bar.AddEvent(Note(60, 0), comp);
            bar.AddEvent(Note(62, Q), comp);
            ulong next = comp.NextEventId;

            var once = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
            var twice = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(once));
            Assert.Equal(next, once.NextEventId);
            Assert.Equal(next, twice.NextEventId);
        }

        [Fact]
        public void StepsForwardAndBack_VisitEveryEventOfTheChannelInOrder_ArtifactsIncluded()
        {
            var (comp, bar) = OneVoice();
            bar.AddEvent(Note(60, Q), comp);            // artifact, note, artifact in bar 1
            var bar2 = comp.GetMeasure(2)!.GetChannelBar(bar.ChannelIndex)!;
            bar2.AddEvent(Note(64, Q * 2), comp);       // artifact, note, artifact in bar 2

            var inOrder = new[] { bar, bar2 }.SelectMany(b => b.Events).ToList();
            Assert.True(inOrder.Count(e => e is ZyArtifact) >= 4);

            var forward = new List<ChannelEvent> { inOrder[0] };
            for (var e = inOrder[0].NextEvent(); e != null; e = e.NextEvent()) forward.Add(e);
            Assert.Equal(inOrder, forward, ReferenceEqualityComparer.Instance);

            var back = new List<ChannelEvent> { inOrder[^1] };
            for (var e = inOrder[^1].PreviousEvent(); e != null; e = e.PreviousEvent()) back.Add(e);
            back.Reverse();
            Assert.Equal(inOrder, back, ReferenceEqualityComparer.Instance);
        }

        [Fact]
        public void ANewComposition_NumbersFrom0()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 3);
            var ids = AllNumbers(comp).OrderBy(i => i).ToList();
            Assert.Equal(Enumerable.Range(0, ids.Count).Select(i => (ulong)i), ids);
            Assert.Equal((ulong)ids.Count, comp.NextEventId);
        }

        [Fact]
        public void ADeletedNotesNumber_IsNotGivenAgain()
        {
            var (comp, bar) = OneVoice();
            var a = Note(60, 0);
            bar.AddEvent(a, comp);
            ulong deleted = a.EventId;
            bar.RemoveEvent(a);

            var b = Note(62, 0);
            bar.AddEvent(b, comp);
            Assert.True(b.EventId > deleted);
            AssertNumbersUnique(comp);
        }

        [Fact]
        public void ACopy_IsNumberedAfreshWherePlaced()
        {
            var (comp, bar) = OneVoice();
            var note = Note(60, 0);
            bar.AddEvent(note, comp);

            var copy = (ZyNote)note.Clone();
            Assert.Equal(ChannelEvent.NoEventId, copy.EventId);
            copy.StartTime = Q;
            bar.AddEvent(copy, comp);
            Assert.True(copy.EventId > note.EventId);
            Assert.NotEqual(note, copy);
            AssertNumbersUnique(comp);
        }

        [Fact]
        public void AChordsNotes_AreNumberedWithIt_AndANoteAddedLater_WhenItJoins()
        {
            var (comp, bar) = OneVoice();
            var chord = new ZyChord { StartTime = 0, MetricChronons = Q };
            chord.AddNote(new ZyNote { MidiNoteNum = 60 });
            chord.AddNote(new ZyNote { MidiNoteNum = 64 });
            bar.AddEvent(chord, comp);

            var numbers = new[] { chord.EventId }.Concat(chord.Notes.Select(n => n.EventId)).ToList();
            Assert.DoesNotContain(ChannelEvent.NoEventId, numbers);
            Assert.Equal(3, numbers.Distinct().Count());

            var late = new ZyNote { MidiNoteNum = 67 };
            chord.AddNote(late);
            Assert.Equal(comp.NextEventId - 1, late.EventId);
        }

        [Fact]
        public void NotesOfTwoCompositions_MayShareANumber_ButAreNeverTheSameNote()
        {
            var (compA, barA) = OneVoice();
            var (compB, barB) = OneVoice();
            var a = Note(60, 0);
            var b = Note(60, 0);
            barA.AddEvent(a, compA);
            barB.AddEvent(b, compB);

            // (Equals itself: xUnit's NotEqual would compare the two by their places in time.)
            Assert.Equal(a.EventId, b.EventId);
            Assert.False(a.Equals(b));
            Assert.False(new ZyNote().Equals(new ZyNote()));   // two notes not yet placed
        }

        [Fact]
        public void TheNumbers_AndTheNextNumber_SurviveTheFile()
        {
            var (comp, bar) = OneVoice();
            var a = Note(60, 0);
            var b = Note(62, Q);
            bar.AddEvent(a, comp);
            bar.AddEvent(b, comp);
            ulong next = comp.NextEventId;

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
            // Markers the file does not store (D137's derived tags) are made again on
            // load and numbered past the saved next number.
            Assert.True(restored.NextEventId >= next);
            var notes = restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()
                .OrderBy(n => n.MidiNoteNum).ToList();
            Assert.Equal(new[] { a.EventId, b.EventId }, notes.Select(n => n.EventId));

            // The next note placed in the reopened piece takes the next number.
            var c = Note(64, Q * 2);
            restored.GetMeasure(1)!.GetChannelBar(bar.ChannelIndex)!.AddEvent(c, restored);
            Assert.True(c.EventId >= next);
            AssertNumbersUnique(restored);
        }

        [Fact]
        public void TheId_IsWrittenAsANumber()
        {
            var (comp, bar) = OneVoice();
            var note = Note(62, 0);
            bar.AddEvent(note, comp);
            string json = JsonSerializer.Serialize(CompositionMapper.ToDto(note));
            Assert.Contains($"\"EventId\":{note.EventId}", json);

            var back = Assert.IsType<ZyNote>(CompositionMapper.FromDto(JsonSerializer.Deserialize<ChannelEventDto>(json)!));
            Assert.Equal(note.EventId, back.EventId);
        }

        [Fact]
        public void AFileSavedBeforeTheNumbers_IsNumberedAfreshFrom0()
        {
            // The old text ID reads as none.
            const string json = "{\"Type\":\"ZyNote\",\"EventId\":\"3f2504e0-4f89-11d3-9a0c-0305e82c3301\","
                              + "\"StartTime\":0,\"MetricChronons\":960,\"MidiPitch\":60,\"Velocity\":80}";
            Assert.Null(JsonSerializer.Deserialize<ChannelEventDto>(json)!.EventId);

            // A whole file with no next number: every event numbered from 0, in order.
            var (comp, bar) = OneVoice();
            bar.AddEvent(Note(60, 0), comp);
            bar.AddEvent(Note(62, Q), comp);
            var file = CompositionMapper.ToFileDto(comp);
            file.Composition.NextEventId = null;
            foreach (var m in file.Composition.Measures)
                foreach (var cb in m.ChannelBars)
                    foreach (var e in cb.Events) e.EventId = null;

            var restored = CompositionMapper.FromFileDto(file);
            var ids = AllNumbers(restored);
            Assert.Equal(Enumerable.Range(0, ids.Count).Select(i => (ulong)i), ids);
            Assert.Equal((ulong)ids.Count, restored.NextEventId);
        }

        // ── The aftertouch lists ──────────────────────────────────────────────────

        [Fact]
        public void ANoteWithNoAftertouch_HoldsNoLists()
        {
            var note = new ZyNote { MidiNoteNum = 60, MetricChronons = Q };
            Assert.Empty(note.AftertouchAnchors);
            Assert.Equal(new[] { AftertouchSegmentKind.Linear }, note.GetAftertouchSegmentKinds());
            Assert.Null(Field(note, "_aftertouchAnchors"));
            Assert.Null(Field(note, "_aftertouchKinds"));

            var copy = (ZyNote)note.Clone();
            Assert.Null(Field(copy, "_aftertouchAnchors"));
            Assert.Null(Field(copy, "_aftertouchKinds"));

            // An undo that puts back "no aftertouch" leaves no lists either.
            note.RestoreAftertouch(note.AftertouchAnchors.ToList(), note.GetAftertouchSegmentKinds().ToList());
            Assert.Null(Field(note, "_aftertouchAnchors"));
            Assert.Null(Field(note, "_aftertouchKinds"));
        }

        [Fact]
        public void TheFirstPoint_MakesTheLists_AndTheShapeBehavesAsBefore()
        {
            var note = new ZyNote { MidiNoteNum = 60, MetricChronons = Q };
            Assert.Equal(0, note.InsertAftertouchAnchor(Q / 2, 90));
            note.SetAftertouchSegmentKind(1, AftertouchSegmentKind.Curve);
            Assert.Equal(1, note.InsertAftertouchAnchor(Q * 3 / 4, 40));

            Assert.Equal(2, note.AftertouchAnchors.Count);
            Assert.Equal(new[] { AftertouchSegmentKind.Linear, AftertouchSegmentKind.Curve, AftertouchSegmentKind.Curve },
                         note.GetAftertouchSegmentKinds());

            var copy = (ZyNote)note.Clone();
            Assert.Equal(note.AftertouchAnchors, copy.AftertouchAnchors);
            Assert.Equal(note.GetAftertouchSegmentKinds(), copy.GetAftertouchSegmentKinds());

            note.RemoveAftertouchAnchorAt(0);
            Assert.Single(note.AftertouchAnchors);
            Assert.Equal(2, copy.AftertouchAnchors.Count);   // the copy's lists are its own
        }

        [Fact]
        public void Aftertouch_SurvivesTheFile()
        {
            var note = new ZyNote { MidiNoteNum = 60, MetricChronons = Q };
            note.InsertAftertouchAnchor(Q / 3, 70);
            note.SetAftertouchSegmentKind(0, AftertouchSegmentKind.Curve);

            string json = JsonSerializer.Serialize(CompositionMapper.ToDto(note));
            var back = Assert.IsType<ZyNote>(CompositionMapper.FromDto(JsonSerializer.Deserialize<ChannelEventDto>(json)!));
            Assert.Equal(note.AftertouchAnchors, back.AftertouchAnchors);
            Assert.Equal(note.GetAftertouchSegmentKinds(), back.GetAftertouchSegmentKinds());

            var plain = Assert.IsType<ZyNote>(CompositionMapper.FromDto(
                JsonSerializer.Deserialize<ChannelEventDto>(JsonSerializer.Serialize(CompositionMapper.ToDto(new ZyNote { MetricChronons = Q })))!));
            Assert.Null(Field(plain, "_aftertouchAnchors"));
            Assert.Null(Field(plain, "_aftertouchKinds"));
        }
    }
}
