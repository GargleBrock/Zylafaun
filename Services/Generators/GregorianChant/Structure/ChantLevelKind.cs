namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// Represents Level 3 chant-level units in the chant ontology.
/// Self-delimiting or terminal musical objects.
/// </summary>
/// <remarks>
/// From chant_ontology.md:
/// These may contain phrases and/or formal modules internally.
/// </remarks>
public enum ChantLevelKind
{
    /// <summary>
    /// Antiphon: Short, self-contained chant, often framing psalm verses.
    /// Typically uses AntiphonFrame formal module.
    /// </summary>
    Antiphon,

    /// <summary>
    /// Hymn: Strophic chant with multiple stanzas sharing the same melody.
    /// Uses HymnStrophe formal module repeatedly.
    /// </summary>
    Hymn,

    /// <summary>
    /// Responsory: Call-and-response structure (R-V-R).
    /// Uses ResponsoryFrame formal module.
    /// </summary>
    Responsory,

    /// <summary>
    /// Alleluia: Festive chant with melismatic jubilus.
    /// Uses AlleluiaFrame formal module.
    /// </summary>
    Alleluia,

    /// <summary>
    /// Benedicamus Domino: Closing dismissal formula.
    /// Simple structure, often just opening and closing phrases.
    /// </summary>
    BenedicamusDomino,

    /// <summary>
    /// Introit: Entrance chant with antiphon-psalm structure.
    /// Combines antiphon with psalm tone verses.
    /// </summary>
    Introit,

    /// <summary>
    /// Gradual: Responsorial chant between readings.
    /// Complex melismatic style.
    /// </summary>
    Gradual,

    /// <summary>
    /// Tract: Penitential chant without alleluia.
    /// Extended psalm-tone based structure.
    /// </summary>
    Tract,

    /// <summary>
    /// Offertory: Chant during the offering.
    /// Variable structure, often with verses.
    /// </summary>
    Offertory,

    /// <summary>
    /// Sequence: Post-Alleluia hymnic form.
    /// Paired strophes with progressive melody.
    /// </summary>
    Sequence,

    /// <summary>
    /// Undefined chant: No prescribed chant type.
    /// User-defined structure.
    /// </summary>
    UndefinedChant,

    // ── Assemblage-level chant types ─────────────────────────────────

    /// <summary>
    /// Psalm Tone: Recitational formula for singing psalm/canticle verses.
    /// Consists of Intonation, Tenor, Mediant, and Termination.
    /// </summary>
    PsalmTone,

    /// <summary>
    /// Gloria Patri (Doxology): "Glory be to the Father..." formula
    /// appended after psalm verses in the Office.
    /// </summary>
    GloriaPatri,

    /// <summary>
    /// Kyrie: "Lord, have mercy" — first item of the Mass Ordinary.
    /// Threefold litanic structure.
    /// </summary>
    Kyrie,

    /// <summary>
    /// Gloria: "Glory to God in the highest" — Mass Ordinary hymn of praise.
    /// Extended syllabic/neumatic setting.
    /// </summary>
    GloriaInExcelsis,

    /// <summary>
    /// Credo: "I believe" — Mass Ordinary profession of faith.
    /// Longest Ordinary text, typically syllabic.
    /// </summary>
    Credo,

    /// <summary>
    /// Sanctus: "Holy, holy, holy" — Mass Ordinary acclamation.
    /// Includes Benedictus section.
    /// </summary>
    Sanctus,

    /// <summary>
    /// Agnus Dei: "Lamb of God" — Mass Ordinary litanic chant.
    /// Threefold invocation with closing variant.
    /// </summary>
    AgnusDei,

    /// <summary>
    /// Communion: Chant accompanying the communion procession.
    /// Antiphonal structure similar to Introit.
    /// </summary>
    Communion,

    /// <summary>
    /// Litany: Iterative invocation-response prayer form.
    /// Repeated formula with varying petitions.
    /// </summary>
    Litany
}

/// <summary>
/// Extension methods for ChantLevelKind.
/// </summary>
public static class ChantLevelKindExtensions
{
    /// <summary>
    /// Returns the display name for this chant kind.
    /// </summary>
    public static string DisplayName(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Antiphon => "Antiphon",
        ChantLevelKind.Hymn => "Hymn",
        ChantLevelKind.Responsory => "Responsory",
        ChantLevelKind.Alleluia => "Alleluia",
        ChantLevelKind.BenedicamusDomino => "Benedicamus Domino",
        ChantLevelKind.Introit => "Introit",
        ChantLevelKind.Gradual => "Gradual",
        ChantLevelKind.Tract => "Tract",
        ChantLevelKind.Offertory => "Offertory",
        ChantLevelKind.Sequence => "Sequence",
        ChantLevelKind.UndefinedChant => "Undefined Chant",
        ChantLevelKind.PsalmTone => "Psalm Tone",
        ChantLevelKind.GloriaPatri => "Gloria Patri",
        ChantLevelKind.Kyrie => "Kyrie",
        ChantLevelKind.GloriaInExcelsis => "Gloria",
        ChantLevelKind.Credo => "Credo",
        ChantLevelKind.Sanctus => "Sanctus",
        ChantLevelKind.AgnusDei => "Agnus Dei",
        ChantLevelKind.Communion => "Communion",
        ChantLevelKind.Litany => "Litany",
        _ => kind.ToString()
    };

