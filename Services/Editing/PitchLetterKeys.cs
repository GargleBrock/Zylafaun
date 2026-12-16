using System;
using System.Collections.Generic;
using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The rules behind the keypad's Pitches page (D555, his order 2026-11-28) and the
    /// spelling the Up and Down arrows give a note (D539 first amendment), apart from any
    /// window so a caller with none can use them (D78).
    ///
    /// <list type="bullet">
    /// <item>A letter key gives a note the pitch the key signature in force gives that letter
    /// (in G major the F key makes F sharp), in the octave nearest the pitch the note had
    /// (<see cref="PitchForLetter"/>).</item>
    /// <item>An accidental key writes the note's own letter, in its own octave, with that
    /// accidental: a flat on a D makes D flat, a natural on an F sharp makes F natural, and the
    /// spelling is kept by hand (<see cref="TrySetAccidental"/>).</item>
    /// <item>With no key signature in force, a note moved up a semitone is written sharp and
    /// one moved down is written flat (<see cref="DirectionSpelling"/>).</item>
    /// </list>
    /// Letters are numbered as the program's letter maps number them: 0 = C, 1 = D, 2 = E,
    /// 3 = F, 4 = G, 5 = A, 6 = B.
    /// </summary>
    public static class PitchLetterKeys
    {
        /// <summary>Semitones of each letter's natural above C: C D E F G A B.</summary>
        private static readonly int[] Natural = { 0, 2, 4, 5, 7, 9, 11 };

        private static readonly string[] LetterNames = { "C", "D", "E", "F", "G", "A", "B" };

        /// <summary>The letter's name: "C" for 0 to "B" for 6.</summary>
        public static string NameOf(int letter) => LetterNames[letter];

        /// <summary>The accidental's sign: "𝄫", "♭", "♮", "♯", "𝄪" for −2 to +2 semitones.</summary>
        public static string SignOf(int semitones) => semitones switch
        {
            -2 => "𝄫",
            -1 => "♭",
            1 => "♯",
            2 => "𝄪",
            _ => "♮"
        };

        /// <summary>The accidental's name, for the status line: "double flat" to "double sharp".</summary>
        public static string AccidentalName(int semitones) => semitones switch
        {
            -2 => "double flat",
            -1 => "flat",
            1 => "sharp",
            2 => "double sharp",
            _ => "natural"
        };

        /// <summary>The pitch class (0 = C … 11 = B) <paramref name="letters"/> gives a letter.</summary>
        public static int PitchClassOf(int letter, StaffLetterMap letters)
            => Mod12(Natural[letter] + letters.AlterationOf(letter));

        /// <summary>
        /// The key number of <paramref name="pitchClass"/> nearest <paramref name="reference"/>;
        /// a tie (a tritone either way) goes up. Kept on the keyboard, 0 to 127.
        /// </summary>
        public static int NearestOfClass(int pitchClass, int reference)
        {
            int up = Mod12(pitchClass - reference);           // 0..11 semitones up
            int candidate = up <= 6 ? reference + up : reference - (12 - up);
            while (candidate < 0) candidate += 12;
            while (candidate > 127) candidate -= 12;
            return candidate;
        }

        /// <summary>
        /// The key number a letter key gives: the letter's pitch under the key in force, in the
        /// octave nearest <paramref name="reference"/>.
        /// </summary>
        public static int PitchForLetter(int letter, StaffLetterMap letters, int reference)
            => NearestOfClass(PitchClassOf(letter, letters), reference);

        /// <summary>
        /// Writes <paramref name="note"/> as its own letter, in its own octave, with
        /// <paramref name="semitones"/> of accidental (−2 double flat … +2 double sharp), and
        /// keeps that spelling by hand (<see cref="ZyNote.IsSpellingManual"/>); its key number
        /// follows. The letter and octave are the note's written ones; a note with none (in an
        /// asset's workspace) is placed under <paramref name="letters"/> first. False when the
        /// result would leave the keyboard (0 to 127) or the note cannot be written.
        /// </summary>
        public static bool TrySetAccidental(ZyNote note, int semitones, StaffLetterMap letters)
        {
            if (note == null || semitones < -2 || semitones > 2) return false;
            int letter, octave;
            if (note.Notated.HasPitch)
            {
                letter = note.Notated.Letter;
                octave = note.Notated.Octave;
            }
            else
            {
                (letter, octave, _) = letters.Place(note.MidiNoteNum, note.Accidental);
            }
            if (octave < NotatedValue.LowestOctave || octave > NotatedValue.HighestOctave) return false;
            int key = 12 * (octave + 1) + Natural[letter] + semitones;
            if (key < 0 || key > 127) return false;

            // The spelling preference agrees with the written accidental, so a later move of
            // the note by the key starts from it; set first, since its setter spells again.
            note.Accidental = semitones switch
            {
                -2 => Accidental.DoubleFlat,
                -1 => Accidental.Flat,
                1 => Accidental.Sharp,
                2 => Accidental.DoubleSharp,
                _ => Accidental.Natural
            };
            note.IsSpellingManual = true;
            note.Notated = note.Notated.WithPitch(letter, semitones, octave);
            if (note.MidiNoteNum != key) note.MidiNoteNum = key;   // a note with no written pitch before
            return true;
        }

        /// <summary>
        /// Gives <paramref name="partner"/> (a note tied to one just written by hand) the same
        /// written pitch, kept by hand.
        /// </summary>
        public static void CopySpelling(ZyNote from, ZyNote partner)
        {
            if (ReferenceEquals(from, partner) || !from.Notated.HasPitch) return;
            partner.Accidental = from.Accidental;
            partner.IsSpellingManual = true;
            partner.Notated = partner.Notated.WithPitchOf(from.Notated);
            if (partner.MidiNoteNum != from.MidiNoteNum) partner.MidiNoteNum = from.MidiNoteNum;
        }

        /// <summary>
        /// D539 first amendment (his order 2026-11-28: "If there is no key signature supplied,
        /// and the new note position is reached from a previous note above that target pitch:
        /// a flat is used by default. If from below, a sharp is used."): the spelling a note
        /// moved by <paramref name="delta"/> semitones takes when no key signature is in force,
        /// flat for a move down, sharp for a move up; null when a key signature is in force
        /// (the key spells it, as before) or the note does not move.
        /// </summary>
        public static Accidental? DirectionSpelling(bool keySignatureInForce, int delta)
            => keySignatureInForce || delta == 0 ? null : delta > 0 ? Accidental.Sharp : Accidental.Flat;

        /// <summary>
        /// Whether a key-signature marker is in force on <paramref name="channel"/> at
        /// <paramref name="absChronon"/>: the channel's own or the master channel's in a
        /// composition; in an asset's workspace (<paramref name="composition"/> null), one
        /// written in the channel's bars at or before that instant.
        /// </summary>
        public static bool KeySignatureInForce(Composition? composition, IEnumerable<Measure>? measures, int channel, ulong absChronon)
        {
            if (composition != null)
                return (composition.ChannelKeySignatureAt(channel, absChronon)
                        ?? composition.RootKeySignatureAt(absChronon)) != null;
            if (measures == null) return false;
            foreach (var measure in measures)
            {
                if (measure.StartTime > absChronon) break;
                var bar = measure.GetChannelBar(channel);
                if (bar == null) continue;
                foreach (var ev in bar.Events)
                    if (ev is ZyKeySignature k && k.Origin == ChronOrigin.Authored && k.AbsoluteStartTime <= absChronon)
                        return true;
            }
            return false;
        }

        private static int Mod12(int v) => ((v % 12) + 12) % 12;
    }
}
