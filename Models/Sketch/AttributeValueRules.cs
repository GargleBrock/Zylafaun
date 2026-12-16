using System.Collections.Generic;

namespace Zylafaun.Models.Sketch
{
    /// <summary>
    /// The attribute types whose atoms carry FIXED value types (ruling D459, his order
    /// 2026-11-06: "It is supposed to be locked for types that have specific fixed value
    /// types, such as MIDI and others"). For such a type every atom carries a value, of
    /// one of the types named here, and a whole-number value must lie within the bounds.
    /// The attribute editor locks "Carries a value" in the checked position, lists only
    /// these value types, and refuses a number outside the bounds as it is typed.
    /// MIDI is the only type named so far; the others are his to name.
    /// </summary>
    public static class AttributeValueRules
    {
        /// <summary>A type's fixed value types and, for whole numbers, their bounds.</summary>
        public sealed record Rule(IReadOnlyList<string> ValueTypes, long? Min, long? Max);

        /// <summary>MIDI (D459): "its only value types are int64 and int64Range; an
        /// internal mechanism prevents any value greater than 127 or less than 0 from
        /// being entered."</summary>
        public static readonly Rule Midi = new(new[] { "int64", "int64Range" }, 0, 127);

        /// <summary>The rule a type holds to, or null for a type whose atoms may carry
        /// any value, or none.</summary>
        public static Rule? For(AttributeType type) => type switch
        {
            AttributeType.Midi => Midi,
            _ => null,
        };

        /// <summary>True when a whole number lies within the rule's bounds (always true
        /// for a rule with none).</summary>
        public static bool InBounds(Rule rule, long value) =>
            (rule.Min is not long min || value >= min) && (rule.Max is not long max || value <= max);
    }
}
