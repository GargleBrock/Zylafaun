// Ported from LLM_Music_Tests (E:\LLM_Music_Tests\MuUtils.cs). Port changes: namespace;
// MessageBox range warnings -> Inspector log via TraceLogger (control flow unchanged: the
// original showed the box and continued); dropped the unused instance PitchFrom overload
// and NoteDescriptorsFromNameString duplicate. No logic changes.
#nullable disable
using System.Text;
using System.Text.RegularExpressions;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Analysis.Harmony
{
    //=============================================================================================
    public partial class MuUtils
    {
        public const int DEFAULT_8VE = 4;
        static int implied8ve = -1;
        public static Accidental[] AccidentalCharToAccidentalTable = new Accidental[128];
        static private int[] ToneNameToMidiReference = new int[] { 0, 2, 4, 5, 7, 9, 11 };
        private static readonly Regex sWhitespace = new Regex(@"\s+");
        public static int[] AccidentalToMidiOffset =
        {
            -2,    // DoubleFlat,
            -1,    // Flat,
             0,    // Natural,
             0,    // Off,
             1,    // Sharp,
             2    // DoubleSharp
        };

        private static bool _initialized = false;

        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -
        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            for (int i = 0; i < 128; i++)
            {
                AccidentalCharToAccidentalTable[i] = Accidental.undefined;
            }
            AccidentalCharToAccidentalTable[37] = Accidental.DoubleFlat;  //   % = 37
            AccidentalCharToAccidentalTable[98] = Accidental.Flat;        //   b = 98
            AccidentalCharToAccidentalTable[110] = Accidental.Natural;    //   n = 110
            AccidentalCharToAccidentalTable[126] = Accidental.None;       //   ~ = 126
            AccidentalCharToAccidentalTable[35] = Accidental.Sharp;       //   # = 35
            AccidentalCharToAccidentalTable[42] = Accidental.DoubleSharp; //   * = 42
        }
        public int MidiNoteNumFrom(ToneName tn, Accidental acd, int octave)
        {
            return (octave * 12) + ToneNameToMidiReference[(int)tn]
                                 + AccidentalToMidiOffset[(int)acd];
        }
        public static string AccidentalToCharStr(Accidental acc)
        {
            switch (acc)
            {
                case Accidental.DoubleFlat:
                    return "%";
                case Accidental.Flat:
                    return "b";
                case Accidental.Natural:
                    return "n";
                case Accidental.None:
                    return "";
                case Accidental.Sharp:
                    return "#";
                case Accidental.DoubleSharp:
                    return "*";
                default:
                    return "X";
            }
        }
        static public void NoteNameListReset()
        {
            implied8ve = -1;
        }
        public static int MidiNoteNumFrom(string noteStr, int midiMinium, out Accidental accInNoteStr, Key key, out string NormalizedNote)
        {
            char c;
            int idx;
            int length;
            int midi;
            int octave = 0;
            ToneName tn = ToneName.X;
            Accidental noteInKeyAcc = Accidental.undefined;
            StringBuilder NormalizedStringForm = new StringBuilder();

            accInNoteStr = Accidental.None;
            length = noteStr.Length;
            if (length > 0)
            {
                c = noteStr[0];
                c = char.ToUpper(c);
                if (c >= 'A' && c <= 'G')
                {
                    NormalizedStringForm.Append(c);
                    tn = Pitch.CharToToneName(c, key);
                    ScaleDegree sd = ((KeyDiatonic)key).ToneNameToScaleDegree(tn);
                    noteInKeyAcc = ((KeyDiatonic)key).m_keyCardinalTable_n[(int)sd].m_accidental;
                }
                else
                {
                    NormalizedNote = "Bad Note Name Letter, " + c.ToString();
                    return -1;
                }
            }
            if (length == 1)
            {
                if (noteInKeyAcc != Accidental.undefined)
                {
                    NormalizedStringForm.Append(MuUtils.AccidentalToCharStr(accInNoteStr));
                }
                if (implied8ve == -1)
                {
                    implied8ve = DEFAULT_8VE;
                }
                octave = implied8ve;
            }
            if (length == 2)
            {
                c = noteStr[1];
                if (!char.IsDigit(c))
                {
                    NormalizedStringForm.Append(c);
                    if (midiMinium <= 0 && implied8ve <= 0)
                    {
                        implied8ve = DEFAULT_8VE;
                    }
                    else if (midiMinium >= implied8ve * 12)
                    {
                        implied8ve = midiMinium / 12;
                    }
                    octave = implied8ve;
                    accInNoteStr = MuUtils.AccidentalCharToAccidental(c);
                }
                else
                {
                    if (noteInKeyAcc != Accidental.None)
                    {
                        NormalizedStringForm.Append(AccidentalToCharStr(noteInKeyAcc));
                    }
                    octave = c - '0';
                    implied8ve = octave;
                }
            }
            else if (length == 3)
            {
                c = noteStr[1];
                accInNoteStr = MuUtils.AccidentalCharToAccidental(c);
                NormalizedStringForm.Append(c);

                c = noteStr[2];
                octave = c - '0';
            }
            if (accInNoteStr == Accidental.None)
            {
                accInNoteStr = noteInKeyAcc;
            }
            idx = (int)((KeyDiatonic)key).ToneNameToScaleDegree(tn); // move this UP where idx is first needed
            midi = ((KeyDiatonic)key).m_keyCardinalTable_n[idx].Midi + octave * 12;
            while (midi <= midiMinium)
            {
                octave += 1;
                midi += 12;
                if (midi > 127)
                {
                    NormalizedNote = "";
                    TraceLogger.LogInspectorEvent("Harmony", "Attempt to assign octave value exceeds MIDI value 127");
                    return -1;
                }
            }
            implied8ve = octave;

            if (accInNoteStr != noteInKeyAcc)
            {
                midi += Const.AccidentalToMidiOffset[(int)accInNoteStr]
                               - Const.AccidentalToMidiOffset[(int)noteInKeyAcc];
            }
            NormalizedStringForm.Append(octave.ToString());
            NormalizedNote = NormalizedStringForm.ToString();
            return midi;
        }
        static public Accidental AccidentalCharToAccidental(char ac)
        {
            return AccidentalCharToAccidentalTable[ac];
        }
        static public Interval GetSimplifiedIntervalAbove(int rootOfInterval, int noteVal, out int midiAdjustment)
        {
            midiAdjustment = 0;
            while (noteVal < rootOfInterval)
            {
                midiAdjustment += 12;
                noteVal += 12;
            }
            while (noteVal > rootOfInterval + 12)
            {
                midiAdjustment -= 12;
                noteVal -= 12;
            }
            int intervalSemitones = noteVal - rootOfInterval;
            if (intervalSemitones > 127)
            {
                TraceLogger.LogInspectorEvent("Harmony", "GetSimplifiedIntervalAbove: interval is out of range.");
            }
            return (Interval)intervalSemitones;
        }
        static public int GetAbsSemiTones(int note1, int note2)
        {
            int interval;
            if (note1 < note2)
            {
                interval = note2 - note1;
            }
            else
            {
                interval = note1 - note2;
            }
            if (interval > 127)
            {
                TraceLogger.LogInspectorEvent("Harmony", "GetAbsSemiTones: interval is out of range.");
            }
            return interval;
        }
        static public Interval GetAbsInterval(int note1, int note2)
        {
            return (Interval)GetAbsSemiTones(note1, note2);
        }
        static public IntervalSubType Is3rd(int interval)
        {
            if (interval == 3)
            {
                return IntervalSubType.Minor; // it is a minor third
            }
            else if (interval == 4)
            {
                return IntervalSubType.Major;
            }
            else
            {
                return IntervalSubType.False;
            }
        }
        public static string NoteDescriptorsFromMidi(int noteValue, Key key, ref ToneName tn, ref Accidental acc)
        {
            // Calculate the octave number and note name based on the MIDI note value.
            int octave = (noteValue / 12);
            Accidental inKeyAcc = Accidental.undefined;

            tn = key.m_midiTable[noteValue].m_name;
            acc = key.m_midiTable[noteValue].m_accidental;
            int idx = (int)((KeyDiatonic)key).ToneNameToScaleDegree(tn);
            inKeyAcc = key.m_keyCardinalTable_n[idx].m_accidental;
            if (inKeyAcc != acc)
            {
                acc = inKeyAcc;
            }
            return tn.ToString() + AccidentalToCharStr(acc) + octave.ToString();

        }
        public static string NoteNameFromMidi(int noteValue, Accidental accidental)
        {
            // Calculate the octave number and note name based on the MIDI note value.
            int octave = (noteValue / 12);
            string noteName = "";
            if (accidental == Accidental.Sharp || (int)accidental == 0)
            {
                switch (noteValue % 12)
                {
                    case 0: noteName = "C"; break;
                    case 1: noteName = "C#"; break;
                    case 2: noteName = "D"; break;
                    case 3: noteName = "D#"; break;
                    case 4: noteName = "E"; break;
                    case 5: noteName = "F"; break;
                    case 6: noteName = "F#"; break;
                    case 7: noteName = "G"; break;
                    case 8: noteName = "G#"; break;
                    case 9: noteName = "A"; break;
                    case 10: noteName = "A#"; break;
                    case 11: noteName = "B"; break;
                }
            }
            else
            {
                switch (noteValue % 12)
                {
                    case 0: noteName = "C"; break;
                    case 1: noteName = "Db"; break;
                    case 2: noteName = "D"; break;
                    case 3: noteName = "Eb"; break;
                    case 4: noteName = "E"; break;
                    case 5: noteName = "F"; break;
                    case 6: noteName = "Gb"; break;
                    case 7: noteName = "G"; break;
                    case 8: noteName = "Ab"; break;
                    case 9: noteName = "A"; break;
                    case 10: noteName = "Bb"; break;
                    case 11: noteName = "B"; break;
                }
            }

            // Combine the note name and octave number to form the final note name.
            return noteName + octave.ToString();
        }

        //. . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . . .
        //                                  Harmonic Analysis
        /*
            The GCT algorithm is described in Doumentation/CGT.pdf, which see. It is the first
            root finder to be implemented in MIDIplexus. Like the Hindemith algorithm, the CGT
            never finds a chord's root to be ambiguous. Eventually we will implement Hindemith's
            and eveluate a chord's root to be evauated as ambiguous when the two algorithms
            dissagree.

            Source of the CGT algorithm:

            Proceedings of the 10th International Conference of Students of Systematic Musicology
            (SysMus17), London, UK, September 13-15, 2017. Peter M. C. Harrison (Ed.).

            Slice Encoding and Root-finding in Tonal and Non-Tonal Contexts: Theoretical,
            Computational and Cognitive Perspectives

                    Konstantinos Giannos and Emilios Cambouropoulos
        */
    }
    //=============================================================================================
}
