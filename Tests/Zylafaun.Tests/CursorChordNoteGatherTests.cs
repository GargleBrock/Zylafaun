using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The Chord at Cursor window's gathering of notes, made cheap on 2026-12-08 because it
    /// runs on every frame of playback: it must find exactly the notes, and the next
    /// sonority, that the former gathering found (through the chord tones' copies and a
    /// sorted set of every later moment).
    /// </summary>
    public class CursorChordNoteGatherTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static Composition Piece()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 4);
            var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).ToArray();
            int a = surface[0], b = surface[1], unpitched = surface[2];
            comp.ChannelMetadata[a].ChannelKind = ChannelKind.MetricPitchSurface;
            comp.ChannelMetadata[b].ChannelKind = ChannelKind.AmetricPitchSurface;
            comp.ChannelMetadata[unpitched].ChannelKind = ChannelKind.MetricIndefPitchSurface;

            void Note(int measure, int channel, ulong start, ulong length, int pitch,
                Accidental accidental = Accidental.Natural)
                => comp.GetMeasure(measure)!.GetChannelBar(channel)!.AddEvent(new ZyNote
                {
                    StartTime = start, MetricChronons = length, MidiNoteNum = pitch,
                    Velocity = 80, Channel = channel, Accidental = accidental,
                }, comp);

            void Chord(int measure, int channel, ulong start, ulong length, params int[] pitches)
            {
                var chord = new ZyChord { StartTime = start, MetricChronons = length, Channel = channel };
                foreach (int p in pitches)
                    chord.AddNote(new ZyNote
                    {
                        MidiNoteNum = p, Velocity = 80,
                        Accidental = p % 2 == 1 ? Accidental.Sharp : Accidental.Natural,
                    });
                comp.GetMeasure(measure)!.GetChannelBar(channel)!.AddEvent(chord, comp);
            }

            // Measure 1: a held bass under moving notes and a chord.
            Note(1, a, 0, 4 * Q, 48);
            Note(1, b, 0, Q, 60);
            Note(1, b, Q, Q, 62, Accidental.Sharp);
            Chord(1, b, 2 * Q, 2 * Q, 64, 67, 71);
            Note(1, unpitched, 0, Q, 38);
            // Measure 2: the same pitch struck again (no change of sonority at the join),
            // and a chord followed by a rest.
            Note(2, a, 0, 2 * Q, 50);
            Note(2, a, 2 * Q, 2 * Q, 50);
            Chord(2, b, 0, 3 * Q, 65, 69, 72);
            // Measure 3 empty; measure 4: one note, a rest before it.
            Note(4, a, Q, 3 * Q, 43, Accidental.DoubleSharp);
            return comp;
        }

        // The gathering as it stood before 2026-12-08.
        private static List<CursorChordWindow.PitchedNote> FormerGather(Composition comp)
        {
            var pitched = new HashSet<int>(comp.ChannelMetadata
                .Where(e => e.Value?.ChannelKind is ChannelKind.MetricPitchSurface or ChannelKind.AmetricPitchSurface)
                .Select(e => e.Key));
            var result = new List<CursorChordWindow.PitchedNote>();
            foreach (var n in comp.Measures.SelectMany(m => m.GetAllEvents()).SoundingNotes())
            {
                if (!pitched.Contains(n.Channel) || !n.MetricChronons.HasValue || n.MetricChronons.Value <= 0)
                    continue;
                ulong start = n.AbsoluteStartTime;
                result.Add(new CursorChordWindow.PitchedNote(n.MidiNoteNum, n.Channel, start,
                    start + n.MetricChronons.Value,
                    n.Accidental is Accidental.Sharp or Accidental.DoubleSharp));
            }
            return result;
        }

        private static (int, int)[] FormerPartSlice(List<CursorChordWindow.PitchedNote> notes, ulong t)
            => notes.Where(n => n.Start <= t && t < n.End).Select(n => (n.Pitch, n.Channel))
                .Distinct().OrderBy(x => x.Pitch).ThenBy(x => x.Channel).ToArray();

        // The next sonority as it was found before 2026-12-08.
        private static (int, int)[] FormerNextPartSlice(
            List<CursorChordWindow.PitchedNote> notes, ulong t, (int, int)[] current)
        {
            var moments = new SortedSet<ulong>();
            foreach (var n in notes)
            {
                if (n.Start > t) moments.Add(n.Start);
                if (n.End > t) moments.Add(n.End);
            }
            foreach (ulong m in moments)
            {
                var slice = FormerPartSlice(notes, m);
                if (!slice.SequenceEqual(current)) return slice;
            }
            return System.Array.Empty<(int, int)>();
        }

        private static IEnumerable<CursorChordWindow.PitchedNote> Ordered(IEnumerable<CursorChordWindow.PitchedNote> notes)
            => notes.OrderBy(n => n.Start).ThenBy(n => n.Channel).ThenBy(n => n.Pitch)
                .ThenBy(n => n.End).ThenBy(n => n.SharpStamped);

        [Fact]
        public void The_gathered_notes_are_those_the_former_gathering_found()
        {
            var comp = Piece();
            var gathered = new List<CursorChordWindow.PitchedNote>();
            CursorChordWindow.GatherPitchedNotes(comp, gathered);

            var former = FormerGather(comp);
            // The first channel's 4 notes; the second's 2 notes and 6 chord tones. The
            // unpitched channel's note is left out.
            Assert.Equal(12, former.Count);
            Assert.Equal(Ordered(former), Ordered(gathered));
        }

        [Fact]
        public void A_second_gathering_into_the_same_list_replaces_the_first()
        {
            var comp = Piece();
            var gathered = new List<CursorChordWindow.PitchedNote>();
            CursorChordWindow.GatherPitchedNotes(comp, gathered);
            CursorChordWindow.GatherPitchedNotes(comp, gathered);
            Assert.Equal(Ordered(FormerGather(comp)), Ordered(gathered));

            CursorChordWindow.GatherPitchedNotes(null, gathered);
            Assert.Empty(gathered);
        }

        [Fact]
        public void The_next_sonority_is_the_one_the_former_search_found_at_every_cursor_place()
        {
            var comp = Piece();
            var notes = new List<CursorChordWindow.PitchedNote>();
            CursorChordWindow.GatherPitchedNotes(comp, notes);

            ulong end = comp.Measures.Last().EndTime + Q;
            for (ulong t = 0; t <= end; t += Q / 4)
            {
                var current = FormerPartSlice(notes, t);
                Assert.Equal(FormerNextPartSlice(notes, t, current),
                    CursorChordWindow.NextPartSlice(notes, t, current));
            }
        }
    }
}
