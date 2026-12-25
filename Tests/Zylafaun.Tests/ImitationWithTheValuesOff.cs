using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>Palestrina's profile of imitation with every value of rulings C203 and C205 off: entries that
/// begin with their bar, whole semibreves apart, on a subject in minims and semibreves (with the
/// weights those rhythms had then), and his counted numbers of voices. The tests of the rulings before it read the planner under these values.</summary>
internal static class ImitationWithTheValuesOff
{
    internal static readonly ImitationProfile Palestrinas = PalestrinaCorpusProfiles.Imitation with
    {
        SubjectNotes = 0,
        SubjectNotesKeptClear = false,
        StatementsMovedToAnotherPitch = false,
        StatementsRunPastTheCadence = false,
        RoomForASecondStatement = false,
        SubjectCarriedOnShare = 0,
        PointEntersAtBarMiddleShare = 0,
        StatementsAfterARestShare = 0,
        EntryHalfLagWeights = new[] { 0, 0, 0, 0, 0, 0 },
        EntryOtherIntervalWeight = 0,
        AnswerFirstNoteChangedShare = 0,
        HeadRhythmWeights = SubjectHeadRhythmWeights.None with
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
        HeadRhythmWeightsFromBarMiddle = SubjectHeadRhythmWeights.None,
        VoicesStatingWeights = PalestrinaCorpusProfiles.Imitation.VoicesStatingWeights with { FourVoices = new[] { 1267, 671, 728 } },
    };
}
