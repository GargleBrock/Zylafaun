using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>Palestrina's profile of imitation with every value of rulings C203 and C205 off: entries that
/// begin with their bar, whole semibreves apart, on a soggetto in minims and semibreves (with the
/// weights those rhythms had then), and his counted numbers of voices. The tests of the rulings before it read the planner under these values.</summary>
internal static class ImitationWithTheValuesOff
{
    internal static readonly ImitationProfile Palestrinas = PalestrinaCorpusProfiles.Imitation with
    {
        SoggettoNotes = 0,
        SoggettoNotesKeptClear = false,
        StatementsMovedToAnotherPitch = false,
        StatementsRunPastTheCadence = false,
        RoomForASecondStatement = false,
        SoggettoCarriedOnShare = 0,
        PointEntersAtBarMiddleShare = 0,
        StatementsAfterARestShare = 0,
        EntryHalfLagWeights = new[] { 0, 0, 0, 0, 0, 0 },
        EntryOtherIntervalWeight = 0,
        AnswerFirstNoteChangedShare = 0,
        HeadRhythmWeights = SoggettoHeadRhythmWeights.None with
        {
            SemibreveThreeMinims = 907,
            FourMinims = 562,
            SemibreveTwoMinimsSemibreve = 254,
            TwoSemibrevesTwoMinims = 176,
            FourSemibreves = 169,
            TwoMinimsSemibreveMinim = 138,
            ThreeSemibrevesMinim = 81,
            TwoMinimsTwoSemibreves = 4,
        },
        HeadRhythmWeightsFromBarMiddle = SoggettoHeadRhythmWeights.None,
        VoicesStatingWeights = PalestrinaCorpusProfiles.Imitation.VoicesStatingWeights with { FourVoices = new[] { 1267, 671, 728 } },
    };
}
