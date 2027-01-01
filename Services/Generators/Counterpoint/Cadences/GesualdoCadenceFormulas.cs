using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>
    /// Gesualdo's own cadence formulas (ruling C204 thirtieth amendment, 2026-12-31, his "yes, count
    /// Gesualdo's own cadence formulas and give them to his style"), counted in his 107
    /// five-voice madrigals: the 495 suspension cadences, of all three kinds, lengths doubled. The
    /// rule that counted Palestrina's first kind (a rise of a semitone from a sharpened note onto a
    /// note of a minim or more) finds 1,343 places in these madrigals, most of them
    /// chromatic successions and no cadences, so the suspension cadences are counted here.
    /// <para>FOUR VOICES MADE OF FIVE. He has 82 such cadences with four voices sounding throughout and 214
    /// with five. Of each of the 214 one of the three other voices is left out: the one whose
    /// leaving takes the fewest notes from the two chords, a voice whose leaving takes one note more
    /// a quarter as often; the cadence then counts in parts. Tried on Palestrina, whose cadences are known
    /// in both settings, his five voices so made four differ from his own four voices by 13 to
    /// 22 cadences in 100, and the rising voice's place by 3 to 11.</para>
    /// <para>The formulas with a weight under 1, those in which the lowest voice comes from another note than
    /// the fifth or the second or stops before the arrival, and those with an altered degree are
    /// left out. In each library the degrees are those of <see cref="CadenceFormulaLine"/>.</para>
    /// <para>The counting tool and its tables:
    /// E:\ZylaphonX\ZylafaunResearchMaterial\Gesualdo measurements\tools\cadence formulas 2026-12-31.</para>
    /// </summary>
    public static class GesualdoCadenceFormulas
    {
        private static CadenceFormulaLine L(int under, int arrival) => new(under, arrival);
        /// <summary>The fourth held over the arrival, falling to the third.</summary>
        private static readonly CadenceFormulaLine FourthHeld = new(4, 4, Held: true, Fall: 3);
        private static CadenceFormulaArrangement A(RisingVoicePlace place, UpperVoiceLine upper, double count) => new(place, upper, count);
        private const RisingVoicePlace Highest = RisingVoicePlace.Highest;
        private const RisingVoicePlace Between = RisingVoicePlace.BetweenTheTwoOthers;
        private const RisingVoicePlace Below = RisingVoicePlace.BelowTheTwoOthers;
        private const UpperVoiceLine First = UpperVoiceLine.First;
        private const UpperVoiceLine Second = UpperVoiceLine.Second;
        private const UpperVoiceLine OnePitch = UpperVoiceLine.BothOnOnePitch;

        /// <summary>The voice rises from a sharpened note: 149 cadences; the 17 formulas hold 94 in
        /// 100 of them. Where the scale's own third is minor he has the major one at 86.</summary>
        public static CadenceFormulaLibrary RisesFromASharpenedNoteAllFour { get; } = new(
            CadenceFormulaKind.RisesFromASharpenedNote, CadenceFormulaVoices.AllFour, new CadenceFormula[]
            {
                new(63.1, L(5, 1), new[] { L(2, 3), L(5, 5) }, new[] { A(Between, First, 18.8), A(Highest, Second, 17.4), A(Below, Second, 15.8), A(Between, Second, 7.7), A(Highest, First, 3.4) }),
                new(17.2, L(5, 1), new[] { L(2, 1), L(5, 5) }, new[] { A(Highest, Second, 14.1), A(Below, First, 1.3), A(Highest, First, 0.8), A(Between, Second, 0.5), A(Between, First, 0.5) }),
                new(10.2, L(5, 1), new[] { L(2, 1), L(5, 3) }, new[] { A(Between, Second, 5.0), A(Highest, Second, 4.5), A(Below, Second, 0.7) }),
                new(9.8, L(5, 1), new[] { L(5, 3), L(5, 5) }, new[] { A(Between, First, 5.0), A(Highest, OnePitch, 4.2), A(Below, First, 0.3), A(Highest, First, 0.3) }),
                new(7.1, L(2, 1), new[] { L(2, 5), L(4, 3) }, new[] { A(Below, First, 3.4), A(Below, Second, 3.0), A(Highest, Second, 0.7) }),
                new(5.7, L(5, 1), new[] { L(2, 1), L(2, 3) }, new[] { A(Between, Second, 3.8), A(Below, First, 1.0), A(Highest, OnePitch, 0.7), A(Below, OnePitch, 0.2) }),
                new(4.3, L(5, 1), new[] { L(2, 5), L(5, 3) }, new[] { A(Highest, Second, 3.3), A(Below, Second, 1.0) }),
                new(3.7, L(2, 1), new[] { L(2, 3), L(4, 5) }, new[] { A(Highest, First, 2.0), A(Between, First, 1.7) }),
                new(3.3, L(2, 1), new[] { FourthHeld, L(4, 5) }, new[] { A(Highest, OnePitch, 2.0), A(Between, First, 0.9), A(Highest, First, 0.4) }),
                new(3.2, L(5, 1), new[] { L(2, 3), L(2, 5) }, new[] { A(Between, Second, 1.3), A(Highest, OnePitch, 1.0), A(Between, First, 0.9) }),
                new(2.5, L(2, 1), new[] { L(2, 5), FourthHeld }, new[] { A(Below, First, 2.1), A(Highest, Second, 0.4) }),
                new(2.4, L(2, 1), new[] { L(4, 3), L(4, 5) }, new[] { A(Between, First, 1.4), A(Highest, OnePitch, 1.0) }),
                new(2.0, L(2, 1), new[] { L(2, 6), FourthHeld }, new[] { A(Highest, Second, 2.0) }),
                new(2.0, L(2, 1), new[] { FourthHeld, L(4, 6) }, new[] { A(Highest, OnePitch, 1.0), A(Highest, First, 1.0) }),
                new(1.0, L(2, 1), new[] { L(2, 3), L(5, 6) }, new[] { A(Highest, Second, 1.0) }),
                new(1.0, L(2, 1), new[] { L(4, 3), L(4, 6) }, new[] { A(Between, First, 1.0) }),
                new(1.0, L(5, 1), new[] { L(2, 3), L(5, 3) }, new[] { A(Below, Second, 1.0) }),
            });

        /// <summary>The voice rises a semitone of the scale: 106 cadences; the 13 formulas hold
        /// 91 in 100.</summary>
        public static CadenceFormulaLibrary RisesASemitoneOfTheScaleAllFour { get; } = new(
            CadenceFormulaKind.RisesASemitoneOfTheScale, CadenceFormulaVoices.AllFour, new CadenceFormula[]
            {
                new(52.7, L(5, 1), new[] { L(2, 3), L(5, 5) }, new[] { A(Between, First, 26.1), A(Below, Second, 14.4), A(Highest, Second, 6.9), A(Highest, First, 4.4), A(Between, Second, 0.9) }),
                new(8.8, L(5, 1), new[] { L(2, 1), L(5, 5) }, new[] { A(Highest, Second, 8.2), A(Below, First, 0.5), A(Between, Second, 0.2) }),
                new(5.3, L(5, 1), new[] { L(2, 1), L(2, 3) }, new[] { A(Between, Second, 4.5), A(Below, First, 0.5), A(Highest, OnePitch, 0.3) }),
                new(4.7, L(2, 1), new[] { L(2, 5), L(4, 3) }, new[] { A(Below, First, 2.2), A(Below, Second, 2.0), A(Between, Second, 0.4) }),
                new(4.3, L(5, 1), new[] { L(5, 3), L(5, 5) }, new[] { A(Between, First, 3.8), A(Highest, OnePitch, 0.3), A(Highest, First, 0.2) }),
                new(4.0, L(5, 1), new[] { L(2, 1), L(5, 3) }, new[] { A(Between, Second, 3.7), A(Highest, Second, 0.3) }),
                new(3.6, L(5, 1), new[] { L(2, 5), L(5, 3) }, new[] { A(Below, Second, 1.6), A(Between, Second, 0.9), A(Below, First, 0.7), A(Highest, Second, 0.4) }),
                new(3.3, L(2, 1), new[] { L(4, 3), L(4, 5) }, new[] { A(Between, First, 2.3), A(Highest, OnePitch, 1.0) }),
                new(3.0, L(2, 1), new[] { FourthHeld, L(5, 6) }, new[] { A(Between, First, 3.0) }),
                new(2.7, L(5, 1), new[] { L(2, 3), L(2, 5) }, new[] { A(Between, First, 1.3), A(Below, First, 0.9), A(Between, Second, 0.4) }),
                new(1.7, L(2, 1), new[] { L(2, 6), FourthHeld }, new[] { A(Between, Second, 1.0), A(Below, Second, 0.7) }),
                new(1.4, L(2, 1), new[] { FourthHeld, L(4, 5) }, new[] { A(Highest, OnePitch, 1.0), A(Between, First, 0.4) }),
                new(1.0, L(2, 1), new[] { L(4, 3), L(5, 5) }, new[] { A(Between, First, 0.5), A(Below, Second, 0.5) }),
            });

        /// <summary>The voice rises a whole tone and the lowest voice falls a semitone: 38 cadences; the 11
        /// formulas hold 91 in 100. The third, where there is one, is the major one at 5 of 19.</summary>
        public static CadenceFormulaLibrary LowestVoiceFallsASemitoneAllFour { get; } = new(
            CadenceFormulaKind.LowestVoiceFallsASemitone, CadenceFormulaVoices.AllFour, new CadenceFormula[]
            {
                new(9.0, L(2, 1), new[] { L(4, 3), L(4, 5) }, new[] { A(Between, First, 6.3), A(Highest, OnePitch, 2.7) }),
                new(6.3, L(2, 1), new[] { FourthHeld, L(4, 6) }, new[] { A(Highest, OnePitch, 2.7), A(Between, First, 2.0), A(Below, OnePitch, 1.0), A(Highest, First, 0.7) }),
                new(4.8, L(2, 1), new[] { FourthHeld, L(4, 5) }, new[] { A(Between, First, 3.1), A(Highest, First, 1.0), A(Highest, OnePitch, 0.7) }),
                new(3.8, L(2, 1), new[] { FourthHeld, L(5, 6) }, new[] { A(Between, First, 2.0), A(Highest, Second, 1.0), A(Highest, First, 0.8) }),
                new(3.0, L(2, 1), new[] { L(4, 3), L(5, 6) }, new[] { A(Between, First, 3.0) }),
                new(2.0, L(2, 1), new[] { L(4, 3), L(4, 6) }, new[] { A(Between, First, 1.0), A(Between, Second, 1.0) }),
                new(1.7, L(2, 1), new[] { FourthHeld, L(7, 6) }, new[] { A(Highest, Second, 1.0), A(Between, First, 0.7) }),
                new(1.1, L(2, 1), new[] { FourthHeld, L(7, 5) }, new[] { A(Between, First, 0.7), A(Below, Second, 0.4) }),
                new(1.0, L(2, 1), new[] { L(4, 1), FourthHeld }, new[] { A(Highest, Second, 0.5), A(Between, Second, 0.3), A(Below, OnePitch, 0.2) }),
                new(1.0, L(2, 1), new[] { L(2, 6), L(4, 3) }, new[] { A(Below, Second, 1.0) }),
                new(1.0, L(2, 1), new[] { L(4, 1), L(4, 5) }, new[] { A(Highest, OnePitch, 0.5), A(Highest, Second, 0.3), A(Between, First, 0.2) }),
            }, ThirdRaisedShare: 0.26);

        // Three voices sounding throughout: 18 cadences of the first kind and 6 of the second, counted
        // together for both, and 4 of the third. Few, and no more are to be had.
        private static readonly CadenceFormula[] ThreeVoicesRisingASemitone =
        {
            new(9, L(2, 1), new[] { L(4, 3) }, new[] { A(Highest, First, 8), A(Below, First, 1) }),
            new(7, L(5, 1), new[] { L(2, 3) }, new[] { A(Below, First, 7) }),
            new(4, L(2, 1), new[] { L(4, 5) }, new[] { A(Highest, First, 4) }),
            new(3, L(5, 1), new[] { L(2, 1) }, new[] { A(Below, First, 3) }),
            new(1, L(2, 1), new[] { L(4, 6) }, new[] { A(Highest, First, 1) }),
        };

        public static CadenceFormulaLibrary RisesFromASharpenedNoteThreeVoices { get; } = new(
            CadenceFormulaKind.RisesFromASharpenedNote, CadenceFormulaVoices.ThreeThroughout, ThreeVoicesRisingASemitone);

        public static CadenceFormulaLibrary RisesASemitoneOfTheScaleThreeVoices { get; } = new(
            CadenceFormulaKind.RisesASemitoneOfTheScale, CadenceFormulaVoices.ThreeThroughout, ThreeVoicesRisingASemitone);

        public static CadenceFormulaLibrary LowestVoiceFallsASemitoneThreeVoices { get; } = new(
            CadenceFormulaKind.LowestVoiceFallsASemitone, CadenceFormulaVoices.ThreeThroughout, new CadenceFormula[]
            {
                new(3, L(2, 1), new[] { L(4, 3) }, new[] { A(Below, First, 3) }),
                new(1, L(2, 1), new[] { L(4, 5) }, new[] { A(Highest, First, 1) }),
            }, ThirdRaisedShare: 0.26);

        public static IReadOnlyList<CadenceFormulaLibrary> Libraries { get; } = new[]
        {
            RisesFromASharpenedNoteAllFour, RisesASemitoneOfTheScaleAllFour, LowestVoiceFallsASemitoneAllFour,
            RisesFromASharpenedNoteThreeVoices, RisesASemitoneOfTheScaleThreeVoices, LowestVoiceFallsASemitoneThreeVoices,
        };

        /// <summary>What the formulas are drawn and held by, fitted to his finished music with 96 pieces
        /// of four voices: some formulas are harder to sing than others and come through more seldom.
        /// A voice that stays on its note (the fifth, all but always) holds it over the arrival at
        /// 25 in 100 of his.</summary>
        public static CadenceFormulaFitting Fitting { get; } = new(
            LowestOnTheSecondWeightFactor: 2.6, HeldFourthWeightFactor: 8, FifthStaysWeightFactor: 7,
            HeldOnOverTheArrivalShare: 0.4, HeldOnThroughTheArrivalBarShare: 0.5,
            StepDownToTheGoalWeightFactor: 2.5, AnyPlaceWhereNoneFits: true,
            FourthHeldAfterTheSearchShare: 0.9, FifthHeldAfterTheSearchShare: 0.22);
    }
}
