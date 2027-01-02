using System;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Lassus's style values (ruling C155 tenth amendment, 2026-12-22).
    //
    // Fitted to Lassus so far: the price of the third in the lowest voice and the rule on
    // parallel triads (Sonority), and the cadence values of ruling C200 (Cadence).
    // Every other is a COPY of Palestrina's. The
    // copies are objects of their own, and the tables that Palestrina's cadence
    // profile leaves unstated are written out, so that a value measured on Lassus
    // can replace its copy here and Palestrina's stands untouched.
    // His other two tables stand beside Palestrina's: the writing technique's
    // (ByLengthPitchTogetherWritingSettings.LassusByMode, where most of the values
    // fitted to Lassus are, in FittedToLassus; and its bar rhythms) and the florid
    // weights (StyleFloridShapeChooser.ByStyle).
    //
    // To state a measured value: Palestrina's record "with { Name = value }", with
    // the figure and its source in a comment, as in StyleProfiles.cs.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The profile blocks of the style Lassus: copies of Palestrina's, with the
    /// values fitted to Lassus so far.</summary>
    public static class LassusProfiles
    {
        public static MelodicProfile Melodic { get; } = PalestrinaCorpusProfiles.Melodic with
        {
            // C207 first amendment (2026-12-26): his high points, measured in 48 of his four-voice
            // pieces of four phrases or more (25 Mass movements, 23 others; 527 phrases).
            // The high point of a phrase, by tenths of its time.
            PeakPositionShares = new[] { 28.7, 10.6, 8.6, 11.0, 10.8, 7.9, 7.2, 5.1, 4.0, 6.1 },
            HighestPhraseFirstShares = PalestrinaCorpusProfiles.Melodic.HighestPhraseFirstShares.ToArray(),
            HighestPhraseLastShares = PalestrinaCorpusProfiles.Melodic.HighestPhraseLastShares.ToArray(),
            OtherPhrasesStepsBelowTheHighestShares = new[] { 36.2, 23.8, 22.0, 11.7, 5.8, 0.5 },
            // One phrase alone reaches the highest note in 42% of the pieces, two in 19, three in 17,
            // four or more in 23; early and late in the piece no oftener than chance gives.
            TopVoiceCeilingOnceShare = 0.42,
            HighestNoteInMorePhrasesShares = new[] { 19.0, 17, 2, 8, 4, 6, 2 },
            HighestNoteEarlyAndLate = false,
            // His phrases begin on their high point in 21% of them (Palestrina 22, Gesualdo 33).
            PhraseBeginsOnItsHighPointShare = 0.21,
            // Ruling C206 (2026-12-26): his top voice strikes its highest note a median 3 times
            // in his 30 movements, once only in 27%; the program's 7 times and 4% before, 3 and
            // 17% at 50, 3 and 26% here.
            TopCeilingRetouchPrice = 200,
            // C207 third amendment (2026-12-31, his order): his top voice leaves its highest note by a
            // fall of more than a third at 12% of its strikes (34 of 277; 35 pieces and 30 Mass
            // movements); the program's at 18.8 with 25 and 0 here, 11.5 with these
            // (235 pieces of 20 seeds in 12 modes; 11.9 with 100 for the leap, 11.2 with 150).
            // C203 second amendment (2027-01-01): since his statements are moved and the voices go back
            // where they cannot go on, the top voice finds its step down without being made to look for
            // one: with these two figures it left the highest note by a leap at 3 strikes in 100. They
            // stand at Palestrina's again (25 and 0), and the price on the leap is in force in a share of
            // the phrases: in all of them 6 leaps in 100 strikes, in none 17, in half 10.6, in 0.35 of
            // them 12.2 (192 pieces each); his 12.3, and "better 10% under than 10% over".
            HighestNoteLeftByLeapPrice = 25,
            HighestNoteWithoutAStepDownPrice = 0,
            HighestNoteLeftByLeapPricedShare = 0.4,
        };
        public static RhythmProfile Rhythm { get; } = PalestrinaCorpusProfiles.Rhythm with { };
        public static CadenceProfile Cadence { get; } = PalestrinaCorpusProfiles.Cadence with
        {
            LastBassWaysDorian = PalestrinaLastBassWays.Dorian with { },
            LastBassWaysPhrygian = PalestrinaLastBassWays.Phrygian with { },
            LastBassWaysLydian = PalestrinaLastBassWays.Lydian with { },
            LastBassWaysMixolydian = PalestrinaLastBassWays.Mixolydian with { },
            LastBassWaysAeolian = PalestrinaLastBassWays.Aeolian with { },
            LastBassWaysIonian = PalestrinaLastBassWays.Ionian with { },
            LastCloseProcedures = PalestrinaLastCloseProcedures.ByMode.Select(line => line with { }).ToArray(),

            // Ruling C200 (2026-12-23), on his four-voice Masses and motets. Suspension
            // cadences in 100 semibreves: his 5.9; the program's before 2.1, almost all of them
            // on the final; now 6.0 (C200 second amendment).
            SuspensionCadencesOnOtherDegrees = true,
            SuspensionAtThePhrygianClose = true,
            RisingVoiceClosesInItsOwnRange = true,
            // Fitted again 2026-12-29 (C200 second amendment), since the lowest voice holds its
            // note under every planned suspension (C180 eighth amendment) and more of them sound:
            // at 0.7 and 0.75, the values before, 7.5 in 100 semibreves; now 6.0, his 5.9. By
            // degree, his and now: the final 2.7 and 2.7, the fifth 1.6 and 1.7, the fourth 0.6
            // and 0.6, the others 1.0 and 1.1 (186 pieces).
            // And again 2027-01-01 (C203 second amendment), since his statements are moved and the
            // voices go back where they cannot go on, so that fewer planned cadences are lost: at
            // 0.6 and 0.46 the pieces had 6.6 suspension cadences in 100 measures by the count of
            // the techniques (his 5.9; 5.6 before that amendment); now 6.0 (192 pieces).
            FullCadenceShareOnTheFinal = 0.53,
            FullCadenceShareOnOtherDegrees = 0.41,
            // Ruling C222 (2026-12-31) fitted these two again to Palestrina; Lassus keeps the
            // values he was fitted with (Gesualdo's profile, made from this one, has them too).
            FullCadenceShareOnTheFifth = 1.0,
            VoiceAboveStepsDownOverTheSuspensionShare = 0,
            // Two of three of his cadences are evaded (67%; the program's before 78, now 62).
            EvasionRate = 0.5,
            // The lowest voice falls a fifth or rises a fourth at 65% of them (Palestrina's
            // 28); at 0 the program's did so at 85%, now at 68%.
            LowestVoiceStepsDownUnderTheSuspensionShare = 0.25,
            // At 29% of them the dissonance lasts a crotchet, nearly always with two quavers
            // before the resolution (Palestrina 4.5%). At 0.65 the program reached 24%, and 36%
            // once an inner voice held its note under the suspension.
            QuaversAtTheResolutionShare = 0.55,
            // 8 of his 21 four-voice motets and songs repeat a passage in their second half.
            ClosingRepetitionShare = 0.4,

            // C200 first amendment (2026-12-23), from Pfisterer's study.
            InnerVoiceStepsDownUnderTheSuspensionShare = 0.9,
            // 8 of his 17 four-voice motets and songs go on after the last cadence.
            SupplementumShare = 0.45,

            // Ruling C206 (2026-12-26): where the goal is the highest note of the top voice (84
            // cadences of his six Masses), that voice stands on it at 7%, on the goal's third
            // at 52%, on its fifth at 7% and on the goal in a lower octave at 18%, at 11 of
            // those 18 as the voice that rises.
            TopVoiceClosesOnItsHighestNoteShare = 0.07,
            TopVoiceRisesToTheLowerOctaveShare = 0.12,
            TopVoiceClosesOnTheLowerGoalWeight = 7.2,
            TopVoiceClosesOnTheThirdWeight = 52.4,
            TopVoiceClosesOnTheFifthWeight = 7.1,
        };
        public static SonorityProfile Sonority { get; } = PalestrinaCorpusProfiles.Sonority with
        {
            // PROVISIONAL (C155 tenth amendment, first amendment, 2026-12-22).
            // Lassus puts the root in the lowest voice more often than Palestrina: 91% of
            // the time of his complete triads (his six Masses 81 to 95), against 76. The
            // program's pieces with Palestrina's 100: 57.7; with 1500 and the values of
            // FittedToLassus: 74.1. Lassus's range is not reached; 2500 brought it no
            // further. By the first technique (ByRhythmFigureFirst) 70.7 → 75.5, and as
            // many pieces were finished.
            ThirdInLowestVoicePrice = 1500,

            // Ruling C200 (2026-12-23): three voices of his may move in parallel triads by
            // step, root lowest among them, where a crossing of the voices hides it (his four
            // voices 0.2 times in 100 semibreves, his five 1.4; Palestrina 0.3 and 0.5). The rule
            // stays in force for Palestrina.
            RootPositionTriadsByStepAsHeardRefused = false,
        };
        public static TextureProfile Texture { get; } = PalestrinaCorpusProfiles.Texture with { };
        public static ImitationProfile Imitation { get; } = PalestrinaCorpusProfiles.Imitation with
        {
            // Ruling C203 (2026-12-24): counted in 53 of his movements (the clean encodings; 787
            // entries in 252 points of imitation), by the rules Palestrina's figures were counted
            // by: a phrase of five notes or more after a rest, its first four intervals those of
            // another voice's phrase begun at most eight breves before. The distances, the
            // intervals and the rhythms: his pieces of four, five and six voices together. The
            // voices stating and the rests: by the number of voices.
            EntryLagWeights = new[] { 65, 64, 66, 31, 22, 20 },
            EntryHalfLagWeights = new[] { 42, 19, 21, 19, 15, 10 },
            EntryOctaveWeight = 195,
            EntryFourthWeight = 65,
            EntryFifthWeight = 112,
            EntryOtherIntervalWeight = 122,
            AnswerFirstNoteChangedShare = 0.2,
            HeadRhythmWeights = new SoggettoHeadRhythmWeights(
                SemibreveThreeMinims: 19, FourMinims: 28, SemibreveTwoMinimsSemibreve: 4, TwoSemibrevesTwoMinims: 1,
                FourSemibreves: 0, TwoMinimsSemibreveMinim: 1, ThreeSemibrevesMinim: 0, TwoMinimsTwoSemibreves: 0,
                DottedMinimCrotchetTwoMinims: 16, DottedMinimThreeCrotchets: 16, MinimDottedMinimCrotchetMinim: 10,
                ThreeMinimsSemibreve: 9, MinimSemibreveTwoMinims: 7, MinimTwoCrotchetsMinim: 6, TwoMinimsTwoCrotchets: 5,
                ThreeMinimsDottedMinim: 0, SemibreveMinimSemibreveMinim: 0, SemibreveTwoMinimsDottedMinim: 0,
                SemibreveMinimDottedMinimCrotchet: 0, SemibreveMinimTwoSemibreves: 0, DottedSemibreveThreeMinims: 0),
            // C205 is Palestrina's: not counted in Lassus yet.
            HeadRhythmWeightsFromBarMiddle = SoggettoHeadRhythmWeights.None with { },
            VoicesStatingWeights = new WeightsByVoices(
                ThreeVoices: new[] { 10, 8 },
                FourVoices: new[] { 20, 6, 7 },
                FiveVoices: new[] { 79, 29, 17, 8 },
                SixVoices: new[] { 34, 11, 5, 0, 0 }),
            RestBeforeEntryWeights = new WeightsByVoices(
                ThreeVoices: new[] { 37, 2, 4, 3, 3, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                FourVoices: new[] { 59, 22, 11, 11, 3, 3, 1, 1, 0, 3, 1, 1, 1, 0, 1, 0, 0, 2, 0, 0, 0, 0, 0, 0 },
                FiveVoices: new[] { 179, 44, 54, 31, 29, 10, 11, 6, 9, 8, 5, 4, 2, 1, 0, 1, 0, 1, 0, 0, 0, 0, 0, 6 },
                SixVoices: new[] { 48, 9, 17, 5, 16, 3, 3, 7, 3, 2, 3, 2, 1, 1, 1, 0, 0, 0, 0, 1, 2, 0, 0, 0 }),
            // How the statements are planned and kept (C203). 41% of his four-voice phrases begin in
            // imitation; the program's before, without the paired opening, 4 to 5 in 100, now 39.
            SoggettoNotesKeptClear = true,
            // C203 second amendment (2027-01-01, his "1."): a statement that cannot be sung where it is
            // planned begins on another note, and the voices go back a bar or two where they cannot go
            // on, as in Palestrina's style. Without it one seed in 300 (seed 2: an alto and a tenor of a
            // seventh each, a tone apart) was not finished in four modes of twelve. With it every
            // statement is kept that can be, and the pieces had 5.4 points of imitation in 100 measures
            // and 60 phrases of 100 answered by another voice; his sacred four-voice pieces have 3.0 and
            // 36.5, his Masses 4.3 and 35. So only this share of the sections after the first is a
            // point; in the others the voices rest and enter with notes of their own. Fitted on
            // 192 pieces, all finished (the figures stand in the ruling).
            StatementsMovedToAnotherPitch = true,
            SectionsWithAPointShare = 0.56,
            // And a voice that cannot go on rests until its next statement only as the last way before a
            // statement is given up: resting early, all four voices sounded 67% of the time, so 71; his
            // four-voice pieces 76. (Never resting: 71 too, but seed 2 in Mixolydian lost every statement.)
            StuckVoiceRestsEarly = false,
            StatementsAfterARestShare = 0,
            StatementsRunPastTheCadence = true,
            RoomForASecondStatement = true,
            // His points have 3.6 entries; a section with its own soggetto has room for two.
            SoggettoCarriedOnShare = 0.2,
            // 64% of his phrases begin at the middle of a bar; the program's before 22%, now 62%.
            PointEntersAtBarMiddleShare = 0.75,
            // C201: the opening in two pairs, 0.39 of the four-voice works Pfisterer counted.
            PairedOpeningShare = 0.4,
            // C204 thirty-first amendment: not used; objects of his own.
            OpeningDistances = PalestrinaCorpusProfiles.Imitation.OpeningDistances.Copy(),
            VoiceThatBeginsAloneWeights = PalestrinaCorpusProfiles.Imitation.VoiceThatBeginsAloneWeights with { },
            VoicesFirstNoteWeights = PalestrinaCorpusProfiles.Imitation.VoicesFirstNoteWeights.Copy(),
        };
        /// <summary>C202: Palestrina's, in objects of his own. In the measured four-voice pieces
        /// his ranges showed no steady difference from Palestrina's.</summary>
        public static VoiceRangeProfile VoiceRanges { get; } = PalestrinaCorpusProfiles.VoiceRanges with
        {
            RangesByMode = PalestrinaCorpusProfiles.VoiceRanges.RangesByMode.Select(line => line.Copy()).ToArray(),
            LowestNoteAgainstTheTenors = PalestrinaCorpusProfiles.VoiceRanges.LowestNoteAgainstTheTenors.Copy(),
            Spans = PalestrinaCorpusProfiles.VoiceRanges.Spans.Copy(),
            MiddleAgainstTheTenorsHalfSemitones = PalestrinaCorpusProfiles.VoiceRanges.MiddleAgainstTheTenorsHalfSemitones.Copy(),
        };
        public static FormProfile Form { get; } = PalestrinaCorpusProfiles.Form with
        {
            PointLengthWeights = PalestrinaCorpusProfiles.Form.PointLengthWeights.ToArray(),
            RepeatRateByTercile = PalestrinaCorpusProfiles.Form.RepeatRateByTercile.ToArray(),
            ChainSegmentWeights = PalestrinaCorpusProfiles.Form.ChainSegmentWeights.ToArray(),
        };
        public static RunProfile Run { get; } = PalestrinaCorpusProfiles.Run with { };
    }

    /// <summary>
    /// Tells a test which of Palestrina's own values the composing code has read
    /// (C155 tenth amendment). A piece in another style that states every value must
    /// read none; the test LassusStyleTests fails, naming the value, when one is read.
    /// In the app nothing listens and nothing is changed by it.
    /// </summary>
    internal static class PalestrinaValueReads
    {
        /// <summary>Called with the name of each of Palestrina's values as it is read;
        /// null, and so silent, outside a test.</summary>
        [ThreadStatic] internal static Action<string>? Probe;

        internal static void Note(string name) => Probe?.Invoke(name);

        internal static T Of<T>(T value, string name)
        {
            Probe?.Invoke(name);
            return value;
        }
    }
}
