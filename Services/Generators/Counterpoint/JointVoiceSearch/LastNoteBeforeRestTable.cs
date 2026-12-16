using System;

namespace Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch
{
    /// <summary>
    /// Ruling C178 (2026-12-07, an experiment on a switch): the bits charged on the note a
    /// voice ends on before a rest of whole bars. A positive figure is a price, a negative
    /// one a preference; one bit of price is meant to halve how often the thing is
    /// generated. The search multiplies the bits by the technique's price of one bit.
    /// <para><paramref name="DegreeBits"/>: by the note's scale step above the mode's final,
    /// seven figures, the final first (<see cref="DegreeIndex"/>).</para>
    /// <para><paramref name="ApproachBits"/>: by the move that reaches the note, nine
    /// figures (<see cref="MoveIndex"/>) for the top voice, the inner voices and the lowest
    /// voice in that order.</para>
    /// <para><paramref name="SixthOverLowestBits"/>: where the note stands a sixth over
    /// the lowest note sounding as it begins.</para>
    /// <para><paramref name="CloseBits"/>: where the voice and another voice come by step
    /// from opposite sides onto one pitch name at that moment (the two-voice close).</para>
    /// <para><paramref name="NoteBeforeLastLengthFactors"/>: not bits but factors on the
    /// weight of a note's length, for the note that ends the bar before the voice's last
    /// bar (the note before its last): a crotchet, a minim, a dotted minim, a semibreve in
    /// that order. Null = the lengths as everywhere.</para>
    /// </summary>
    public sealed record LastNoteBeforeRestTable(
        double[] DegreeBits,
        double[][] ApproachBits,
        double SixthOverLowestBits,
        double CloseBits,
        double[]? NoteBeforeLastLengthFactors = null)
    {
        /// <summary>The names of the seven degrees, in the order of <see cref="DegreeBits"/>.</summary>
        public static readonly string[] DegreeNames = { "1 (the final)", "2", "3", "4", "5", "6", "7" };

        /// <summary>The names of the nine moves, in the order of one row of <see cref="ApproachBits"/>.</summary>
        public static readonly string[] MoveNames =
        {
            "the same note", "a step up", "a step down", "a third up", "a third down",
            "a fourth or fifth up", "a fourth or fifth down", "a larger leap up", "a larger leap down",
        };

        /// <summary>The scale step above the final, 0 to 6, of a note that many semitones
        /// above it (in any octave); the tritone is counted with the fourth.</summary>
        public static int DegreeIndex(int semitonesAboveFinal) => (((semitonesAboveFinal % 12) + 12) % 12) switch
        {
            0 => 0, 1 or 2 => 1, 3 or 4 => 2, 5 or 6 => 3, 7 => 4, 8 or 9 => 5, _ => 6,
        };

        /// <summary>The move's place in a row of <see cref="ApproachBits"/>.</summary>
        public static int MoveIndex(int semitones) => semitones switch
        {
            0 => 0,
            1 or 2 => 1, -1 or -2 => 2,
            3 or 4 => 3, -3 or -4 => 4,
            5 or 6 or 7 => 5, -5 or -6 or -7 => 6,
            > 7 => 7, _ => 8,
        };
    }
}
