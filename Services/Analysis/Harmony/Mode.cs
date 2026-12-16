// Ported from LLM_Music_Tests (E:\LLM_Music_Tests\Mode.cs). Port changes: namespace;
// Debug.Assert/Fail -> HarmonyDebug (log-and-continue); the one MessageBox (unsupported
// non-7-degree keys) -> HarmonicAnalysisException; dropped ModeAndKeyManager and PlxCID
// (used only by the old app's key-picker dialog, not by the analyzer). No logic changes.
#nullable disable
using System.Text;

namespace Zylafaun.Services.Analysis.Harmony
{

    ////////////////////////////////////////////// Mode ///////////////////////////////////////////

    public enum ModeName
    {
        Major,
        Ionian,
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
        // - - - - - - -
        WholeTone,
        WholeHalf,
        HalfWhole,
        Chromatic,
        ChromaticSharps,
        ChromaticFlats,
        Pentatonic,
    }
    //---------------------------------------------------------------------------------------------
    public class Mode
    {
        #region   :   constants and domain data

        // DefaultFormatting octave midi range A 57 -- G 67
        public const int DEFAULT_8VE = 5;
        public const int DIATONIC_COUNT = 7;
        public const int MAJOR_MODE_IDX = 0;
        public const int MAX_KEYSIG_NAMES = 21;  // because double sharps and flats are not allowed.
        public const int MAX_NOTESINKEY = 12;
        public const int MINOR_MODE_IDX = 1;
        public const int MODEARRAY_COLUMNS = 13;
        public const int MODEARRAY_OFFSET_CARDINALITY = 1;
        public const int MODEARRAY_OFFSET_INTERVALS = 2;

        public const int MAX_KEYS = MAX_KEYSIG_NAMES * MAX_MODES;
        public static ToneName[] FlatsInTonalOrder = new ToneName[DIATONIC_COUNT] {
            ToneName.B,
            ToneName.E,
            ToneName.A,
            ToneName.D,
            ToneName.G,
            ToneName.C,
            ToneName.F,
        };
        public static ToneName[] SharpsInTonalOrder = new ToneName[DIATONIC_COUNT] {
            ToneName.F,
            ToneName.C,
            ToneName.G,
            ToneName.D,
            ToneName.A,
            ToneName.E,
            ToneName.B,
        };
        private static bool[] IsBlackNoteArray_C = new bool[12] {  // From C
            false,
            true,
            false,
            true,
            false,
            false,
            true,
            false,
            true,
            false,
            true,
            false
        };
        private static int[,] ToneNameHalfSteps = new int[,] {

    //              C      D      E      F      G       A      B                 // X
           {        0,     0,     0,     0,     0 ,     0,     0,  },            // 0,
           {        2,     2,     1,     2,     2 ,     2,     1,  },            // 0,
           {        4,     3,     3,     4,     4 ,     3,     3,  },            // 0,
           {        5,     5,     5,     6,     5 ,     5,     5,  },            // 0,
           {        7,     7,     7,     7,     7 ,     7,     6,  },            // 0,
           {        9,     9,     8,     9,     9 ,     8,     8,  },            // 0,
           {       11,    10,    10,    11,    10 ,    10,    10,  },            // 0,
           {       12,    12,    12,    12,    12 ,    12,    12,  },            // 0,
        };

        public const  int     MAX_MODES = 19;     // current modeSymbol count till we allow definition of new modes
        public const  int     MODEARRAY_META_DATA_OFFSET = 2; // mode name enum index and tone count
        public const  int     MODEARRAY_CARDINALITY_OFFSET = 1; // mode name enum index and tone count
        public static int[,] m_modeArray = new int[,]
        {
            {((int)ModeName.Major),                 7,  2,2,1,2,2,2,1,0,0,0,0,0},     // Major
            {((int)ModeName.Ionian),                7,  2,2,1,2,2,2,1,0,0,0,0,0},     // Ionian
            {((int)ModeName.Minor),                 7,  2,1,2,2,1,2,2,0,0,0,0,0},     // Minor
            {((int)ModeName.MinorAscending),        7,  2,1,2,2,1,3,1,0,0,0,0,0},     // MinorAscending
            {((int)ModeName.MinorDescending),       7,  2,1,2,2,1,2,2,0,0,0,0,0},     // MinorDescending
            {((int)ModeName.HarmonicMinor),         7,  2,1,2,2,1,2,2,0,0,0,0,0},     // HarmonicMinor
            {((int)ModeName.Aeolian),               7,  2,1,2,2,1,2,2,0,0,0,0,0},     // Aeolian
            {((int)ModeName.Dorian),                7,  2,1,2,2,2,1,2,0,0,0,0,0},     // Dorian
            {((int)ModeName.Phrygian),              7,  1,2,2,2,1,2,2,0,0,0,0,0},     // Phrygian
            {((int)ModeName.Lydian),                7,  2,2,2,1,2,2,1,0,0,0,0,0},     // Lydian
            {((int)ModeName.Mixolydian),            7,  2,2,1,2,2,1,2,0,0,0,0,0},     // Mixolydian
            {((int)ModeName.Locrian),               7,  1,2,2,1,2,2,2,0,0,0,0,0},     // Locrian
            {((int)ModeName.PhrygianDominant),      7,  1,3,1,2,1,2,2,0,0,0,0,0},     // PhrygianDominant
            {((int)ModeName.WholeTone),             6,  2,2,2,2,2,2,0,0,0,0,0,0},     // WholeTone
            {((int)ModeName.WholeHalf),             8,  2,1,2,1,2,1,2,1,0,0,0,0},     // WholeHalf
            {((int)ModeName.HalfWhole),             8,  1,2,1,2,1,2,1,2,0,0,0,0},     // HalfWhole
            {((int)ModeName.Chromatic),            12,  1,1,1,1,1,1,1,1,1,1,1,1},     // Chromatic
            {((int)ModeName.ChromaticSharps),      12,  1,1,1,1,1,1,1,1,1,1,1,1},     // ChromaticSharps
            {((int)ModeName.ChromaticFlats),       12,  1,1,1,1,1,1,1,1,1,1,1,1},     // ChromaticFlats
            {((int)ModeName.Pentatonic),            5,  2,2,3,2,3,0,0,0,0,0,0,0},
        };
        static public int[] noteNameToModeIdx = new int[8] { -1,  1,  4,   7,   10,     13,      16,      19  };

