using Zylafaun.Models.Palettes;

namespace Zylafaun.Tests;

/// <summary>
/// For the tests of the palette as stored, which ask no attribute store: a function that
/// needs none (the System buttons stand together, and so do the Local ones), and the
/// three ordering calls with it supplied. The program's own function is
/// <c>PaletteButtonTypes.In(composition)</c>, tested in <see cref="PaletteButtonTypesTests"/>.
/// </summary>
internal static class PaletteTestOrder
{
    public static string ByScope(PaletteReference reference) => reference.Scope.ToString();

    public static bool TryAdd(this PaletteDefinition palette, PaletteReference reference) =>
        palette.TryAdd(reference, ByScope);

    public static bool Move(this PaletteDefinition palette, int fromIndex, int toIndex) =>
        palette.Move(fromIndex, toIndex, ByScope);

    public static bool CanMove(this PaletteDefinition palette, int fromIndex, int toIndex) =>
        palette.CanMove(fromIndex, toIndex, ByScope);
}
