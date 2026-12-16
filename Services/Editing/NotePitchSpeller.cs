using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// The one method every write of a note's key number or spelling goes through — ruling
    /// D458, stage 2 of <c>Design, etc/NOTATED_VALUE_PLAN.md</c> (his order 2026-11-11, "let's
    /// go ahead and do step two"). The note's letter, accidental and octave
    /// (<see cref="ChannelEvent.Notated"/>) are the truth, and its key number is worked out
    /// from them (<c>ZyNote.OnNotatedChanged</c>).
    ///
    /// <para>It is reached from the note itself, so none of the program's writers needed
    /// changing: the key-number setter (<see cref="ZyNote.MidiNoteNum"/> — transposition, the
    /// piano roll's drags, the copy box, the Notation's pitch edit, the generators, MIDI) and
    /// the spelling setter (<see cref="ZyNote.Accidental"/>) call
    /// <see cref="SpellWhereItStands"/>, and so does a note, or a chord's tone, placed in a bar
    /// with no notated pitch (<c>ChannelEvent.OnPlaced</c>).</para>
    ///
    /// <list type="bullet">
    /// <item>A note that stands in a bar of a composition — or is a tone of a chord that
    /// does — is spelled AT ONCE by the key in force at the start of its bar on its channel
    /// (<see cref="StaffLetterMap.Resolve"/>: the channel's key signature, else the master
    /// channel's, else the idiom's mode, else C major), its spelling field deciding a pitch
    /// outside the key (<see cref="StaffLetterMap.Place"/>).</item>
    /// <item>A note in no composition (a generator's own working, a note being built, an
    /// asset's workspace) is left unspelled, and is spelled when it is placed in one: the
    /// generators keep their arithmetic and only the notes they hand back are spelled
    /// (limitation (b) of the plan).</item>
    /// <item>A note the user spelled by hand (<see cref="ZyNote.IsSpellingManual"/>) keeps
    /// its letters while its key number is unchanged; a new key number gives the hand
    /// spelling up (D142 first amendment, answer 3).</item>
    /// <item>A pitch the four bytes cannot hold (beyond a double sharp, or an octave outside
    /// −2 to 13) is left unspelled; the key number stands as it was.</item>
    /// </list>
    ///
    /// <para>Named choice: the key IN FORCE (<see cref="StaffLetterMap.Resolve"/>), not the
    /// letters a staff was then DRAWN with (StaffLetterMap.ResolveDrawn, removed 2026-11-22 by
    /// D408 seventh amendment: the drawing now reads the key in force too), which stage 1
    /// filled with. The two differ only in a chant section sung with other voices, which is
    /// drawn in the idiom of the voices sounding with it — so a drawn letter would change when
    /// a note of ANOTHER voice changed, and costs a whole-piece reading per write (measured on
    /// the Credo: 10 microseconds for the key in force, 230 to 285 for the drawn letters). The
    /// harmonic analyzer's spelling context (<c>SpellingContext</c>), which the plan named, is
    /// a key or a mode for analysis and reads no key change along a piece; the key in force is
    /// the same key read where the note stands.</para>
    /// </summary>
    public static class NotePitchSpeller
    {
        /// <summary>
        /// Spells <paramref name="note"/>'s key number under <paramref name="letters"/>, unless
        /// it keeps a hand spelling.
        /// </summary>
        public static void Spell(ZyNote note, StaffLetterMap letters)
        {
            if (KeepsHandSpelling(note)) return;
            var (letter, octave, semitones) = letters.Place(note.MidiNoteNum, note.Accidental);
            if (semitones < -2 || semitones > 2 || octave < NotatedValue.LowestOctave || octave > NotatedValue.HighestOctave)
            {
                note.Notated = note.Notated.WithoutPitch();
                return;
            }
            note.Notated = note.Notated.WithPitch(letter, semitones, octave);
        }

        /// <summary>
        /// Whether <paramref name="note"/> keeps its letters as they stand: spelled by hand,
        /// and its notated pitch still sounding as its key number.
        /// </summary>
        public static bool KeepsHandSpelling(ZyNote note)
            => note.IsSpellingManual && note.Notated.HasPitch && note.Notated.KeyNumber == note.MidiNoteNum;

        /// <summary>
        /// Spells <paramref name="note"/> by the key at the start of the bar it stands in
        /// (directly, or as a tone of a chord that stands in one) and returns true; returns
        /// false for a note in no composition, whose notated pitch is emptied (its key number or
        /// spelling has just changed) unless it keeps a hand spelling.
        /// </summary>
        public static bool SpellWhereItStands(ZyNote note)
        {
            var bar = note.OwningBar ?? note.OwningChord?.OwningBar;
            var measure = bar?.OwningMeasure;
            var composition = measure?.Composition;
            if (bar == null || measure == null || composition == null)
            {
                if (note.Notated.HasPitch && !KeepsHandSpelling(note))
                    note.Notated = note.Notated.WithoutPitch();
                return false;
            }

            Spell(note, StaffLetterMap.Resolve(composition, bar.ChannelIndex, measure.StartTime));
            return true;
        }
    }
}
