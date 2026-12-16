using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // The dissonance method: a swappable module of the style agent.
    //
    // A style names WHICH method it uses to tell consonance from dissonance, and
    // WHICH interval table that method reads (ruling C149 and its amendments,
    // 2026-11-20). There are two methods and a placeholder:
    //
    //   SimpleLookup   looks the interval up in the style's table, and no more.
    //   GrammarParser  reads the same table, and works out which device a
    //                  dissonance is (a suspension, a passing or neighbour tone,
    //                  a cambiata, an anticipation); where no device fits, the
    //                  dissonance is unlicensed.
    //   Experimental   a container awaiting its definition.
    //
    // The method receives the FULL candidate context, not only the bare
    // interval, deliberately: SimpleLookup ignores everything but the
    // simultaneous pair, while GrammarParser makes a dissonance's legality
    // depend on voice leading (approach and departure, metric position), and
    // the seam must not have to change between them.
    //
    // One name everywhere (his rule, 2026-11-20): the name a method has in the
    // code is the name it has on screen and the name a saved file holds. Files
    // saved before the ruling held other names; this code does not read them
    // (Services/Serialization/OlderSavedNames tells him so and rewrites them
    // at his word).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// One method of telling the consonance or dissonance of a candidate vertical
    /// sonority. Named by the style-agent configuration (see
    /// <see cref="DissonanceMethods"/>).
    /// </summary>
    public interface IDissonanceMethod
    {
        /// <summary>The name a style, an agent or a saved file gives the method.</summary>
        string MethodId { get; }

        /// <summary>The name shown in the style refinement drawer.</summary>
        string Name { get; }

        /// <summary>The class of the vertical sonority the candidate forms against
        /// the given voice, in full context.</summary>
        ConsonanceClass Classify(in CandidateContext context);
    }

    /// <summary>
    /// The SimpleLookup: the interval alone decides, looked up in the style's
    /// interval table at the instant it sounds. Context beyond the simultaneous
    /// pair is deliberately ignored. With the Renaissance table this is the strict
    /// two-voice species table.
    /// </summary>
    public sealed class SimpleLookup : IDissonanceMethod
    {
        public const string Id = "simple-lookup";

        public SimpleLookup(IntervalTable table) =>
            Table = table ?? throw new ArgumentNullException(nameof(table));

        /// <summary>The style's interval table this method looks intervals up in.</summary>
        public IntervalTable Table { get; }

        public string MethodId => Id;
        public string Name => "SimpleLookup";

        public ConsonanceClass Classify(in CandidateContext context) =>
            Table.Classify(Math.Abs(context.CandidatePitch - context.CfPitch));
    }

    /// <summary>
    /// The dissonance methods a style chooses among.
    /// </summary>
    public static class DissonanceMethods
    {
        /// <summary>The methods, in the order the style refinement drawer lists
        /// them. Each stands here reading the default interval table; a
        /// deployment's own method, reading its style's table, comes from
        /// <see cref="Resolve"/>.</summary>
        public static IReadOnlyList<IDissonanceMethod> All { get; } =
            new IDissonanceMethod[]
            {
                new SimpleLookup(IntervalTables.Default),
                new GrammarParser(IntervalTables.Default),
                new ExperimentalDissonanceMethod(IntervalTables.Default),
            };

        /// <summary>The method used when a configuration names none.</summary>
        public static IDissonanceMethod Default => All[0];

        /// <summary>The method of that name, as it stands in <see cref="All"/>;
        /// null when the name is null or unknown.</summary>
        public static IDissonanceMethod? ById(string? methodId) =>
            methodId is null ? null : All.FirstOrDefault(m => string.Equals(m.MethodId, methodId, StringComparison.Ordinal));

        /// <summary>The method of that name, reading the interval table of that
        /// name. A name this build does not know gives the default: the default
        /// method for an unknown method name, the default table for an unknown
        /// table name.</summary>
        public static IDissonanceMethod Resolve(string? methodId, string? intervalTableId)
        {
            var table = IntervalTables.ById(intervalTableId) ?? IntervalTables.Default;
            return methodId switch
            {
                GrammarParser.Id => new GrammarParser(table),
                ExperimentalDissonanceMethod.Id => new ExperimentalDissonanceMethod(table),
                _ => new SimpleLookup(table),
            };
        }
    }
}
