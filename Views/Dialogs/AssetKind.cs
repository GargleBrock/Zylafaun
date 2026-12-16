namespace Zylafaun.Views.Dialogs;

/// <summary>
/// Kinds of assets that can be created from the piano roll's Mode list, under its
/// Asset submenu (ruling D422; the kinds are D334's): a melody, and the four
/// kinds kept under the Assets window's Musica Semina folder.
/// </summary>
public enum AssetKind
{
    Melody,
    Motif,
    Row,
    IdeeFixe,
    Leitmotif,
}
