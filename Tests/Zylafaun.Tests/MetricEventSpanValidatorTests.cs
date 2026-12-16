using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Editing;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D143's check: no metric event may be longer than the measure holding
    /// it. Run at the piano roll's door so every producer is covered without any of
    /// them being trusted.
    /// </summary>
    public class MetricEventSpanValidatorTests
    {
        private static Composition NewComposition() =>
            new(surfaceChannelCount: 2, initialMeasureCount: 4);

        private static int Ch(Composition composition) =>
            composition.Measures[0].ChannelBars
                .Select((bar, index) => (bar, index))
                .First(x => x.bar != null).index;

        /// <summary>Places an event with a bar-local offset and a stored length.</summary>
        private static T Place<T>(Composition composition, T evt, ulong barOffset, ulong duration)
            where T : ChannelEvent
        {
            var measure = composition.Measures[0];
            evt.Channel = Ch(composition);
            evt.StartTime = barOffset;
            evt.AbsoluteStartTime = measure.StartTime + barOffset;
            evt.MetricChronons = duration;
            evt.MeasureNumber = measure.MeasureNumber;
            measure.GetChannelBar(Ch(composition))!.AddEventDirect(evt);
            return evt;
        }

        [Fact]
        public void SoundMaterial_ReportsNothing()
        {
            var composition = NewComposition();
            ulong bar = composition.Measures[0].Duration;
            Place(composition, new ZyNote { MidiNoteNum = 60 }, 0, bar);          // fills the bar exactly
            Place(composition, new ZyNote { MidiNoteNum = 62 }, 0, bar / 2);      // half of it

            Assert.Empty(MetricEventSpanValidator.Find(composition.Measures));
        }

        [Fact]
        public void AMetricEventLongerThanItsBar_IsNoOffence()
        {
            // D112: an a-metric note runs over the bar line untied and uncut, and bar
            // lines on those channels are visual markers only.
            var composition = NewComposition();
            ulong bar = composition.Measures[0].Duration;
            Place(composition, new ZyAMNote { MidiNoteNum = 60 }, 0, bar * 2);

            Assert.Empty(MetricEventSpanValidator.Find(composition.Measures));
        }

        [Fact]
        public void MetricEventPastTheBarEnd_IsFoundWithItsPlaceAndOverrun()
        {
            var composition = NewComposition();
            ulong bar = composition.Measures[0].Duration;
            Place(composition, new ZyNote { MidiNoteNum = 60 }, 0, bar * 2); // a breve stored whole

            var found = Assert.Single(MetricEventSpanValidator.Find(composition.Measures));
            Assert.Equal(Ch(composition), found.Channel);
            Assert.Equal(composition.Measures[0].MeasureNumber, found.MeasureNumber);
            Assert.Equal(nameof(ZyNote), found.EventKind);
            Assert.Equal(bar, found.Overrun); // exactly one measure past the line
        }

        [Fact]
        public void AnEventStartingLateAndSpillingOver_IsFound()
        {
            var composition = NewComposition();
            ulong bar = composition.Measures[0].Duration;
            Place(composition, new ZyNote { MidiNoteNum = 60 }, bar / 2, bar);

            var found = Assert.Single(MetricEventSpanValidator.Find(composition.Measures));
            Assert.Equal(bar / 2, found.Overrun);
        }

        [Fact]
        public void RestsAndArtifactsAreHeldToTheSameRule()
        {
            var composition = NewComposition();
            ulong bar = composition.Measures[0].Duration;
            Place(composition, new ZyRest(), 0, bar * 2);

            Assert.Single(MetricEventSpanValidator.Find(composition.Measures));
        }

        [Fact]
        public void AChannelDeclaredAmetric_IsSkippedWhole()
        {
            var composition = NewComposition();
            ulong bar = composition.Measures[0].Duration;
            int channel = Ch(composition);
            Place(composition, new ZyNote { MidiNoteNum = 60 }, 0, bar * 2);

            Assert.Empty(MetricEventSpanValidator.Find(
                composition.Measures, isAmetricChannel: c => c == channel));
        }

        [Fact]
        public void ATiedPairSplitAtTheBarLine_IsSound()
        {
            // What D143 requires instead of the two-measure event: one bar-local
            // event per measure, tied.
            var composition = NewComposition();
            ulong bar = composition.Measures[0].Duration;

            var head = new ZyNote { MidiNoteNum = 60 };
            Place(composition, head, 0, bar);

            var tail = new ZyNote { MidiNoteNum = 60, Channel = Ch(composition) };
            var second = composition.Measures[1];
            tail.StartTime = 0;
            tail.AbsoluteStartTime = second.StartTime;
            tail.MetricChronons = bar;
            tail.MeasureNumber = second.MeasureNumber;
            second.GetChannelBar(Ch(composition))!.AddEventDirect(tail);

            Assert.Empty(MetricEventSpanValidator.Find(composition.Measures));
        }

        [Fact]
        public void FindHandlesNoMaterialAtAll()
        {
            Assert.Empty(MetricEventSpanValidator.Find(null));
        }
    }
}
