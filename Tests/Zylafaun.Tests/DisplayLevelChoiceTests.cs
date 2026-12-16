using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The displayed-level rule (his order 2026-08-22): when a meter is chosen, the accent
    /// strip shows down to the LOWEST level that leaves between 6 and 12 events in a bar.
    /// Raising the level culls the lesser beats, so the count falls as the level rises.
    /// </summary>
    public class DisplayLevelChoiceTests
    {
        private static int EventsAt(int[] barLevels, int level) =>
            barLevels.Count(value => value >= level);

        [Theory]
        [InlineData(2, 4)]
        [InlineData(3, 4)]
        [InlineData(4, 4)]
        [InlineData(6, 8)]
        [InlineData(9, 8)]
        [InlineData(12, 8)]
        [InlineData(5, 4)]
        [InlineData(7, 8)]
        public void TheChosenLevelLeavesBetweenSixAndTwelveEventsInABar(int numerator, int denominator)
        {
            int[] bar = MetricAccentMap.BarLevels(numerator, denominator, countsPerBeat: 4);
            int chosen = MetricAccentMap.ChooseDisplayLevel(bar);
            int events = EventsAt(bar, chosen);

            Assert.InRange(events,
                MetricAccentMap.MinEventsPerBarShown,
                MetricAccentMap.MaxEventsPerBarShown);
        }

        [Theory]
        [InlineData(2, 4)]
        [InlineData(3, 4)]
        [InlineData(4, 4)]
        [InlineData(6, 8)]
        [InlineData(9, 8)]
        [InlineData(12, 8)]
        [InlineData(5, 4)]
        [InlineData(7, 8)]
        public void NoLowerLevelAlsoFitsTheRange(int numerator, int denominator)
        {
            int[] bar = MetricAccentMap.BarLevels(numerator, denominator, countsPerBeat: 4);
            int chosen = MetricAccentMap.ChooseDisplayLevel(bar);

            for (int lower = 1; lower < chosen; lower++)
            {
                int events = EventsAt(bar, lower);
                Assert.False(
                    events >= MetricAccentMap.MinEventsPerBarShown
                    && events <= MetricAccentMap.MaxEventsPerBarShown,
                    $"level {lower} also fits ({events} events) and is lower than the chosen {chosen}");
            }
        }

        [Fact]
        public void RaisingTheLevelNeverAddsEvents()
        {
            int[] bar = MetricAccentMap.BarLevels(4, 4, countsPerBeat: 4);
            for (int level = 2; level <= 8; level++)
                Assert.True(EventsAt(bar, level) <= EventsAt(bar, level - 1));
        }

        [Fact]
        public void AnEmptyMapChoosesNothing()
        {
            Assert.Equal(0, MetricAccentMap.ChooseDisplayLevel(System.Array.Empty<int>()));
        }

        [Fact]
        public void WithNoLevelInsideTheRangeTheNearestIsTaken_PreferringTheBusierReading()
        {
            // A map that steps straight from 16 events to 4: nothing lands inside 6..12.
            // Level 1 is 4 events over the ceiling; level 2 is 2 events under the floor, so
            // level 2 is nearer and is what the fallback takes.
            var stepped = Enumerable.Repeat(1, 12).Concat(Enumerable.Repeat(5, 4)).ToArray();
            int chosen = MetricAccentMap.ChooseDisplayLevel(stepped);

            Assert.Equal(2, chosen);
            Assert.Equal(4, EventsAt(stepped, chosen));
        }
    }
}
