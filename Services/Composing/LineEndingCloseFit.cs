using System;
using Zylafaun.Services.Generators.Counterpoint.Cadences;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C179 (2026-12-07, an experiment on a switch): the arrival tone of a close
    /// planned at a line ending, by its degree over the mode's final, as shares of
    /// Palestrina's closes at a line's ending in his four-voice movements of each mode
    /// (the scratch probe <c>Audit1207Probe</c>, its lines CLOSE-DEGREES; a line ending is a
    /// voice's last note before a rest of a semibreve or more, the close one in which that
    /// voice is one of the two stepping voices). A plagal mode reads its authentic mode's
    /// table, the final being the same.
    /// </summary>
    internal static class LineEndingCloseFit
    {
        /// <summary>The degree shares (the final, 2, 3, 4, 5, 6, 7) for one of the
        /// technique's fitted modes ("Dorian", "Hypodorian" and so on); any other name
        /// reads the shares of all his movements together.</summary>
        public static double[] DegreesFor(string fittedMode)
        {
            Generators.Counterpoint.PalestrinaValueReads.Note("closes at a line's ending");
            string family = fittedMode.StartsWith("Hypo", StringComparison.Ordinal) && fittedMode.Length > 4
                ? char.ToUpperInvariant(fittedMode[4]) + fittedMode[5..]
                : fittedMode;
            return family switch
            {
                "Dorian" => Dorian, "Phrygian" => Phrygian, "Lydian" => Lydian,
                "Mixolydian" => Mixolydian, "Aeolian" => Aeolian, "Ionian" => Ionian,
                _ => LineEndingCloseShares.DegreesAllModes,
            };
        }

        // His closes at a line's ending: Dorian 835, Phrygian 165, Lydian 327, Mixolydian 772,
        // Aeolian 642, Ionian 262 (all modes 3,027).
        internal static readonly double[] Dorian = { 31.5, 9.7, 4.4, 6.9, 39.9, 0.0, 7.5 };
        internal static readonly double[] Phrygian = { 27.3, 0.0, 11.5, 37.0, 0.6, 16.4, 7.3 };
        internal static readonly double[] Lydian = { 33.9, 4.6, 15.0, 2.1, 38.8, 4.3, 1.2 };
        internal static readonly double[] Mixolydian = { 39.8, 9.5, 0.3, 20.3, 21.8, 7.9, 0.5 };
        internal static readonly double[] Aeolian = { 42.7, 0.5, 9.8, 17.4, 17.8, 3.0, 8.9 };
        internal static readonly double[] Ionian = { 35.1, 5.7, 14.9, 2.7, 27.9, 13.7, 0.0 };
    }
}