        #endregion

        public string   m_name = "";
        public int      m_idx;

        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -
        public static ToneName ShiftToneName(Symbol mode, ToneName name, int delta)
        {
            int idx = Mode.ModeIndexFromSymbol(mode);
            int cardinality = m_modeArray[idx, MODEARRAY_OFFSET_CARDINALITY];
            return (ToneName)(((int)name + delta) % cardinality);
        }
        public static ToneName ShiftScaleDegree(Symbol mode, ToneName name, int delta)
        {
            int idx = Mode.ModeIndexFromSymbol(mode);
            int cardinality = m_modeArray[idx, MODEARRAY_OFFSET_CARDINALITY];
            return (ToneName)(((int)name + delta) % cardinality);
        }
        public static ToneName  GetNextDiatonicToneName(ToneName name)
        {
            if (name == ToneName.B)
            {
                return ToneName.C;
            }
            else
            {
                return name + 1;
            }
        }
        public static ToneName  GetPreviousToneName(ToneName name)
        {
            if (name == ToneName.C)
            {
                return ToneName.B;
            }
            else
            {
                return name - 1;
            }
        }
        public static void      NextToneName(ref ToneName name)
        {
            if (name == ToneName.B)
            {
                name = ToneName.C;
            }
            else
            {
                 name += 1;
            }
        }
        public static int       ModeIndexFromSymbol(Symbol mode)
        {
            HarmonyDebug.Assert(mode >= Symbol.Major && mode <= Symbol.Pentatonic, "Mode.ModeIndexFromSymbol invalid modeSymbol Symbol");
            return mode - Symbol.Major;
        }
        public static int       TonesInModeCount(Symbol mode)
        {
            return m_modeArray[ModeIndexFromSymbol(mode), 1];
        }
        public static bool      IsBlackNote(int midiVal)
        {
            return IsBlackNoteArray_C[(midiVal % 12)];
        }
        public static int       DiatonicDistance8ve_0(bool up, ToneName tn1, ToneName tn2)
        {
            return (tn2 > tn1) ? tn2 - tn1 : 7 - (tn1 - tn2);
        }
        static public int       SemitoneDistanceInMode(bool up, Symbol mode, ScaleDegree sd1, ScaleDegree sd2)
        {
            int idx = ModeIndexFromSymbol(mode);

            int cardinality = m_modeArray[idx, 1] + 2;

            int degrees;
            int i;
            int hs = 0;

            int start = (int)sd1 + 2;  //  2 is offset3 to first scale degree in m_modeArray
            if (up)
            {
                if (sd2 < sd1)
                {
                    return 12 - SemitoneDistanceInMode(Const.UP, mode, sd2, sd1);
                }

                degrees = sd2 - sd1;
                i = start;
                while (degrees > 0 && i < cardinality)
                {
                    hs += m_modeArray[idx, i++];
                    degrees--;
                }
                if (degrees == 0)
                {
                    return hs;
                }
                else
                {
                    i = 2; //  2 is offset3 to first scale degree in m_modeArray
                    while (degrees > 0)
                    {
                        hs += m_modeArray[idx, i++];
                        degrees--;
                    }
                    return hs;
                }
            }
            else
            {
                return 12 - SemitoneDistanceInMode(Const.UP, mode, sd1, sd2);
            }
        }
        static public int       SemitoneDistance(bool up, ToneName tn1, ToneName tn2)
        {
            int j = DiatonicDistance8ve_0(up, tn1, tn2);
            int i = (int)tn1;
            int hs = ToneNameHalfSteps[j, i];
            if (hs == 12)
            {
                return 12;
            }
            else if (up)
            {
                return hs;
            }
            else
            {
                return 12 - hs;
            }
        }
        static public void      SetDefaultMidiValue(Pitch p)
        {
            HarmonyDebug.Assert(false, "Reason to believe ToneNameToChromaticIndx[] contains erronious values.");
            p.Midi  = Const.ToneNameToChromaticIndx[(int)p.m_name];
            p.Midi += Const.AccidentalToMidiOffset[(int)p.m_accidental];
            p.Midi += 5 * 12;
        }
        static public int       SemitonesToToneNameNatural(bool up, Pitch p, ToneName tn)
        {
            int         hs = SemitoneDistance(up, p.ToneName, tn);
            hs += -1 * Const.AccidentalToMidiOffset[(int)p.PitchAccidental];  // *-1 'cause flats on ? widen the interval
            return hs;
        }
        static public bool      BuildKeyDiatonic(KeyDiatonic key, Symbol mode, Pitch note)
        {
            key.m_modeArrayIdx = (int)mode - (int)Symbol.Major;
            ScaleDegree sdLast = (ScaleDegree)m_modeArray[key.m_modeArrayIdx, 1] - 1;

            for (int k = 0; k < Mode.DIATONIC_COUNT; k++)
            {
                key.m_keyCardinalTable_n[k] = new KeyPitch();
            }

            key.m_scaleDegreeLast = ScaleDegree.VII;
            key.m_rootToneName = note.ToneName;
            key.m_rootAccidental = note.PitchAccidental;

            BuildKeyDiatonicTable_n(key, note, sdLast);
            SetKeyAccidentalArray(key);
            key.m_modeSymbol = mode;
            SetAccidentalsArray(key);
            key.SetMidiTable();
            key.SetToneNameToScaleDegreeTable();
            BuildDiatonicTable_12(key);
            return true;
        }
        private static void     SetKeyAccidentalArray(KeyDiatonic key)
        {
            KeyPitch kp;
            bool invalidKeySig;
            for (int k = 1; k <= Const.DIATONIC_COUNT; k++)
            {
                ToneName tn = (ToneName)k;
                if ((kp = key.FindToneNameInAccidentals(tn, out invalidKeySig)) != null)
                {
                    key.m_toneNameAccidentals[k] = kp.PitchAccidental;
                }
                else if (!invalidKeySig)
                {
                    key.m_toneNameAccidentals[k] = Accidental.None;
                }
                else
                {
                    HarmonyDebug.Fail("in SetKeyAccidentalArray(KeyDiatonic key)");
                }
            }

        }
        private static void     BuildKeyDiatonicTable_n(KeyDiatonic key, Pitch note, ScaleDegree sdLast)
        {
            // m_keyDiatonicTable_n maps ScaleDegrees (both have same int values) to basic note data
            bool up = true;
            int midiPCS = note.m_midi % 12;
            int halfStepsToNextSD;
            int halfStepsToToneName;
            ScaleDegree sdNext;
            ToneName tn = note.ToneName;

            key.m_keySigFlats = 0;
            key.m_keySigSharps = 0;

            if (key.m_scaleDegreeLast != ScaleDegree.VII)
            {
                throw new HarmonicAnalysisException(
                    "Keys that don't have 7 scale degrees are not supported by the key builder.");
            }

            key.m_keyCardinalTable_n[(int)ScaleDegree.I].PitchAccidental = note.PitchAccidental;
            for (ScaleDegree sd = ScaleDegree.I; sd <= sdLast; sd++)
            {
                key.m_keyCardinalTable_n[(int)sd].Midi = midiPCS % 12;
                key.m_keyCardinalTable_n[(int)sd].m_scaleDegree = sd;
                key.m_keyCardinalTable_n[(int)sd].ToneName = tn;

                tn = GetNextDiatonicToneName(key.m_keyCardinalTable_n[(int)sd].ToneName);
                sdNext = sd + 1;
                halfStepsToNextSD = key.HalfStepsToNextSD(sd);
                midiPCS += halfStepsToNextSD;
                halfStepsToToneName = SemitonesToToneNameNatural(up, key.m_keyCardinalTable_n[(int)sd], tn);
                if (sd != sdLast)
                {
                    switch (halfStepsToToneName - halfStepsToNextSD)
                    {
                        case 0:
                            key.m_keyCardinalTable_n[(int)sdNext].PitchAccidental = Accidental.None;
                            break;
                        case -1:
                            key.m_keySigSharps++;
                            key.m_keyCardinalTable_n[(int)sdNext].PitchAccidental = Accidental.Sharp;
                            break;
                        case -2:
                            key.m_keySigSharps++;
                            key.m_keyCardinalTable_n[(int)sdNext].PitchAccidental = Accidental.DoubleSharp;
                            break;
                        case 1:
                            key.m_keySigFlats++;
                            key.m_keyCardinalTable_n[(int)sdNext].PitchAccidental = Accidental.Flat;
                            break;
                        case 2:
                            key.m_keySigFlats++;
                            key.m_keyCardinalTable_n[(int)sdNext].PitchAccidental = Accidental.DoubleFlat;
                            break;
                        default:
                            HarmonyDebug.Fail("BuildKeyDiatonicTable_n: unexpected accidental delta");
                            break;
                    }
                }
            }
        }
        private static void     BuildDiatonicTable_12(KeyDiatonic key)
        {
            // m_keyDiatonicTable_12 maps % 12 note numbers to basic note data
            int chrmIdx;

            for (int k = 0; k < Mode.MAX_NOTESINKEY; k++) { key.m_keyChromaticTable_12[k] = new KeyPitch(); }

            for (int k = 0; k < Mode.DIATONIC_COUNT; k++) // load the diatonic notes in their PCS positions
            {
                chrmIdx = key.m_keyCardinalTable_n[k].Midi % 12;
                key.m_keyCardinalTable_n[k].CopyTo(key.m_keyChromaticTable_12[chrmIdx]);
            }
            int prevMidiPcs = (int)key.m_keyCardinalTable_n[0].Midi;
            int nextMidi = prevMidiPcs + 1;
            for (int k = 0; k < Mode.MAX_NOTESINKEY; k++)
            {
                if (key.m_keyChromaticTable_12[k].ToneName != ToneName.X)
                {
                    nextMidi = (key.m_keyChromaticTable_12[k].m_midi + 1) % 12;
                }
                else
                {
                    key.m_keyChromaticTable_12[k].ToneName = key.m_midiTable[nextMidi].ToneName;
                    key.m_keyChromaticTable_12[k].m_accidental = key.m_midiTable[nextMidi].m_accidental;
                    key.m_keyChromaticTable_12[k].m_midi = nextMidi;
                    key.m_keyChromaticTable_12[k].m_ScaleDegreeAttributes = 0;
                    nextMidi++;

                    key.m_keyChromaticTable_12[k].m_scaleDegree = ScaleDegree.NonScaleDegreeNote;
                }
            }
        }
        static public void      BuildKeyWholeTone(KeyDiatonic key, Pitch note)
        {
            // there are only 2 forms existingOffset the whole tone scale but we will build any
            // requested tone assuming that the frstMs tone will have some significance
            // as the tonic
        }
        static public void      BuildKeyWholeHalf(KeyDiatonic key, Pitch note)
        {
            HarmonyDebug.Fail("Mode.BuildKeyWholeHalf");
        }
        static public void      BuildKeyHalfWhole(KeyDiatonic key, Pitch note)
        {
            HarmonyDebug.Fail("Mode.BuildKeyWholeHalf");
        }
        static public void      BuildKeyChromatic(KeyDiatonic key, Symbol mode, Pitch note)
        {
            int idx;
            int midiInc = 0;
            SetDefaultMidiValue(note);
            if (mode == Symbol.ChromaticSharps)
            {
                idx = GetChromaticSharpsIdx(note);
                for (int i = idx; i < 12; i++)
                {
                    key.m_keyCardinalTable_n[i].ToneName = Pitch.MidiValToNameInChromaticSharps(i);
                    key.m_keyCardinalTable_n[i].PitchAccidental = Pitch.MidiPCSToSharpKeyAccidentalsTable[i];
                    key.m_keyCardinalTable_n[i].Midi = note.Midi + midiInc++;
                }
                if (idx != 0)
                {
                    for (int i = 0; i < idx; i++)
                    {
                        key.m_keyCardinalTable_n[i].ToneName = Pitch.MidiValToNameInChromaticSharps(i);
                        key.m_keyCardinalTable_n[i].PitchAccidental = Pitch.MidiPCSToSharpKeyAccidentalsTable[i];
                        key.m_keyCardinalTable_n[i].Midi = note.Midi + midiInc++;
                    }
                }
            }
            else if (mode == Symbol.ChromaticFlats)
            {
                idx = GetChromaticFlatsIdx(note);
                for (int i = idx; i < 12; i++)
                {
                    key.m_keyCardinalTable_n[i].ToneName = Pitch.MidiPCSToNameInChromaticFlatsTable[i];
                    key.m_keyCardinalTable_n[i].PitchAccidental = Pitch.MidiPCSToFlatsKeyAccidentalsTable[i];
                    key.m_keyCardinalTable_n[i].Midi = note.Midi + midiInc++;
                }
                if (idx != 0)
                {
                    for (int i = 0; i < idx; i++)
                    {
                        key.m_keyCardinalTable_n[i].ToneName = Pitch.MidiPCSToNameInChromaticFlatsTable[i];
                        key.m_keyCardinalTable_n[i].PitchAccidental = Pitch.MidiPCSToFlatsKeyAccidentalsTable[i];
                        key.m_keyCardinalTable_n[i].Midi = note.Midi + midiInc++;
                    }
                }
            }
            else
            {
                HarmonyDebug.Fail("BuildKeyChromatic: unsupported mode");
            }
            key.m_keySigFlats = 0;
            key.m_keySigSharps = 0;
        }
        static void             SetAccidentalsArray(KeyDiatonic key)
        {
            int         idx;
            int         j = 0;
            double      flat_X_SSUwidth = .8;
            double      xOffset = 0;
            KeyPitch    p = new KeyPitch();
            KeyPitch    newP;

            if (key.m_keySigSharps != 0)
            {
                p.PitchAccidental = Accidental.Sharp;
                for (int i = 0; i < Mode.DIATONIC_COUNT; i++)
                {
                    p.ToneName = SharpsInTonalOrder[i];
                    if (key.PitchIndexInKeyScale(p, out idx))
                    {
                        newP = new KeyPitch(p);
                        newP.m_midi = key.m_keyCardinalTable_n[idx].m_midi;
                        if (newP.m_midi < 69)
                        {
                            newP.m_midi += 12;
                        }
                        xOffset += 1;
                        newP.m_X_defaultSSUOffset = xOffset;
                        newP.m_Y_defaultStaffPosition = newP.GetStaffPositionFromDiatonicTableIndex(key, Symbol.TrebleClef);
                        if (newP.m_Y_defaultStaffPosition > 9)
                        {
                            newP.m_Y_defaultStaffPosition -= 7;
                        }
                        key.m_accidentals[j++] = newP;
                    }
                }
            }
            if (key.m_keySigFlats != 0)
            {
                p.PitchAccidental = Accidental.Flat;
                for (int i = 0; i < Mode.DIATONIC_COUNT; i++)
                {
                    p.ToneName = FlatsInTonalOrder[i];
                    if (key.PitchIndexInKeyScale(p, out idx))
                    {
                        newP = new KeyPitch(p);
                        newP.m_midi = key.m_keyCardinalTable_n[idx].m_midi;
                        xOffset += flat_X_SSUwidth;
                        newP.m_X_defaultSSUOffset = xOffset;
                        newP.m_Y_defaultStaffPosition = newP.GetStaffPositionFromDiatonicTableIndex(key, Symbol.TrebleClef);
                        if (newP.m_Y_defaultStaffPosition > 9)
                        {
                            newP.m_Y_defaultStaffPosition -= 7;
                        }
                        key.m_accidentals[idx] = newP;
                    }
                }
            }
            key.m_accidentalsCount = key.m_keySigSharps + key.m_keySigFlats;
            //sharps  F C G D A E B
            //flats   B E A D G C F
        }
        static int              GetChromaticSharpsIdx(Pitch pt)
        {
            for (int i = 0; i < 12; i++)
            {
                if (Pitch.MidiValToNameInChromaticSharps(i) == pt.ToneName)
                {
                    if (Pitch.MidiPCSToSharpKeyAccidentalsTable[i] == pt.PitchAccidental)
                    {
                        return i;
                    }
                    else if (i < 12 && Pitch.MidiPCSToSharpKeyAccidentalsTable[i + 1] == pt.PitchAccidental)
                    {
                        return i + 1;
                    }
                    else
                    {
                        HarmonyDebug.Fail("GetChromaticSharpsIdx: no accidental match");
                    }
                }
            }
            HarmonyDebug.Fail("GetChromaticSharpsIdx: tone name not found");
            return 0;
        }
        static int              GetChromaticFlatsIdx(Pitch pt)
        {
            for (int i = 0; i < 12; i++)
            {
                if (Pitch.MidiPCSToNameInChromaticFlatsTable[i] == pt.ToneName)
                {
                    if (Pitch.MidiPCSToFlatsKeyAccidentalsTable[i] == pt.PitchAccidental)
                    {
                        return i;
                    }
                    else if (i > 0 && Pitch.MidiPCSToFlatsKeyAccidentalsTable[i - 1] == pt.PitchAccidental)
                    {
                        return i - 1;
                    }
                    else
                    {
                        HarmonyDebug.Fail("GetChromaticFlatsIdx: no accidental match");
                    }
                }
            }
            HarmonyDebug.Fail("GetChromaticFlatsIdx: tone name not found");
            return 0;
        }

