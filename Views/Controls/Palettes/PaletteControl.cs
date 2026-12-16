namespace Zylafaun.Views.Controls.Palettes
{
    /// <summary>
    /// The plain palette (ruling D252): everything a palette is, from
    /// <see cref="PaletteBase"/>, and nothing more. The one a window hosts when it
    /// wants the palette as ruled and no behaviour beyond it. Like every palette it
    /// is configured when made and not after; it has no parameterless constructor,
    /// so it cannot be placed in XAML — the host makes it in code, at the size it
    /// means to give it.
    /// </summary>
    public sealed class PaletteControl : PaletteBase
    {
        public PaletteControl(PaletteConfiguration configuration) : base(configuration) { }
    }
}
