using Xunit;
using Zylafaun.Services.Composing;
using P = Zylafaun.Services.Composing.MultiVoiceComposer.PartPosition;

namespace Zylafaun.Tests;

/// <summary>
/// RULINGS C62 seventh amendment (2026-10-30): each voice's corpus position is
/// its place in the texture, the tenor the voice second from the bottom,
/// whichever voice carries the Cantus line. The voices are given as their side
/// of the Cantus line and their stack distance from it (the Cantus line itself
/// above, at distance 0).
/// </summary>
public class PartPositionsByPlaceTests
{
    [Fact]
    public void TwoAboveOneBelow_TheCantusLineIsThirdFromTheTop_AndIsTheTenor()
    {
        var positions = MultiVoiceComposer.PartPositionsByPlace(new[]
        {
            (true, 1), (true, 2), (true, 0), (false, 1),
        });
        Assert.Equal(new[] { P.InternalAbove, P.OuterTop, P.Tenor, P.OuterBottom }, positions);
    }

    [Fact]
    public void OneAboveTwoBelow_TheCantusLineIsTheAlto_AndTheVoiceBelowItIsTheTenor()
    {
        var positions = MultiVoiceComposer.PartPositionsByPlace(new[]
        {
            (true, 1), (false, 1), (false, 2), (true, 0),
        });
        Assert.Equal(new[] { P.OuterTop, P.Tenor, P.OuterBottom, P.InternalAbove }, positions);
    }

    [Fact]
    public void TwoVoices_TheLowerIsTheTenor()
    {
        Assert.Equal(new[] { P.OuterTop, P.Tenor },
            MultiVoiceComposer.PartPositionsByPlace(new[] { (true, 1), (true, 0) }));
        Assert.Equal(new[] { P.Tenor, P.OuterTop },
            MultiVoiceComposer.PartPositionsByPlace(new[] { (false, 1), (true, 0) }));
    }

    [Fact]
    public void FiveVoices_TwoInternalVoicesStandAboveTheTenor()
    {
        var positions = MultiVoiceComposer.PartPositionsByPlace(new[]
        {
            (true, 0), (true, 1), (true, 2), (false, 1), (false, 2),
        });
        Assert.Equal(new[] { P.InternalAbove, P.InternalAbove, P.OuterTop, P.Tenor, P.OuterBottom }, positions);
    }
}
