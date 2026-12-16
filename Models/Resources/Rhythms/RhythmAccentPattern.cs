using System.Collections.Generic;

namespace Zylafaun.Models.Resources.Rhythms
{
    /// <summary>
    /// Which rule gives a rhythm's events their accents. A rhythm is two things —
    /// the timing of its events and the accent given to them — and the second does
    /// not follow from the first: it is chosen, not derived.
    /// <para>Each entry is named for what its rule DOES, and claims nothing about
    /// which music uses it. Which idioms accent which way, and over what span of
    /// history, is a real question and an unsettled one; it is not decided by a
    /// label on a drop list. When a second metric rule arrives that differs from
    /// this one, both will need names saying how they differ — not before.</para>
    /// </summary>
    public enum RhythmAccentPattern
    {
        /// <summary>
        /// METRIC. The accents follow the assigned meter's own accent map: the
        /// downbeat of every measure is the strongest, and the other positions fall
        /// away by a fixed number of decibels per level of that map. The accents
        /// repeat with the barline, whatever the events are doing.
        /// </summary>
        Metric,

        /// <summary>
        /// A-METRIC. No metrical hierarchy governs and the barline carries no stress
        /// of its own, so no position is accented above another and every event
        /// sounds alike.
        /// <para>What accent a-metric music does carry comes from length, from
        /// melodic height, or from a text — none of which is a metric accent, and
        /// all of which are outside what this list decides (his ruling, 2026-08-01).</para>
        /// </summary>
        Ametric,

        /// <summary>
        /// COINCIDENCE DEPTH — how many impulse clocks strike together at that instant,
        /// the deepest coincidence sounding strongest.
        /// <para>This is not a historical accent category but a fact about how the
        /// impulse-clock generator builds its rhythm, and it is offered as a mechanism
        /// in its own right rather than dressed as the accent practice of some music.
        /// It has nothing to say about a rhythm that arrived some other way, where
        /// nothing coincides.</para>
        /// </summary>
        CoincidenceDepth
    }

    /// <summary>The accent patterns on offer, and how they are named on screen.</summary>
    public static class RhythmAccentPatterns
    {
        /// <summary>Every pattern that can be chosen, in the order they are offered.</summary>
        public static IReadOnlyList<RhythmAccentPattern> Available { get; } = new[]
        {
            RhythmAccentPattern.Metric,
            RhythmAccentPattern.Ametric,
            RhythmAccentPattern.CoincidenceDepth
        };

        /// <summary>
        /// The name a pattern carries on screen — what its rule does, and no more.
        /// </summary>
        public static string DisplayName(RhythmAccentPattern pattern) => pattern switch
        {
            RhythmAccentPattern.Metric => "Metric",
            RhythmAccentPattern.Ametric => "A-metric",
            RhythmAccentPattern.CoincidenceDepth => "Coincidence depth",
            _ => pattern.ToString()
        };
    }
}
