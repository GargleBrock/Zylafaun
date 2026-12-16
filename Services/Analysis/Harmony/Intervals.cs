// Ported from LLM_Music_Tests (E:\LLM_Music_Tests\Intervals.cs) — the dissonance
// ("Turbulence") engine. Pure computation; the original file had zero UI coupling.
// Port changes: namespace; ApplyProfile() added so the tunable tables are driven by the
// configurable DissonanceProfile resource (values below remain the original defaults).
#nullable disable
using System.Diagnostics;

namespace Zylafaun.Services.Analysis.Harmony
{
    public enum Interval
    {
        DiminishedFith = -3,
        AugmentedFifth = -2,
        undefined = -1,
        Unisone = 0,            //     c
        MinorSecond = 1,        //     c#
        MajorSecond = 2,        //     d
        MinorThird = 3,         //     d#
        MajorThird = 4,         //     e
        Fourth = 5,             //     f
        Tritone = 6,            //     f#
        Fifth = 7,              //     g
        MinorSixth = 8,         //     g#
        MajorSixth = 9,         //     a
        MinorSeventh = 10,      //     a#
        MajorSeventh = 11,      //     b
        Octave_1 = 12,          //     c
        MinorNinth = 13,        //     c#
        MajorNinth = 14,        //     d
        MinorTenth = 15,        //     d#
        MajorTenth = 16,        //     e
        Eleventh = 17,          //     f
        CompondTritone = 18,    //     f#
        PerfectTwelfth = 19,    //     g
        MinorThirteenth = 20,   //     g#
        MajorThirteenth = 21,   //     a
    }

    public enum IntervalKind
    {
        DiminishedFith = Interval.DiminishedFith,
        AugmentedFifth = Interval.AugmentedFifth,
        undefined = -1,
        Unisone = 0,
        Second = Interval.MinorSecond,
        Third = Interval.MinorThird,
        Tritone = Interval.Tritone,
        Fourth = Interval.Fourth,
        Fifth = Interval.Fifth,
        Sixth = Interval.MinorSixth,
        Seventh = Interval.MinorSeventh,
        Octave = Interval.Octave_1,
        Ninth = 13,
        Tenth = 15,
        Eleventh = 17,
        CompondTritone = 18,
        Twelfth = 19,
        Thirteenth = 20,
    }

    /// <summary>
    /// Interval from Root to giveninterval
    /// </summary>
    public enum IntervalChordClass
    {
        None = -1,
        Unison = 0,
        Third = 3,
        Fifth = 5,
        Diminished = 6,
        Seventh = 7,
        Augmented = 8,
        Ninth = 9,
        Eleventh_Diminished = 10,
        Eleventh_Perfect = 11,
        Thirteenth = 13,
    }

    public enum IntervalRankingSystems
    {
        Hindemith,
        Mine,
    }

    public class Intervals
    {
        private const int NegativeIntervalValuesOffset = 3;

        public static double TurbulenceScalingSlope = 1.0; // 1.0 = register-neutral (the value the
                                                           // original app set before every analysis)

        /// <summary>
        /// The active pair reading (rulings D48/D49) — how <see cref="HarmonicAnalyzer"/>
        /// forms each pitch-class pair's turbulence value. Loaded from the profile like
        /// the tables; default = the StackedOverLowest trial reading.
        /// </summary>
        public static TurbulencePairReading PairReading = TurbulencePairReading.StackedOverLowest;

        /// <summary>Ruling D50.2 — the dissonant-dyad floor's base value, loaded from
        /// the profile like the tables.</summary>
        public static double DissonantDyadFloor = 8.6;

        /// <summary>Ruling D50.2 — the dissonant-dyad floor's slope, loaded from the
        /// profile like the tables.</summary>
        public static double DissonantDyadSlope = 1.0;

        static double[] MidiToFreq = new double[128];

