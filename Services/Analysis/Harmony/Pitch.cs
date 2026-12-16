// Ported from LLM_Music_Tests (E:\LLM_Music_Tests\Pitch.cs). Port changes: namespace;
// Debug.Assert/Fail -> HarmonyDebug (log-and-continue); dropped two unused private fields;
// no logic changes.
#nullable disable
using System.Text;

namespace Zylafaun.Services.Analysis.Harmony
{

    ///////////////////////////////////////////// Pitch ///////////////////////////////////////////

    public enum ToneName
    {
        X = -1,
        C = 0,
        D = 1,
        E = 2,
        F = 3,
        G = 4,
        A = 5,
        B = 6,
    };
    public enum Accidental
    {
        undefined = -1,         // Accidental characters
        DoubleFlat = 0,          // % = 37
        Flat,                      // b = 98
        Natural,                   // n = 110
        None,                      // ~ = 126
        Sharp,                     // # = 35
        DoubleSharp,               // * = 42
    };

    public class Pitch : Zylement
    {
        // These should be private and have outside access by function call
        public static ToneName[] MidiPCSToNameInChromaticSharpsTable = new ToneName[12] {
                                ToneName.C, ToneName.C, ToneName.D, ToneName.D, ToneName.E, ToneName.F,
                                ToneName.F, ToneName.G, ToneName.G, ToneName.A, ToneName.A, ToneName.B
        };
        public static Accidental[] MidiPCSToSharpKeyAccidentalsTable = new Accidental[12] {
                                Accidental.None, Accidental.Sharp, Accidental.None, Accidental.Sharp,
                                Accidental.None, Accidental.None, Accidental.Sharp, Accidental.None,
                                Accidental.Sharp, Accidental.None, Accidental.Sharp, Accidental.None
        };
        public static ToneName[] MidiPCSToNameInChromaticFlatsTable = new ToneName[12] {
                                ToneName.C, ToneName.D, ToneName.D, ToneName.E, ToneName.E, ToneName.F,
                                ToneName.G, ToneName.G, ToneName.A, ToneName.A, ToneName.B, ToneName.B
        };
        public static Accidental[] MidiPCSToFlatsKeyAccidentalsTable = new Accidental[12] {
                                Accidental.None, Accidental.Flat, Accidental.None, Accidental.Flat,
                                Accidental.None, Accidental.None, Accidental.Flat, Accidental.None,
                                Accidental.Flat,Accidental.None, Accidental.Flat, Accidental.None
        };
        public static int[]     ToneNameToMidiDefaultTessitura = new int[] { 60, 62, 64, 65, 67, 69, 71, };

        private static char[] AccidentalToCharArraay = new char[] { '%', 'b', 'n', '~', '#', '#', '*' }; // 2 sharps ???!!!

        private static int[] m_cleffStaffPositionOffsetCorrectionFromTreble = new[]
        {
           6,         //AltoClef,               AltoClef >>> MUST <<< be the first clef Symbol.
          14,         //Bass8veClef,
          12,         //BassClef,
          -4,         //MezzoSopranoClef,
          -8,         //TenorClef,
          -7,         //Treble8veClef,
           0,         //TrebleClef,
         -14,         //TrebleSupper8veClef,    TrebleSupper8veClef >>> MUST <<< be the last clef Symbol.
        };
        public static int[] AccidentalOffsetArray =  //
        {
            Const.INT_INVALID,  // error flag
            -2,
            -1,
            0,
            0,
            1,
            2,
        };
        public static int[] ToneNameToTrebleClefOffset =  //
        {
            Const.INT_INVALID,     // error condition
            3,      // ToneName.A = 1 .
            4,     // ToneName.B = 2
            5,      // ToneName.C = 3
            6,      // ToneName.D = 4
            0,      // ToneName.E = 5
            1,      // ToneName.F = 6
            2,     // ToneName.G = 7
        };
        public static int[] ToneNameToAltoClefOffset =  //
        {
            Const.INT_INVALID,     // error condition
            2,      // ToneName.A = 1 .
            3,     // ToneName.B = 2
            4,      // ToneName.C = 3
            5,      // ToneName.D = 4
            6,      // ToneName.E = 5
            0,      // ToneName.F = 6
            1,     // ToneName.G = 7
        };
        public static int[] ToneNameToMezzoSopranoClefOffset =  //
        {
            Const.INT_INVALID,     // error condition
            0,      // ToneName.A = 1 .
            1,     // ToneName.B = 2
            2,      // ToneName.C = 3
            3,      // ToneName.D = 4
            4,      // ToneName.E = 5
            5,      // ToneName.F = 6
            6,     // ToneName.G = 7
        };
        public static int[] ToneNameToBaseClefOffset =  //
        {
             Const.INT_INVALID,   // error condition
             1,     // ToneName.A = 1 .
             2,     // ToneName.B = 2
             3,     // ToneName.C = 3
             4,     // ToneName.D = 4
             5,     // ToneName.E = 5
             6,     // ToneName.F = 6
             0,     // ToneName.G = 7
        };
        public static int[] ToneNameToMidiPCS = new int[7]
        {
            0,      // ToneName.C = 0
            2,      // ToneName.D = 1
            4,      // ToneName.E = 2
            5,      // ToneName.F = 3
            7,      // ToneName.G = 4
            9,      // ToneName.A = 5
            11,     // ToneName.B = 6
        };

