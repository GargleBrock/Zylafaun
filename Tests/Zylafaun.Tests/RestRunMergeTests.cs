using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D497 (his order 2026-11-13): runs of rests, and runs of artifacts, are rewritten in the
    /// longest values that fit the bar lines; and D475 second amendment: a key's chromatic
    /// spelling (flats or sharps for a pitch outside the key), kept by its marker and saved.
    /// One bar of 4/4 on one channel.
    /// </summary>
    public class RestRunMergeTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = Q / 2;
        private const int Ch = 1;

        private static (Composition Composition, Measure Bar) EmptyBar()
        {
            var composition = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            var measure = composition.Measures[0];
            measure.GetChannelBar(Ch)!.ClearEvents();
            return (composition, measure);
        }

        private static void Put(Measure m, ChannelEvent e) => m.GetChannelBar(Ch)!.AddEventDirect(e);

        private static (string Kind, ulong Start, ulong Length)[] Timed(Measure m)
            => m.GetChannelBar(Ch)!.Events
                .Where(e => e is ZyRest or ZyArtifact or ZyNote)
                .OrderBy(e => e.StartTime)
                .Select(e => (e.GetType().Name, e.StartTime, e.MetricChronons ?? 0UL))
                .ToArray();

        private static ZyNote Note(ulong at, ulong length) => new() { MidiNoteNum = 60, Channel = Ch, StartTime = at, MetricChronons = length };

        [Fact]
        public void Two_quarter_rests_on_beats_three_and_four_become_one_half_rest()
        {
            var (_, bar) = EmptyBar();
            Put(bar, Note(0, 2 * Q));
            var first = new ZyRest(2 * Q, Q, Ch);
            Put(bar, first);
            Put(bar, new ZyRest(3 * Q, Q, Ch));

            var made = RestRunMerge.TidyBar(bar, Ch);

            Assert.Equal(new[] { ("ZyNote", 0UL, 2 * Q), ("ZyRest", 2 * Q, 2 * Q) }, Timed(bar));
            Assert.Same(first, made.Single());   // the run's first rest is kept, lengthened
            Assert.Equal(2, first.MetricLength!.BaseNote);   // written as a half
        }

        [Fact]
        public void Quarter_rests_on_beats_two_and_three_become_a_half_rest_since_a_plain_value_may_start_anywhere()
        {
            var (_, bar) = EmptyBar();
            Put(bar, Note(0, Q));
            Put(bar, new ZyRest(Q, Q, Ch));
            Put(bar, new ZyRest(2 * Q, Q, Ch));
            Put(bar, Note(3 * Q, Q));

            RestRunMerge.TidyBar(bar, Ch);

            Assert.Equal(new[] { ("ZyNote", 0UL, Q), ("ZyRest", Q, 2 * Q), ("ZyNote", 3 * Q, Q) }, Timed(bar));
        }

        [Fact]
        public void Five_eighths_of_rest_from_the_off_beat_eighth_are_an_eighth_then_a_half()
        {
            var (_, bar) = EmptyBar();
            Put(bar, Note(0, 3 * E));
            Put(bar, new ZyRest(3 * E, 5 * E, Ch));

            RestRunMerge.TidyBar(bar, Ch);

            Assert.Equal(new[] { ("ZyNote", 0UL, 3 * E), ("ZyRest", 3 * E, E), ("ZyRest", 4 * E, 4 * E) }, Timed(bar));
        }

        [Fact]
        public void Rests_already_in_the_longest_values_are_left_untouched()
        {
            var (_, bar) = EmptyBar();
            Put(bar, Note(0, Q));
            var rest = new ZyRest(Q, Q, Ch);
            Put(bar, rest);
            Put(bar, Note(2 * Q, 2 * Q));

            Assert.Empty(RestRunMerge.TidyBar(bar, Ch));
            Assert.Same(rest, bar.GetChannelBar(Ch)!.Events.OfType<ZyRest>().Single());
        }

        [Fact]
        public void A_rest_of_five_eighths_from_the_bar_line_is_written_as_a_half_and_an_eighth()
        {
            var (_, bar) = EmptyBar();
            Put(bar, new ZyRest(0, 5 * E, Ch));
            Put(bar, Note(5 * E, 3 * E));

            RestRunMerge.TidyBar(bar, Ch);

            Assert.Equal(new[] { ("ZyRest", 0UL, 2 * Q), ("ZyRest", 2 * Q, E), ("ZyNote", 5 * E, 3 * E) }, Timed(bar));
        }

        [Fact]
        public void Adjacent_artifacts_merge_and_a_rest_never_joins_an_artifact()
        {
            var (_, bar) = EmptyBar();
            Put(bar, new ZyArtifact(0, E, Ch));
            Put(bar, new ZyArtifact(E, E, Ch));
            Put(bar, new ZyRest(Q, Q, Ch));
            Put(bar, Note(2 * Q, 2 * Q));

            RestRunMerge.TidyBar(bar, Ch);

            Assert.Equal(new[] { ("ZyArtifact", 0UL, Q), ("ZyRest", Q, Q), ("ZyNote", 2 * Q, 2 * Q) }, Timed(bar));
        }

        [Fact]
        public void A_key_marker_between_two_rests_keeps_them_apart()
        {
            var (_, bar) = EmptyBar();
            Put(bar, Note(0, 2 * Q));
            Put(bar, new ZyRest(2 * Q, Q, Ch));
            Put(bar, new ZyKeySignature(new KeySignature(7, "Major"), 3 * Q, Ch));
            Put(bar, new ZyRest(3 * Q, Q, Ch));

            Assert.Empty(RestRunMerge.TidyBar(bar, Ch));
            Assert.Equal(3, Timed(bar).Length);
        }

        [Fact]
        public void A_whole_bar_of_quarter_rests_becomes_a_whole_rest()
        {
            var (_, bar) = EmptyBar();
            for (int i = 0; i < 4; i++) Put(bar, new ZyRest((ulong)i * Q, Q, Ch));

            RestRunMerge.TidyBar(bar, Ch);

            Assert.Equal(new[] { ("ZyRest", 0UL, 4 * Q) }, Timed(bar));
        }

        // ---------------------------------------------------------------- D475 second amendment

        [Fact]
        public void A_key_preferring_sharps_writes_a_black_key_outside_it_as_a_sharp()
        {
            var flats = new ZyKeySignature(new KeySignature(0, "Major"));
            var sharps = new ZyKeySignature(new KeySignature(0, "Major")) { ChromaticSpelling = ChromaticSpelling.Sharps };

            // C sharp / D flat, the note naming no spelling of its own.
            Assert.Equal(1, StaffLetterMap.ForMarker(flats).Place(61, Accidental.Natural).Letter);    // D flat
            Assert.Equal(0, StaffLetterMap.ForMarker(sharps).Place(61, Accidental.Natural).Letter);   // C sharp
            // A note spelled flat keeps its flat under a key preferring sharps.
            Assert.Equal(1, StaffLetterMap.ForMarker(sharps).Place(61, Accidental.Flat).Letter);
            // A pitch in the key is not touched.
            Assert.Equal(2, StaffLetterMap.ForMarker(sharps).Place(64, Accidental.Natural).Letter);
        }

        [Fact]
        public void A_key_markers_chromatic_spelling_is_saved_and_read_back()
        {
            var (composition, bar) = EmptyBar();
            Put(bar, new ZyKeySignature(new KeySignature(0, "Major"), 0, Ch) { ChromaticSpelling = ChromaticSpelling.Sharps });
            Put(bar, new ZyRest(0, 4 * Q, Ch));

            string folder = Path.Combine(Path.GetTempPath(), "ZylafaunSpelling_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string path = Path.Combine(folder, "Spelling.zycomp");
                CompositionFileService.Save(composition, path, storeDerivedAnnotations: false);
                var (loaded, _) = CompositionFileService.Load(path);
                var marker = loaded.Measures[0].GetChannelBar(Ch)!.Events.OfType<ZyKeySignature>().Single();
                Assert.Equal(ChromaticSpelling.Sharps, marker.ChromaticSpelling);
            }
            finally
            {
                try { Directory.Delete(folder, recursive: true); } catch { }
            }
        }
    }
}
