namespace Zylafaun.Services.Generators.GregorianChant.Ductus
{
    /// <summary>
    /// Genre applicability for ductus selection. Per implementation rule #9 of
    /// CHANT_MODAL_DUCTUS_CATALOGUE_V0_1, this is a real selection filter, not metadata:
    /// non-psalm-tone genres must not be forced into psalm-tone formula order.
    ///
    /// Sentinel convention: <see cref="AllChantGenres"/> is semantically equivalent to
    /// an empty <c>GenreTags</c> list on a <see cref="Ductus"/>. Both indicate the
    /// ductus applies to any genre. Empty list is reserved for "no genre information
    /// available"; <see cref="AllChantGenres"/> for "deliberately universal".
    /// </summary>
    public enum GenreTag
    {
        OfficePsalmTone,
        CanticleTone,
        IntroitTone,
        Antiphon,
        AntiphonPsalmLinkage,
        Responsory,
        Alleluia,
        Gradual,
        Tract,

        /// <summary>Deliberately universal applicability across all chant genres.</summary>
        AllChantGenres,
    }
}
