namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    /// <summary>
    /// Genre codes used in Cantus Index for classifying liturgical chants.
    /// </summary>
    public enum CantusGenre
    {
        /// <summary>Unknown or unspecified genre.</summary>
        Unknown = 0,

        /// <summary>Antiphon (A) - Short chant sung before/after psalms.</summary>
        Antiphon,

        /// <summary>Hymn (H) - Strophic song of praise.</summary>
        Hymn,

        /// <summary>Alleluia (Al) - Jubilant chant with melismatic vocalization.</summary>
        Alleluia,

        /// <summary>Kyrie (Ky) - "Lord, have mercy" supplication.</summary>
        Kyrie,

        /// <summary>Gloria (Gl) - Greater doxology, "Glory to God in the highest."</summary>
        Gloria,

        /// <summary>Sanctus (Sa) - "Holy, holy, holy" from the Mass Ordinary.</summary>
        Sanctus,

        /// <summary>Agnus Dei (Ag) - "Lamb of God" from the Mass Ordinary.</summary>
        AgnusDei,

        /// <summary>Benedicamus Domino (BD) - Dismissal chant, "Let us bless the Lord."</summary>
        BenedicamusDomino,

        // The Cantus Database's codes beyond the melody catalogue's, added for the
        // verse corpus (D294 forty-third amendment, 2026-10-24; the code list at
        // cantusdatabase.org/genres).

        /// <summary>Responsory (R) - the great responsory of Matins, or a short responsory.</summary>
        Responsory,

        /// <summary>Responsory verse (V) - the soloist's verse of a responsory.</summary>
        ResponsoryVerse,

        /// <summary>Versicle (W).</summary>
        Versicle,

        /// <summary>Invitatory (I) - the antiphon to the invitatory psalm.</summary>
        Invitatory,

        /// <summary>Invitatory psalm (IP) - Venite exsultemus to its tone.</summary>
        InvitatoryPsalm,

        /// <summary>Antiphon verse (AV).</summary>
        AntiphonVerse,

        /// <summary>Hymn verse (HV).</summary>
        HymnVerse,

        /// <summary>Introit (In).</summary>
        Introit,

        /// <summary>Introit verse (InV).</summary>
        IntroitVerse,

        /// <summary>Gradual (Gr) - the respond of the Mass gradual.</summary>
        Gradual,

        /// <summary>Gradual verse (GrV) - the soloist's verse of the gradual.</summary>
        GradualVerse,

        /// <summary>Alleluia verse (AlV) - where the verse is recorded apart from its Alleluia.</summary>
        AlleluiaVerse,

        /// <summary>Tract (Tc).</summary>
        Tract,

        /// <summary>Tract verse (TcV).</summary>
        TractVerse,

        /// <summary>Offertory (Of).</summary>
        Offertory,

        /// <summary>Offertory verse (OfV).</summary>
        OffertoryVerse,

        /// <summary>Communion (Cm).</summary>
        Communion,

        /// <summary>Communion verse (CmV).</summary>
        CommunionVerse,

        /// <summary>Credo (Cr).</summary>
        Credo,

        /// <summary>Sequence (Sq).</summary>
        Sequence,

        /// <summary>Sequence verse (SqV).</summary>
        SequenceVerse,

        /// <summary>Trope (Tp).</summary>
        Trope,

        /// <summary>Litany (Li).</summary>
        Litany,

        /// <summary>Varia (Va) - miscellaneous.</summary>
        Varia
    }

    /// <summary>
    /// Provides mapping between Cantus Index genre codes and <see cref="CantusGenre"/> enum values.
    /// </summary>
    public static class CantusGenreLookup
    {
        private static readonly Dictionary<string, CantusGenre> CodeToGenre = new(StringComparer.OrdinalIgnoreCase)
        {
            ["A"] = CantusGenre.Antiphon,
            ["H"] = CantusGenre.Hymn,
            ["Al"] = CantusGenre.Alleluia,
            ["Ky"] = CantusGenre.Kyrie,
            ["Gl"] = CantusGenre.Gloria,
            ["Sa"] = CantusGenre.Sanctus,
            ["Ag"] = CantusGenre.AgnusDei,
            ["BD"] = CantusGenre.BenedicamusDomino,
            ["R"] = CantusGenre.Responsory,
            ["V"] = CantusGenre.ResponsoryVerse,
            ["W"] = CantusGenre.Versicle,
            ["I"] = CantusGenre.Invitatory,
            ["IP"] = CantusGenre.InvitatoryPsalm,
            ["AV"] = CantusGenre.AntiphonVerse,
            ["HV"] = CantusGenre.HymnVerse,
            ["In"] = CantusGenre.Introit,
            ["InV"] = CantusGenre.IntroitVerse,
            ["Gr"] = CantusGenre.Gradual,
            ["GrV"] = CantusGenre.GradualVerse,
            ["AlV"] = CantusGenre.AlleluiaVerse,
            ["Tc"] = CantusGenre.Tract,
            ["TcV"] = CantusGenre.TractVerse,
            ["Of"] = CantusGenre.Offertory,
            ["OfV"] = CantusGenre.OffertoryVerse,
            ["Cm"] = CantusGenre.Communion,
            ["CmV"] = CantusGenre.CommunionVerse,
            ["Cr"] = CantusGenre.Credo,
            ["Sq"] = CantusGenre.Sequence,
            ["SqV"] = CantusGenre.SequenceVerse,
            ["Tp"] = CantusGenre.Trope,
            ["Li"] = CantusGenre.Litany,
            ["Va"] = CantusGenre.Varia
        };

        private static readonly Dictionary<CantusGenre, string> GenreToCode = CodeToGenre
            .ToDictionary(kvp => kvp.Value, kvp => kvp.Key);

        private static readonly Dictionary<CantusGenre, string> GenreToFullName = new()
        {
            [CantusGenre.Unknown] = "Unknown",
            [CantusGenre.Antiphon] = "Antiphon",
            [CantusGenre.Hymn] = "Hymn",
            [CantusGenre.Alleluia] = "Alleluia",
            [CantusGenre.Kyrie] = "Kyrie",
            [CantusGenre.Gloria] = "Gloria",
            [CantusGenre.Sanctus] = "Sanctus",
            [CantusGenre.AgnusDei] = "Agnus Dei",
            [CantusGenre.BenedicamusDomino] = "Benedicamus Domino",
            [CantusGenre.Responsory] = "Responsory",
            [CantusGenre.ResponsoryVerse] = "Responsory verse",
            [CantusGenre.Versicle] = "Versicle",
            [CantusGenre.Invitatory] = "Invitatory",
            [CantusGenre.InvitatoryPsalm] = "Invitatory psalm",
            [CantusGenre.AntiphonVerse] = "Antiphon verse",
            [CantusGenre.HymnVerse] = "Hymn verse",
            [CantusGenre.Introit] = "Introit",
            [CantusGenre.IntroitVerse] = "Introit verse",
            [CantusGenre.Gradual] = "Gradual",
            [CantusGenre.GradualVerse] = "Gradual verse",
            [CantusGenre.AlleluiaVerse] = "Alleluia verse",
            [CantusGenre.Tract] = "Tract",
            [CantusGenre.TractVerse] = "Tract verse",
            [CantusGenre.Offertory] = "Offertory",
            [CantusGenre.OffertoryVerse] = "Offertory verse",
            [CantusGenre.Communion] = "Communion",
            [CantusGenre.CommunionVerse] = "Communion verse",
            [CantusGenre.Credo] = "Credo",
            [CantusGenre.Sequence] = "Sequence",
            [CantusGenre.SequenceVerse] = "Sequence verse",
            [CantusGenre.Trope] = "Trope",
            [CantusGenre.Litany] = "Litany",
            [CantusGenre.Varia] = "Varia"
        };

        /// <summary>
        /// Parses a Cantus Index genre code (e.g., "A", "H", "Al") to the corresponding enum value.
        /// Returns <see cref="CantusGenre.Unknown"/> for unrecognized or empty codes.
        /// </summary>
        public static CantusGenre Parse(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return CantusGenre.Unknown;

            return CodeToGenre.TryGetValue(code.Trim(), out var genre) ? genre : CantusGenre.Unknown;
        }

        /// <summary>
        /// Gets the Cantus Index code for a genre (e.g., "A" for Antiphon).
        /// Returns empty string for <see cref="CantusGenre.Unknown"/>.
        /// </summary>
        public static string GetCode(CantusGenre genre)
        {
            return GenreToCode.TryGetValue(genre, out var code) ? code : "";
        }

        /// <summary>
        /// Gets the full display name for a genre (e.g., "Antiphon", "Agnus Dei").
        /// </summary>
        public static string GetFullName(CantusGenre genre)
        {
            return GenreToFullName.TryGetValue(genre, out var name) ? name : "Unknown";
        }

        /// <summary>
        /// Gets all known genre codes.
        /// </summary>
        public static IReadOnlyCollection<string> AllCodes => CodeToGenre.Keys;

        /// <summary>
        /// Gets all genre enum values (excluding Unknown).
        /// </summary>
        public static IEnumerable<CantusGenre> AllGenres => Enum.GetValues<CantusGenre>().Where(g => g != CantusGenre.Unknown);
    }
}
