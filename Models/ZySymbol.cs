namespace Zylafaun.Models
{
    /// <summary>
    /// Musical symbol enumeration for Zylafaun.
    ///
    /// CRITICAL NOTES:
    /// - Tempo-marking symbols: ORDER IS SIGNIFICANT (slowest to fastest).
    /// - Clef symbols: ORDER IS SIGNIFICANT (enumeration order).
    /// - All other values can be safely modified as long as serialization compatibility is maintained.
    ///
    /// RANGE CONVENTION (Version 3.0):
    /// Every semantic section is bracketed by two sentinel members holding that
    /// section's inclusive boundary numbers. A section is a GROUP (called a type until
    /// 2026-11-21, D521 third amendment). The BEGIN sentinel is the section's GROUP
    /// NAME, written all in capitals with underscores between words (MODES, SCALES,
    /// TEMPO_MARKINGS; his order 2026-11-17); the END sentinel is the same words in
    /// mixed case followed by RangeEnd (ModesRangeEnd, TempoMarkingsRangeEnd). A name
    /// all in capitals is therefore a group and nothing else: ZySymbolGroups reads the
    /// groups from these names, and the symbol search's Groups setting answers to them
    /// ("modes" shows all and only the symbols of the MODES section). Membership is
    /// asked ONLY by name against the sentinels — never with a literal number:
    ///     sym &gt;= ZySymbol.MODES &amp;&amp; sym &lt;= ZySymbol.ModesRangeEnd
    /// A sub-range nests strictly inside its parent range, so a member of the sub-range
    /// answers yes to both the sub-range test and the parent test (a tonal scale IS a
    /// scale). Sentinels hold numbers of their own, never shared with a real member,
    /// because symbols serialize by NAME and a shared number would make the name
    /// ambiguous. UI lists built from Enum.GetNames must skip the sentinels
    /// (ZySymbolGroups.IsSentinel) — sentinels are boundaries, not choosable symbols.
    ///
    /// Version: 3.5 (2026-11-21) - The sections are called GROUPS, not types, at his order
    ///          (D521 third amendment); no member renamed.
    /// Version: 3.4 (2026-11-19) - TUNINGS [12000..12999] added, empty, at his order; the
    ///          windows show type names in capitalized words ("Tempo Markings"), the
    ///          capitals staying here, where they mark the type delimiters.
    /// Version: 3.3 (2026-11-17) - Begin sentinels renamed to capital type names, as
    ///          MODES already was (ScalesRangeBegin became SCALES, and so on).
    /// Version: 3.2 (2026-11-09) - D477 and its first amendment: each authentic mode and
    ///          its plagal mode a symbol, by full name (Dorian, Hypodorian, …); Aeolian
    ///          alone has no plagal partner.
    /// Version: 3.1 (2026-09-07) - Grouped segments step by 1,000 consistently: each
    ///          top-level section occupies a 1,000-number band ([1000..1999],
    ///          [2000..2999], ...), members keeping their offsets within the band.
    /// Version: 3.0 (2026-07-17, IN REVISION) - Range sentinels; modes/scales separated
    ///          (modes are modal; Major/Minor/HarmonicMinor/MelodicMinor are TONAL scales).
    /// Version: 2.0 (2025-12-09) - Cleaned up from legacy 300+ symbols to ~80 essential symbols.
    /// </summary>
    public enum ZySymbol : int
    {
        // ═══════════════════════════════════════════════════════════════════════════════
        // CORE SYMBOLS
        // ═══════════════════════════════════════════════════════════════════════════════

        Undefined = 0,

        // ───────────────────────────────────────────────────────────────────────────────
        // SYMBOLIC INFERENCE [1000..1999] - New symbols for IInferenceArbiter (resource system)
        // ───────────────────────────────────────────────────────────────────────────────

        /// <summary>Mode specification (value: a mode symbol, authentic or plagal by its name,
        /// such as Dorian or Hypodorian — D477)</summary>
        Mode = 1000,

        /// <summary>Root pitch specification (value: MIDI note number 0-127)</summary>
        Tonic = 1001,

        /// <summary>Cadence type marker (value: cadence symbol)</summary>
        Cadence = 1002,

        /// <summary>Phrase-level structural marker (value: boolean true)</summary>
        Phrase = 1003,

        /// <summary>Texture density parameter (value: double 0.0-1.0)</summary>
        TextureDensity = 1004,

        /// <summary>Harmonic rhythm specification (value: int[] beats per chord)</summary>
        HarmonicRhythm = 1005,

        /// <summary>Register constraint (value: pitch range object)</summary>
        Register = 1006,

        /// <summary>Tempo value in BPM (value: integer)</summary>
        Tempo = 1007,

        /// <summary>
        /// LEGACY. Time shape is now a fixed property of every attribute
        /// (ZyAttribute.TimeShape), not an atom, so this symbol is no longer
        /// offered when building one. It stays in the closed vocabulary because
        /// sketches saved before that change hold atoms naming it (value: a
        /// BasicCurveShape name — Flat, Increasing, …).
        /// </summary>
        TimeShape = 1008,

        /// <summary>
        /// Modifier atom of an idiom's attribute (D592, his words 2026-12-17): the attribute
        /// names an ORGANIZING ELEMENT of the piece, whose placing is read from other data,
        /// the form. An idiom's Mode attribute without it applies over the whole piece; with
        /// it, each part's mode is the form's (its key signatures), the idiom's value standing
        /// where the form gives none. No value.
        /// </summary>
        OrganizingElement = 1009,

        // Cadence type symbols
        /// <summary>Perfect authentic cadence (V-I)</summary>
        PerfectAuthentic = 1020,

        /// <summary>Plagal cadence (IV-I, "Amen cadence")</summary>
        Plagal = 1021,

        /// <summary>Deceptive cadence (V-vi)</summary>
        Deceptive = 1022,

        /// <summary>Half cadence (ends on V)</summary>
        Half = 1023,

        /// <summary>Phrygian half cadence (iv6-V in minor)</summary>
        PhrygianHalfCadence = 1024,

        // ═══════════════════════════════════════════════════════════════════════════════
        // MODES [2000..2999]
        // A mode is more than an interval collection: it carries a final and
        // characteristic melodic behavior. Tonal scales do NOT belong here — see the
        // SCALES range. Membership test: >= MODES && <= ModesRangeEnd.
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the modes range. Not a mode.</summary>
        MODES = 2000,

        // D477 and its first amendment (his orders 2026-11-09): the modes by their full
        // names, each authentic mode and its plagal "Hypo" mode a symbol of its own —
        // Dorian and Hypodorian, Phrygian and Hypophrygian, and so on. A bare name is the
        // AUTHENTIC mode. Numbered 2100 + the mode's number in the twelve-mode count
        // (Dorian 1, Hypodorian 2, … Mixolydian 7, Hypomixolydian 8; Glarean's Ionian 11
        // and Hypoionian 12; Locrian 13 and Hypolocrian 14, theoretical, never used in
        // practice). Aeolian stays one name with no plagal partner, as it was.

        /// <summary>Aeolian mode (interval content matches the natural minor scale; modal, not tonal).
        /// The one mode without a plagal partner here (D477).</summary>
        Aeolian = 2006,

        /// <summary>Dorian, the authentic mode 1: final D, range about the final's octave above.
        /// Minor third above the final, raised 6th degree.</summary>
        Dorian = 2101,

        /// <summary>Hypodorian, the plagal mode 2: final D, range about a fourth below the final
        /// to a fifth above.</summary>
        Hypodorian = 2102,

        /// <summary>Phrygian, the authentic mode 3. Lowered 2nd degree above the final.</summary>
        Phrygian = 2103,

        /// <summary>Hypophrygian, the plagal mode 4.</summary>
        Hypophrygian = 2104,

        /// <summary>Lydian, the authentic mode 5. Raised 4th degree above the final.</summary>
        Lydian = 2105,

        /// <summary>Hypolydian, the plagal mode 6.</summary>
        Hypolydian = 2106,

        /// <summary>Mixolydian, the authentic mode 7. Lowered 7th degree above the final.</summary>
        Mixolydian = 2107,

        /// <summary>Hypomixolydian, the plagal mode 8.</summary>
        Hypomixolydian = 2108,

        /// <summary>Ionian, Glarean's authentic mode 11. Interval content matches the major
        /// scale; modal, not tonal.</summary>
        Ionian = 2111,

        /// <summary>Hypoionian, Glarean's plagal mode 12.</summary>
        Hypoionian = 2112,

        /// <summary>Locrian, authentic (lowered 2nd and 5th degrees above the final;
        /// theoretical, not used in practice).</summary>
        Locrian = 2113,

        /// <summary>Hypolocrian, plagal (theoretical).</summary>
        Hypolocrian = 2114,

        /// <summary>RANGE SENTINEL - last number of the modes range. Not a mode.</summary>
        ModesRangeEnd = 2999,

        // ═══════════════════════════════════════════════════════════════════════════════
        // SCALES [3000..3999]
        // A scale is an interval collection and nothing more.
        // Membership test: >= SCALES && <= ScalesRangeEnd.
        // Contains the nested TONAL SCALES sub-range [3010..3029]: the scales belonging
        // specifically to tonality (functional-harmonic practice). A tonal scale
        // answers yes to BOTH "is it a tonal scale?" and "is it a scale?".
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the scales range. Not a scale.</summary>
        SCALES = 3000,

        // ───────────────────────────────────────────────────────────────────────────────
        // TONAL SCALES sub-range [3010..3029] - strictly tonal (functional-harmonic)
        // Membership test: >= TONAL_SCALES && <= TonalScalesRangeEnd.
        // ───────────────────────────────────────────────────────────────────────────────

        /// <summary>RANGE SENTINEL - first number of the tonal-scales sub-range. Not a scale.</summary>
        TONAL_SCALES = 3010,

        /// <summary>Major scale (tonal practice)</summary>
        Major = 3011,

        /// <summary>Natural minor scale (tonal practice)</summary>
        Minor = 3012,

        /// <summary>Harmonic minor scale (natural minor with raised 7th)</summary>
        HarmonicMinor = 3013,

        /// <summary>Melodic minor scale, ascending form (raised 6th and 7th)</summary>
        MelodicMinor = 3014,

        /// <summary>RANGE SENTINEL - last number of the tonal-scales sub-range. Not a scale.</summary>
        TonalScalesRangeEnd = 3029,

        // ───────────────────────────────────────────────────────────────────────────────
        // Other scales (within the scales range, outside the tonal sub-range)
        // ───────────────────────────────────────────────────────────────────────────────

        /// <summary>Aeolian minor scale (same pitch sequence as Minor)</summary>
        AeolianMinor = 3030,

        /// <summary>Major pentatonic scale (5-note scale)</summary>
        MajorPentatonic = 3040,

        /// <summary>Minor pentatonic scale (5-note scale)</summary>
        MinorPentatonic = 3041,

        /// <summary>Whole tone scale (6-note, all whole steps)</summary>
        WholeTone = 3042,

        /// <summary>Chromatic scale (all 12 pitches)</summary>
        Chromatic = 3043,

        /// <summary>Generic pentatonic (kept for legacy compatibility)</summary>
        Pentatonic = 3044,

        /// <summary>RANGE SENTINEL - last number of the scales range. Not a scale.</summary>
        ScalesRangeEnd = 3999,

        // ═══════════════════════════════════════════════════════════════════════════════
        // CLEFS [4000..4999] - Essential for staff rendering
        // ORDER IS SIGNIFICANT (defines enumeration order for display)
        // Used by: ClefType.cs, ClefOption.cs
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the clefs range. Not a clef.</summary>
        CLEFS = 4000,

        /// <summary>Alto clef (middle C on middle line)</summary>
        AltoClef = 4001,

        /// <summary>Bass clef 8ve lower</summary>
        Bass8veClef = 4002,

        /// <summary>Bass clef (F clef, 4th line = F3)</summary>
        BassClef = 4003,

        /// <summary>Mezzo-soprano clef (middle C on 2nd line)</summary>
        MezzoSopranoClef = 4004,

        /// <summary>Tenor clef (middle C on 4th line)</summary>
        TenorClef = 4005,

        /// <summary>Treble clef 8ve lower</summary>
        Treble8veClef = 4006,

        /// <summary>Treble clef (G clef, 2nd line = G4)</summary>
        TrebleClef = 4007,

        /// <summary>Treble clef 8ve higher</summary>
        TrebleSuper8veClef = 4008,

        /// <summary>RANGE SENTINEL - last number of the clefs range. Not a clef.</summary>
        ClefsRangeEnd = 4999,

        // ═══════════════════════════════════════════════════════════════════════════════
        // TEMPO MARKINGS [5000..5999] - Essential for tempo display/conversion
        // ORDER IS SIGNIFICANT (slowest to fastest, used in tempo calculations)
        // Used by: TempoFunctionAbstraction.cs
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the tempo-markings range. Not a tempo.</summary>
        TEMPO_MARKINGS = 5000,

        /// <summary>Larghissimo (very, very slow ~ 20 BPM)</summary>
        Larghissimo = 5001,

        /// <summary>Grave (very slow ~ 40 BPM)</summary>
        Grave = 5002,

        /// <summary>Largo (slow and broad ~ 50 BPM)</summary>
        Largo = 5003,

        /// <summary>Adagio (slow ~ 66 BPM)</summary>
        Adagio = 5004,

        /// <summary>Lento (slow ~ 52 BPM)</summary>
        Lento = 5005,

        /// <summary>Andante (walking pace ~ 76 BPM)</summary>
        Andante = 5006,

        /// <summary>Moderato (moderate ~ 108 BPM)</summary>
        Moderato = 5007,

        /// <summary>Allegretto (moderately fast ~ 112 BPM)</summary>
        Allegretto = 5008,

        /// <summary>Vivace (lively ~ 140 BPM)</summary>
        Vivace = 5009,

        /// <summary>Allegro (fast ~ 132 BPM)</summary>
        Allegro = 5010,

        /// <summary>Presto (very fast ~ 168 BPM)</summary>
        Presto = 5011,

        /// <summary>Prestissimo (extremely fast ~ 200 BPM)</summary>
        Prestissimo = 5012,

        /// <summary>RANGE SENTINEL - last number of the tempo-markings range. Not a tempo.</summary>
        TempoMarkingsRangeEnd = 5999,

        // ═══════════════════════════════════════════════════════════════════════════════
        // BARLINES [6000..6999] - Essential for measure rendering
        // Used by: measure/barline rendering system
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the barlines range. Not a barline.</summary>
        BARLINES = 6000,

        /// <summary>Simple single barline</summary>
        BarlineSimple = 6001,

        /// <summary>Barline indicating key change</summary>
        BarlineKeyChange = 6002,

        /// <summary>Begin repeat barline (:|)</summary>
        BarlineBeginRepeat = 6003,

        /// <summary>Double barline at beginning of section</summary>
        BarlineDoubleBegin = 6004,

        /// <summary>Double barline at end of section (||)</summary>
        BarlineDoubleEnd = 6005,

        /// <summary>RANGE SENTINEL - last number of the barlines range. Not a barline.</summary>
        BarlinesRangeEnd = 6999,

        // ═══════════════════════════════════════════════════════════════════════════════
        // METERS [7000..7999] - Essential for meter/time signature calculations
        // Used by: ZyMeter.cs
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the meters range. Not a meter.</summary>
        METERS = 7000,

        /// <summary>Default meter (4/4)</summary>
        MeterDefault = 7001,

        /// <summary>Arrhythmic/free time</summary>
        MeterArythmic = 7002,

        /// <summary>Single grouping level meter</summary>
        MeterSingleGroupingLevel = 7003,

        /// <summary>Simple meter (beat divides into 2)</summary>
        MeterSimple = 7004,

        /// <summary>Compound meter (beat divides into 3)</summary>
        MeterCompound = 7005,

        /// <summary>Asymmetrical meter (irregular groups)</summary>
        MeterAsymmetrical = 7006,

        /// <summary>Irregular meter definition</summary>
        MeterIrregularDefinition = 7007,

        // Meter sub-categories (simple)
        /// <summary>Single simple meter (1/4, 1/8)</summary>
        MeterSingleSimple = 7010,

        /// <summary>Duple simple meter (2/4, 2/2)</summary>
        MeterDupleSimple = 7011,

        /// <summary>Triple simple meter (3/4, 3/8)</summary>
        MeterTripleSimple = 7012,

        // Meter sub-categories (compound)
        /// <summary>Single compound meter</summary>
        MeterSingleCompound = 7020,

        /// <summary>Duple compound meter (6/8)</summary>
        MeterDupleCompound = 7021,

        /// <summary>Triple compound meter (9/8, 12/8)</summary>
        MeterTripleCompound = 7022,

        /// <summary>Asymmetrical compound meter</summary>
        MeterCompoundAsymetrical = 7023,

        /// <summary>RANGE SENTINEL - last number of the meters range. Not a meter.</summary>
        MetersRangeEnd = 7999,

        // ═══════════════════════════════════════════════════════════════════════════════
        // HARMONIC ANALYSIS TYPES [8000..8999]
        // The systems by which a harmonic analysis can be performed.
        // Membership test: >= HARMONIC_ANALYSIS_TYPES && <= HarmonicAnalysisTypesRangeEnd.
        // History: these two formerly sat at 2000-2001 under an "EXTERNAL ENUM MAPPINGS -
        // DO NOT CHANGE" warning mirroring the original Zylaphon's HarmonicAnalysisType
        // enum. Verified 2026-07-17: that enum was never ported and no code references
        // these members, so the value constraint was vestigial and is lifted.
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the harmonic-analysis-types range. Not an analysis type.</summary>
        HARMONIC_ANALYSIS_TYPES = 8000,

        /// <summary>Hindemith harmonic analysis</summary>
        HindemithDisonance = 8001,

        /// <summary>Rameau harmonic analysis</summary>
        RameauDisonance = 8002,

        /// <summary>RANGE SENTINEL - last number of the harmonic-analysis-types range. Not an analysis type.</summary>
        HarmonicAnalysisTypesRangeEnd = 8999,


        // ───────────────────────────────────────────────────────────────────────────────
        // Texture types [9000..9999]
        //
        /// <summary>RANGE SENTINEL - first number of the texture-types range. Not a texture type.</summary>
        TEXTURE_TYPES = 9000,
        //
        Fugal = 9001,
        Contrpuntal = 9002,
        Monophonic = 9003, // One voice sounding alone. (Renamed from Melodic 2026-09-07, his order — "melodic" is reserved for another category.)
        Motivic = 9004,


        Homophonic_1 = 9005, //Lead predominantly with  one voice of accompaniment.
        Homophonic_2 = 9006, // Lead predominantlywith two voices of accompaniment.
        Homophonic_3 = 9007, // Lead predominantly with three voices of accompaniment.
        Homophonic_4 = 9008, // Lead predominantly with four voices of accompaniment.
        Homophonic_V = 9009, // Lead predominantly with a variable number of voices of accompaniment.
        Polyphonic = 9010, // Multiple independent voices.
        Polyphonic_2 = 9011, // 2 independent voices.
        Polyphonic_3 = 9012, // 3 independent voices.
        Polyphonic_4 = 9013, // 4 independent voices.
        Polyphonic_V = 9014, // A variable number of independent voices.
        // etc
        //
        TextureTypesRangeEnd = 9999,
        //
        // ───────────────────────────────────────────────────────────────────────────────
        // [10000..10999]
        Rhythmic = 10004,
        Harmonic = 10005,
        Motif = 10006,
        Theme = 10007,
        Melody = 10008,
        Harmony = 10009,
        Rhythm = 10010,

        /// <summary>
        /// The rhythm-cell material as a symbol (added at his order 2026-08-26,
        /// alongside the Rhythm Studio's Make Palette button; what refers to it
        /// is not yet built).
        /// </summary>
        RhythmicCells = 10011,

        // The Sememes of the asset classes that had no symbol of their own (D252
        // seventeenth amendment, his words 2026-12-15: "Meters, cadences, melodies,
        // rhythms, counterpoint agents, motifs, rows, idée fixe, leitmotifs, tunings, and
        // idioms should all be available as attributes. Their sememes correspond to their
        // asset classes"). Cadence, Melody, Motif, Rhythm and RhythmicCells stood already.
        // They stand here, beside those, in no group; Meter is not a member of METERS and
        // Tuning not of TUNINGS, whose members are meters and tunings themselves.

        /// <summary>A meter as an attribute: the Sememe of the Meters assets.</summary>
        Meter = 10012,

        /// <summary>A counterpoint agent as an attribute.</summary>
        CounterpointAgent = 10013,

        /// <summary>A tone row as an attribute (Musica Semina, Rows).</summary>
        Row = 10014,

        /// <summary>An idée fixe as an attribute (Musica Semina, Idée Fixe); the identifier cannot carry the accent.</summary>
        IdeeFixe = 10015,

        /// <summary>A leitmotif as an attribute (Musica Semina, Leitmotifs).</summary>
        Leitmotif = 10016,

        /// <summary>A tuning as an attribute.</summary>
        Tuning = 10017,

        /// <summary>A recorded idiom as an attribute.</summary>
        Idiom = 10018,

        // ───────────────────────────────────────────────────────────────────────────────
        // [11000..11999]
        // ───────────────────────────────────────────────────────────────────────────────
        /// <summary>
        /// The diatonic modal pitch system (base idiom). Formerly named Gregorian —
        /// corrected 2026-07-14: the chant repertory is a style realized on the system,
        /// not the system itself. Sketch atoms record symbols by NAME; legacy atoms
        /// carrying "Gregorian" are normalized on load in SketchFormStore.
        /// </summary>
        DiatonicModal = 11000,

        // ═══════════════════════════════════════════════════════════════════════════════
        // TUNINGS [12000..12999]
        // Added empty 2026-11-19 at his order ("add Tunings as a type delimiter. We'll add
        // the actual tunings later"). Membership test: >= TUNINGS && <= TuningsRangeEnd.
        // ═══════════════════════════════════════════════════════════════════════════════

        /// <summary>RANGE SENTINEL - first number of the tunings range. Not a tuning.</summary>
        TUNINGS = 12000,

        /// <summary>RANGE SENTINEL - last number of the tunings range. Not a tuning.</summary>
        TuningsRangeEnd = 12999
    }
}
