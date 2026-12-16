using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Midi;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His order of 2026-12-15. D141 sixth amendment: an event is set by the user when the
    /// user made it, changed it and kept the change, or marked it with "Mark as Set by User";
    /// undo takes the mark back; nothing read from a MIDI file is the user's; a chord's copy
    /// (what undo puts back) keeps its origin and mark. D584: "Empty the Channel" with
    /// "Fill with Rests" or "Fill with Artifacts".
    /// </summary>
    public class SetByUserAndEmptyChannelTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static Composition NewComposition() => new(surfaceChannelCount: 2, initialMeasureCount: 3);

        private static int[] VoiceChannels(Composition c) =>
            c.Measures[0].ChannelBars
                .Select((bar, index) => (bar, index))
                .Where(x => x.bar is ChannelBar_Voice)
                .Select(x => x.index)
                .ToArray();

        private static T Put<T>(Composition c, int channel, int measureIndex, ulong offset, T evt) where T : ChannelEvent
        {
            var measure = c.Measures[measureIndex];
            evt.Channel = channel;
            evt.StartTime = offset;
            evt.AbsoluteStartTime = measure.StartTime + offset;
            evt.MeasureNumber = measure.MeasureNumber;
            measure.GetChannelBar(channel)!.AddEventDirect(evt);
            return evt;
        }

        private static ZyNote Generated(int midi) =>
            new() { MidiNoteNum = midi, MetricChronons = Q, SourceKind = EventSourceKind.Generated };

        private static List<ChannelEvent> On(Composition c, int channel) =>
            c.Measures.SelectMany(m => m.GetChannelBar(channel)?.Events ?? Enumerable.Empty<ChannelEvent>()).ToList();

        // ── D141 sixth amendment: the mark ───────────────────────────────────

        [Fact]
        public void The_mark_is_given_only_to_what_is_not_yet_set_by_the_user_and_an_artifact_takes_none()
        {
            var made = Generated(60);
            var own = new ZyNote { MidiNoteNum = 62, MetricChronons = Q };   // made by the user
            var nobodys = new ZyArtifact(0UL, Q, 0);
            var imported = new ZyRest(0UL, Q, 0, EventSourceKind.Imported);

            Assert.False(UserSetMark.IsSetByUser(made));
            Assert.True(UserSetMark.IsSetByUser(own));
            Assert.False(UserSetMark.CanBeMarked(nobodys));

            int marked = UserSetMark.Mark(new ChannelEvent[] { made, own, nobodys, imported, made });

            Assert.Equal(2, marked);
            Assert.True(made.AlteredByUser);
            Assert.True(imported.AlteredByUser);
            Assert.False(own.AlteredByUser);      // already the user's: nothing to add
            Assert.False(nobodys.AlteredByUser);
        }

        [Fact]
        public void A_chord_takes_the_mark_with_its_tones()
        {
            var chord = new ZyChord { MetricChronons = Q, SourceKind = EventSourceKind.Generated };
            chord.AddNote(Generated(60));
            chord.AddNote(Generated(64));

            Assert.Equal(1, UserSetMark.Mark(new ChannelEvent[] { chord }));
            Assert.True(chord.AlteredByUser);
            Assert.All(chord.Notes, t => Assert.True(t.AlteredByUser));
        }

        [Fact]
        public void Undo_takes_the_mark_back()
        {
            var c = NewComposition();
            int ch = VoiceChannels(c)[0];
            Put(c, ch, 0, 0, Generated(60));
            var before = ChannelEditSnapshot.Capture(c.Measures, new[] { ch });

            UserSetMark.Mark(On(c, ch));
            Assert.Contains(On(c, ch), e => e is ZyNote { AlteredByUser: true });

            before.RestoreInto(c.Measures);
            var note = Assert.Single(On(c, ch).OfType<ZyNote>());
            Assert.False(UserSetMark.IsSetByUser(note));
        }

        [Fact]
        public void A_chord_put_back_by_undo_keeps_who_made_it_and_its_mark()
        {
            var c = NewComposition();
            int ch = VoiceChannels(c)[0];
            var generated = new ZyChord { MetricChronons = Q, SourceKind = EventSourceKind.Generated };
            generated.AddNote(Generated(60));
            generated.AddNote(Generated(67));
            Put(c, ch, 0, 0, generated);
            var marked = new ZyChord { MetricChronons = Q, SourceKind = EventSourceKind.Generated, AlteredByUser = true };
            marked.AddNote(Generated(62));
            marked.AddNote(Generated(65));
            Put(c, ch, 1, 0, marked);

            var snapshot = ChannelEditSnapshot.Capture(c.Measures, new[] { ch });
            foreach (var m in c.Measures) m.GetChannelBar(ch)!.ClearEvents();
            snapshot.RestoreInto(c.Measures);

            var chords = On(c, ch).OfType<ZyChord>().OrderBy(x => x.AbsoluteStartTime).ToList();
            Assert.Equal(2, chords.Count);
            Assert.Equal(EventSourceKind.Generated, chords[0].SourceKind);
            Assert.False(UserSetMark.IsSetByUser(chords[0]));
            Assert.True(chords[1].AlteredByUser);
        }

        [Fact]
        public void An_ametric_rest_keeps_its_mark_in_a_copy()
        {
            var rest = new ZyAMRest(0UL, Q, 0) { SourceKind = EventSourceKind.Generated, AlteredByUser = true };
            var copy = (ZyAMRest)rest.Clone();
            Assert.True(copy.AlteredByUser);
            Assert.Equal(EventSourceKind.Generated, copy.SourceKind);
        }

        [Fact]
        public void Nothing_read_from_a_MIDI_file_is_set_by_the_user()
        {
            var notes = new List<MidiExporter.ExportNote>
            {
                new(74, 90, 1, 0, Q), new(76, 90, 1, 2 * Q, Q),   // a gap between, which becomes a rest
            };
            var layout = new MidiExporter.ExportLayout(
                "Solo",
                new[] { new MidiExporter.ExportMeter(0, 4, 4) },
                Array.Empty<MidiExporter.ExportKey>(),
                new[] { new MidiExporter.ExportVoice(1, "Flute", Array.Empty<MidiExporter.ExportKey>()) });
            string path = Path.Combine(Path.GetTempPath(), $"zylafaun-setbyuser-{Guid.NewGuid():n}.mid");
            try
            {
                MidiExporter.Export(path, notes, 100, 100, layout);
                var comp = MidiFileImporter.Import(path).Composition;
                var written = comp.Measures
                    .SelectMany(m => m.ChannelBars.OfType<ChannelBar_Voice>())
                    .SelectMany(b => b.Events)
                    .Where(e => e is ZyNote or ZyRest)
                    .ToList();
                Assert.Contains(written, e => e is ZyNote);
                Assert.Contains(written, e => e is ZyRest);
                Assert.All(written, e => Assert.Equal(EventSourceKind.Imported, e.SourceKind));
                Assert.All(written, e => Assert.False(UserSetMark.IsSetByUser(e)));
            }
            finally { File.Delete(path); }
        }

        // ── D584: Empty the Channel ──────────────────────────────────────────

        private static (Composition C, int Ch, int Other) Filled()
        {
            var c = NewComposition();
            var chs = VoiceChannels(c);
            int ch = chs[0], other = chs[1];
            Put(c, ch, 0, 0, Generated(60));
            Put(c, ch, 0, Q, new ZyRest(0UL, Q, ch));
            Put(c, ch, 1, 0, new ZyArtifact(0UL, Q, ch));
            var chord = new ZyChord { MetricChronons = Q };
            chord.AddNote(new ZyNote { MidiNoteNum = 60, MetricChronons = Q });
            chord.AddNote(new ZyNote { MidiNoteNum = 64, MetricChronons = Q });
            Put(c, ch, 2, 0, chord);
            Put(c, ch, 0, 0, new ZySlur { MetricChronons = 2 * Q });
            MarkerPlacement.PlaceMarker(c.Measures, 0, new ZyKeySignature(new KeySignature(2, "Major")), ch);
            Put(c, other, 0, 0, Generated(72));
            return (c, ch, other);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Emptying_leaves_one_fill_a_bar_long_in_each_bar_and_keeps_the_key_signature(bool rests)
        {
            var (c, ch, other) = Filled();
            var counted = ChannelEmptying.Count(c.Measures, ch);

            var taken = ChannelEmptying.Empty(c.Measures, ch, rests, c);

            Assert.Equal(counted, taken);
            // The new composition filled its empty time with artifacts; the one put in is among them.
            Assert.Equal((1, 1, 1, 1), (taken.Notes, taken.Chords, taken.Rests, taken.Marks));
            Assert.True(taken.Artifacts >= 1);
            foreach (var m in c.Measures)
            {
                var timed = m.GetChannelBar(ch)!.Events.Where(e => e is not ChronLine).ToList();
                var fill = Assert.Single(timed);
                Assert.IsType(rests ? typeof(ZyRest) : typeof(ZyArtifact), fill);
                Assert.Equal(m.Duration, fill.MetricChronons);
                Assert.Equal(m.StartTime, fill.AbsoluteStartTime);
            }
            Assert.Contains(On(c, ch), e => e is ZyKeySignature);
            Assert.DoesNotContain(On(c, ch), e => e is ZySlur);
            Assert.Contains(On(c, other), e => e is ZyNote { MidiNoteNum: 72 });
        }

        [Fact]
        public void Undo_brings_an_emptied_channel_back()
        {
            var (c, ch, _) = Filled();
            var before = ChannelEditSnapshot.Capture(c.Measures, new[] { ch });
            string reading = before.Reading();

            ChannelEmptying.Empty(c.Measures, ch, fillWithRests: true, c);
            Assert.NotEqual(reading, ChannelEditSnapshot.Capture(c.Measures, new[] { ch }).Reading());

            before.RestoreInto(c.Measures);
            Assert.Equal(reading, ChannelEditSnapshot.Capture(c.Measures, new[] { ch }).Reading());
        }

        [Fact]
        public void The_question_names_what_the_channel_holds()
        {
            Assert.Equal("nothing", ChannelEmptying.Describe(default));
            Assert.Equal("1 note", ChannelEmptying.Describe(new ChannelEmptying.Contents(1, 0, 0, 0, 0)));
            Assert.Equal("12 notes, 3 rests and 1 artifact",
                ChannelEmptying.Describe(new ChannelEmptying.Contents(12, 0, 3, 1, 0)));
        }

        // ── D141 seventh amendment: filler rests are not set by the user ─────
        // His answer 2026-12-15: "yes, filler rests should not be set by user."

        [Fact]
        public void The_rests_Empty_the_Channel_writes_are_not_set_by_the_user()
        {
            var (c, ch, _) = Filled();
            ChannelEmptying.Empty(c.Measures, ch, fillWithRests: true, c);
            var fills = On(c, ch).OfType<ZyRest>().ToList();
            Assert.Equal(c.Measures.Count, fills.Count);
            Assert.All(fills, r => Assert.False(UserSetMark.IsSetByUser(r)));
            Assert.All(fills, r => Assert.Equal(EventSourceKind.Generated, r.SourceKind));
        }

        [Fact]
        public void The_rest_a_longer_meter_adds_is_not_set_by_the_user()
        {
            var c = NewComposition();
            int ch = VoiceChannels(c)[0];
            Put(c, ch, 1, 0, new ZyNote { MidiNoteNum = 60, MetricChronons = 4 * Q });

            c.ChangeMeter(2, new TimeSignature(5, 4), throughNextChange: false);

            var added = c.Measures[1].GetChannelBar(ch)!.Events.OfType<ZyRest>().ToList();
            var rest = Assert.Single(added);
            Assert.Equal(Q, rest.MetricChronons);
            Assert.False(UserSetMark.IsSetByUser(rest));
        }

        [Fact]
        public void The_rests_the_end_tidy_writes_are_not_set_by_the_user()
        {
            var c = NewComposition();
            int ch = VoiceChannels(c)[0];
            Put(c, ch, 0, 0, new ZyNote { MidiNoteNum = 60, MetricChronons = Q });

            CompositionEndTidy.Apply(c, keepTrailingBars: true);

            var rests = On(c, ch).OfType<ZyRest>().Where(r => r.SourceKind != EventSourceKind.Artifact).ToList();
            Assert.NotEmpty(rests);
            Assert.All(rests, r => Assert.False(UserSetMark.IsSetByUser(r)));
        }
    }
}
