using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D440 third amendment (his order 2026-11-05): "The measure where the notes end should
    /// be tidied up, although any complete composition must end at a bar line. Whether or not
    /// such trailing bars are preserved should be a checkbox in settings."
    ///
    /// Four bars of 4/4, two voices; the music ends in bar 2:
    ///   voice 1: | C4 half, D4 half | E4 quarter, artifact quarter, (nothing) | | |
    ///   voice 2: | G3 whole         | G3 half, rest quarter, (nothing)         | | |
    /// </summary>
    public class CompositionEndTidyTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const int V1 = 1, V2 = 2;

        private static Composition Piece(out ZyRest voice2Rest)
        {
            var composition = new Composition(surfaceChannelCount: 2, initialMeasureCount: 4);
            var measures = composition.Measures.ToList();
            void Put(int ch, ulong at, int midi, int denominator)
                => NotePlacement.PlaceNote(measures, composition.ChannelCount, at, midi, new MetricLength(denominator), 100, ch);

            Put(V1, 0, 60, 2);
            Put(V1, 2 * Q, 62, 2);
            Put(V1, W, 64, 4);
            measures[1].GetChannelBar(V1)!.AddEvent(new ZyArtifact(Q, Q, V1), composition);

            Put(V2, 0, 55, 1);
            Put(V2, W, 55, 2);
            voice2Rest = new ZyRest(2 * Q, Q, V2);
            measures[1].GetChannelBar(V2)!.AddEvent(voice2Rest, composition);
            return composition;
        }

        private static (ulong Start, ulong Length)[] RestsAndArtifacts(Composition c, int bar, int ch)
            => c.Measures[bar - 1].GetChannelBar(ch)!.Events
                .Where(e => e is ZyRest or ZyArtifact)
                .Select(e => (e.StartTime, e.MetricChronons ?? 0UL))
                .ToArray();

        [Fact]
        public void The_last_bar_is_rest_filled_on_every_voice_and_the_empty_bars_after_it_go()
        {
            var c = Piece(out var voice2Rest);

            var outcome = CompositionEndTidy.Apply(c, keepTrailingBars: false);

            Assert.Equal(2, outcome.LastBar);
            Assert.Equal(2, outcome.BarsRemoved);
            Assert.Null(outcome.KeptBecause);
            Assert.Equal(2, c.Measures.Count);

            // Voice 1: the artifact and the empty half after it are one rest, beat 2 to the bar line.
            Assert.Equal(new[] { (Q, 3 * Q) }, RestsAndArtifacts(c, 2, V1));
            Assert.DoesNotContain(c.Measures[1].GetChannelBar(V1)!.Events, e => e is ZyArtifact);
            // Voice 2: the rest he wrote is kept and reaches on to the bar line.
            Assert.Equal(new[] { (2 * Q, 2 * Q) }, RestsAndArtifacts(c, 2, V2));
            Assert.Same(voice2Rest, c.Measures[1].GetChannelBar(V2)!.Events.OfType<ZyRest>().Single());
        }

        [Fact]
        public void With_the_check_box_set_the_bars_after_stay_and_the_last_bar_is_still_tidied()
        {
            var c = Piece(out _);

            var outcome = CompositionEndTidy.Apply(c, keepTrailingBars: true);

            Assert.Equal(0, outcome.BarsRemoved);
            Assert.Equal(4, c.Measures.Count);
            Assert.Equal(new[] { (Q, 3 * Q) }, RestsAndArtifacts(c, 2, V1));
            Assert.Equal(new[] { (2 * Q, 2 * Q) }, RestsAndArtifacts(c, 2, V2));
        }

        [Fact]
        public void A_bar_after_the_music_holding_a_marker_is_kept_with_the_bars_before_it()
        {
            var c = Piece(out _);
            Assert.NotNull(c.PlaceRootMarker(3 * W, new ZyTempoChange(60)));

            var outcome = CompositionEndTidy.Apply(c, keepTrailingBars: false);

            Assert.Equal(0, outcome.BarsRemoved);
            Assert.Equal(4, c.Measures.Count);
            Assert.Equal("bar 4 holds a tempo change", outcome.KeptBecause);
        }

        [Fact]
        public void A_piece_ending_at_a_bar_line_takes_no_rest_and_still_loses_the_empty_bars()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 3);
            NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, 0, 60, new MetricLength(1), 100, V1);

            var outcome = CompositionEndTidy.Apply(c, keepTrailingBars: false);

            Assert.Equal(1, outcome.LastBar);
            Assert.Equal(0, outcome.RestsWritten);
            Assert.Equal(2, outcome.BarsRemoved);
            Assert.Single(c.Measures);
        }

        [Fact]
        public void A_voice_with_no_note_anywhere_is_not_given_a_rest()
        {
            var c = new Composition(surfaceChannelCount: 2, initialMeasureCount: 2);
            NotePlacement.PlaceNote(c.Measures.ToList(), c.ChannelCount, 0, 60, new MetricLength(2), 100, V1);
            var voice2Before = c.Measures[0].GetChannelBar(V2)!.Events.ToList();

            CompositionEndTidy.Apply(c, keepTrailingBars: false);

            Assert.Equal(new[] { (2 * Q, 2 * Q) }, RestsAndArtifacts(c, 1, V1));
            Assert.Equal(voice2Before, c.Measures[0].GetChannelBar(V2)!.Events.ToList());
        }

        [Fact]
        public void A_composition_with_no_note_is_left_alone()
        {
            var c = new Composition(surfaceChannelCount: 1, initialMeasureCount: 3);

            var outcome = CompositionEndTidy.Apply(c, keepTrailingBars: false);

            Assert.False(outcome.ChangedAnything);
            Assert.Equal(3, c.Measures.Count);
        }
    }
}
