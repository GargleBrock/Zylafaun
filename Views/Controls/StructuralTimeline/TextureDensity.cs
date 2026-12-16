namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Bridges the continuous "general ornamentation" slider [0,1] and the discrete
/// <see cref="TextureState"/> the generation pipeline consumes (syllabic → neumatic
/// → melismatic). The slider is the unit-level front-end; the enum stays the internal
/// carrier, so the value is quantized into three equal bands. Bucket CENTRES are used
/// for the reverse map so a round-trip lands a slider squarely in its band.
/// </summary>
public static class TextureDensity
{
    /// <summary>Maps a [0,1] slider value to the texture band it falls in.</summary>
    public static TextureState ToTexture(double value)
    {
        if (value < 1.0 / 3.0) return TextureState.Recitative;
        if (value < 2.0 / 3.0) return TextureState.SemiOrnate;
        return TextureState.Ornate;
    }

    /// <summary>Maps a texture to the centre of its [0,1] band (for setting the slider).</summary>
    public static double ToValue(TextureState texture) => texture switch
    {
        TextureState.Recitative => 1.0 / 6.0,  // 0.167 — centre of [0, 1/3)
        TextureState.Ornate => 5.0 / 6.0,       // 0.833 — centre of [2/3, 1]
        _ => 0.5                                 // SemiOrnate — centre of [1/3, 2/3)
    };
}
