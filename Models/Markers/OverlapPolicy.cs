namespace Zylafaun.Models
{
    /// <summary>
    /// How two spans of the SAME kind are allowed to coincide. Modeled as behavior (a class) rather than
    /// an enum, because the rule is a predicate; span kinds COMPOSE a policy (has-a), they do not inherit
    /// from it. Three policies cover the shipped kinds — see CONTEXT_META_MARKERS_DESIGN.md.
    /// </summary>
    public abstract class OverlapPolicy
    {
        /// <summary>Disjoint or fully-nested only; partial overlap is ill-formed. e.g. tuplets.</summary>
        public static readonly OverlapPolicy Nestable = new NestablePolicy();

        /// <summary>May partially overlap. e.g. slurs, phrase marks.</summary>
        public static readonly OverlapPolicy Overlapping = new OverlappingPolicy();

        /// <summary>No two may coincide or nest; you re-articulate instead. e.g. 8va, pedal.</summary>
        public static readonly OverlapPolicy Exclusive = new ExclusivePolicy();

        /// <summary>
        /// Whether a candidate span [candidateStart, candidateEnd) may coexist with an existing span
        /// [existingStart, existingEnd) of the same kind under this policy. Half-open ranges.
        /// </summary>
        public abstract bool CanCoexist(ulong existingStart, ulong existingEnd, ulong candidateStart, ulong candidateEnd);

        /// <summary>True when the two half-open ranges do not intersect at all.</summary>
        protected static bool Disjoint(ulong aStart, ulong aEnd, ulong bStart, ulong bEnd)
            => aEnd <= bStart || bEnd <= aStart;

        /// <summary>True when [outerStart, outerEnd) fully contains [innerStart, innerEnd).</summary>
        protected static bool Contains(ulong outerStart, ulong outerEnd, ulong innerStart, ulong innerEnd)
            => outerStart <= innerStart && innerEnd <= outerEnd;
    }

    /// <summary>Full containment or disjoint is well-formed; partial overlap is not. e.g. tuplets (nested tuplets are real).</summary>
    public sealed class NestablePolicy : OverlapPolicy
    {
        public override bool CanCoexist(ulong es, ulong ee, ulong cs, ulong ce)
            => Disjoint(es, ee, cs, ce) || Contains(es, ee, cs, ce) || Contains(cs, ce, es, ee);
    }

    /// <summary>Any coincidence is allowed. e.g. slurs, phrase marks.</summary>
    public sealed class OverlappingPolicy : OverlapPolicy
    {
        public override bool CanCoexist(ulong es, ulong ee, ulong cs, ulong ce) => true;
    }

    /// <summary>Only disjoint spans may coexist — no coincidence, no nesting. e.g. 8va, pedal.</summary>
    public sealed class ExclusivePolicy : OverlapPolicy
    {
        public override bool CanCoexist(ulong es, ulong ee, ulong cs, ulong ce)
            => Disjoint(es, ee, cs, ce);
    }
}