        internal static Accidental AccidentalFromKeyToneNameMidi(Key key, ToneName requiredTN, int midi)
        {
            ScaleDegree sd;
            KeyPitch kP_1 = key.m_midiTable[midi];
            KeyPitch kP_2;
            if (kP_1.ToneName == requiredTN)
            {
                return kP_1.PitchAccidental;
            }
            else
            {
                sd = key.ToneNameToScaleDegree(requiredTN);
                kP_2 = key.m_keyCardinalTable_n[(int)sd];
            }

            HarmonyDebug.Assert(kP_1.ToneName == requiredTN);
            if (kP_1.ToneName == requiredTN)
            {
                return kP_1.PitchAccidental;
            }
            else
            {
                return Key.NameDeltaToAccidental(kP_1.ToneName, requiredTN, key);
            }
        }

    }

    //////////////////////////////////////////////// Key /////////////////////////////////////////
    //////////////////////////////////////////////////////////////////////////////////////////////
    public enum KeyType
    {
        Diatonic,
        WholeTone,
        WholeStepHalfStep,
        HalfStepWholeStep,
    }

    public enum ScaleDegree
    {
        undefined = -2,
        NonScaleDegreeNote = -1,
        I       = 0,
        II      = 1,
        III     = 2,
        IV      = 3,
        V       = 4,
        VI      = 5,
        VII     = 6,            // Ditonic modes end here ( 0 to 6 )
        VIII    = 7,
        IX      = 8,
        X       = 9,
        XI      = 10,
        XII     = 11,
    }


