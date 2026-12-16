using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D265 (2026-08-29): a channel has no empty spaces. Every chronon of a
    /// surface channel is occupied by an event that can be drawn in the score and the
    /// piano roll, and where nothing else has been written yet that event is an
    /// artifact. So a surface channel bar is filled with a whole-measure artifact at
    /// the moment it is created — when the channel is created, when a measure is added
    /// or inserted, and when a file is loaded.
    ///
    /// This is the creation-time half of D107 (2026-08-06), which says the same thing
    /// about the spans an EDIT vacates.
    /// </summary>
    public class ChannelBarArtifactFillTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static int FirstSurfaceChannel(Composition comp) =>
            comp.ChannelMetadata.Values.Where(c => c.IsSurface)
                .OrderBy(c => c.ChannelIndex).First().ChannelIndex;

        /// <summary>
        /// Asserts that the bar's events tile [0, barDuration) end to end with no hole
        /// and no overlap — the literal reading of "a channel has no empty spaces".
        /// </summary>
        private static void AssertBarIsFullyOccupied(ChannelBar bar, ulong barDuration)
        {
            ulong cursor = 0;
            foreach (var evt in bar.Events.OrderBy(e => e.StartTime))
            {
                Assert.Equal(cursor, evt.StartTime);
                cursor += evt.MetricChronons!.Value;
            }
            Assert.Equal(barDuration, cursor);
        }

        [Fact]
        public void ANewCompositionsSurfaceBarsEachHoldOneWholeMeasureArtifact()
        {
            var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: 2);

            var surfaceChannels = comp.ChannelMetadata.Values.Where(c => c.IsSurface).ToList();
            Assert.Equal(3, surfaceChannels.Count);

            foreach (var measure in comp.Measures)
            {
                foreach (var channel in surfaceChannels)
                {
                    var bar = measure.GetChannelBar(channel.ChannelIndex)!;
                    var artifact = Assert.Single(bar.Events.OfType<ZyArtifact>());
                    Assert.Equal(0UL, artifact.StartTime);
                    Assert.Equal(measure.Duration, artifact.MetricChronons);
                    AssertBarIsFullyOccupied(bar, measure.Duration);
                }
            }
        }

        [Fact]
        public void ANotePlacedInAFreshBarLeavesArtifactOnEitherSideOfItself()
        {
            // This is what he reported on 2026-08-29: a note created in a new channel
            // "would land in a note lane where I placed it, unattached, with nothing
            // around it". The bar's standing artifact is carved by the note, so the
            // note arrives with the rest of the bar still occupied.
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            int ch = FirstSurfaceChannel(comp);
            var measure = comp.GetMeasure(1)!;
            var bar = measure.GetChannelBar(ch)!;

            bar.AddEvent(new ZyNote(Q, Q, 60, 80, ch, EventSourceKind.User), comp);

            AssertBarIsFullyOccupied(bar, measure.Duration);
            Assert.Single(bar.Events.OfType<ZyNote>());
            Assert.Equal(2, bar.Events.OfType<ZyArtifact>().Count());
        }

        [Fact]
        public void AnAddedMeasureBringsItsOwnArtifacts()
        {
            var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);

            var added = comp.AddMeasure();

            foreach (var channel in comp.ChannelMetadata.Values.Where(c => c.IsSurface))
            {
                var bar = added.GetChannelBar(channel.ChannelIndex)!;
                Assert.Single(bar.Events.OfType<ZyArtifact>());
                AssertBarIsFullyOccupied(bar, added.Duration);
            }
        }

        [Fact]
        public void AChannelCreatedAfterTheMeasuresFillsEveryOneOfThem()
        {
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 3);

            int added = comp.CreateSurfaceChannel("Second voice", scoreOrder: 1);

            foreach (var measure in comp.Measures)
            {
                var bar = measure.GetChannelBar(added)!;
                Assert.Single(bar.Events.OfType<ZyArtifact>());
                AssertBarIsFullyOccupied(bar, measure.Duration);
            }
        }

        [Fact]
        public void TheAnnotationChannelsBarsAreLeftEmpty()
        {
            // An annotation bar holds durationless ChronLine markers and has no time to
            // fill; it also refuses anything that is not a marker.
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);

            int annotation = comp.EnsureAnnotationChannel();

            foreach (var measure in comp.Measures)
                Assert.Empty(measure.GetChannelBar(annotation)!.Events);
        }

        [Fact]
        public void AnArtifactSurvivesTheFileRoundTripAsAnArtifact()
        {
            // Before this was written an artifact left under the DTO's default "ZyNote"
            // discriminator and came back as a phantom note at middle C.
            var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 1);
            int ch = FirstSurfaceChannel(comp);
            var measure = comp.GetMeasure(1)!;
            measure.GetChannelBar(ch)!.AddEvent(new ZyNote(Q, Q, 67, 80, ch, EventSourceKind.User), comp);

            var restored = CompositionMapper.FromFileDto(CompositionMapper.ToFileDto(comp));

            var restoredBar = restored.GetMeasure(1)!.GetChannelBar(ch)!;
            Assert.Single(restoredBar.Events.OfType<ZyNote>());
            Assert.Equal(2, restoredBar.Events.OfType<ZyArtifact>().Count());
            AssertBarIsFullyOccupied(restoredBar, restored.GetMeasure(1)!.Duration);
        }
    }
}
