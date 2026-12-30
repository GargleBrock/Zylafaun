using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Gesualdo's style values (ruling C204, 2026-12-24).
    //
    // Every value is a COPY of Lassus's, in objects of his own, but those fitted to
    // Gesualdo below. Lassus's were taken as the start because, of the two styles the
    // program holds, his lie nearer to Gesualdo's by measurement: repeated notes,
    // steps, complete triads, major triads, voices striking together.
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

    /// <summary>The profile blocks of the style Gesualdo: copies of Lassus's, with the
    /// values fitted to Gesualdo so far.</summary>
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
            // He leaves it by leap at 22% of its strikes: no price on it. And a phrase of his begins
            // on its high point in 33% of them.
            HighestNoteLeftByLeapPrice = 0,
            PhraseBeginsOnItsHighPointShare = 0.33,
            // He strikes it a median 4 times in a madrigal; the program 8 times before, 5 here.
            TopCeilingRetouchPrice = 100,
        };
        public static RhythmProfile Rhythm { get; } = LassusProfiles.Rhythm with { };
        public static CadenceProfile Cadence { get; } = LassusProfiles.Cadence with
        {
            LastBassWaysDorian = LassusProfiles.Cadence.LastBassWaysDorian! with { },
            LastBassWaysPhrygian = LassusProfiles.Cadence.LastBassWaysPhrygian! with { },
            LastBassWaysLydian = LassusProfiles.Cadence.LastBassWaysLydian! with { },
            LastBassWaysMixolydian = LassusProfiles.Cadence.LastBassWaysMixolydian! with { },
            LastBassWaysAeolian = LassusProfiles.Cadence.LastBassWaysAeolian! with { },
            LastBassWaysIonian = LassusProfiles.Cadence.LastBassWaysIonian! with { },
            LastCloseProcedures = LassusProfiles.Cadence.LastCloseProcedures!.Select(line => line with { }).ToArray(),

            // Ruling C206 is built for Palestrina and Lassus; not measured in his madrigals.
            TopVoiceClosesOnItsHighestNoteShare = 1.0,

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
            FullCadenceShareOnTheFinal = 0.35,
            FullCadenceShareOnOtherDegrees = 0.9,
            // Evaded 69% of those prepared (Lassus 65): Lassus's rate stands (0.5), which gives 40.
            // The lowest voice falls a fifth or rises a fourth at 51% of them (Lassus's
            // five voices 40, Palestrina's 26); at 0.4 the program's did so at 65%, now at 50%.
            LowestVoiceStepsDownUnderTheSuspensionShare = 0.6,
            // The dissonance lasts a crotchet at 6% of them (Lassus 49, Palestrina 5), and the
            // resolution is ornamented at 15% (Lassus 50, Palestrina 8).
            QuaversAtTheResolutionShare = 0.1,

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
            // third 24% (Lassus 90 and 9, Palestrina 77 and 19): Palestrina's price, not
            // Lassus's 1500.
            ThirdInLowestVoicePrice = PalestrinaCorpusProfiles.Sonority.ThirdInLowestVoicePrice,

            // One voice's note and at once another voice's other inflection of it (B natural,
            // then B flat): 1.5 times in 100 crotchets of his music, Lassus's 0.3, Palestrina's
            // 0.1. The refusal of ruling C190 is Palestrina's; the price on the cross relation
            // (his preset's bag) still weighs it.
            OtherFormStraightAfterRefused = false,

            // His last sonority holds the major third in 106 of 107 madrigals: a voice the
            // plan left on the final or the fifth may take it.
            LastSonorityUnplannedMajorThirdRefused = false,
            LastSonorityUnplannedMajorThirdPrice = 0,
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
            // The rests before his entries in imitation, 1 to 24 minims.
            RestBeforeEntryWeights = LassusProfiles.Imitation.RestBeforeEntryWeights.Copy() with
            {
                FourVoices = new[] { 2700, 1566, 952, 768, 614, 396, 393, 272, 159, 94, 119, 126, 71, 98, 34, 51, 30, 33, 27, 43, 0, 18, 0, 28 },
                FiveVoices = new[] { 778, 453, 268, 218, 173, 113, 107, 76, 45, 27, 35, 35, 21, 28, 10, 15, 8, 10, 8, 12, 0, 5, 0, 8 },
            },
            // The opening in two pairs is Lassus's habit (0.4). Sabaino and Mangani find an
            // imitative opening in the smaller part of Books V and VI, some of them in
            // pairs at the fifth; no count of the pairs is given.
            PairedOpeningShare = 0.15,
        };
        public static VoiceRangeProfile VoiceRanges { get; } = LassusProfiles.VoiceRanges with
        {
            RangesByMode = LassusProfiles.VoiceRanges.RangesByMode.Select(line => line.Copy()).ToArray(),
            LowestNoteAgainstTheTenors = LassusProfiles.VoiceRanges.LowestNoteAgainstTheTenors.Copy(),
            Spans = LassusProfiles.VoiceRanges.Spans.Copy(),
            MiddleAgainstTheTenorsHalfSemitones = LassusProfiles.VoiceRanges.MiddleAgainstTheTenorsHalfSemitones.Copy(),
        };
        public static FormProfile Form { get; } = LassusProfiles.Form with
        {
            PointLengthWeights = LassusProfiles.Form.PointLengthWeights.ToArray(),
            RepeatRateByTercile = LassusProfiles.Form.RepeatRateByTercile.ToArray(),
            ChainSegmentWeights = LassusProfiles.Form.ChainSegmentWeights.ToArray(),
        };
        public static RunProfile Run { get; } = LassusProfiles.Run with { };
    }
}