    public abstract class Zylement
    {

    }

    public abstract class Key : Zylement
    {
        protected int          m_cardinality;
        public KeyType         Type;
        public ScaleDegree     m_scaleDegreeLast = ScaleDegree.undefined;
        public string          Name;
        public int             m_keySigFlats  = 0;  // is number of flats,
        public int             m_keySigSharps = 0; // is number of sharps,

        public int             m_modeArrayIdx = -1;        // in the modeSymbol manager's KSKey array
        public int             m_keyTableIdx = -1;
        public ToneName        m_rootToneName;
        public Accidental      m_rootAccidental;
        public Accidental[]    m_toneNameAccidentals = new Accidental[Const.DIATONIC_COUNT + 1];
        public Symbol          m_modeSymbol;  // The modeSymbol Symbol can be transformed to an index into the KSMode's
        public string          m_keyname;
        public KeyPitch[]      m_keyCardinalTable_n = new KeyPitch[Mode.DIATONIC_COUNT]; // should be 7+1 not 12+1
        public KeyPitch[]      m_keyChromaticTable_12 = new KeyPitch[Mode.MAX_NOTESINKEY];
        public KeyPitch[]      m_accidentals = new KeyPitch[Mode.MAX_NOTESINKEY + 1];
        public int             m_accidentalsCount = 0;
        public KeyPitch[]      m_midiTable = new KeyPitch[Const.MAX_MIDI];
        public int             m_diatonicTableRootOffset = 0;
        public string          m_Name;
        public ScaleDegree[]   m_ToneNameToScaleDegreeTable = new ScaleDegree[7];

