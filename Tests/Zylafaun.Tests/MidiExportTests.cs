using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NAudio.Midi;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Midi;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D402 (his order 2026-10-25): "change the export to one track per voice now". The
    /// file is type 1: a first track holding the piece's name, tempo, time signatures and
    /// key signatures, then one track per voice holding its name, its own key signatures
    /// and its notes. Tested on the file as NAudio reads it back, and through our own
    /// importer.
    /// </summary>
    public class MidiExportTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int Ppq = 480;

        private static string TempPath() => Path.Combine(Path.GetTempPath(), $"zylafaun-export-{Guid.NewGuid():n}.mid");

        private static MidiExporter.ExportNote Note(int channel, int pitch, ulong start, ulong length)
            => new(pitch, 90, channel, start, length);

        // A flute on channel 1 (two quarters) and a cello on channel 2 (a half), in 3/4,
        // D major for the piece and D minor on the cello alone. The layout lists the
        // cello first, so its track comes first.
        private static (List<MidiExporter.ExportNote> Notes, MidiExporter.ExportLayout Layout) Duo()
        {
            var notes = new List<MidiExporter.ExportNote>
            {
                Note(1, 74, 0, Q), Note(1, 76, Q, Q),
                Note(2, 50, 0, 2 * Q),
            };
            var layout = new MidiExporter.ExportLayout(
                "Duo",
                new[] { new MidiExporter.ExportMeter(0, 3, 4) },
                new[] { new MidiExporter.ExportKey(0, 2, false) },
                new[]
                {
                    new MidiExporter.ExportVoice(2, "Cello", new[] { new MidiExporter.ExportKey(0, -1, true) }),
                    new MidiExporter.ExportVoice(1, "Flute", Array.Empty<MidiExporter.ExportKey>()),
                });
            return (notes, layout);
        }

        private static string NameOf(IList<MidiEvent> track)
            => track.OfType<TextEvent>().Single(t => t.MetaEventType == MetaEventType.SequenceTrackName).Text;

        [Fact]
        public void Export_WritesThePiecesTrack_ThenOneTrackPerVoice()
        {
            var (notes, layout) = Duo();
            string path = TempPath();
            try
            {
                Assert.Equal(2, MidiExporter.Export(path, notes, 100, 100, layout));
                var file = new MidiFile(path, strictChecking: true);
                Assert.Equal(1, file.FileFormat);
                Assert.Equal(3, file.Tracks);

                var piece = file.Events[0];
                Assert.Equal("Duo", NameOf(piece));
                Assert.Equal(600000, piece.OfType<TempoEvent>().Single().MicrosecondsPerQuarterNote);
                var meter = piece.OfType<TimeSignatureEvent>().Single();
                Assert.Equal(3, meter.Numerator);
                Assert.Equal(2, meter.Denominator);   // written as the power of two: 2^2 = 4
                var key = piece.OfType<KeySignatureEvent>().Single();
                Assert.Equal(2, key.SharpsFlats);
                Assert.Equal(0, key.MajorMinor);
                Assert.Empty(piece.OfType<NoteOnEvent>());

                var cello = file.Events[1];
                Assert.Equal("Cello", NameOf(cello));
                var celloKey = cello.OfType<KeySignatureEvent>().Single();
                Assert.Equal(-1, (sbyte)celloKey.SharpsFlats);
                Assert.Equal(1, celloKey.MajorMinor);
                var celloNotes = cello.OfType<NoteOnEvent>().Where(n => n.Velocity > 0).ToList();
                Assert.Equal(new[] { 50 }, celloNotes.Select(n => n.NoteNumber));
                Assert.All(celloNotes, n => Assert.Equal(2, n.Channel));

                var flute = file.Events[2];
                Assert.Equal("Flute", NameOf(flute));
                Assert.Empty(flute.OfType<KeySignatureEvent>());
                var fluteNotes = flute.OfType<NoteOnEvent>().Where(n => n.Velocity > 0).ToList();
                Assert.Equal(new[] { 74, 76 }, fluteNotes.Select(n => n.NoteNumber));
                Assert.Equal(new long[] { 0, Ppq }, fluteNotes.Select(n => n.AbsoluteTime));
                Assert.All(fluteNotes, n => Assert.Equal(1, n.Channel));

                Assert.All(Enumerable.Range(0, file.Tracks), t => Assert.True(MidiEvent.IsEndTrack(file.Events[t].Last())));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Export_ReadsBackThroughTheImporter_WithItsVoicesAndMeter()
        {
            var (notes, layout) = Duo();
            string path = TempPath();
            try
            {
                MidiExporter.Export(path, notes, 100, 100, layout);
                var result = MidiFileImporter.Import(path);
                var comp = result.Composition;

                var voices = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).ToList();
                Assert.Equal(new[] { "Cello", "Flute" }, voices.Select(v => v.Name));
                ulong threeQuarters = 3 * Q;
                Assert.All(comp.Measures, m => Assert.Equal(threeQuarters, m.Duration));

                List<int> PitchesOn(int channel) => comp.Measures
                    .SelectMany(m => m.GetChannelBar(channel)?.Events ?? Enumerable.Empty<ChannelEvent>())
                    .OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).Select(n => n.MidiNoteNum).ToList();
                Assert.Equal(new[] { 50 }, PitchesOn(voices[0].ChannelIndex));
                Assert.Equal(new[] { 74, 76 }, PitchesOn(voices[1].ChannelIndex));

                // D403 first amendment: the keys come back in each voice's own channel — D major
                // on the flute from the first track (its own track carries none), nothing on the
                // piece. Second amendment: the cello's own track says D minor, but its one note,
                // D, fits D major as well, and a tie goes to the file's keys — so the cello comes
                // back in D major, listed for the user, and the user's choice of its track's keys
                // restores D minor.
                var flute = comp.ChannelKeySignatureAt(voices[1].ChannelIndex, 0)!.Key!.Value;
                Assert.Equal((2, "Major"), (flute.TonicPitchClass, flute.Mode));
                Assert.Null(comp.RootKeySignatureAt(0));

                var choice = Assert.Single(result.KeyChoices);
                Assert.Equal(("Cello", true), (choice.VoiceName, choice.FileKeysApplied));
                var cello = comp.ChannelKeySignatureAt(voices[0].ChannelIndex, 0)!.Key!.Value;
                Assert.Equal((2, "Major"), (cello.TonicPitchClass, cello.Mode));
                MidiFileImporter.ApplyKeyChoice(comp, choice, useFileKeys: false);
                cello = comp.ChannelKeySignatureAt(voices[0].ChannelIndex, 0)!.Key!.Value;
                Assert.Equal((2, "Minor"), (cello.TonicPitchClass, cello.Mode));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Export_WithNoLayout_StillWritesOneTrackPerChannel_NamedByItsNumber()
        {
            // The Rhythm Studio's call: snare strikes on channel 10, no title or names.
            var notes = new List<MidiExporter.ExportNote> { Note(10, 38, 0, Q), Note(10, 38, 2 * Q, Q), Note(3, 60, Q, Q) };
            string path = TempPath();
            try
            {
                Assert.Equal(2, MidiExporter.Export(path, notes, 120));
                var file = new MidiFile(path, strictChecking: true);
                Assert.Equal(3, file.Tracks);
                Assert.Empty(file.Events[0].OfType<TextEvent>());
                Assert.Empty(file.Events[0].OfType<TimeSignatureEvent>());
                Assert.Equal("Channel 3", NameOf(file.Events[1]));
                Assert.Equal("Channel 10", NameOf(file.Events[2]));
                Assert.Equal(2, file.Events[2].OfType<NoteOnEvent>().Count(n => n.Velocity > 0));
                Assert.All(file.Events[2].OfType<NoteOnEvent>(), n => Assert.Equal(10, n.Channel));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void LayoutFrom_ReadsTheTitle_TheMeterChanges_TheKeyMarkers_AndTheVoices()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1) { Title = "Two voices" };
            // Each added measure is given its meter at once, as the importer does, so the
            // next one's start is measured from a measure already the right length.
            string threeFour = comp.RegisterMeter(new ZyMeter(new TimeSignature(3, 4)));
            var second = comp.AddMeasure(3, 4);
            comp.AssignMeterToMeasure(second.MeasureNumber, threeFour);
            var third = comp.AddMeasure(3, 4);
            comp.AssignMeterToMeasure(third.MeasureNumber, threeFour);
            var voices = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).ToList();
            int alto = voices[1].ChannelIndex;

            comp.PlaceRootMarker(0, new ZyKeySignature(new KeySignature(2, "Major")));                 // D major: two sharps
            comp.PlaceRootMarker(third.StartTime, new ZyKeySignature(new KeySignature(2, "Dorian")));  // D Dorian: one flat, as the notation draws it (the mode's native B-flat), written as major
            Assert.NotNull(MarkerPlacement.PlaceMarker(comp.Measures, second.StartTime,
                new ZyKeySignature(new KeySignature(2, "Minor")), alto));                            // D minor on the alto: one flat

            var layout = MidiExporter.LayoutFrom(comp);

            Assert.Equal("Two voices", layout.Title);
            var first = MidiExporter.LayoutFrom(new[] { comp.Measures[0] }).Meters.Single();
            Assert.Equal(new[]
            {
                new MidiExporter.ExportMeter(0, first.Numerator, first.Denominator),
                new MidiExporter.ExportMeter(second.StartTime, 3, 4),
            }, layout.Meters);
            Assert.Equal(new[]
            {
                new MidiExporter.ExportKey(0, 2, false),
                new MidiExporter.ExportKey(third.StartTime, -1, false),
            }, layout.PieceKeys);
            Assert.Equal(voices.Select(v => v.ChannelIndex), layout.Voices.Select(v => v.Channel));
            Assert.Equal(voices.Select(v => v.Name), layout.Voices.Select(v => v.Name));
            Assert.Empty(layout.Voices[0].Keys);
            Assert.Equal(new[] { new MidiExporter.ExportKey(second.StartTime, -1, true) }, layout.Voices[1].Keys);
        }
    }
}
