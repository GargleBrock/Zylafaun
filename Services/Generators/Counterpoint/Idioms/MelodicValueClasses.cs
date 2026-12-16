using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Ruling C53 (2026-08-18): melodic interval governed by note value, in the
    // corpus's own shape. The value classes follow the measurement's grouping
    // (PALESTRINA_CORPUS_HEURISTICS.md §16.1): a class covers the plain value
    // plus the dotted/triplet prolongations that do not reach the next plain
    // value — "semiminim" is anything above a dotted fusa up to a dotted
    // semiminim, and so on. The interval-conditioning convention is the
    // SHORTER of the two flanking notes' classes (§16.5: the faster flank
    // governs the interval — that is the measured regularity).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>A note duration's value class (§16.1's grouping), plus
    /// <see cref="MelodicValueClass.Unknown"/> for callers that supply no
    /// duration — every value-conditioned rule charges nothing at Unknown, so
    /// duration-less callers keep their exact output.</summary>
    public enum MelodicValueClass
    {
        Unknown = 0,
        Fusa,
        Semiminim,
        Minim,
        Semibreve,
        BrevePlus,
    }

    /// <summary>Classification of chronon durations into §16.1 value classes.</summary>
    public static class MelodicValueClasses
    {
        private const long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE; // one semibreve

        // Upper bound of each class = the DOTTED form of its plain value
        // (§16.1: prolongations that do not reach the next plain value).
        private const long FusaTop = W * 3 / 16;      // dotted fusa
        private const long SemiminimTop = W * 3 / 8;  // dotted semiminim
        private const long MinimTop = W * 3 / 4;      // dotted minim
        private const long SemibreveTop = W * 3 / 2;  // dotted semibreve

        /// <summary>The class of one duration; null or non-positive is Unknown.</summary>
        public static MelodicValueClass ClassOf(long? chronons) => chronons switch
        {
            null or <= 0 => MelodicValueClass.Unknown,
            <= FusaTop => MelodicValueClass.Fusa,
            <= SemiminimTop => MelodicValueClass.Semiminim,
            <= MinimTop => MelodicValueClass.Minim,
            <= SemibreveTop => MelodicValueClass.Semibreve,
            _ => MelodicValueClass.BrevePlus,
        };

        /// <summary>The canonical interval conditioning (§16.5): the class of
        /// the SHORTER of the two flanking notes. Unknown when either flank's
        /// duration is missing, so a duration-less caller changes nothing.</summary>
        public static MelodicValueClass ShorterFlank(long? a, long? b)
            => a is long x && b is long y && x > 0 && y > 0
                ? ClassOf(x <= y ? x : y)
                : MelodicValueClass.Unknown;
    }
}