        //-----------------------------------------------------------------------------------------
        public Symbol KeyMode => m_modeSymbol;
        public int Cardinality
        {
            get { return m_cardinality; }
        }
        public Key(KeyType keyType)
        {
            Type = keyType;
        }
        public ScaleDegree GetNextScaleDegree(ScaleDegree sd)
        {
            HarmonyDebug.Assert(sd >= ScaleDegree.I || sd <= m_scaleDegreeLast,
                "Key:GetNextScaleDegree, ScaleDegree, sd, is out of range.");
            if (sd == m_scaleDegreeLast)
            {
                return ScaleDegree.I;
            }
            else
            {
                return ++sd;
            }

        }
        public abstract int SemitoneDistanceInKey(ChordPitch cP_1, ChordPitch cP_2);
        public Accidental KeyAccidentalsType()
        {
            if (m_keySigFlats != 0)
            {
                return Accidental.Flat;
            }
            else if (m_keySigSharps != 0)
            {
                return Accidental.Sharp;
            }
            else
            {
                return Accidental.None;
            }
        }
        public ScaleDegree ToneNameToScaleDegree(ToneName tn)
        {
            return m_ToneNameToScaleDegreeTable[(int)tn];
        }

        public static int SemitoneDistanceInKey(int midiLower, ChordPitch cpUpper)
        {
            int midiHigher = cpUpper.m_midi;
            while (midiHigher < midiLower)
            {
                midiHigher += 12;
            }
            return midiHigher - midiLower;
        }

        internal static Accidental NameDeltaToAccidental(ToneName requiredTN, ToneName tn_2, Key key)
        {
            int idx = (int)key.ToneNameToScaleDegree(requiredTN);
            int v1 = key.m_keyCardinalTable_n[idx].Midi;
            idx = (int)key.ToneNameToScaleDegree(tn_2);
            int v2 = key.m_keyCardinalTable_n[idx].Midi;
            int delta = v1 - v2;
            if (Math.Abs(delta) > 2)
            {
                if (delta < 0)
                {
                    delta = (12 + delta);
                }
                else
                {
                    delta = 12 - delta;
                }
            }
            HarmonyDebug.Assert(Math.Abs(delta) < 3);
            return Pitch.PitchDeltaToAccidental(delta);
        }
    }
    //=============================================================================================
    public class KeyDiatonic : Key
    {

        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -

        public KeyDiatonic(Symbol modeSymbol, Pitch pitch)
            : base(KeyType.Diatonic)
        {
            m_cardinality = 7;
            m_modeSymbol = modeSymbol;
            m_rootAccidental = pitch.m_accidental;
            m_rootToneName = pitch.m_name;
            m_keyname = NameStr;

        }
        public string NameStr
        {
            get
            {
                string str = MuUtils.AccidentalToCharStr(this.m_rootAccidental);
                str = (str == "~") ? "" : str;
                return this.m_rootToneName.ToString() + str + " " + this.m_modeSymbol.ToString();
            }
        }
        public int TonesInKey => Mode.TonesInModeCount(KeyMode);

