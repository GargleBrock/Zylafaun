#nullable disable

using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Analysis.Harmony
{
    /// <summary>
    /// Ruling D26: the pitch-spelling context for the saved-analyzer asset calls
    /// (<see cref="HarmonicAnalysisService.TotalTension"/> / ChordRoot / TotalAnalysis).
    /// The engine consults a key only to SPELL pitches — the analysis numbers are
    /// semitone-based — so this object carries just enough context to spell, in one of
    /// three cases:
    ///   1. DiatonicKey — a diatonic key, exactly as the direct KeyDiatonic calls.
    ///   2. ModeAndFinal — a mode + final tone (modal idioms); builds the same key object.
    ///   3. ChromaticCallerSpelled — no scale exists; the CALLER supplies the spelling of
    ///      every note, and enharmonic-thirds respelling is forced on (his rulings).
    /// </summary>
    public sealed class SpellingContext
    {
        public enum ContextCase
        {
            DiatonicKey,
            ModeAndFinal,
            ChromaticCallerSpelled,
        }

        /// <summary>One caller-supplied spelling: the letter and its accidental.</summary>
        public readonly struct NoteSpelling
        {
            public NoteSpelling(ToneName letter, Accidental accidental)
            {
                Letter = letter;
                Accidental = accidental;
            }

            public ToneName Letter { get; }
            public Accidental Accidental { get; }
        }

        public ContextCase Case { get; }

        private readonly KeyDiatonic _key;                                        // cases 1 and 2
        private readonly IReadOnlyDictionary<int, NoteSpelling> _spellingByMidi;  // case 3

        // The chromatic case still needs a seven-letter scale as the substrate for the
        // engine's letter walk (stacking thirds steps two letters at a time). C major is
        // the spelling-neutral choice: no signature accidentals color the interpolated
        // tones. Session construction recorded in D26.
        private static KeyDiatonic _chromaticReferenceScale;

        private SpellingContext(ContextCase contextCase, KeyDiatonic key,
                                IReadOnlyDictionary<int, NoteSpelling> spellingByMidi)
        {
            Case = contextCase;
            _key = key;
            _spellingByMidi = spellingByMidi;
        }

        /// <summary>Case 1: spell from a diatonic key.</summary>
        public static SpellingContext FromKey(KeyDiatonic key)
        {
            ArgumentNullException.ThrowIfNull(key);
            return new SpellingContext(ContextCase.DiatonicKey, key, null);
        }

        /// <summary>
        /// Case 2: spell from a mode and its final — the modal idioms' derivation. Builds
        /// the same key object case 1 uses (a plagal mode passes its authentic scale).
        /// </summary>
        public static SpellingContext FromMode(Symbol mode, ToneName finalTone,
                                               Accidental finalAccidental = Accidental.None)
        {
            KeyDiatonic key = HarmonicAnalysisService.CreateKey(finalTone, finalAccidental, mode);
            return new SpellingContext(ContextCase.ModeAndFinal, key, null);
        }

        /// <summary>
        /// Case 3: chromatic — the caller supplies the spelling of every note the calls
        /// will receive, keyed by MIDI value (ruling D26). A call refuses a note with no
        /// entry, or whose spelling does not sound at that note's pitch. In this case
        /// enharmonic-thirds respelling is forced on regardless of the analyzer asset.
        /// </summary>
        public static SpellingContext Chromatic(IReadOnlyDictionary<int, NoteSpelling> spellingByMidi)
        {
            ArgumentNullException.ThrowIfNull(spellingByMidi);
            return new SpellingContext(ContextCase.ChromaticCallerSpelled, null, spellingByMidi);
        }

        /// <summary>True when this context overrides the asset's enharmonic-thirds setting to on.</summary>
        internal bool ForcesEnharmonicThirds => Case == ContextCase.ChromaticCallerSpelled;

        /// <summary>The key object the engine analyzes against.</summary>
        internal KeyDiatonic AnalyzerKey
        {
            get
            {
                if (Case != ContextCase.ChromaticCallerSpelled) return _key;
                return _chromaticReferenceScale ??=
                    HarmonicAnalysisService.CreateKey(ToneName.C, Accidental.None, Symbol.Major);
            }
        }

        /// <summary>Builds the engine's sorted Note array for one call's MIDI values.</summary>
        internal Note[] BuildNotes(int[] midiValues)
        {
            ArgumentNullException.ThrowIfNull(midiValues);
            if (Case != ContextCase.ChromaticCallerSpelled)
            {
                return ChordNoteListParser.NotesFromMidi(midiValues, _key);
            }

            int[] sorted = (int[])midiValues.Clone();
            Array.Sort(sorted);

            var notes = new Note[sorted.Length];
            for (int i = 0; i < sorted.Length; i++)
            {
                int midi = sorted[i];
                if (midi < 0 || midi > 127)
                {
                    throw new HarmonicAnalysisException("MIDI note value out of range (0-127): " + midi);
                }
                if (!_spellingByMidi.TryGetValue(midi, out NoteSpelling s))
                {
                    throw new HarmonicAnalysisException(
                        "Chromatic spelling context: no spelling supplied for MIDI " + midi + ".");
                }
                if (s.Letter is < ToneName.C or > ToneName.B)
                {
                    throw new HarmonicAnalysisException(
                        "Chromatic spelling context: MIDI " + midi + " has no valid letter.");
                }
                int spelledPitchClass =
                    (LetterPitchClass[(int)s.Letter] + Pitch.AccidentalToMidiOffset(s.Accidental) + 12) % 12;
                if (spelledPitchClass != midi % 12)
                {
                    throw new HarmonicAnalysisException(
                        $"Chromatic spelling context: MIDI {midi} is spelled {s.Letter}"
                        + $"{MuUtils.AccidentalToCharStr(s.Accidental)}, which does not sound at that pitch.");
                }

                // Assembled the way Pitch.PitchFrom assembles its result: fields direct.
                var p = new Pitch
                {
                    m_midi = midi,
                    m_name = s.Letter,
                    m_accidental = s.Accidental,
                };
                notes[i] = new Note(p, 0);
            }
            return notes;
        }

        // Semitone of each plain letter above C, indexed by ToneName (C=0 .. B=6).
        private static readonly int[] LetterPitchClass = { 0, 2, 4, 5, 7, 9, 11 };
    }
}