        public static double[] IntervalTurbulenceTable =
        {
            0.0,          //  0      C
           11.0,          //  1      c#
            9.5,          //  2      d
            3.8,          //  3      D#
            3.4,          //  4      E
            2.5,          //  5      F
            6.0,          //  6      F#
            1.0,          //  7      G
            4.8,          //  8      G#
            4.3,          //  9      A
            7.0,          // 10      A#
            8.0,          // 11      B
        };
        public static double[] IntervalOcataveSpreadScalingFactors =
        {
            1.0,          // 0
            0.9,          // 1
            0.8,          // 2
            0.77,         // 3
            0.65,          // 4
            0.60,          // 5
            0.50,          // 6
        };

        public static double[] HidemithIntervalRankingTable =
        {
            0.0,   // 0
            9.0,   // 1    minor second (Hindemith: below the minor seventh)
            7.0,   // 2   major second
            4.0,   // 3
            3.0,   // 4
            2.0,   // 5
            11.0,  // 6   tritone
            1.0,   // 7
            3.3,   // 8
            4.3,   // 9   major sixth
            8.0,   // 10   minor seventh
            10.0,  // 11
        };
        public static int[] IntervalInverter =
        {
            0,   // 0
            11,  // 1
            10,  // 2
            9,   // 3
            8,   // 4
            7,   // 5
            6,   // 6
            5,   // 7
            4,   // 8
            3,   // 9
            2,   // 10
            1,   // 11
        };
        static IntervalKind[] IntervalKindTable =
        {
            IntervalKind.DiminishedFith,    //  DiminishedFifth = -1,
            IntervalKind.AugmentedFifth,    //  AugmentedFifth = -1,
            IntervalKind.undefined,         //  undefined = -1,
            IntervalKind.Unisone,           //  Unisone = 0,            //     c
            IntervalKind.Second,            //  MinorSecond = 1,        //     c#
            IntervalKind.Second,            //  MajorSecond = 2,        //     d
            IntervalKind.Third,             //  MinorThird = 3,         //     d#
            IntervalKind.Third,             //  MajorThird = 4,         //     e
            IntervalKind.Fourth,            //  Fourth = 5,             //     f
            IntervalKind.Tritone,           //  Tritone = 6,            //     f#
            IntervalKind.Fifth,             //  Fifth = 7,              //     g
            IntervalKind.Sixth,             //  MinorSixth = 8,         //     g#
            IntervalKind.Sixth,             //  MajorSixth = 9,         //     a
            IntervalKind.Seventh,           //  MinorSeventh = 10,      //     a#
            IntervalKind.Seventh,           //  MajorSeventh = 11,      //     b
            IntervalKind.Octave,            //  Octave_1 = 12,          //     c
            IntervalKind.Ninth,             //  MinorNinth = 13,        //     c#
            IntervalKind.Ninth,             //  MajorNinth = 14,        //     d
            IntervalKind.Tenth,             //  MinorTenth = 15,        //     d#
            IntervalKind.Tenth,             //  MajorTenth = 16,        //     e
            IntervalKind.Eleventh,          //  Eleventh = 17,          //     f
            IntervalKind.CompondTritone,    //  CompondTritone = 18,    //     f#
            IntervalKind.Twelfth,           //  PerfectTwelfth = 19,    //     g
            IntervalKind.Thirteenth,        //  MinorThirteenth = 20,   //     g#
            IntervalKind.Thirteenth,        //  MajorThirteenth = 21,   //     a
        };

