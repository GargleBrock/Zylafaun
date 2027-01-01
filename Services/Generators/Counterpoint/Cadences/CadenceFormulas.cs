using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Services.Generators.Counterpoint.Cadences
{
    /// <summary>The kind of cadence a library of formulas belongs to (ruling C188 fourth
    /// amendment, 2026-12-13). Values are data of a style: append-only.</summary>
    public enum CadenceFormulaKind
    {
        /// <summary>The rising voice rises a semitone from a sharpened note (goals D, G,
        /// A).</summary>
        RisesFromASharpenedNote = 0,
        /// <summary>The rising voice rises a semitone the scale has, no sharp (goals C, F,
        /// B flat).</summary>
        RisesASemitoneOfTheScale = 1,
        /// <summary>The rising voice rises a whole tone and the lowest voice falls a
        /// semitone onto the goal (goals E, A, D).</summary>
        LowestVoiceFallsASemitone = 2,
    }

    /// <summary>Which voices sound at the cadence a library's formulas are for (ruling C188
    /// fifth amendment). Append-only.</summary>
    public enum CadenceFormulaVoices
    {
        AllFour = 0,
        ThreeThroughout = 1,
        OneStopsBeforeTheArrival = 2,
        OneEntersAtTheArrival = 3,
    }

    /// <summary>Where the rising voice lies among the three voices above the lowest
    /// (ruling C188 second amendment).</summary>
    public enum RisingVoicePlace { Highest = 0, BetweenTheTwoOthers = 1, BelowTheTwoOthers = 2 }

    /// <summary>Which of a formula's two other lines the upper of the two other voices
    /// takes; <see cref="BothOnOnePitch"/>: the two begin on one pitch.</summary>
    public enum UpperVoiceLine { First = 0, Second = 1, BothOnOnePitch = 2 }

    /// <summary>
    /// One voice's line in a formula (ruling C188 first and third amendments): its note
    /// under the note before the goal, its note at the arrival and, where it holds its note
    /// over the arrival, the note it falls to a minim later. Each note is a degree counted
    /// from the goal's note: 1 the goal's note, 2 the note above it (a whole tone; a semitone
    /// in the kind <see cref="CadenceFormulaKind.LowestVoiceFallsASemitone"/>), 3 the third
    /// (major or minor is decided at the cadence, from the scale), 4 the fourth, 5 the
    /// fifth, 6 the sixth (a fourth above the third), 7 the seventh; 0 = the voice is silent
    /// there (fifth amendment).
    /// </summary>
    /// <param name="Held">The note under the note before the goal is held over the arrival
    /// (<paramref name="Arrival"/> is then the same degree).</param>
    /// <param name="Fall">Where <paramref name="Held"/>: the degree the held note falls to
    /// a minim after the arrival (0 = none).</param>
    public sealed record CadenceFormulaLine(int Under, int Arrival, bool Held = false, int Fall = 0);

    /// <summary>One way Palestrina's voices take a formula's lines, with his count of it
    /// (ruling C188 second amendment).</summary>
    public sealed record CadenceFormulaArrangement(RisingVoicePlace Place, UpperVoiceLine Upper, double Count);

    /// <summary>
    /// One cadence formula (ruling C188): what the lowest voice and each other voice sing
    /// while a voice rises onto the goal's note. The rising voice's own notes are no part of
    /// it.
    /// </summary>
    /// <param name="Weight">The formula's weight in the draw; as shipped, Palestrina's count
    /// of it. 0 = never drawn.</param>
    /// <param name="Arrangements">His arrangements of it. A formula with none (one the user
    /// added) takes every arrangement at equal shares (sixth amendment).</param>
    public sealed record CadenceFormula(
        double Weight,
        CadenceFormulaLine Lowest,
        IReadOnlyList<CadenceFormulaLine> Others,
        IReadOnlyList<CadenceFormulaArrangement> Arrangements);

    /// <summary>A library of formulas: those of one kind of cadence with one set of voices
    /// sounding (ruling C188 fourth and fifth amendments).</summary>
    /// <param name="ThirdRaisedShare">Where the scale's own third above the goal is minor: the share of
    /// this library's cadences at which the formula's third is the major one. Null = the style's
    /// "Cadence formula third raised share".</param>
    public sealed record CadenceFormulaLibrary(
        CadenceFormulaKind Kind,
        CadenceFormulaVoices Voices,
        IReadOnlyList<CadenceFormula> Formulas,
        double? ThirdRaisedShare = null);

    /// <summary>
    /// Palestrina's libraries (ruling C188, 2026-12-13), counted from his 499 four-voice
    /// movements. BUILT SO FAR: the first kind of cadence with all four voices sounding:
    /// 1,487 cadences in which a voice rises a semitone from C sharp, F sharp or G sharp onto
    /// a note of a minim or more, the goal stands in the lowest voice at the arrival and all
    /// four voices sound under the sharpened note. They hold 157 formulas with the kind of
    /// third left out; the twelve here hold 1,333 of them (89.6%), the thirteenth has 13.
    /// The counting rules: the lowest voice is the one lowest in pitch under the sharpened
    /// note (the one lower at the arrival where two share that pitch); a voice's two notes
    /// are read half a crotchet before the arrival and at the arrival; a formula's two other
    /// lines stand in the order of their degrees; an arrangement is counted by pitch, not by
    /// the voices' order in the score.
    /// </summary>
    public static class PalestrinaCadenceFormulas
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

        /// <summary>The first kind of cadence, all four voices sounding. On D, the rising
        /// voice singing D, C sharp, D: the first formula is lowest voice A to D, one voice E
        /// to F sharp or F, one voice staying on A.</summary>
        public static CadenceFormulaLibrary RisesFromASharpenedNoteAllFour { get; } = new(
            CadenceFormulaKind.RisesFromASharpenedNote, CadenceFormulaVoices.AllFour, new CadenceFormula[]
            {
                new(469, L(5, 1), new[] { L(2, 3), L(5, 5) }, new[]
                {
                    A(Below, Second, 172), A(Highest, Second, 161), A(Between, First, 99),
                    A(Below, First, 22), A(Between, Second, 13), A(Highest, First, 2),
                }),
                new(201, L(5, 1), new[] { L(2, 1), L(5, 5) }, new[]
                {
                    A(Highest, Second, 163), A(Below, Second, 16), A(Between, First, 11),
                    A(Between, Second, 8), A(Below, First, 2), A(Highest, First, 1),
                }),
                new(186, L(2, 1), new[] { FourthHeld, L(4, 5) }, new[]
                {
                    A(Between, First, 115), A(Highest, OnePitch, 69), A(Highest, First, 2),
                }),
                new(146, L(2, 1), new[] { L(4, 3), L(4, 5) }, new[]
                {
                    A(Between, First, 103), A(Highest, OnePitch, 33), A(Highest, First, 10),
                }),
                new(122, L(5, 1), new[] { L(2, 1), L(5, 3) }, new[]
                {
                    A(Highest, Second, 74), A(Between, Second, 26), A(Below, Second, 19), A(Between, First, 3),
                }),
                new(58, L(2, 1), new[] { L(2, 3), L(4, 5) }, new[]
                {
                    A(Between, First, 44), A(Highest, Second, 12), A(Highest, First, 1), A(Below, First, 1),
                }),
                new(40, L(2, 1), new[] { FourthHeld, L(5, 6) }, new[]
                {
                    A(Below, Second, 20), A(Between, First, 8), A(Below, First, 7),
                    A(Between, Second, 3), A(Highest, Second, 2),
                }),
                new(30, L(5, 1), new[] { L(2, 1), L(2, 3) }, new[]
                {
                    A(Below, Second, 10), A(Highest, OnePitch, 8), A(Between, Second, 6),
                    A(Below, OnePitch, 3), A(Below, First, 2), A(Between, First, 1),
                }),
                new(27, L(2, 1), new[] { L(2, 5), L(4, 3) }, new[]
                {
                    A(Below, Second, 16), A(Below, First, 9), A(Between, Second, 1), A(Highest, Second, 1),
                }),
                new(22, L(2, 1), new[] { FourthHeld, L(4, 6) }, new[]
                {
                    A(Below, First, 9), A(Below, OnePitch, 5), A(Between, First, 3),
                    A(Highest, OnePitch, 3), A(Between, Second, 2),
                }),
                new(18, L(5, 1), new[] { L(2, 1), L(4, 3) }, new[]
                {
                    A(Highest, Second, 13), A(Below, Second, 5),
                }),
                new(14, L(2, 1), new[] { L(2, 3), L(4, 3) }, new[]
                {
                    A(Below, First, 10), A(Below, Second, 4),
                }),
            });

        /// <summary>The first kind of cadence with THREE voices sounding throughout: one voice
        /// rests under the sharpened note and at the arrival (ruling C188 fifth amendment).
        /// 478 of his cadences, 21 formulas of the lowest sounding voice and the one other
        /// voice; the seven here hold 438 (91.6%). In an arrangement the rising voice is
        /// above the other voice (<see cref="RisingVoicePlace.Highest"/>) or below it
        /// (<see cref="RisingVoicePlace.BelowTheTwoOthers"/>). On D: the first formula is
        /// lowest voice A to D, the other voice E to F sharp or F, above the rising
        /// voice.</summary>
        public static CadenceFormulaLibrary RisesFromASharpenedNoteThreeVoices { get; } = new(
            CadenceFormulaKind.RisesFromASharpenedNote, CadenceFormulaVoices.ThreeThroughout, new CadenceFormula[]
            {
                new(105, L(5, 1), new[] { L(2, 3) }, new[] { A(Below, First, 93), A(Highest, First, 12) }),
                new(99, L(2, 1), new[] { L(4, 3) }, new[] { A(Below, First, 86), A(Highest, First, 13) }),
                new(83, L(5, 1), new[] { L(2, 1) }, new[] { A(Below, First, 65), A(Highest, First, 18) }),
                new(61, L(2, 1), new[] { FourthHeld }, new[] { A(Below, First, 52), A(Highest, First, 9) }),
                new(39, L(2, 1), new[] { L(2, 3) }, new[] { A(Below, First, 39) }),
                new(34, L(2, 1), new[] { L(4, 5) }, new[] { A(Highest, First, 34) }),
                new(17, L(5, 1), new[] { L(5, 5) }, new[] { A(Below, First, 9), A(Highest, First, 8) }),
            });

        /// <summary>Every library counted so far.</summary>
        public static IReadOnlyList<CadenceFormulaLibrary> Libraries { get; } =
            new[] { RisesFromASharpenedNoteAllFour, RisesFromASharpenedNoteThreeVoices };

        /// <summary>Where the rising voice lies among the three voices above the lowest, at
        /// his 1,487 cadences: the highest 39.8%, between the two others 33.2%, below them
        /// 27.0% (the program before ruling C188: 83.2%, 15.4%, 1.4%).</summary>
        public static IReadOnlyList<double> RisingVoicePlaceShares { get; } = new[] { 0.398, 0.332, 0.270 };

        /// <summary>With three voices sounding, at his 478 such cadences: the rising voice above
        /// the one other voice 22.4%, below it 77.6%.</summary>
        public static IReadOnlyList<double> RisingVoicePlaceSharesThreeVoices { get; } = new[] { 0.224, 0.776 };
    }

    /// <summary>
    /// The figures a style's formulas are drawn and held by, where they are not those fitted to
    /// Palestrina (ruling C204 thirtieth amendment, 2026-12-31: what was fitted to one composer does not
    /// act in another's style, C223). As they stand here nothing is added to a library's own weights
    /// and no note is held over an arrival but the fourth a formula holds.
    /// </summary>
    /// <param name="LowestOnTheSecondWeightFactor">The factor on the weight of a formula whose lowest
    /// voice comes from the second.</param>
    /// <param name="HeldFourthWeightFactor">The same of a formula one of whose lines holds the
    /// fourth over the arrival.</param>
    /// <param name="FifthStaysWeightFactor">The same of a formula whose lowest voice stands on the
    /// fifth and one of whose other lines stays on it.</param>
    /// <param name="StepDownToTheGoalWeightFactor">The same of a formula one of whose other lines goes
    /// from the second down to the goal.</param>
    /// <param name="AnyPlaceWhereNoneFits">Where no formula of the rising voice's place fits, one of
    /// another place is drawn.</param>
    /// <param name="HeldOnOverTheArrivalShare">The share of the lines that stay on their note at which
    /// the voice may hold it over the arrival.</param>
    /// <param name="HeldOnThroughTheArrivalBarShare">Of those, the share held to the end of the
    /// arrival's bar; the others last a minim into it.</param>
    /// <param name="FourthHeldAfterTheSearchShare">In the finished piece: the share of the places where a
    /// voice falls from the fourth to the third at an arrival at which the fourth is held a minim
    /// longer.</param>
    /// <param name="FifthHeldAfterTheSearchShare">The same where a voice strikes the fifth again at an
    /// arrival: written as one held note.</param>
    public sealed record CadenceFormulaFitting(
        double LowestOnTheSecondWeightFactor = 1, double HeldFourthWeightFactor = 1, double FifthStaysWeightFactor = 1,
        double HeldOnOverTheArrivalShare = 0, double HeldOnThroughTheArrivalBarShare = 0,
        double StepDownToTheGoalWeightFactor = 1, bool AnyPlaceWhereNoneFits = false,
        double FourthHeldAfterTheSearchShare = 0, double FifthHeldAfterTheSearchShare = 0);

    /// <summary>
    /// Ruling C188 (2026-12-13, his "one whole formula from a library", and "yes, build the
    /// four-voice cadence plan as recorded"), ON A SWITCH, 0 AS SHIPPED. Until this ruling a
    /// cadence's plan fixed the rising voice's notes and the lowest voice's two notes and
    /// left the two other voices free; the chord under the sharpened note was then
    /// Palestrina's commonest one at 15.4% of the cadences against his 56.5%, and the three
    /// lower voices sang one note name at 10.3% against his 0.8%.
    /// <para>THIS PASS reads every cadence plan handed to the search. At the style's share of
    /// the cadences of the first kind (a voice rises a semitone from a sharpened note onto
    /// the goal, the lowest sounding voice arriving on the goal's note) it draws WHICH VOICE
    /// RISES, by its place among the voices above the lowest at Palestrina's shares, and ONE
    /// FORMULA WITH ITS ARRANGEMENT for the other voices, among those that fit that place,
    /// by Palestrina's counts and the formulas' weights. A place whose voice another plan
    /// holds or whose range does not hold the rising voice's notes gives place to the next
    /// by share; a formula whose notes do not lie in the voices' ranges or in the mode gives
    /// place to the next drawn. It then fixes each of those voices' notes at the formula's
    /// moments: its note under the sharpened note, its note at the arrival and, where it
    /// holds a fourth over the arrival, the third it falls to a minim later. Major or minor
    /// third is decided here: the scale's own third, raised to major at the style's share
    /// where the scale's is minor.</para>
    /// <para>WHERE ONE VOICE RESTS through the bar of the sharpened note and the bar of the
    /// arrival (a rest another plan gives it), the formula is drawn from the library for
    /// three voices (fifth amendment): the lowest sounding voice and one other.</para>
    /// <para>ALL THREE KINDS since ruling C204 thirtieth amendment (2026-12-31): a cadence takes a
    /// formula where the style holds a library for its kind. Palestrina's hold the first kind
    /// alone; Gesualdo's (<see cref="GesualdoCadenceFormulas"/>) hold the three.</para>
    /// <para>The rising voice's own notes stay as the plan has them, an octave or two lower
    /// where another voice takes them. NOT DONE BY THIS PASS YET (the build's later parts):
    /// the piece's last cadence (it keeps its own procedure, rulings C143 to C150), a rise of a
    /// whole tone over a lowest voice that does not fall a semitone, a cadence at which a voice stops before the arrival or enters
    /// at it, one at which a point's entry or another cadence plan holds a voice's bars, and
    /// pieces of other than four generated voices.</para>
    /// <para>A pure function of the plans and the line (ruling D78).</para>
    /// </summary>
    public static class CadenceFormulaPlanner
    {
        private const long Semibreve = (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        /// <summary>Test switch (not per thread): the voice that rises stays the one the
        /// cadence's plan names, whatever shares the options hold.</summary>
        internal static bool ProbeRisingVoiceStays;

        /// <summary>Test tap: a cadence for which no formula fits.</summary>
        [ThreadStatic] internal static Action<string>? ProbeNoFormulaFits;
        /// <summary>Test hook: told the arrival (in semibreves), the kind and the formula of each cadence planned.</summary>
        [ThreadStatic] internal static Action<string>? ProbeFormulaPlanned;

        /// <summary>Test switch: these figures in place of a style's own.</summary>
        [ThreadStatic] internal static CadenceFormulaFitting? ProbeFitting;

        /// <summary>Test switch (not per thread): no formula for three voices; a cadence at
        /// which a voice rests is left as it was.</summary>
        internal static bool ProbeFourVoicesOnly;

        /// <summary>Test switch (not per thread): a cadence at which a point's entry fixes a
        /// voice's notes is left as it was (no formula drawn to agree with them).</summary>
        internal static bool ProbeNoEntryAgreement;

        /// <summary>Test switch (not per thread): the lowest voice's part is left as the
        /// cadence's plan has it (a formula is drawn only where its lowest line is that
        /// plan's).</summary>
        internal static bool ProbeLowestVoiceAsPlanned;
        /// <summary>Test switch (not per thread): the formula is drawn by the place the rising
        /// voice takes, not by the place drawn for it.</summary>
        internal static bool ProbeFormulaByThePlaceTaken;

        /// <summary>2026-12-14, fitted (his order to bring the chord under the sharpened note to
        /// Palestrina's rate without losing the lowest voice's own figures): the factor on
        /// the weight of a formula whose lowest voice comes from the second. At three
        /// cadences in four one voice sings a soggetto's entry through the cadence and the
        /// formula must agree with its notes; the formulas with the lowest voice on the
        /// second (the others on the fourth) seldom do (4 until 2026-12-16, when the fifth that
        /// stays was given its own factor below), and at factor 1 they are drawn at
        /// 25 in 100 where the library holds 37. [DESIGNER] fitted, see ruling C188 eighth
        /// amendment.</summary>
        internal static double LowestOnTheSecondWeightFactor = 6.0;
        /// <summary>Ruling C188 tenth amendment: the factor on the weight of a formula one of
        /// whose lines holds the fourth over the arrival. [DESIGNER] fitted: at 3 the chord
        /// under the sharpened note "lowest voice on the second, the others on the fourth and
        /// the fourth" stands at 21.7 in 100 (Palestrina 24.2); the finished pieces still hold
        /// the fourth at 3.6 in 100 cadences against his 13.7, see the ruling.</summary>
        internal static double HeldFourthWeightFactor = 3.0;
        /// <summary>Ruling C188 twelfth amendment (2026-12-16): the factor on the weight of a formula
        /// whose lowest voice stands on the fifth and one of whose other lines stays on the fifth
        /// (Palestrina strikes or holds the fifth there at 49 in 100 cadences). [DESIGNER] fitted.</summary>
        internal static double FifthStaysWeightFactor = 2.0;

        /// <summary>Ruling C188 tenth amendment (2026-12-14, his "change the search so a voice
        /// can hold over the arrival at a rate and in a way that matches Palestrina's"): the
        /// share of the formula lines that stay on one note (the fifth to the fifth, mostly)
        /// at which the voice may HOLD that note over the arrival (the search then prefers the
        /// held note to one struck again).
        /// Palestrina: 305 of his 725 such lines hold (42 in 100). [DESIGNER] fitted to the
        /// finished pieces: fewer than half the notes that may be held are held when the
        /// search ends, so at 1 the pieces hold the fifth at 10.2 in 100 cadences against
        /// his 20.5 (at 0.42: about 4 in 100), see the ruling.</summary>
        internal static double HeldOnOverTheArrivalShare = 1.0;
        /// <summary>Of those held notes, the share held to the end of the arrival's bar; the
        /// others last a minim into it. Palestrina: of his fifths held on, about 55 in 100
        /// last a semibreve or more after the arrival. [DESIGNER] fitted: at 0.7 the finished
        /// pieces' held fifths last so at 48 in 100 (the long ones are given up more often).</summary>
        internal static double HeldOnThroughTheArrivalBarShare = 0.7;

        /// <param name="Share">The share of the cadences a formula is drawn for (0 = none:
        /// the switch; 1 = wherever one fits).</param>
        /// <param name="ThirdRaisedShare">Where the scale's own third above the goal is minor:
        /// the share of the cadences at which the third of the formula is the major one.
        /// Palestrina, before a movement's last four semibreves: 25% (goal D without a flat
        /// 35%, G with one flat 23%, A 18%, D with one flat 13%).</param>
        /// <param name="AlreadyOnItsNoteShare">The share of the lower voices' notes under the
        /// sharpened note that fill the bar (the voice is on its note before the sharpened
        /// note is struck); the others are struck with the sharpened note. Palestrina: his
        /// lowest voice is there already at 81% of the suspension cadences, each lower voice
        /// at 76%.</param>
        /// <param name="RisingVoicePlaceShares">The shares at which the rising voice is the
        /// highest of the three voices above the lowest, the one between the two others, the
        /// one below them. Null = it stays the voice the cadence's plan names.</param>
        /// <param name="RisingVoicePlaceSharesThreeVoices">With three voices sounding: the
        /// shares at which the rising voice is above the one other voice, and below
        /// it.</param>
        /// <param name="Fitting">The figures the formulas are drawn and held by. Null = those
        /// fitted to Palestrina (the switches above).</param>
        /// <param name="PhrasesWithoutAFormula">Phrases whose cadences are given no formula (the search
        /// could not go on there with one). Null = none.</param>
        public sealed record Options(
            double Share,
            IReadOnlyList<CadenceFormulaLibrary> Libraries,
            double ThirdRaisedShare = 0.25,
            double AlreadyOnItsNoteShare = 0.78,
            IReadOnlyList<double>? RisingVoicePlaceShares = null,
            IReadOnlyList<double>? RisingVoicePlaceSharesThreeVoices = null,
            CadenceFormulaFitting? Fitting = null,
            IReadOnlyCollection<int>? PhrasesWithoutAFormula = null);

        /// <summary>What the pass did, for the Inspector and the probes.</summary>
        /// <param name="Cadences">Phrases' cadence plans with a rising voice.</param>
        /// <param name="Planned">Given a formula; <paramref name="PlannedWithThreeVoices"/> of
        /// them one for three voices.</param>
        /// <param name="OtherKind">The rising voice does not rise a semitone from a sharpened
        /// note onto its closing tone (another kind of cadence, or an evaded one).</param>
        /// <param name="LowestVoiceNotOnTheGoal">The lowest sounding voice is planned to
        /// arrive on another note than the goal's, or its range holds none for it.</param>
        /// <param name="AVoiceHeld">A point's entry or another cadence plan holds the bars of
        /// one of the voices, two voices rest, a voice rests in one of the two bars only, or
        /// the rising voice itself rests.</param>
        /// <param name="NoFormulaFits">No formula's notes lie in the voices' ranges and the
        /// mode.</param>
        /// <param name="ThirdsRaised">Of <paramref name="Planned"/>: with the third raised to
        /// major.</param>
        /// <param name="ByFormula">Of the four-voice formulas planned: by the formula's place
        /// in its library; <paramref name="ByFormulaThreeVoices"/> the same for three
        /// voices.</param>
        /// <param name="ByPlace">Of <paramref name="Planned"/>: by the rising voice's place
        /// (the highest; between the two others; below the other or others).</param>
        /// <param name="RisingVoiceMoved">Of <paramref name="Planned"/>: the rising voice's
        /// notes were given to another voice than the plan named.</param>
        /// <param name="HeldVoicesResting">Of the three other voices of the cadences that
        /// passed the draw, as their plans stood: those that rest in the bar of the sharpened
        /// note or of the arrival; <paramref name="HeldVoicesSingingAnEntry"/> those for
        /// which a point's entry fixes a tone or a rhythm there;
        /// <paramref name="HeldVoicesInAnotherCadencePlan"/> those another cadence plan
        /// holds there.</param>
        /// <param name="CadencesByVoicesHeld">Those cadences by the number of their three
        /// other voices so held (0 to 3).</param>
        /// <param name="PlannedWithAVoiceEntering">Of <paramref name="PlannedWithThreeVoices"/>: the
        /// silent voice enters at the arrival with a point's entry.
        /// <paramref name="PlannedAgreeingWithAnEntry"/>: of the four-voice formulas, those drawn
        /// to agree with the notes a point's entry fixes for one voice.</param>
        /// <param name="ByKind">Of <paramref name="Planned"/>: by the kind of cadence. The counts
        /// by formula are of the first kind alone.</param>
        public sealed record Tally(
            int Cadences, int Planned, int OtherKind, int PieceEnd, int LowestVoiceNotOnTheGoal, int NotDrawn,
            int AVoiceHeld, int NoFormulaFits, int ThirdsRaised, IReadOnlyList<int> ByFormula, IReadOnlyList<int> ByPlace,
            int RisingVoiceMoved = 0, int HeldVoicesResting = 0, int HeldVoicesSingingAnEntry = 0,
            int HeldVoicesInAnotherCadencePlan = 0, IReadOnlyList<int>? CadencesByVoicesHeld = null,
            int PlannedWithThreeVoices = 0, IReadOnlyList<int>? ByFormulaThreeVoices = null,
            int PlannedWithAVoiceEntering = 0, int PlannedAgreeingWithAnEntry = 0, int PartsForOtherVoices = 0,
            IReadOnlyList<int>? ByKind = null);

        private static readonly Tally Nothing = new(0, 0, 0, 0, 0, 0, 0, 0, 0, Array.Empty<int>(), Array.Empty<int>());

        private enum Holder { None = 0, AnotherCadencePlan = 1, AnEntrysTones = 2, ARest = 3 }

        /// <summary>The plans with the formulas' notes fixed; the same list where nothing is
        /// changed.</summary>
        public static (IReadOnlyList<CadencePlanEntry> Plans, Tally Tally) Plan(
            IReadOnlyList<CadencePlanEntry>? plans,
            IReadOnlyList<VoiceEvent> given,
            IReadOnlyList<(ulong Start, ulong End)> phrases,
            IReadOnlyList<FreeVoiceSlotSpec> freeSlots,
            ModeContext mode,
            Options options,
            IReadOnlyList<Imitation.ImitationPlanEntry>? imitationPlans = null,
            IReadOnlyList<Texture.SeamPlanEntry>? seamPlans = null,
            long seed = 0)
        {
            var list = plans ?? Array.Empty<CadencePlanEntry>();
            if (list.Count == 0 || options.Share <= 0 || freeSlots.Count != 4
                || freeSlots.Any(s => s.Species != SpeciesLevel.Florid))
                return (list, Nothing);
            CadenceFormulaLibrary? LibraryFor(CadenceFormulaKind kind, CadenceFormulaVoices voices) =>
                ProbeFourVoicesOnly && voices != CadenceFormulaVoices.AllFour ? null
                    : options.Libraries.FirstOrDefault(l => l.Kind == kind && l.Voices == voices && l.Formulas.Count > 0);
            if (!options.Libraries.Any(l => l.Formulas.Count > 0
                && l.Voices is CadenceFormulaVoices.AllFour or CadenceFormulaVoices.ThreeThroughout)) return (list, Nothing);
            double lowestOnTheSecondFactor = options.Fitting?.LowestOnTheSecondWeightFactor ?? LowestOnTheSecondWeightFactor,
                heldFourthFactor = options.Fitting?.HeldFourthWeightFactor ?? HeldFourthWeightFactor,
                fifthStaysFactor = options.Fitting?.FifthStaysWeightFactor ?? FifthStaysWeightFactor,
                heldOnShare = options.Fitting?.HeldOnOverTheArrivalShare ?? HeldOnOverTheArrivalShare,
                heldThroughShare = options.Fitting?.HeldOnThroughTheArrivalBarShare ?? HeldOnThroughTheArrivalBarShare,
                stepDownFactor = options.Fitting?.StepDownToTheGoalWeightFactor ?? 1.0;
            bool anyPlace = options.Fitting?.AnyPlaceWhereNoneFits ?? false;

            double Centre(int slot) => (freeSlots[slot].Window.Lowest + freeSlots[slot].Window.Highest) / 2.0;
            var byCentre = Enumerable.Range(0, freeSlots.Count).OrderByDescending(Centre).ToList();
            int lastPhrase = Math.Max(1, phrases.Count) - 1;
            static int Pc(int pitch) => ((pitch % 12) + 12) % 12;

            // What holds a bar for a voice beside the cadence's own plan: a rest (of another
            // cadence plan, before a point's entry, at a seam), a tone or a rhythm of a point's
            // entry, or a tone or a rhythm of another cadence plan.
            Holder HeldBy(CadencePlanEntry own, int slot, int g)
            {
                var found = Holder.None;
                foreach (var entry in list)
                {
                    if (ReferenceEquals(entry, own)) continue;
                    foreach (var vp in entry.Voices)
                    {
                        if (vp.Slot != slot) continue;
                        if (vp.RestGiven is { } rests && rests.Contains(g)) return Holder.ARest;
                        if (vp.Shapes.Any(s => s.GivenIndex == g) || vp.Pins.Any(pin => pin.GivenIndex == g))
                            found = Holder.AnotherCadencePlan;
                    }
                }
                if (imitationPlans is not null)
                    foreach (var point in imitationPlans)
                        foreach (var e in point.Entries)
                        {
                            if (e.Slot != slot) continue;
                            if (e.EntryGivenIndex > g && e.RestFromGivenIndex(point.FirstGivenIndex) <= g) return Holder.ARest;
                            if (e.Shapes.Any(s => s.GivenIndex == g) || e.Pins.Any(pin => pin.GivenIndex == g))
                                found = Holder.AnEntrysTones;
                        }
                if (seamPlans is not null)
                    foreach (var seam in seamPlans)
                        if (seam.RestingSlots.Contains(slot) && seam.RestFromGivenIndex <= g && g < seam.RestEntryGivenIndex)
                            return Holder.ARest;
                return found;
            }

            int cadences = 0, planned = 0, plannedThree = 0, otherKind = 0, pieceEnd = 0, noLowest = 0, notDrawn = 0, held = 0,
                noneFits = 0, raisedCount = 0, moved = 0, heldResting = 0, heldEntry = 0, heldCadence = 0, plannedEntering = 0, plannedAgreeing = 0, otherParts = 0;
            const CadenceFormulaKind firstKind = CadenceFormulaKind.RisesFromASharpenedNote;
            var byFormula = new int[LibraryFor(firstKind, CadenceFormulaVoices.AllFour)?.Formulas.Count ?? 0];
            var byFormulaThree = new int[LibraryFor(firstKind, CadenceFormulaVoices.ThreeThroughout)?.Formulas.Count ?? 0];
            var byKind = new int[3];
            var byPlace = new int[3];
            var byVoicesHeld = new int[4];
            var result = new List<CadencePlanEntry>(list.Count);
            bool changed = false;
            foreach (var entry in list)
            {
                var rewritten = Rewrite(entry);
                if (!ReferenceEquals(rewritten, entry)) changed = true;
                result.Add(rewritten);
            }
            var tally = new Tally(cadences, planned, otherKind, pieceEnd, noLowest, notDrawn, held, noneFits, raisedCount,
                byFormula, byPlace, moved, heldResting, heldEntry, heldCadence, byVoicesHeld, plannedThree, byFormulaThree,
                plannedEntering, plannedAgreeing, otherParts, byKind);
            return (changed ? result : list, tally);

            CadencePlanEntry Rewrite(CadencePlanEntry entry)
            {
                if (entry.LineEnding || entry.BetweenWrittenVoices) return entry;
                var rising = entry.Voices.FirstOrDefault(vp =>
                    vp.Role == CadenceRole.Cantizans && vp.Pins.Any(pin => pin.ClosingTone));
                if (rising is null) return entry;
                cadences++;
                var closePin = rising.Pins.Last(pin => pin.ClosingTone);
                int last = closePin.GivenIndex, penult = last - 1;
                var before = rising.Pins.Where(pin => !pin.ClosingTone && pin.GivenIndex == penult).ToList();
                if (penult < 0 || last >= given.Count || before.Count == 0) { otherKind++; return entry; }
                var subPin = before[^1];
                CadenceFormulaKind? kindHere = (closePin.Pitch - subPin.Pitch) switch
                {
                    1 when !mode.IsInMode(subPin.Pitch) => CadenceFormulaKind.RisesFromASharpenedNote,
                    1 => CadenceFormulaKind.RisesASemitoneOfTheScale,
                    2 when mode.IsInMode(closePin.Pitch + 1) => CadenceFormulaKind.LowestVoiceFallsASemitone,
                    _ => null,
                };
                var forFour = kindHere is { } ofFour ? LibraryFor(ofFour, CadenceFormulaVoices.AllFour) : null;
                var forThree = kindHere is { } ofThree ? LibraryFor(ofThree, CadenceFormulaVoices.ThreeThroughout) : null;
                if (kindHere is not { } kind || (forFour is null && forThree is null) || !byCentre.Contains(rising.Slot)
                    || rising.Slot == byCentre[^1])
                { otherKind++; return entry; }
                bool fallsASemitone = kind == CadenceFormulaKind.LowestVoiceFallsASemitone;
                if (entry.Phrase >= lastPhrase) { pieceEnd++; return entry; }
                if (LineEndingClosePlanner.Roll(seed, last, 0, 0x188A) >= options.Share
                    || options.PhrasesWithoutAFormula?.Contains(entry.Phrase) == true) { notDrawn++; return entry; }

                // What holds each of the three other voices, as the plans stand; a voice that
                // rests through both bars is silent at this cadence.
                int voicesHeld = 0;
                var resting = new List<int>();
                bool heldOtherwise = false;
                // A voice whose notes there a point's entry fixes (it states a soggetto across
                // the cadence): the formula drawn must agree with those notes, and the voice
                // is given no part of it. One such voice at most, and not the lowest.
                int entrySlot = -1;
                int enteringSlot = -1;
                int? entryUnder = null, entryArrival = null;
                foreach (int slot in byCentre.Where(s => s != rising.Slot))
                {
                    var atPenult = HeldBy(entry, slot, penult);
                    var atLast = HeldBy(entry, slot, last);
                    var by = (Holder)Math.Max((int)atPenult, (int)atLast);
                    if (by == Holder.None) continue;
                    voicesHeld++;
                    if (by == Holder.ARest) heldResting++;
                    else if (by == Holder.AnEntrysTones) heldEntry++;
                    else heldCadence++;
                    if (atPenult == Holder.ARest && atLast == Holder.ARest) resting.Add(slot);
                    // A voice that rests under the sharpened note and enters at the arrival with
                    // a point's entry: silent for the formula (the library for three voices),
                    // its entering note to be a note of the arrival's chord (the goal's note, its
                    // fifth or its third; the goal's note alone where it is the lowest voice).
                    else if (atPenult == Holder.ARest && atLast == Holder.AnEntrysTones && !ProbeNoEntryAgreement
                        && enteringSlot < 0 && EntryTones(slot, false, true) is (_, int entering)
                        && (Pc(entering - closePin.Pitch) is 0 || (slot != byCentre[^1] && Pc(entering - closePin.Pitch) is 3 or 4 or 7)))
                    {
                        enteringSlot = slot;
                        resting.Add(slot);
                        if (Pc(entering - closePin.Pitch) is 3 or 4) entryArrival = entering;
                    }
                    else if (by == Holder.AnEntrysTones && !ProbeNoEntryAgreement && entrySlot < 0 && slot != byCentre[^1]
                        && EntryTones(slot, atPenult == Holder.AnEntrysTones, atLast == Holder.AnEntrysTones) is (var under, var arrival))
                    {
                        entrySlot = slot;
                        entryUnder = under;
                        entryArrival = arrival;
                    }
                    else heldOtherwise = true;
                }
                byVoicesHeld[voicesHeld]++;
                if (heldOtherwise || resting.Count > 1 || (resting.Count == 1 && entrySlot >= 0)) { held++; return entry; }

                // The notes a point's entry fixes for a voice in the two bars: the last one
                // struck in the bar of the sharpened note, the first one struck in the bar of
                // the arrival. Null where the entry fixes a rhythm there and no note.
                (int? Under, int? Arrival)? EntryTones(int slot, bool atPenult, bool atLast)
                {
                    if (imitationPlans is null) return null;
                    int? under = null, arrival = null;
                    int underAt = int.MinValue, arrivalAt = int.MaxValue;
                    foreach (var point in imitationPlans)
                        foreach (var e in point.Entries)
                        {
                            if (e.Slot != slot) continue;
                            foreach (var pin in e.Pins)
                            {
                                int at = pin.AttackOrdinal < 0 ? int.MaxValue - 1 : pin.AttackOrdinal;
                                if (pin.GivenIndex == penult && at >= underAt) { underAt = at; under = pin.Pitch; }
                                if (pin.GivenIndex == last && at <= arrivalAt) { arrivalAt = at; arrival = pin.Pitch; }
                            }
                        }
                    if ((atPenult && under is null) || (atLast && arrival is null)) return null;
                    return (under, arrival);
                }
                var library = resting.Count == 0 ? forFour : forThree;
                if (library is null) { held++; return entry; }
                bool three = resting.Count == 1;

                // The voices that sound, from the highest; the lowest of them takes the
                // formula's lowest line.
                var sounding = byCentre.Where(s => !resting.Contains(s)).ToList();
                int floor = sounding[^1];
                var uppers = sounding.Take(sounding.Count - 1).ToList();
                var floorPart = entry.Voices.FirstOrDefault(vp => vp.Slot == floor);
                // Where the lowest generated voice rests, the lowest sounding voice is a voice
                // whose arrival the cadence planner drew as a completing voice's: that draw
                // gives place to the formula's lowest line.
                bool floorIsACompletingVoice = floor != byCentre[^1] && floorPart is { Role: CadenceRole.Altizans };
                var floorCloses = floorIsACompletingVoice ? null
                    : floorPart?.Pins.Where(pin => pin.ClosingTone && pin.GivenIndex == last).ToList();
                if (floorCloses is { Count: > 1 }
                    || (floorCloses is { Count: 1 } && (Pc(floorCloses[0].Pitch) != Pc(closePin.Pitch) || floorCloses[0].Pitch >= closePin.Pitch)))
                { noLowest++; return entry; }
                int? plannedLowClose = floorCloses is { Count: 1 } ? floorCloses[0].Pitch : null;

                // Where the sharpened note stands in its bar, as the rising voice's plan has it.
                GivenNoteRhythm? risingShape = null;
                foreach (var s in rising.Shapes) if (s.GivenIndex == penult) risingShape = s.Shape;
                bool abut = given[penult].StartChronons + given[penult].LengthChronons == given[last].StartChronons;
                bool longBars = given[penult].LengthChronons >= Semibreve && given[last].LengthChronons >= Semibreve;
                bool secondHalf = risingShape == GivenNoteRhythm.SuspensionAttack
                    || (risingShape == GivenNoteRhythm.TwoNotes && subPin.AttackOrdinal == 1);
                bool wholeBar = risingShape == GivenNoteRhythm.SingleNote && subPin.AttackOrdinal == 0;
                bool shaped = longBars && (secondHalf || wholeBar);
                // The rising voice STRIKES another note at the bar's start and the sharpened
                // note at its middle (no held note): the formula's chord then stands under
                // the sharpened note only, from the bar's middle, and no voice is put on its
                // note of the formula under the first minim (the lowest voice's fifth or
                // second there would be struck a fourth or a seventh under the goal's note).
                bool struckBefore = risingShape == GivenNoteRhythm.TwoNotes && subPin.AttackOrdinal == 1;
                var risingBars = rising.Pins.Select(pin => pin.GivenIndex).Concat(rising.Shapes.Select(s => s.GivenIndex))
                    .Distinct().ToList();

                // The third: the scale's own, raised to major at the style's share; where an
                // entry's note at the arrival is a third above the goal, the third is that one.
                int scaleThird = mode.IsInMode(closePin.Pitch + 4) ? 4 : 3;
                bool raised = scaleThird == 3
                    && LineEndingClosePlanner.Roll(seed, last, 1, 0x188B) < (library.ThirdRaisedShare ?? options.ThirdRaisedShare);
                if (entryArrival is int entryTone && Pc(entryTone - closePin.Pitch) is 3 or 4)
                    raised = scaleThird == 3 && Pc(entryTone - closePin.Pitch) == 4;
                int third = raised ? 4 : scaleThird;
                int Offset(int degree, bool arrival) => degree switch
                {
                    1 => 0,
                    2 => fallsASemitone ? 1 : 2,
                    3 => arrival ? third : scaleThird,
                    4 => 5,
                    5 => 7,
                    6 => (arrival ? third : scaleThird) + 5,
                    7 => fallsASemitone ? 10 : 11,
                    _ => -1,
                };
                bool Sings(int slot, int pitch, bool raisedThird) =>
                    pitch >= freeSlots[slot].Window.Lowest && pitch <= freeSlots[slot].Window.Highest
                    && (mode.IsInMode(pitch) || raisedThird);

                // The places the rising voice may take among the sounding voices above the
                // lowest, in the order tried: the one drawn at the style's shares, then the
                // others by share; with no shares, the plan's own.
                int ownPlace = uppers.IndexOf(rising.Slot);
                if (ownPlace < 0) { held++; return entry; }
                var order = new List<int> { ownPlace };
                var placeShares = three ? options.RisingVoicePlaceSharesThreeVoices : options.RisingVoicePlaceShares;
                if (placeShares is not null && placeShares.Count == uppers.Count && !ProbeRisingVoiceStays)
                {
                    double r = LineEndingClosePlanner.Roll(seed, last, 0, 0x188E) * placeShares.Sum();
                    int drawn = uppers.Count - 1;
                    for (int i = 0; i < uppers.Count; i++)
                    {
                        r -= placeShares[i];
                        if (r < 0) { drawn = i; break; }
                    }
                    order = new List<int> { drawn };
                    order.AddRange(Enumerable.Range(0, uppers.Count).Where(i => i != drawn).OrderByDescending(i => placeShares[i]));
                }
                bool aPlaceWasFree = false;
                int drawnPlace = order[0];
                foreach (int place in order)
                {
                    var voices = TryPlace(place);
                    if (voices is null) continue;
                    planned++;
                    byKind[(int)kind]++;
                    if (three) plannedThree++;
                    if (enteringSlot >= 0) plannedEntering++;
                    otherParts += voices.Count(v => v.Yielding);
                    if (entrySlot >= 0) plannedAgreeing++;
                    byPlace[three && place == 1 ? 2 : place]++;
                    if (uppers[place] != rising.Slot) moved++;
                    return entry with { Voices = voices };
                }
                if (aPlaceWasFree) noneFits++; else held++;
                return entry;

                // The entry's parts with the rising voice in this place and a formula for the
                // other sounding voices, or null where a plan holds the voice that would rise
                // or no formula fits.
                List<CadenceVoicePlan>? TryPlace(int place)
                {
                    int target = uppers[place];
                    var risingPart = rising;
                    int shift = 0;
                    if (target != rising.Slot)
                    {
                        // Another voice takes the rising voice's notes, in the octave of its own
                        // range nearest the range's middle; every bar of them must be free for it.
                        if (risingBars.Any(g => HeldBy(entry, target, g) != Holder.None)) return null;
                        int? found = null;
                        for (int k = -3; k <= 3; k++)
                        {
                            int by = 12 * k;
                            if (!rising.Pins.All(pin => pin.Pitch + by >= freeSlots[target].Window.Lowest
                                    && pin.Pitch + by <= freeSlots[target].Window.Highest)) continue;
                            if (found is null || Math.Abs(closePin.Pitch + by - Centre(target)) < Math.Abs(closePin.Pitch + found.Value - Centre(target)))
                                found = by;
                        }
                        if (found is not int octaves) return null;
                        shift = octaves;
                        risingPart = rising with
                        {
                            Slot = target,
                            Pins = rising.Pins.Select(pin => pin with
                            {
                                Pitch = pin.Pitch + shift,
                                Fallbacks = pin.Fallbacks?.Select(tone => tone + shift).ToArray(),
                            }).ToList(),
                        };
                    }
                    int sub = subPin.Pitch + shift, close = closePin.Pitch + shift;
                    // The lowest voice's arrival: as planned, else the goal's note in its range
                    // under the rising voice's, nearest the range's middle.
                    int lowClose;
                    if (plannedLowClose is int asPlanned) lowClose = asPlanned;
                    else
                    {
                        int? nearest = null;
                        for (int pitch = freeSlots[floor].Window.Lowest; pitch <= freeSlots[floor].Window.Highest; pitch++)
                            if (Pc(pitch) == Pc(close) && pitch < close
                                && (nearest is null || Math.Abs(pitch - Centre(floor)) < Math.Abs(nearest.Value - Centre(floor))))
                                nearest = pitch;
                        if (nearest is not int chosen) return null;
                        lowClose = chosen;
                    }
                    if (close <= lowClose) return null;
                    var others = uppers.Where(s => s != target).ToArray();   // the upper first
                    aPlaceWasFree = true;
                    // The place as an arrangement names it: with three voices, above or below
                    // the one other voice.
                    var placeNamed = three ? (place == 0 ? RisingVoicePlace.Highest : RisingVoicePlace.BelowTheTwoOthers)
                        : (RisingVoicePlace)place;
                    // 2026-12-14: the formula is drawn by the place that was DRAWN for the rising
                    // voice, also where that place could not be taken and the voice rises in
                    // another (the formulas with the lowest voice on the second go with the
                    // rising voice between the two others in Palestrina; that place is taken at
                    // 13 in 100 of the cadences against the 33 drawn, and drawn by the place
                    // taken those formulas came at 25 in 100 where the library holds 37).
                    var poolPlace = ProbeFormulaByThePlaceTaken ? placeNamed
                        : three ? (drawnPlace == 0 ? RisingVoicePlace.Highest : RisingVoicePlace.BelowTheTwoOthers)
                        : (RisingVoicePlace)drawnPlace;

                    // The formulas with their arrangements for this place, in a drawn order.
                    bool everyPlace = false;
                drawAgain:
                    var pool = new List<(int Formula, UpperVoiceLine Upper, double Weight)>();
                    for (int f = 0; f < library.Formulas.Count; f++)
                    {
                        var formula = library.Formulas[f];
                        if (formula.Weight <= 0 || formula.Others.Count != others.Length) continue;
                        double all = formula.Arrangements.Sum(a => a.Count);
                        // 2026-12-14, fitted: a formula with the lowest voice on the second counts
                        // for more in the draw (see LowestOnTheSecondWeightFactor).
                        double weight = formula.Weight * (formula.Lowest.Under == 2 ? lowestOnTheSecondFactor : 1.0)
                            * (formula.Others.Any(line => line.Held) ? heldFourthFactor : 1.0)
                            * (formula.Lowest.Under == 5 && formula.Others.Any(line => line.Under == 5 && line.Arrival == 5) ? fifthStaysFactor : 1.0)
                            * (formula.Others.Any(line => line.Under == 2 && line.Arrival == 1) ? stepDownFactor : 1.0);
                        if (formula.Arrangements.Count == 0 || all <= 0)
                        {
                            // A formula with no counted arrangement: each way at equal shares.
                            pool.Add((f, UpperVoiceLine.First, weight / 6));
                            if (others.Length == 2) pool.Add((f, UpperVoiceLine.Second, weight / 6));
                            continue;
                        }
                        foreach (var a in formula.Arrangements)
                            if ((everyPlace ? a.Place != poolPlace : a.Place == poolPlace) && a.Count > 0)
                                pool.Add((f, a.Upper, a.Count * weight / all));
                    }
                    int draw = 0;
                    while (pool.Count > 0)
                    {
                        double r = LineEndingClosePlanner.Roll(seed, last, draw++, 0x188C + 16 * place) * pool.Sum(c => c.Weight);
                        int k = 0;
                        for (; k < pool.Count - 1; k++)
                        {
                            r -= pool[k].Weight;
                            if (r < 0) break;
                        }
                        var (f, upper, _) = pool[k];
                        pool.RemoveAt(k);
                        var voices = Fit(library.Formulas[f], upper);
                        if (voices is null) continue;
                        if (kind == firstKind) { if (three) byFormulaThree[f]++; else byFormula[f]++; }
                        var formula = library.Formulas[f];
                        if (raised && formula.Others.Any(l => l.Arrival == 3 || l.Fall == 3 || l.Arrival == 6)) raisedCount++;
                        ProbeFormulaPlanned?.Invoke(FormattableString.Invariant($"{given[last].StartChronons / (double)Semibreve} {(int)kind + 1} {formula.Lowest.Under}>{formula.Lowest.Arrival}{string.Concat(formula.Others.Select(l => $" {l.Under}>{(l.Held ? l.Under : l.Arrival)}"))}"));
                        return voices;
                    }
                    if (anyPlace && !everyPlace) { everyPlace = true; goto drawAgain; }
                    ProbeNoFormulaFits?.Invoke($"{kind} {(three ? "three" : "four")} place {place} entry {(entrySlot >= 0 ? uppers.IndexOf(entrySlot) : -1)}");
                    return null;

                    // The entry's parts with the formula's notes, or null where a note of it
                    // does not lie in a voice's range or in the mode.
                    List<CadenceVoicePlan>? Fit(CadenceFormula formula, UpperVoiceLine upper)
                    {
                        // The lowest voice: its note under the sharpened note, then its arrival.
                        if (formula.Lowest.Arrival != 1 || formula.Lowest.Held) return null;
                        int lowOffset = Offset(formula.Lowest.Under, false);
                        if (lowOffset < 0) return null;
                        var lowPlanned = floorPart?.Pins.Where(pin => !pin.ClosingTone && pin.GivenIndex == penult)
                            .Select(pin => (int?)pin.Pitch).LastOrDefault();
                        int? lowUnder = null;
                        foreach (int candidate in new[] { lowClose + lowOffset, lowClose + lowOffset - 12 })
                        {
                            // A fifth from its arrival at most (the fifth above or the fourth
                            // below; the second above, never the seventh below, which until
                            // 2026-12-14 was taken where it lay nearer the range's middle).
                            if (Math.Abs(candidate - lowClose) > 7) continue;
                            if (!Sings(floor, candidate, false) || candidate >= sub) continue;
                            if (lowUnder is null || candidate == lowPlanned
                                || (lowUnder != lowPlanned && Math.Abs(candidate - Centre(floor)) < Math.Abs(lowUnder.Value - Centre(floor))))
                                lowUnder = candidate;
                        }
                        if (lowUnder is not int under0) return null;
                        if (ProbeLowestVoiceAsPlanned && (floorPart is null || lowPlanned != under0)) return null;

                        var parts = new List<CadenceVoicePlan>(2);
                        if (others.Length == 1)
                        {
                            // One other voice: above the rising voice or below it, as the place names.
                            var line = formula.Others[0];
                            int offset = Offset(line.Under, false);
                            if (offset < 0) return null;
                            bool above = place == 1;
                            int? under = null;
                            for (int pitch = freeSlots[others[0]].Window.Lowest; pitch <= freeSlots[others[0]].Window.Highest; pitch++)
                            {
                                if (Pc(pitch) != Pc(close + offset) || !mode.IsInMode(pitch) || pitch <= under0 || (above ? pitch <= sub : pitch >= sub)) continue;
                                if (under is null || Math.Abs(pitch - Centre(others[0])) < Math.Abs(under.Value - Centre(others[0]))) under = pitch;
                            }
                            // (2026-12-14: the note being required by its name in any octave, a
                            // voice with no such note on the side the place names still takes
                            // the formula, in the octave nearest its range's middle.)
                            if (under is null)
                                for (int pitch = freeSlots[others[0]].Window.Lowest; pitch <= freeSlots[others[0]].Window.Highest; pitch++)
                                {
                                    if (Pc(pitch) != Pc(close + offset) || !mode.IsInMode(pitch) || pitch <= under0) continue;
                                    if (under is null || Math.Abs(pitch - Centre(others[0])) < Math.Abs(under.Value - Centre(others[0]))) under = pitch;
                                }
                            if (under is not int underPitch) return null;
                            var part = Part(others[0], line, underPitch, 1, under0);
                            if (part is null) return null;
                            parts.Add(part);
                        }
                        else
                        {
                            // Which line each of the two other voices takes.
                            int upperSlot = others[0], lowerSlot = others[1];
                            var first = formula.Others[0];
                            var second = formula.Others[1];
                            bool onePitch = upper == UpperVoiceLine.BothOnOnePitch;
                            if (onePitch && first.Under != second.Under) return null;
                            var upperLine = upper == UpperVoiceLine.Second ? second : first;
                            var lowerLine = upper == UpperVoiceLine.Second ? first : second;
                            if (onePitch)
                            {
                                // From one pitch: the upper voice takes the line that ends higher.
                                int EndsAt(CadenceFormulaLine line) => line.Held ? 0
                                    : ((Offset(line.Arrival, true) - Offset(line.Under, false) + 18) % 12) - 6;
                                if (EndsAt(first) < EndsAt(second)) { upperLine = second; lowerLine = first; }
                            }
                            int upperOffset = Offset(upperLine.Under, false), lowerOffset = Offset(lowerLine.Under, false);
                            if (upperOffset < 0 || lowerOffset < 0) return null;

                            // Their notes under the sharpened note: above the lowest voice's, on
                            // the side of the rising voice the place names, the upper voice's not
                            // under the lower voice's; of those, the pair nearest the middles of
                            // the two ranges.
                            bool upperAbove = place != 0, lowerAbove = place == 2;
                            bool upperIsEntry = upperSlot == entrySlot, lowerIsEntry = lowerSlot == entrySlot;
                            (int Upper, int Lower)? best = null;
                            double bestCost = double.MaxValue;
                            for (int pu = freeSlots[upperSlot].Window.Lowest; pu <= freeSlots[upperSlot].Window.Highest; pu++)
                            {
                                // A voice an entry holds sings the entry's own note there.
                                if (upperIsEntry && entryUnder is int upperGiven ? pu != upperGiven : !mode.IsInMode(pu)) continue;
                                if (Pc(pu) != Pc(close + upperOffset) || pu <= under0 || (upperAbove ? pu <= sub : pu >= sub)) continue;
                                for (int pl = freeSlots[lowerSlot].Window.Lowest; pl <= freeSlots[lowerSlot].Window.Highest; pl++)
                                {
                                    if (lowerIsEntry && entryUnder is int lowerGiven ? pl != lowerGiven : !mode.IsInMode(pl)) continue;
                                    if (Pc(pl) != Pc(close + lowerOffset) || pl <= under0 || (lowerAbove ? pl <= sub : pl >= sub)) continue;
                                    if (onePitch ? pu != pl : pu <= pl) continue;
                                    double cost = Math.Abs(pu - Centre(upperSlot)) + Math.Abs(pl - Centre(lowerSlot));
                                    if (cost < bestCost) { bestCost = cost; best = (pu, pl); }
                                }
                            }
                            // (2026-12-14: the notes being required by their names in any octave,
                            // two voices with no such pair still take the formula, each in the
                            // octave of its note nearest its range's middle above the lowest
                            // voice's note; which of them lies above the other, and on which
                            // side of the rising voice, is then the search's to settle.)
                            if (best is null)
                            {
                                int? Nearest(int slotOf, int offsetOf, bool isEntry)
                                {
                                    int? found = null;
                                    for (int p = freeSlots[slotOf].Window.Lowest; p <= freeSlots[slotOf].Window.Highest; p++)
                                    {
                                        if (isEntry && entryUnder is int givenUnder ? p != givenUnder : !mode.IsInMode(p)) continue;
                                        if (Pc(p) != Pc(close + offsetOf) || p <= under0) continue;
                                        if (found is null || Math.Abs(p - Centre(slotOf)) < Math.Abs(found.Value - Centre(slotOf))) found = p;
                                    }
                                    return found;
                                }
                                if (Nearest(upperSlot, upperOffset, upperIsEntry) is int anyUpper
                                    && Nearest(lowerSlot, lowerOffset, lowerIsEntry) is int anyLower)
                                    best = (anyUpper, anyLower);
                            }
                            if (best is not (int upperUnder, int lowerUnder)) return null;
                            // The voice an entry holds takes no part; its line must agree with
                            // the entry's note at the arrival, and is never the held one.
                            var entryLine = upperIsEntry ? upperLine : lowerIsEntry ? lowerLine : null;
                            if (entryLine is not null && (entryLine.Held
                                || (entryArrival is int given1 && Pc(given1) != Pc(close + Offset(entryLine.Arrival, true))))) return null;
                            var upperPart = upperIsEntry ? null : Part(upperSlot, upperLine, upperUnder, 1, under0);
                            var lowerPart = lowerIsEntry ? null : Part(lowerSlot, lowerLine, lowerUnder, 2, under0);
                            if ((!upperIsEntry && upperPart is null) || (!lowerIsEntry && lowerPart is null)) return null;
                            if (upperPart is not null) parts.Add(upperPart);
                            if (lowerPart is not null) parts.Add(lowerPart);
                        }

                        // The lowest voice's part: its note under the sharpened note replaced,
                        // the rest of its plan as it stands; a part of its own where it had none.
                        var lowShapes = floorPart?.Shapes.Where(s => s.GivenIndex != penult).ToList() ?? new List<PlannedShape>();
                        var lowPins = floorPart?.Pins.Where(pin => pin.GivenIndex != penult || pin.ClosingTone).ToList() ?? new List<PlannedPitch>();
                        if (plannedLowClose is null)
                        {
                            lowShapes.RemoveAll(s => s.GivenIndex == last);
                            lowPins.RemoveAll(pin => pin.GivenIndex == last);
                            lowShapes.Add(new PlannedShape(last, GivenNoteRhythm.SingleNote));
                            lowPins.Add(new PlannedPitch(last, 0, lowClose, ClosingTone: true));
                        }
                        if (!ProbeLowestVoiceAsPlanned) AddUnder(lowShapes, lowPins, under0);
                        var lowPart = ProbeLowestVoiceAsPlanned ? floorPart! : floorPart is not null
                            ? floorPart with { Shapes = lowShapes.OrderBy(s => s.GivenIndex).ToList(), Pins = Ordered(lowPins) }
                            : new CadenceVoicePlan(floor, formula.Lowest.Under == 5 ? CadenceRole.Basizans : CadenceRole.StepClose,
                                CadenceDevice.None, lowShapes.OrderBy(s => s.GivenIndex).ToList(), Ordered(lowPins));

                        var voices = new List<CadenceVoicePlan>(entry.Voices.Count + 3);
                        foreach (var vp in entry.Voices)
                        {
                            if (ReferenceEquals(vp, rising)) voices.Add(risingPart);
                            else if (vp.Slot == floor || vp.Slot == target || others.Contains(vp.Slot)) continue;   // replaced
                            else voices.Add(vp);
                        }
                        voices.Add(lowPart);
                        voices.AddRange(parts);
                        return voices;
                    }

                    // One other voice's part: the formula's line from the note found for it
                    // under the sharpened note. What a part of this entry already plans for
                    // the voice in other bars stays (the rising voice's own part, where another
                    // voice took its notes, does not).
                    //
                    // Seventh amendment (2026-12-14): the voice's notes are REQUIRED OF IT FOR
                    // A STRETCH OF TIME, in whatever rhythm the search writes, and no longer
                    // fixed as single notes with a prescribed rhythm: its note under the
                    // sharpened note for as long as the sharpened note sounds (from the bar's
                    // start at the style's share: the voice is on its note already), its note
                    // at the arrival for the arrival's first minim. Nothing else in the two
                    // bars is planned for it, so it writes them note by note as any other bar.
                    CadenceVoicePlan? Part(int slot, CadenceFormulaLine line, int underPitch, int which, int above)
                    {
                        var existing = entry.Voices.FirstOrDefault(vp => vp.Slot == slot && !ReferenceEquals(vp, rising));
                        var shapes = existing?.Shapes.Where(s => s.GivenIndex != penult && s.GivenIndex != last).ToList() ?? new List<PlannedShape>();
                        var pins = existing?.Pins.Where(pin => pin.GivenIndex != penult && pin.GivenIndex != last).ToList() ?? new List<PlannedPitch>();
                        long barStart = given[penult].StartChronons, barEnd = barStart + given[penult].LengthChronons;
                        long arrivalStart = given[last].StartChronons;
                        long underFrom = wholeBar && longBars ? barStart
                            : shaped && !struckBefore
                              && LineEndingClosePlanner.Roll(seed, last, 10 + which, 0x188D) < options.AlreadyOnItsNoteShare ? barStart
                            : barStart + (barEnd - barStart) / 2;
                        // 2026-12-14, his order to bring the chord under the sharpened note to
                        // Palestrina's rate: each tone is required BY ITS NOTE NAME, in any
                        // octave of the voice's range above the lowest voice's note
                        // (RequiredTone.AnyOctave). The octave found above is the one the
                        // planner would take; where no arrival lies a fifth from it at most,
                        // another octave of the note is tried, the nearest first.
                        var unders = new List<int> { underPitch };
                        for (int p = freeSlots[slot].Window.Lowest; p <= freeSlots[slot].Window.Highest; p++)
                            if (p != underPitch && Pc(p) == Pc(underPitch) && p > above && mode.IsInMode(p)) unders.Add(p);
                        // C204 thirtieth amendment, a style's own formulas: a voice that goes from the
                        // second down to the goal strikes the second against the held note, and is
                        // planned as the inner step of C200 is: two notes, each its bar.
                        if (options.Fitting is not null && line is { Under: 2, Arrival: 1 } && shaped && !struckBefore && abut
                            && Sings(slot, underPitch - Offset(2, false), false)
                            && underPitch - Offset(2, false) >= lowClose)
                        {
                            shapes.Add(new PlannedShape(penult, GivenNoteRhythm.SingleNote));
                            shapes.Add(new PlannedShape(last, GivenNoteRhythm.SingleNote));
                            pins.Add(new PlannedPitch(penult, 0, underPitch));
                            pins.Add(new PlannedPitch(last, 0, underPitch - Offset(2, false), ClosingTone: true));
                            return new CadenceVoicePlan(slot, CadenceRole.StepClose, CadenceDevice.None,
                                shapes.OrderBy(s => s.GivenIndex).ToList(), Ordered(pins), RestGiven: existing?.RestGiven, Yielding: true);
                        }
                        var tones = new List<RequiredTone>(2);
                        if (line.Held && (!abut || !longBars)) return null;
                        foreach (int under in unders.OrderBy(p => Math.Abs(p - underPitch)))
                        {
                            if (line.Held)
                            {
                                // Held over the arrival, falling a minim later (a suspension of its own).
                                int fallOffset = Offset(line.Fall, true);
                                if (fallOffset < 0) return null;
                                int fall = -1;
                                for (int pitch = under - 1; pitch >= under - 4; pitch--)
                                    if (Pc(pitch) == Pc(close + fallOffset)) { fall = pitch; break; }
                                if (fall < 0 || !Sings(slot, fall, raised && line.Fall == 3) || fall < lowClose) continue;
                                // Ruling C188 tenth amendment: the fourth under the sharpened note; at
                                // the arrival the voice may HOLD it for a minim (preferred), or
                                // strike the note it falls to at once; from the arrival's second
                                // minim that note in either case.
                                // The fourth in an octave from which the voice can fall: above the
                                // lowest note of the fall's name that the voice sings (measured
                                // 2026-12-14: held at the bottom of the voice's range, its fall lay
                                // under the range and the held note was given up).
                                int lowestFall = fall;
                                for (int pitch = fall - 12; pitch >= freeSlots[slot].Window.Lowest && pitch >= lowClose; pitch -= 12)
                                    if (Sings(slot, pitch, raised && line.Fall == 3)) lowestFall = pitch;
                                tones.Add(new RequiredTone(underFrom, barEnd, under, AnyOctave: true, Above: Math.Max(above, lowestFall)));
                                tones.Add(new RequiredTone(arrivalStart, arrivalStart + Semibreve / 2, fall,
                                    AnyOctave: true, Above: lowClose - 1, MayBeHeldInto: true));
                                tones.Add(new RequiredTone(arrivalStart + Semibreve / 2, arrivalStart + Semibreve, fall,
                                    AnyOctave: true, Above: lowClose - 1));
                            }
                            else
                            {
                                int arrivalOffset = Offset(line.Arrival, true);
                                if (arrivalOffset < 0) return null;
                                // The arrival nearest the note before it, a fifth from it at most (a
                                // formula's widest move is from the second to the fifth), not under
                                // the lowest voice's. (Until 2026-12-14 the same note name a seventh
                                // away was taken where the voice's range ended, which no voice sings.)
                                int arrival = int.MinValue;
                                for (int step = 0; step <= 7 && arrival == int.MinValue; step++)
                                    foreach (int pitch in new[] { under - step, under + step })
                                    {
                                        if (Pc(pitch) != Pc(close + arrivalOffset) || pitch < lowClose) continue;
                                        if (!Sings(slot, pitch, raised && line.Arrival is 3 or 6)) continue;
                                        arrival = pitch;
                                        break;
                                    }
                                if (arrival == int.MinValue) continue;
                                // Ruling C188 tenth amendment: a line that stays on its note (the
                                // fifth, mostly) may HOLD it over the arrival at Palestrina's share
                                // (the search then prefers the held note), for a minim more or to
                                // the end of the arrival's bar; otherwise it is struck again at
                                // the arrival, as before.
                                if (arrival == under && abut && longBars
                                    && LineEndingClosePlanner.Roll(seed, last, 20 + which, 0x188D) < heldOnShare)
                                {
                                    bool throughTheBar = LineEndingClosePlanner.Roll(seed, last, 30 + which, 0x188D) < heldThroughShare;
                                    tones.Add(new RequiredTone(underFrom, barEnd, under, AnyOctave: true, Above: above));
                                    tones.Add(new RequiredTone(arrivalStart, arrivalStart + (throughTheBar ? Semibreve : Semibreve / 2), arrival,
                                        AnyOctave: true, Above: lowClose - 1, MayBeHeldInto: true));
                                    break;
                                }
                                tones.Add(new RequiredTone(underFrom, barEnd, under, AnyOctave: true, Above: above));
                                tones.Add(new RequiredTone(arrivalStart,
                                    arrivalStart + Math.Min(given[last].LengthChronons, Semibreve / 2), arrival,
                                    AnyOctave: true, Above: lowClose - 1));
                            }
                            break;
                        }
                        if (tones.Count == 0) return null;
                        return new CadenceVoicePlan(slot, CadenceRole.Altizans, CadenceDevice.None,
                            shapes.OrderBy(s => s.GivenIndex).ToList(), Ordered(pins),
                            RestGiven: existing?.RestGiven, Yielding: true, RequiredTones: tones);
                    }
                }

                static List<PlannedPitch> Ordered(IEnumerable<PlannedPitch> pins) => pins
                    .OrderBy(pin => pin.GivenIndex).ThenBy(pin => pin.AttackOrdinal < 0 ? int.MaxValue : pin.AttackOrdinal).ToList();

                // The lowest voice's note under the sharpened note: where the sharpened note's
                // place in the bar is known, the bar's one note, as the cadence's own plan
                // has it under a suspension (the voice is on it before the sharpened note is
                // struck; Palestrina's lowest voice is, at 81% of his suspension cadences).
                // Struck with the sharpened note at the bar's middle (tried until
                // 2026-12-14 at the rest of the share), the note was given up more often
                // than it was sung: the free minim before it struck against the held note
                // and had no way on to a fixed note.
                // Where the rising voice strikes another note at the bar's start and the
                // sharpened note at its middle, the lowest voice's note is the bar's second
                // minim, struck with the sharpened note; its first minim is its own.
                void AddUnder(List<PlannedShape> shapes, List<PlannedPitch> pins, int pitch)
                {
                    if (!shaped) { pins.Add(new PlannedPitch(penult, -1, pitch)); return; }
                    shapes.Add(new PlannedShape(penult, struckBefore ? GivenNoteRhythm.TwoNotes : GivenNoteRhythm.SingleNote));
                    pins.Add(new PlannedPitch(penult, struckBefore ? 1 : 0, pitch));
                }
            }
        }
    }
}
