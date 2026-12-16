using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests
{
    /// <summary>
    /// His order 2026-10-13: the channel created for a new asset is initialized with
    /// rests filling all its measures, and a note placed in it leaves no hole — there
    /// must be an event filling every duration.
    /// </summary>
    public class WorkspaceRestFillTests
    {
        private const ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        private static ulong Covered(InputWorkspace ws, int channel)
            => (ulong)ws.Measures
                .SelectMany(m => m.GetChannelBar(channel).Events)
                .Sum(e => (long)(e.MetricChronons ?? 0UL));

        [Fact]
        public void FillChannelWithRests_PutsOneWholeBarRestInEveryMeasure()
        {
            var ws = new InputWorkspace(measureCount: 8);
            ws.FillChannelWithRests(ws.DefaultChannel);

            foreach (var measure in ws.Measures)
            {
                var only = Assert.Single(measure.GetChannelBar(0).Events);
                var rest = Assert.IsType<ZyRest>(only);
                Assert.Equal(measure.Duration, rest.MetricChronons);
                Assert.Equal(measure.StartTime, rest.AbsoluteStartTime);
            }
            Assert.Empty(ws.Measures[0].GetChannelBar(1).Events);
        }

        [Fact]
        public void NotePlacedInsideARestBar_LeavesRestBeforeAndAfterIt()
        {
            var ws = new InputWorkspace(measureCount: 2);
            ws.FillChannelWithRests(0);

            // A quarter note on the second beat of the second measure.
            var note = ws.AddNote(W + Q, 60, new MetricLength(4));
            Assert.NotNull(note);

            var events = ws.Measures[1].GetChannelBar(0).Events.OrderBy(e => e.StartTime).ToList();
            Assert.Equal(3, events.Count);
            Assert.IsType<ZyRest>(events[0]);
            Assert.Equal(Q, events[0].MetricChronons);
            Assert.Same(note, events[1]);
            Assert.IsType<ZyRest>(events[2]);
            Assert.Equal(Q * 2, events[2].StartTime);
            Assert.Equal(Q * 2, events[2].MetricChronons);
            Assert.Equal(W + Q * 2, events[2].AbsoluteStartTime);

            Assert.Equal(ws.TotalDurationChronons, Covered(ws, 0));
        }

        [Fact]
        public void AppendedMeasure_IsFilledWithARest()
        {
            var ws = new InputWorkspace(measureCount: 1);
            ws.FillChannelWithRests(0);

            var added = ws.AppendMeasure();

            var rest = Assert.IsType<ZyRest>(Assert.Single(added.GetChannelBar(0).Events));
            Assert.Equal(added.Duration, rest.MetricChronons);
        }
    }
}
