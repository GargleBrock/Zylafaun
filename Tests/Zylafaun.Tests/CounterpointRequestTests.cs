using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C126 (2026-11-09): the one request the counterpoint deployment takes, and its
/// reading of the requested mode (the sketch's mode attribute, D473 first amendment).
/// </summary>
public class CounterpointRequestTests
{
    private static int[] WhiteKeys => new[] { 0, 2, 4, 5, 7, 9, 11 };

    [Fact]
    public void NoMode_IsTheDefaultHome_DDorian()
    {
        var ctx = CounterpointRequest.DefaultModalHome;
        Assert.Equal(62, ctx.Finalis);
        Assert.Equal(WhiteKeys, ctx.PitchClasses.ToArray());
    }

    [Theory]
    [InlineData(1, 0, ChantMode.Dorian, 62)]      // D Dorian: the white keys
    [InlineData(2, 0, ChantMode.Phrygian, 64)]    // E Phrygian
    [InlineData(3, 0, ChantMode.Lydian, 65)]      // F Lydian
    [InlineData(4, 0, ChantMode.Mixolydian, 67)]  // G Mixolydian
    public void TheFourModesOnTheirUntransposedFinals_AreTheWhiteKeys(
        int letter, int alteration, ChantMode mode, int finalis)
    {
        foreach (var ambitus in new[] { ModeAmbitus.Authentic, ModeAmbitus.Plagal })
        {
            var ctx = CounterpointRequest.ModeContextOf(
                new ChantModeSignature(letter, alteration, mode, ambitus));
            Assert.Equal(finalis, ctx.Finalis);
            Assert.Equal(WhiteKeys, ctx.PitchClasses.ToArray());
        }
    }

    [Fact]
    public void GDorian_TakesOneFlat()
    {
        // The final G on Dorian's degree: the F-major collection, B flat.
        var ctx = CounterpointRequest.ModeContextOf(
            new ChantModeSignature(4, 0, ChantMode.Dorian, ModeAmbitus.Authentic));
        Assert.Equal(67, ctx.Finalis);
        Assert.Equal(new[] { 0, 2, 4, 5, 7, 9, 10 }, ctx.PitchClasses.ToArray());
    }

    [Fact]
    public void ARequestWithNoMelodyAndNoCommissioner_FailsWithoutThrowing()
    {
        var agent = Zylafaun.Services.Generators.Counterpoint.CounterpointStyleAgentDefinition.CreateNew(
            "Request test agent",
            new System.Collections.Generic.List<Zylafaun.Services.Generators.Counterpoint.TextureUnitEntry>
                { new("organum-a", 1.0) });
        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), new CounterpointRequest(agent, 1));
        Assert.False(result.Success);
        Assert.Contains("No melody", result.Message);
    }
}
