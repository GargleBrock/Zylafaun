using Xunit;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// C74 second amendment (2026-11-20): the future-pin gate reads the interval between a free
/// candidate and another voice's planned tone from the lower of the two to the higher. Before,
/// a candidate below the planned tone had its fourths and fifths swapped (the final refused to
/// the lowest voice under a planned fifth, which closed pieces on the minor third).
/// </summary>
public class FuturePinIntervalTests
{
    private const int A3 = 57;

    [Fact]
    public void ACandidateBelowThePlannedTone_IsReadFromTheCandidateUp()
    {
        Assert.Equal(7, JointVoiceSearchEngine.FuturePinInterval(50, A3));   // D3 under A3: a fifth
        Assert.Equal(7, JointVoiceSearchEngine.FuturePinInterval(38, A3));   // D2 under A3: a twelfth
        Assert.Equal(5, JointVoiceSearchEngine.FuturePinInterval(52, A3));   // E3 under A3: a fourth
        Assert.Equal(5, JointVoiceSearchEngine.FuturePinInterval(40, A3));   // E2 under A3: an eleventh
    }

    [Fact]
    public void ACandidateAboveThePlannedTone_IsReadFromThePlannedToneUp()
    {
        Assert.Equal(5, JointVoiceSearchEngine.FuturePinInterval(62, A3));   // D4 over A3: a fourth
        Assert.Equal(7, JointVoiceSearchEngine.FuturePinInterval(64, A3));   // E4 over A3: a fifth
        Assert.Equal(0, JointVoiceSearchEngine.FuturePinInterval(69, A3));   // A4: an octave
    }

    [Fact]
    public void TheOtherIntervals_ReadAsTheySound()
    {
        Assert.Equal(4, JointVoiceSearchEngine.FuturePinInterval(53, A3));   // F3 under A3: a major third
        Assert.Equal(3, JointVoiceSearchEngine.FuturePinInterval(60, A3));   // C4 over A3: a minor third
        Assert.Equal(9, JointVoiceSearchEngine.FuturePinInterval(48, A3));   // C3 under A3: a major sixth
        Assert.Equal(2, JointVoiceSearchEngine.FuturePinInterval(55, A3));   // G3 under A3: a second
        Assert.Equal(6, JointVoiceSearchEngine.FuturePinInterval(51, A3));   // E flat 3 under A3: a tritone
    }

    // ── C74 third amendment: a fourth against a planned tone is priced, never refused ──

    private static JointVoiceSearchEngine.FuturePinClash Judged(int pitch, bool strong = true, bool licensable = false)
        => JointVoiceSearchEngine.FuturePinClashOf(pitch, A3, strong, licensable);

    [Fact]
    public void AFourthAgainstAPlannedTone_IsPriced_BelowItAndAboveIt()
    {
        // E3 under the planned A3 (the Phrygian plagal close's E under the voice that falls
        // to G sharp) and D4 over it: priced even where the planned tone stands at its
        // given note's first attack.
        Assert.Equal(JointVoiceSearchEngine.FuturePinClash.Priced, Judged(52));
        Assert.Equal(JointVoiceSearchEngine.FuturePinClash.Priced, Judged(40));
        Assert.Equal(JointVoiceSearchEngine.FuturePinClash.Priced, Judged(62));
    }

    [Fact]
    public void TheConsonances_AreNoClash()
    {
        foreach (int pitch in new[] { 50, 38, 64, 69, 57, 53, 60, 48, 65, 61 })   // fifths, octave, unison, thirds, sixths
            Assert.Equal(JointVoiceSearchEngine.FuturePinClash.None, Judged(pitch));
    }

    [Fact]
    public void ASecondASeventhOrATritone_IsRefusedAtAStrongPlannedTone_AndPricedElsewhere()
    {
        foreach (int pitch in new[] { 55, 59, 58, 56, 46, 68, 51, 63 })   // G3, B3, B flat 3, G sharp 3, B flat 2, G sharp 4, E flat 3, E flat 4
        {
            Assert.Equal(JointVoiceSearchEngine.FuturePinClash.Refused, Judged(pitch));
            Assert.Equal(JointVoiceSearchEngine.FuturePinClash.Priced, Judged(pitch, strong: false));
            Assert.Equal(JointVoiceSearchEngine.FuturePinClash.Priced, Judged(pitch, licensable: true));
        }
    }
}
