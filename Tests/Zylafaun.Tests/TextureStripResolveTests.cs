using System;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint.Textures;

namespace Zylafaun.Tests;

/// <summary>
/// The texture strip's selection semantics (ISS-088): an integer position is a pure
/// anchor; a fractional position is a temporal interleave of the two contiguous
/// anchors, the fractional part being the upper anchor's share. Pure logic, no UI.
/// </summary>
public class TextureStripResolveTests
{
    private const int Anchors = 22; // the current film-strip frame count

    [Fact]
    public void ExactInteger_IsPure()
    {
        var sel = TextureStrip.Resolve(3.0, Anchors);
        var pure = Assert.IsType<TextureSelection.Pure>(sel);
        Assert.Equal(3, pure.AnchorIndex);
    }

    [Fact]
    public void WithinSnapEpsilon_SnapsToPure()
    {
        Assert.Equal(new TextureSelection.Pure(3), TextureStrip.Resolve(3.004, Anchors));
        Assert.Equal(new TextureSelection.Pure(6), TextureStrip.Resolve(5.997, Anchors));
    }

    [Fact]
    public void BetweenAnchors_InterleavesContiguousPair()
    {
        var sel = TextureStrip.Resolve(3.4, Anchors);
        var il = Assert.IsType<TextureSelection.Interleave>(sel);
        Assert.Equal(3, il.LowerIndex);
        Assert.Equal(4, il.UpperIndex);
        Assert.Equal(0.4, il.UpperShare, 6);
    }

    [Fact]
    public void UpperShare_TracksProximityToTheUpperAnchor()
    {
        // Near the lower anchor → little upper share; near the upper anchor → most.
        var low = Assert.IsType<TextureSelection.Interleave>(TextureStrip.Resolve(7.1, Anchors));
        var high = Assert.IsType<TextureSelection.Interleave>(TextureStrip.Resolve(7.9, Anchors));
        Assert.Equal(7, low.LowerIndex);
        Assert.Equal(8, low.UpperIndex);
        Assert.True(low.UpperShare < 0.2);
        Assert.True(high.UpperShare > 0.8);
    }

    [Fact]
    public void OnlyContiguousAnchorsInterleave()
    {
        // The straddled pair is always adjacent (upper = lower + 1) — never a jump.
        var il = Assert.IsType<TextureSelection.Interleave>(TextureStrip.Resolve(12.5, Anchors));
        Assert.Equal(il.LowerIndex + 1, il.UpperIndex);
    }

    [Fact]
    public void Endpoints_ArePure()
    {
        Assert.Equal(new TextureSelection.Pure(1), TextureStrip.Resolve(1.0, Anchors));
        Assert.Equal(new TextureSelection.Pure(Anchors), TextureStrip.Resolve(Anchors, Anchors));
    }

    [Fact]
    public void OutOfRange_ClampsToTheNearestEndAnchor()
    {
        Assert.Equal(new TextureSelection.Pure(1), TextureStrip.Resolve(0.3, Anchors));
        Assert.Equal(new TextureSelection.Pure(Anchors), TextureStrip.Resolve(99.0, Anchors));
    }

    [Fact]
    public void JustUnderTheTop_InterleavesTheFinalPair()
    {
        var il = Assert.IsType<TextureSelection.Interleave>(TextureStrip.Resolve(Anchors - 0.4, Anchors));
        Assert.Equal(Anchors - 1, il.LowerIndex);
        Assert.Equal(Anchors, il.UpperIndex);
    }

    [Fact]
    public void SingleAnchorStrip_AlwaysResolvesPure()
    {
        Assert.Equal(new TextureSelection.Pure(1), TextureStrip.Resolve(1.0, anchorCount: 1));
    }

    [Fact]
    public void BadAnchorCount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextureStrip.Resolve(1.0, anchorCount: 0));
    }
}
