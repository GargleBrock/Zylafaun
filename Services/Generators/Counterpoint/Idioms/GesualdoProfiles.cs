using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Gesualdo's style values (ruling C204, 2026-12-24).
    //
    // The table was begun as a copy of Lassus's, in objects of his own, because of the two
    // styles the program held his lay nearer to Gesualdo's by measurement: repeated notes,
    // steps, complete triads, major triads, voices striking together. The values below are
    // Gesualdo's own, counted in his madrigals or fitted to what was counted there (C204
    // twenty-ninth amendment, 2026-12-31, at his order "replace the Lassus values with counts
    // from Gesualdo's madrigals"). A value not named below stands as it was copied. The
    // amendment says which of those agree with his music, which show in no piece, and which
    // could not be counted. A change in another style reaches none of them (C223).
    //
    // PROVISIONAL. Measured on 107 of his five-voice madrigals (the editions of the
    // Choral Public Domain Library), beside 30 movements each of Lassus's and
    // Palestrina's Masses; the cadence figures on the same madrigals with every length
    // doubled, his crotchet read as their minim. The program writes FOUR voices; his
    // figures are of five. The figures and the tools:
    // E:\ZylaphonX\ZylafaunResearchMaterial\Gesualdo measurements.
    //
    // NOT HERE, because no value carries it and the composing code refuses it: the
    // chromatic semitone inside a voice, notes outside the mode other than those a
    // cadence plans (G sharp, D sharp, A sharp), triads a third apart with a letter
    // inflected between them, and notes shorter than a crotchet.
    //
    // His other tables stand beside Lassus's: the writing technique's
    // (ByLengthPitchTogetherWritingSettings.GesualdoByMode, FittedToGesualdo, and its
    // bar rhythms), the cadence degrees (CadenceDegreeDraw.Gesualdo) and the florid
    // weights (StyleFloridShapeChooser.ByStyle).
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The profile blocks of the style Gesualdo: his own values, counted or fitted;
    /// the others as they were copied when the table was begun.</summary>
    public static class GesualdoProfiles
    {
        public static MelodicProfile Melodic { get; } = LassusProfiles.Melodic with
        {
            // C207 first amendment (2026-12-26): his high points, measured in the 107 madrigals
            // (1,358 phrases). The high point of a phrase, by tenths of its time: its first note in 33%.
            PeakPositionShares = new[] { 37.7, 11.5, 7.4, 8.4, 7.7, 8.5, 5.2, 5.8, 2.4, 5.3 },
            HighestPhraseFirstShares = LassusProfiles.Melodic.HighestPhraseFirstShares.ToArray(),
            HighestPhraseLastShares = LassusProfiles.Melodic.HighestPhraseLastShares.ToArray(),
            OtherPhrasesStepsBelowTheHighestShares = new[] { 45.1, 25.6, 14.9, 9.4, 3.6, 1.4 },
            // One phrase alone reaches the highest note in 23% of the madrigals, two in 16, three in 14,
            // four or more in 43; early and late no oftener than chance gives.
            TopVoiceCeilingOnceShare = 0.23,
            HighestNoteInMorePhrasesShares = new[] { 15.9, 14, 9.3, 9.3, 6.5, 5.6, 12.1 },
            // He leaves it by leap at 22% of its strikes: no price on it.
            HighestNoteLeftByLeapPrice = 0,
            HighestNoteWithoutAStepDownPrice = 0,
            // C203 second amendment is Lassus's: the share is his; here there is no price for it to act on.
            HighestNoteLeftByLeapPricedShare = 1,
            // A phrase of his top voice begins on its high point in 31 of 100. The share is asked for, not found:
            // at 0.33 the program's did so at 20, at 1 at 29 (C204 twenty-ninth amendment).
            PhraseBeginsOnItsHighPointShare = 1,
            // He strikes it a median 4 times in a madrigal; the program 8 times before, 5 here.
            TopCeilingRetouchPrice = 100,

            // C204 twenty-ninth amendment (2026-12-31), Lassus's until then, fitted to his madrigals. The top voice's
            // held note goes down a step at 43 in 100 (the program 67 before, 58 now). His lowest voice strikes
            // its lowest note 2.9 times in a madrigal (6.3, 4.1). A bar of two crotchets and a minim follows a
            // minim or a longer note at 46 in 100 of them, so none is refused.
            HeldStepDownPreferenceTop = -800,
            BassFloorRetouchPrice = 1200,
            CrotchetPairAtBarStartBetweenMinimsRefused = false,
        };
        public static RhythmProfile Rhythm { get; } = LassusProfiles.Rhythm with { };
        public static CadenceProfile Cadence { get; } = LassusProfiles.Cadence with
        {
            // C204 twenty-ninth amendment (2026-12-31): the lowest voice's way into the last chord, counted
            // in the 107 madrigals, authentic and plagal together (by the rule Palestrina's were counted by,
            // which gives his shipped figures back). From the fifth in 67, from the fourth in 6, by step
            // from above in 15; in 19 another way, most often its own note again, which no value holds. Where no
            // madrigal shows how the major third is reached after one of these ways (Phrygian from the fourth, Ionian
            // from the fourth and by step), the shares after his commonest way in that mode stand.
            LastBassWaysDorian = new(19 / 27.0, 1 / 27.0, 2 / 27.0, 13 / 19.0, 0, 1, 1, 1, ThirdAfterTheFifth: A(15, 0, 4), ThirdAfterTheFourth: A(0, 1, 0), ThirdAfterAStep: A(1, 0, 1)),       // 27 madrigals
            LastBassWaysPhrygian = new(1 / 16.0, 2 / 16.0, 5 / 16.0, 1, 0, 1, 1, 1, ThirdAfterTheFifth: A(0, 0, 1), ThirdAfterTheFourth: A(0, 4, 0), ThirdAfterAStep: A(0, 4, 0)),             // 16
            LastBassWaysLydian = new(12 / 14.0, 1 / 14.0, 1 / 14.0, 3 / 12.0, 0, 1, 1, 1, ThirdAfterTheFifth: A(11, 0, 1), ThirdAfterTheFourth: A(0, 1, 0), ThirdAfterAStep: A(1, 0, 0)),       // 14
            LastBassWaysMixolydian = new(10 / 12.0, 1 / 12.0, 1 / 12.0, 4 / 10.0, 1, 1, 1, 1, ThirdAfterTheFifth: A(10, 0, 0), ThirdAfterTheFourth: A(1, 0, 0), ThirdAfterAStep: A(1, 0, 0)),   // 12
            LastBassWaysAeolian = new(14 / 24.0, 1 / 24.0, 5 / 24.0, 1, 0, 1, 1, 1, ThirdAfterTheFifth: A(9, 0, 5), ThirdAfterTheFourth: A(0, 1, 0), ThirdAfterAStep: A(0, 3, 2)),              // 24
            LastBassWaysIonian = new(8 / 10.0, 0, 0, 7 / 8.0, 0.5, 1, 1, 1, ThirdAfterTheFifth: A(7, 0, 1), ThirdAfterTheFourth: A(7, 0, 1), ThirdAfterAStep: A(7, 0, 1)),              // 10
            // His last chord holds the major third in 106 of 107 madrigals: the procedure that always writes
            // it, in every mode (Lassus's and Palestrina's: in Phrygian alone). The voice that has it, counted
            // from the top: the highest, the second, a lower one.
            LastCloseProcedures = new Cadences.LastCloseProcedureLine[]
            {
                new("Dorian", Cadences.LastCloseProcedure.MajorThirdFirst, new(6, 9, 12)),
                new("Phrygian", Cadences.LastCloseProcedure.MajorThirdFirst, new(6, 7, 2)),
                new("Lydian", Cadences.LastCloseProcedure.MajorThirdFirst, new(3, 8, 3)),
                new("Mixolydian", Cadences.LastCloseProcedure.MajorThirdFirst, new(1, 4, 7)),
                new("Aeolian", Cadences.LastCloseProcedure.MajorThirdFirst, new(16, 4, 3)),
                new("Ionian", Cadences.LastCloseProcedure.MajorThirdFirst, new(9, 1, 0)),
            },

            // Ruling C206, counted in his madrigals with the twenty-ninth amendment: where the goal of a cadence
            // is the top voice's highest note, that voice stands on it at 3 of 60, on the octave below at 6 (it
            // rises there at 5), on the goal's third at 23, on its fifth at 19.
            TopVoiceClosesOnItsHighestNoteShare = 0.05,
            TopVoiceRisesToTheLowerOctaveShare = 0.09,
            TopVoiceClosesOnTheLowerGoalWeight = 10, TopVoiceClosesOnTheThirdWeight = 38.3, TopVoiceClosesOnTheFifthWeight = 31.7,

            // Twenty-ninth amendment: how he evades a cadence, 1,130 of them, 69.5 in 100 of the 1,626 he prepares: the rising voice leaves its note
            // at 17 in 100, the lower voice rests at 33, steps up at 9, strikes its note again at 12 (a leap of
            // the lower voice, 25, is not built).
            EvadedByTheRisingVoiceWeight = 1743, EvadedByTheLowerVoiceRestingWeight = 3301,
            EvadedByTheLowerVoiceSteppingUpWeight = 894, EvadedByStrikingAgainWeight = 1230,

            // Twenty-ninth amendment: a madrigal of his goes on over a held final after the last cadence in 17 of
            // 107 (Lassus 8 of 17), and has its closing passage sung again in the same voices in 2 (Lassus 8 of 21).
            SupplementumShare = 0.16,
            ClosingRepetitionShare = 0.02,

            // His suspension cadences are fewer: 3.6 in 100 semibreves of his madrigals
            // (lengths doubled) against 6.2 in Lassus's five-voice Masses and 8.9 in
            // Palestrina's. Sabaino and Mangani (2013): a full authentic cadence inside a
            // late madrigal is "extremely rare".
            // Fitted again 2026-12-29 (C204 twenty-third amendment), since the lowest voice holds
            // its note under every planned suspension (C180 eighth amendment). The program's
            // pieces have his written note lengths since the quick sections, so they are counted
            // with lengths doubled as his are. With the values before (0.42, 0.45, every full stop
            // with its suspension) 4.8 in 100 semibreves; now 3.7. Before a silence of every voice
            // he has 0.6, the program had 2.9 and has 0.6; elsewhere he has 2.8, it had 1.8 and has
            // 2.9. By degree, his and now: the final 1.0 and 1.1, the fifth 0.5 and 0.6, the fourth
            // 0.5 and 0.7, the others 1.6 and 1.4 (192 pieces).
            SuspensionAtAFullStopShare = 0.25,
            // Fitted once more with the twenty-ninth amendment (2026-12-31), since a section may end on any degree. Inside
            // the piece his stand on the final at 23 in 100, the second 9, the third 17, the fourth 15, the fifth 14,
            // the sixth 9, the seventh 11; the program's at 21, 8, 20, 13, 16, 15, 8. In 100 semibreves he has 3.6, the
            // program 3.4. (0.2, 0.55 and 0.5 until the thirtieth amendment: of the cadences at which an inner voice
            // rises more are lost on the way.)
            FullCadenceShareOnTheFinal = 0.3,
            FullCadenceShareOnTheFifth = 0.7,
            FullCadenceShareOnOtherDegrees = 0.7,
            // Evaded 69.5% of those prepared (Lassus 65). The planner's highest rate gives 42; an evasion after
            // a suspension is not planned by it, and his are of that kind too.
            EvasionRate = 1,
            // The lowest voice falls a fifth or rises a fourth at 49 in 100 of them, comes down by step at 22;
            // the program's at 57 and 36 (thirtieth amendment; 62 and 29 before it).
            LowestVoiceStepsDownUnderTheSuspensionShare = 0.35,
            HigherInnerVoiceStepsDownShare = 1,
            // The dissonance lasts a crotchet at 6% of them (Lassus 49, Palestrina 5), and the
            // resolution is ornamented at 14% (Lassus 50, Palestrina 8; the program 6 before, 12 now).
            QuaversAtTheResolutionShare = 0.2,

            // Ruling C204 thirtieth amendment (2026-12-31, his "yes, count Gesualdo's own cadence formulas and give
            // them to his style"). At his 472 suspension cadences inside a madrigal an inner voice rises to the
            // goal at 73 in 100, the top voice at 25 (the program until now at 8 and 91). Where five voices are
            // made four, the lower of the two inner voices rises at a third of those.
            InnerVoiceRisesToTheGoalShare = 0.85,
            LowerInnerVoiceRisesShare = 0.33,
            // The other voices sing his own formulas, at every cadence that has room for one. Where the scale's
            // third is minor he has the major one at 86 in 100.
            CadenceFormulaShare = 1,
            CadenceFormulaThirdRaisedShare = 0.86,
            FormulaLibraries = Cadences.GesualdoCadenceFormulas.Libraries,
            FormulaFitting = Cadences.GesualdoCadenceFormulas.Fitting,

            // His last sonority is a complete major triad in 106 of 107 madrigals (and in the
            // examples Sabaino and Mangani print); Palestrina's shares by mode run 0.74 to 1.
            LastSonorityMajorThirdDorian = 1.0,
            LastSonorityMajorThirdPhrygian = 1.0,
            LastSonorityMajorThirdLydian = 1.0,
            LastSonorityMajorThirdMixolydian = 1.0,
            LastSonorityMajorThirdAeolian = 1.0,
            LastSonorityMajorThirdIonian = 1.0,
        };
        public static SonorityProfile Sonority { get; } = LassusProfiles.Sonority with
        {
            // The root is in his lowest voice 70% of the time of his complete triads, the
            // third 24% (Lassus 90 and 9, Palestrina 77 and 19). Palestrina's price of 100 until the
            // twenty-ninth amendment; with the voices moving as his do, 800 is needed: 66 and 31.
            ThirdInLowestVoicePrice = 800,

            // C204 twenty-ninth amendment (2026-12-31), fitted: his diminished triads, 3.9 in 100 semibreves, begin at a
            // bar's start in 36 of 100 and stand on their third in 77 (the program 2.9, 36, 78).
            DiminishedTriadsOffTheStrongMinim = false,
            DiminishedOverDescendingLowestPreference = 1500,
            // The first note of his lowest voice: the final in 61 of 100 madrigals, the fifth in 12, the fourth in 3,
            // another degree in 24. These prices act only where no degree is drawn for it (VoicesFirstNoteWeights).
            OpeningLowestVoiceOtherDegreePrice = 8000,
            OpeningLowestVoiceFifthPriceShare = 0.3,
            OpeningLowestVoiceFourthPriceShare = 1,

            // One voice's note and at once another voice's other inflection of it (B natural,
            // then B flat): 1.5 times in 100 crotchets of his music, Lassus's 0.3, Palestrina's
            // 0.1. The refusal of ruling C190 is Palestrina's; the price on the cross relation
            // (his preset's bag) still weighs it.
            OtherFormStraightAfterRefused = false,

            // His last sonority holds the major third in 106 of 107 madrigals: a voice the
            // plan left on the final or the fifth may take it.
            LastSonorityUnplannedMajorThirdRefused = false,
            LastSonorityUnplannedMajorThirdPrice = 0,

            // C204 twenty-ninth amendment (2026-12-31): the flat form of the degree with two forms, its part of
            // the two in his madrigals of the mode.
            TwoFormFlatShareDorian = 0.379, TwoFormFlatSharePhrygian = 0.09,
            TwoFormFlatShareLydian = 0.745, TwoFormFlatShareMixolydian = 0.193,
        };
        public static TextureProfile Texture { get; } = LassusProfiles.Texture with { };
        public static ImitationProfile Imitation { get; } = LassusProfiles.Imitation with
        {
            // Ruling C204 nineteenth amendment (2026-12-29, his "raise the imitation entries to Gesualdo's
            // own figures first"): his own figures in place of Lassus's. [CORPUS] The 107 madrigals of
            // five voices, 6,247 phrases of five notes or more; in imitation at another time 41.6 in 100;
            // with each voice left out in turn, so that four are left, 36.5. Lengths doubled, as in this
            // style: his crotchet is read as a minim.
            // A statement that cannot be sung where it is planned begins on another note, after a rest.
            StatementsMovedToAnotherPitch = true,
            StatementsAfterARestShare = 1,
            // C203 second amendment is Lassus's: every section of his is a point, and a voice of his that
            // cannot go on rests until its next statement, as before it.
            SectionsWithAPointShare = 1,
            StuckVoiceRestsEarly = true,
            // The intervals between one entry and the next: octave 218, fourth 212, fifth 333, any other
            // 878 (54 in 100; Palestrina 14).
            EntryOctaveWeight = 218, EntryFourthWeight = 212, EntryFifthWeight = 333, EntryOtherIntervalWeight = 878,
            StatementsAtOtherIntervalsShare = 0.54,
            // The distances: he has a minim at 11 in 100, a semibreve at 24, two at 10, any other at less
            // than 7. The weights of the nearest are fitted higher, for the nearest are the hardest to
            // sing: the finished pieces have a minim at 9, a semibreve at 16, two at 10.
            EntryLagWeights = new[] { 900, 120, 40, 40, 20, 20 },
            EntryHalfLagWeights = new[] { 900, 20, 20, 10, 10, 10 },
            EntryDistanceDrawnForEachAnswer = true,
            SoggettoDesignsTried = 40,
            // The first notes' rhythms of 1,297 points begun with the bar and 1,486 begun at its middle
            // (51 in 100), as far as they are among the rhythms the program has (364 and 460 of them).
            PointEntersAtBarMiddleShare = 0.51,
            HeadRhythmWeights = new(
                SemibreveThreeMinims: 50, FourMinims: 5, SemibreveTwoMinimsSemibreve: 70, TwoSemibrevesTwoMinims: 0,
                FourSemibreves: 8, TwoMinimsSemibreveMinim: 55, ThreeSemibrevesMinim: 22, TwoMinimsTwoSemibreves: 7,
                DottedMinimCrotchetTwoMinims: 1, DottedMinimThreeCrotchets: 0, MinimDottedMinimCrotchetMinim: 3,
                ThreeMinimsSemibreve: 31, MinimSemibreveTwoMinims: 8, MinimTwoCrotchetsMinim: 80, TwoMinimsTwoCrotchets: 23,
                ThreeMinimsDottedMinim: 1, SemibreveMinimSemibreveMinim: 0, SemibreveTwoMinimsDottedMinim: 0,
                SemibreveMinimDottedMinimCrotchet: 0, SemibreveMinimTwoSemibreves: 0, DottedSemibreveThreeMinims: 0),
            HeadRhythmWeightsFromBarMiddle = new(
                SemibreveThreeMinims: 0, FourMinims: 114, SemibreveTwoMinimsSemibreve: 14, TwoSemibrevesTwoMinims: 0,
                FourSemibreves: 0, TwoMinimsSemibreveMinim: 5, ThreeSemibrevesMinim: 0, TwoMinimsTwoSemibreves: 4,
                DottedMinimCrotchetTwoMinims: 14, DottedMinimThreeCrotchets: 3, MinimDottedMinimCrotchetMinim: 90,
                ThreeMinimsSemibreve: 158, MinimSemibreveTwoMinims: 8, MinimTwoCrotchetsMinim: 8, TwoMinimsTwoCrotchets: 6,
                ThreeMinimsDottedMinim: 17, SemibreveMinimSemibreveMinim: 18, SemibreveTwoMinimsDottedMinim: 0,
                SemibreveMinimDottedMinimCrotchet: 1, SemibreveMinimTwoSemibreves: 0, DottedSemibreveThreeMinims: 0),
            // His first note alone is changed in 19 answers of 100; fitted, for the altered notes and the
            // chance likenesses add to them.
            AnswerFirstNoteChangedShare = 0.08,
            // The voices that state one soggetto: two at 61 points of 100, three at 25, four at 14 (four
            // of his five voices); at 55, 24, 12 and all five at 9 (all five). The weights for four are
            // fitted: a soggetto carried on brings more voices together.
            VoicesStatingWeights = LassusProfiles.Imitation.VoicesStatingWeights.Copy() with
            {
                FourVoices = new[] { 1000, 350, 150 }, FiveVoices = new[] { 443, 192, 98, 74 },
            },
            SoggettoCarriedOnShare = 0.4,
            // The rests before his entries in imitation, 1 to 24 minims. Those of five minims and more stand ten
            // times above his counts (C204 twenty-ninth amendment, fitted): a long rest finds room least often. With his
            // bare counts 18 in 100 of the rests inside a voice were longer than two semibreves, now 22 (his 23).
            RestBeforeEntryWeights = LassusProfiles.Imitation.RestBeforeEntryWeights.Copy() with
            {
                FourVoices = new[] { 2700, 1566, 952, 768, 6140, 3960, 3930, 2720, 1590, 940, 1190, 1260, 710, 980, 340, 510, 300, 330, 270, 430, 0, 180, 0, 280 },
                FiveVoices = new[] { 778, 453, 268, 218, 1730, 1130, 1070, 760, 450, 270, 350, 350, 210, 280, 100, 150, 80, 100, 80, 120, 0, 50, 0, 80 },
            },
            // The opening in two pairs is Lassus's habit (0.4). Counted (C204 twenty-ninth amendment): 3 of
            // the 107 madrigals open with two voices and then two others.
            PairedOpeningShare = 0.03,
            // C204 thirty-first amendment (2027-01-01): how many voices begin a madrigal. [CORPUS] The 107
            // madrigals, each of the five voices left out in turn: one voice alone 50 in 100, two 6, three
            // 17, four 27. The distances between their entries, in steps of two of
            // his crotchets, and the place of the voice that begins alone.
            OneVoiceBeginsThePieceShare = 0.50,
            TwoVoicesBeginThePieceShare = 0.06,
            ThreeVoicesBeginThePieceShare = 0.17,
            AllVoicesBeginThePieceShare = 0.27,
            OpeningDistances = new(
                SecondVoice: new[] { 0, 136, 59, 21, 21, 15, 5, 6, 1, 3, 1, 1, 1 },
                ThirdVoice: new[] { 71, 49, 25, 33, 37, 20, 6, 12, 5, 3, 3, 3, 3 },
                LaterVoices: new[] { 50, 99, 28, 22, 22, 14, 11, 7, 5, 3, 1, 4, 4 },
                AfterSeveralTogether: new[] { 0, 96, 20, 120, 24, 16, 8, 28, 48, 8, 16, 52, 56 }),
            VoiceThatBeginsAloneWeights = new(HighestVoice: 27, InnerVoice: 55, LowestVoice: 18),
            // C204 thirty-second amendment (2027-01-01): the degree each voice's first note stands on. [CORPUS] The
            // 107 madrigals; the final is the lowest note of the last chord. His lowest voice: where it begins the
            // piece 34, 0, 4, 0, 3, 3, 0; where it comes in later 31, 3, 9, 4, 10, 5, 1. Its final and its fifth are
            // fitted higher, for where the others sing already they often leave no room for them.
            VoicesFirstNoteWeights = new(
                HighestVoice: new[] { 24, 4, 18, 1, 52, 5, 3 },
                InnerVoice: new[] { 98, 11, 66, 9, 99, 20, 18 },
                LowestVoiceBeginningThePiece: new[] { 100, 0, 4, 0, 5, 3, 0 },
                LowestVoiceComingInLater: new[] { 120, 3, 9, 4, 16, 5, 1 }),
        };
        public static VoiceRangeProfile VoiceRanges { get; } = LassusProfiles.VoiceRanges with
        {
            // C204 twenty-ninth amendment (2026-12-31): counted in the 107 madrigals of five voices by the rule
            // Palestrina's were counted by. The tenor is the voice named so between the highest and the lowest, else
            // the second from the bottom. An inner voice under the tenor stands in 2 of the madrigals alone: its
            // figures stay those of Palestrina.
            LowestNote = 38, HighestNote = 81, TenorMedianLowestNote = 52,   // D2 and A5, the ends of all 107; E3
            RangesByMode = new RangesOfMode[]
            {
                new("Dorian", new(17, 32, 7, 36), new(9, 26, 0, 31), new(5, 22, -3, 26), UnderTheTenor("Dorian"), new(-4, 15, -10, 19), 10),             // 27
                new("Mixolydian", new(13, 24, 7, 33), new(5, 21, 0, 29), new(0, 14, -3, 22), UnderTheTenor("Mixolydian"), new(-8, 7, -12, 15), 7),       // 12
                new("Aeolian", new(17, 31, 6, 36), new(10, 26, 0, 31), new(5, 21, -5, 24), UnderTheTenor("Aeolian"), new(-4, 15, -12, 17), 7),           // 24
                new("Lydian", new(14, 28, 11, 33), new(7, 21, 0, 28), new(0, 16, -1, 23), UnderTheTenor("Lydian"), new(-7, 9, -8, 16), 7),               // 14
                new("Phrygian", new(19, 36, 12, 36), new(10, 25, 3, 32), new(8, 24, 0, 26), UnderTheTenor("Phrygian"), new(0, 17, -9, 19), 10),          // 16
                new("Ionian", new(16, 31, 14, 33), new(11, 26, 5, 31), new(5, 21, 4, 21), UnderTheTenor("Ionian"), new(-3, 12, -5, 14), 7),              // 10
            },
            LowestNoteAgainstTheTenors = LassusProfiles.VoiceRanges.LowestNoteAgainstTheTenors.Copy() with
            {
                HighestVoice = new[] { 9, 10, 11, 12, 12, 12, 13, 14, 14 },
                InnerVoiceAboveTheTenor = new[] { 2, 2, 3, 4, 5, 6, 7, 7, 9 },
                LowestVoice = new[] { -10, -9, -9, -8, -8, -7, -7, -7, -6 },
            },
            Spans = LassusProfiles.VoiceRanges.Spans.Copy() with
            {
                HighestVoice = new[] { 12, 14, 14, 14, 15, 15, 16, 17, 17 },
                InnerVoiceAboveTheTenor = new[] { 14, 15, 15, 16, 16, 16, 17, 17, 17 },
                Tenor = new[] { 14, 15, 16, 16, 16, 17, 17, 17, 17 },
                LowestVoice = new[] { 14, 15, 16, 17, 17, 17, 17, 19, 19 },
            },
            MiddleAgainstTheTenorsHalfSemitones = LassusProfiles.VoiceRanges.MiddleAgainstTheTenorsHalfSemitones.Copy() with
            {
                HighestVoice = new[] { 20, 21, 22, 22, 23, 24, 24, 25, 25 },
                InnerVoiceAboveTheTenor = new[] { 4, 6, 7, 8, 9, 12, 13, 14, 16 },
                LowestVoice = new[] { -17, -17, -16, -16, -15, -14, -14, -14, -13 },
            },
        };
        public static FormProfile Form { get; } = LassusProfiles.Form with
        {
            PointLengthWeights = LassusProfiles.Form.PointLengthWeights.ToArray(),
            RepeatRateByTercile = LassusProfiles.Form.RepeatRateByTercile.ToArray(),
            ChainSegmentWeights = LassusProfiles.Form.ChainSegmentWeights.ToArray(),
        };
        public static RunProfile Run { get; } = LassusProfiles.Run with { };

        /// <summary>How the voice on the last major third reached it, counted: from the second, the
        /// fourth, the fifth.</summary>
        private static Cadences.ThirdApproachShares A(double second, double fourth, double fifth)
        {
            double sum = second + fourth + fifth;
            return new(second / sum, fourth / sum, fifth / sum, 0);
        }

        private static PartRange UnderTheTenor(string mode) => PalestrinaCorpusProfiles.VoiceRanges.RangesOf(mode)!.InnerVoiceBelowTheTenor with { };
    }
}
