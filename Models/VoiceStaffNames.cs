using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// The names of the staves of a composition made for a number of voices, from the highest
    /// staff to the lowest (ruling C209, 2026-12-27: more than four staves and voices). Up to
    /// four staves they are Soprano, Alto, Tenor, Bass, as they have always been. From five to
    /// eight the lowest staff is still a bass, and two voices of one kind are the First and the
    /// Second, without a number, because a phrase in the Navigator is named by its voice and a
    /// number ("Tenor 2" is the second phrase of the Tenor, "Second Tenor 3" the third of the second tenor). The
    /// fifth voice is a second tenor and the sixth a second soprano, the voices Palestrina
    /// adds most often (in his movements for five voices the third and fourth from the top
    /// share one range in 60 of 100). Beyond eight the staves after the eighth are "Voice 9",
    /// "Voice 10" and so on, below the others. Each name is one the clef choice knows
    /// (<c>ClefPractice</c>), except those of the staves after the eighth.
    /// </summary>
    public static class VoiceStaffNames
    {
        private static readonly string[] UpToFour = { "Soprano", "Alto", "Tenor", "Bass" };

        private static readonly string[][] FiveToEight =
        {
            new[] { "Soprano", "Alto", "First Tenor", "Second Tenor", "Bass" },
            new[] { "First Soprano", "Second Soprano", "Alto", "First Tenor", "Second Tenor", "Bass" },
            new[] { "First Soprano", "Second Soprano", "First Alto", "Second Alto", "First Tenor", "Second Tenor", "Bass" },
            new[] { "First Soprano", "Second Soprano", "First Alto", "Second Alto", "First Tenor", "Second Tenor", "First Bass", "Second Bass" },
        };

        /// <summary>The names of <paramref name="staffCount"/> staves, the highest first.</summary>
        public static IReadOnlyList<string> For(int staffCount)
        {
            if (staffCount <= 0) return Array.Empty<string>();
            if (staffCount <= UpToFour.Length) return UpToFour.Take(staffCount).ToArray();
            int named = Math.Min(staffCount, 8);
            return FiveToEight[named - 5]
                .Concat(Enumerable.Range(named + 1, staffCount - named).Select(n => $"Voice {n}"))
                .ToArray();
        }
    }
}
