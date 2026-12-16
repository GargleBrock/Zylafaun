using System;
using System.Collections.Generic;
using Zylafaun.Services.Analysis.Harmony;

namespace Zylafaun.Views.Controls
{
    /// <summary>
    /// Converts harmonic-analysis values into the values <see cref="GrandStaffChordControl"/>
    /// draws. Every surface that shows an analyzed chord on the grand staff goes through here,
    /// so the conversion — which carries ruling D23's placement of the added (unseated) tones —
    /// has one definition rather than one per caller.
    /// </summary>
    public static class HarmonicAnalysisToGrandStaff
    {
        /// <summary>The analyzer's accidental as the staff control's accidental.</summary>
        public static GrandStaffChordControl.SpelledAccidental SpelledAccidentalOf(Accidental a) => a switch
        {
            Accidental.Flat => GrandStaffChordControl.SpelledAccidental.Flat,
            Accidental.Sharp => GrandStaffChordControl.SpelledAccidental.Sharp,
            Accidental.DoubleFlat => GrandStaffChordControl.SpelledAccidental.DoubleFlat,
            Accidental.DoubleSharp => GrandStaffChordControl.SpelledAccidental.DoubleSharp,
            Accidental.Natural => GrandStaffChordControl.SpelledAccidental.Natural,
            _ => GrandStaffChordControl.SpelledAccidental.None
        };

