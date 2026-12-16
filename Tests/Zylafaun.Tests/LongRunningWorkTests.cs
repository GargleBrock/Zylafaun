using System;
using System.Linq;
using Xunit;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// The list of long processes behind the indicator (ruling D430): a process is on the
    /// list from Begin until its entry is disposed, and the indicator's time reads as
    /// written. The list is shared by the whole program, so each test looks only for the
    /// entries it began itself.
    /// </summary>
    public class LongRunningWorkTests
    {
        [Fact]
        public void A_process_is_listed_from_begin_until_dispose()
        {
            string name = "Test process " + Guid.NewGuid();
            var entry = LongRunningWork.Begin(name);
            Assert.Contains(LongRunningWork.Running, p => p.Name == name);

            entry.Dispose();
            Assert.DoesNotContain(LongRunningWork.Running, p => p.Name == name);
        }

        [Fact]
        public void A_second_dispose_does_nothing()
        {
            string name = "Test process " + Guid.NewGuid();
            int changes = 0;
            void Count() => changes++;
            var entry = LongRunningWork.Begin(name);
            LongRunningWork.Changed += Count;
            try
            {
                entry.Dispose();
                entry.Dispose();
            }
            finally
            {
                LongRunningWork.Changed -= Count;
            }
            Assert.True(changes >= 1);
            Assert.DoesNotContain(LongRunningWork.Running, p => p.Name == name);
        }

        [Fact]
        public void Processes_are_listed_earliest_begun_first()
        {
            string first = "First " + Guid.NewGuid(), second = "Second " + Guid.NewGuid();
            using var a = LongRunningWork.Begin(first);
            using var b = LongRunningWork.Begin(second);
            var names = LongRunningWork.Running.Select(p => p.Name).ToList();
            Assert.True(names.IndexOf(first) < names.IndexOf(second));
        }

        [Fact]
        public void A_process_needs_a_name()
        {
            Assert.Throws<ArgumentException>(() => LongRunningWork.Begin(" "));
        }

        [Theory]
        [InlineData(0.4, "0 s")]
        [InlineData(12.9, "12 s")]
        [InlineData(59.9, "59 s")]
        [InlineData(60, "1 min 00 s")]
        [InlineData(185, "3 min 05 s")]
        public void Running_time_reads_in_seconds_then_minutes(double seconds, string expected)
        {
            Assert.Equal(expected, LongRunningWorkIndicator.FormatElapsed(TimeSpan.FromSeconds(seconds)));
        }
    }
}
