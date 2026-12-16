using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// His "yes." of 2026-11-19 (Harmonic Flow thread): the agent writes its mode into each
/// piece it composes. These cover the reading of the mode's name
/// (<see cref="CounterpointAssetAdapter.ReadModeName"/>); that a composed piece carries it
/// is measured by HarmonicFlowComparisonProbe (the window read "Dorian on D" for 50 of 50).
/// </summary>
public class DeclaredModeTests
{
    private static MelodyAsset Asset()
        => new() { Bars = ImmutableArray<Zylafaun.Models.ChannelBar>.Empty, ResourceNameId = "declared-mode-test" };

    private static ModeContext Diatonic(int finalis, int tonicPc)
        => new(finalis, ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11).Select(s => (tonicPc + s) % 12).ToImmutableArray());

    [Fact]
    public void AnAssetWithNoFinalTakesTheFallbackHome()
    {
        var asset = Asset();
        Assert.Null(asset.FinalisMidi);
        Assert.Equal(("D", "Dorian"), CounterpointAssetAdapter.ReadModeName(asset, CounterpointRequest.DefaultModalHome)!.Value);
    }

    [Theory]
    [InlineData(60, 0, "C", "Ionian")]
    [InlineData(62, 0, "D", "Dorian")]
    [InlineData(64, 0, "E", "Phrygian")]
    [InlineData(65, 0, "F", "Lydian")]
    [InlineData(67, 0, "G", "Mixolydian")]
    [InlineData(69, 0, "A", "Aeolian")]
    [InlineData(67, 5, "G", "Dorian")]       // one flat: Dorian on G
    [InlineData(62, 5, "D", "Aeolian")]      // one flat: Aeolian on D
    public void TheFallbackNamesTheModeFromTheFinalsPlaceInItsCollection(
        int finalis, int tonicPc, string keyNote, string modeName)
    {
        var asset = Asset();
        Assert.Equal((keyNote, modeName), CounterpointAssetAdapter.ReadModeName(asset, Diatonic(finalis, tonicPc))!.Value);
    }

    [Fact]
    public void AFinalOnTheSeventhDegreeNamesNoMode()
    {
        var asset = Asset();
        Assert.Null(CounterpointAssetAdapter.ReadModeName(asset, Diatonic(71, 0)));
    }

    [Theory]
    [InlineData(1, "Dorian")]
    [InlineData(2, "Dorian")]
    [InlineData(3, "Phrygian")]
    [InlineData(4, "Phrygian")]
    [InlineData(5, "Lydian")]
    [InlineData(6, "Lydian")]
    [InlineData(7, "Mixolydian")]
    [InlineData(8, "Mixolydian")]
    public void AnAssetsOwnFinalAndModeNumberComeFirst(int modeNumber, string modeName)
    {
        var asset = Asset() with { FinalisMidi = 67, Mode = modeNumber };
        Assert.Equal(("G", modeName), CounterpointAssetAdapter.ReadModeName(asset, CounterpointRequest.DefaultModalHome)!.Value);
    }
}
