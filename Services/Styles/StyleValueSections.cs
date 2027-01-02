using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Styles
{
    /// <summary>
    /// The sections of the Style Library's larger categories (his order of 2026-12-09: "organize
    /// the parameters page. It's tedious to find something there. Place the logical groupings
    /// within drop bar controls."). A category of the Parameters tab that holds many values is
    /// shown as a short list of bars, one a section; a section's bar opens the values that
    /// belong together. A value is named here by the first name of its path under its category
    /// (a table or a list is one name). A value named in no section stands under
    /// <see cref="Other"/>, so nothing is ever hidden; a test holds that every shipped value of
    /// a category with sections is named. A category not listed here is shown as one plain list.
    /// THE SESSION'S GROUPINGS, his to change.
    /// </summary>
    public static class StyleValueSections
    {
        /// <summary>The section of the values that no section names.</summary>
        public const string Other = "Other values";

        /// <summary>Two of the sections of the writing technique that stand at the top of the list in
        /// Gesualdo's style (<see cref="AtTheTopIn"/>).</summary>
        public const string SlowAndQuickSections = "Slow and quick sections", ChromaticWriting = "Chromatic writing";

        /// <summary>The dissonances that voices leap into or strike after a rest (ruling C204, twenty-eighth amendment); in
        /// Gesualdo's style it stands at the top with the two above.</summary>
        public const string LeapsIntoDissonance = "Leaps into dissonance";

        /// <summary>The section of the user's own figures: it stands below the values of no category in
        /// every style that has the technique (ruling C204, twenty-second and twenty-sixth amendments).</summary>
        public const string EnteredFigures = "Entered figures";

        private static readonly Dictionary<string, (string Name, string[] Values)[]> Sections = new(StringComparer.Ordinal)
        {
            ["ByLengthPitchTogether"] = new[]
            {
                ("Reading the given melody", new[]
                {
                    "ShortestMelodyNoteReadAsCrotchet", "RepeatedMelodyNotesJoined",
                }),
                ("Sections and their cadences", new[]
                {
                    "SectionLengthAimedAtMeasures", "ShortestSectionMeasures", "LongestSectionMeasures",
                    "SectionMeasuresMoreForEachSoggettoTone", "SectionMeasuresMoreForEachSoggettoToneAroundAGivenMelody", "SoggettoToneWeightsWhereTheProgramSets",
                    "StrictCadenceTest", "CadenceDegreeDrawnByMode", "CloseSingThroughShare", "CloseOpensAtBarMiddle",
                    "SuspensionFiguresPlanned", "ClosePlannedAtALineEndingShare", "ClosePlannedAtALineEndingSuspendedShare",
                    "FullStopAtSectionEndShare",
                }),
                ("Entries at a full cadence", new[]
                {
                    "LeadingEntryRestsThroughTheCadenceShare", "LeadingEntryBeginsAtBarMiddleShare",
                    "LeadingEntryBeginsBeforeTheArrivalShare", "CadenceVoiceRestsAMinimAfterTheArrivalShare",
                }),
                ("A cadence's sharpened note", new[]
                {
                    "SharpenedNoteApproachedByStepShare", "SharpenedNoteFromTheToneBelowShare",
                    "SharpenedNoteFillsTheBarShare", "NaturalFormBeforeASharpenedNoteWithheldShare",
                }),
                ("Rests before entries", new[]
                {
                    "VoicesRestUntilTheirEntry", "EntryRestsOfWholeBars", "EntryRestEndsAtBarMiddleShare",
                    "OpeningVoicesSilentUntilTheyEnter", "SeamRestRate", "SeamRestExtensionGivenNotes",
                    "SeamRestEndsAtBarMiddleShare",
                    "EntryOnAMinimAtBarStartBeginsAMinimEarlierShare", "EntryOnAMinimAtBarMiddleBeginsAMinimEarlierShare",
                }),
                ("A voice's last note before a rest", new[]
                {
                    "LastNoteBeforeARestHeldTheWholeBar", "LastNoteBeforeARestPricePerBit", "DissonanceBeforeRestRefused",
                    "ShortLastNoteBeforeARestHeldABarLongerShare",
                }),
                ("Note lengths", new[]
                {
                    "NoteLengthWeightsByPlace", "NoteLengthFactorsByVoice", "NoteLengthScale",
                    "LengthWithPassingNoteAheadPreference", "LengthWithNoPassingNoteAheadPrice",
                    "LengthOverBarLineFactorLowest", "LengthOverBarLineFactorUpper", "LengthEndingWhereAllVoicesStrikeFactor",
                    "CrotchetAfterCrotchetFactor", "CrotchetRunsAlsoAroundAGivenMelody", "SoggettoRhythmStatementDiscount",
                }),
                (SlowAndQuickSections, new[]
                {
                    "Tempo", "SectionPaceWeights", "PaceChangeShare", "PieceBeginsSlowShare", "SlowMeasuresAtTheEnd", "QuickSectionLengthFactor",
                    "FullStopLengthWeights", "RestAfterFullStopWeights",
                }),
                ("Quavers", new[]
                {
                    "OneQuaverShare", "TwoQuaversShare", "FourQuaversShare", "RepeatedQuaverShare", "DissonantQuaverShare", "SemiquaverShare",
                }),
                ("Runs of quick notes", new[]
                {
                    "QuaverRunsPerHundredCrotchets", "AnsweredRunShare", "RunAnswersTogetherShare", "RunAnswerCountWeights",
                    "RunAnswerDelayWeights", "BackAndForthBesideRunWeight", "QuaverRunShapeWeights",
                }),
                ("Imitation on quick figures", new[]
                {
                    "QuickFigurePointsPerHundredCrotchets", "QuickFigureStatementCountWeights", "QuickFigureDelayWeights", "QuickFigureEntryIntervalWeights",
                    "QuickFigureTogetherShare", "QuickFigureAfterRestShare", "QuickFigureReturnShare",
                    "QuickFigureRhythmWeights", "QuickFigureNoteCountWeights", "QuickFigureMelodyWeights",
                }),
                (EnteredFigures, new[]
                {
                    "EnteredOrnamentsPerHundredCrotchets", "EnteredVoiceToVoicePassagesPerHundredCrotchets", "EnteredOrnamentWeights", "EnteredVoiceToVoiceWeights",
                }),
                (ChromaticWriting, new[]
                {
                    "ChromaticSuccessionsPerHundredCrotchets", "HalfStepSlidesPerHundredCrotchets", "HalfStepSlideWeights", "ChromaticWritingNearCadenceShares", "ChromaticWritingByPaceWeights", "AlteredTriadWeights",
                    "FirstTriadLengthWeights", "SecondTriadLengthWeights", "ChromaticSuccessionWeights", "ChromaticTurnAtFullStopShare",
                }),
                (LeapsIntoDissonance, new[]
                {
                    "LeapsIntoDissonancePerHundredNotes", "DissonancesAfterARestPerHundredNotes", "LeapIntoDissonanceWeights",
                    "LeaptDissonanceWayOutWeights", "LeaptDissonanceLengthWeights", "LeaptDissonanceChordWeights",
                }),
                ("Melodic moves", new[]
                {
                    "MovePrices", "MovePricesByVoice", "WeakCrotchetMovePrices", "RockingPrice",
                    "RockingFourthNoteWithheldShare", "StepsOnlyShare", "StepsOnlySameNoteWithheldShare",
                    "StepsOnlyCountsConsonantStepsOverHeldLowest", "InflectedReturnRefused",
                }),
                ("Passing and neighbour notes", new[]
                {
                    "PassingCrotchetPreference", "HeldUnderPassingCrotchetPreference", "PassingCrotchetSkipsChordTest",
                    "PassingOnlyShare", "TurningStepWithheldShare", "MiddleCrotchetJudgedWeakShare",
                    "StrongCrotchetWithheldShare", "UpperNeighbourRefused", "UpperNeighbourUnderHeldNoteRefused",
                    "LowerNeighbourPrice", "LowerNeighbourUnderHeldNoteOverFourthOnly", "HeldOverLowerNeighbourPrice",
                    "PassingCrotchetOnWeakMinimWeight", "AscendingPassingMinimWeight",
                }),
                ("The lowest voice's passing crotchets", new[]
                {
                    "LowestFallingCrotchetDissonantWithAllOnTheSecondWithheldShare", "LowestFallingCrotchetDissonantWithAllOnTheFourthWithheldShare",
                    "LowestStepIntoUnisonAfterTheSecondCrotchetWithheldShare", "LowestStepIntoUnisonAfterTheFourthCrotchetWithheldShare",
                }),
                ("Suspensions", new[]
                {
                    "HeldSuspensionPreference", "HeldSideSeesComingSuspension", "HeldStepDownOnlyShare",
                    "HeldStepDownOnlyShareLowest", "SuspenderOnlyShare", "SuspenderOnlyMinimShare",
                    "SuspenderCountsHeldUpperVoiceOnly",
                }),
                ("Dissonance against a held note", new[]
                {
                    "DissonantOverHeldLowestWithheldAtBarStart", "DissonantOverHeldLowestWithheldAtBarMiddle",
                    "LongDissonantAtBarMiddleWithheldShare", "HeldLowestUnderDissonanceWithheldShare",
                    "HeldThroughBarMiddleUnderDissonanceWithheldShare", "StruckOverHeldLowestNotLeftDownPrices",
                    "StruckOverHeldLowestStepDownOnlyShare", "HeldUnderDissonanceNotLeftDownWithheldShare",
                }),
                ("Notes sounding together", new[]
                {
                    "IncompleteTriadPrice", "CompleteTriadStrength", "MinorTriadPrice", "RootMovePrices",
                    "VoiceCrossingPrice", "ClosingOnAHeldToneRefused", "InflectionClashRefused", "LowPairRefused",
                    "ConsonantFourthWeight", "OpeningIsFirstNoteOnly", "PreviousNoteJudgedAtItsEnd",
                }),
            },
            ["CadenceProfile"] = new[]
            {
                ("Kinds of cadence", new[]
                {
                    "OrnamentedResolutionShare", "QuaversAtTheResolutionShare", "BassizansShare", "BassStepsUpShare", "BassFromRestShare",
                    "EvasionRate", "LeadingNoteTritoneShare", "TritonePartnerClosesOnTheThirdShare",
                }),
                ("How a cadence is evaded", new[]
                {
                    "EvadedByTheRisingVoiceWeight", "EvadedByTheLowerVoiceRestingWeight",
                    "EvadedByTheLowerVoiceSteppingUpWeight", "EvadedByStrikingAgainWeight",
                }),
                ("The inner voices at a cadence", new[]
                {
                    "InnerVoiceClosesOnTheGoalWeight", "InnerVoiceClosesOnTheFifthWeight", "InnerVoiceClosesOnTheThirdWeight",
                    "InnerVoiceStepsDownUnderTheSuspensionShare", "HigherInnerVoiceStepsDownShare",
                    "InnerStepComesDownFromTheFourthShare", "ThirdBesideTheInnerStepShare",
                }),
                ("The top voice at a cadence on its highest note", new[]
                {
                    "TopVoiceClosesOnItsHighestNoteShare", "TopVoiceRisesToTheLowerOctaveShare",
                    "TopVoiceClosesOnTheLowerGoalWeight", "TopVoiceClosesOnTheThirdWeight", "TopVoiceClosesOnTheFifthWeight",
                }),
                ("Degrees and spacing", new[]
                {
                    "DegreeFinalShare", "DegreeFifthShare", "DegreeFourthShare", "DegreeSecondShare", "DegreeThirdShare",
                    "DegreeSixthShare", "DegreeSeventhShare", "SpacingQuartersMedian", "LastPointOnFinalRate",
                }),
                ("Full cadences inside a piece", new[]
                {
                    "FullCadenceShareOnTheFinal", "FullCadenceShareOnTheFifth", "FullCadenceShareOnOtherDegrees",
                    "SuspensionAtAFullStopShare",
                    "RisingVoiceClosesInItsOwnRange", "InnerVoiceRisesToTheGoalShare", "LowerInnerVoiceRisesShare",
                    "LowestVoiceStepsDownUnderTheSuspensionShare",
                    "VoiceAboveStepsDownOverTheSuspensionShare", "VoiceAboveStepsDownAlsoAroundAGivenMelody",
                }),
                ("Cadence formulas", new[]
                {
                    "CadenceFormulaShare", "CadenceFormulaThirdRaisedShare",
                }),
                ("Suspension cadences", new[]
                {
                    "SuspensionCadencesOnOtherDegrees", "SuspensionAtThePhrygianClose",
                    "SuspensionCadencesBetweenTwoWrittenVoices", "BetweenTwoWrittenVoicesShare",
                    "ChantLengthenedForTheSuspension", "ChantNoteBeforeAlsoLengthenedForTheSuspension",
                    "ChantTwoNotesBeforeLengthenedForTheSuspension",
                }),
                ("The piece's last cadence", new[]
                {
                    "LastSonorityMajorThirdDorian", "LastSonorityMajorThirdPhrygian",
                    "LastSonorityMajorThirdLydian", "LastSonorityMajorThirdMixolydian", "LastSonorityMajorThirdAeolian",
                    "LastSonorityMajorThirdIonian", "LastCloseProcedures", "LastBassWaysDorian",
                    "LastBassWaysPhrygian", "LastBassWaysLydian", "LastBassWaysMixolydian", "LastBassWaysAeolian",
                    "LastBassWaysIonian", "ClosingRepetitionShare", "SupplementumShare",
                }),
            },
            ["SonorityProfile"] = new[]
            {
                ("Triads", new[]
                {
                    "TriadTimeShare", "RootPositionShare", "RootDoubledShare", "RootMotionFifthClassShare",
                    "DissonanceResolvesToTriadShare", "ThirdInLowestVoicePrice",
                }),
                ("Diminished triads", new[]
                {
                    "DiminishedTriadsAdmitted", "TritoneLeftTogetherOntoAFourth", "DiminishedTriadsOffTheStrongMinim",
                    "DiminishedTriadsAMinimAtMost", "DiminishedRootRisesPreference",
                    "DiminishedOverDescendingLowestPreference", "DiminishedOverStandingLowestPrice",
                    "DiminishedFifthSilentUnderItsRootRefused",
                }),
                ("How much dissonance", new[]
                {
                    "DissonantVerticalCapQuarters", "OffGridCeilingScale", "StrongMinimCeilingScale",
                    "WeakMinimCeilingScale", "OutlierTensionScale", "DissonantHoldCapQuarters",
                }),
                ("Suspensions and their resolution", new[]
                {
                    "HeldSuspensionPreference", "AgentOctaveAtResolutionPrice", "AgentMovesAtResolutionPrice",
                    "AgentLeapAtResolutionPrice", "HeldDissonanceAgainstOneNoteNameRefused",
                    "HeldDissonanceOthersOnOnePitchRefusedShare", "HeldDissonanceStraightBackRefused",
                    "HeldDissonanceDoubledRefused", "RestruckDissonanceResolutionSoundingRefused",
                    "RestruckDissonanceUnderAMinimRefused", "EveryVoiceOnOneNoteNameRefused",
                }),
                ("Returning notes", new[]
                {
                    "ReturnToAPitchAnotherVoiceHoldsRefused",
                    "FourPitchesStepByStepNotStruckInParallelRefused",
                    "FourNoteNamesStepByStepStruckByThreeVoicesRefused",
                }),
                ("Against the given melody", new[]
                {
                    "CantusCrossingPriceTop", "CantusCrossingPriceInner", "CantusCrossingPriceBottom",
                    "CantusUnisonPriceTop", "CantusUnisonPriceInner", "CantusUnisonPriceBottom",
                }),
                ("Parallel fifths and octaves", new[]
                {
                    "ParallelFifthsAndOctavesOnlyAsTheLastChoice", "ParallelFifthsAndOctavesRefusedUnderNoteByNote",
                    "LowestTwoVoicesMayMoveInOctavesFromVoices", "RootPositionTriadsByStepAsHeardRefused",
                    "EveryVoiceMovingAtOnceOnBeatTwoOrFourRefused",
                }),
                ("Degrees with two forms", new[]
                {
                    "TwoFormDegreePricePerBit", "TwoFormFlatShareDorian", "TwoFormFlatSharePhrygian", "TwoFormFlatShareLydian",
                    "TwoFormFlatShareMixolydian", "OtherFormStraightAfterRefused",
                }),
                ("The opening", new[]
                {
                    "OpeningChordOnItsRoot", "OpeningConsonantMinimsForCrotchets", "OpeningSixthRefusedShare",
                    "OpeningPassingDissonanceRefusedShare", "OpeningLowestVoiceOtherDegreePrice",
                    "OpeningLowestVoiceFifthPriceShare", "OpeningLowestVoiceFourthPriceShare",
                }),
                ("The piece's last sonority", new[]
                {
                    "LastSonorityOtherTonesRefused", "LastSonorityOtherTonePrice",
                    "LastSonorityUnplannedMajorThirdRefused", "LastSonorityUnplannedMajorThirdPrice",
                }),
            },
            ["RuleWeightSettings"] = new[]
            {
                ("The line of one voice", new[]
                {
                    "stepwise-preference", "leap-recovery", "successive-leap-limit", "interval-by-value",
                    "no-outlined-dissonance", "single-climax", "mode-membership",
                }),
                ("Motion between voices", new[]
                {
                    "no-parallel-fifths", "no-parallel-octaves", "hidden-perfects", "prefer-contrary-motion",
                    "avoid-harmonic-tritone", "cross-relation", "mi-contra-fa",
                }),
                ("Beginnings and cadences", new[]
                {
                    "begin-perfect", "end-perfect", "stepwise-cadence-approach", "close-on-final", "cadence-semitone-arrival",
                }),
                ("Passing and ornamental notes", new[]
                {
                    "passing-tone", "neighbor-tone", "cambiata", "anticipation", "escape-tone",
                    "passing-crotchet-on-weak-minim", "ascending-passing-minim", "consonant-fourth",
                }),
                ("Suspensions", new[]
                {
                    "suspension-7-6", "suspension-4-3", "suspension-2-3", "suspension-9-8",
                    "suspension-preparation", "suspension-chains",
                }),
                ("How a dissonance is treated", new[]
                {
                    "unlicensed-dissonance", "resolution-down-by-step", "resolution-immediacy",
                    "weak-beat-struck-dissonance", "dissonance-density",
                }),
            },
            ["RunProfile"] = new[]
            {
                ("How many runs and how long", new[]
                {
                    "RunsPer100Notes", "LengthShares", "BottomVoiceRunRateScale", "WorkCoverageShare",
                }),
                ("Steps and leaps inside a run", new[]
                {
                    "AllStepShare", "OneLeapShare", "IntraRunStepShare",
                }),
                ("The shape of a run", new[]
                {
                    "DescentShare", "AscentShare", "BowlShare", "ArchShare", "DoubleBendShare", "WindingShare",
                    "LongestSweepShares", "TurnPerIntervalShare",
                }),
                ("Where a run stands and arrives", new[]
                {
                    "ArrivalByStepShare", "ArrivalDurationRatioMedian", "OpeningThirdShare", "MiddleThirdShare",
                    "ClosingThirdShare",
                }),
                ("A run passed from voice to voice", new[]
                {
                    "PassedRunShare", "SeamlessSeamShare", "OneSlotDelayShare", "TwoSlotDelayShare",
                    "SeamWithinStepShare", "HandoffInitiationScale",
                }),
                ("How the search weighs runs", new[]
                {
                    "IntentInitiationScale", "ContinuationBeyondTableShare", "DisciplineCostScale",
                }),
            },
            ["MelodicProfile"] = new[]
            {
                ("The lowest voice", new[]
                {
                    "BassFourthLeapCost", "BassFifthLeapCost", "BassOctaveLeapCost", "BassOrnamentCostScale",
                    "BassFloorRetouchPrice",
                }),
                ("A line's highest note", new[]
                {
                    "PeakUniqueShare", "PeakMedianPosition", "PeakLeftByStepShare", "PeakDepartureStepPreference",
                    "PeakRetouchPrice",
                }),
                // Apart from the line's values since C207 third amendment (2026-12-31): together they were seventeen.
                ("The top voice's highest note", new[]
                {
                    "TopVoiceCeilingStrength", "TopVoiceCeilingOnceShare", "TopCeilingRetouchPrice",
                    "PeakPositionShares", "HighestPhraseFirstShares", "HighestPhraseLastShares",
                    "OtherPhrasesStepsBelowTheHighestShares", "HighestNoteInMorePhrasesShares",
                    "HighestNoteEarlyAndLate", "HighestNoteLeftByLeapPrice", "HighestNoteLeftByLeapPricedShare",
                    "HighestNoteWithoutAStepDownPrice", "PhraseBeginsOnItsHighPointShare",
                }),
                ("Steps, skips and leaps", new[]
                {
                    "OctaveDescentCost", "ThirdSkipPrice", "CrotchetRunPreference", "HeldStepDownPreferenceTop",
                    "HeldStepDownPreferenceInner", "HeldStepDownPreferenceBottom",
                }),
                ("Crotchets and minims", new[]
                {
                    "CrotchetPairAtBarStartBetweenMinimsRefused",
                }),
            },
            ["TextureProfile"] = new[]
            {
                ("The texture as measured", new[]
                {
                    "StrictBlockTimeShare", "TolerantBlockTimeShare", "BlockMedianQuarters", "OpeningFirstTriadQuarters",
                }),
                ("Rests at the joins between phrases", new[]
                {
                    "FullEnsembleTimeShare", "SubsetRotationShare", "RestIntoTheNextPhraseGivenNotes",
                }),
                ("Chordal blocks", new[]
                {
                    "ChordalBlocksPlanned", "BlockTriadPrice", "BlockTwoMinimShare", "ChordalBlocksPlacedByTheSoundingMelody",
                }),
                ("Against the notes of the melody", new[]
                {
                    "WrittenVoicesHoldThroughChantNotes", "ChantSoundsUnderNoteByNote",
                    "OuterVoicesFoundTogetherUnderNoteByNote", "WrittenVoicesLengthenedByUnderNoteByNote",
                }),
            },
            ["ImitationProfile"] = new[]
            {
                ("The entries of a point", new[]
                {
                    "EntryLagWeights", "EntryHalfLagWeights", "EntryDistanceDrawnForEachAnswer",
                    "EntryOctaveWeight", "EntryFourthWeight", "EntryFifthWeight",
                    "EntryOtherIntervalWeight", "AnswerFirstNoteChangedShare", "PointEntersAtBarMiddleShare",
                    "VoicesStatingWeights", "RestBeforeEntryWeights",
                }),
                ("Where the statements find room", new[]
                {
                    "RoomForASecondStatement", "StatementsRunPastTheCadence", "SoggettoNotesKeptClear",
                    "StatementsMovedToAnotherPitch", "StatementsAtOtherIntervalsShare", "StatementsAfterARestShare",
                    "SectionsWithAPointShare", "StuckVoiceRestsEarly",
                }),
                ("The soggetto", new[]
                {
                    "SoggettoDesignsTried", "HeadRhythmWeights", "HeadRhythmWeightsFromBarMiddle", "SoggettoCarriedOnShare",
                }),
                ("The opening", new[]
                {
                    "PairedOpeningShare", "OneVoiceBeginsThePieceShare", "TwoVoicesBeginThePieceShare", "ThreeVoicesBeginThePieceShare",
                    "AllVoicesBeginThePieceShare", "OpeningDistances", "VoiceThatBeginsAloneWeights",
                    "VoicesFirstNoteWeights",
                }),
                ("Measured, not read yet", new[]
                {
                    "ImitativeEntryShare", "RhythmPreservationShare", "OpensImitativelyShare",
                }),
            },
            ["VoiceRangeProfile"] = new[]
            {
                ("The lowest and the highest note of the style", new[]
                {
                    "LowestNote", "HighestNote",
                }),
                ("The tenor's place", new[]
                {
                    "TenorMedianLowestNote", "TenorLowestNoteOctaveFrom",
                }),
                ("Each voice against the final of the mode", new[]
                {
                    "RangesByMode",
                }),
                ("Each voice against the tenor", new[]
                {
                    "LowestNoteAgainstTheTenors", "MiddleAgainstTheTenorsHalfSemitones",
                }),
                // C209: the styles for five and six voices, in the place of the section above.
                ("Each voice by its place from the top", new[]
                {
                    "RangesByPlace",
                }),
                ("From a voice's lowest note to its highest", new[]
                {
                    "Spans",
                }),
            },
            ["FormProfile"] = new[]
            {
                ("The points of imitation", new[]
                {
                    "PointLengthWeights", "ElisionRate", "RepeatRateByTercile", "RepeatRecentWindow",
                }),
                ("Runs handed from voice to voice", new[]
                {
                    "HandedChainsPer100Semibreves", "ChainSegmentWeights", "FirstPointRunRateScale", "LastPointRunRateScale",
                }),
            },
        };

        private static readonly Dictionary<string, Dictionary<string, string>> SectionByValue =
            Sections.ToDictionary(
                c => c.Key,
                c => c.Value.SelectMany(s => s.Values.Select(v => (Value: v, s.Name)))
                    .ToDictionary(x => x.Value, x => x.Name, StringComparer.Ordinal),
                StringComparer.Ordinal);

        /// <summary>True where the category of that name is shown in sections.</summary>
        public static bool Has(string category) => Sections.ContainsKey(category);

        /// <summary>The categories shown in sections.</summary>
        public static IReadOnlyCollection<string> Categories => Sections.Keys;

        /// <summary>The category's sections in their order, each with the names of its
        /// values; empty for a category shown as one plain list.</summary>
        public static IReadOnlyList<(string Name, IReadOnlyList<string> Values)> Of(string category) =>
            Sections.TryGetValue(category, out var sections)
                ? sections.Select(s => (s.Name, (IReadOnlyList<string>)s.Values)).ToList()
                : Array.Empty<(string, IReadOnlyList<string>)>();

        /// <summary>The sections of the writing technique whose bars stand above everything else in the list of
        /// that style, in their order (ruling C204 fifteenth amendment, 2026-12-27, his words: "Those are fairly
        /// abstract levels of manipulation, so put them at the top of the styles library when it's opened
        /// up for Gesualdo"). They are then not shown again under the technique. None in another style.</summary>
        public static IReadOnlyList<string> AtTheTopIn(string? styleName) =>
            styleName == StyleLibrary.Gesualdo ? new[] { SlowAndQuickSections, ChromaticWriting, LeapsIntoDissonance } : Array.Empty<string>();

        /// <summary>The sections of the writing technique whose bars stand directly below the values that belong to no
        /// category, in every style (ruling C204 twenty-sixth amendment, 2026-12-30, the user's words: "Put them below
        /// the dissonance method ID column of parameters"). They are not shown again under the technique.</summary>
        public static IReadOnlyList<string> BelowTheOwnValues { get; } = new[] { EnteredFigures };

        /// <summary>The section a value stands in: <paramref name="valueName"/> is the first
        /// name of its path under the category. <see cref="Other"/> for a value no section
        /// names; null where the category has no sections.</summary>
        public static string? SectionOf(string category, string valueName) =>
            !SectionByValue.TryGetValue(category, out var byValue) ? null
            : byValue.TryGetValue(valueName, out string? section) ? section
            : Other;
    }
}