        /// <summary>
        /// The given MIDI pitches spelled for <paramref name="key"/>, ready for
        /// <see cref="GrandStaffChordControl.SpelledChord"/>. Returns null when the key spells
        /// any of the pitches to no letter, in which case the caller falls back to
        /// <see cref="GrandStaffChordControl.ChordPitches"/> (sharp-default MIDI display).
        /// </summary>
        public static List<GrandStaffChordControl.SpelledChordNote>? BuildSpelledChord(int[] midi, KeyDiatonic? key)
        {
            if (key == null || midi == null || midi.Length == 0) return null;
            try
            {
                Note[] notes = ChordNoteListParser.NotesFromMidi(midi, key);
                var spelled = new List<GrandStaffChordControl.SpelledChordNote>(notes.Length);
                foreach (Note n in notes)
                {
                    Pitch p = n.m_pitch;
                    if (p == null || p.ToneName == ToneName.X) return null;
                    spelled.Add(new GrandStaffChordControl.SpelledChordNote(
                        p.Midi, (int)p.ToneName, SpelledAccidentalOf(p.PitchAccidental)));
                }
                return spelled.Count > 0 ? spelled : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// The given MIDI pitches spelled by the flat-default rule (black keys as flats —
        /// the piano roll's hover-label convention), ready for
        /// <see cref="GrandStaffChordControl.SpelledChord"/>. The key-free display spelling:
        /// no key is consulted and no signature is drawn with it. A pitch for which
        /// <paramref name="sharpStamped"/> answers true spells with the sharp names instead —
        /// the note's own stamped spelling (his report 2026-09-07: a note the staff shows as
        /// F# was displaying here as Gb; the composition states the spelling, so the key-free
        /// display honors it exactly as the staff does).
        /// </summary>
        public static List<GrandStaffChordControl.SpelledChordNote> BuildFlatSpelledChord(
            int[] midi, Func<int, bool>? sharpStamped = null)
        {
            var spelled = new List<GrandStaffChordControl.SpelledChordNote>(midi?.Length ?? 0);
            if (midi == null) return spelled;
            foreach (int m in midi)
            {
                if (m is < 0 or > 127) continue;
                bool sharp = sharpStamped?.Invoke(m) == true;
                spelled.Add(new GrandStaffChordControl.SpelledChordNote(
                    m,
                    (int)(sharp ? Pitch.MidiValToNameInChromaticSharps(m)
                                : Pitch.MidiValToNameInChromaticFlats(m)),
                    SpelledAccidentalOf(sharp ? Pitch.MidiToSharpsAccidental(m)
                                              : Pitch.MidiToFlatsAccidental(m))));
            }
            return spelled;
        }

        /// <summary>
        /// The flat-default spelling of the given MIDI pitches as a chromatic
        /// <see cref="SpellingContext"/> (ruling D26 case 3), for the key-free analysis:
        /// every pitch spelled by the same rule the staff displays it with — including
        /// <paramref name="sharpStamped"/>'s stamped-sharp override, so the chord name and
        /// the root-position column carry the same letters as the sounding column.
        /// </summary>
        public static SpellingContext FlatChromaticSpelling(
            int[] midi, Func<int, bool>? sharpStamped = null)
        {
            var byMidi = new Dictionary<int, SpellingContext.NoteSpelling>();
            foreach (int m in midi)
            {
                if (m is < 0 or > 127) continue;
                bool sharp = sharpStamped?.Invoke(m) == true;
                byMidi[m] = sharp
                    ? new SpellingContext.NoteSpelling(
                        Pitch.MidiValToNameInChromaticSharps(m), Pitch.MidiToSharpsAccidental(m))
                    : new SpellingContext.NoteSpelling(
                        Pitch.MidiValToNameInChromaticFlats(m), Pitch.MidiToFlatsAccidental(m));
            }
            return SpellingContext.Chromatic(byMidi);
        }

        /// <summary>
        /// The key's sharps or flats in standard signature order, ready for
        /// <see cref="GrandStaffChordControl.KeySignature"/>. Null when the key is not
        /// seven-note or carries no accidental.
        /// </summary>
        public static List<GrandStaffChordControl.KeySignatureAccidental>? BuildKeySignature(KeyDiatonic? key)
        {
            if (key == null || key.Cardinality != 7) return null;

            var byLetter = new Accidental[7];
            for (int i = 0; i < byLetter.Length; i++) byLetter[i] = Accidental.None;
            foreach (KeyPitch kp in key.m_keyCardinalTable_n)
            {
                if (kp == null) continue;
                int letter = (int)kp.ToneName;
                if (letter is >= 0 and < 7) byLetter[letter] = kp.PitchAccidental;
            }

            int[] sharpOrder = { 3, 0, 4, 1, 5, 2, 6 };   // F C G D A E B
            int[] flatOrder = { 6, 2, 5, 1, 4, 0, 3 };    // B E A D G C F
            var signature = new List<GrandStaffChordControl.KeySignatureAccidental>();
            foreach (int letter in sharpOrder)
                if (byLetter[letter] is Accidental.Sharp or Accidental.DoubleSharp)
                    signature.Add(new GrandStaffChordControl.KeySignatureAccidental(letter, SpelledAccidentalOf(byLetter[letter])));
            foreach (int letter in flatOrder)
                if (byLetter[letter] is Accidental.Flat or Accidental.DoubleFlat)
                    signature.Add(new GrandStaffChordControl.KeySignatureAccidental(letter, SpelledAccidentalOf(byLetter[letter])));
            return signature.Count > 0 ? signature : null;
        }

        /// <summary>
        /// The analyzer's root-position (stacked-thirds) arrangement of the chord, ready for
        /// <see cref="GrandStaffChordControl.RootPositionChord"/>. Null when the analysis found
        /// no root. User ruling D91 (2026-08-02, amending D24's display rule): every INTERVAL
        /// has a root-position display too — its two sounding pitch classes, the root below
        /// and the other tone at its rectified interval above — and the OCTAVE shows its
        /// root with the octave above it. User ruling D163 (2026-08-13): the root-position
        /// result holds ONLY pitch classes that were in the original chord, at EVERY
        /// cardinality — the stack's interpolated members (tones synthesized to complete
        /// the stack of thirds, not sounding) never display. This retired D23's
        /// interpolated-members-included chord display, which had led the Harmonic
        /// Analyzer Studio to show tones the chord did not contain.
        /// </summary>
        public static List<GrandStaffChordControl.SpelledChordNote>? BuildRootPositionChord(HarmonicAnalyzer an)
        {
            try
            {
                if (an == null || an.ChordRootIdx < 0) return null;

                // The octave (one pitch class, two or more different pitches): the
                // stacked-thirds machinery never ran (D24 — nothing to stack), so the
                // rectified rows do not exist. Root = the lower tone by rule; the display
                // is that root with its octave above, in the root's own spelling.
                if (an.RectifiedChords == null)
                {
                    if (an.Notes == null || an.ChordRootIdx >= an.Notes.Length) return null;
                    Pitch? root = an.Notes[an.ChordRootIdx]?.m_pitch;
                    if (root == null || root.ToneName == ToneName.X) return null;
                    return new List<GrandStaffChordControl.SpelledChordNote>
                    {
                        new(root.Midi, (int)root.ToneName, SpelledAccidentalOf(root.PitchAccidental)),
                        new(root.Midi + 12, (int)root.ToneName, SpelledAccidentalOf(root.PitchAccidental)),
                    };
                }

                // D164: the stack drawn is the SELECTED root's row — under D101's
                // preference the Hindemith root by default. ChordRootIdx indexes the
                // full note list, NOT the rows; the pre-D164 code used it as a row
                // number, which showed another root's stack (or none) the moment a
                // chord doubled a pitch class at the octave.
                if (an.SelectedRootRowIdx < 0) return null;
                int row = an.SelectedRootRowIdx;
                // D163: interpolated members never display, at any cardinality — the
                // root-position result holds only pitch classes the chord contains.
                int top = an.RectifiedChordMetaData[row].top;
                var notes = new List<GrandStaffChordControl.SpelledChordNote>();
                int maxMidi = 0;
                for (int i = 0; i <= top; i++)
                {
                    var cp = an.RectifiedChords[row, i];
                    if (cp == null || cp.ToneName == ToneName.X) continue;
                    if (cp.m_isInterpolated) continue;
                    notes.Add(new GrandStaffChordControl.SpelledChordNote(
                        cp.Midi, (int)cp.ToneName, SpelledAccidentalOf(cp.PitchAccidental)));
                    if (cp.Midi > maxMidi) maxMidi = cp.Midi;
                }
                // D23: the added tones (unseated from the stack) sit compactly above the
                // stack top, keeping their key spelling — the SAME row's added tones
                // (D164; they were read from the arbitrated naming row before).
                foreach (var u in an.RectifiedChordMetaData[row].unseatedTones)
                {
                    int place = maxMidi + 1;
                    place += (((u.Midi % 12) - place) % 12 + 12) % 12;
                    notes.Add(new GrandStaffChordControl.SpelledChordNote(
                        place, (int)u.ToneName, SpelledAccidentalOf(u.PitchAccidental)));
                    maxMidi = place;
                }
                return notes.Count > 0 ? notes : null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// The cursor-chord window's root-position column (ruling D100,
        /// 2026-08-04, amending D91's chord case — his measure-52 report: the
        /// column showed tones that were not sounding, an octave too high):
        /// <list type="number">
        /// <item>ONLY tones that SOUND appear — the stack's interpolated
        /// members are left out at every cardinality, not for intervals
        /// alone.</item>
        /// <item>Octave duplicates are eliminated: one notehead per pitch
        /// class. The OCTAVE interval keeps D91's deliberate two-head
        /// root-plus-octave display.</item>
        /// <item>The arrangement is registered so the ROOT stands in the
        /// octave at or below the LOWEST SOUNDING note — then moved by whole
        /// octaves, if need be, so the root stands from A3 (the A below middle
        /// C) to A4 (D367 and its first amendment, 2026-10-16).</item>
        /// <item>Each notehead carries the color of the channel holding its
        /// pitch class (<paramref name="colorOfPitchClass"/>; null = the
        /// column's own ink).</item>
        /// </list>
        /// The Harmonic Analyzer Studio's own root-position display
        /// (<see cref="BuildRootPositionChord"/>) shows sounding tones only as
        /// well since D163 (2026-08-13), without this method's pitch-class
        /// dedup, channel colors, or register rule.
        /// </summary>
        public static List<GrandStaffChordControl.SpelledChordNote>? BuildSoundingRootPositionChord(
            HarmonicAnalyzer an, IReadOnlyList<int> soundingPitches,
            Func<int, System.Windows.Media.Color?>? colorOfPitchClass)
        {
            try
            {
                if (an == null || an.ChordRootIdx < 0) return null;
                System.Windows.Media.Color? ColorOf(int midi)
                    => colorOfPitchClass?.Invoke(((midi % 12) + 12) % 12);

                // The octave (one pitch class): D91's root-with-octave-above
                // display stands — a single head could not show an octave at
                // all. Both heads take the class's channel color.
                if (an.RectifiedChords == null)
                {
                    if (an.Notes == null || an.ChordRootIdx >= an.Notes.Length) return null;
                    Pitch? root = an.Notes[an.ChordRootIdx]?.m_pitch;
                    if (root == null || root.ToneName == ToneName.X) return null;
                    var rootColor = ColorOf(root.Midi);
                    int rootMidi0 = MoveIntoRootBand(root.Midi);   // D367
                    return new List<GrandStaffChordControl.SpelledChordNote>
                    {
                        new(rootMidi0, (int)root.ToneName,
                            SpelledAccidentalOf(root.PitchAccidental), rootColor),
                        new(rootMidi0 + 12, (int)root.ToneName,
                            SpelledAccidentalOf(root.PitchAccidental), rootColor),
                    };
                }

                // D164: the SELECTED root's row, exactly as BuildRootPositionChord.
                if (an.SelectedRootRowIdx < 0) return null;
                int row = an.SelectedRootRowIdx;
                int top = an.RectifiedChordMetaData[row].top;
                var notes = new List<GrandStaffChordControl.SpelledChordNote>();
                var seenPcs = new HashSet<int>();
                int maxMidi = 0;
                for (int i = 0; i <= top; i++)
                {
                    var cp = an.RectifiedChords[row, i];
                    if (cp == null || cp.ToneName == ToneName.X) continue;
                    if (cp.m_isInterpolated) continue;               // not sounding — never shown
                    if (!seenPcs.Add(((cp.Midi % 12) + 12) % 12)) continue; // one head per class
                    notes.Add(new GrandStaffChordControl.SpelledChordNote(
                        cp.Midi, (int)cp.ToneName, SpelledAccidentalOf(cp.PitchAccidental),
                        ColorOf(cp.Midi)));
                    if (cp.Midi > maxMidi) maxMidi = cp.Midi;
                }
                // The added tones (unseated from the stack) sit compactly above
                // the stack top as before (D23), one head per class — the SAME
                // row's added tones (D164).
                foreach (var u in an.RectifiedChordMetaData[row].unseatedTones)
                {
                    if (!seenPcs.Add(((u.Midi % 12) + 12) % 12)) continue;
                    int place = maxMidi + 1;
                    place += (((u.Midi % 12) - place) % 12 + 12) % 12;
                    notes.Add(new GrandStaffChordControl.SpelledChordNote(
                        place, (int)u.ToneName, SpelledAccidentalOf(u.PitchAccidental),
                        ColorOf(u.Midi)));
                    maxMidi = place;
                }
                if (notes.Count == 0) return null;

                // The register: the ROOT stands in the octave at or below the
                // lowest sounding note (the arrangement rides the music's own
                // register instead of the analyzer's).
                if (soundingPitches != null && soundingPitches.Count > 0)
                {
                    int lowest = soundingPitches.Min();
                    int rootMidi = notes[0].MidiPitch;
                    int k = (int)Math.Ceiling((rootMidi - lowest) / 12.0);
                    if (k != 0)
                        for (int i = 0; i < notes.Count; i++)
                            notes[i] = notes[i] with { MidiPitch = notes[i].MidiPitch - 12 * k };
                }
                // D367 and its first amendment: the root stands from the A below
                // middle C to the A above it — the arrangement moves by whole
                // octaves until it does.
                int shift = MoveIntoRootBand(notes[0].MidiPitch) - notes[0].MidiPitch;
                if (shift != 0)
                    for (int i = 0; i < notes.Count; i++)
                        notes[i] = notes[i] with { MidiPitch = notes[i].MidiPitch + shift };
                return notes;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>D367 (2026-10-16): the lowest the cursor-chord window's root-position
        /// root may stand — A3, the A below middle C.</summary>
        public const int CursorChordRootFloorMidi = 57;

        /// <summary>D367 first amendment (2026-10-16): the highest it may stand — A4, an
        /// octave above <see cref="CursorChordRootFloorMidi"/>.</summary>
        public const int CursorChordRootCeilingMidi = CursorChordRootFloorMidi + 12;

        /// <summary>The pitch moved by whole octaves into A3..A4 (both ends included);
        /// a pitch already there is unchanged.</summary>
        private static int MoveIntoRootBand(int midi)
        {
            while (midi < CursorChordRootFloorMidi) midi += 12;
            while (midi > CursorChordRootCeilingMidi) midi -= 12;
            return midi;
        }
    }
}