        public bool PitchIndexInKeyScale(Pitch p, out int idx)
        {
            Pitch pX = null;
            for (int i = 0; i < Mode.DIATONIC_COUNT; i++)
            {
                pX = m_keyCardinalTable_n[i];
                if (pX.ToneName == p.ToneName)
                {
                    if (pX.PitchAccidental == p.PitchAccidental)
                    {
                        idx = i;
                        return true;
                    }
                }
            }
            idx = -1;
            return false;
        }
        public void SetMidiTable()
        {
            KeyPitch keyPitchNew;
            Pitch pInscale;
            int j;

            for (int midi = 0; midi < Const.MAX_MIDI; midi++)
            {
                keyPitchNew = new KeyPitch();

                pInscale = null;
                for (j = 0; j <= (int)m_scaleDegreeLast; j++)
                {
                    if (m_keyCardinalTable_n[j].Midi == midi % 12)
                    {
                        pInscale = m_keyCardinalTable_n[j];
                        break;
                    }
                }
                if (pInscale != null)
                {
                    keyPitchNew.m_ScaleDegreeAttributes = pInscale.m_ScaleDegreeAttributes;
                    keyPitchNew.m_name = pInscale.m_name;
                    keyPitchNew.m_accidental = pInscale.m_accidental;
                    keyPitchNew.m_midi = midi;
                    Const.FlagSet(ref keyPitchNew.m_ScaleDegreeAttributes, (uint)PitchAttributes.IsScaleDegree);
                    keyPitchNew.m_scaleDegree = (ScaleDegree)j;
                }
                else
                {
                    if (m_keySigSharps != 0)
                    {
                        keyPitchNew.ToneName = Pitch.MidiValToNameInChromaticSharps(midi);
                        keyPitchNew.m_accidental = Pitch.MidiToSharpsAccidental(midi);
                    }
                    else
                    {
                        keyPitchNew.ToneName = Pitch.MidiValToNameInChromaticFlats(midi);
                        keyPitchNew.m_accidental = Pitch.MidiToFlatsAccidental(midi);
                    }
                    keyPitchNew.m_midi = midi;
                }
                m_midiTable[midi] = keyPitchNew;
            }
            SetMidiTableNonScaleDegreeKeyPitches();
        }
        public void SetMidiTableNonScaleDegreeKeyPitches()
        {

            switch (this.m_modeSymbol)
            {
                case Symbol.Major:
                    SetTonalMajorScaleNonScaleDegreeAttributes();
                    break;
                case Symbol.Minor:
                    break;
                default:
                    //HarmonyDebug.Fail("key.SetNonScaleDegreeAttributes(...) No code to handle modeSymbol.");
                    break;
            }
        }
        public void SetToneNameToScaleDegreeTable()
        {
            int toneCount = Mode.m_modeArray[m_modeArrayIdx, Mode.MODEARRAY_CARDINALITY_OFFSET];
            for (int i = 0; i < toneCount; i++)
            {
                ToneName tn = (ToneName)i;
                for (int k = 0; k < TonesInKey; k++)
                {
                    if (m_keyCardinalTable_n[k].ToneName == tn)
                    {
                        m_ToneNameToScaleDegreeTable[i] = m_keyCardinalTable_n[k].m_scaleDegree;
                        break;
                    }
                }
            }
        }

        private static int[] diatonicTableKeyRootOffsets = new int[] { -1000, 5, 6, 0, 1, 2, 3, 4 };
        public int DiatonicIndexFromPitch(Pitch p)
        {
            int oktave = (p.Midi) / 12;
            int idx = (oktave * Mode.DIATONIC_COUNT) + diatonicTableKeyRootOffsets[(int)p.ToneName];
            return idx;
        }
        public void SetTonalMajorScaleNonScaleDegreeAttributes()
        {
            // this data should be stored in the m_keyChromaticScale array not the
            // m_midiTable as it is here

            ScaleDegree sdPrevious = ScaleDegree.NonScaleDegreeNote;
            KeyPitch keyPitch;
            //Add the accidental attribute values existingOffset all 128 midi table entries
            for (int midi = 0; midi < Const.MAX_MIDI; midi++)
            {
                keyPitch = m_midiTable[midi];
                if (keyPitch.ToneName != ToneName.X)
                {
                    sdPrevious = keyPitch.m_scaleDegree;
                }
                else if (sdPrevious != ScaleDegree.NonScaleDegreeNote)
                {
                    switch (sdPrevious)
                    {                         // proceeding upwards
                        case ScaleDegree.I:    //previous was tonic                            // In C Major
                            keyPitch.m_sharpAttribute = Symbol.Applied2ndDominantLeadingTone;  // C#
                            keyPitch.m_flatAttribute = Symbol.MelodicDescendingTone;           // Db
                            break;
                        case ScaleDegree.II:    //previous was super tonic
                            keyPitch.m_sharpAttribute = Symbol.MelodicAscendingTone;           // D#
                            keyPitch.m_flatAttribute = Symbol.TonicMinorThird;                 // Eb
                            break;
                        case ScaleDegree.III:   //previous was mediant
                            HarmonyDebug.Fail("MKey.SetMajorScaleNonScaleDegreeAttributes() ScaleDegree.III error");
                            // because this midi value (ScaleDegree.III + 1 ) must map to an in scale tone
                            break;
                        case ScaleDegree.IV:    //previous was subdominant
                            keyPitch.m_sharpAttribute = Symbol.AppliedDominantLeadingTone;     // F#
                            keyPitch.m_flatAttribute = Symbol.MelodicDescendingTone;           // Gb
                            break;
                        case ScaleDegree.V:     //previous was dominant
                            keyPitch.m_sharpAttribute = Symbol.Applied3rdDominantLeadingTone;  // G#
                            keyPitch.m_flatAttribute = Symbol.SubDominantMinorThird;           // Ab
                            break;
                        case ScaleDegree.VI:    //previous was submediant
                            keyPitch.m_sharpAttribute = Symbol.MelodicAscendingTone;           // A#
                            keyPitch.m_flatAttribute = Symbol.DominantMinorThird;              // Bb
                            break;
                        case ScaleDegree.VII:   //previous was leading tone
                            HarmonyDebug.Fail("MKey.SetMajorScaleNonScaleDegreeAttributes() ScaleDegree.VII error");
                            // because this midi value (ScaleDegree.VII + 1 ) must map to an in scale tone
                            break;
                        default:
                            HarmonyDebug.Fail("MKey.SetMajorScaleNonScaleDegreeAttributes()   Undefined scale degree.");
                            break;
                    }
                }
            }
        }
        public bool CopyToIfInKey(int midi, Pitch pitch)
        {
            if (m_midiTable[midi].IsScaleDegree())
            {
                pitch.m_ScaleDegreeAttributes = m_midiTable[midi].m_ScaleDegreeAttributes;
                pitch.m_name = m_midiTable[midi].m_name;
                pitch.m_accidental = m_midiTable[midi].m_accidental;
                pitch.m_midi = midi;
                return true;
            }
            else
            {
                return false;
            }
        }
        public bool IsInkey(int midi)
        {
            return m_midiTable[midi].IsScaleDegree();
        }
        public Pitch PitchAtScaleDegree(ScaleDegree sd)
        {
            return m_keyCardinalTable_n[(int)sd];
        }
        public KeyPitch FindToneNameInAccidentals(ToneName tn, out bool invalidKeySig)
        {
            invalidKeySig = false;
            for (int i = 0; i < m_accidentalsCount; i++)
            {
                if (m_accidentals[i] == null)
                {
                    invalidKeySig = true;
                }
                else if (m_accidentals[i].m_name == tn)
                {
                    return m_accidentals[i];
                }
            }
            return null;
        }
        public Accidental ToneNameAccidentalInKey(ToneName tn)
        {
            return m_toneNameAccidentals[(int)tn];
        }
        public KeyPitch GetKeyPitch(int midiVal)
        {
            return m_midiTable[midiVal];
        }
        public KeyPitch GetNextKeyPitch(int midiVal)
        {
            if (midiVal < Const.MAX_MIDI)
            {
                for (int i = midiVal + 1; i < Const.MAX_MIDI; i++)
                {
                    if (m_midiTable[i].IsScaleDegree())
                    {
                        return m_midiTable[i];
                    }
                }
                return null;
            }
            else
            {
                return null;
            }
        }
        public KeyPitch GetKeyPitchWithNameClosestTo(ToneName tn, int midi)
        {
            int prevHigherMIDI = midi;
            int prevLowerMIDI = midi;
            int nulls;
            KeyPitch kp;
            while (true)
            {
                nulls = 0;
                kp = GetNextKeyPitch(prevHigherMIDI);
                if (kp != null)
                {
                    prevHigherMIDI = kp.Midi;
                    if (kp.ToneName == tn)
                    {
                        return kp;
                    }
                }
                else
                {
                    nulls++;
                }
                kp = GetPrevKeyPitch(prevLowerMIDI);
                if (kp != null)
                {
                    prevLowerMIDI = kp.Midi;
                    if (kp.ToneName == tn)
                    {
                        return kp;
                    }
                }
                else
                {
                    nulls++;
                }
                if (nulls > 1)
                {
                    return null;
                }
            }
        }
        public KeyPitch GetPrevKeyPitch(int midiVal)
        {
            if (midiVal > 2)
            {
                for (int i = midiVal - 1; i > 0; i--)
                {
                    if (m_midiTable[i].IsScaleDegree())
                    {
                        return m_midiTable[i];
                    }
                }
                return null;
            }
            else
            {
                return null;
            }
        }
        static public ScaleDegree ShiftDiatonicScaleDegree(ScaleDegree sdStart, int w)
        {
            return (ScaleDegree)(((int)sdStart + w) % 7);
        }
        public KeyPitch MidiNaturalToMidiInKey(int midiNatural, ToneName tn)
        {
            if (m_midiTable[midiNatural].m_name == tn)
            {
                return m_midiTable[midiNatural];
            }
            else
            {
                int i = midiNatural, j = midiNatural;
                while (true)
                {
                    i++;
                    j--;
                    if (i > Const.MAX_MIDI && j < 0)
                    {
                        HarmonyDebug.Fail("MidiNaturalToMidiInKey: tone name not found in key");
                        return null;
                    }
                    if (i < Const.MAX_MIDI)
                    {
                        if (m_midiTable[i].m_name == tn)
                        {
                            return m_midiTable[i];
                        }
                    }
                    if (j >= 0)
                    {
                        if (m_midiTable[j].m_name == tn)
                        {
                            return m_midiTable[i];
                        }
                    }
                }
            }
        }
        public KeyPitch ReferenceLineKeyPitch(Symbol clef)
        {
            switch (clef)
            {
                case Symbol.TrebleSupper8veClef:
                    return MidiNaturalToMidiInKey(76, ToneName.E);

                case Symbol.TrebleClef:
                    return MidiNaturalToMidiInKey(64, ToneName.E);

                case Symbol.Treble8veClef:
                    return MidiNaturalToMidiInKey(52, ToneName.E);

                case Symbol.AltoClef:
                    return MidiNaturalToMidiInKey(53, ToneName.F);

                case Symbol.MezzoSopranoClef:
                    return MidiNaturalToMidiInKey(57, ToneName.A);

                case Symbol.TenorClef:
                    return MidiNaturalToMidiInKey(50, ToneName.D);

                case Symbol.BassClef:
                    return MidiNaturalToMidiInKey(43, ToneName.G);

                case Symbol.Bass8veClef:
                    return MidiNaturalToMidiInKey(32, ToneName.G);

                default:
                    HarmonyDebug.Fail("Pitch.GetReferenceLineToneName(...) Unknown Clef");
                    return null;
            }
        }
        public int HalfStepsToNextSD(ScaleDegree sd)
        {
            return Mode.m_modeArray[m_modeArrayIdx, (int)sd + Mode.MODEARRAY_META_DATA_OFFSET];
        }

