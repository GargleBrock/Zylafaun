using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The D219 channel correspondence: which source channel's material lands on
    /// which destination channel when a drag on the piano roll's note area carries
    /// events onto the channels picked on the Velocity / Aftertouch lane. Pure
    /// arithmetic over two lists of channel indices — no WPF, no composition.
    /// </summary>
    public class ChannelTransferTests
    {
        [Fact]
        public void NoDestinations_ProducesNoMappingAndNoRefusal()
        {
            var mapping = ChannelTransfer.MapChannels(
                new[] { 0, 1 }, new int[0], out string? refusal);

            Assert.Null(mapping);
            Assert.Null(refusal);
        }

        [Fact]
        public void NoSources_ProducesNoMappingAndNoRefusal()
        {
            var mapping = ChannelTransfer.MapChannels(
                new int[0], new[] { 3 }, out string? refusal);

            Assert.Null(mapping);
            Assert.Null(refusal);
        }

        [Fact]
        public void EqualCounts_PairOffInAscendingChannelOrder()
        {
            // Given out of order, to prove the pairing is by index and not by the
            // order the caller happened to collect them in.
            var mapping = ChannelTransfer.MapChannels(
                new[] { 4, 1 }, new[] { 7, 2 }, out string? refusal);

            Assert.Null(refusal);
            Assert.NotNull(mapping);
            Assert.Equal(new[] { 2 }, mapping!.SourceToDestinations[1]);
            Assert.Equal(new[] { 7 }, mapping.SourceToDestinations[4]);
        }

        [Fact]
        public void OneSourceManyDestinations_WritesThatSourceToEveryDestination()
        {
            var mapping = ChannelTransfer.MapChannels(
                new[] { 2 }, new[] { 5, 3, 9 }, out string? refusal);

            Assert.Null(refusal);
            Assert.NotNull(mapping);
            Assert.Equal(new[] { 3, 5, 9 }, mapping!.SourceToDestinations[2]);
        }

        [Fact]
        public void ManySourcesOneDestination_MergesThemAllOntoIt()
        {
            var mapping = ChannelTransfer.MapChannels(
                new[] { 0, 1, 2 }, new[] { 6 }, out string? refusal);

            Assert.Null(refusal);
            Assert.NotNull(mapping);
            Assert.All(new[] { 0, 1, 2 },
                s => Assert.Equal(new[] { 6 }, mapping!.SourceToDestinations[s]));
            Assert.Equal(new[] { 6 }, mapping!.Destinations);
        }

        [Fact]
        public void UnequalCountsBothAboveOne_RefusesAndNamesBothCounts()
        {
            var mapping = ChannelTransfer.MapChannels(
                new[] { 0, 1, 2 }, new[] { 5, 6 }, out string? refusal);

            Assert.Null(mapping);
            Assert.NotNull(refusal);
            Assert.Contains("3 channels", refusal);
            Assert.Contains("2 destination channels", refusal);
        }

        [Fact]
        public void DuplicateEntriesAreCollapsedBeforePairing()
        {
            // A caller may hand the same channel twice — several selected events on
            // one channel, or a destination list built from repeated picks.
            var mapping = ChannelTransfer.MapChannels(
                new[] { 1, 1, 3 }, new[] { 8, 8, 9 }, out string? refusal);

            Assert.Null(refusal);
            Assert.NotNull(mapping);
            Assert.Equal(2, mapping!.SourceToDestinations.Count);
            Assert.Equal(new[] { 8 }, mapping.SourceToDestinations[1]);
            Assert.Equal(new[] { 9 }, mapping.SourceToDestinations[3]);
        }

        [Fact]
        public void MappingEachChannelToItselfIsIdentity()
        {
            var mapping = ChannelTransfer.MapChannels(
                new[] { 0, 2 }, new[] { 0, 2 }, out _);

            Assert.NotNull(mapping);
            Assert.True(mapping!.IsIdentity);
        }

        [Fact]
        public void MappingThatCrossesChannelsIsNotIdentity()
        {
            var mapping = ChannelTransfer.MapChannels(
                new[] { 0, 2 }, new[] { 1, 3 }, out _);

            Assert.NotNull(mapping);
            Assert.False(mapping!.IsIdentity);
        }

        [Fact]
        public void DestinationsAreDistinctAndAscending()
        {
            var mapping = ChannelTransfer.MapChannels(
                new[] { 4, 0 }, new[] { 9, 1 }, out _);

            Assert.NotNull(mapping);
            Assert.Equal(new[] { 1, 9 }, mapping!.Destinations);
        }
    }
}
