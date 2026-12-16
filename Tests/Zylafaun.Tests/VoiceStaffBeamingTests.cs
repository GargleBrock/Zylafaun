using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests
{
    /// <summary>
    /// D499 (his order 2026-11-13): the Assets window's melody preview beams its eighths and
    /// shorter values, one group per beat (a dotted beat in compound meter); a rest, a beat's
    /// end or a note alone breaks the beaming. The preview's own control, built as the preview
    /// builds its measures.
    /// </summary>
    public class VoiceStaffBeamingTests
    {
        private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        private const ulong E = Q / 2;

        private static Measure Bar(int beats, int unit, params ChannelEvent[] events)
        {
            var measure = new Measure(1, 1, beats, unit);
            measure.StartTime = 0;
            measure.Duration = ChrononTime.CHRONONS_PER_WHOLE_NOTE / (ulong)unit * (ulong)beats;
            var bar = new ChannelBar_Voice(0, 1);
            foreach (var e in events) bar.AddEvent(e);
            measure.SetChannelBar(0, bar);
            return measure;
        }

        private static ZyNote Eighth(ulong at, int midi = 67)
            => new() { MidiNoteNum = midi, StartTime = at, MetricChronons = E, MetricLength = new MetricLength(8) };

        private static ZyNote Quarter(ulong at, int midi = 67)
            => new() { MidiNoteNum = midi, StartTime = at, MetricChronons = Q, MetricLength = new MetricLength(4) };

        private static IReadOnlyList<IReadOnlyList<ulong>> Groups(Measure m, bool beam = true)
        {
            IReadOnlyList<IReadOnlyList<ulong>>? groups = null;
            Exception? fault = null;
            var t = new Thread(() =>
            {
                try
                {
                    var staff = new VoiceStaffControl { BeamNotes = beam };
                    staff.SetSource(new List<Measure> { m }, 0);
                    groups = staff.BeamedGroupStarts.Select(g => (IReadOnlyList<ulong>)g.ToList()).ToList();
                }
                catch (Exception ex) { fault = ex; }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            t.Join();
            if (fault != null) throw fault;
            return groups!;
        }

        [Fact]
        public void Eight_eighths_in_four_four_are_beamed_in_pairs_one_per_beat()
        {
            var m = Bar(4, 4, Enumerable.Range(0, 8).Select(i => (ChannelEvent)Eighth((ulong)i * E)).ToArray());
            var groups = Groups(m);
            Assert.Equal(4, groups.Count);
            Assert.All(groups, g => Assert.Equal(2, g.Count));
            Assert.Equal(new[] { 2 * Q, 2 * Q + E }, groups[2]);
        }

        [Fact]
        public void Six_eighths_in_six_eight_are_beamed_in_threes()
        {
            var m = Bar(6, 8, Enumerable.Range(0, 6).Select(i => (ChannelEvent)Eighth((ulong)i * E)).ToArray());
            var groups = Groups(m);
            Assert.Equal(2, groups.Count);
            Assert.All(groups, g => Assert.Equal(3, g.Count));
        }

        [Fact]
        public void A_rest_or_a_lone_eighth_is_not_beamed()
        {
            // Beat 1: eighth + eighth rest; beat 2: two eighths; beats 3-4: two quarters.
            var m = Bar(4, 4,
                Eighth(0), new ZyRest(E, E, 0),
                Eighth(Q), Eighth(Q + E),
                Quarter(2 * Q), Quarter(3 * Q));
            var groups = Groups(m);
            Assert.Equal(new[] { Q, Q + E }, Assert.Single(groups));
        }

        [Fact]
        public void Without_the_switch_nothing_is_beamed()
        {
            var m = Bar(4, 4, Enumerable.Range(0, 8).Select(i => (ChannelEvent)Eighth((ulong)i * E)).ToArray());
            Assert.Empty(Groups(m, beam: false));
        }
    }
}
