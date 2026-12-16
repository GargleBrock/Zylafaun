// Ported from LLM_Music_Tests (E:\LLM_Music_Tests\Const.cs), TRIMMED to the members the
// harmonic-analyzer closure actually references. The original file was a grab-bag of score-
// layout constants (and pulled in System.Drawing); none of that is needed here. Values are
// unchanged from the original.
#nullable disable

namespace Zylafaun.Services.Analysis.Harmony
{
    public class Const
    {
        public const int INT_INVALID = int.MinValue;

        public const uint FFFFFFFF = 4294967295;

        public const ulong pwr9 = 512;
        public const ulong pwr8 = 256;
        public const ulong pwr7 = 128;
        public const ulong pwr6 = 64;
        public const ulong pwr5 = 32;
        public const ulong pwr4 = 16;
        public const ulong pwr3 = 8;
        public const ulong pwr2 = 4;
        public const ulong pwr1 = 2;
        public const ulong pwr0 = 1;

        public const int MAX_NOTES_IN_CHORD = 20;

        public const int MAX_INTERVAL_SEMITONES_IN_TERTIAN_CHORD_INTERVAL = 21;
        // Note that 0 semitones counts in the lookup arrays

        public const int MIN_MIDI = 0;
        public const int MAX_MIDI = 128;

        public const int DIATONIC_MAX_ACCIDENTAL_DELTA_SEMITONES = 4;
        public const int DIATONIC_COUNT = 7;
        public const int CHROMATIC_COUNT = 12;

        public const bool UP = true;
        public const bool DOWN = false;

        public static bool FlagTest(uint bits, uint flag)
        {
            return ((bits & flag) != 0);
        }
        public static uint FlagSet(uint bits, uint flag)
        {
            return (bits | flag);
        }
        public static void FlagSet(ref uint bits, uint flag)
        {
            bits = (bits | flag);
        }
        public static void FlagClearPitchAttribute(ref uint bits, PitchAttributes flag)
        {
            bits &= (Const.FFFFFFFF - (uint)flag);
        }

        public const int A_NATURALS_HALFSTEPS = 7;
        public static int[,] DiatonicNaturalaHalfSteps =
           {{ 2, 3, 5, 7, 8, 10, 12 },  // A
            { 1, 3, 5, 6, 8, 10, 12 },  // B
            { 2, 4, 5, 7, 9, 11, 12 },  // C
            { 2, 3, 5, 7, 9, 10, 12 },  // D
            { 1, 3, 5, 7, 8, 10, 12 },  // E
            { 2, 4, 6, 7, 9, 11, 12 },  // F
            { 2, 4, 5, 7, 9, 10, 12 }}; // G

        public static int[] AccidentalToMidiOffset =  // indexed by (int)Accidental
        {
               -2,    // DoubleFlat,
               -1,    // Flat,
                0,    // Natural,
                0,    // None,
                1,    // Sharp,
                2,    // DoubleSharp
        };

        public static int[] ToneNameToChromaticIndx =  //
        {
            -1,     // error condition
            9,      // ToneName.A = 1 .
            11,     // ToneName.B = 2
            0,      // ToneName.C = 3
            2,      // ToneName.D = 4
            4,      // ToneName.E = 5
            5,      // ToneName.F = 6
            7,      // ToneName.G = 7
        };
    }

    [Flags]
    public enum PitchAttributes
    {
        Undefined = 0,
        IsScaleDegree               = (int)Const.pwr0,
        IsPhraseHighNote            = (int)Const.pwr1,
        IsPhraseLowNote             = (int)Const.pwr2,
        IsPassingTone               = (int)Const.pwr8,
        IsSuspension                = (int)Const.pwr9,
        IsApldDomLeadingTone        = (int)Const.pwr3,
        IsApld2ndDomLeadingTone     = (int)Const.pwr4,
        IsApld3rdDomLeadingTone     = (int)Const.pwr5,
        Is1stNonChordTone           = (int)Const.pwr6,
        Is2ndNonChordTone           = (int)Const.pwr7,
    }

    public enum IntervalSubType
    {
        False,

        DoublyDiminished,
        Diminished,
        Minor,
        Perfect,
        Major,
        Augmented,
        DoublyAugmented,
    }
}
