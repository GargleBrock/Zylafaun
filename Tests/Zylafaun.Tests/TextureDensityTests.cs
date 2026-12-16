using Xunit;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// The General/Density slider's continuous value maps to the discrete TextureState
/// the pipeline consumes, in three equal bands, and a texture maps back to the centre
/// of its band so a round-trip is stable.
/// </summary>
public class TextureDensityTests
{
    [Theory]
    [InlineData(0.0, TextureState.Recitative)]
    [InlineData(0.2, TextureState.Recitative)]
    [InlineData(0.34, TextureState.SemiOrnate)]
    [InlineData(0.5, TextureState.SemiOrnate)]
    [InlineData(0.67, TextureState.Ornate)]
    [InlineData(1.0, TextureState.Ornate)]
    public void ToTexture_BandsTheValue(double value, TextureState expected)
        => Assert.Equal(expected, TextureDensity.ToTexture(value));

    [Theory]
    [InlineData(TextureState.Recitative)]
    [InlineData(TextureState.SemiOrnate)]
    [InlineData(TextureState.Ornate)]
    public void RoundTrip_TextureToValueToTexture_IsStable(TextureState texture)
        => Assert.Equal(texture, TextureDensity.ToTexture(TextureDensity.ToValue(texture)));
}