    /// <summary>
    /// Returns a brief description of this chant kind.
    /// </summary>
    public static string Description(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Antiphon => "Short, self-contained chant framing psalms",
        ChantLevelKind.Hymn => "Strophic chant with repeated melody",
        ChantLevelKind.Responsory => "Call-and-response structure",
        ChantLevelKind.Alleluia => "Festive chant with melismatic jubilus",
        ChantLevelKind.BenedicamusDomino => "Closing dismissal formula",
        ChantLevelKind.Introit => "Entrance chant with psalm verses",
        ChantLevelKind.Gradual => "Responsorial chant between readings",
        ChantLevelKind.Tract => "Penitential psalm-based chant",
        ChantLevelKind.Offertory => "Chant during the offering",
        ChantLevelKind.Sequence => "Post-Alleluia hymnic form",
        ChantLevelKind.UndefinedChant => "User-defined structure",
        ChantLevelKind.PsalmTone => "Recitational formula for psalm verses",
        ChantLevelKind.GloriaPatri => "Doxology appended after psalm verses",
        ChantLevelKind.Kyrie => "Threefold litanic mercy invocation",
        ChantLevelKind.GloriaInExcelsis => "Hymn of praise in the Mass Ordinary",
        ChantLevelKind.Credo => "Profession of faith in the Mass Ordinary",
        ChantLevelKind.Sanctus => "Holy acclamation in the Mass Ordinary",
        ChantLevelKind.AgnusDei => "Litanic Lamb of God invocation",
        ChantLevelKind.Communion => "Processional chant at communion",
        ChantLevelKind.Litany => "Iterative invocation-response prayer",
        _ => ""
    };

    /// <summary>
    /// Returns whether this chant kind typically includes psalm verses.
    /// </summary>
    public static bool TypicallyIncludesPsalmVerses(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Introit => true,
        ChantLevelKind.Tract => true,
        ChantLevelKind.PsalmTone => true,
        ChantLevelKind.GloriaPatri => true,
        _ => false
    };

    /// <summary>
    /// Returns whether this chant kind is primarily melismatic.
    /// </summary>
    public static bool IsMelismatic(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Alleluia => true,
        ChantLevelKind.Gradual => true,
        ChantLevelKind.Offertory => true,
        _ => false
    };

    /// <summary>
    /// Returns an abbreviation for timeline display (5 characters).
    /// </summary>
    public static string Letter(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Antiphon => "Antph",
        ChantLevelKind.Hymn => "Hymn",
        ChantLevelKind.Responsory => "Rspsr",
        ChantLevelKind.Alleluia => "Allel",
        ChantLevelKind.BenedicamusDomino => "BndDm",
        ChantLevelKind.Introit => "Intro",
        ChantLevelKind.Gradual => "Gradl",
        ChantLevelKind.Tract => "Tract",
        ChantLevelKind.Offertory => "Offer",
        ChantLevelKind.Sequence => "Seqnc",
        ChantLevelKind.UndefinedChant => "Undef",
        ChantLevelKind.PsalmTone => "Psalm",
        ChantLevelKind.GloriaPatri => "GlPat",
        ChantLevelKind.Kyrie => "Kyrie",
        ChantLevelKind.GloriaInExcelsis => "Glria",
        ChantLevelKind.Credo => "Credo",
        ChantLevelKind.Sanctus => "Sanct",
        ChantLevelKind.AgnusDei => "Agnus",
        ChantLevelKind.Communion => "Commn",
        ChantLevelKind.Litany => "Litny",
        _ => "?"
    };

    /// <summary>
    /// Returns a compact abbreviation for palette display (1-3 characters).
    /// </summary>
    public static string ShortLetter(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Antiphon => "A",
        ChantLevelKind.Hymn => "H",
        ChantLevelKind.Responsory => "Rsp",
        ChantLevelKind.Alleluia => "All",
        ChantLevelKind.BenedicamusDomino => "BD",
        ChantLevelKind.Introit => "In",
        ChantLevelKind.Gradual => "Gr",
        ChantLevelKind.Tract => "Tr",
        ChantLevelKind.Offertory => "Of",
        ChantLevelKind.Sequence => "Sq",
        ChantLevelKind.UndefinedChant => "U",
        ChantLevelKind.PsalmTone => "Ps",
        ChantLevelKind.GloriaPatri => "GP",
        ChantLevelKind.Kyrie => "Ky",
        ChantLevelKind.GloriaInExcelsis => "Gl",
        ChantLevelKind.Credo => "Cr",
        ChantLevelKind.Sanctus => "Sa",
        ChantLevelKind.AgnusDei => "AD",
        ChantLevelKind.Communion => "Co",
        ChantLevelKind.Litany => "Lt",
        _ => "?"
    };

    /// <summary>
    /// Returns the Cantus Index genre code for this chant kind, or null when
    /// no direct mapping exists (in which case corpus queries should search
    /// all genres within the mode).
    /// </summary>
    public static string? CantusGenreCode(this ChantLevelKind kind) => kind switch
    {
        ChantLevelKind.Antiphon => "a",
        ChantLevelKind.Hymn => "H",
        ChantLevelKind.Responsory => "R",
        ChantLevelKind.Alleluia => "a",  // Cantus codes alleluias as antiphons
        ChantLevelKind.Introit => "I",
        ChantLevelKind.Gradual => "R",   // Graduals share responsory structure
        ChantLevelKind.Offertory => "O",
        ChantLevelKind.Communion => "a",  // Communions are antiphon-structured
        ChantLevelKind.Sequence => "H",   // Sequences share hymnic structure
        _ => null
    };
}
