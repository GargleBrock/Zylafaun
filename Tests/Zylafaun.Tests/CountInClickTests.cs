using System.Diagnostics;
using Xunit;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The click that runs while a take waits for its first note (ruling D336), and
    /// the click's loudness steps (ruling D337).
    /// </summary>
    public class CountInClickTests
    {
        private static long Ms(double ms) => (long)(ms * Stopwatch.Frequency / 1000.0);

        [Fact]
        public void ANoteJustBehindAClickIsMatchedToThatClick()
        {
            long first = 1_000_000;
            long instant = CountInClick.NearestInstant(first, 500, 0, first + Ms(1000 + 40));
            Assert.InRange(instant - (first + Ms(1000)), -2, 2);
        }

        [Fact]
        public void ANoteJustAheadOfAClickIsMatchedToTheClickStillToCome()
        {
            long first = 1_000_000;
            long instant = CountInClick.NearestInstant(first, 500, 0, first + Ms(1500 - 60));
            Assert.InRange(instant - (first + Ms(1500)), -2, 2);
        }

        [Fact]
        public void ANoteBeforeTheFirstClickIsMatchedToTheFirst()
        {
            long first = 1_000_000;
            Assert.Equal(first, CountInClick.NearestInstant(first, 500, 0, first - Ms(200)));
        }

        [Fact]
        public void WithTheCursorInsideABeatTheInstantsStandThatFarAfterEachClick()
        {
            long first = 1_000_000;
            long instant = CountInClick.NearestInstant(first, 500, 125, first + Ms(600));
            Assert.InRange(instant - (first + Ms(625)), -2, 2);
        }

        [Fact]
        public void TheWaitingClickSoundsAtOnceAndStopsWhenTold()
        {
            int clicks = 0;
            var countIn = new CountInClick(40, _ => System.Threading.Interlocked.Increment(ref clicks));
            countIn.Start();
            System.Threading.Thread.Sleep(150);
            countIn.Stop();
            System.Threading.Thread.Sleep(60);
            int atStop = System.Threading.Volatile.Read(ref clicks);
            System.Threading.Thread.Sleep(120);
            Assert.InRange(atStop, 2, 6);
            Assert.Equal(atStop, System.Threading.Volatile.Read(ref clicks));
        }

        [Fact]
        public void NoClickSoundsAfterTheInstantTheTakeTakesOverAt()
        {
            int clicks = 0;
            var countIn = new CountInClick(50, _ => System.Threading.Interlocked.Increment(ref clicks));
            countIn.Start();
            countIn.EndAfter(countIn.FirstClickTimestamp + Ms(60));   // clicks at 0 and 50 ms only
            System.Threading.Thread.Sleep(250);
            Assert.Equal(2, System.Threading.Volatile.Read(ref clicks));
        }

        [Fact]
        public void TheLoudnessStepsRunFromSilentThroughTheBuiltLevelToTwiceIt()
        {
            Assert.Equal(0f, MetronomeClickSampleProvider.LevelOfStep(0));
            Assert.Equal(1f, MetronomeClickSampleProvider.LevelOfStep(MetronomeClickSampleProvider.DefaultLevelStep));
            Assert.Equal(2f, MetronomeClickSampleProvider.LevelOfStep(MetronomeClickSampleProvider.LevelSteps));
            Assert.Equal(2f, MetronomeClickSampleProvider.LevelOfStep(99));
            Assert.Equal(0f, MetronomeClickSampleProvider.LevelOfStep(-3));
        }
    }
}
