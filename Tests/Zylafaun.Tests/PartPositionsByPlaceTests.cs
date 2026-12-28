using System.Linq;
using Xunit;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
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

    // Ruling C209, stage 2: in five and six voices each voice's range goes by its place from the top.

    [Fact]
    public void PlacesFromTheTop_CountEveryVoiceFromTheHighestDown()
    {
        Assert.Equal(new[] { 3, 2, 1, 0, 4 }, MultiVoiceComposer.PlacesFromTheTop(new[]
        {
            (true, 0), (true, 1), (true, 2), (true, 3), (false, 1),
        }));
    }

    [Fact]
    public void FourVoicesAndFewer_HaveNoRangesByPlace_AndTheTenorNeverHas()
    {
        Assert.Null(PalestrinaCorpusProfiles.VoiceRanges.RangesByPlace);
        Assert.Null(PalestrinaByNumberOfVoices.RangesByPlaceFor(4));
        Assert.Null(PalestrinaByNumberOfVoices.RangesByPlaceFor(7));
        var five = PalestrinaByNumberOfVoices.RangesByPlaceFor(5)!;
        var six = PalestrinaByNumberOfVoices.RangesByPlaceFor(6)!;
        Assert.Null(five.Of(5, 3));
        Assert.Null(six.Of(6, 4));
        // The ranges for five voices are read for no other number, nor those for six.
        for (int place = 0; place < 4; place++)
        {
            Assert.Null(five.Of(4, place));
            Assert.Null(five.Of(6, place));
            Assert.Null(six.Of(5, place));
        }
        Assert.Equal(new[] { five.HighestVoice, five.SecondVoiceFromTheTop, five.ThirdVoiceFromTheTop, null, five.LowestVoice },
            System.Linq.Enumerable.Range(0, 5).Select(place => five.Of(5, place)));
        Assert.Equal(new[] { six.HighestVoice, six.SecondVoiceFromTheTop, six.ThirdVoiceFromTheTop, six.FourthVoiceFromTheTop, null, six.LowestVoice },
            System.Linq.Enumerable.Range(0, 6).Select(place => six.Of(6, place)));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(6, 3)]
    public void TheVoiceAboveTheTenor_IsMostOftenASecondTenor_AndTheVoicesStandInTheirOrder(int voices, int secondTenor)
    {
        var tenor = (Low: 53, High: 67);
        var draw = new System.Random(1);
        double tenorMiddle = (tenor.Low + tenor.High) / 2.0;
        var middles = new System.Collections.Generic.List<double>[voices];
        for (int place = 0; place < voices; place++)
        {
            middles[place] = new();
            for (int i = 0; i < 2000; i++)
            {
                var figures = PalestrinaByNumberOfVoices.RangesByPlaceFor(voices)!.Of(voices, place);
                var window = MultiVoiceComposer.DrawnPartWindow(figures is null ? P.Tenor : P.InternalAbove, tenor, draw,
                    MultiVoiceComposer.PartWindowKind.DrawnLowestThenSpan, null, figures);
                middles[place].Add((window.Lowest + window.Highest) / 2.0);
            }
        }
        double near = middles[secondTenor].FindAll(m => System.Math.Abs(m - tenorMiddle) <= 2).Count / 2000.0;
        Assert.InRange(near, 0.5, 0.85);
        for (int place = 1; place < voices; place++)
            Assert.True(System.Linq.Enumerable.Average(middles[place - 1]) > System.Linq.Enumerable.Average(middles[place]));
    }
}
