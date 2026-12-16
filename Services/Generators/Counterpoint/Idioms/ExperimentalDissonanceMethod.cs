using System;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The experimental dissonance method — a container awaiting its definition.
    //
    // A third method a style can name, alongside the SimpleLookup and the
    // GrammarParser. Its PURPOSE and ACTIONS are to be described later; until
    // then it is a placeholder that looks the interval up in the style's
    // interval table as the SimpleLookup does, and adds no rules of its own. It
    // appears in the style refinement drawer labeled "Experimental" and, not
    // being the GrammarParser, leaves the treatment sliders grayed, exactly as
    // the SimpleLookup does.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// A placeholder dissonance method, selectable in the agent configuration UI
    /// as "Experimental". Its purpose and actions are not yet specified; for now
    /// it looks the interval up in the style's interval table and licenses
    /// nothing beyond it.
    /// </summary>
    public sealed class ExperimentalDissonanceMethod : IDissonanceMethod
    {
        public const string Id = "experimental";

        public ExperimentalDissonanceMethod(IntervalTable table) =>
            Table = table ?? throw new ArgumentNullException(nameof(table));

        /// <summary>The style's interval table this method looks intervals up in.</summary>
        public IntervalTable Table { get; }

        public string MethodId => Id;
        public string Name => "Experimental";

        public ConsonanceClass Classify(in CandidateContext context) =>
            Table.Classify(Math.Abs(context.CandidatePitch - context.CfPitch));
    }
}