        private const int PDTAT_Count = 6;
        private static Accidental[] PitchDeltaToAccidentalTable = new Accidental[PDTAT_Count]
        {
            Accidental.undefined,       //   -3 ... so we need to add three to delta
            Accidental.DoubleFlat,      //   -2
            Accidental.Flat,            //   -1
            Accidental.None,            //    0
            Accidental.Sharp,           //    2
            Accidental.DoubleSharp,     //    3
        };


        private static ToneName[] CharToToneNameTable = new ToneName[7]
        {
            ToneName.A,
            ToneName.B,
            ToneName.C,
            ToneName.D,
            ToneName.E,
            ToneName.F,
            ToneName.G
        };

        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -

        public uint         m_ScaleDegreeAttributes = 0;
        public ToneName     m_name = ToneName.X;
        public Accidental   m_accidental = Accidental.None;
        public int          m_midi = 0;

        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -

        public Pitch()  { }
        public Pitch(Pitch np) { np.CopyTo(this); }
        public Pitch(int midi, Accidental acc)
        {
            HarmonyDebug.Assert(midi >= 0 && midi <= 128);
            m_accidental = acc;
            m_midi = midi;
            FromMIDI(true);
        }
        public Pitch(ToneName name, Accidental accidental, int octave)
        {
            m_name = name;
            m_accidental = accidental;
            m_midi = ToneNameToMidiDefaultTessitura[(int)name] + Const.AccidentalToMidiOffset[(int)accidental];
        }

        public static Pitch PitchFrom(string noteStr, int midi, Key key)
        {
            char c;
            int i = 0;
            int octave = 0;
            ToneName tn;
            Accidental inKeyAcc = Accidental.undefined;
            if (noteStr.Length > 0)
            {
                c = noteStr[i++];
                if ((tn = CharToToneName(c, key)) == ToneName.X)
                {
                    return null;
                }
                if (noteStr.Length > 1)
                {
                    if (Char.IsAsciiDigit(c = noteStr[i++]))
                    {
                        octave = Int32.Parse(c.ToString());
                    }
                    else
                    {
                        inKeyAcc = MuUtils.AccidentalCharToAccidental(c);
                        if (inKeyAcc == Accidental.undefined)
                        {
                            return null;
                        }
                        if (noteStr.Length > 2)
                        {
                            if (Char.IsAsciiDigit(c = noteStr[i]))
                            {
                                octave = Int32.Parse(c.ToString());
                            }
                            else
                            {
                                return null;
                            }
                        }
                        else if (noteStr.Length > 3)
                        {
                            return null;
                        }
                    }
                }
            }
            else
            {
                return null;
            }
            if (midi < 0 || midi > 127)
            {
                return null;
            }
            if (inKeyAcc == Accidental.undefined || inKeyAcc == Accidental.None)
            {
                inKeyAcc = key.m_keyCardinalTable_n[(int)key.ToneNameToScaleDegree(tn)].m_accidental;
            }
            Pitch p = new Pitch();
            p.m_midi = midi;
            p.m_accidental = inKeyAcc;
            p.m_name = tn;
            p.m_ScaleDegreeAttributes = 0;
            return p;
        }

        public void CopyTo(Pitch np)
        {
            np.m_ScaleDegreeAttributes  = m_ScaleDegreeAttributes;
            np.m_name                   = m_name;
            np.m_accidental             = m_accidental;
            np.m_midi                   = m_midi;
        }

        public static ToneName CharToToneName(char c, Key key)
        {
            int i = c - 'A';
            if (i < key.Cardinality)
            {
                return CharToToneNameTable[i];
            }
            else
            {
                return ToneName.X;
            }
        }
        public static ToneName  MidiValToNameInChromaticSharps(int midi)
        {
            return MidiPCSToNameInChromaticSharpsTable[midi % 12];
        }
        public static ToneName  MidiValToNameInChromaticFlats(int midi)
        {
            return MidiPCSToNameInChromaticFlatsTable[midi % 12];
        }

        public static Accidental MidiToSharpsAccidental(int midi)
        {
            return MidiPCSToSharpKeyAccidentalsTable[midi % 12];
        }

