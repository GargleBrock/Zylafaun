using System;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    public class AMetricChannelTests
    {
        [Fact]
        public void AmetricBar_AcceptsAmetricEventsOnly()
        {
            var bar = new ChannelBar_AMetricVoice(channelIndex: 0, measureNumber: 1);

            bar.AddEvent(new ZyAMNote(startTime: 0, duration: 10, pitch: 62), null);
            bar.AddEvent(new ZyAMRest(startTime: 10, duration: 5), null);
            bar.AddEvent(new ZyAMArtifact("label", startTime: 15, duration: 2), null);

            Assert.Equal(3, bar.EventCount);
            Assert.Throws<ArgumentException>(() => bar.AddEvent(new ZyNote(), null));
        }

        [Fact]
        public void AmetricBar_PreservesChrononStartTimes()
        {
            var bar = new ChannelBar_AMetricVoice(0, 1);

            var a = new ZyAMNote(startTime: 100, duration: 10, pitch: 60);
            var b = new ZyAMNote(startTime: 50, duration: 10, pitch: 61);

            bar.AddEvent(a, null);
            bar.AddEvent(b, null);

            Assert.Equal(50UL, bar.Events[0].StartTime);
            Assert.Equal(100UL, bar.Events[1].StartTime);
        }

        [Fact]
        public void AmetricEvents_AreChrononAdjacentWhenGeneratedThatWay()
        {
            var bar = new ChannelBar_AMetricVoice(channelIndex: 0, measureNumber: 1);

            var n1 = new ZyAMNote(startTime: 0, duration: 7, pitch: 60);
            var r1 = new ZyAMRest(startTime: 7, duration: 3);
            var n2 = new ZyAMNote(startTime: 10, duration: 5, pitch: 62);

            bar.AddEvent(n1, null);
            bar.AddEvent(r1, null);
            bar.AddEvent(n2, null);

            Assert.Equal(n1.EndTime, r1.StartTime);
            Assert.Equal(r1.EndTime, n2.StartTime);
        }
    }
}
