namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>Ruling C58 (2026-08-19): Jeppesen's high-note law, corpus-
    /// measured (M10, the palestrina tree's MELODIC_FIGURE_ANALYSIS.md): an
    /// upward melodic leap departing an ACCENTED crotchet — a semiminim-class
    /// note attacked on the minim grid — occurs 34 times in 46,374 accented
    /// crotchets (0.07%), against 2.74% from unaccented ones (37:1). The
    /// downward-leap control barely moves between the accent classes, so the
    /// effect is specific to the upward leap. REFUSED, not priced — his
    /// ruling 2026-08-19: a simple gate whose failure is a dead end is
    /// acceptable for audit use; backtracking and the C9-31 rebuild ladder
    /// answer a refusal before any dead end reaches the caller. Steps,
    /// repetitions, downward leaps, and leaps from unaccented crotchets or
    /// from any other value class all pass. The weight-bag price tier
    /// (0-to-refusal dial) is deliberately NOT built yet — his call when
    /// the agent moves from audit use to score-patch use.</summary>
    public static class AccentedCrotchetLeapBan
    {
        /// <summary>True when the move from the previous note is refused: an
        /// upward leap (a minor third or larger, in semitones) whose departing
        /// note is semiminim-class AND attacked on the minim grid (the
        /// accented crotchet of its minim).</summary>
        public static bool Bans(
            int signedMove, MelodicValueClass departingClass, bool departingOnMinimGrid)
            => signedMove >= 3
               && departingClass == MelodicValueClass.Semiminim
               && departingOnMinimGrid;
    }
}