        public override int     SemitoneDistanceInKey(ChordPitch cpLower, ChordPitch cpHigher)
        {
            int delta_1 = 0;
            int delta_2 = 0;
            ScaleDegree sdx_1 = ToneNameToScaleDegree(cpLower.ToneName);
            ScaleDegree sdx_2 = ToneNameToScaleDegree(cpHigher.ToneName);
            KeyPitch kP_1;
            KeyPitch kP_2;

            if (cpLower.m_scaleDegree == ScaleDegree.NonScaleDegreeNote)
            {
                kP_1 = m_keyCardinalTable_n[(int)sdx_1];
                int offset_1x = Const.AccidentalToMidiOffset[(int)cpLower.PitchAccidental];
                int offset_1 = Const.AccidentalToMidiOffset[(int)kP_1.PitchAccidental];
                delta_1 = offset_1 - offset_1x;
            }
            else
            {
                kP_1 = m_keyCardinalTable_n[(int)cpLower.m_scaleDegree];
            }
            if (cpHigher.m_scaleDegree == ScaleDegree.NonScaleDegreeNote)
            {
                kP_2 = m_keyCardinalTable_n[(int)sdx_2];
                int offset_2x = Const.AccidentalToMidiOffset[(int)cpHigher.PitchAccidental];
                int offset_2 = Const.AccidentalToMidiOffset[(int)kP_1.PitchAccidental];
                delta_2 = offset_2 - offset_2x;
            }
            else
            {
                kP_2 = m_keyCardinalTable_n[(int)cpHigher.m_scaleDegree];

            }
            return kP_2.Midi - kP_1.Midi + delta_1 + delta_2;
        }
        public int          ScaleDegreeDelta(ScaleDegree sdStart, ScaleDegree sdTarget)
        {
            if (sdTarget < sdStart)
            {
                sdTarget += Mode.DIATONIC_COUNT;
                sdTarget = (ScaleDegree)(((int)sdStart) % Mode.DIATONIC_COUNT);
            }
            return sdTarget - sdStart;

        }
        public override string  ToString()
        {
            StringBuilder sb = new StringBuilder();
            string str = NameStr;

            if (str.Substring(1, 4) == "Flat")
            {
                sb.Append("b");
                sb.Append(str[0]);
                sb.Append(str.Substring(5));
                return sb.ToString();
            }
            else if (str.Substring(1, 5) == "Sharp")
            {
                sb.Append("#");
                sb.Append(str[0]);
                sb.Append(str.Substring(6));
                return sb.ToString();
            }
            else
            {
                return NameStr;
            }
        }
    }
    /// <summary>
    /// The ChordPitch object describes its pitch in the context of the chord in which it occurs.
    /// </summary>
    public class ChordPitch : KeyPitch
    {
        /// <summary>
        /// A rectified chord or interval is a chord in root position or an interval in its harmonic
        ///  position. In a 'C' rooted chord a D a major second above C is rectifed to a ninth.
        /// </summary>
        public Interval m_rectifiedIntervalToRoot = Interval.undefined;
        public Interval m_rectifiedIntervalToPrevious = Interval.undefined;
        public int m_MidiNotes_Idx = -1;
        public bool m_isInterpolated = false; // indicates ChordPitch was added to complete a 3rds based chord.
        public bool m_isSyntheticScaleDegree = false; // Needed for non-Synthetic non in-key roots, thirds etc.

