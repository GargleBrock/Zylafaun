using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// The figures of Palestrina's style for a passage of five and of six voices (ruling C224,
    /// 2027-01-01: ONE Palestrina style whose values adapt to the number of voices; it takes the
    /// place of ruling C209 first amendment, three Palestrina styles). A value of the style holds
    /// one figure, read for every number of voices, or beside it a figure for five voices, for six,
    /// or for both. The figure a value has alone is fitted to his 499 four-voice movements; the
    /// figures here are fitted to his 477 movements for five voices and his 215 for six.
    /// <para>The style's values for a number of voices are the style's own with the figures named
    /// here in their places. Every other value is NOT a copy but the style's own, the same object:
    /// a value that holds one figure is one value. A figure fitted again for four voices where the
    /// value is to keep what it had for five and six is written here as their figure.</para>
    /// <para>The figures of the writing technique By length pitch together are in its own file,
    /// <c>ByLengthPitchTogetherWritingSettings.FittedToFiveVoices</c> and
    /// <c>FittedToSixVoices</c>.</para>
    /// </summary>
    public static class PalestrinaByNumberOfVoices
    {
        /// <summary>The numbers of voices that have figures of their own.</summary>
        public static IReadOnlyList<int> Voices { get; } = new[] { 5, 6 };

        /// <summary>Palestrina's values as they are read for that number of voices (five or six).
        /// The number of free voices is left unstated: these figures are read because the passage
        /// has that many voices.</summary>
        internal static StyleSettingsPreset Preset(StyleSettingsPreset palestrinas, int voices) => palestrinas with
        {
            FiguresForVoices = voices,
            FreeVoicesAbove = null,
            FreeVoicesBelow = null,
            VoiceRangeProfile = VoiceRangesFor(voices),
            CadenceProfile = CadenceBeforeTheFittingForFourVoices(palestrinas.CadenceProfile),
        };

        /// <summary>Ruling C222 (2026-12-31) fitted five values of the cadences again for
        /// Palestrina's four voices. For five and for six voices they keep the figures they had
        /// before, until they are fitted themselves.</summary>
        private static CadenceProfile? CadenceBeforeTheFittingForFourVoices(CadenceProfile? palestrinas) => palestrinas is null ? null : palestrinas with
        {
            SuspensionCadencesOnOtherDegrees = false,
            RisingVoiceClosesInItsOwnRange = false,
            FullCadenceShareOnTheFifth = 1.0,
            LowestVoiceStepsDownUnderTheSuspensionShare = 0.78,
            VoiceAboveStepsDownOverTheSuspensionShare = 0,
        };

        /// <summary>The ranges by place for a piece of that many voices; null for four and
        /// fewer and for seven and more.</summary>
        public static RangesByPlace? RangesByPlaceFor(int voices) => voices switch { 5 => Five, 6 => Six, _ => null };

        /// <summary>The ranges by place take the place of the parts' figures; the tenor keeps
        /// its span.</summary>
        private static VoiceRangeProfile VoiceRangesFor(int voices)
        {
            var palestrinas = PalestrinaCorpusProfiles.VoiceRanges;
            return palestrinas with
            {
                RangesByPlace = RangesByPlaceFor(voices),
                LowestNoteAgainstTheTenors = new FiguresByPart(),
                Spans = new FiguresByPart(Tenor: palestrinas.Spans.Tenor),
                MiddleAgainstTheTenorsHalfSemitones = new FiguresByPart(),
            };
        }

        // Counted from Results\ambitus.csv of the Palestrina measurements (C209, stage 2), the
        // places by the voices' middle pitches.
        private static readonly RangesByPlace Five = new(
            HighestVoice: new(new[] { 9, 10, 11, 12, 12, 12, 12, 14, 14 }, new[] { 9, 10, 12, 12, 12, 12, 14, 14, 15 }, new[] { 19, 20, 21, 22, 22, 23, 24, 24, 26 }),
            SecondVoiceFromTheTop: new(new[] { 2, 2, 3, 5, 5, 5, 7, 7, 9 }, new[] { 10, 10, 12, 12, 13, 14, 15, 16, 17 }, new[] { 5, 6, 7, 9, 10, 10, 12, 13, 16 }),
            ThirdVoiceFromTheTop: new(new[] { -1, 0, 0, 0, 0, 2, 2, 2, 5 }, new[] { 10, 12, 13, 14, 14, 14, 15, 16, 16 }, new[] { 0, 0, 0, 2, 2, 3, 4, 6, 8 }),
            FourthVoiceFromTheTop: null,
            LowestVoice: new(new[] { -9, -7, -7, -7, -7, -7, -5, -5, -5 }, new[] { 12, 12, 12, 14, 14, 14, 15, 16, 16 }, new[] { -16, -14, -14, -14, -13, -12, -12, -10, -9 }));

        private static readonly RangesByPlace Six = new(
            HighestVoice: new(new[] { 11, 12, 12, 12, 14, 14, 14, 17, 19 }, new[] { 10, 12, 12, 12, 12, 14, 14, 14, 15 }, new[] { 21, 22, 24, 24, 25, 26, 28, 31, 34 }),
            SecondVoiceFromTheTop: new(new[] { 4, 7, 7, 9, 11, 12, 12, 12, 14 }, new[] { 10, 11, 12, 12, 13, 14, 14, 15, 17 }, new[] { 9, 12, 16, 18, 19, 21, 22, 24, 25 }),
            ThirdVoiceFromTheTop: new(new[] { 2, 2, 4, 4, 5, 6, 7, 7, 9 }, new[] { 10, 12, 12, 14, 14, 15, 16, 17, 17 }, new[] { 5, 7, 7, 8, 10, 10, 12, 14, 17 }),
            FourthVoiceFromTheTop: new(new[] { 0, 0, 0, 0, 2, 2, 2, 5, 7 }, new[] { 12, 14, 14, 14, 14, 14, 16, 16, 16 }, new[] { 0, 0, 0, 2, 2, 4, 6, 10, 14 }),
            LowestVoice: new(new[] { -8, -7, -7, -7, -5, -5, -5, -3, 0 }, new[] { 12, 12, 14, 14, 14, 14, 15, 16, 17 }, new[] { -15, -14, -14, -12, -12, -11, -8, -5, -2 }));
    }
}
