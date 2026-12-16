using System;
using System.IO;
using System.Linq;
using NAudio.Midi;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Midi;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D355 (his order 2026-10-11): a MIDI file opens in the piano roll. The importer
    /// builds the composition from the file alone, so it is tested on a file written
    /// here with NAudio: no window, no roll.
    /// </summary>
    public class MidiFileImportTests
    {
        private const int Ppq = 480;

        /// <summary>Writes a one- or two-track file and returns its path.</summary>
        // In a type-1 file NAudio moves a channel event written to track 0 onto the track
        // numbered by its channel; a type-0 file keeps everything in its one track.
        private static string WriteFile(Action<MidiEventCollection> fill, int fileType = 1)
        {
            var events = new MidiEventCollection(fileType, Ppq);
            fill(events);
            events.PrepareForExport();
            string path = Path.Combine(Path.GetTempPath(), $"zylafaun-import-{Guid.NewGuid():n}.mid");
            MidiFile.Export(path, events);
            return path;
        }

        private static void AddNote(MidiEventCollection events, int track, long start, int channel, int pitch, int velocity, int length)
        {
            var on = new NoteOnEvent(start, channel, pitch, velocity, length);
            events.AddEvent(on, track);
            events.AddEvent(on.OffEvent, track);
        }

        private static ChannelBar FirstVoiceBar(Composition comp, int measureIndex)
        {
            var measure = comp.Measures[measureIndex];
            for (int ch = 0; ch < measure.ChannelCount; ch++)
                if (measure.GetChannelBar(ch) is ChannelBar_Voice bar) return bar;
            throw new InvalidOperationException("no voice channel");
        }

        [Fact]
        public void Import_LaysOutMeasuresFromTheTimeSignatureAndReadsTheTempo()
        {
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new TimeSignatureEvent(0, 3, 2, 24, 8), 0);   // 3/4: denominator 2 means 2^2
                events.AddEvent(new TempoEvent(600000, 0), 0);               // 100 bpm
                AddNote(events, 0, 0, 1, 60, 100, Ppq);                        // a quarter in bar 1
                AddNote(events, 0, Ppq * 3, 1, 62, 100, Ppq);                  // a quarter at the start of bar 2
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var comp = result.Composition;

                Assert.Equal(100, comp.Tempo);
                Assert.Equal(2, comp.Measures.Count);
                ulong threeQuarters = ChrononTime.CHRONONS_PER_WHOLE_NOTE * 3 / 4;
                Assert.All(comp.Measures, m => Assert.Equal(threeQuarters, m.Duration));
                Assert.Equal(threeQuarters, comp.Measures[1].StartTime);

                var notes = comp.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().OrderBy(n => n.AbsoluteStartTime).ToList();
                Assert.Equal(2, notes.Count);
                Assert.Equal(60, notes[0].MidiNoteNum);
                Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, notes[0].MetricChronons);
                Assert.Equal(62, notes[1].MidiNoteNum);
                Assert.Equal(threeQuarters, notes[1].AbsoluteStartTime);
                Assert.Equal(1, result.ChannelCount);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_MakesOneChannelPerMidiChannelAndAChordOfNotesThatStartTogether()
        {
            string path = WriteFile(events =>
            {
                events.AddTrack();
                // A type-1 collection routes a channel event added to track 0 to the track of its
                // channel (NAudio), so channel 1 lands in track 1 and channel 2 in track 2; the
                // name is added to track 1 to be the strings' own.
                events.AddEvent(new TextEvent("Strings", MetaEventType.SequenceTrackName, 0), 1);
                AddNote(events, 0, 0, 1, 60, 90, Ppq);
                AddNote(events, 0, 0, 1, 64, 90, Ppq);
                AddNote(events, 0, 0, 1, 67, 90, Ppq);
                AddNote(events, 0, 0, 2, 48, 80, Ppq * 2);
            });
            try
            {
                var comp = MidiFileImporter.Import(path).Composition;
                var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).ToList();
                Assert.Equal(2, surface.Count);
                Assert.Equal("Strings", surface[0].Name);
                Assert.Equal("MIDI channel 2", surface[1].Name);

                var chord = comp.Measures[0].GetChannelBar(surface[0].ChannelIndex)!.Events.OfType<ZyChord>().Single();
                Assert.Equal(new[] { 60, 64, 67 }, chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p));
                Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE, chord.MetricChronons);

                var bass = comp.Measures[0].GetChannelBar(surface[1].ChannelIndex)!.Events.OfType<ZyNote>().Single();
                Assert.Equal(48, bass.MidiNoteNum);
                Assert.Equal(ChrononTime.CHRONONS_PER_QUARTER_NOTE * 2, bass.MetricChronons);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_WritesANoteAcrossTheBarLineAsTiedSegments()
        {
            string path = WriteFile(events =>
            {
                events.AddTrack();
                AddNote(events, 0, Ppq * 3, 1, 65, 100, Ppq * 2);   // beat 4 of bar 1 into beat 1 of bar 2
            });
            try
            {
                var comp = MidiFileImporter.Import(path).Composition;
                Assert.Equal(2, comp.Measures.Count);
                var first = FirstVoiceBar(comp, 0).Events.OfType<ZyNote>().Single();
                var second = FirstVoiceBar(comp, 1).Events.OfType<ZyNote>().Single();
                Assert.Equal(65, first.MidiNoteNum);
                Assert.Equal(65, second.MidiNoteNum);
                Assert.True(first.Tie.HasFlag(TieFlags.Right));
                Assert.True(second.Tie.HasFlag(TieFlags.Left));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_SetsVelocitiesHeldOverSpansToMezzoPiano()
        {
            // His order 2026-10-16: velocities that are levels held over spans of measures
            // (here p for two bars, then f, with one sforzando) load at mezzo piano.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                for (int i = 0; i < 16; i++)
                    AddNote(events, 0, i * Ppq, 1, 60 + i % 5, i == 12 ? 120 : i < 8 ? 48 : 96, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var notes = result.Composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>().ToList();
                Assert.Equal(16, notes.Count);
                Assert.All(notes, n => Assert.Equal(MidiFileImporter.MezzoPianoVelocity, n.Velocity));
                Assert.Contains("mezzo piano", result.Summary);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_KeepsVelocitiesSetNoteByNote()
        {
            int VelocityOf(int i) => 40 + i * 3;
            string path = WriteFile(events =>
            {
                events.AddTrack();
                for (int i = 0; i < 20; i++)
                    AddNote(events, 0, i * Ppq, 1, 60, VelocityOf(i), Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var notes = result.Composition.Measures.SelectMany(m => m.GetAllEvents()).OfType<ZyNote>()
                                  .OrderBy(n => n.AbsoluteStartTime).ToList();
                Assert.Equal(Enumerable.Range(0, 20).Select(VelocityOf), notes.Select(n => n.Velocity));
                Assert.DoesNotContain("mezzo piano", result.Summary);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_FillsTheGapsBetweenAndAroundNotesWithRests()
        {
            // D373 (his ruling 2026-10-17): "a MIDI import fills its gaps with rests". A
            // quarter on beat 1 and a quarter on beat 3 of a 4/4 bar, then a quarter on
            // beat 2 of the next bar: every beat nothing sounds on is a rest — between
            // the notes, before the first of a bar and after the last — and no artifact
            // (undefined time) is left anywhere.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                AddNote(events, 0, 0, 1, 60, 90, Ppq);
                AddNote(events, 0, 2 * Ppq, 1, 64, 90, Ppq);
                AddNote(events, 0, 5 * Ppq, 1, 67, 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var comp = result.Composition;
                Assert.Equal(2, comp.Measures.Count);
                Assert.DoesNotContain(comp.Measures.SelectMany(m => m.GetAllEvents()), e => e is ZyArtifact);
                ulong q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

                Assert.Collection(FirstVoiceBar(comp, 0).Events,
                    e => { Assert.IsType<ZyNote>(e); Assert.Equal(0UL, e.StartTime); Assert.Equal(q, e.MetricChronons!.Value); },
                    e => { Assert.IsType<ZyRest>(e); Assert.Equal(q, e.StartTime); Assert.Equal(q, e.MetricChronons!.Value); },
                    e => { Assert.IsType<ZyNote>(e); Assert.Equal(2 * q, e.StartTime); Assert.Equal(q, e.MetricChronons!.Value); },
                    e => { Assert.IsType<ZyRest>(e); Assert.Equal(3 * q, e.StartTime); Assert.Equal(q, e.MetricChronons!.Value); });

                Assert.Collection(FirstVoiceBar(comp, 1).Events,
                    e => { Assert.IsType<ZyRest>(e); Assert.Equal(0UL, e.StartTime); Assert.Equal(q, e.MetricChronons!.Value); },
                    e => { Assert.IsType<ZyNote>(e); Assert.Equal(q, e.StartTime); Assert.Equal(q, e.MetricChronons!.Value); },
                    e => { Assert.IsType<ZyRest>(e); Assert.Equal(2 * q, e.StartTime); Assert.Equal(2 * q, e.MetricChronons!.Value); });

                Assert.Contains("gaps filled with rests", result.Summary);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_PutsEachTracksKeysOnItsOwnVoice_AndNothingOnThePiece()
        {
            // D403 first amendment: every voice takes its own track's keys in its own channel.
            // Track 0 holds no notes: E-flat major, then B-flat major from bar 3. The flute's
            // track says the same; the clarinet's track says F major throughout, over F and
            // E natural, which fit F major better than the file's keys (D403 second amendment:
            // the notes decide). Two bars of 4/4 and a third, so bar 3 exists.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new KeySignatureEvent(-3, 0, 0), 0);
                events.AddEvent(new KeySignatureEvent(-2, 0, 8 * Ppq), 0);
                events.AddEvent(new TextEvent("Flute", MetaEventType.SequenceTrackName, 0), 1);
                events.AddEvent(new KeySignatureEvent(-3, 0, 0), 1);
                events.AddEvent(new KeySignatureEvent(-2, 0, 8 * Ppq), 1);
                events.AddEvent(new TextEvent("Clarinet", MetaEventType.SequenceTrackName, 0), 2);
                events.AddEvent(new KeySignatureEvent(-1, 0, 0), 2);
                for (int i = 0; i < 12; i++)
                {
                    AddNote(events, 1, i * Ppq, 1, 75, 90, Ppq);
                    AddNote(events, 2, i * Ppq, 2, i % 2 == 0 ? 65 : 64, 90, Ppq);
                }
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var comp = result.Composition;
                var voices = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).ToList();
                Assert.Equal(new[] { "Flute", "Clarinet" }, voices.Select(v => v.Name));
                ulong bar3 = comp.Measures[2].StartTime;

                Assert.Null(comp.RootKeySignatureAt(0));                                 // nothing on the piece

                var fluteFirst = comp.ChannelKeySignatureAt(voices[0].ChannelIndex, 0)!.Key!.Value;
                Assert.Equal((3, "Major"), (fluteFirst.TonicPitchClass, fluteFirst.Mode));   // E-flat major
                var fluteLater = comp.ChannelKeySignatureAt(voices[0].ChannelIndex, bar3)!.Key!.Value;
                Assert.Equal((10, "Major"), (fluteLater.TonicPitchClass, fluteLater.Mode));  // B-flat major
                var clarinet = comp.ChannelKeySignatureAt(voices[1].ChannelIndex, bar3)!.Key!.Value;
                Assert.Equal((5, "Major"), (clarinet.TonicPitchClass, clarinet.Mode));       // F major, its own
                Assert.Contains("key signatures: 3 markers on 2 voices", result.Summary);
                var choice = Assert.Single(result.KeyChoices);                               // listed for the user
                Assert.Equal(("Clarinet", false), (choice.VoiceName, choice.FileKeysApplied));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_OneTrackFile_PutsItsKeyOnItsVoice()
        {
            // A one-track (type 0) file: its notes and its key, B minor (two sharps, minor),
            // share the track, so the key goes in the voice's own channel, none on the piece.
            string path = WriteFile(events =>
            {
                events.AddEvent(new KeySignatureEvent(2, 1, 0), 0);
                AddNote(events, 0, 0, 1, 71, 90, Ppq);
            }, fileType: 0);
            try
            {
                var comp = MidiFileImporter.Import(path).Composition;
                var voice = comp.ChannelMetadata.Values.Single(c => c.IsSurface);
                var key = comp.ChannelKeySignatureAt(voice.ChannelIndex, 0)!.Key!.Value;
                Assert.Equal((11, "Minor"), (key.TonicPitchClass, key.Mode));
                Assert.Null(comp.RootKeySignatureAt(0));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_ATrackWithNoKey_TakesTheKeyOfTheTrackWithoutNotes()
        {
            // Track 0 holds no notes and says A major (three sharps); the oboe's track holds
            // notes and no key, so the oboe's voice takes A major in its own channel.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new KeySignatureEvent(3, 0, 0), 0);
                events.AddEvent(new TextEvent("Oboe", MetaEventType.SequenceTrackName, 0), 1);
                AddNote(events, 1, 0, 1, 69, 90, Ppq);
            });
            try
            {
                var comp = MidiFileImporter.Import(path).Composition;
                var voice = comp.ChannelMetadata.Values.Single(c => c.IsSurface);
                var key = comp.ChannelKeySignatureAt(voice.ChannelIndex, 0)!.Key!.Value;
                Assert.Equal((9, "Major"), (key.TonicPitchClass, key.Mode));
                Assert.Null(comp.RootKeySignatureAt(0));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_WithNoKeyTrack_ATrackWithNoKeyTakesTheKeyMostTracksCarry()
        {
            // No track without notes carries a key (track 0 is empty). The flute's and the
            // oboe's tracks say G major (one sharp); the horn's track says nothing, so the horn
            // takes G major.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new TextEvent("Flute", MetaEventType.SequenceTrackName, 0), 1);
                events.AddEvent(new KeySignatureEvent(1, 0, 0), 1);
                events.AddEvent(new TextEvent("Oboe", MetaEventType.SequenceTrackName, 0), 2);
                events.AddEvent(new KeySignatureEvent(1, 0, 0), 2);
                events.AddEvent(new TextEvent("Horn", MetaEventType.SequenceTrackName, 0), 3);
                AddNote(events, 1, 0, 1, 79, 90, Ppq);
                AddNote(events, 2, 0, 2, 74, 90, Ppq);
                AddNote(events, 3, 0, 3, 67, 90, Ppq);
            });
            try
            {
                var comp = MidiFileImporter.Import(path).Composition;
                var voices = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).ToList();
                Assert.Equal(new[] { "Flute", "Oboe", "Horn" }, voices.Select(v => v.Name));
                Assert.All(voices, v =>
                {
                    var key = comp.ChannelKeySignatureAt(v.ChannelIndex, 0)!.Key!.Value;
                    Assert.Equal((7, "Major"), (key.TonicPitchClass, key.Mode));
                });
                Assert.Null(comp.RootKeySignatureAt(0));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_NamesTheTonicFromTheSharpsOrFlats_SixSharpsAsFSharpMajor()
        {
            // D404: six sharps come in as F-sharp major, not G-flat major.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new KeySignatureEvent(6, 0, 0), 0);
                AddNote(events, 0, 0, 1, 66, 90, Ppq);
            });
            try
            {
                var comp = MidiFileImporter.Import(path).Composition;
                var voice = comp.ChannelMetadata.Values.Single(c => c.IsSurface);
                var key = comp.ChannelKeySignatureAt(voice.ChannelIndex, 0)!.Key!.Value;
                Assert.Equal(("F♯", "Major"), (key.TonicName, key.Mode));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_RefusesAFileWithNoNotes()
        {
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new TempoEvent(500000, 0), 0);
            });
            try
            {
                Assert.Throws<InvalidDataException>(() => MidiFileImporter.Import(path));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_NamesAVoiceFromItsTrackNameAndItsInstrumentName()
        {
            // D410 ("The name is important"): as LilyPond writes a file — the track named by
            // its staff's number, the instrument name holding the staff's MIDI sound. A track
            // with an instrument name alone takes it; one whose two names agree keeps one.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new TextEvent("two", MetaEventType.SequenceTrackName, 0), 1);
                events.AddEvent(new TextEvent("english horn", MetaEventType.TrackInstrumentName, 0), 1);
                events.AddEvent(new TextEvent("violin", MetaEventType.TrackInstrumentName, 0), 2);
                events.AddEvent(new TextEvent("Oboe", MetaEventType.SequenceTrackName, 0), 3);
                events.AddEvent(new TextEvent("oboe", MetaEventType.TrackInstrumentName, 0), 3);
                AddNote(events, 1, 0, 1, 67, 90, Ppq);
                AddNote(events, 2, 0, 2, 79, 90, Ppq);
                AddNote(events, 3, 0, 3, 74, 90, Ppq);
            });
            try
            {
                var comp = MidiFileImporter.Import(path).Composition;
                var names = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.Name);
                Assert.Equal(new[] { "two (english horn)", "violin", "Oboe" }, names);
            }
            finally { File.Delete(path); }
        }

        // ── D411 (his ruling 2026-10-26): where the file gives a staff no name of its own,
        //    the user names the voice. ──

        [Theory]
        [InlineData(null, false)]
        [InlineData("", false)]
        [InlineData("two", false)]
        [InlineData("Eleven", false)]
        [InlineData("17", false)]
        [InlineData("Track 3", false)]
        [InlineData("Instrument17", false)]
        [InlineData("untitled", false)]
        [InlineData("Clarinetto 1 in Bb", true)]
        [InlineData("Violin I", true)]
        [InlineData("Horn in A", true)]
        [InlineData("Strings", true)]
        public void NamesAStaff_TellsANameFromANumberOrAPlaceholder(string? trackName, bool expected)
            => Assert.Equal(expected, MidiFileImporter.NamesAStaff(trackName));

        [Fact]
        public void Import_ListsEachVoice_WithWhatTheFileSaysOfIt()
        {
            // Track 1: no name, the French Horn sound, notes G3 and C5. Track 2: named
            // "Violin I", the String Ensemble sound.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new PatchChangeEvent(0, 1, 60), 1);
                events.AddEvent(new TextEvent("Violin I", MetaEventType.SequenceTrackName, 0), 2);
                events.AddEvent(new PatchChangeEvent(0, 2, 48), 2);
                AddNote(events, 1, 0, 1, 55, 90, Ppq);
                AddNote(events, 1, Ppq, 1, 72, 90, Ppq);
                AddNote(events, 2, 0, 2, 76, 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                Assert.Equal(2, result.Voices.Count);

                var horn = result.Voices[0];
                Assert.False(horn.FileNamesTheStaff);
                // D411 fourth amendment: the unnamed voice is named for its sound.
                Assert.Equal(("French Horn", 1, null, null), (horn.Name, horn.MidiChannel, horn.TrackName, horn.InstrumentName));
                Assert.True(horn.NamedFromSound);
                Assert.Equal("French Horn", horn.ProgramName);
                Assert.Equal(60, horn.Program);
                Assert.Equal((2, 55, 72), (horn.NoteCount, horn.LowestPitch, horn.HighestPitch));

                var violin = result.Voices[1];
                Assert.True(violin.FileNamesTheStaff);
                Assert.False(violin.NamedFromSound);
                Assert.Equal(("Violin I", "String Ensemble 1", 48), (violin.Name, violin.ProgramName, violin.Program));
            }
            finally { File.Delete(path); }
        }

        // ── D411 fourth amendment (his order 2026-11-28, "read the sound where there's no
        //    name and use that for the name"). ──

        [Fact]
        public void Import_NamesAnUnnamedVoiceForItsSound_NumberingVoicesOfOneSound()
        {
            // As the hand-sequenced Mozart files are written: no track names, a sound on each
            // channel. Channel 2 one bassoon; channels 3 and 4 two horns; channels 5 and 6
            // two "String Ensemble 1"; channel 7 a track named only "two" with the Oboe sound;
            // channel 8 a track named "two" with the instrument name "english horn"; channel 9
            // no name and no sound; channel 10 drums.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new PatchChangeEvent(0, 2, 70), 2);
                events.AddEvent(new PatchChangeEvent(0, 3, 60), 3);
                events.AddEvent(new PatchChangeEvent(0, 4, 60), 4);
                events.AddEvent(new PatchChangeEvent(0, 5, 48), 5);
                events.AddEvent(new PatchChangeEvent(0, 6, 48), 6);
                events.AddEvent(new TextEvent("two", MetaEventType.SequenceTrackName, 0), 7);
                events.AddEvent(new PatchChangeEvent(0, 7, 68), 7);
                events.AddEvent(new TextEvent("two", MetaEventType.SequenceTrackName, 0), 8);
                events.AddEvent(new TextEvent("english horn", MetaEventType.TrackInstrumentName, 0), 8);
                events.AddEvent(new PatchChangeEvent(0, 8, 69), 8);
                for (int ch = 2; ch <= 10; ch++) AddNote(events, ch, 0, ch, 48 + ch, 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var byChannel = result.Voices.ToDictionary(v => v.MidiChannel);
                Assert.Equal("Bassoon", byChannel[2].Name);
                Assert.Equal("French Horn 1", byChannel[3].Name);
                Assert.Equal("French Horn 2", byChannel[4].Name);
                Assert.Equal("String Ensemble 1 (1)", byChannel[5].Name);
                Assert.Equal("String Ensemble 1 (2)", byChannel[6].Name);
                Assert.Equal("Oboe", byChannel[7].Name);
                Assert.Equal("two (english horn)", byChannel[8].Name);
                Assert.Equal("MIDI channel 9", byChannel[9].Name);
                Assert.Equal("Drums", byChannel[10].Name);
                Assert.All(new[] { 2, 3, 4, 5, 6, 7 }, ch => Assert.True(byChannel[ch].NamedFromSound));
                Assert.All(new[] { 8, 9, 10 }, ch => Assert.False(byChannel[ch].NamedFromSound));

                // The name is the channel's, so the clef choice reads the instrument in it.
                var comp = result.Composition;
                var bassoon = comp.GetChannelMetadata(byChannel[2].ChannelIndex)!;
                Assert.Equal("Bassoon", bassoon.Name);
                Assert.Equal("Bassoon", new Zylafaun.Services.Notation.StaffClefs(comp.Measures, bassoon.ChannelIndex, bassoon).Practice!.Family);
                var horn = comp.GetChannelMetadata(byChannel[4].ChannelIndex)!;
                Assert.Equal("Horn", new Zylafaun.Services.Notation.StaffClefs(comp.Measures, horn.ChannelIndex, horn).Practice!.Family);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void TheSoundNames_AreTheGeneralMidiStandardsOwn()
        {
            Assert.Equal(128, GeneralMidiSounds.Count);
            Assert.Equal("Acoustic Grand Piano", GeneralMidiSounds.Name(0));
            Assert.Equal("Accordion", GeneralMidiSounds.Name(21));
            Assert.Equal("Orchestral Harp", GeneralMidiSounds.Name(46));
            Assert.Equal("French Horn", GeneralMidiSounds.Name(60));
            Assert.Equal("Shakuhachi", GeneralMidiSounds.Name(77));
            Assert.Equal("Gunshot", GeneralMidiSounds.Name(127));
            Assert.Null(GeneralMidiSounds.Name(-1));
            Assert.Null(GeneralMidiSounds.Name(128));
        }

        [Fact]
        public void RenameVoice_GivesTheVoiceTheNameEntered_AndABlankNameChangesNothing()
        {
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new TextEvent("two", MetaEventType.SequenceTrackName, 0), 1);
                AddNote(events, 1, 0, 1, 67, 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var voice = Assert.Single(result.Voices);
                Assert.False(voice.FileNamesTheStaff);

                Assert.False(MidiFileImporter.RenameVoice(result.Composition, voice.ChannelIndex, "  "));
                Assert.Equal("two", result.Composition.GetChannelMetadata(voice.ChannelIndex)!.Name);

                Assert.True(MidiFileImporter.RenameVoice(result.Composition, voice.ChannelIndex, " Corni in G. "));
                Assert.Equal("Corni in G.", result.Composition.GetChannelMetadata(voice.ChannelIndex)!.Name);
            }
            finally { File.Delete(path); }
        }

        // ── D412 first amendment and D407 (his "yes", 2026-10-26): a voice carries the
        //    instrument it is written for, its name and its key; the import reads the key
        //    from the track's name for the user to approve. ──

        [Theory]
        [InlineData("Clarinetto 1 in Bb", 6, -1)]
        [InlineData("Corno 2 in Eb", 2, -1)]
        [InlineData("Corno 1 in Bb (basso)", 6, -1)]
        [InlineData("Corno 1 in Bb basso", 6, -1)]
        [InlineData("Corno in Bb alto", 6, -1)]
        [InlineData("Corno 1 in E", 2, 0)]
        [InlineData("Horn in A", 5, 0)]
        [InlineData("French Horn in F", 3, 0)]
        [InlineData("Trumpet in C", 0, 0)]
        [InlineData("Tromba 1 in D", 1, 0)]
        [InlineData("Corni in B.", 6, -1)]
        [InlineData("Horn in H", 6, 0)]
        [InlineData("Klarinette in Es", 2, -1)]
        [InlineData("Klarinette in As", 5, -1)]
        [InlineData("Trompete in Fis", 3, 1)]
        [InlineData("Clarinet in B flat", 6, -1)]
        [InlineData("Trumpet in F#", 3, 1)]
        [InlineData("Corno in Mib", 2, -1)]
        [InlineData("Clarinetto in Sib", 6, -1)]
        [InlineData("Clarinette en si bémol", 6, -1)]
        [InlineData("Cor en fa", 3, 0)]
        public void KeyFromTrackName_ReadsTheKeyTheNameStates(string trackName, int letter, int alteration)
            => Assert.Equal((letter, alteration), MidiFileImporter.KeyFromTrackName(trackName));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Violino I")]
        [InlineData("Corno 1")]
        [InlineData("Timpani in C, G")]
        [InlineData("Timpani in Eb,Bb")]
        [InlineData("two")]
        [InlineData("Strings in Default")]
        [InlineData("Played in fact")]
        public void KeyFromTrackName_ReadsNoKey_WhereTheNameStatesNone(string? trackName)
            => Assert.Null(MidiFileImporter.KeyFromTrackName(trackName));

        [Fact]
        public void Import_ListsEachVoice_WithTheKeyItsTracksNameStates()
        {
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new TextEvent("Corno 1 in Eb", MetaEventType.SequenceTrackName, 0), 1);
                events.AddEvent(new TextEvent("Violino I", MetaEventType.SequenceTrackName, 0), 2);
                AddNote(events, 1, 0, 1, 67, 90, Ppq);
                AddNote(events, 2, 0, 2, 76, 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                Assert.Equal(2, result.Voices.Count);
                Assert.Equal("E♭", result.Voices[0].KeyFromName!.KeyName);
                Assert.Null(result.Voices[1].KeyFromName);

                // Read only: the import gives no voice an instrument until the user approves it.
                Assert.All(result.Voices, v => Assert.Null(result.Composition.GetChannelMetadata(v.ChannelIndex)!.Instrument));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void SetVoiceInstrument_GivesTheVoiceItsInstrument_AndABlankNameInCTakesItAway()
        {
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new TextEvent("two", MetaEventType.SequenceTrackName, 0), 1);
                AddNote(events, 1, 0, 1, 67, 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                int channel = Assert.Single(result.Voices).ChannelIndex;
                var metadata = result.Composition.GetChannelMetadata(channel)!;

                Assert.True(MidiFileImporter.SetVoiceInstrument(result.Composition, channel, " Horn ", 4, 0));
                Assert.Equal(("Horn", "G", false), (metadata.Instrument!.Name, metadata.Instrument.KeyName, metadata.Instrument.SoundsAsWritten));
                Assert.Equal("two", metadata.Name);   // the voice's name is a separate text

                Assert.True(MidiFileImporter.SetVoiceInstrument(result.Composition, channel, null, 6, -1));
                Assert.Equal(("", "B♭"), (metadata.Instrument!.Name, metadata.Instrument.KeyName));

                Assert.True(MidiFileImporter.SetVoiceInstrument(result.Composition, channel, "  ", 0, 0));
                Assert.Null(metadata.Instrument);

                Assert.False(MidiFileImporter.SetVoiceInstrument(result.Composition, 999, "Horn", 4, 0));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void AVoicesInstrument_IsSavedAndReadBackWithThePiece()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
            var surface = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).ToList();
            Assert.True(comp.SetChannelInstrument(surface[0].ChannelIndex, new VoiceInstrument("Clarinet", 6, -1)));

            var restored = Zylafaun.Services.Serialization.CompositionMapper.FromFileDto(
                Zylafaun.Services.Serialization.CompositionMapper.ToFileDto(comp));

            var clarinet = restored.GetChannelMetadata(surface[0].ChannelIndex)!.Instrument;
            Assert.Equal(new VoiceInstrument("Clarinet", 6, -1), clarinet);
            Assert.Null(restored.GetChannelMetadata(surface[1].ChannelIndex)!.Instrument);
        }

        // ── D403 second amendment (his ruling 2026-10-26, "1b"): where a voice's own track
        //    names keys other than the file's, the voice's notes decide, and the voice is
        //    listed for the user, who may choose the other keys. ──

        /// <summary>
        /// Track 0 (no notes) says G minor; the violin's track says G minor too; the horn's
        /// track says C major — its written key — over notes at sounding pitch: G, B♭, D,
        /// B♭, G, E♭. All six lie in G minor's signature (B♭ E♭), three in C major's.
        /// </summary>
        private static string WriteHornInWrittenKeyFile() => WriteFile(events =>
        {
            events.AddTrack();
            events.AddEvent(new KeySignatureEvent(-2, 1, 0), 0);
            events.AddEvent(new TextEvent("Violin", MetaEventType.SequenceTrackName, 0), 1);
            events.AddEvent(new KeySignatureEvent(-2, 1, 0), 1);
            events.AddEvent(new TextEvent("Horn in G", MetaEventType.SequenceTrackName, 0), 2);
            events.AddEvent(new KeySignatureEvent(0, 0, 0), 2);
            int[] horn = { 67, 70, 74, 70, 67, 63 };
            for (int i = 0; i < horn.Length; i++)
            {
                AddNote(events, 1, i * Ppq, 1, 79, 90, Ppq);
                AddNote(events, 2, i * Ppq, 2, horn[i], 90, Ppq);
            }
        });

        private static int KeyMarkersIn(Composition comp, int channel) =>
            comp.Measures.Sum(m => m.GetChannelBar(channel)?.Events.OfType<ZyKeySignature>().Count() ?? 0);

        [Fact]
        public void Import_AVoiceWhoseNotesFitTheFilesKeysBetter_TakesThem_AndIsListed()
        {
            string path = WriteHornInWrittenKeyFile();
            try
            {
                var result = MidiFileImporter.Import(path);
                var comp = result.Composition;
                var voices = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).ToList();
                Assert.Equal(new[] { "Violin", "Horn in G" }, voices.Select(v => v.Name));

                var hornKey = comp.ChannelKeySignatureAt(voices[1].ChannelIndex, 0)!.Key!.Value;
                Assert.Equal(("G", "Minor"), (hornKey.TonicName, hornKey.Mode));      // the file's key, not C major
                Assert.Equal(1, KeyMarkersIn(comp, voices[1].ChannelIndex));

                var choice = Assert.Single(result.KeyChoices);                         // the violin agrees with the file
                Assert.Equal("Horn in G", choice.VoiceName);
                Assert.Equal(voices[1].ChannelIndex, choice.ChannelIndex);
                Assert.True(choice.FileKeysApplied);
                Assert.Equal((6, 3, 6), (choice.NoteCount, choice.NotesFittingTrackKeys, choice.NotesFittingFileKeys));
                Assert.Equal("C Major", MidiFileImporter.DescribeKeys(comp, choice.TrackKeys));
                Assert.Equal("G Minor", MidiFileImporter.DescribeKeys(comp, choice.FileKeys));
                Assert.Contains("1 given the file's keys, 0 kept their own", result.Summary);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void ApplyKeyChoice_GivesTheVoiceItsTracksKeys_InPlaceOfTheFiles()
        {
            // The user, knowing better, chooses the horn track's own key.
            string path = WriteHornInWrittenKeyFile();
            try
            {
                var result = MidiFileImporter.Import(path);
                var comp = result.Composition;
                var choice = Assert.Single(result.KeyChoices);

                int placed = MidiFileImporter.ApplyKeyChoice(comp, choice, useFileKeys: false);

                Assert.Equal(1, placed);
                Assert.Equal(1, KeyMarkersIn(comp, choice.ChannelIndex));             // the file's marker removed
                var key = comp.ChannelKeySignatureAt(choice.ChannelIndex, 0)!.Key!.Value;
                Assert.Equal(("C", "Major"), (key.TonicName, key.Mode));

                MidiFileImporter.ApplyKeyChoice(comp, choice, useFileKeys: true);       // and back again
                key = comp.ChannelKeySignatureAt(choice.ChannelIndex, 0)!.Key!.Value;
                Assert.Equal(("G", "Minor"), (key.TonicName, key.Mode));
                Assert.Equal(1, KeyMarkersIn(comp, choice.ChannelIndex));
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_AVoiceWhoseNotesFitItsTracksKeys_KeepsThem_AndIsListed()
        {
            // The file says C major; the oboe's track says D major over D, F♯, A, C♯ —
            // four notes fitting D major, two (D, A) fitting C major. It keeps D major.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new KeySignatureEvent(0, 0, 0), 0);
                events.AddEvent(new TextEvent("Oboe", MetaEventType.SequenceTrackName, 0), 1);
                events.AddEvent(new KeySignatureEvent(2, 0, 0), 1);
                int[] oboe = { 74, 78, 81, 73 };
                for (int i = 0; i < oboe.Length; i++) AddNote(events, 1, i * Ppq, 1, oboe[i], 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var voice = result.Composition.ChannelMetadata.Values.Single(c => c.IsSurface);
                var key = result.Composition.ChannelKeySignatureAt(voice.ChannelIndex, 0)!.Key!.Value;
                Assert.Equal(("D", "Major"), (key.TonicName, key.Mode));

                var choice = Assert.Single(result.KeyChoices);
                Assert.False(choice.FileKeysApplied);
                Assert.Equal((4, 4, 2), (choice.NoteCount, choice.NotesFittingTrackKeys, choice.NotesFittingFileKeys));
                Assert.Contains("0 given the file's keys, 1 kept their own", result.Summary);
            }
            finally { File.Delete(path); }
        }

        [Fact]
        public void Import_AVoiceWhoseNotesFitBothReadingsEqually_TakesTheFilesKeys()
        {
            // As the horns in G of Mozart's Symphony No. 25: the file says G minor, the horn's
            // track C major, and the horn plays only G, D, A and C, which lie in both
            // signatures. The notes cannot tell, so the voice takes the file's key, and is listed.
            string path = WriteFile(events =>
            {
                events.AddTrack();
                events.AddEvent(new KeySignatureEvent(-2, 1, 0), 0);
                events.AddEvent(new TextEvent("Horn in G", MetaEventType.SequenceTrackName, 0), 1);
                events.AddEvent(new KeySignatureEvent(0, 0, 0), 1);
                int[] horn = { 67, 74, 69, 72 };
                for (int i = 0; i < horn.Length; i++) AddNote(events, 1, i * Ppq, 1, horn[i], 90, Ppq);
            });
            try
            {
                var result = MidiFileImporter.Import(path);
                var voice = result.Composition.ChannelMetadata.Values.Single(c => c.IsSurface);
                var key = result.Composition.ChannelKeySignatureAt(voice.ChannelIndex, 0)!.Key!.Value;
                Assert.Equal(("G", "Minor"), (key.TonicName, key.Mode));

                var choice = Assert.Single(result.KeyChoices);
                Assert.True(choice.FileKeysApplied);
                Assert.Equal((4, 4, 4), (choice.NoteCount, choice.NotesFittingTrackKeys, choice.NotesFittingFileKeys));
            }
            finally { File.Delete(path); }
        }
    }
}