        public ChordPitch()
        {
            base.Clear();
            m_rectifiedIntervalToRoot = Interval.undefined;
            m_rectifiedIntervalToPrevious = Interval.undefined;
            m_MidiNotes_Idx = -1;
            m_isInterpolated = false;
            m_isSyntheticScaleDegree = false;
        }
        public override void Clear()
        {
            base.Clear();
            m_rectifiedIntervalToRoot = Interval.undefined;
            m_rectifiedIntervalToPrevious = Interval.undefined;
            m_MidiNotes_Idx = -1;
            m_isInterpolated = false;
            m_isSyntheticScaleDegree = false;
        }
        public void CopyTo(ChordPitch target)
        {
            base.CopyTo(target);
            target.m_rectifiedIntervalToRoot = m_rectifiedIntervalToRoot;
            target.m_rectifiedIntervalToPrevious = m_rectifiedIntervalToPrevious;
            target.m_MidiNotes_Idx = m_MidiNotes_Idx;
            target.m_isInterpolated = m_isInterpolated;
            target.m_isSyntheticScaleDegree = m_isSyntheticScaleDegree;
        }
        public void CopyFrom(KeyPitch source)
        {
            base.CopyFrom(source);
            m_rectifiedIntervalToRoot = Interval.undefined;
            m_rectifiedIntervalToPrevious = Interval.undefined;
            m_MidiNotes_Idx = -1;
            m_isInterpolated = false;
            m_isSyntheticScaleDegree = false;
        }
        public bool IsInterpolated()
        {
            if (m_isInterpolated)
            {
                HarmonyDebug.Assert(m_MidiNotes_Idx == -1); // consistency check, if t never fails m_isInterpolated can be replace be checking the sign of m_MidiNotes_Idx
                return true;
            }
            else
            {
                HarmonyDebug.Assert(m_MidiNotes_Idx > -1); // consistency check, if t never fails m_isInterpolated can be replace be checking the sign of m_MidiNotes_Idx
                return false;
            }
        }
        public override string ToString()
        {
            if (ToneName != ToneName.X)
            {
                return base.ToString()
                     + " Idx:" + m_MidiNotes_Idx.ToString()
                     + " ITR:" + Intervals.IntervalToAbreviationStr(m_rectifiedIntervalToRoot)
                     + " ITP:" + Intervals.IntervalToAbreviationStr(m_rectifiedIntervalToPrevious);
            }
            else
            {
                return "*";
            }
        }

        // Note: The m_X_defaultSSUOffset and m_Y_defaultStaffPosition varibles inherited
        // from KeyPitch are irrelevant to ChordPitch;
    }
    /// <summary>
    /// The KeyPitchobject contains data relevant to the pitch class set
    /// in the context of a specific key.
    /// </summary>
    public class KeyPitch : Pitch
    {
        public  ScaleDegree m_scaleDegree = ScaleDegree.NonScaleDegreeNote;
        public  Symbol      m_flatAttribute = Symbol.undefined;
        public  Symbol      m_sharpAttribute = Symbol.undefined;
        public  double      m_X_defaultSSUOffset = 0;
        public  int         m_Y_defaultStaffPosition = 0; // treble clef is used for the default

        public              KeyPitch() { }
        public              KeyPitch(Pitch p)
        {
            CopyFrom(p);
        }
        public              KeyPitch(ToneName tn, Accidental acd, int octave)
        {
            this.m_name         = tn;
            this.m_accidental   = acd;
            this.m_midi         = Pitch.MidiValFrom(tn, acd, octave);
        }
        public void         CopyFrom(Pitch p)
        {
            this.m_ScaleDegreeAttributes  = p.m_ScaleDegreeAttributes;
            this.m_name         = p.m_name;
            this.m_accidental   = p.m_accidental;
            this.m_midi         = p.m_midi;
        }
        public void         CopyTo(KeyPitch dp)
        {

            (this as Pitch).CopyTo(dp);

            dp.m_scaleDegree       = m_scaleDegree;
            dp.m_flatAttribute     = m_flatAttribute;
            dp.m_sharpAttribute    = m_sharpAttribute;
        }

        public override void Clear()
        {
            base.Clear();

            m_scaleDegree = ScaleDegree.undefined;
            m_flatAttribute = Symbol.undefined;
            m_sharpAttribute = Symbol.undefined;
            m_X_defaultSSUOffset = 0;
            m_Y_defaultStaffPosition = 0; // treble clef is used for the default
        }
        public override string ToString()
        {
            string str = "";
            string acc = "";
            if (this.m_accidental != Accidental.None)
            {
                acc = MuUtils.AccidentalToCharStr(m_accidental);
            }
            if (m_scaleDegree == ScaleDegree.NonScaleDegreeNote)
            {
                str = "-" + ToneName.ToString() + acc + "." + m_midi.ToString();
            }
            else
            {
                str = " " + ToneName.ToString() + acc + "." + m_midi.ToString();
            }
            return str;
        }
    }
}
