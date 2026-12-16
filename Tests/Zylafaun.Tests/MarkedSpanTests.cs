using Xunit;
using Zylafaun.Models.Spans;

namespace Zylafaun.Tests
{
    /// <summary>
    /// Ruling D480 (his order 2026-11-09): the edit span (the ActiveSpan until the fourth amendment), "the singular current marked span
    /// in the piano roll", reachable from any method, set end by end in either order.
    /// </summary>
    public class MarkedSpanTests
    {
        [Fact]
        public void The_edit_span_is_one_object_reachable_by_name()
        {
            Assert.Same(MarkedSpans.EditSpan, MarkedSpans.EditSpan);
            Assert.Same(MarkedSpans.EditSpan, MarkedSpans.Named(MarkedSpans.EditSpanName));
            Assert.Equal("EditSpan", MarkedSpans.EditSpan.Name);
            Assert.Contains(MarkedSpans.EditSpan, MarkedSpans.All);
        }

        /// <summary>
        /// His report 2026-11-12: "Control-Z doesn't work on the span adjustments/settings."
        /// An undo record holds the ends and the channels; putting it back restores both and
        /// announces the change, so the lane redraws.
        /// </summary>
        [Fact]
        public void A_captured_state_puts_back_the_ends_and_the_channels()
        {
            var span = new MarkedSpan("test");
            span.Set(100, 400);
            span.ToggleChannel(2);
            span.ToggleChannel(4);
            var before = span.Capture();

            span.Clear();
            span.SetStart(250);
            Assert.False(span.Capture().SameAs(before));

            int changes = 0;
            span.Changed += (_, __) => changes++;
            span.Restore(before);
            Assert.Equal(1, changes);
            Assert.Equal(100UL, span.Start);
            Assert.Equal(400UL, span.End);
            Assert.Equal(new[] { 2, 4 }, span.Channels);
            Assert.True(span.Capture().SameAs(before));

            span.Restore(new MarkedSpan.State(null, null, null));
            Assert.False(span.HasStart || span.HasEnd);
            Assert.True(span.AppliesToAllChannels);
        }

        [Fact]
        public void A_span_is_set_end_by_end_in_either_order_and_announces_each_change()
        {
            var span = new MarkedSpan("test");
            int changes = 0;
            span.Changed += (_, __) => changes++;

            Assert.False(span.HasStart);
            Assert.False(span.IsSet);
            Assert.Equal(0UL, span.Length);

            span.SetStart(4000);
            Assert.True(span.HasStart);
            Assert.False(span.IsSet);   // one end only
            Assert.Equal(1, changes);

            span.SetEnd(1000);          // given before the start: the two keep time order
            Assert.True(span.IsSet);
            Assert.Equal(1000UL, span.Start);
            Assert.Equal(4000UL, span.End);
            Assert.Equal(3000UL, span.Length);
            Assert.Equal(2, changes);

            Assert.True(span.Contains(1000));
            Assert.True(span.Contains(3999));
            Assert.False(span.Contains(4000));   // the end is exclusive
            Assert.False(span.Contains(999));
            Assert.True(span.Overlaps(0, 1001));
            Assert.False(span.Overlaps(4000, 5000));

            span.Set(9000, 2000);
            Assert.Equal(2000UL, span.Start);
            Assert.Equal(9000UL, span.End);
            Assert.Equal(3, changes);

            span.Clear();
            Assert.False(span.HasStart);
            Assert.False(span.IsSet);
            Assert.Equal(4, changes);
            span.Clear();               // nothing stood: nothing announced
            Assert.Equal(4, changes);
        }

        [Fact]
        public void Two_ends_at_the_same_place_make_no_span()
        {
            var span = new MarkedSpan("test");
            span.Set(500, 500);
            Assert.True(span.HasStart);
            Assert.True(span.HasEnd);
            Assert.False(span.IsSet);
            Assert.False(span.Contains(500));
        }

        /// <summary>D480 second amendment (2026-11-10): the cursor lane's Apply agent submenu
        /// lists every agent that can be applied to the span; today the counterpoint agent
        /// alone.</summary>
        [Fact]
        public void The_apply_agent_submenu_lists_the_counterpoint_agent_alone()
        {
            Assert.Equal(new[] { SpanAgent.Counterpoint }, SpanAgents.All);
            Assert.Equal("Counterpoint agent", SpanAgents.MenuName(SpanAgent.Counterpoint));
        }

        /// <summary>
        /// D480 fourth amendment (his order 2026-11-11): the span applies to every channel by
        /// default; channels may be chosen, one alone first, then added and taken away; taking
        /// away the last, or All channels, returns it to every channel; a clear does too.
        /// </summary>
        [Fact]
        public void The_span_applies_to_every_channel_until_channels_are_chosen()
        {
            var span = new MarkedSpan("channels");
            int changes = 0;
            span.Changed += (_, __) => changes++;
            span.Set(1000, 5000);
            changes = 0;

            Assert.True(span.AppliesToAllChannels);
            Assert.Empty(span.Channels);
            Assert.True(span.AppliesTo(1) && span.AppliesTo(7));

            span.ToggleChannel(3);                       // from every channel: channel 3 alone
            Assert.False(span.AppliesToAllChannels);
            Assert.Equal(new[] { 3 }, span.Channels);
            Assert.True(span.AppliesTo(3));
            Assert.False(span.AppliesTo(1));

            span.ToggleChannel(1);                       // added
            Assert.Equal(new[] { 1, 3 }, span.Channels);
            span.ToggleChannel(3);                       // taken away
            Assert.Equal(new[] { 1 }, span.Channels);
            span.ToggleChannel(1);                       // the last taken away: every channel again
            Assert.True(span.AppliesToAllChannels);
            Assert.Equal(4, changes);

            span.SetChannels(new[] { 4, 2, 4 });
            Assert.Equal(new[] { 2, 4 }, span.Channels);
            span.SetChannels(new[] { 2, 4 });            // the same choice: nothing announced
            Assert.Equal(5, changes);
            span.SetChannels(null);
            Assert.True(span.AppliesToAllChannels);

            span.SetChannels(new[] { 2 });
            span.Clear();                                // a cleared span is on every channel again
            Assert.True(span.AppliesToAllChannels);
            Assert.False(span.IsSet);

            var named = new MarkedSpan("t");
            named.Set(0, 10);
            named.SetChannels(new[] { 2, 5 });
            Assert.Equal("t [0, 10) channels 2, 5", named.ToString());
        }
    }
}
