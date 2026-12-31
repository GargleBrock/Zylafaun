using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.Counterpoint
{
    /// <summary>
    /// Palestrina's styles for a piece of five and of six voices (ruling C209 first amendment,
    /// 2026-12-27, his "2b": three Palestrina styles, one for each number of voices). The style
    /// Palestrina is the one for four voices and fewer; its values are fitted to his 499
    /// four-voice movements. The two here are fitted to his 477 movements for five voices and
    /// his 215 for six.
    /// <para>Each is the style Palestrina with the values named here in the place of
    /// Palestrina's. Every other value is NOT a copy but Palestrina's own, the same object, so a
    /// value fitted again for four voices would reach these two by itself: since ruling C223
    /// (2026-12-31, no style changes another) the session that fits a value for four voices
    /// writes its former figure here, and the lists of shipped values fail until it has. Which of the three a
    /// piece reads follows from its number of voices
    /// (<see cref="Styles.StyleLibrary.NameForVoices"/>); an agent is saved under the name
    /// Palestrina.</para>
    /// <para>The values of the writing technique By length pitch together are in its own file,
    /// <c>ByLengthPitchTogetherWritingSettings.FittedToFiveVoices</c> and
    /// <c>FittedToSixVoices</c>.</para>
    /// </summary>
    public static class PalestrinaByNumberOfVoices
    {
        /// <summary>The preset of the style for that number of voices (five or six), made from
        /// Palestrina's. The number of free voices is left unstated: a style for five voices is
        /// read because the piece has five.</summary>
        internal static StyleSettingsPreset Preset(StyleSettingsPreset palestrinas, string name, int voices) => palestrinas with
        {
            StyleLabel = name,
            FreeVoicesAbove = null,
            FreeVoicesBelow = null,
            VoiceRangeProfile = VoiceRangesFor(voices),
            CadenceProfile = CadenceBeforeTheFittingForFourVoices(palestrinas.CadenceProfile),
        };

        /// <summary>Ruling C223 (no style changes another), at the merge of ruling C222
        /// (2026-12-31): C222 fitted five values of the cadences again for Palestrina's four
        /// voices. The styles for five and for six voices keep the figures they shipped until
        /// they are fitted themselves.</summary>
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