        public static Accidental MidiToFlatsAccidental(int midi)
        {
            return MidiPCSToFlatsKeyAccidentalsTable[midi % 12];
        }

        public static Accidental PitchDeltaToAccidental(int delta)
        {
            int i;
            if ((i = delta + 3) < PDTAT_Count)
            {
                return PitchDeltaToAccidentalTable[i];
            }
            else
            {
                return Accidental.undefined;
            }
        }
        public bool             IsScaleDegree()
        {
            return Const.FlagTest(m_ScaleDegreeAttributes, (uint)PitchAttributes.IsScaleDegree);
        }
        public void             ResetHarmonicPitchAttributes()
        {
            Const.FlagClearPitchAttribute(ref m_ScaleDegreeAttributes, PitchAttributes.Is1stNonChordTone);
            HarmonyDebug.Fail("In ResetHarmonicPitchAttributes(), more flags need clearing.");
        }
        public static int       MidiOctave(int midiVal)
        {
            // We use midi 60 = octave 5 so that midi 0 octave is not negative
            return (midiVal / 12);
        }
        public static int       MidiValFrom(ToneName tn, Accidental acd, int octave)
        {
            return (octave * 12) + ToneNameToMidiDefaultTessitura[(int)tn] % 12 + Const.AccidentalToMidiOffset[(int)acd];
        }
        public static int       CleffStaffPositionOffsetCorrectionFromTreble(Symbol clef)
        {
            HarmonyDebug.Assert(clef >= Symbol.AltoClef && clef <= Symbol.TrebleSupper8veClef);
            int idxGPPA = clef - Symbol.AltoClef; // for debugging
            return m_cleffStaffPositionOffsetCorrectionFromTreble[idxGPPA];
        }
        public static int       PitchToStaffReferenceLineBaseOffset(KeyDiatonic k, Pitch p, Symbol clef)
        {
            HarmonyDebug.Fail("Because ToneName has been reoreded from ABCDEFG to CDEFGAB this wont work.");
            int refMidiVal = k.ReferenceLineKeyPitch(clef).Midi;
            ToneName tn = p.m_name;
            int offsetSteps = -100;

            switch (clef)
            {
                case Symbol.TrebleClef:
                    offsetSteps = ToneNameToTrebleClefOffset[(int)tn];
                    break;

                case Symbol.Treble8veClef:
                    break;

                case Symbol.AltoClef:
                    offsetSteps = ToneNameToAltoClefOffset[(int)tn];
                    break;

                case Symbol.TenorClef:
                    break;

                case Symbol.MezzoSopranoClef:
                    break;

                case Symbol.BassClef:
                    offsetSteps = ToneNameToBaseClefOffset[(int)tn];
                    break;

                default:
                    HarmonyDebug.Fail("Pitch.PitchToStaffReferenceLineBaseOffset(...) Unknown Clef");
                    offsetSteps = 0;
                    break;
            }
            return offsetSteps;
        }
        public ToneName         ToneName { get => m_name; set => m_name = value; }
        public Accidental       PitchAccidental { get => m_accidental; set => m_accidental = value; }
        public int              Midi { get => m_midi; set => m_midi = value; }
        public int              Octave
        {
            get
            {
                if (Midi == -1) return -1;
                else return m_midi / 12;
            }
        }
        public void             FromMIDI(bool sharps)
        {
            int midi = m_midi % 12;
            if (sharps == true || m_accidental == Accidental.Sharp)
            {
                this.m_name = MidiPCSToNameInChromaticSharpsTable[midi];
                this.m_accidental = MidiPCSToSharpKeyAccidentalsTable[midi];
            }
            else
            {
                this.m_name = MidiPCSToNameInChromaticFlatsTable[midi];
                this.m_accidental = MidiPCSToFlatsKeyAccidentalsTable[midi];
            }
        }
        public static int       AccidentalToMidiOffset(Accidental acd)
        {
            return Const.AccidentalToMidiOffset[(int)acd];
        }
        public int              AccidentalToMidiOffset()
        {
            return Const.AccidentalToMidiOffset[(int)this.PitchAccidental];
        }
        public static int       HalfStepsBetweenNaturalsUP(ToneName tn1, ToneName tn2)
        {
            return Const.DiatonicNaturalaHalfSteps[(int)tn1, (int)tn2];
        }
        public bool             ShiftAccidentalDown(KeyDiatonic key)
        {
            int i = AccidentalToMidiOffset();
            if (i > -2)
            {
                int inc = (PitchAccidental == Accidental.None) ? 2 : 1;
                Accidental newAcd = PitchAccidental - inc;
                int j = AccidentalToMidiOffset(newAcd);
                if (!(i == j) || PitchAccidental == Accidental.None)
                {
                    PitchAccidental = newAcd;
                    Midi--;
                    if (key.IsInkey(Midi) && PitchAccidental == Accidental.None)
                    {
                        KeyPitch kp = key.GetKeyPitch(Midi);
                        PitchAccidental = kp.PitchAccidental;
                    }
                    if (!key.IsInkey(Midi) && PitchAccidental == Accidental.None)
                    {
                        PitchAccidental = Accidental.Natural;
                    }
                }
                return true;
            }
            else
            {
                return false;
            }
        }
        public bool             ShiftAccidentalUp(KeyDiatonic key)
        {
            int i = AccidentalToMidiOffset();


            if (i < 2)
            {
                int inc = (PitchAccidental == Accidental.Natural) ? 2 : 1;
                Accidental newAcd = PitchAccidental + inc;
                int j = AccidentalToMidiOffset(newAcd);
                if (!(i == j) || PitchAccidental == Accidental.Natural)
                {
                    PitchAccidental = newAcd;
                    Midi++;
                }
                if (key.IsInkey(Midi) && PitchAccidental == Accidental.None)
                {
                    KeyPitch kp = key.GetKeyPitch(Midi);
                    PitchAccidental = kp.PitchAccidental;
                }
                return true;
            }
            else
            {
                return false;
            }
        }
        public static ToneName  NextName(ToneName name)
        {
            if (name == ToneName.G)
            {
                return ToneName.A;
            }
            else
            {
                return (ToneName)((int)name + 1);
            }
        }
        public static ToneName  PreviousName(ToneName name)
        {
            if (name == ToneName.A)
            {
                return ToneName.G;
            }
            else
            {
                return name - 1;
            }
        }
        public static ToneName  MidiValueToChromaticSharpsName(int midi)
        {
            return Pitch.MidiPCSToNameInChromaticSharpsTable[midi % 12];
        }
        public static Accidental MidiValueToChromaticSharpsAccidental(int midi)
        {
            return Pitch.MidiPCSToSharpKeyAccidentalsTable[midi % 12];
        }
        public static ToneName   MidiValueToChromaticFlatsName(int midi)
        {
            return Pitch.MidiPCSToNameInChromaticFlatsTable[midi % 12];
        }
        public static ToneName   MidiValueToChromaticFlatsAccidental(int midi)
        {
            return Pitch.MidiPCSToNameInChromaticFlatsTable[midi % 12];
        }
        public int               GetStaffPositionFromDiatonicTableIndex(KeyDiatonic key, Symbol clef)
        {
            int diatonicTableIndex = key.DiatonicIndexFromPitch(this);
            int clefStaffPosition = diatonicTableIndex - 37; // sets clefStaffPosition to treble clef position
            if (clef != Symbol.TrebleClef)
            {
                clefStaffPosition += Pitch.CleffStaffPositionOffsetCorrectionFromTreble(clef); // now clefStaffPosition is set to the desired clef
            }
            return clefStaffPosition;
        }
        public string             ToKeyNameString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(this.m_name.ToString());
            if (m_accidental != Accidental.None)
            {
                sb.Append(m_accidental.ToString());
            }
            return sb.ToString();
        }
        public static string      MidiToText(string midiStr)
        {
            int midi = Int32.Parse(midiStr);
            Pitch pitch = new Pitch(midi, Accidental.Sharp);
            string noteStr = pitch.ToString();
            return noteStr;
        }
        public static string      MidiToText(int midiInt)
        {
            Pitch pitch = new Pitch(midiInt, Accidental.Sharp);
            string noteStr = pitch.ToString();
            return noteStr;
        }
        public static bool operator ==(Pitch a, Pitch b)
        {
            // does not compare pitch attibute flags
            if ((object)a == null && (object)b == null) return true;
            if ((object)a == null && (object)b != null) return false;
            if ((object)a != null && (object)b == null) return false;
            if (a.m_name != b.m_name) return false;
            if (a.m_accidental != b.m_accidental) return false;
            if (a.m_midi != b.m_midi) return false;
            return true;
        }
        public static bool operator !=(Pitch a, Pitch b)
        {
            return !(a == b);
        }

        public virtual void Clear()
        {
            m_ScaleDegreeAttributes = 0;
            m_name = ToneName.X;
            m_accidental = Accidental.None;
            m_midi = -1;
        }
        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(m_name.ToString());
            char accChar = Pitch.AccidentalToCharArraay[(int)m_accidental];
            if (accChar != '~')
            {
                sb.Append(accChar);
            }
            sb.Append(".");
            sb.Append(Midi.ToString());
            return sb.ToString();
        }

        public override bool Equals(object obj)
        {
            if (ReferenceEquals(this, obj))
            {
                return true;
            }

            if (ReferenceEquals(obj, null))
            {
                return false;
            }

            throw new NotImplementedException();
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(m_name, m_accidental, m_midi);
        }
    }
}
