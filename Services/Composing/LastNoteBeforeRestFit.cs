using System;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C178 (2026-12-07, an experiment on a switch): the bits the ByLengthPitchTogether
    /// technique charges on the note a voice ends on before a rest of whole bars, fitted to
    /// Palestrina's four-voice movements (7,494 such last notes before a rest of a semibreve
    /// or more in 499 movements). Each figure began as the base-two logarithm of the
    /// program's share over his share and was corrected by the same amount after each
    /// measured round, so that a thing the program generates twice as often as he writes it
    /// costs one bit more.
    /// <para>The degree's bits are a mode's own (his movements of that mode; a plagal mode
    /// reads its authentic mode's table, the final being the same). The moves, the sixth
    /// and the close are fitted on all his four-voice movements together.</para>
    /// </summary>
    internal static class LastNoteBeforeRestFit
    {
        /// <summary>The table for one of the technique's fitted modes ("Dorian",
        /// "Hypodorian" and so on); any other name reads the table of all modes.</summary>
        public static LastNoteBeforeRestTable For(string fittedMode)
        {
            Generators.Counterpoint.PalestrinaValueReads.Note("last note before a rest");
            string family = fittedMode.StartsWith("Hypo", StringComparison.Ordinal) && fittedMode.Length > 4
                ? char.ToUpperInvariant(fittedMode[4]) + fittedMode[5..]
                : fittedMode;
            double[] degree = family switch
            {
                "Dorian" => Dorian, "Phrygian" => Phrygian, "Lydian" => Lydian,
                "Mixolydian" => Mixolydian, "Aeolian" => Aeolian, "Ionian" => Ionian,
                _ => AllModes,
            };
            return new LastNoteBeforeRestTable(degree, Approach, SixthOverLowest, Close, NoteBeforeLastLengths);
        }

        /// <summary>The factors on the weight of a length for the note before a voice's last
        /// note (the note that ends the bar before its last bar): a crotchet, a minim, a
        /// dotted minim, a semibreve. Fitted by hand, each the earlier factor times his
        /// share over the program's: that note is a crotchet or shorter in 9.1% of his
        /// endings, a minim to under a semibreve in 39.2%, a semibreve or longer in 51.3%
        /// (the program before: 16.3%, 58.0%, 25.6%).</summary>
        internal static readonly double[] NoteBeforeLastLengths = { 0.56, 0.68, 0.68, 1.82 };

        // FIT-BEGIN (written by Audit1207Probe's fitting section)
        // Degrees: the final, 2, 3, 4, 5, 6, 7.
        internal static readonly double[] AllModes = { -0.03, -1.20, 4.23, -2.22, -1.82, 2.42, 1.21 };
        internal static readonly double[] Dorian = { 1.49, -2.66, 6.00, -1.15, -3.17, 6.00, 0.65 };
        internal static readonly double[] Phrygian = { 0.49, 6.00, 2.27, -3.68, 3.01, -0.09, -0.21 };
        internal static readonly double[] Lydian = { 0.06, -0.47, 1.36, 2.18, -2.01, 2.08, 2.29 };
        internal static readonly double[] Mixolydian = { -0.35, -1.00, 5.97, -3.24, 0.11, 0.03, 5.73 };
        internal static readonly double[] Aeolian = { -0.64, 2.57, 3.12, -2.04, -1.00, 3.59, -0.00 };
        internal static readonly double[] Ionian = { -0.04, -0.85, 1.65, 2.30, -1.43, -0.47, 3.08 };
        // Moves: the same note, a step up, a step down, a third up, a third down, a fourth
        // or fifth up, a fourth or fifth down, a larger leap up, a larger leap down; for
        // the top voice, the inner voices, the lowest voice.
        internal static readonly double[][] Approach =
        {
            new double[] { 2.66, 0.72, -2.84, 6.00, 0.07, 4.41, 0.29, 6.00, 3.02 },
            new double[] { 2.48, -2.56, -3.20, 6.00, 5.45, 6.00, 0.92, 6.00, 5.94 },
            new double[] { 4.20, -0.18, -3.69, 6.00, 4.10, 2.51, 1.41, 6.00, 1.65 },
        };
        internal const double SixthOverLowest = 6.00;
        internal const double Close = -4.00;
        // FIT-END
    }
}
