using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D458, stage 2 of <c>Design, etc/NOTATED_VALUE_PLAN.md</c> (his order 2026-11-11,
    /// "let's go ahead and do step two"): a note's letter, accidental and octave are the truth
    /// and its key number is worked out from them; every write of a key number or spelling goes
    /// through one speller, which spells a note standing in a composition at once by the key at
    /// its bar; a note spelled by hand keeps its letters; a save spells every other note again
    /// by its key.
    /// </summary>
    public class NotePitchSpellerTests : IDisposable
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ZylafaunSpeller_" + Guid.NewGuid().ToString("N"));

        public NotePitchSpellerTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { }
        }

        /// <summary>Two 4/4 bars on one voice; D major from the start on the master channel
        /// when <paramref name="dMajor"/>.</summary>
        private static Composition TwoBars(bool dMajor)
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
            if (dMajor) c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(2, "Major")));
            return c;
        }

        private static ZyNote Place(Composition c, ulong at, int midi) =>
            NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, at, midi, new MetricLength(4), 100, Ch)!;

        private static string Pitch(ZyNote note) => note.Notated.ToString().Split(' ')[0];

        [Fact]
        public void A_note_written_in_a_composition_is_spelled_at_once_by_the_key_at_its_bar()
        {
            var c = TwoBars(dMajor: true);
            var note = Place(c, 0, 66);
            Assert.Equal("F♯4", Pitch(note));          // placed: spelled with no save or fill

            note.MidiNoteNum = 61;
            Assert.Equal("C♯4", Pitch(note));
            note.MidiNoteNum = 63;                     // outside the key: the flat name by default
            Assert.Equal("E♭4", Pitch(note));
            note.Accidental = Accidental.Sharp;        // the spelling field turns it
            Assert.Equal("D♯4", Pitch(note));
            note.Transpose(12);
            Assert.Equal("D♯5", Pitch(note));
            Assert.Equal(75, note.MidiNoteNum);
        }

        [Fact]
        public void The_notated_pitch_gives_the_key_number()
        {
            var c = TwoBars(dMajor: false);
            var note = Place(c, 0, 60);
            Assert.Equal("C4", Pitch(note));

            note.Notated = note.Notated.WithPitch(2, +1, 4);   // E♯4
            Assert.Equal(65, note.MidiNoteNum);
            note.Notated = note.Notated.WithPitch(6, +1, 3);   // B♯3 sounds as middle C
            Assert.Equal(60, note.MidiNoteNum);
            Assert.Equal("B♯3", Pitch(note));
        }

        [Fact]
        public void Each_bar_is_spelled_by_its_own_key()
        {
            var c = TwoBars(dMajor: true);
            var measures = c.Measures.ToList();
            MarkerPlacement.PlaceMarker(measures, measures[1].StartTime, new ZyKeySignature(new KeySignature(5, "Major")), Ch);

            var first = Place(c, 0, 66);
            var second = Place(c, measures[1].StartTime, 66);
            Assert.Equal("F♯4", Pitch(first));          // D major
            Assert.Equal("G♭4", Pitch(second));         // F major, on the voice's own channel
        }

        [Fact]
        public void A_note_in_no_composition_waits_and_is_spelled_where_it_is_placed()
        {
            var loose = new ZyNote(0UL, Q, 66);
            Assert.False(loose.Notated.HasPitch);
            loose.MidiNoteNum = 61;
            Assert.False(loose.Notated.HasPitch);

            var c = TwoBars(dMajor: true);
            c.Measures[0].GetChannelBar(Ch)!.AddEvent(loose, c);
            Assert.Equal("C♯4", Pitch(loose));
            Assert.Equal(61, loose.MidiNoteNum);
        }

        [Fact]
        public void A_chords_tones_are_spelled_by_the_key_at_the_chords_bar()
        {
            var c = TwoBars(dMajor: true);
            var chord = new ZyChord { StartTime = 0, MetricChronons = Q };
            chord.AddNote(new ZyNote(0UL, Q, 62));
            chord.AddNote(new ZyNote(0UL, Q, 66));
            chord.AddNote(new ZyNote(0UL, Q, 69));
            Assert.All(chord.Notes, t => Assert.False(t.Notated.HasPitch));

            c.Measures[0].GetChannelBar(Ch)!.AddEvent(chord, c);
            Assert.Equal(new[] { "D4", "F♯4", "A4" }, chord.Notes.Select(Pitch));

            chord.Notes[1].MidiNoteNum = 65;           // F natural under D major
            Assert.Equal("F4", Pitch(chord.Notes[1]));
            chord.AddNote(new ZyNote(0UL, Q, 73));     // joins a placed chord
            Assert.Equal("C♯5", Pitch(chord.Notes[3]));

            var copy = (ZyChord)chord.Clone();
            copy.Notes[0].MidiNoteNum = 61;            // a copy's tone belongs to the copy, in no bar
            Assert.False(copy.Notes[0].Notated.HasPitch);
            Assert.Equal("D4", Pitch(chord.Notes[0]));
        }

        [Fact]
        public void A_hand_spelling_is_kept_until_its_key_number_changes()
        {
            var c = TwoBars(dMajor: false);
            var hand = Place(c, 0, 65);
            hand.Notated = hand.Notated.WithPitch(2, +1, 4);   // E♯4, as a hand would write it
            hand.IsSpellingManual = true;
            var plain = Place(c, Q, 66);

            NotatedValueFill.FillAndSpellByKey(c);
            Assert.Equal("E♯4", Pitch(hand));
            hand.Accidental = Accidental.Sharp;                 // a spelling-field change keeps it too
            Assert.Equal("E♯4", Pitch(hand));
            Assert.Equal("G♭4", Pitch(plain));

            hand.MidiNoteNum = 66;                              // a new pitch: the hand spelling goes
            Assert.False(hand.IsSpellingManual);
            Assert.Equal("F♯4", Pitch(hand));                   // its spelling field (sharp) decides
        }

        [Fact]
        public void A_save_spells_every_note_again_by_the_key_now_in_force()
        {
            var c = TwoBars(dMajor: false);
            var note = Place(c, 0, 66);
            Assert.Equal("G♭4", Pitch(note));

            // A key signature put in after the note was written: nothing reads the letter
            // between, and the save writes it in the new key.
            c.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(2, "Major")));
            string path = Path.Combine(_dir, "respelled.zycomp");
            CompositionFileService.Save(c, path, storeDerivedAnnotations: false);
            Assert.Equal("F♯4", Pitch(note));
            Assert.Equal(66, note.MidiNoteNum);

            var (back, _) = CompositionFileService.Load(path);
            var read = back.Measures.SelectMany(m => m.ChannelBars).Where(b => b != null)
                .SelectMany(b => b.Events).OfType<ZyNote>().Single();
            Assert.Equal("F♯4", Pitch(read));
            Assert.Equal(66, read.MidiNoteNum);
        }

        /// <summary>
        /// The key lookup now reads back from the instant's bar; it must find the marker the
        /// walk from bar 1 found, for every instant, on a voice channel and on the master
        /// channel, with markers at bar starts and inside bars.
        /// </summary>
        [Fact]
        public void The_key_lookup_finds_the_marker_the_walk_from_bar_one_found()
        {
            var rng = new Random(458);
            for (int trial = 0; trial < 20; trial++)
            {
                var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 12);
                var measures = c.Measures.ToList();
                for (int k = 0; k < 6; k++)
                {
                    int bar = rng.Next(measures.Count);
                    ulong at = measures[bar].StartTime + (ulong)rng.Next(4) * Q;
                    var marker = new ZyKeySignature(new KeySignature(rng.Next(12), "Major"));
                    if (rng.Next(2) == 0) c.PlaceRootMarker(at, marker);
                    else MarkerPlacement.PlaceMarker(measures, at, marker, 1 + rng.Next(2));
                }

                int root = c.GetFoundationChannel()!.ChannelIndex;
                ulong end = measures[^1].StartTime + 4 * Q;
                for (ulong t = 0; t < end; t += Q / 2)
                {
                    for (int ch = 1; ch <= 2; ch++)
                        Assert.Same(WalkFromBarOne(measures, ch, t), c.ChannelKeySignatureAt(ch, t));
                    Assert.Same(WalkFromBarOne(measures, root, t), c.RootKeySignatureAt(t));
                }
            }
        }

        /// <summary>The lookup as it stood before stage 2: every bar from the first.</summary>
        private static ZyKeySignature? WalkFromBarOne(IReadOnlyList<Measure> measures, int channel, ulong at)
        {
            ZyKeySignature? latest = null;
            foreach (var measure in measures)
            {
                if (measure.StartTime > at) break;
                var bar = measure.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var ev in bar.Events)
                {
                    if (ev is not ZyKeySignature k || k.Origin != ChronOrigin.Authored) continue;
                    if (k.AbsoluteStartTime > at) continue;
                    if (latest == null || k.AbsoluteStartTime >= latest.AbsoluteStartTime) latest = k;
                }
            }
            return latest;
        }
    }
}
