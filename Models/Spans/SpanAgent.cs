using System.Collections.Generic;

namespace Zylafaun.Models.Spans
{
    /// <summary>
    /// An agent that can be applied to a marked span — ruling D480 second amendment (his
    /// order 2026-11-10): the cursor lane's right-click menu has "Apply agent, and it should
    /// have a submenu listing all the agents that can be applied to the span. At this point,
    /// that is only the counterpoint agent." A new agent that works over a span is added
    /// here, with its name in <see cref="SpanAgents.MenuName"/>, and the submenu lists it.
    /// </summary>
    public enum SpanAgent
    {
        /// <summary>The counterpoint agent the Counterpoint Agent Studio holds (C126 step 4,
        /// Apply to Span).</summary>
        Counterpoint,
    }

    /// <summary>The agents that can be applied to a span, in the submenu's order.</summary>
    public static class SpanAgents
    {
        public static IReadOnlyList<SpanAgent> All { get; } = new[] { SpanAgent.Counterpoint };

        /// <summary>The agent's name in the Apply agent submenu.</summary>
        public static string MenuName(SpanAgent agent) => agent switch
        {
            SpanAgent.Counterpoint => "Counterpoint agent",
            _ => agent.ToString(),
        };
    }
}
