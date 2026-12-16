// Adapted from LLM_Music_Tests MainWindow.xaml.cs (ParseNoteNameList / GetMidiNoteValue /
// CreateNoteArray / ParseMidiNoteNumberStringList) — the input-parsing logic extracted from
// the old UI so it can serve the analyzer as a plain service. Parsing conventions preserved:
//  - note names: "b d f ab", "C-E-G-Bb-D", optional octave digit ("c4"), accidentals b/#/n/%/*;
//    a note with no octave sits above the previous note (ascending chord entry, default octave 4);
//  - duplicate pitches are bumped up an octave (as the old UI did);
//  - MIDI numbers: comma-separated integers 0-127.
#nullable disable

namespace Zylafaun.Services.Analysis.Harmony
{
    public static class ChordNoteListParser
    {
        /// <summary>
        /// Parses a chord entry string (note names or MIDI numbers) into a sorted Note array
        /// ready for <see cref="HarmonicAnalyzer"/>. Throws <see cref="HarmonicAnalysisException"/>
        /// on malformed input.
        /// </summary>
        public static Note[] Parse(string input, KeyDiatonic key)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                throw new HarmonicAnalysisException("Empty note list.");
            }
            ArgumentNullException.ThrowIfNull(key);
            MuUtils.Initialize();

            input = input.Trim();
            if (char.IsDigit(input[0]))
            {
                int[] midiVals = ParseMidiNoteNumberList(input);
                Array.Sort(midiVals);
                return NotesFromMidi(midiVals, key);
            }
            else if (char.IsLetter(input[0]))
            {
                int[] midiVals = ParseNoteNameList(input, key, out string[] normalizedNoteStrs);
                return CreateNoteArray(midiVals, normalizedNoteStrs, key);
            }
            throw new HarmonicAnalysisException("Note list must start with a note name or a MIDI number.");
        }

        /// <summary>
        /// Builds a sorted Note array directly from MIDI values, spelling each pitch from the
        /// key's midi table. This is the natural entry point from Zylafaun's own event model.
        /// </summary>
        public static Note[] NotesFromMidi(int[] midiValues, KeyDiatonic key)
        {
            ArgumentNullException.ThrowIfNull(midiValues);
            ArgumentNullException.ThrowIfNull(key);

            int[] sorted = (int[])midiValues.Clone();
            Array.Sort(sorted);

            Note[] notes = new Note[sorted.Length];
            for (int i = 0; i < sorted.Length; i++)
            {
                if (sorted[i] < 0 || sorted[i] > 127)
                {
                    throw new HarmonicAnalysisException("MIDI note value out of range (0-127): " + sorted[i]);
                }
                // Copy: the key's midi-table entries are shared state and must not be mutated.
                Pitch p = new Pitch(key.GetKeyPitch(sorted[i]));
                notes[i] = new Note(p, 0);
            }
            return notes;
        }

        private static Note[] CreateNoteArray(int[] midiVals, string[] notesStr, KeyDiatonic key)
        {
            Note[] notes = new Note[midiVals.Length];
            for (int i = 0; i < midiVals.Length; i++)
            {
                Pitch p = Pitch.PitchFrom(notesStr[i], midiVals[i], key);
                if (p == null)
                {
                    throw new HarmonicAnalysisException("Invalid note name: '" + notesStr[i] + "'");
                }
                notes[i] = new Note(p, 0);
            }
            return notes;
        }

        private static int[] ParseMidiNoteNumberList(string input)
        {
            string[] noteStrings = input.Split(new[] { ',', ' ', '-' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

            int[] notes = new int[noteStrings.Length];
            for (int i = 0; i < noteStrings.Length; i++)
            {
                if (!int.TryParse(noteStrings[i], out notes[i]))
                {
                    throw new HarmonicAnalysisException("Invalid MIDI number: '" + noteStrings[i] + "'");
                }
                if (notes[i] < 0 || notes[i] > 127)
                {
                    throw new HarmonicAnalysisException("MIDI note value out of range (0-127): " + notes[i]);
                }
            }
            return notes;
        }

        private static int[] ParseNoteNameList(string input, KeyDiatonic key, out string[] normalizedNotesStr)
        {
            char[] NoteDelimiters = { ',', ' ', '-' };
            string[] noteNameStrs = input.Split(NoteDelimiters, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            normalizedNotesStr = new string[noteNameStrs.Length];
            int[] noteValues = new int[noteNameStrs.Length];

            string noteName;
            int newNoteValue;
            int noteValue;
            int midiMinimum = 0;
            int k = 0;
            Accidental keyAccidentalType = key.KeyAccidentalsType();

            MuUtils.NoteNameListReset();
            for (int i = 0; i < noteNameStrs.Length; i++)
            {
                noteName = noteNameStrs[i];
                noteValue = MuUtils.MidiNoteNumFrom(noteName, midiMinimum, out _, key, out string correctedNote);
                if (noteValue == -1)
                {
                    throw new HarmonicAnalysisException("Invalid note name: '" + noteName + "' (" + correctedNote + ")");
                }
                if (correctedNote != noteName)
                {
                    int idxOfDuplicate = Array.IndexOf(noteValues, noteValue);
                    if (idxOfDuplicate != -1)
                    {
                        // Duplicate pitch: bump up octaves until it lands on a free value
                        // (mirrors the original UI's behavior).
                        bool error = true;
                        newNoteValue = noteValues[idxOfDuplicate];
                        while (error)
                        {
                            newNoteValue += 12;
                            idxOfDuplicate = Array.IndexOf(noteValues, newNoteValue);
                            if (idxOfDuplicate == -1)
                            {
                                error = false;
                                noteValue = newNoteValue;
                                correctedNote = MuUtils.NoteNameFromMidi(newNoteValue, keyAccidentalType);
                            }
                        }
                        midiMinimum = noteValues[i] = newNoteValue;
                    }
                }
                normalizedNotesStr[k++] = correctedNote;
                midiMinimum = noteValues[i] = noteValue;
            }
            return noteValues;
        }
    }
}
