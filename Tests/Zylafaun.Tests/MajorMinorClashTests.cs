using Xunit;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C129 (2026-11-12): a tone may not carry both its minor and its major third on a
/// minim beat or for longer than a crotchet. The test of the sonority itself.
/// </summary>
public class MajorMinorClashTests
{
    private static int Mask(params int[] pitches)
    {
        int mask = 0;
        foreach (int p in pitches) mask |= 1 << (((p % 12) + 12) % 12);
        return mask;
    }

    [Fact]
    public void HisCase_CSharpWithEAndF_CarriesBothThirds()
    {
        // Bar 7 of the Span Test run: C sharp 3, C sharp 4, E4, the melody's F4, C sharp 5.
        Assert.True(JointVoiceSearchEngine.CarriesBothThirds(Mask(49, 61, 64, 65, 73)));
    }

    [Fact]
    public void TheCrossRelationOverARoot_CarriesBothThirds()
    {
        Assert.True(JointVoiceSearchEngine.CarriesBothThirds(Mask(50, 65, 66)));        // D with F and F sharp
        Assert.True(JointVoiceSearchEngine.CarriesBothThirds(Mask(55, 70, 71)));        // G with B flat and B
    }

    [Fact]
    public void NoChordOfTheWhiteKeysCarriesBothThirds()
    {
        // Every set of white keys: no tone of a diatonic collection has both thirds in it.
        int[] white = { 0, 2, 4, 5, 7, 9, 11 };
        for (int subset = 0; subset < 1 << 7; subset++)
        {
            int mask = 0;
            for (int i = 0; i < 7; i++) if ((subset & (1 << i)) != 0) mask |= 1 << white[i];
            Assert.False(JointVoiceSearchEngine.CarriesBothThirds(mask));
        }
    }

    [Fact]
    public void ASemitoneWithNoRootUnderIt_IsNotTheClash()
    {
        Assert.False(JointVoiceSearchEngine.CarriesBothThirds(Mask(64, 65)));           // E and F alone
        Assert.False(JointVoiceSearchEngine.CarriesBothThirds(Mask(48, 64, 65)));       // C with E and F
    }
}
