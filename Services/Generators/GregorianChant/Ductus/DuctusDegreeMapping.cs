using System;
using Zylafaun.DataAnalytics.Tonal;

namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Converts an octave-aware (<see cref="DiatonicPitch"/>, octave) pair produced by
    /// a Phase 1 ductus elaborator into the finalis-relative scale degree shape consumed
    /// by <see cref="Models.ChantSchematic.Degrees"/>.
    ///
    /// <para>Degree convention (from <see cref="Models.ChantSchematic"/>): finalis = 0,
    /// each ascending diatonic step = +1, an octave = +7. The mode-finalis letter mapping
    /// follows the eight-mode framework (1/2 → D, 3/4 → E, 5/6 → F, 7/8 → G).</para>
    ///
    /// <para>Octave convention (from <see cref="ElaboratedNote"/>): octave 0 means the
    /// same octave as the elaborator's anchor (the ductus target / modal final). Positive
    /// octaves are above, negative below. The natural-letter wrap boundary is between
    /// <see cref="DiatonicPitch.B"/> (idx 6) and <see cref="DiatonicPitch.C"/> (idx 0), so
    /// rising past B increments the octave and falling past C decrements it.</para>
    /// </summary>
    internal static class DuctusDegreeMapping
    {
        /// <summary>The finalis pitch letter for each of the eight modes.</summary>
        public static DiatonicPitch FinalisFor(int modeNumber) => modeNumber switch
        {
            1 or 2 => DiatonicPitch.D,
            3 or 4 => DiatonicPitch.E,
            5 or 6 => DiatonicPitch.F,
            7 or 8 => DiatonicPitch.G,
            _ => throw new ArgumentOutOfRangeException(
                nameof(modeNumber), modeNumber, "Mode must be in [1,8]."),
        };

        // C-based letter index (matches DiatonicLadder): C=0,D=1,E=2,F=3,G=4,A=5,B=6.
        private static int LetterIndex(DiatonicPitch p) => p switch
        {
            DiatonicPitch.C => 0,
            DiatonicPitch.D => 1,
            DiatonicPitch.E => 2,
            DiatonicPitch.F => 3,
            DiatonicPitch.G => 4,
            DiatonicPitch.A => 5,
            DiatonicPitch.B => 6,
            DiatonicPitch.BFlat => 6, // accidental ignored at this layer; matches DiatonicLadder
            _ => throw new ArgumentOutOfRangeException(nameof(p), p, "Unknown DiatonicPitch"),
        };

        /// <summary>
        /// Convert an elaborated note (pitch + relative octave) and a mode number into the
        /// finalis-relative scale degree used by <see cref="Models.ChantSchematic.Degrees"/>.
        /// </summary>
        /// <remarks>
        /// We treat the anchor (octave 0) as the octave that contains the mode's finalis,
        /// so a finalis at octave 0 returns 0, the diatonic step above it returns 1, an
        /// octave above the finalis returns 7, etc.
        /// </remarks>
        public static int ToDegree(DiatonicPitch pitch, int relativeOctave, int modeNumber)
        {
            var finalis = FinalisFor(modeNumber);
            int finalisIdx = LetterIndex(finalis);
            int pitchIdx = LetterIndex(pitch);

            // Step count from finalis up to pitch within a single 7-letter wrap, then add
            // 7 per relative octave above the anchor (or subtract 7 per octave below).
            int withinOctave = pitchIdx - finalisIdx;
            return withinOctave + (relativeOctave * 7);
        }

        /// <summary>Convenience overload that accepts an <see cref="ElaboratedNote"/>.</summary>
        public static int ToDegree(ElaboratedNote note, int modeNumber)
            => ToDegree(note.Pitch, note.Octave, modeNumber);
    }
}
