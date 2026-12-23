// Ported from LLM_Music_Tests (an earlier project of this author's) — a hand-written
// chord analyzer: dual root-finding (stacked-thirds + Hindemith-style interval
// ranking), diatonic chord naming, tritone census, and Turbulence (dissonance) scoring.
//
// Port changes (no changes to the analysis math):
//  - namespace; WPF removed.
//  - Input-validation MessageBoxes -> HarmonicAnalysisException (missing key, non-diatonic
//    key, < 3 pitch classes, enharmonic duplicates).
//  - Internal-oddity MessageBoxes and Debug.Assert/Fail -> HarmonyDebug (Inspector log,
//    control flow unchanged = original Release behavior).
//  - The two TextBlock display methods became pure string builders:
//    ChordRootPositionDisplay(TextBlock) -> ChordRootPositionString(),
//    ChordIntrvlBuilderAndDisplay(TextBlock, idx) -> ChordIntervalCodeString(idx).
//  - A large draft switch in a trailing comment block was not carried over (see original).
#nullable disable
using System.Diagnostics;
using System.Text;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Analysis.Harmony
{
    //---------------------------------------------------------------------------------------------
    public struct RChordMetaData // Rectified chord meta data
    {
        public int top;
        public double rootStrength;
        public List<ChordPitch> nonChordTones;

        /// <summary>
        /// Ruling D23: tones that lost a chord-degree-slot contention and therefore stand
        /// OUTSIDE this row's stack of thirds — the "added tones". They keep their key
        /// spelling, are appended to the root-position display above the stack top, and
        /// suffix the chord name ("Minor Seventh + Ab"). They do NOT count into top,
        /// nonChordTones, or root strength — root selection is unchanged by them.
        /// </summary>
        public List<ChordPitch> unseatedTones;

        public void Initialize()
        {
            top = 0;
            rootStrength = 0;
            if (nonChordTones != null)
            {
                nonChordTones.Clear();
            }
            else
            {
                nonChordTones = new List<ChordPitch>(2);
            }
            if (unseatedTones != null)
            {
                unseatedTones.Clear();
            }
            else
            {
                unseatedTones = new List<ChordPitch>(2);
            }
        }
        public override string ToString()
        {
            int nctc = 0;
            if (nonChordTones != null)
            {
                nctc = nonChordTones.Count;
            }
            return "Top:" + top.ToString() + ",   NCT count:" + nctc.ToString() + ",   Root strength:" + rootStrength.ToString();
        }
    }
    //---------------------------------------------------------------------------------------------------------------------------
    public class HarmonicAnalyzer
    {
        public static PreferedAnalysis SelectedAnalyticBias = PreferedAnalysis.Triadic;

        /// <summary>Ruling D101 (2026-08-04): which root finder answers for the
        /// selected root — the Hindemith (harmonic) finder by default, the
        /// stacked-thirds machinery or the old fewest-foreign-tones arbitration
        /// by the profile's choice. Set by <see cref="Intervals.ApplyProfile"/>.</summary>
        public static RootMethodPreference SelectedRootMethod = RootMethodPreference.Hindemith;
        public static HindemithContext SelectedHindemithContext = HindemithContext.Tonal; // ISS-240

        /// <summary>D370 first amendment (2026-10-18), his words: "modal music is a different
        /// idiom entirely from tonality." True when the music in <paramref name="keyMode"/>
        /// (a key marker's mode name; null when no marker governs) is read TONALLY, with the
        /// tritone look-ahead: the analyzer's setting is Tonal and the mode is not a church
        /// mode. Ionian, Dorian, Phrygian, Lydian, Mixolydian, Aeolian, Locrian and the
        /// Phrygian dominant read non-tonal whatever the setting; Major and the minors follow
        /// the setting.</summary>
        public static bool ReadsTonally(string keyMode)
            => SelectedHindemithContext == HindemithContext.Tonal && !IsModal(keyMode);

        /// <summary>D101 second amendment (2026-12-22), his rule: "If reading the notes from the
        /// lowest to the highest, they occur in this sequence, B, D, F, A then it is a Half
        /// Diminished Seventh on B. If ... they occur in any other sequence then it is a 'Minor
        /// Thirteenth' on D." Under the Hindemith method, a chord of three or more note names
        /// whose sounding note names, lowest to highest, come in the order of its stacked-thirds
        /// row is read as that stack: root and name are the stacked-thirds reading's. In any
        /// other order root and name are both read on the Hindemith root. So root and name
        /// always come from one row (D101 first amendment, "They must not mix"). MEASUREMENT
        /// SWITCH, normally true; false gives the reading before the amendment, in which the
        /// root was the Hindemith method's and the name stayed with the arbitrated row.</summary>
        public static bool NoteOrderChoosesTheReading = true;

        /// <summary>True on a thread that is analyzing a voicing whose order means nothing
        /// (the corpus classing's note names laid out within one octave): the note-order
        /// rule is not applied there, and the analysis is as before the amendment.</summary>
        [ThreadStatic] internal static bool NoteOrderRuleSuspendedOnThisThread;

        /// <summary>True when <paramref name="keyMode"/> (a key marker's mode name; null when
        /// no marker governs) names a church mode.</summary>
        internal static bool IsModal(string? keyMode)
            => Enum.TryParse(keyMode, ignoreCase: true, out Symbol mode)
               && mode is Symbol.Ionian or Symbol.Dorian or Symbol.Phrygian or Symbol.Lydian
                   or Symbol.Mixolydian or Symbol.Aeolian or Symbol.Locrian or Symbol.PhrygianDominant;

        public static HarmonicAnalysisAlgorithm ActiveAnalyticAlgorithm = HarmonicAnalysisAlgorithm.undefined;
        public enum HarmonicAnalysisAlgorithm
        {
            undefined,
            Harmonic,
            Stacked3rds,
        }

        public const int ROOT = 0;
        public const int THIRD = 1;
        public const int FIFTH = 2;
        public const int SEVENTH = 3;
        public const int NINTH = 4;
        public const int ELEVENTH = 5;
        public const int THIRTEENTH = 6;

        public enum DCD
        {
            NonChordTone = -3,
            Tritone = -2,
            ImpliedAugmentedFifth = -1,
            Root = 0,
            Third = 1,
            Fifth = 2,
            Seventh = 3,
            Ninth = 4,
            Eleventh = 5,
            Thirteenth = 6,
        }
        public enum PreferedAnalysis
        {
            undefined = -1,
            Triadic,
            Tonal,
            Modal,
            Chromatic,
        }
        public enum ChordDegree
        {
            Error = -1,
            Root = 0,
            Third = 1,
            Fifth = 2,
            Seventh = 3,
            Ninth = 4,
            Eleventh = 5,
            Thirteenth = 6,
        }
        public enum ChordType
        {
            Error = -1,
            None = 0,               //   0
            MinorThird,             //   1
            MajorThird,             //   2
            Diminished,             //   3
            Triad,                  //   4
            Augmented,              //   5
            MinorSeventh,           //   6
            MajorSeventh,           //   7
            MinorNinth,             //   8
            MajorNinth,             //   9
            PerfectEleventh,        //  11
            Thirteenth,             //  12
        }

        public ChordType[] ChordImplication = //when normalized as a stacked third
        {

            ChordType.None,                 //    0,    c
            ChordType.MinorNinth,           //    1,    c#
            ChordType.MajorNinth,           //    2,    d
            ChordType.MinorThird,           //    3,    d# // interval as chord
            ChordType.MajorThird,           //    4,    e  // interval as chord
            ChordType.PerfectEleventh,      //    5,    f
            ChordType.Diminished,           //    6,    f#
            ChordType.Triad,                //    7,    g
            ChordType.Augmented,            //    8,    g#
            ChordType.None,                 //    9,    a
            ChordType.MinorSeventh,         //   10,    a#
            ChordType.MajorSeventh,         //   11,    b
            ChordType.None,                 //   12,    c
            ChordType.MinorNinth,           //   13,    c#
            ChordType.MajorNinth,           //   14,    d
            ChordType.MinorThird,           //   15,    d#
            ChordType.MajorThird,           //   16,    e
            ChordType.PerfectEleventh,      //   17,    f
            ChordType.Diminished,           //   18     f#
            ChordType.Triad,                //   19     g
            ChordType.Augmented,            //   20     g#
            ChordType.Thirteenth,           //   21     a
        };

        public DCD[] IntervalTo3rdsBasedChordDegree =
            {
                DCD.Root,           // Unisone          =   0,    //     c
                DCD.Ninth,          // MinorSecond      =   1,    //     c#
                DCD.Ninth,          // MajorSecond      =   2,    //     d
                DCD.Third,          // MinorThird       =   3,    //     d#
                DCD.Third,          // MajorThird       =   4,    //     e
                DCD.NonChordTone,   // Fourth           =   5,    //     f
                DCD.Tritone,        // Tritone          =   6,    //     f#
                DCD.Fifth,          // Fifth            =   7,    //     g
                DCD.Fifth,          // MinorSixth       =   8,    //     g#
                DCD.NonChordTone,   // MajorSixth       =   9,    //     a
                DCD.Seventh,        // MinorSeventh     =  10,    //     a#
                DCD.Seventh,        // MajorSeventh     =  11,    //     b
                DCD.Root,           // Octave_1         =  12,    //     c
                DCD.Ninth,          // MinorNinth       =  13,    //     c#
                DCD.Ninth,          // MajorNinth       =  14,    //     d
                DCD.Third,          // MinorTenth       =  15,    //     d#
                DCD.Third,          // MajorTenth       =  16,    //     e
                DCD.Eleventh,       // Eleventh         =  17,    //     f
                DCD.Tritone,        // CompondTritone   =  18,    //     f#
                DCD.Fifth,          // PerfectTwelfth   =  19,    //     g
                DCD.Thirteenth,     // MinorThirteenth  =  20,    //     g#
                DCD.Thirteenth,     // MajorThirteenth  =  21,    //     a
        };

        // One table for every analyzer (2026-11-05): it was an instance field, so every
        // analyzer made — one per sonority the counterpoint search's oracle had not seen —
        // built its own copy of these twenty entries.
        private static readonly Dictionary<string, string> ChordNameDict = new Dictionary<string, string>()
        {
            {"+3.5",        "Major Triad" },
            {"-3.5",        "Minor Triad" },
            {"-3-5",        "Diminished Triad" },
            {"+3-6",        "Augmented Triad" },
            {"+3.5+7",      "Major Seventh" },
            {"-3.5-7",      "Minor Seventh" },
            {"+3.5-7",      "Dominant Seventh" },
            {"-3-5-7",      "Half Diminished Seventh" },
            {"-3.5+7",      "Minor-Major Seventh" },
            {"+3+5+7",      "Augmented Seventh" },
            {"-3-5+6",      "Diminished Seventh" },
            {"+3.5-7+9",    "Dominant Ninth" },
            {"+3.5+7+9",    "Major ninth" },
            {"-3.5-7+9",    "Minor Ninth"},
            {"-3-6-7+9",    "Half-diminished Ninth"},
            {"-3-5+6-9",    "Diminished Ninth"},
            {"+3.5-7-9",    "Dominant Seventh Flat Ninth"},
            {"+3.5+7+9.11", "Major Eleventh"},
            {"-3.5-7+9.11", "Minor Eleventh"},
            {"+3+5+7+9.11", "Augmented Diminished Eleventh"}, //
            //{"",  ""},
        };
        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -

        public bool ForceEnharmonicThirds = false;
        public const int MAX_CHORD_PCS_TONES_COUNT = 7; //  7 : unison 3rd 5th 7th 9th 11th 13th
        public int Cardinality = 0;
        public int PCSCardinality = 0;  // Chord tone count with octaves removed top down
        public int ChordRootIdx = -1;
        public int ChordRootSans8veIdxHindemith = -1;
        public int TritoneTotalCount = 0;
        public int TritoneSimpleCount = 0;
        public int TritoneUniqueCount = 0;
        public int Uninterpolated3rdsCount;
        public int Interpolated3rdsCount;
        public int[] MidiNotes;
        public int[] MidiNotesSans8ves;
        public int[] Sans8vesIdxToNoteIdx;
        public int[] Notes3rdsCount;
        public Accidental ChordAccidentals = Accidental.None;
        public double ChordRootRankHindemith = -1;
        public double Turbulence = 0;
        public double Resonance = 0; // ruling D24: departure from the root's overtone series
        public double TotalTension => Turbulence + Resonance; // ruling D24: the total the studio's bold row shows
        public double[] HarmonicRootsRankings;
        public double[] NotesTurbulenceShare;
        public string ChordName = "";
        public string ChordCode = "";
        public string RootPosnTonesStr = "";
        public Tuple<int, int>[] Tritones = new Tuple<int, int>[12];
        public Note[] Notes;
        public Key AnalyzerKey = null;

        /// <summary>
        /// Rulings D49.3/D50.3/D50.4 — what the idiom/style tells this analysis, supplied
        /// by the CALLER (the D26 pattern; never stored on the analyzer asset). Gates the
        /// stacked pair reading's dissonance classification. The constructor auto-analyzes
        /// with the default; a caller supplying a context sets it and re-runs AnalyzeChord,
        /// exactly as ForceEnharmonicThirds is handled.
        /// </summary>
        public HarmonicIdiomContext IdiomContext = HarmonicIdiomContext.Default;

        public ChordPitch[,] RectifiedChords;
        public RChordMetaData[] RectifiedChordMetaData;
        public int RectifiedChordIdx_Harmonics = -1;
        public int RectifiedChordIdx_Stckd3rds = -1;
        public int RectifiedChordIdx = -1; // Seledted root chord

        /// <summary>Ruling D164 (2026-08-13): the rectified ROW of the SELECTED root —
        /// the row whose bottom tone carries <see cref="ChordRootIdx"/>'s pitch class.
        /// ChordRootIdx indexes Notes[] (the FULL list, octave doublings included);
        /// the rectified grid holds one ROW PER PITCH CLASS. The two spaces coincide
        /// until a chord doubles a pitch class at the octave, so every consumer that
        /// displays "the selected root's arrangement" — the root-position displays,
        /// the root-strength readout, <see cref="ChordRootPositionString"/> — must key
        /// on THIS, never on ChordRootIdx used as a row number and never on
        /// <see cref="RectifiedChordIdx"/> (the arbitrated NAMING row, which need not
        /// be the selected root's under D101's method preference). -1 when no rows
        /// exist (the octave).</summary>
        public int SelectedRootRowIdx = -1;

        //   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -   -
        public int RootMidiValue
        {
            get
            {
                if (ChordRootIdx >= 0)
                {
                    return MidiNotes[ChordRootIdx];
                }
                else
                {
                    return -1;
                }
            }
        }
        public int RootMidiIdx
        {
            get { return ChordRootIdx; }
        }

        public string RootText
        {
            get
            {
                if (ChordRootIdx >= 0)
                {
                    return Notes[ChordRootIdx].ToString();
                }
                else
                {
                    return "err";
                }
            }
        }
        public string HarmonicRootText
        {
            get
            {
                if (ChordRootIdx >= 0)
                {
                    return Notes[ChordRootSans8veIdxHindemith].m_pitch.ToString();
                }
                else
                {
                    return "err";
                }
            }
        }
        public string Stkd3rdsRootText
        {
            get
            {
                if (ChordRootIdx >= 0)
                {
                    return Notes[RectifiedChordIdx_Stckd3rds].ToString();
                }
                else
                {
                    return "err";
                }
            }
        }

        private int debuggingPassCounter = 0;
        //- - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - - -
        public HarmonicAnalyzer(Note[] notes, Key _key)
        {
            // notes must be in value sorted order with matching accidentals
            AnalyzerKey = _key;
            AnalyzeChord(notes);
        }

        public void AnalyzeChord(Note[] notes)
        {
            Notes = notes;
            Cardinality = notes.Length;
            HarmonicRootsRankings = new double[Cardinality];
            NotesTurbulenceShare = new double[Cardinality];
            Array.Fill(Tritones, new Tuple<int, int>(-1, -1));
            MidiNotes = new int[Cardinality];
            for (int i = 0; i < Cardinality; i++)
            {
                MidiNotes[i] = Notes[i].m_pitch.Midi;
            }
            if (AnalyzerKey == null)
            {
                throw new HarmonicAnalysisException("Chord classification requires a key be specified.");
            }
            if (AnalyzerKey.Type != KeyType.Diatonic)
            {
                throw new HarmonicAnalysisException("In class HarmonicAnalyzer only Diatonic keys are presently implemented.");
            }
            // D24: a unison (every pitch identical) is refused as not-an-interval, and is
            // caught here before the octave-duplicate machinery mistakes it for an
            // enharmonic clash.
            if (MidiNotes.Length > 1 && DistinctPitchCount() == 1)
            {
                throw new HarmonicAnalysisException("A unison is not an interval — enter two different pitches.");
            }
            BuildSans8veList();
            if (PCSCardinality < 1)
            {
                throw new HarmonicAnalysisException("No pitches to analyze.");
            }
            // Ruling D24 (2026-07-26): intervals are analyzed too. Two different pitches of
            // ONE pitch class are the octave — a valid interval (the first overtone), rooted
            // on its lower tone with no tension. A unison or a single note is NOT an
            // interval and is refused.
            if (PCSCardinality == 1)
            {
                if (DistinctPitchCount() >= 2)
                {
                    AnalyzeOctave();
                    return;
                }
                throw new HarmonicAnalysisException("A unison is not an interval — enter two different pitches.");
            }

            Build3rdsStackOnRoots();
            SelectBestStckd3rdsRootIdx();
            RootByHarmonicAnalysis();
            TritoneTotalCount = FindTritones(out TritoneSimpleCount, out TritoneUniqueCount);
            ResolveRootSelections();
            ApplyRootMethodPreference();   // D101: the selected root follows the profile's root method
            ResolveSelectedRootRow();      // D164: the selected root's ROW, for every display consumer

            // D101 second amendment: the order of the sounding notes chooses between the
            // stacked-thirds reading and the Hindemith reading, and the spelling, the code, the
            // name and the added tones below are all read from the chosen root's row.
            _resonanceRootIdx = -1;
            ReadAsItsStackByNoteOrder = false;
            if (NoteOrderChoosesTheReading && !NoteOrderRuleSuspendedOnThisThread && PCSCardinality >= 3
                && SelectedRootMethod != RootMethodPreference.FewestForeignTones && SelectedRootRowIdx >= 0)
            {
                ChooseTheReadingByNoteOrder();
            }

            // D205 (2026-08-20): the identification now governs the SPELLING.
            // Every seated tone above the root takes the letter its chord degree
            // requires, with the accidental equal temperament needs under that
            // letter. The ForceEnharmonicThirds switch has been defaulted ON and
            // threaded through every service path since the port; until now it
            // gated a function nothing in the program ever called.
            if (ForceEnharmonicThirds)
            {
                ForceToneName3rds(RectifiedChordIdx);
            }

            ClassifyDiatonicChord(RectifiedChordIdx);

            // D23: tones the winning stack could not seat are ADDED tones — the name says
            // so, in his 2026-07-26 form: "Minor Seventh + Ab".
            if (RectifiedChordIdx >= 0)
            {
                List<ChordPitch> added = RectifiedChordMetaData[RectifiedChordIdx].unseatedTones;
                if (added != null && added.Count > 0)
                {
                    var nameSb = new StringBuilder(ChordName);
                    foreach (ChordPitch u in added)
                    {
                        nameSb.Append(" + ");
                        nameSb.Append(u.ToneName.ToString());
                        nameSb.Append(MuUtils.AccidentalToCharStr(u.PitchAccidental));
                    }
                    ChordName = nameSb.ToString();
                }
            }

            InferTurbulence(MidiNotesSans8ves);
            InferResonance();
            InferStability(MidiNotesSans8ves);
            InferColor(MidiNotesSans8ves);
            InferTexture(MidiNotesSans8ves);
            InferSpread(MidiNotesSans8ves);

            // D24: a two-pitch-class input is an interval — name it as one (the dictionary
            // of chord codes has no meaningful entry at this cardinality).
            if (PCSCardinality == 2)
            {
                int reduced = ((MidiNotesSans8ves[1] - MidiNotesSans8ves[0]) % 12 + 12) % 12;
                ChordName = ReducedIntervalNames[reduced];
            }
        }

        private static readonly string[] ReducedIntervalNames =
        {
            "Unison", "Minor Second", "Major Second", "Minor Third", "Major Third",
            "Perfect Fourth", "Tritone", "Perfect Fifth", "Minor Sixth", "Major Sixth",
            "Minor Seventh", "Major Seventh",
        };

        private int DistinctPitchCount()
        {
            int count = 0;
            for (int i = 0; i < MidiNotes.Length; i++)
            {
                bool seen = false;
                for (int k = 0; k < i; k++)
                {
                    if (MidiNotes[k] == MidiNotes[i]) { seen = true; break; }
                }
                if (!seen) count++;
            }
            return count;
        }

        /// <summary>
        /// Ruling D24: the octave analysis. Root = the lower tone (per Series 2, the
        /// octave asserts its lower tone — it is the first overtone), turbulence and
        /// resonance both exactly 0 (the octave lies at partials 2/4/8 of its root).
        /// The stacked-thirds machinery is not run — there is nothing to stack.
        /// </summary>
        private void AnalyzeOctave()
        {
            ChordRootIdx = 0;                  // notes arrive sorted ascending — the lower tone
            ChordRootSans8veIdxHindemith = 0;
            ChordName = "Octave";
            ChordCode = "";
            Turbulence = 0;
            Resonance = 0;
        }

        /// <summary>
        /// Ruling D24: Resonance = the summed departure of the chord's non-root pitch
        /// classes from the selected root's overtone series, read from the profile's
        /// resonance table by each tone's reduced interval above the root. Runs after
        /// root resolution. This is the component that separates minor quality from
        /// major, which the pairwise turbulence sum cannot see.
        /// </summary>
        private void InferResonance()
        {
            Resonance = 0;
            if (ChordRootIdx < 0)
            {
                return;
            }
            // D101 second amendment: where the note order gave the chord to its stacked-thirds
            // root, the Resonance still reads the Hindemith root, so no tension value changes.
            int rootMidi = MidiNotes[_resonanceRootIdx >= 0 ? _resonanceRootIdx : ChordRootIdx];
            for (int i = 0; i < MidiNotesSans8ves.Length; i++)
            {
                int reduced = ((MidiNotesSans8ves[i] - rootMidi) % 12 + 12) % 12;
                if (reduced != 0)
                {
                    Resonance += Intervals.GetRootResonance(reduced);
                }
            }
        }

        /// <summary>The Hindemith root's index in MidiNotes, kept for the Resonance when the
        /// note-order rule moved the selected root to the stacked-thirds root; -1 otherwise.</summary>
        private int _resonanceRootIdx = -1;

        /// <summary>True when the note-order rule read this chord as its stacked-thirds stack
        /// although the Hindemith method names another root.</summary>
        public bool ReadAsItsStackByNoteOrder;

        /// <summary>D101 second amendment. Under the Hindemith method: where the Hindemith root
        /// is not the stacked-thirds root and the sounding note names come in the stack's own
        /// order, the selected root becomes the stacked-thirds root. Under either method the
        /// naming row then becomes the selected root's row.</summary>
        private void ChooseTheReadingByNoteOrder()
        {
            ReadAsItsStackByNoteOrder = false;
            int stackRow = RectifiedChordIdx_Stckd3rds;
            if (SelectedRootMethod == RootMethodPreference.Hindemith
                && stackRow >= 0 && stackRow < PCSCardinality && stackRow != SelectedRootRowIdx
                && SoundsInStackOrder(stackRow))
            {
                _resonanceRootIdx = ChordRootIdx;
                ChordRootIdx = RectifiedChords[stackRow, 0].m_MidiNotes_Idx;
                ActiveAnalyticAlgorithm = HarmonicAnalysisAlgorithm.Stacked3rds;
                SelectedRootRowIdx = stackRow;
                ReadAsItsStackByNoteOrder = true;
            }
            RectifiedChordIdx = SelectedRootRowIdx;
        }

        /// <summary>His three readings of 2026-12-22, all confirmed: the spacing does not
        /// matter (B2 D4 F4 A5 is the order B, D, F, A); a note name sounding in several octaves
        /// counts once, at its lowest sounding place; a degree the chord lacks does not break
        /// the order (B, F, A). The session's choice: a tone the stack cannot seat (an added
        /// tone) is left out of the comparison.</summary>
        private bool SoundsInStackOrder(int row)
        {
            var added = new HashSet<int>();
            foreach (ChordPitch u in RectifiedChordMetaData[row].unseatedTones)
                added.Add(((u.Midi % 12) + 12) % 12);

            // The stack's own order: the row's sounding tones by degree. One correction to the
            // row: it seats a tone a minor sixth above the root in the FIFTH's place (E, C, D:
            // the C). That tone is the stack's augmented fifth only in an augmented chord, with
            // the major third sounding; otherwise it is the thirteenth and comes after the
            // other degrees (E, D, C), which is what makes E, C, D no stack on E (his finding
            // on check 263: "That should be a ninth chord").
            int top = RectifiedChordMetaData[row].top;
            int rootPc = ((RectifiedChords[row, 0].Midi % 12) + 12) % 12;
            ChordPitch third = top >= THIRD ? RectifiedChords[row, THIRD] : null;
            bool majorThirdSounds = third != null && third.ToneName != ToneName.X && !third.m_isInterpolated
                && (((third.Midi % 12) - rootPc) % 12 + 12) % 12 == 4;
            var byDegree = new List<(double Degree, int Pc)>();
            for (int slot = 0; slot <= top; slot++)
            {
                ChordPitch cP = RectifiedChords[row, slot];
                if (cP == null || cP.ToneName == ToneName.X || cP.m_isInterpolated) continue;
                int pc = ((cP.Midi % 12) + 12) % 12;
                bool sixthInTheFifthsPlace = slot == FIFTH && ((pc - rootPc) % 12 + 12) % 12 == 8 && !majorThirdSounds;
                byDegree.Add((sixthInTheFifthsPlace ? THIRTEENTH - 0.5 : slot, pc));
            }
            byDegree.Sort((a, b) => a.Degree.CompareTo(b.Degree));
            var stack = new List<int>();
            foreach (var (_, pc) in byDegree) stack.Add(pc);

            int[] ascending = (int[])MidiNotes.Clone();
            Array.Sort(ascending);
            var sounding = new List<int>();
            foreach (int m in ascending)
            {
                int pc = ((m % 12) + 12) % 12;
                if (!added.Contains(pc) && !sounding.Contains(pc)) sounding.Add(pc);
            }
            return sounding.SequenceEqual(stack);
        }

        private void Build3rdsStackOnRoots()
        {
            // interval to previous is being set when it should remain .undefined
            InitilaizeRectifiedChords();
            for (int idx = 0; idx < PCSCardinality; idx++)
            {
                RectifiedChords[idx, 0].CopyFrom(Notes[Sans8vesIdxToNoteIdx[idx]].m_pitch);
                SetRectifiedChordSourceNotes(idx, AnalyzerKey);
                CompleteChordBuiltOnIdx(idx, AnalyzerKey);

            }
            CalculateRectifiedChordIntervals();
            LogNonChordTones();
        }

        private void LogNonChordTones()
        {
            ChordPitch[,] rC = RectifiedChords;

            for (int idx = 0; idx < PCSCardinality; idx++)
            {
                for (int j = 1; j < PCSCardinality; j++)
                {
                    // A slot can sit empty below PCSCardinality when rectification dropped a
                    // note (two source notes competing for one chord-degree slot, e.g. B and
                    // Bb over one root) - that row's stack is shorter than the PCS count. An
                    // absent tone is not a non-chord tone; nothing to log.
                    if (rC[idx, j].ToneName == ToneName.X)
                    {
                        continue;
                    }
                    if (Intervals.KindOfInterval(rC[idx, j].m_rectifiedIntervalToPrevious) != IntervalKind.Third)
                    {
                        RectifiedChordMetaData[idx].nonChordTones.Add(rC[idx, j]);
                    }
                }
            }
        }
        private void SelectBestStckd3rdsRootIdx()
        {
            // D201 (2026-08-19, his rule): tones that can be built above the
            // root as stack members are always treated as such, and when two
            // candidate roots both accommodate every tone, the more COMPACT
            // stack wins. Concretely, a row QUALIFIES when it seats every
            // SOURCE tone in a chord-degree slot (nothing unseated) AND its
            // third and fifth are REAL SOUNDING tones at unaltered-degree
            // intervals (the fifth may be perfect, diminished or augmented —
            // the triad qualities — but never a slot holding a respelled
            // sixth; an INTERPOLATED third or fifth disqualifies, which is
            // what roots G–B–D–C on G, whose triad sounds, and not on C,
            // whose third is synthetic). Among qualified rows: lowest top
            // (a seventh chord beats the same tones read as triad-plus-
            // thirteenth), then root strength. With no qualifying row
            // (dyads, suspended/quartal/collision sets) the pre-D201 rule
            // stands exactly: minimum top, then root strength.
            InferRootStrengths();

            int best = -1;
            bool bestQualified = false;
            int bestTop = int.MaxValue;
            double bestStrength = -1;
            for (int i = 0; i < PCSCardinality; i++)
            {
                int seatedReal = 0;
                for (int s = 0; s < MAX_CHORD_PCS_TONES_COUNT; s++)
                {
                    var cp = RectifiedChords[i, s];
                    if (cp != null && cp.ToneName != ToneName.X && !cp.m_isInterpolated)
                    {
                        seatedReal++;
                    }
                }
                var third = RectifiedChords[i, THIRD];
                var fifth = RectifiedChords[i, FIFTH];
                bool qualified = seatedReal == PCSCardinality
                    && (RectifiedChordMetaData[i].unseatedTones == null
                        || RectifiedChordMetaData[i].unseatedTones.Count == 0)
                    && third != null && third.ToneName != ToneName.X && !third.m_isInterpolated
                    && third.m_rectifiedIntervalToRoot
                        is Interval.MinorThird or Interval.MajorThird
                        or Interval.MinorTenth or Interval.MajorTenth
                    && fifth != null && fifth.ToneName != ToneName.X && !fifth.m_isInterpolated
                    && fifth.m_rectifiedIntervalToRoot
                        is Interval.Fifth or Interval.Tritone or Interval.AugmentedFifth;

                int top = RectifiedChordMetaData[i].top;
                double strength = RectifiedChordMetaData[i].rootStrength;
                bool better = qualified != bestQualified
                    ? qualified
                    : top < bestTop || (top == bestTop && strength > bestStrength);
                if (better)
                {
                    best = i;
                    bestQualified = qualified;
                    bestTop = top;
                    bestStrength = strength;
                }
            }
            RectifiedChordIdx_Stckd3rds = best;
        }

        // ISS-240: root strength of a leading-tone root confirmed by the tritone's
        // resolution — full, and partial (his "reduced strength"). Starting values.
        public const double FullResolutionRootStrength = 0.8;
        public const double PartialResolutionRootStrength = 0.5;

        /// <summary>The tritone resolution applied by <see cref="ApplyTonalResolution"/>;
        /// <see cref="TritoneResolutionResult.NoTritone"/> until a caller supplies one.</summary>
        public TritoneResolutionResult Resolution = TritoneResolutionResult.NoTritone;

        /// <summary>
        /// ISS-240, tonal mode (his rulings 2026-10-14): a caller that knows the NEXT
        /// sonority classifies the tritone's move (<see cref="TritoneResolution"/>) and hands
        /// the result here. When the resolution names a leading tone and every pitch class
        /// of the chord belongs to the diminished seventh or half-diminished seventh built on
        /// it, the leading tone becomes the selected root, the name is re-read from its row,
        /// and the root strength is the full or partial resolution's. Anything else — non-
        /// tonal mode, no leading tone, a chord with a better anchor (the dominant seventh
        /// keeps its Hindemith root) — leaves the analysis as it was. Returns true when the
        /// root changed.
        /// </summary>
        public bool ApplyTonalResolution(TritoneResolutionResult resolution)
        {
            Resolution = resolution;
            if (SelectedHindemithContext != HindemithContext.Tonal) return false;
            int lt = resolution.LeadingTonePc;
            if (lt < 0 || RectifiedChords == null || PCSCardinality < 2) return false;

            bool inDim7 = true, inHalfDim7 = true;
            foreach (int m in MidiNotesSans8ves)
            {
                int above = (((m % 12) - lt) % 12 + 12) % 12;
                if (above is not (0 or 3 or 6 or 9)) inDim7 = false;
                if (above is not (0 or 3 or 6 or 10)) inHalfDim7 = false;
            }
            if (!inDim7 && !inHalfDim7) return false;

            int row = -1;
            for (int i = 0; i < PCSCardinality; i++)
            {
                if (RectifiedChords[i, 0].Midi % 12 == lt) { row = i; break; }
            }
            if (row < 0) return false;

            RectifiedChordIdx = row;
            ChordRootIdx = RectifiedChords[row, 0].m_MidiNotes_Idx;
            SelectedRootRowIdx = row;
            _resonanceRootIdx = -1;   // the Resonance below reads the leading tone
            if (PCSCardinality >= 3)
            {
                if (ForceEnharmonicThirds) ForceToneName3rds(row);
                ClassifyDiatonicChord(row);
            }
            RectifiedChordMetaData[row].rootStrength = resolution.Kind == TritoneResolutionKind.Full
                ? FullResolutionRootStrength
                : PartialResolutionRootStrength;
            // Resonance is read against the selected root (D24), so the new root re-reads
            // it and the total tension follows (2026-10-17: it had kept the old root's).
            InferResonance();
            return true;
        }

        // Raw root-strength maxima (ISS-227): the bare fifth among dyads, the major triad
        // among chords.
        private const double DyadMaxRawRootStrength = 10.0;
        private const double ChordMaxRawRootStrength = 25.0;
        private const double IndeterminateRootFactor = 0.2;

        /// <summary>True when the pitch classes split the octave into equal steps, three
        /// or more of them: the augmented triad (steps of 4) and the diminished seventh
        /// (steps of 3) — Hindemith's chords without a definite root.</summary>
        private static bool DividesOctaveEqually(int[] notes)
        {
            // The distinct pitch classes as a 12-bit mask, read in rising order
            // (2026-11-06: a sorted set per call made a node per class; the mask
            // makes nothing and answers the same).
            int mask = 0;
            foreach (int n in notes) mask |= 1 << (((n % 12) + 12) % 12);
            int count = System.Numerics.BitOperations.PopCount((uint)mask);
            if (count < 3 || 12 % count != 0) return false;
            int step = 12 / count;
            int prev = -1;
            for (int pc = 0; pc < 12; pc++)
            {
                if ((mask & (1 << pc)) == 0) continue;
                if (prev >= 0 && pc - prev != step) return false;
                prev = pc;
            }
            return true;
        }

        private void InferRootStrengths()
        {
            /// <summary>
            /// Root strength is used to select the best root when there are multiple candidates
            /// of equal lowest tone count in their rectified chord. It is also a component of root
            /// stability and NOT to be confused with it
            /// </summary>

            Interval interval;
            int             idx;
            int             nonChordToneCount;
            double          strength;
            ChordPitch      cP;
            ChordPitch[,]   RC = RectifiedChords;

            for (idx = 0; idx < PCSCardinality; idx++)
            {
                strength = 1.0;
                nonChordToneCount = 0;
                for (int chordDegree = 0; chordDegree <= RectifiedChordMetaData[idx].top; chordDegree++)
                {
                    cP = RC[idx, chordDegree];
                    if (!cP.m_isInterpolated)
                    {
                        interval = cP.m_rectifiedIntervalToRoot;

                        switch (chordDegree) // ???? Replace this switch with an array
                        {
                            case ROOT:
                                break;
                            case THIRD:
                                if (!cP.m_isInterpolated)
                                {
                                    strength *= ((double)interval + 2); // stability == 5 || stability == 6
                                }
                                break;
                            case FIFTH:
                                if (!cP.m_isInterpolated)
                                {
                                    if (interval == Interval.Fifth)
                                    {
                                        strength *= 3; // stability == 3, stability == 15, || stability == 18
                                        strength += 7; // 10 if no 3rd, 22 for minor triad, 25 major triad    25 == MAXIMUM here
                                    }
                                    else if (interval == Interval.Tritone)
                                    {
                                        if (!RC[idx, THIRD].m_isInterpolated
                                            && RC[idx, THIRD].m_rectifiedIntervalToRoot == Interval.MinorThird)
                                        {
                                            strength *= .80; // stability == 4.5, stability == 6.25, || stability == 18
                                        }
                                        else
                                        {
                                            strength *= .5;
                                        }
                                    }
                                }
                                break;
                            case SEVENTH:
                                if (!cP.m_isInterpolated)
                                {
                                    strength *= .9;
                                }
                                break;
                            case NINTH:
                                if (!cP.m_isInterpolated)
                                {
                                    strength *= .85;
                                }
                                break;
                            case ELEVENTH:
                                if (!cP.m_isInterpolated)
                                {
                                    strength *= .80;
                                }
                                break;
                            case THIRTEENTH:
                                if (!cP.m_isInterpolated)
                                {
                                    strength *= .80;
                                }
                                break;
                            default:
                                break;
                        }
                    }
                }
                // ISS-227 (his ruling 2026-10-14, option 2): the raw score is divided by the
                // most the sonority could show. A dyad is on its own scale, the bare fifth
                // (raw 10) at the top; anything else is on the chord scale, the major triad
                // (raw 25) at the top. Replaces 1 / (1 - (25 - raw)), a hyperbola with a pole
                // at raw 24 that crushed every dyad to under 0.1 and was not order-preserving.
                // Every candidate root of one sonority shares the divisor, so the tie-break
                // in RootByStackingThirds keeps the raw score's order.
                strength /= PCSCardinality == 2 ? DyadMaxRawRootStrength : ChordMaxRawRootStrength;
                // Hindemith's indeterminate chords (his ruling 2026-10-14): the octave split
                // into equal steps — the augmented triad, the diminished seventh — privileges
                // no tone as root, so the strength is kept near, but not at, zero. Every
                // candidate row of such a chord takes the same factor; the tie-break is
                // untouched.
                if (DividesOctaveEqually(MidiNotesSans8ves))
                {
                    strength *= IndeterminateRootFactor;
                }
                double nctX = (double)RectifiedChordMetaData[idx].nonChordTones.Count / (double)PCSCardinality;
                strength *= 1 - nctX;
                RectifiedChordMetaData[idx].rootStrength = strength;
            }
        }

        /// <summary>
        /// Hindemith's root rule (The Craft of Musical Composition, Book I; ISS-239, his
        /// order 2026-10-14): of every interval the sounding notes form — as voiced, a
        /// compound interval reduced to its simple size — find the BEST by the ranking table
        /// (fifth, fourth, major third, minor sixth, minor third, major sixth, major second,
        /// minor seventh, minor second, major seventh; the tritone has no root). The chord's
        /// root is that interval's root: the LOWER tone of a fifth, third or seventh, the
        /// UPPER tone of a fourth, sixth or second. If the best interval occurs more than
        /// once, the LOWEST one decides. A sonority of tritones alone falls back to the
        /// lower tone of the lowest tritone.
        /// Replaces a pitch-class scheme that credited each interval AND its inversion to
        /// the two tones: it gave a second's or seventh's root to the wrong tone, and a
        /// fourth's root the fifth's rank, so the voicing no longer decided.
        /// </summary>
        private void RootByHarmonicAnalysis() // must be called after RootByStackingThirds()
        {
            PCSCardinality = MidiNotesSans8ves.Length;
            Array.Fill(HarmonicRootsRankings, int.MaxValue);

            double bestRank = int.MaxValue;
            int bestRootIdx = -1;
            for (int i = 0; i < MidiNotes.Length; i++)          // notes ascending: the
            {                                                   // first best found is
                for (int k = i + 1; k < MidiNotes.Length; k++)  // the lowest
                {
                    int size = (MidiNotes[k] - MidiNotes[i]) % 12;
                    if (size == 0) continue;                    // unison or octave
                    double rank = Intervals.GetIntervalRank(size);
                    int rootIdx = HindemithRootIsUpper[size] ? k : i;
                    if (rank < HarmonicRootsRankings[rootIdx])
                    {
                        HarmonicRootsRankings[rootIdx] = rank;
                    }
                    if (rank < bestRank)
                    {
                        bestRank = rank;
                        bestRootIdx = rootIdx;
                    }
                }
            }
            // A tone that roots no interval reads the worst rank the table holds, so the
            // per-note readout stays finite.
            double worst = 0;
            for (int s = 1; s < 12; s++) worst = Math.Max(worst, Intervals.GetIntervalRank(s));
            for (int i = 0; i < HarmonicRootsRankings.Length; i++)
            {
                if (HarmonicRootsRankings[i] == int.MaxValue) HarmonicRootsRankings[i] = worst;
            }

            ChordRootRankHindemith = bestRank;
            ChordRootSans8veIdxHindemith = bestRootIdx;
            if (bestRootIdx < 0) return;
            int targetMidiPCS = Notes[bestRootIdx].m_pitch.Midi % 12;
            for (int i = 0; i < PCSCardinality; i++)
            {
                if (RectifiedChords[i, 0].Midi % 12 == targetMidiPCS)
                {
                    RectifiedChordIdx_Harmonics = i;
                    return;
                }
            }
        }

        /// <summary>Which tone of a simple interval (by half steps above the lower tone)
        /// Hindemith names its root: the upper for the fourth, the sixths and the seconds;
        /// the lower for the fifth, the thirds and the sevenths (and, as a fallback, the
        /// tritone, which has none).</summary>
        private static readonly bool[] HindemithRootIsUpper =
        {
            false,  // 0  unison
            true,   // 1  minor second
            true,   // 2  major second
            false,  // 3  minor third
            false,  // 4  major third
            true,   // 5  perfect fourth
            false,  // 6  tritone (no root; lower tone as fallback)
            false,  // 7  perfect fifth
            true,   // 8  minor sixth
            true,   // 9  major sixth
            false,  // 10 minor seventh
            false,  // 11 major seventh
        };

        private void SetRectifiedChordSourceNotes(int idx, Key key)
        {
            Interval interval;
            int root = RectifiedChords[idx, 0].Midi;
            int midi;
            int prevMidi = root;
            ChordPitch cp2;
            ChordPitch[,] RC = RectifiedChords;
            // D23 (2026-07-26): a tone arriving at an occupied chord-degree slot is a
            // CONTENTION, collected here and resolved by letter after every tone has been
            // offered a seat — never an overwrite, never a silent drop.
            var contested = new List<(int slot, int midi, int noteIdx, Interval interval)>();
            SetChordPitch(ref RectifiedChords[idx, (int)DCD.Root], root, idx, Interval.Unisone);

            for (int j = 0; j < PCSCardinality; j++)
            {
                midi = MidiNotesSans8ves[j];

                interval = MuUtils.GetSimplifiedIntervalAbove(root, midi, out int midiAdjustment);
                midi += midiAdjustment;
                if (interval >= Interval.Unisone)
                {
                    switch (interval)
                    {
                        case Interval.Unisone:
                            break;
                        case Interval.MinorSecond:
                            interval += 12;
                            midi += 12;
                            SetChordPitch(ref RC[idx, (int)DCD.Ninth], midi, j, interval);
                            break;
                        case Interval.MajorSecond:
                            interval += 12;
                            midi += 12;
                            SetChordPitch(ref RC[idx, (int)DCD.Ninth], midi, j, interval);
                            break;
                        case Interval.MinorThird:
                            if (RC[idx, THIRD].ToneName != ToneName.X)
                            {
                                contested.Add((THIRD, midi, j, interval)); // D23
                            }
                            else
                            {
                                SetChordPitch(ref RC[idx, THIRD], midi, j, interval);
                            }
                            break;
                        case Interval.MajorThird:
                            if (RC[idx, FIFTH].m_rectifiedIntervalToRoot == Interval.Tritone)
                            {
                                MoveChordPitch(FIFTH, ELEVENTH, 12);
                            }
                            if (RC[idx, THIRD].ToneName == ToneName.X)
                            {
                                SetChordPitch(ref RC[idx, (int)DCD.Third], midi, j, interval);
                            }
                            else
                            {
                                contested.Add((THIRD, midi, j, interval)); // D23
                            }
                            break;
                        case Interval.Fourth:
                            interval += 12;
                            midi += 12;
                            SetChordPitch(ref RC[idx, (int)DCD.Eleventh], midi, j, interval);
                            break;
                        case Interval.Tritone:
                            if (RC[idx, (int)DCD.Fifth].ToneName == ToneName.X)
                            {
                                SetChordPitch(ref RC[idx, (int)DCD.Fifth], midi, j, interval);
                                break;
                            }
                            else
                            {
                                if (SelectedAnalyticBias == PreferedAnalysis.Triadic)
                                {
                                    interval += 12;
                                    midi += 12;
                                    SetChordPitch(ref RC[idx, (int)DCD.Eleventh], midi, j, interval);
                                }
                                else
                                {
                                    cp2 = new ChordPitch();
                                    SetChordPitch(ref cp2, midi, j, interval);
                                    RectifiedChordMetaData[j].nonChordTones.Add(cp2); // Count the non chord tone
                                }
                                break;
                            }
                        case Interval.Fifth:
                            if (RC[idx, (int)DCD.Fifth].m_rectifiedIntervalToRoot == Interval.Tritone)
                            {
                                MoveChordPitch((int)DCD.Fifth, (int)DCD.Eleventh, 12); // shift it up an octave
                            }
                            else if (RC[idx, (int)DCD.Fifth].m_rectifiedIntervalToRoot == Interval.AugmentedFifth)
                            {
                                SetChordPitch(ref RC[idx, (int)DCD.Thirteenth], midi, j, interval);
                            }
                            else if (RC[idx, (int)DCD.Fifth].ToneName == ToneName.X)
                            {
                                SetChordPitch(ref RC[idx, (int)DCD.Fifth], midi, j, interval);
                            }
                            else
                            {
                                HarmonyDebug.Fail("SetRectifiedChordSourceNotes Fifth: unexpected occupied fifth slot");
                            }
                            break;
                        case Interval.MinorSixth:
                            if (RC[idx, (int)DCD.Fifth].ToneName == ToneName.X)
                            {
                                interval = Interval.AugmentedFifth;
                                SetChordPitch(ref RC[idx, (int)DCD.Fifth], midi, j, interval);
                            }
                            else
                            {
                                midi += 12;
                                interval += 12;
                                HarmonyDebug.Assert(interval <= Interval.MajorThirteenth);
                                SetChordPitch(ref RC[idx, (int)DCD.Thirteenth], midi, j, interval);
                            }
                            break;
                        case Interval.MajorSixth:
                            // D201 (2026-08-19, his rule): a sixth over the root is
                            // never a stack member — a chord tone above the root is
                            // a third-stack degree or nothing, so the major sixth
                            // seats as a THIRTEENTH, always. Its former seat in the
                            // empty SEVENTH slot is what let the added-sixth row of
                            // a plain minor seventh chord (A–C–E–G read from C)
                            // outrank the true seventh-chord row and name "?".
                            midi += 12;
                            interval += 12;
                            SetChordPitch(ref RC[idx, (int)DCD.Thirteenth], midi, j, interval);
                            break;
                        case Interval.MinorSeventh:
                        case Interval.MajorSeventh:
                            if (RC[idx, SEVENTH].ToneName == ToneName.X)
                            {
                                SetChordPitch(ref RC[idx, SEVENTH], midi, j, interval);
                            }
                            else if (RC[idx, SEVENTH].m_rectifiedIntervalToRoot == Interval.MajorSixth)
                            {
                                MoveChordPitch(SEVENTH, THIRTEENTH, 12);
                                SetChordPitch(ref RC[idx, SEVENTH], midi, j, interval);
                                break;
                            }
                            else
                            {
                                contested.Add((SEVENTH, midi, j, interval)); // D23
                            }

                            break;
                        case Interval.Octave_1:
                            HarmonyDebug.Fail("SetRectifiedChordSourceNotes Octave_1: should never happen"); // should never happen
                            SetChordPitch(ref RC[idx, (int)DCD.Root], midi, j, interval);
                            break;
                        case Interval.MinorNinth:
                        case Interval.MajorNinth:
                            SetChordPitch(ref RC[idx, (int)DCD.Ninth], midi, j, interval);
                            break;
                        case Interval.MinorTenth:
                        case Interval.MajorTenth:
                            SetChordPitch(ref RC[idx, (int)DCD.Third], midi, j, interval);
                            break;
                        case Interval.Eleventh:
                            SetChordPitch(ref RC[idx, (int)DCD.Eleventh], midi, j, interval);
                            break;
                        case Interval.CompondTritone:
                            HarmonyDebug.Fail("SetRectifiedChordSourceNotes CompondTritone: follow this code now.");
                            if (RC[idx, (int)DCD.Fifth].m_rectifiedIntervalToPrevious == Interval.Fifth)
                            {
                                if (RC[idx, (int)DCD.Eleventh].m_rectifiedIntervalToPrevious == Interval.undefined)
                                {
                                    RC[idx, (int)DCD.Eleventh].m_rectifiedIntervalToPrevious = interval;
                                }
                            }
                            else if (RC[idx, (int)DCD.Third].m_rectifiedIntervalToPrevious == Interval.MajorThird)
                            {
                                if (RC[idx, (int)DCD.Eleventh].m_rectifiedIntervalToPrevious == Interval.undefined)
                                {
                                    RC[idx, (int)DCD.Eleventh].m_rectifiedIntervalToPrevious = interval;
                                }
                                else
                                {
                                    HarmonyDebug.Fail("SetRectifiedChordSourceNotes CompondTritone: unexpected state (major third branch)");
                                }
                            }
                            else if (RC[idx, (int)DCD.Third].m_rectifiedIntervalToPrevious == Interval.MinorThird)
                            {
                                if (RC[idx, (int)DCD.Eleventh].m_rectifiedIntervalToPrevious == Interval.undefined)
                                {
                                    RC[idx, (int)DCD.Fifth].m_rectifiedIntervalToPrevious = interval;
                                }
                                else
                                {
                                    HarmonyDebug.Fail("SetRectifiedChordSourceNotes CompondTritone: unexpected state (minor third branch)");
                                }
                            }
                            break;
                        case Interval.PerfectTwelfth:
                            SetChordPitch(ref RC[idx, (int)DCD.Fifth], midi, j, interval);
                            break;
                        case Interval.MinorThirteenth:
                        case Interval.MajorThirteenth:
                            SetChordPitch(ref RC[idx, (int)DCD.Thirteenth], midi, j, interval);
                            break;
                        default:
                            break;
                    }
                }
            }
            ResolveSlotContentions();
            // ISS-238 (his order 2026-10-14), the one exception to D201's "a major sixth
            // seats as a thirteenth, always": over a sounding minor third and diminished
            // fifth, the tone nine half steps up is the DIMINISHED SEVENTH, so it takes
            // the empty seventh slot. Without this every diminished seventh chord read
            // "Minor Thirteenth" with a synthetic seventh, ninth and eleventh under it.
            // The third may be absent (bar 7's E Bb Db read from E): the tritone and the
            // ninth-half-step tone alone already spell the diminished seventh.
            if ((RC[idx, THIRD].ToneName == ToneName.X
                    || RC[idx, THIRD].m_rectifiedIntervalToRoot == Interval.MinorThird)
                && RC[idx, FIFTH].ToneName != ToneName.X
                && RC[idx, FIFTH].m_rectifiedIntervalToRoot == Interval.Tritone
                && RC[idx, SEVENTH].ToneName == ToneName.X
                && RC[idx, THIRTEENTH].ToneName != ToneName.X
                && RC[idx, THIRTEENTH].m_rectifiedIntervalToRoot == Interval.MajorThirteenth)
            {
                MoveChordPitch(THIRTEENTH, SEVENTH, -12);
                RC[idx, SEVENTH].m_rectifiedIntervalToRoot = Interval.MajorSixth;
            }
            for (int i = MAX_CHORD_PCS_TONES_COUNT - 1; i >= 0; i--)
            {
                if (RectifiedChords[idx, i] != null && RectifiedChords[idx, i].m_name != ToneName.X)
                {
                    RectifiedChordMetaData[idx].top = i;
                    break;
                }
            }
            return;
            //- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _

            // Ruling D23 (2026-07-26): resolve slot contentions by LETTER. A stack of
            // thirds on a root occupies every second letter from the root's letter, so
            // slot k's proper letter is rootLetter + 2k (mod 7 through C D E F G A B).
            // A contender sharing the OCCUPANT's letter is a true tie, decided by the
            // less turbulent complete arrangement (stack + the loser placed compactly
            // above the top); a contender carrying the slot's proper letter displaces an
            // improper occupant; any other contender is unseated. Unseated tones keep
            // their key spelling (his spelling ruling: "the composer intends it") and
            // become the row's added tones — they never enter top, nonChordTones, or the
            // root-strength contest, so root selection is unchanged by this resolution.
            void ResolveSlotContentions()
            {
                foreach (var c in contested)
                {
                    ChordPitch occupant = RectifiedChords[idx, c.slot];
                    ToneName rootLetter = RectifiedChords[idx, 0].ToneName;
                    var properLetter = (ToneName)(((int)rootLetter + 2 * c.slot) % 7);
                    ToneName contenderLetter = Notes[Sans8vesIdxToNoteIdx[c.noteIdx]].m_pitch.ToneName;

                    bool seatContender;
                    if (contenderLetter == occupant.ToneName)
                    {
                        seatContender = ContenderSeatingIsCalmer(c, occupant);
                    }
                    else if (contenderLetter == properLetter && occupant.ToneName != properLetter)
                    {
                        seatContender = true;
                    }
                    else
                    {
                        seatContender = false;
                    }

                    if (seatContender)
                    {
                        var displaced = new ChordPitch();
                        occupant.CopyTo(displaced);
                        RectifiedChordMetaData[idx].unseatedTones.Add(displaced);
                        occupant.Clear();
                        SetChordPitch(ref RectifiedChords[idx, c.slot], c.midi, c.noteIdx, c.interval);
                    }
                    else
                    {
                        var cp = new ChordPitch();
                        Notes[Sans8vesIdxToNoteIdx[c.noteIdx]].m_pitch.CopyTo(cp);
                        cp.Midi = c.midi;
                        cp.m_MidiNotes_Idx = Sans8vesIdxToNoteIdx[c.noteIdx];
                        cp.m_rectifiedIntervalToRoot = c.interval;
                        RectifiedChordMetaData[idx].unseatedTones.Add(cp);
                    }
                }
            }

            // The D23 tie-break: compare the complete arrangements (seated stack with one
            // or the other tie member in the slot, every unseated tone placed compactly
            // above the top). Strictly less turbulent wins; a tie keeps the occupant.
            bool ContenderSeatingIsCalmer((int slot, int midi, int noteIdx, Interval interval) c, ChordPitch occupant)
            {
                double occupantKept = ArrangementTurbulence(c.slot, occupant.Midi, c.midi % 12);
                double contenderSeated = ArrangementTurbulence(c.slot, c.midi, occupant.Midi % 12);
                return contenderSeated < occupantKept;
            }

            double ArrangementTurbulence(int slot, int slotMidi, int loserPitchClass)
            {
                var tones = new List<int>();
                for (int s = 0; s < MAX_CHORD_PCS_TONES_COUNT; s++)
                {
                    ChordPitch cp = RectifiedChords[idx, s];
                    if (cp == null || cp.ToneName == ToneName.X)
                    {
                        continue;
                    }
                    tones.Add(s == slot ? slotMidi : cp.Midi);
                }
                foreach (ChordPitch u in RectifiedChordMetaData[idx].unseatedTones)
                {
                    tones.Add(CompactAbove(tones, u.Midi % 12));
                }
                tones.Add(CompactAbove(tones, loserPitchClass));

                double turb = 0;
                for (int i = 0; i < tones.Count - 1; i++)
                {
                    for (int k = i + 1; k < tones.Count; k++)
                    {
                        turb += Intervals.IntervalTurbulence(tones[i], tones[k]);
                    }
                }
                return turb;
            }

            // The smallest pitch of the given class strictly above every tone placed so far.
            int CompactAbove(List<int> tones, int pitchClass)
            {
                int max = 0;
                foreach (int t in tones)
                {
                    if (t > max) max = t;
                }
                int place = max + 1;
                place += ((pitchClass - place) % 12 + 12) % 12;
                return place;
            }
            //- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _

            void SetChordPitch(ref ChordPitch cP, int midi, int noteIdx, Interval intervalToRoot)
            {
                if (cP == null)
                {
                    cP = new ChordPitch();
                }
                else if (cP.ToneName != ToneName.X && intervalToRoot != Interval.Unisone)
                {
                    // D23: an occupied slot is a contention (the target is one of the
                    // row's slot cells — find which). Never overwrite.
                    for (int s = 0; s < MAX_CHORD_PCS_TONES_COUNT; s++)
                    {
                        if (ReferenceEquals(cP, RectifiedChords[idx, s]))
                        {
                            contested.Add((s, midi, noteIdx, intervalToRoot));
                            return;
                        }
                    }
                    HarmonyDebug.Fail("SetChordPitch: target chord-degree slot already occupied");
                }
                // noteIdx is a SANS-OCTAVE index (every caller passes a row index or a
                // MidiNotesSans8ves position) — map it before touching Notes[], exactly
                // as lines 498/1017/1044 do. Unmapped, the two spaces coincide until a
                // chord doubles a pitch class at the octave; then the seated tone copied
                // the WRONG note's letter and accidental (found 2026-08-13 by the user's
                // A4 B4 A5 Db6 report: the Db seated with the letter A, midi 73).
                Notes[Sans8vesIdxToNoteIdx[noteIdx]].m_pitch.CopyTo(cP);
                cP.Midi = midi;
                HarmonyDebug.Assert(noteIdx != -1);
                cP.m_MidiNotes_Idx = Sans8vesIdxToNoteIdx[noteIdx];
                HarmonyDebug.Assert(cP.m_MidiNotes_Idx >= 0);
                cP.m_rectifiedIntervalToRoot = intervalToRoot;
                // this value of itp will be recalculated when "missing" chord notes are interpolated
                cP.m_scaleDegree = key.m_keyChromaticTable_12[cP.Midi % 12].m_scaleDegree;
                prevMidi = midi;
            }
            //-  _  -  _  -  _  -  _  -  _  -  _  -  _  -  _  -  _  -  _  -  _  -  _  -  _  -  _

            void MoveChordPitch(int fromIdx, int toIdx, int midiOffset)
            {
                RectifiedChords[idx, fromIdx].CopyTo(RectifiedChords[idx, toIdx]);
                RectifiedChords[idx, toIdx].Midi += midiOffset;
                RectifiedChords[idx, fromIdx].Clear();
            }
            //- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _- _ - _
        }

        private void CompleteChordBuiltOnIdx(int idx, Key key)
        {
            ScaleDegree sdSynthetic = ScaleDegree.undefined;
            ToneName tnSynthetic;

            ChordPitch cP = null;
            ChordPitch prevCP = null;

            Interpolated3rdsCount = 0;
            for (int j = 0; j <= RectifiedChordMetaData[idx].top; j++)
            {
                cP = RectifiedChords[idx, j];
                if (j == 0)
                {
                    cP.m_isInterpolated = false;
                    cP.m_scaleDegree = key.m_midiTable[cP.Midi % 12].m_scaleDegree;
                    cP.m_rectifiedIntervalToPrevious = Interval.undefined;
                    prevCP = cP;
                }
                else if (RectifiedChords[idx, j].ToneName != ToneName.X)
                {
                    prevCP = cP;
                }
                else
                {
                    cP.m_isInterpolated = true;
                    tnSynthetic = Mode.ShiftToneName(key.KeyMode, prevCP.ToneName, 2);
                    sdSynthetic = key.ToneNameToScaleDegree(tnSynthetic);
                    key.m_keyCardinalTable_n[(int)sdSynthetic].CopyTo(cP);

                    cP.m_midi = prevCP.Midi + Key.SemitoneDistanceInKey(prevCP.Midi, cP);
                    cP.m_MidiNotes_Idx = -1; // It's not in the original chord
                    prevCP = cP;
                }
            }
            return;
        }

        void        CalculateRectifiedChordIntervals()
        {
            Interval interval;
            int idx;
            int root;
            ChordPitch cP;
            ChordPitch cpPrev = null;
            for (idx = 0; idx < PCSCardinality; idx++) //PCSCardinality, MAX_CHORD_PCS_TONES_COUNT
            {
                root = RectifiedChords[idx, 0].Midi;
                RootPosnTonesStr = "";
                // Only the stack's occupied span [0..top]: slots above the row's top were
                // never filled (their Midi is the Clear() value), and computing an "interval"
                // against them writes a value outside the Interval enum's table range.
                // They keep their Clear() state, Interval.undefined.
                for (int i = 0; i <= RectifiedChordMetaData[idx].top; i++)
                {
                    cP = RectifiedChords[idx, i];
                    if (i != 0)
                    {
                        cP.m_rectifiedIntervalToPrevious = interval = MuUtils.GetAbsInterval(cP.Midi, cpPrev.Midi);
                        cP.m_rectifiedIntervalToRoot = MuUtils.GetAbsInterval(cP.Midi, root);
                    }
                    else
                    {
                        cP.m_rectifiedIntervalToPrevious = Interval.undefined;
                        cP.m_rectifiedIntervalToRoot = Interval.Unisone;
                    }
                    cpPrev = cP;
                }
            }
        }


        private void ResolveRootSelections()
        {
            if (ResolveForNonchordTones())
            {
                return;
            }
            if (RectifiedChordIdx_Harmonics != RectifiedChordIdx_Stckd3rds)
            {
                int cnt3rdx_Hrmn = RectifiedChordMetaData[RectifiedChordIdx_Harmonics].top
                    - RectifiedChordMetaData[RectifiedChordIdx_Harmonics].nonChordTones.Count;
                int cnt3rdx_3rds = RectifiedChordMetaData[RectifiedChordIdx_Stckd3rds].top
                    - RectifiedChordMetaData[RectifiedChordIdx_Stckd3rds].nonChordTones.Count;

                if (cnt3rdx_Hrmn <= cnt3rdx_3rds)
                {
                    RectifiedChordIdx = RectifiedChordIdx_Harmonics;
                }
                else
                {
                    RectifiedChordIdx = RectifiedChordIdx_Stckd3rds;

                }
                ChordRootIdx = RectifiedChords[RectifiedChordIdx, 0].m_MidiNotes_Idx;
            }
            else
            {
                RectifiedChordIdx = RectifiedChordIdx_Stckd3rds;
                ChordRootIdx = RectifiedChords[RectifiedChordIdx, 0].m_MidiNotes_Idx;
                ActiveAnalyticAlgorithm = HarmonicAnalysisAlgorithm.Stacked3rds;
            }
        }

        /// <summary>Ruling D101 (2026-08-04, "We can switch, but by default it
        /// should be the Hindemith."): AFTER the original arbitration has
        /// settled the naming row, the SELECTED ROOT — what the Resonance
        /// measurement, the root-strength readout, and the root-position
        /// display key on — follows the profile's root method. Chords only
        /// (three or more pitch classes; an interval keeps the interval-root
        /// rule it has always had). Chord NAMING deliberately stays with the
        /// arbitrated row: identification by stacked thirds is that
        /// machinery's own subject, and the studio shows both roots
        /// explicitly. FewestForeignTones keeps the arbitrated root — the
        /// pre-D101 behavior exactly.</summary>
        private void ApplyRootMethodPreference()
        {
            if (PCSCardinality < 3) return;
            if (SelectedRootMethod == RootMethodPreference.Hindemith
                && ChordRootSans8veIdxHindemith >= 0)
            {
                ChordRootIdx = ChordRootSans8veIdxHindemith;
                ActiveAnalyticAlgorithm = HarmonicAnalysisAlgorithm.Harmonic;
            }
            else if (SelectedRootMethod == RootMethodPreference.StackedThirds
                && RectifiedChordIdx_Stckd3rds >= 0 && RectifiedChords != null)
            {
                ChordRootIdx = RectifiedChords[RectifiedChordIdx_Stckd3rds, 0].m_MidiNotes_Idx;
                ActiveAnalyticAlgorithm = HarmonicAnalysisAlgorithm.Stacked3rds;
            }
        }

        /// <summary>D164: resolves <see cref="SelectedRootRowIdx"/> from the settled
        /// <see cref="ChordRootIdx"/> by pitch class — the same row resolution
        /// <c>SetRectifiedChordIdxHarmonics</c> has always used. Runs after
        /// <see cref="ApplyRootMethodPreference"/> so it reflects the profile's root
        /// method; intervals (which that method skips) resolve here too.</summary>
        private void ResolveSelectedRootRow()
        {
            SelectedRootRowIdx = -1;
            if (ChordRootIdx < 0 || RectifiedChords == null
                || Notes == null || ChordRootIdx >= Notes.Length)
            {
                return;
            }
            int rootPc = Notes[ChordRootIdx].m_pitch.Midi % 12;
            for (int i = 0; i < PCSCardinality; i++)
            {
                if (RectifiedChords[i, 0].Midi % 12 == rootPc)
                {
                    SelectedRootRowIdx = i;
                    return;
                }
            }
        }

        private bool ResolveForNonchordTones()
        {

            int ncpCountStck3rds = RectifiedChordMetaData[RectifiedChordIdx_Stckd3rds].nonChordTones.Count;
            int ncpCountHarmonic = RectifiedChordMetaData[RectifiedChordIdx_Harmonics].nonChordTones.Count;

            if (ncpCountHarmonic > 0)
            {
                if (ncpCountStck3rds < 0)
                {
                    ChordRootIdx = RectifiedChordIdx_Stckd3rds;
                    ActiveAnalyticAlgorithm = HarmonicAnalysisAlgorithm.Stacked3rds;
                    return true;
                }
                else if (SelectedAnalyticBias == PreferedAnalysis.Tonal)
                {
                    ReAnalyzeForNonChordTones();
                    return false;
                }
            }
            if (ncpCountStck3rds > 0)
            {
                if (ncpCountHarmonic < 0)
                {
                    ChordRootIdx = ChordRootSans8veIdxHindemith;
                    ActiveAnalyticAlgorithm = HarmonicAnalysisAlgorithm.Harmonic;
                    return true;
                }
                else if (SelectedAnalyticBias == PreferedAnalysis.Tonal)
                {
                    ReAnalyzeForNonChordTones();
                    return false;
                }
            }
            return false;
        }

        private void ReAnalyzeForNonChordTones()
        {
            HarmonyDebug.Fail("ReAnalyzeForNonChordTones: NO CODE HERE");
        }

        private void InitilaizeRectifiedChords() // row , column
        {
            if (RectifiedChords == null)
            {
                RectifiedChords = new ChordPitch[PCSCardinality, MAX_CHORD_PCS_TONES_COUNT];
                RectifiedChordMetaData = new RChordMetaData[PCSCardinality];
            }
            for (int i = 0; i < PCSCardinality; i++)
            {
                RectifiedChordMetaData[i].Initialize();

                for (int j = 0; j < MAX_CHORD_PCS_TONES_COUNT; j++)
                {
                    if (RectifiedChords[i, j] != null)
                    {
                        RectifiedChords[i, j].Clear();
                    }
                    else
                    {
                        RectifiedChords[i, j] = new ChordPitch();
                    }
                }
            }
        }

        private void ClassifyDiatonicChord(int chordIdx)
        {
            HarmonyDebug.Assert(AnalyzerKey != null && AnalyzerKey.Type == KeyType.Diatonic);

            ChordCode = BuildChordCode(chordIdx);
            ChordName = ChordCodeToName(ChordCode);

            // Next is to deal with inversions
        }

        private string ChordCodeToName(string chordCode)
        {
            // RectifiedChordIdx is the chosen rectified ROW; ChordRootIdx is the
            // root's index into Notes[]. They coincide only while no pitch class
            // is doubled in another octave — the doubled case crashed here
            // (found 2026-07-27 by the counterpoint engine's sonority calls).
            if (Math.Abs((int)RectifiedChords[RectifiedChordIdx, FIFTH].m_rectifiedIntervalToRoot - 7) > 1)
            {
                return "Annonamous Non Triadic Chord";
            }
            string name;
            if (ChordNameDict.TryGetValue(chordCode, out name))
            {
                return name;
            }
            // D201: a stack the dictionary does not hold is named from its
            // degrees instead of "?" — the third's quality plus the highest
            // degree present, with any empty odd degrees below it said out
            // loud ("Minor Ninth (no seventh)").
            return DegreeStackName();
        }

        /// <summary>D201's generative chord name, read from the winning
        /// rectified row: the quality word from the THIRD slot (minor/major;
        /// omitted when the row holds no third — only unqualified fallback
        /// rows can lack one), the ordinal of the highest occupied degree,
        /// and a parenthetical naming each empty odd degree below it. Returns
        /// "?" only when the row is unreadable (no occupied slot above the
        /// root).</summary>
        private string DegreeStackName()
        {
            var rc = RectifiedChords;
            int row = RectifiedChordIdx;
            int top = RectifiedChordMetaData[row].top;
            if (top < 1) return "?";

            string[] degreeWord = { "", "Third", "Fifth", "Seventh", "Ninth", "Eleventh", "Thirteenth" };

            string quality = "";
            if (rc[row, THIRD].ToneName != ToneName.X)
            {
                Interval third = rc[row, THIRD].m_rectifiedIntervalToRoot;
                quality = third is Interval.MinorThird or Interval.MinorTenth ? "Minor "
                    : third is Interval.MajorThird or Interval.MajorTenth ? "Major "
                    : "";
            }

            var missing = new List<string>();
            for (int s = THIRD; s < top; s++)
            {
                if (rc[row, s].ToneName == ToneName.X)
                {
                    missing.Add("no " + degreeWord[s].ToLowerInvariant());
                }
            }
            string suffix = missing.Count > 0 ? $" ({string.Join(", ", missing)})" : "";
            return $"{quality}{degreeWord[top]}{suffix}";
        }

        private string BuildChordCode(int chordIdx)
        {
            string chordCode = ChordIntervalCodeString(chordIdx);
            return chordCode;
        }

        public void    CountAll3rdsByCategory(ChordPitch[] rectifiedChord)
        {
            // Dead method preserved from the original (its first live statement disabled it
            // with a "Remove this return" reminder). Kept for fidelity; not called.
            return;
#pragma warning disable CS0162
            ChordPitch cP;
            Uninterpolated3rdsCount = 0;
            Interpolated3rdsCount = 0;
            for (int i = 0; i < rectifiedChord.Length; i++)
            {
                cP = rectifiedChord[i];
                if (cP.ToneName != ToneName.X)
                {
                    if (cP.m_rectifiedIntervalToPrevious == Interval.MajorThird
                        || cP.m_rectifiedIntervalToPrevious == Interval.MinorThird)
                    {
                        if (cP.m_MidiNotes_Idx < 0)
                            Interpolated3rdsCount++;
                    }
                }
                else
                {
                    Uninterpolated3rdsCount++;
                }
            }
#pragma warning restore CS0162
        }

        private void   InferColor(int[] sans8veNoteList)
        {
        }

        private void   InferTexture(int[] sans8veNoteList)
        {
        }

        private void   InferSpread(int[] sans8veNoteList)
        {
        }

        private void   InferStability(int[] sans8veNoteList)
        {
        }

        private int    FindTritones(out int closecount, out int uniqueCount)
        {
            int count = 0;
            int pcsNote_1, pcsNote_2;
            closecount = 0;

            for (int i = 0; i < MidiNotes.Length - 1; i++)
            {
                pcsNote_1 = MidiNotes[i] % 12;
                for (int k = i + 1; k < MidiNotes.Length; k++) //B5 F5 B6 F6   65, 71, 77, 83
                {
                    pcsNote_2 = MidiNotes[k] % 12;
                    if (Math.Abs(pcsNote_2 - pcsNote_1) == 6)
                    {
                        count++;
                        if (k - 1 == i)
                        {
                            closecount++;
                        }
                        AddTritoneToList(i, k);
                    }
                }
            }
            uniqueCount = 0;
            for (int i = 0; i < Tritones.Length; i++)
            {
                if (Tritones[i].Item1 != -1)
                {
                    uniqueCount++;
                }
            }

            return count;
        }

        private void   AddTritoneToList(int tritoneBottomIdx, int tritoneTopIndex) //B5 F5 B6 F6   65, 71, 77, 83
        {
            for (int j = 0; j < Tritones.Length; j++)
            {
                if (Tritones[j].Item1 % 12 == MidiNotes[tritoneBottomIdx] % 12 || Tritones[j].Item2 % 12 == MidiNotes[tritoneTopIndex] % 12)
                {
                    return;
                }
            }
            Tuple<int, int> tTone = new Tuple<int, int>(tritoneBottomIdx, tritoneTopIndex);
            for (int i = 0; i < Tritones.Length; i++)
            {
                if (Tritones[i].Item1 == -1)
                {
                    Tritones[i] = tTone;
                    return;
                }
            }
            TraceLogger.LogInspectorEvent("HarmonicAnalyzer", "Error in AddTritoneToList(...)");
        }

        public int      IndexOfMatchingPCSNote(int[] midiValList, int midiTarget)
        {
            midiTarget %= 12;
            for (int i = 0; i < midiValList.Length; i++)
            {
                if (midiValList[i] % 12 == midiTarget)
                {
                    return i;
                }
            }
            return -1;
        }

        public Note     NoteFromMidi(int midiVal)
        {
            for (int i = 0; i < Notes.Length; i++)
            {
                if (Notes[i].m_pitch.Midi == midiVal)
                {
                    return Notes[i];
                }
            }
            return null;
        }

        private void    BuildSans8veList()
        {
            int[] pitchClassSetReduction = GetPitchClassSetIn12(MidiNotes, out int countPCS);

            Sans8vesIdxToNoteIdx = new int[countPCS];
            PCSCardinality = countPCS;
            List<int> Sans8veList = new List<int>();
            // A voice unison — two notes on the SAME midi value — makes both notes equal
            // their class's representative, so without this guard the class was appended
            // twice, j overran countPCS, and the throw below aborted the whole analysis
            // (ISS-233). A unison doubling adds no interval content; only the first note
            // of each pitch class counts.
            bool[] classTaken = new bool[12];
            int midiPCS;
            int midi;
            int j = 0;
            for (int i = 0; i < Notes.Length; i++)
            {
                midi = Notes[i].m_pitch.Midi;
                midiPCS = midi % 12;
                if (pitchClassSetReduction[midiPCS] == midi && !classTaken[midiPCS])
                {
                    classTaken[midiPCS] = true;
                    Sans8veList.Add(midi);
                    if (j >= countPCS)
                    {
                        throw new HarmonicAnalysisException("Can't handle enharmonics within a chord.");
                    }
                    Sans8vesIdxToNoteIdx[j++] = i;
                }
            }
            MidiNotesSans8ves = Sans8veList.ToArray();
        }

        static int reminderCounter = 0;
        /// <summary>Ruling D205 (2026-08-20, his rule): THE ANALYZER'S
        /// IDENTIFICATION GOVERNS THE SPELLING. Once the naming row has settled,
        /// every seated tone above the root is renamed to the letter its chord
        /// degree requires -- a stack of thirds on a root occupies every second
        /// letter from the root's letter, so slot k takes rootLetter + 2k (mod 7),
        /// the same D23 rule the slot-contention resolver already applies -- and
        /// its accidental is then whatever EQUAL TEMPERAMENT requires to reach the
        /// sounding pitch under that letter. So an E major triad is spelled E G# B,
        /// never E Ab B: "since this is equal temperament, there is no excuse for
        /// E, B, A flat" (his words, from the measure-12 audit report).
        /// <para>The new spelling is written back onto the SOURCE note
        /// (<see cref="Notes"/>) as well as the rectified row, so every readout that
        /// names notes -- the root-position tone string, the chord-root name, and any
        /// caller reading the analyzed notes -- reports the functional spelling.
        /// Interpolated completion tones have no source note and are renamed in the
        /// row only. The ROOT keeps the letter the key gave it: it is the anchor the
        /// degrees are measured from, and his rule speaks of the tones built ABOVE
        /// the root. Idempotent -- letters are derived from the root and the sounding
        /// pitch, never from the previous pass's result.</para>
        /// <para>Replaces a previous-tone letter walk that was never called from
        /// anywhere in the program (dead since the port; the "A flat" the user read
        /// in measure 12 is what its absence left behind). That walk also stopped one
        /// slot BELOW the top and had no answer for the gapped stacks D201 admits.</para></summary>
        private void    ForceToneName3rds(int idx)
        {
            if (idx < 0 || RectifiedChords == null || RectifiedChordMetaData == null)
            {
                return;
            }
            ChordPitch[,] RC = RectifiedChords;
            ChordPitch rootCp = RC[idx, 0];
            if (rootCp == null || rootCp.ToneName == ToneName.X)
            {
                return;
            }

            int rootLetter = (int)rootCp.ToneName;
            int top = RectifiedChordMetaData[idx].top;
            for (int slot = 1; slot <= top && slot < MAX_CHORD_PCS_TONES_COUNT; slot++)
            {
                ChordPitch cP = RC[idx, slot];
                if (cP == null || cP.ToneName == ToneName.X)
                {
                    continue;   // D201: a gapped stack simply has no tone at this degree
                }
                var properLetter = (ToneName)((rootLetter + 2 * slot) % 7);
                Accidental acc = AccidentalForLetterAndPitch(properLetter, cP.Midi);
                if (acc == Accidental.undefined)
                {
                    continue;   // beyond a double accidental: keep the spelling we had
                }
                cP.ToneName = properLetter;
                cP.PitchAccidental = acc;
                if (!cP.m_isInterpolated && cP.m_MidiNotes_Idx >= 0
                    && Notes != null && cP.m_MidiNotes_Idx < Notes.Length)
                {
                    Notes[cP.m_MidiNotes_Idx].m_pitch.ToneName = properLetter;
                    Notes[cP.m_MidiNotes_Idx].m_pitch.PitchAccidental = acc;
                }
            }
        }

        /// <summary>D205: the accidental equal temperament requires to reach
        /// <paramref name="midi"/> when the note is written on
        /// <paramref name="letter"/>. Returns <see cref="Accidental.undefined"/> when
        /// that would need more than a double sharp or double flat, which the caller
        /// treats as "leave the spelling alone".</summary>
        internal static Accidental AccidentalForLetterAndPitch(ToneName letter, int midi)
        {
            if (letter < ToneName.C || (int)letter > 6)
            {
                return Accidental.undefined;
            }
            int[] letterPitchClass = { 0, 2, 4, 5, 7, 9, 11 };  // C D E F G A B
            int delta = ((midi % 12) - letterPitchClass[(int)letter] + 18) % 12 - 6;
            return delta switch
            {
                -2 => Accidental.DoubleFlat,
                -1 => Accidental.Flat,
                0  => Accidental.None,
                1  => Accidental.Sharp,
                2  => Accidental.DoubleSharp,
                _  => Accidental.undefined,
            };
        }

        /// <summary>D205: the functional spelling this analysis settled on, as
        /// PITCH CLASS to letter+accidental. One entry per distinct sounding pitch
        /// class; octave doublings of a class share its spelling, which is what a
        /// score needs. Empty before a chord analysis has run.</summary>
        public System.Collections.Generic.IReadOnlyDictionary<int, (ToneName Letter, Accidental Accidental)>
            SpelledPitchClasses()
        {
            var map = new System.Collections.Generic.Dictionary<int, (ToneName, Accidental)>();
            if (Notes == null)
            {
                return map;
            }
            foreach (Note n in Notes)
            {
                if (n?.m_pitch == null)
                {
                    continue;
                }
                int pc = ((n.m_pitch.Midi % 12) + 12) % 12;
                map[pc] = (n.m_pitch.ToneName, n.m_pitch.PitchAccidental);
            }
            return map;
        }

        private void    InferTurbulence(int[] Sans8veNoteList)
        {
            if (Intervals.PairReading == TurbulencePairReading.StackedOverLowest)
            {
                InferTurbulenceStackedOverLowest(Sans8veNoteList);
                return;
            }

            double turb;
            double totTurb = 0;

            for (int i = 0; i < Sans8veNoteList.Length - 1; i++)
            {
                for (int k = i + 1; k < Sans8veNoteList.Length; k++)
                {
                    totTurb += Intervals.IntervalTurbulence(Sans8veNoteList[i], Sans8veNoteList[k]);
                }
            }
            Turbulence = totTurb;

            int idx;
            for (int i = 0; i < Sans8veNoteList.Length - 1; i++)          // i is the note being isolated
            {
                turb = 0.0;
                for (int j = 0; j < Sans8veNoteList.Length - 1; j++)
                {
                    for (int k = j + 1; k < Sans8veNoteList.Length; k++)
                    {
                        if (j != i)
                        {
                            turb += Intervals.IntervalTurbulence(Sans8veNoteList[i], Sans8veNoteList[k]);
                        }
                    }
                }
                idx = IndexOfMatchingPCSNote(MidiNotes, Sans8veNoteList[i]);
                HarmonyDebug.Assert(idx >= 0, "IndexOfMatchingPCSNote(MidiNotes, Sans8veNoteList[i]);");
                NotesTurbulenceShare[idx] = Turbulence - turb;
            }
        }

        /// <summary>
        /// The D48/D49 pair reading (rulings 2026-07-29, trial — selectable per analyzer
        /// asset via <see cref="DissonanceProfile.PairReading"/>): every pair's interval
        /// class comes from the sonority normalized to close position over the sounding
        /// lowest pitch class, so spacing and octave doublings cannot move a CONSONANT
        /// relation (D48.3, D47.3) while inversion — which pitch class sounds lowest —
        /// still can (D48.2). A DISSONANT pair instead takes its value from the CLOSEST
        /// sounding instances of its two classes, octave-spread damping and all (D49.2:
        /// the closest clash counts, so a doubling that narrows the clash raises the
        /// total and any other doubling is inert). For close-position sonorities with no
        /// doublings this reproduces the SoundingRegisters reading exactly.
        /// </summary>
        private void    InferTurbulenceStackedOverLowest(int[] Sans8veNoteList)
        {
            int bassMidi = int.MaxValue;
            foreach (int m in MidiNotes)
            {
                if (m < bassMidi) bassMidi = m;
            }
            int bassPcs = ((bassMidi % 12) + 12) % 12;

            int n = Sans8veNoteList.Length;
            double totTurb = 0;
            double[] shareByPcsIdx = new double[n];
            for (int i = 0; i < n - 1; i++)
            {
                for (int k = i + 1; k < n; k++)
                {
                    double pairValue = StackedPairTurbulence(bassPcs, Sans8veNoteList[i], Sans8veNoteList[k]);
                    totTurb += pairValue;
                    shareByPcsIdx[i] += pairValue;
                    shareByPcsIdx[k] += pairValue;
                }
            }

            // Ruling D50.2 — the dissonant-dyad floor, affine form: a two-pitch-class
            // sonority whose (stacked) interval class the idiom counts dissonant
            // measures floor + slope × its pair value, so no dissonant dyad rates
            // below the floor (his rule: never below a minor triad) while spreading
            // still softens inside the lifted range. Consonant dyads and larger
            // sonorities are untouched.
            if (n == 2 && StackedClassIsDissonant(bassPcs, Sans8veNoteList[0], Sans8veNoteList[1]))
            {
                totTurb = Intervals.DissonantDyadFloor + Intervals.DissonantDyadSlope * totTurb;
                shareByPcsIdx[0] = totTurb;
                shareByPcsIdx[1] = totTurb;
            }
            Turbulence = totTurb;

            for (int i = 0; i < n; i++)
            {
                int idx = IndexOfMatchingPCSNote(MidiNotes, Sans8veNoteList[i]);
                HarmonyDebug.Assert(idx >= 0, "IndexOfMatchingPCSNote(MidiNotes, Sans8veNoteList[i]);");
                if (idx >= 0)
                {
                    NotesTurbulenceShare[idx] = shareByPcsIdx[i];
                }
            }
        }

        /// <summary>
        /// One pair's turbulence under the StackedOverLowest reading. The stacked class =
        /// the distance between the two pitch classes' heights above the bass pitch class
        /// in the normalized close stacking; consonant classes read the table value flat
        /// (no spread damping, no register factor — D48.3: spacing must not move them);
        /// dissonant classes defer to the closest sounding instances.
        /// </summary>
        private double  StackedPairTurbulence(int bassPcs, int noteA, int noteB)
        {
            int pcsA = ((noteA % 12) + 12) % 12;
            int pcsB = ((noteB % 12) + 12) % 12;
            int heightA = (pcsA - bassPcs + 12) % 12;
            int heightB = (pcsB - bassPcs + 12) % 12;
            int stackedClass = Math.Abs(heightA - heightB);

            if (!IdiomContext.IsDissonant(stackedClass))
            {
                return Intervals.IntervalTurbulenceTable[stackedClass];
            }

            ClosestSoundingInstances(pcsA, pcsB, out int lower, out int upper);
            return Intervals.IntervalTurbulence(lower, upper);
        }

        /// <summary>Whether the pair's stacked class counts as a dissonance under the
        /// active idiom context (the D50.2 dyad-floor gate).</summary>
        private bool    StackedClassIsDissonant(int bassPcs, int noteA, int noteB)
        {
            int heightA = ((((noteA % 12) + 12) % 12) - bassPcs + 12) % 12;
            int heightB = ((((noteB % 12) + 12) % 12) - bassPcs + 12) % 12;
            return IdiomContext.IsDissonant(Math.Abs(heightA - heightB));
        }

        /// <summary>
        /// The two sounding notes — one of each pitch class — that lie closest together
        /// (D49.2: the closest clash defines a dissonant pair's interval and spread).
        /// </summary>
        private void    ClosestSoundingInstances(int pcsA, int pcsB, out int lower, out int upper)
        {
            int bestLo = -1, bestHi = -1, bestSpan = int.MaxValue;
            foreach (int a in MidiNotes)
            {
                if (((a % 12) + 12) % 12 != pcsA) continue;
                foreach (int b in MidiNotes)
                {
                    if (((b % 12) + 12) % 12 != pcsB) continue;
                    int span = Math.Abs(a - b);
                    if (span < bestSpan)
                    {
                        bestSpan = span;
                        bestLo = Math.Min(a, b);
                        bestHi = Math.Max(a, b);
                    }
                }
            }
            HarmonyDebug.Assert(bestLo >= 0, "ClosestSoundingInstances: pitch class not present in MidiNotes");
            lower = bestLo;
            upper = bestHi;
        }

        public string   BuildRootPosnTonesStr()
        {
            ChordPitch cP = null;
            StringBuilder sb = new StringBuilder(64);
            for (int i = 0; i <= RectifiedChordMetaData[RectifiedChordIdx].top; i++)
            {
                cP = RectifiedChords[RectifiedChordIdx, 1];

                sb.Append(cP.ToneName.ToString());
                if (cP.PitchAccidental != Accidental.None)
                {
                    sb.Append(MuUtils.AccidentalToCharStr(cP.PitchAccidental));
                }
                sb.Append(" ");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Root-position spelling of the selected chord (e.g. "C   E   G").
        /// D164 (2026-08-13): reads the SELECTED root's row
        /// (<see cref="SelectedRootRowIdx"/>) — under D101's preference that is the
        /// Hindemith root by default — and, per D163, holds only pitch classes the
        /// chord contains: interpolated (synthetic) stack tones are left out. The
        /// pre-D164 text read the arbitrated naming row and included them.
        /// </summary>
        public string   ChordRootPositionString()
        {
            if (SelectedRootRowIdx < 0)
            {
                return "";
            }
            int row = SelectedRootRowIdx;
            int top = RectifiedChordMetaData[row].top;
            var parts = new List<string>();

            for (int i = 0; i <= top; i++)
            {
                ChordPitch cP = RectifiedChords[row, i];
                if (cP == null || cP.ToneName == ToneName.X || cP.m_isInterpolated)
                {
                    continue;
                }
                parts.Add(cP.ToneName.ToString() + MuUtils.AccidentalToCharStr(cP.PitchAccidental));
            }
            // D23: the added tones (unseated from the stack) follow the arrangement.
            foreach (ChordPitch u in RectifiedChordMetaData[row].unseatedTones)
            {
                parts.Add(u.ToneName.ToString() + MuUtils.AccidentalToCharStr(u.PitchAccidental));
            }
            return string.Join("   ", parts);
        }

        /// <summary>
        /// Interval-code string for the chord built on rootIdx (e.g. "+3.5-7" = dominant
        /// seventh). Pure-string port of the original ChordIntrvlBuilderAndDisplay.
        /// </summary>
        internal string ChordIntervalCodeString(int rootIdx)
        {
            Interval itvl;
            string codeStr;
            StringBuilder sb = new StringBuilder(30);
            int top = RectifiedChordMetaData[rootIdx].top;

            for (int i = 1; i <= top; i++)
            {
                // D201: an empty degree slot (a stack the interpolation did
                // not complete) is skipped rather than printing garbage — a
                // complete stack's code is byte-identical to the pre-D201 one.
                if (RectifiedChords[RectifiedChordIdx, i].ToneName == ToneName.X)
                {
                    continue;
                }
                itvl = RectifiedChords[RectifiedChordIdx, i].m_rectifiedIntervalToRoot; // row, not note idx
                // A tritone seated in the FIFTH slot is a diminished fifth by degree,
                // whatever its spelling: the slot is stored as Interval.Tritone, which
                // codes ".T", and no dictionary entry holds that — every diminished
                // triad was named "Minor Fifth" (his report 2026-10-14, Beethoven 4/i
                // bar 7 beat 4: E Bb Db).
                codeStr = i == FIFTH && itvl == Interval.Tritone
                    ? Intervals.ToCodeString(Interval.DiminishedFith)
                    : Intervals.ToCodeString(itvl);
                sb.Append(codeStr);
            }
            return sb.ToString();
        }

        int[]           GetPitchClassSetIn12(int[] midiNotes, out int count)
        {
            /// <summary>
            // Builds an array length 12 with index 0 as C and sets
            // each item to -1 if the correponding note is not in Notes
            // or to it's note value if it is. Thus, if E5 were in notes,
            // chordPCS[4] would == 64
            // Returns the number of notes in the PCS
            /// </summary>
            count = 0;
            int[] chordPCS = new int[12];
            Array.Fill(chordPCS, -1);

            foreach (var note in midiNotes)
            {
                int notePCS = note % 12;
                if (chordPCS[notePCS] == -1)
                {
                    chordPCS[notePCS] = note;
                    count++;
                }
            }
            return chordPCS;
        }

        int             IndexOfNote(int[] notes, int noteVal)
        {
            for (int i = 0; i < notes.Length; i++)
            {
                if (notes[i] == noteVal)
                {
                    return i;
                }
            }
            return -1;
        }

        public void     RectifiedChordsToOutput()
        {
            bool first;
            Debug.WriteLine("");
            Debug.WriteLine("_____________________________________________");
            for (int idx = 0; idx < PCSCardinality; idx++)
            {
                first = true;
                for (int i = 0; i < MAX_CHORD_PCS_TONES_COUNT; i++)
                {

                    if (RectifiedChords[idx, i].ToneName != ToneName.X)
                    {
                        Debug.WriteLine(RectifiedChords[idx, i].ToString());
                    }
                    else if (first)
                    {
                        Debug.WriteLine(".");
                        first = false;
                        break;
                    }
                }
                Debug.WriteLine("_____________________________________________");
            }
        }

    }
}