        static string[] IntervalToStringTable =
        {
            "-5th",            //  DiminishedFifth = -3,
            "+5th",            //  AugmentedFifth = -2,
            " ?",              //  undefined = -1,
            " Uns",            //  Unisone = 0,
            "-2nd",            //  MinorSecond = 1,
            "+2nd",            //  MajorSecond = 2,
            "-3rd",            //  MinorThird = 3,
            "+3rd",            //  MajorThird = 4,
            " 4th",            //  Fourth = 5,
            " Trit",           //  Tritone = 6,
            " 5th",            //  Fifth = 7,
            "-6th",            //  MinorSixth = 8,
            "+6th",            //  MajorSixth = 9,
            "-7th",            //  MinorSeventh = 10,
            "+7th",            //  MajorSeventh = 11,
            " 8ve",            //  Octave_1 = 12,
            "-9th",            //  MinorNinth = 13,
            "+9th",            //  MajorNinth = 14,
            "-10th",           //  MinorTenth = 15,
            "+10th",           //  MajorTenth = 16,
            " 11th",           //  Eleventh = 17,
            "*Trit",           //  CompondTritone = 18,
            " 12th",           //  PerfectTwelfth = 19,
            "-13th",           //  MinorThirteenth = 20,
            "+13th",           //  MajorThirteenth = 21,
        };
        static string[] IntervalToCodeStrTable =
        {
            "-5",            //  DiminishedFifth = -3,
            "+5",            //  AugmentedFifth = -2,
            ".?",            //  undefined = -1,
            " 1",            //  c  Unisone = 0,
            "-2",            //  c# MinorSecond = 1,
            "+2",            //  d  MajorSecond = 2,
            "-3",            //  d# MinorThird = 3,
            "+3",            //  e  MajorThird = 4,
            ".4",            //  f  Fourth = 5,
            ".T",            //  f# Tritone = 6,
            ".5",            //  g  Fifth = 7,
            "-6",            //  g# MinorSixth = 8,
            "+6",            //  a  MajorSixth = 9,
            "-7",            //  a# MinorSeventh = 10,
            "+7",            //  b  MajorSeventh = 11,
            " 8",            //  c  Octave_1 = 12,
            "-9",            //  c# MinorNinth = 13,
            "+9",            //  d  MajorNinth = 14,
            "-10",           //  d# MinorTenth = 15,
            "+10",           //  e  MajorTenth = 16,
            ".11",           //  f  Eleventh = 17,
            "*Tr",           //  f# CompondTritone = 18,
            " 12",           //  g  PerfectTwelfth = 19,
            "-13",           //  g# MinorThirteenth = 20,
            "+13",           //  a  MajorThirteenth = 21,
        };

        static Symbol[] IntervalToIntervalModeTable =
        {
            Symbol.Diminished,       //  DiminishedFifth = -3,
            Symbol.Augmented,        //  AugmentedFifth = -2,
            Symbol.undefined,        //  undefined = -1,
            Symbol.Unisone,          //  Unisone = 0,
            Symbol.Minor,            //  MinorSecond = 1,
            Symbol.Major,            //  MajorSecond = 2,
            Symbol.Minor,            //  MinorThird = 3,
            Symbol.Major,            //  MajorThird = 4,
            Symbol.Perfect,          //  Fourth = 5,
            Symbol.Tritone,          //  Tritone = 6,
            Symbol.Perfect,          //  Fifth = 7,
            Symbol.Minor,            //  MinorSixth = 8,
            Symbol.Major,            //  MajorSixth = 9,
            Symbol.Minor,            //  MinorSeventh = 10,
            Symbol.Major,            //  MajorSeventh = 11,
            Symbol.Octave,           //  Octave_1 = 12,
            Symbol.Minor,            //  MinorNinth = 13,
            Symbol.Major,            //  MajorNinth = 14,
            Symbol.Minor,            //  MinorTenth = 15,
            Symbol.Major,            //  MajorTenth = 16,
            Symbol.Perfect,          //  Eleventh = 17,
            Symbol.Tritone,          //  CompondTritone = 18,
            Symbol.Perfect,          //  PerfectTwelfth = 19,
            Symbol.Minor,            //  MinorThirteenth = 20,
            Symbol.Major,            //  MajorThirteenth = 21,
        };
        public static Interval MoreConsonant(Interval interval1, Interval interval2)
        {
            if (interval1 == interval2)
            {
                return Interval.undefined;
            }
            else if (IntervalTurbulenceTable[(int)interval1] <= IntervalTurbulenceTable[(int)interval2])
            {
                return interval1;
            }
            else
            {
                return interval2;
            }
        }
        public static string IntervalToAbreviationStr(Interval interval)
        {
            if ((int)interval + NegativeIntervalValuesOffset < IntervalToStringTable.Length)
                return IntervalToStringTable[(int)interval + NegativeIntervalValuesOffset];
            else
                return "interval = " + interval.ToString();
        }
        public static bool Is(Interval interval, IntervalKind iK)
        {
            if (Intervals.KindOfInterval(interval) == iK)
            {
                return true;
            }
            return false;
        }
        public static IntervalKind KindOfInterval(Interval interval)
        {
            // we use switch because Interval types may be expanded to accomidate tonal
            // interpretations of tritones: Diminished Fifth, Augmented Fourth ets.
            switch (interval)
            {
                case Interval.AugmentedFifth:
                    return IntervalKind.AugmentedFifth;
                case Interval.undefined:
                    return IntervalKind.undefined;
                default:
                    return IntervalKindTable[(int)interval + 3];
            }
        }
        public static double[] IntervalRanking = new double[12];

        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -
        public static int Invert(int interval)
        {
            interval %= 12;
            return IntervalInverter[interval];
            // need to handle intervals > octave differently?
        }

