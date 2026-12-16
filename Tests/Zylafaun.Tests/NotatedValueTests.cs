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
    /// Ruling D458, stage 1 of <c>Design, etc/NOTATED_VALUE_PLAN.md</c> (his order 2026-11-08:
    /// "let's do the parts that don't affect the piano roll now"): a note's and a rest's notated
    /// value in four bytes, kept only while it is known to be right, filled from the exact written
    /// value and the letter the notation draws, saved in the composition file (version 3) and
    /// read back.
    /// </summary>
    public class NotatedValueTests : IDisposable
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ch = 1;

        private readonly string _dir = Path.Combine(Path.GetTempPath(), "ZylafaunNotated_" + Guid.NewGuid().ToString("N"));

        public NotatedValueTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, recursive: true); } catch { }
        }

        // ───────────────────────────── the four bytes ─────────────────────────────

        [Fact]
        public void The_value_is_four_bytes_and_its_default_holds_nothing()
        {
            Assert.Equal(4, System.Runtime.CompilerServices.Unsafe.SizeOf<NotatedValue>());
            var none = default(NotatedValue);
            Assert.False(none.HasLength);
            Assert.False(none.HasPitch);
            Assert.Null(none.KeyNumber);
            Assert.Null(none.PlainChronons);
            Assert.Equal(0u, none.Raw);
        }

        [Fact]
        public void Every_allowed_written_value_has_a_length_part_that_gives_it_back()
        {
            int plainOrDotted = 0, triplets = 0;
            foreach (var written in Duration.AllowedWrittenValues)
            {
                if (written.BaseNote > 128 || written.Dots > 2) continue;
                Assert.True(NotatedValue.TryLengthOf(written, out var value), written.ToString());
                Assert.True(value.HasLength);
                Assert.False(value.HasPitch);
                Assert.Equal(written.BaseNote, value.BaseNote);
                Assert.Equal(written.Dots, value.Dots);
                if (written.TupletDivisor > 1)
                {
                    triplets++;
                    Assert.Equal(written.TupletDivisor, value.Tuplet);
                    Assert.Null(value.PlainChronons);   // its length needs its brace's count
                }
                else
                {
                    plainOrDotted++;
                    Assert.Equal(0, value.Tuplet);
                    Assert.Equal(written.GetDurationInChronons(), value.PlainChronons);
                }
                Assert.Equal(value, NotatedValue.FromRaw(value.Raw));
            }
            Assert.True(plainOrDotted >= 24);
        }

        [Fact]
        public void Every_key_number_under_every_key_signature_is_spelled_and_gives_its_key_number_back()
        {
            for (int sharps = -7; sharps <= 7; sharps++)
            {
                var letters = StaffLetterMap.FromSignature(sharps);
                for (int midi = 0; midi <= 127; midi++)
                {
                    foreach (var spelling in new[] { Accidental.Natural, Accidental.Sharp, Accidental.Flat })
                    {
                        var (letter, octave, semitones) = letters.Place(midi, spelling);
                        var value = NotatedValue.None.WithPitch(letter, semitones, octave);
                        Assert.Equal(midi, value.KeyNumber);
                        Assert.Equal(letter, value.Letter);
                        Assert.Equal(octave, value.Octave);
                        Assert.Equal(semitones, value.AccidentalSemitones);
                    }
                }
            }
        }

        [Fact]
        public void The_letter_and_its_accidental_are_the_ones_the_notation_writes()
        {
            var dMajor = StaffLetterMap.FromSignature(2);
            var fSharp = new ZyNote(0, Q, 66);
            NotatedValueFill.FillPitch(fSharp, dMajor);
            Assert.Equal("F♯4 no length", fSharp.Notated.ToString());

            var cMajor = StaffLetterMap.CMajor;
            var dFlat = new ZyNote(0, Q, 61) { Accidental = Accidental.Natural };
            NotatedValueFill.FillPitch(dFlat, cMajor);
            Assert.Equal("D♭4 no length", dFlat.Notated.ToString());
            var cSharp = new ZyNote(0, Q, 61) { Accidental = Accidental.Sharp };
            NotatedValueFill.FillPitch(cSharp, cMajor);
            Assert.Equal("C♯4 no length", cSharp.Notated.ToString());

            // B♯ under seven sharps: the letter's octave is below the key number's.
            var bSharp = new ZyNote(0, Q, 60);
            NotatedValueFill.FillPitch(bSharp, StaffLetterMap.FromSignature(7));
            Assert.Equal(6, bSharp.Notated.Letter);
            Assert.Equal(3, bSharp.Notated.Octave);
            Assert.Equal(60, bSharp.Notated.KeyNumber);
        }

        [Fact]
        public void A_value_breaking_the_layout_reads_as_no_pitch()
        {
            var good = NotatedValue.None.WithPitch(0, 0, 4);
            uint broken = good.Raw | (7u << 8);   // accidental 7, past double sharp
            Assert.False(NotatedValue.FromRaw(broken).HasPitch);
        }

        // ───────────────────────────── kept only while right ─────────────────────────────

        [Fact]
        public void A_change_of_length_empties_the_length_part_and_a_change_of_pitch_the_pitch_part()
        {
            var note = new ZyNote(0, Q, 62);
            NotatedValueFill.FillLength(note);
            NotatedValueFill.FillPitch(note, StaffLetterMap.CMajor);
            Assert.True(note.Notated.HasLength);
            Assert.True(note.Notated.HasPitch);

            note.MetricChronons = Q / 2;
            Assert.False(note.Notated.HasLength);
            Assert.True(note.Notated.HasPitch);

            NotatedValueFill.FillLength(note);
            Assert.Equal(8, note.Notated.BaseNote);

            note.MidiNoteNum = 64;
            Assert.False(note.Notated.HasPitch);
            Assert.True(note.Notated.HasLength);

            NotatedValueFill.FillPitch(note, StaffLetterMap.CMajor);
            note.Accidental = Accidental.Sharp;
            Assert.False(note.Notated.HasPitch);
        }

        [Fact]
        public void A_copy_is_notated_as_its_original()
        {
            var note = new ZyNote(0, Q * 3 / 2, 67);
            NotatedValueFill.FillLength(note);
            NotatedValueFill.FillPitch(note, StaffLetterMap.CMajor);
            var copy = (ZyNote)note.Clone();
            Assert.Equal(note.Notated, copy.Notated);
            Assert.Equal("G4 quarter.", copy.Notated.ToString());
        }

        [Fact]
        public void A_length_with_no_single_written_value_stays_without_one()
        {
            var note = new ZyNote(0, Q + Q / 4, 60);   // a quarter and a 16th held as one note
            NotatedValueFill.FillLength(note);
            Assert.False(note.Notated.HasLength);
        }

        // ───────────────────────────── the composition ─────────────────────────────

        /// <summary>One 4/4 bar on one voice: C4 quarter, D4 dotted quarter, E4 eighth, F4 quarter.</summary>
        private static Composition Piece()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measures = c.Measures.ToList();
            NotePlacement.PlaceNote(measures, c.ChannelCount, 0, 60, new MetricLength(4), 100, Ch);
            NotePlacement.PlaceNote(measures, c.ChannelCount, Q, 62, new MetricLength(4, 1), 100, Ch);
            NotePlacement.PlaceNote(measures, c.ChannelCount, Q * 5 / 2, 64, new MetricLength(8), 100, Ch);
            NotePlacement.PlaceNote(measures, c.ChannelCount, 3 * Q, 65, new MetricLength(4), 100, Ch);
            return c;
        }

        private static List<ZyNote> Notes(Composition c) =>
            c.Measures.SelectMany(m => m.ChannelBars).Where(b => b != null)
                .SelectMany(b => b.Events).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();

        [Fact]
        public void The_fill_notates_every_note_of_a_composition()
        {
            var c = Piece();
            var counts = NotatedValueFill.FillMissing(c);
            Assert.Equal(4, counts.Notes);
            Assert.Equal(4, counts.PitchesHeld);
            Assert.Equal(0, counts.LengthsWithNoSingleValue);
            Assert.Equal(
                new[] { "C4 quarter", "D4 quarter.", "E4 eighth", "F4 quarter" },
                Notes(c).Select(n => n.Notated.ToString()));
        }

        [Fact]
        public void A_saved_composition_is_version_3_holds_the_values_and_reads_them_back()
        {
            var c = Piece();
            string path = Path.Combine(_dir, "notated.zycomp");
            CompositionFileService.Save(c, path, storeDerivedAnnotations: false);
            string json = File.ReadAllText(path);
            Assert.Contains($"\"schemaVersion\": {CompositionMapper.CurrentSchemaVersion}", json);
            Assert.Equal(3, CompositionMapper.CurrentSchemaVersion);
            Assert.Contains("\"notated\":", json);

            var (back, _) = CompositionFileService.Load(path);
            Assert.Equal(
                Notes(c).Select(n => (n.Notated, n.MidiNoteNum, n.MetricChronons)),
                Notes(back).Select(n => (n.Notated, n.MidiNoteNum, n.MetricChronons)));
        }

        [Fact]
        public void A_notated_pitch_in_the_file_is_the_notes_pitch()
        {
            var c = Piece();
            string path = Path.Combine(_dir, "pitch.zycomp");
            CompositionFileService.Save(c, path, storeDerivedAnnotations: false);

            // Change the first note's saved key number by hand; its notated pitch (C4) stands.
            var file = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!;
            var firstNote = FindFirst(file, n => n["type"]?.GetValue<string>() == "ZyNote" && n["midiPitch"] != null)!;
            firstNote["midiPitch"] = 72;
            File.WriteAllText(path, file.ToJsonString());

            var (back, _) = CompositionFileService.Load(path);
            Assert.Equal(60, Notes(back)[0].MidiNoteNum);
            Assert.Equal("C4 quarter", Notes(back)[0].Notated.ToString());
        }

        [Fact]
        public void A_file_of_an_unknown_later_version_is_refused()
        {
            var c = Piece();
            string path = Path.Combine(_dir, "later.zycomp");
            CompositionFileService.Save(c, path, storeDerivedAnnotations: false);
            File.WriteAllText(path, File.ReadAllText(path).Replace(
                $"\"schemaVersion\": {CompositionMapper.CurrentSchemaVersion}", "\"schemaVersion\": 4"));
            var error = Assert.ThrowsAny<Exception>(() => CompositionFileService.Load(path));
            Assert.Contains("schema version 4", error.ToString());
        }

        [Fact]
        public void An_older_file_is_notated_as_it_is_read()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj"))) dir = dir.Parent;
            string former = Path.Combine(dir!.FullName,
                "Tools", "PalestrinaCorpus", "Results", "CogencyExcerpts", "nom 01 Kyrie_42_b m17 R8.7.zycomp");
            Assert.Contains("\"schemaVersion\": 1", File.ReadAllText(former));

            var (composition, _) = CompositionFileService.Load(former);
            var notes = Notes(composition);
            Assert.NotEmpty(notes);
            foreach (var note in notes)
            {
                Assert.True(note.Notated.HasLength, note.ToString());
                Assert.True(note.Notated.HasPitch, note.ToString());
                Assert.Equal(note.MidiNoteNum, note.Notated.KeyNumber);
                Assert.Equal(note.MetricChronons, note.Notated.PlainChronons);
            }
        }

        private static System.Text.Json.Nodes.JsonObject? FindFirst(
            System.Text.Json.Nodes.JsonNode node, Func<System.Text.Json.Nodes.JsonObject, bool> match)
        {
            switch (node)
            {
                case System.Text.Json.Nodes.JsonObject obj:
                    if (match(obj)) return obj;
                    foreach (var (_, child) in obj)
                        if (child != null && FindFirst(child, match) is { } found) return found;
                    break;
                case System.Text.Json.Nodes.JsonArray array:
                    foreach (var child in array)
                        if (child != null && FindFirst(child, match) is { } found) return found;
                    break;
            }
            return null;
        }
    }
}
