using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Playback;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Serialization.Dtos;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His ruling 2026-11-05: the tie is two true/false marks on the note — tied left,
    /// tied right — and the same on a chord, "though that's the default, and individual
    /// notes of a chord may be tied over while others are not." The separate duration
    /// record that held the tie and repeated the note's length is gone; the written value
    /// is read from the note itself and follows its length.
    /// </summary>
    public class NoteTieMarksTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static ZyChord Chord(ulong start, ulong length, TieFlags tie, params int[] pitches)
        {
            var chord = new ZyChord
            {
                StartTime = start, AbsoluteStartTime = start, MetricChronons = length,
                Channel = 0, Tie = tie,
            };
            foreach (int p in pitches) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
            return chord;
        }

        [Fact]
        public void TheTwoMarks_AreTheTie()
        {
            var note = new ZyNote { TiedLeft = true };
            Assert.Equal(TieFlags.Left, note.Tie);
            note.TiedRight = true;
            Assert.Equal(TieFlags.Both, note.Tie);
            note.Tie = TieFlags.Right;
            Assert.False(note.TiedLeft);
            Assert.True(note.TiedRight);
        }

        [Fact]
        public void ANoteClone_KeepsItsMarks()
        {
            var note = new ZyNote { TiedLeft = true, TiedRight = true };
            var copy = Assert.IsType<ZyNote>(note.Clone());
            Assert.Equal(TieFlags.Both, copy.Tie);
        }

        [Fact]
        public void TyingAChord_TiesEveryNoteInIt()
        {
            var chord = Chord(0, Q, TieFlags.None, 60, 64, 67);
            chord.TiedRight = true;
            Assert.All(chord.Notes, n => Assert.Equal(TieFlags.Right, n.Tie));
            chord.Tie = TieFlags.None;
            Assert.All(chord.Notes, n => Assert.Equal(TieFlags.None, n.Tie));
        }

        [Fact]
        public void ANoteAdded_TakesTheChordsMarks()
        {
            var chord = Chord(0, Q, TieFlags.Left, 60, 64);
            var stray = new ZyNote { MidiNoteNum = 67, TiedRight = true };
            Assert.True(chord.AddNote(stray));
            Assert.Equal(TieFlags.Left, stray.Tie);
        }

        [Fact]
        public void OneNoteOfAChord_MayBeTiedOverWhileOthersAreNot()
        {
            // The common tone tied into the next chord, the others struck again.
            var first = Chord(3 * Q, Q, TieFlags.None, 60, 64, 67);
            var second = Chord(4 * Q, Q, TieFlags.None, 60, 65, 69);
            first.Notes.Single(n => n.MidiNoteNum == 60).TiedRight = true;
            second.Notes.Single(n => n.MidiNoteNum == 60).TiedLeft = true;

            var sounding = ScheduledPlaybackService.MergeTiedSegments(
                new[] { first, second }.SoundingNotes());

            Assert.Equal(5, sounding.Count);
            var held = Assert.Single(sounding, n => n.MidiNoteNum == 60);
            Assert.Equal(3 * Q, held.AbsoluteStartTime);
            Assert.Equal(2 * Q, held.MetricChronons);
        }

        [Fact]
        public void ChangingOneChordMark_LeavesTheOtherAsEachNoteHasIt()
        {
            var chord = Chord(0, Q, TieFlags.None, 60, 64);
            chord.Notes[0].TiedRight = true;   // one note tied over on its own
            chord.TiedLeft = true;
            Assert.Equal(TieFlags.Both, chord.Notes[0].Tie);
            Assert.Equal(TieFlags.Left, chord.Notes[1].Tie);
        }

        [Fact]
        public void FileRoundTrip_KeepsEachChordNotesOwnMarks()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            int ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).First().ChannelIndex;

            var chord = new ZyChord { StartTime = 0UL, MetricChronons = 960UL, Channel = ch, Tie = TieFlags.Right };
            chord.AddNote(new ZyNote { MidiNoteNum = 60, Velocity = 90 });
            chord.AddNote(new ZyNote { MidiNoteNum = 64, Velocity = 90 });
            chord.Notes[1].TiedRight = false;   // this one is struck again after
            comp.GetMeasure(1)!.GetChannelBar(ch)!.AddEvent(chord, comp);

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));
            var back = Assert.Single(restored.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyChord>());
            Assert.Equal(TieFlags.Right, back.Tie);
            Assert.Equal(TieFlags.Right, back.Notes.Single(n => n.MidiNoteNum == 60).Tie);
            Assert.Equal(TieFlags.None, back.Notes.Single(n => n.MidiNoteNum == 64).Tie);
        }

        [Fact]
        public void AChordSavedWithItsTieOnTheChordAlone_GivesItToItsNotes()
        {
            // Before 2026-11-05 a chord's notes were saved with no marks of their own.
            var dto = new ChannelEventDto
            {
                Type = "ZyChord", StartTime = 0, MetricChronons = Q, TieFlags = "Right",
                ChordNotes = new()
                {
                    new ChannelEventDto { Type = "ZyNote", MidiPitch = 60, Velocity = 80, MetricChronons = Q },
                    new ChannelEventDto { Type = "ZyNote", MidiPitch = 64, Velocity = 80, MetricChronons = Q },
                },
            };
            var chord = Assert.IsType<ZyChord>(CompositionMapper.FromDto(dto));
            Assert.Equal(TieFlags.Right, chord.Tie);
            Assert.All(chord.Notes, n => Assert.Equal(TieFlags.Right, n.Tie));
        }

        // ── First amendment, his words the same day: "the chord may end while one of its
        //    notes continues by way of a tie." ─────────────────────────────────────────

        [Fact]
        public void AChordMayEnd_WhileOneOfItsNotesContinuesIntoANote()
        {
            var chord = Chord(0, 2 * Q, TieFlags.None, 60, 64, 67);
            chord.Notes.Single(n => n.MidiNoteNum == 60).TiedRight = true;
            var after = new ZyNote(2 * Q, Q, 60) { AbsoluteStartTime = 2 * Q, Channel = 0, TiedLeft = true };

            var sounding = ScheduledPlaybackService.MergeTiedSegments(
                new ChannelEvent[] { chord, after }.SoundingNotes());

            Assert.Equal(3, sounding.Count);
            var held = Assert.Single(sounding, n => n.MidiNoteNum == 60);
            Assert.Equal(0UL, held.AbsoluteStartTime);
            Assert.Equal(3 * Q, held.MetricChronons);
            Assert.All(sounding.Where(n => n.MidiNoteNum != 60), n => Assert.Equal(2 * Q, n.MetricChronons));
        }

        [Fact]
        public void ANoteMayContinue_IntoOneNoteOfTheChordAfterIt()
        {
            var before = new ZyNote(0, Q, 64) { AbsoluteStartTime = 0, Channel = 0, TiedRight = true };
            var chord = Chord(Q, 2 * Q, TieFlags.None, 60, 64, 67);
            chord.Notes.Single(n => n.MidiNoteNum == 64).TiedLeft = true;

            var sounding = ScheduledPlaybackService.MergeTiedSegments(
                new ChannelEvent[] { before, chord }.SoundingNotes());

            Assert.Equal(3, sounding.Count);
            var held = Assert.Single(sounding, n => n.MidiNoteNum == 64);
            Assert.Equal(0UL, held.AbsoluteStartTime);
            Assert.Equal(3 * Q, held.MetricChronons);
        }

        private const int Ch = 1;

        private static (Composition C, ZyChord Chord, ZyNote After) ChordThenNote()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var chord = new ZyChord { StartTime = 0, AbsoluteStartTime = 0, MetricChronons = 2 * Q, Channel = Ch };
            foreach (int p in new[] { 60, 64, 67 }) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
            composition.Measures.First().GetChannelBar(Ch)!.AddEvent(chord, composition);
            var after = NotePlacement.PlaceNote(composition.Measures.ToList(), composition.ChannelCount,
                2 * Q, 60, new MetricLength(4), 100, Ch)!;
            return (composition, chord, after);
        }

        [Fact]
        public void TheTieKey_TiesANoteToTheNoteOfTheChordBeforeIt_AndUntiesIt()
        {
            var (c, chord, after) = ChordThenNote();
            var ordered = NoteTies.OrderedNotesOnChannel(c.Measures, Ch);
            var chords = NoteTies.OrderedChordsOnChannel(c.Measures, Ch);
            var tone = chord.Notes.Single(n => n.MidiNoteNum == 60);

            Assert.False(NoteTies.CanToggle(after, ordered, TieFlags.Left));   // no plain note there
            Assert.True(NoteTies.CanToggle(after, ordered, TieFlags.Left, chords));

            Assert.Equal(NoteTies.TieChange.Tied, NoteTies.Toggle(after, ordered, TieFlags.Left, chords));
            Assert.True(after.TiedLeft);
            Assert.True(tone.TiedRight);
            Assert.Equal(TieFlags.None, chord.Tie);   // the chord itself ends
            Assert.All(chord.Notes.Where(n => n.MidiNoteNum != 60), n => Assert.Equal(TieFlags.None, n.Tie));

            Assert.Equal(NoteTies.TieChange.Untied, NoteTies.Toggle(after, ordered, TieFlags.Left, chords));
            Assert.False(after.TiedLeft);
            Assert.False(tone.TiedRight);
        }

        [Fact]
        public void TyingOneNoteOfAChord_IsAChangeForUndo()
        {
            var (c, chord, _) = ChordThenNote();
            var measures = c.Measures.ToList();
            string before = ChannelEditSnapshot.Capture(measures, new[] { Ch }).Reading();
            chord.Notes[0].TiedRight = true;
            string after = ChannelEditSnapshot.Capture(measures, new[] { Ch }).Reading();
            Assert.NotEqual(before, after);
        }

        [Fact]
        public void TheWrittenValue_FollowsTheLength()
        {
            var note = new ZyNote();                       // a quarter
            Assert.Equal(new MetricLength(4), note.WrittenValue);
            note.MetricChronons = ChrononTime.GetNoteLength(8, 1, 1, 1);   // a dotted eighth
            Assert.Equal(new MetricLength(8, 1), note.WrittenValue);
            note.MetricLength = new MetricLength(8, 1);
            Assert.Equal(new MetricLength(8, 1), note.WrittenValue);
        }

        [Fact]
        public void AClone_ReadsTheSameWrittenValue_AsItsSource()
        {
            var note = new ZyNote { MetricLength = MetricLength.Quarter };
            note.MetricChronons = Q / 2;                   // the stored value now lags
            var copy = Assert.IsType<ZyNote>(note.Clone());
            Assert.Equal(new MetricLength(8), note.WrittenValue);
            Assert.Equal(note.WrittenValue, copy.WrittenValue);

            var rest = new ZyRest { MetricLength = MetricLength.Quarter };
            rest.MetricChronons = Q / 2;
            var restCopy = Assert.IsType<ZyRest>(rest.Clone());
            Assert.Equal(new MetricLength(8), restCopy.WrittenValue);
        }
    }
}