        public static void SetIntervalRankings(IntervalRankingSystems irs)
        {
            if (irs == IntervalRankingSystems.Hindemith)
            {
                for (int i = 0; i < 12; i++)
                {
                    IntervalRanking[i] = HidemithIntervalRankingTable[i];
                }
            }
        }
        static public int MaxConsonantIntervalIndex = 9; // 9 references the Major sixth
        public static double MaxConsonantTurbulence()
        {
            return IntervalTurbulenceTable[MaxConsonantIntervalIndex];
        }
        public static double GetIntervalRank(int intervalSize)
        {
            return IntervalRanking[intervalSize];
        }

        public static double IntervalTurbulence(int lowerNote, int upperNote)
        {
            int intervalOctaves = 0;
            if (lowerNote > upperNote)
            {
                (upperNote, lowerNote) = (lowerNote, upperNote);
            }
            int interval = upperNote - lowerNote;
            if (interval > 12)
            {
                intervalOctaves = interval / 12;
                // Spans beyond the table's six octaves keep the last factor instead of
                // throwing (ISS-126: two reachable MIDI pitches can lie 7+ octaves apart).
                if (intervalOctaves >= IntervalOcataveSpreadScalingFactors.Length)
                {
                    intervalOctaves = IntervalOcataveSpreadScalingFactors.Length - 1;
                }
            }
            interval %= 12;
            double turb = IntervalTurbulenceTable[interval];
            double intervalSpreadScalingFactor = IntervalOcataveSpreadScalingFactors[intervalOctaves];                         // !!!
            double scalingFactor = TurbulenceScalingFactor(upperNote);
            return turb * scalingFactor * intervalSpreadScalingFactor;
        }

        public static double TurbulenceScalingFactor(int MidiValue)
        {
            double x = MidiValue + 1;
            double y = (TurbulenceScalingSlope * x) + 1;

            double z = y - x;
            z = 1 / z;

            z = double.Round(z, 2);
            return z;
        }

        public static void InitializeMidiFrequencyTable()
        {
            for (int i = 0; i < 128; i++)
            {
                MidiToFreq[i] = 440 * Math.Pow(2, (i - 69) / 12.0);
            }
        }

        internal static Symbol ModeOfInterval(Interval itvl)
        {
            if (itvl >= Interval.Unisone && itvl <= Interval.MajorThirteenth)
            {
                return IntervalToIntervalModeTable[(int)itvl];
            }
            else if (itvl == Interval.AugmentedFifth)
            {
                return Symbol.Augmented;
            }
            else if (itvl == Interval.DiminishedFith)
            {
                return Symbol.Diminished;
            }
            return Symbol.undefined;

        }

