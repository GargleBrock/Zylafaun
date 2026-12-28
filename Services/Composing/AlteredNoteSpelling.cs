using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// How a generated note OUTSIDE its mode is written (ruling C186, 2026-12-13, his finding in
    /// measure 20 of an Audit: "something like G, G-flat, G, where the G-flat to G is clearly a
    /// rising half step into the cadence. These should always be F# to G ... but similarly for
    /// other notes"). One rule for every route: the Audit's whole piece
    /// (<see cref="PieceAssembler"/>), the incomplete piece of a dead end, and the notes an agent
    /// generates over a span of a score (C126 ninth amendment, where the rule first stood).
    /// <list type="bullet">
    /// <item>The raised first, fourth and fifth of the mode's diatonic collection are sharps:
    /// C sharp, F sharp and G sharp where the collection is the white keys. The note a semitone
    /// below A is a G sharp where the collection holds one flat, too.</item>
    /// <item>The lowered third and seventh are flats (E flat, B flat), unless the voice rises
    /// from the note by a half step: then it is the raised note below its goal.</item>
    /// <item>Ruling C204 (2026-12-24, the Gesualdo thread): a black key that stands a major
    /// third over another note sounding as it is struck is a sharp (the D sharp of B, D sharp,
    /// F sharp; the A sharp of F sharp, A sharp, C sharp). Palestrina and Lassus write no such
    /// sonority with a flat in it (B with E flat, F sharp with B flat), so their pieces are
    /// spelled as before; a cadence on B in the mode on E made one in a Gesualdo piece.</item>
    /// <item>Ruling C204 ninth amendment (2026-12-25), first of all: a black key that belongs to a complete
    /// major or minor triad is named as that triad is. Where the collection is the white keys, C, F and G
    /// minor, B flat major and minor, E flat and A flat major have flats, and every other triad sharps (the
    /// E flat of C, E flat, G, even where the voice then rises to E; the A sharp of F sharp, A sharp, C sharp).
    /// A mode that holds B flat beside B holds that A sharp by its pitch, so its B flat is named by this rule
    /// too, and is a B flat in every other place. A note tied over a bar line has the name it was struck with,
    /// and one struck again in no triad the name it has in the nearest one along the row.</item>
    /// <item>Ruling C204 seventeenth amendment (2026-12-27): the third of C sharp major, where the collection is the white
    /// keys, is an E sharp, though its pitch is the F of the mode; in a collection with one flat the third of
    /// F sharp major is an A sharp. And the third of F minor without its fifth is an A flat: F sounds with it, and no E.</item>
    /// </list>
    /// <para>Counted in Palestrina's 1,318 written scores (669,400 notes; 399,916 with no
    /// signature, 269,484 with one flat): C sharp, F sharp, G sharp, B flat and E flat are the
    /// only altered notes there are. D flat, G flat, A flat, D sharp and A sharp stand at none,
    /// and no B flat and no E flat rises by a half step.</para>
    /// <para>Before, the Audit named a note from the chord it sounds in alone (D205), and that
    /// names the ROOT of a chord by the key, which is a flat on every black key: the F sharp of
    /// F sharp, A, C, the chord of the rising leading note, came out as G flat.</para>
    /// </summary>
    public static class AlteredNoteSpelling
    {
        private static readonly int[] MajorSteps = { 0, 2, 4, 5, 7, 9, 11 };

        /// <summary>
        /// Names every note of <paramref name="channels"/> attacked from <paramref name="from"/>
        /// up to <paramref name="until"/> that stands outside <paramref name="mode"/>; a note
        /// spelled by hand is left alone. Returns how many were named: none where the mode's
        /// collection is not a diatonic one.
        /// </summary>
        public static int Spell(
            Composition score, IEnumerable<int> channels, ModeContext mode,
            ulong from = 0UL, ulong until = ulong.MaxValue)
        {
            if (score is null) throw new ArgumentNullException(nameof(score));
            if (channels is null) throw new ArgumentNullException(nameof(channels));
            int tonic = CollectionTonic(mode);
            if (tonic < 0) return 0;

            // Ruling C204 (2026-12-24): every note of these channels with its span, to tell a
            // note that stands a major third over another sounding note (the D sharp of B,
            // D sharp, F sharp), which is the raised note whatever its place in the scale.
            var sounding = channels.Distinct()
                .SelectMany(c => score.Measures.Select(m => m.GetChannelBar(c)).Where(b => b is not null)
                    .SelectMany(b => b!.Events.OfType<ZyNote>()))
                .Where(n => n.MetricChronons is not null)
                .Select(n => (Start: n.AbsoluteStartTime, End: n.AbsoluteStartTime + n.MetricChronons!.Value, Pitch: n.MidiNoteNum))
                .ToList();

            int count = 0;
            foreach (int channel in channels.Distinct())
            {
                var notes = score.Measures
                    .Select(m => m.GetChannelBar(channel))
                    .Where(b => b is not null)
                    .SelectMany(b => b!.Events.OfType<ZyNote>())
                    .OrderBy(n => n.AbsoluteStartTime)
                    .ToList();
                for (int i = 0; i < notes.Count; i++)
                {
                    var note = notes[i];
                    if (note.AbsoluteStartTime < from || note.AbsoluteStartTime >= until) continue;
                    // In a mode that holds B flat beside B, the B flat is named here too.
                    bool inTheMode = mode.IsInMode(note.MidiNoteNum);
                    if (note.IsSpellingManual) continue;
                    // A note tied over a bar line is named by the note it is tied from.
                    int struck = i;
                    while (struck > 0 && (notes[struck].Tie & TieFlags.Left) == TieFlags.Left && Repeats(notes[struck - 1], notes[struck])) struck--;
                    if (inTheMode && MajorSteps.Contains(Mod12(note.MidiNoteNum - tonic)))
                    {
                        if (IsARaisedThird(notes[struck]) && WriteAsTheLetterBelow(note)) count++;
                        continue;
                    }
                    bool blackKey = !MajorSteps.Contains(Mod12(note.MidiNoteNum));
                    note.Accidental = !blackKey ? Accidental.Natural
                        : NameInItsTriad(notes, struck) is { } named ? named
                        : inTheMode || Mod12(note.MidiNoteNum - tonic) == 8 && SoundsWith(notes[struck], -3) && !SoundsWith(notes[struck], -4) ? Accidental.Flat
                        : SoundsWith(notes[struck], -4) && !SoundsWith(notes[struck], 4) ? Accidental.Sharp
                        : AccidentalOf(note.MidiNoteNum, NextTone(notes, i), tonic);
                    NotePitchSpeller.SpellWhereItStands(note);
                    count++;
                }
            }
            return count;

            bool SoundsWith(ZyNote note, int above) => sounding.Any(o =>
                o.Start <= note.AbsoluteStartTime && note.AbsoluteStartTime < o.End && Mod12(o.Pitch - note.MidiNoteNum - above) == 0);

            // The E sharp of C sharp, E sharp, G sharp.
            bool IsARaisedThird(ZyNote note)
                => Mod12(note.MidiNoteNum - tonic) == 5 && SoundsWith(note, -4) && Enumerable.Range(0, 12).All(up => up is 0 or 3 or 8 || !SoundsWith(note, up));

            // E sharp for F: the letter of the tone of the collection a semitone below, raised. The key would name the note F
            // again wherever it is drawn or saved, so it is marked as a note whose letters stand until its pitch is changed.
            static bool WriteAsTheLetterBelow(ZyNote note)
            {
                var bar = note.OwningBar ?? note.OwningChord?.OwningBar;
                if (bar?.OwningMeasure is not { Composition: { } composition } measure) return false;
                note.Accidental = Accidental.Sharp;
                var (letter, octave, raised) = StaffLetterMap.Resolve(composition, bar.ChannelIndex, measure.StartTime).Place(note.MidiNoteNum - 1, Accidental.Natural);
                note.Notated = note.Notated.WithPitch(letter, raised + 1, octave);
                note.IsSpellingManual = true;
                return true;
            }

            // The name a note has in the complete triad it is struck in; where it is struck in none, the name
            // the same pitch has where the voice strikes it again after it, then before it. Null: in no triad.
            Accidental? NameInItsTriad(IReadOnlyList<ZyNote> line, int at)
            {
                for (int k = at; k < line.Count && (k == at || Repeats(line[k - 1], line[k])); k++)
                    if (OfTheTriad(line[k]) is { } name) return name;
                for (int k = at - 1; k >= 0 && Repeats(line[k], line[k + 1]); k--)
                    if (OfTheTriad(line[k]) is { } name) return name;
                return null;
            }

            Accidental? OfTheTriad(ZyNote note)
            {
                int tones = 1 << Mod12(note.MidiNoteNum);
                foreach (var o in sounding)
                    if (o.Start <= note.AbsoluteStartTime && note.AbsoluteStartTime < o.End) tones |= 1 << Mod12(o.Pitch);
                for (int root = 0; root < 12; root++)
                    foreach (int third in new[] { 4, 3 })
                    {
                        int triad = (1 << root) | (1 << (root + third) % 12) | (1 << (root + 7) % 12);
                        if ((tones & triad) == triad && (triad & (1 << Mod12(note.MidiNoteNum))) != 0)
                            return (third == 4 ? Mod12(root - tonic) is 3 or 8 or 10 : Mod12(root - tonic) is 0 or 5 or 7 or 10) ? Accidental.Flat : Accidental.Sharp;
                    }
                return null;
            }

            static bool Repeats(ZyNote one, ZyNote two)
                => one.MidiNoteNum == two.MidiNoteNum && one.MetricChronons is ulong length && two.AbsoluteStartTime <= one.AbsoluteStartTime + length;
        }

        /// <summary>The accidental of a pitch outside the collection of the major scale on
        /// <paramref name="tonic"/>; <paramref name="next"/> is the next different pitch the voice
        /// sings with no rest between, or null.</summary>
        internal static Accidental AccidentalOf(int pitch, int? next, int tonic)
        {
            int pitchClass = Mod12(pitch);
            if (MajorSteps.Contains(pitchClass)) return Accidental.Natural;   // a white key outside the collection
            bool raised = Mod12(pitch - tonic) is 1 or 6 or 8
                          || (pitchClass == 8 && tonic == 5)                  // G sharp beside a B flat signature
                          || next == pitch + 1;
            return raised ? Accidental.Sharp : Accidental.Flat;
        }

        // The tonic of the major scale whose seven tones the mode holds, or -1.
        private static int CollectionTonic(ModeContext mode)
        {
            if (mode.PitchClasses.IsDefaultOrEmpty) return -1;
            for (int t = 0; t < 12; t++)
                if (MajorSteps.All(s => mode.IsInMode(60 + t + s))) return t;
            return -1;
        }

        // The next different pitch of the line after notes[at], the note itself repeated or tied
        // over a bar line passed by; null where a rest or the end comes first.
        private static int? NextTone(IReadOnlyList<ZyNote> notes, int at)
        {
            for (int k = at + 1; k < notes.Count; k++)
            {
                var before = notes[k - 1];
                if (before.MetricChronons is not ulong length
                    || notes[k].AbsoluteStartTime > before.AbsoluteStartTime + length) return null;
                if (notes[k].MidiNoteNum != notes[at].MidiNoteNum) return notes[k].MidiNoteNum;
            }
            return null;
        }

        private static int Mod12(int value) => ((value % 12) + 12) % 12;
    }
}
