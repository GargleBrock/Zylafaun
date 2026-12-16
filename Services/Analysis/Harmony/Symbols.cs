// Ported from LLM_Music_Tests (E:\LLM_Music_Tests\Symbols.cs) — unchanged except namespace.
// The Symbol enum is ported whole: member ORDER and the absolute-valued groups are load-
// bearing (mode symbols map to Mode.m_modeArray rows by offset from Symbol.Major; clef
// symbols index offset tables). Do not reorder or trim.
#nullable disable

namespace Zylafaun.Services.Analysis.Harmony
{
    public class Symbols
    {
        public static bool IsDiatonicChannel(Symbol symbol)
        {
            if (symbol >= Symbol.AltoClef && symbol <= Symbol.TrebleSupper8veClef)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
        public static bool IsTempoName(Symbol symbol)
        {
            if (symbol >= Symbol.Larghissimo && symbol <= Symbol.Prestissimo)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
        public static bool IsClassSymbol(Symbol symbol)
        {

            if (symbol >= Symbol.Element && symbol <= Symbol.Measure)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
        public static bool IsAttributeValueType(Symbol symbol)
        {
            if (symbol >= Symbol.Symbol && symbol <= Symbol.AttributeSet)
            {
                return true;
            }
            else
            {
                return false;
            }
        }
    }
    public enum Symbol : int
    {
        /// <summary>
        /// Symbols are powerful and DANGEROUS.
        ///
        /// Do not change Symbols in any way nor add to them without
        /// fully under standing the restritions placed on such changes.
        ///
        /// Symbols are grouped in relative numeric ranges other than the exceptions described below
        /// where the values are absolute and must not be changed.
        ///
        /// Some groups are mapped by absolute value to other enums. The values so assigned must
        /// never be changed in either enum.
        ///
        /// Other than the exceptions described above absolute values are irrelevant and in no case
        /// should should they be referenced in the methods, only Symbol names should be used.
        ///
        /// For groups explicitly so marked ordering and/or place are significant, otherwise they are not.
        /// </summary>

        undefined = 0,
        //------------------------------Attribute Value Types-----------------------------------------
        //
        Symbol,             // must be the first value type
        Boolian,
        Integer,
        Decimal,
        String,
        Object,
        SymbolList,
        IntegerList,
        DecimalList,
        ObjectList,
        SymbolArray,
        IntegerArray,
        DecimalArray,
        ObjectArray,
        SymbolIntegerArray,
        SymbolDecimalArray,
        AttributeSet,       // must be the last attribute value type

        ///////////////////////////////////////////////////////////////////////////////////////////
        #region // BEGIN   SYMBOLS WITH VALUES MAPPED TO OTHER ENUMS      BEGIN
        //

        //  enum ChannelClassGroup names
        DiatonicStaffGroup      = 1000,        // DiatonicStaff,
        PercussionStaffGroup    = 1001,        // PercussionStaff,
        TextGroup               = 1002,        // Text,
        CarrierGroup            = 1003,        // Carrier,
        AnalysisGroup           = 1004,        // Analysis,
        MidiGroup               = 1005,        // Midi,
        TimeGroup               = 1006,        // Time,

        //  enum HarmonicAnalysisType
        Hindemith               = 2000,
        Rameau                  = 2001,

        #endregion // END   SYMBOLS WITH VALUES MAPPED TO OTHER ENUMS     END
        ///////////////////////////////////////////////////////////////////////////////////////////


        NA,  // Not Applicable
        Nil,
        None,
        Error,

        All,
        Any,
        Universal,
        Subset,
        True,
        Default,

        Score,

        //--------------------------------------------------------------------------------------------


        //---------------------------Class Symbol IDs Only--------------------------------------------
        Element,     // Must be first
        Event,
        EventMetered,
        EventChronon,
        NoteHead,
        Note,
        ChordNote,
        ModifierElement,
        Interval,
        Rest,
        EmptyRegion,
        Spanner,
        TupletSpanner,
        PhrasingMarkSpanner,
        Channel,
        ChannelBar,
        ChBarValuePlot,
        ChannelFloating,
        ChannelFixed,
        Carrier,
        ChannelSetViewWnd,
        ChannelAndMeasureTool,
        TransportControl,
        AttributeResourcesWindow,
        AccentProbabilityMatrix,
        ViewState,
        ZyPosition,
        Marker,
        Tempo,
        Time,
        InvarientRubato,
        TempoChannel,
        TempoDefinition,
        TempoElement,
        TempoPlotLinePoint,
        TempoMetronomePoint,
        ValuePlotElement,
        ValuePlotLinePoint,
        Project,
        Measure,            // Must be last
        //---------------------------------------------------------------------------------
        //             These are used by master channel set GriddataView control
        ChannelDiatonic,
        ChannelIndefinitePitch,
        ChannelAnalysis,
        ChannelCarrier,
        ChannelText,

        //---------------------------------------------------------------------------------
        SyntheticValuePoint, // related to a removed ValuePlotPoint group but not in that "sub list"
        //---------------------------------------------------------------------------------
        Accent,

        Mute,

        ZyAttribute,
        Artifact,
        User,
        Zylaphon,
        Unknown,

        AccentMap,
        Soundxing,
        //---------------------------------------------------------------------------
        // tempos symbols : ORDER IS SIGNIFICANT as are first and last name positions, Larghissimo and Prestissimo
        Larghissimo,
        Grave,
        Largo,
        Adagio,
        Lento,
        Andante,
        Moderato,
        Allegretto,
        Vivace,
        Allegro,
        Presto,
        Prestissimo,

        Boolean,
        VectorComponent,
        ZyAttributeObject,

        #region //  Glyphs
        //----------------------DO NOT CHANGE------------------------------------------------------
        // Glyphs DO NOT CHANGE ORDER of existing Glyphs NOR ADD ANY without
        // understanding how they are used in ALL contexts!!!!

        Barline,            // generic  //  must be frstMs glyph
        KeySignature,
        Clef,
        TimeSignature,  // must be lastMsrToDisplay glyph

        #endregion  //-----------------------------------------------------------------------------

        #region //  Modes
        // The order of modes is tied to the definition of m_modeArray[][] which see.
        // So DONT MESS with these without understanding their transform to indicies
        // into that array.
        //
        // The first group of modes are those that have one pitch for every tone name.
        // The diatonic class  WholeTone >>> MUST <<< be the first non diatonic (non-
        // 7-tone) modeSymbol.

        Major,          // Major >>> MUST <<< be the first modeSymbol.  These modes have one
        Ionian,         // tone name (A, B, C, D, E, F, G) for each pitch of their scale.
        Minor,
        MinorAscending,
        MinorDescending,
        HarmonicMinor,
        Aeolian,
        Dorian,
        Phrygian,
        Lydian,
        Mixolydian,
        Locrian,
        PhrygianDominant,

        Unisone,
        Perfect,
        Tritone,
        Diminished,
        Augmented,
        Octave,

        WholeTone,      //_wholeTone >>> MUST <<< be the first non diatonic(non-7-tone) Symbol
        WholeHalf,
        HalfWhole,
        Chromatic,
        ChromaticSharps,
        ChromaticFlats,
        Pentatonic,     // Pentatonic >>> MUST be <<< the last modeSymbol
        //---------------------------------------------------------------------------
        #endregion

        BarlineSimple,      //must be first barline kind
        BarlineKeyChange,
        BarlineBeginRepeat,
        BarlineDoubleBegin,
        BarlineDoubleEnd, //must be last barline kind

        AppliedDominantLeadingTone,
        Applied2ndDominantLeadingTone,
        Applied3rdDominantLeadingTone,
        TonicMinorThird,
        SubDominantMinorThird,
        DominantMinorThird,
        MelodicAscendingTone,
        MelodicDescendingTone,

        AltoClef,               // AltoClef >>> MUST <<< be the first clef Symbol.
        Bass8veClef,
        BassClef,
        MezzoSopranoClef,
        TenorClef,
        Treble8veClef,
        TrebleClef,
        TrebleSupper8veClef,    // TrebleSupper8veClef >>> MUST <<< be the last clef Symbol.

        Melody,
        CounterMelody,
        UpperContrapuntalLine,
        InnerContrapuntalLine,
        LowerContrapuntalLine,
        Drone,
        BassLine,
        Accompaniment,
        Harmony,
        Analytic,
        Melodic,
        Harmonic,


        Abstract,
        Performance,
        Resource,

        #region //  General
        Accelerando,
        Bass,
        Begin,
        Chord,
        Cadence,
        Created,
        Crescendo,
        Diatonic,
        Display,
        Down,
        End,
        Format,
        IndefinitePitch,
        Lower,
        Master,
        Only,
        Slur,
        Solo,
        Staves,
        Up,
        Upper,

        Division,
        DivisionList,
        Composition,
        Song,
        Track,
        Movement,
        Album,
        CompositionInMovements,
        Minimal_IO,

        ////////////////////////
        System,
        Text,
        //Treble,
        Tuplet,
        #endregion
        #region //  Meters

        // _Meter KindsOf
        MeterDefault,
        MeterArythmic,
        MeterSingleGroupingLevel,
        MeterSimple,
        MeterCompound,
        MeterAsymmetrical,
        MeterIrregularDefinition,

        //MeterCategorySubKinds
        MeterSingleSimple,
        MeterDupleSimple,
        MeterTripleSimple,

        MeterSingleCompound,
        MeterDupleCompound,
        MeterTripleCompound,
        MeterCompoundAsymetrical,

        #endregion
        #region //  rhythm
        GroupDottedLongShort,
        GroupDottedShortLong,
        #endregion

        LASTSYMBOL
    }

}