        internal static string ToCodeString(Interval itvl)
        {
            // An interval beyond the table (wider than a major thirteenth —
            // reachable in a five-voice sonority) takes the undefined code
            // instead of overrunning the array, the same guard
            // IntervalToAbreviationStr always had. Found 2026-08-05 by the
            // C23 five-sounding-voice texture.
            int idx = (int)itvl + NegativeIntervalValuesOffset;
            return idx >= 0 && idx < IntervalToCodeStrTable.Length
                ? IntervalToCodeStrTable[idx]
                : ".?";
        }

        /// <summary>
        /// Loads the tunable tables from a <see cref="DissonanceProfile"/> — the dissonance
        /// (Turbulence) knobs AND the root-finder parameters (interval root-assertion
        /// ranking, analytic bias). The tables remain static (as in the original code) so
        /// all existing call sites are untouched; the profile is the configuration surface.
        /// </summary>
        /// <summary>
        /// The active resonance table (ruling D24): departure from the root's overtone
        /// series per reduced interval above the selected root; 0 = in the series.
        /// Tuned per profile like the other tables.
        /// </summary>
        public static double[] RootResonanceTable = DissonanceProfile.DefaultRootResonance();

        /// <summary>The resonance value for a reduced interval (0-11) above the root.</summary>
        public static double GetRootResonance(int reducedIntervalAboveRoot)
        {
            return RootResonanceTable[reducedIntervalAboveRoot];
        }

        public static void ApplyProfile(DissonanceProfile profile)
        {
            ArgumentNullException.ThrowIfNull(profile);
            profile.Validate();

            Array.Copy(profile.IntervalTurbulence, IntervalTurbulenceTable, 12);
            Array.Copy(profile.OctaveSpreadScalingFactors, IntervalOcataveSpreadScalingFactors, 7);
            TurbulenceScalingSlope = profile.TurbulenceScalingSlope;
            PairReading = profile.PairReading;
            DissonantDyadFloor = profile.DissonantDyadFloor;
            DissonantDyadSlope = profile.DissonantDyadSlope;
            MaxConsonantIntervalIndex = profile.MaxConsonantIntervalIndex;

            Array.Copy(profile.RootIntervalRanking, IntervalRanking, 12);
            Array.Copy(profile.RootResonance, RootResonanceTable, 12);
            HarmonicAnalyzer.SelectedAnalyticBias = profile.AnalyticBias;
            HarmonicAnalyzer.SelectedRootMethod = profile.PreferredRootMethod;
            HarmonicAnalyzer.SelectedHindemithContext = profile.HindemithContext;
        }
    }
}

// Retained from the original file as a signpost: a psychoacoustic (frequency-based) roughness
// model was sketched but never wired in — the shipped model is purely table-driven.
//
//public static double CalculateRoughness(double f1, double f2, double I = 1.0, double C = 3.5)
//{
//          // I is the amplitude of the higher of the two notes
//          // B is a roughness function that depends on the beating frequency
//          // M is a masking function that depends on the frequency ratio
//          // C is a constant that scales the roughness value
//
//    double fr = Math.Abs(f2 - f1); // beating frequency
//    double f0 = (f1 + f2) / 2; // mean frequency
//    double Q = fr / f0; // frequency ratio
//    double M = Math.Exp(-0.5 * Math.Pow((Math.Log(Q) / Math.Log(2)) / 0.1, 2)); // masking function
//    double B = (1.22 * Math.Pow(fr, 0.67)) / (I * Math.Pow(f0, 0.1) + 1.22 * Math.Pow(fr, 0.67)); // roughness function
//    double R = I * B * M * C; // roughness value
//
//    return R;
//}
