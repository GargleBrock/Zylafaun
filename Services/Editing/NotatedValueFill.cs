using Zylafaun.Models;

namespace Zylafaun.Services.Editing
{
    /// <summary>
    /// Fills the notated value (<see cref="ChannelEvent.Notated"/>) of every note, chord and rest
    /// of a composition where a part is not yet known — ruling D458, stage 1 of
    /// <c>Design, etc/NOTATED_VALUE_PLAN.md</c>. Run when a composition is saved and when it is
    /// loaded; a part already held is kept.
    ///
    /// <list type="bullet">
    /// <item><b>Length</b>: the event's written value when that value is EXACTLY its length in
    /// chronons — a note value from a whole note to a 128th, up to two dots, a triplet value as
    /// tuplet 3. A length with no single written value (a quarter tied to a 16th held as one
    /// note) is left without one: stage 3 writes such a length as tied notes.</item>
    /// <item><b>Pitch</b>, a note's and each chord tone's: spelled by <see cref="NotePitchSpeller"/>
    /// with the key in force for its channel at the start of its bar
    /// (<see cref="StaffLetterMap.Resolve"/>; stage 1 read the letters the staff is drawn with,
    /// which differ only in a chant section sung with other voices), the note's spelling field
    /// deciding a chromatic neighbour (<see cref="StaffLetterMap.Place"/>). Since stage 2 a
    /// note is spelled as it is written; this fill catches what stands unspelled, and at save
    /// (<see cref="FillAndSpellByKey"/>) spells every note again by its key.</item>
    /// <item>A chord holds the length; each of its tones holds its own pitch with the chord's
    /// length, so a tone read alone gives its whole value.</item>
    /// <item>Artifacts and the a-metric events are left without one (named in the plan).</item>
    /// </list>
    /// </summary>
    public static class NotatedValueFill
    {
        /// <summary>What a fill found, for tests and the measurement.</summary>
        public readonly record struct Counts(
            int Notes, int Rests, int Chords,
            int LengthsHeld, int LengthsWithNoSingleValue, int TupletMembers,
            int PitchesHeld);

        /// <summary>
        /// Fills every missing part in <paramref name="composition"/> and counts what it holds
        /// afterwards.
        /// </summary>
        public static Counts FillMissing(Composition composition) => Fill(composition, respellByKey: false);

        /// <summary>
        /// D458 stage 2, run as a composition is SAVED: fills every missing part as
        /// <see cref="FillMissing"/> does and spells every note again by the key in force at its
        /// bar (<see cref="NotePitchSpeller"/>), so a key signature added, moved or changed since
        /// a note was written, or a note moved into another key's bars, is saved in that key's
        /// letters. A hand-spelled note keeps its letters. Spelling again never changes a key
        /// number: only the letter a pitch is written with.
        /// </summary>
        public static Counts FillAndSpellByKey(Composition composition) => Fill(composition, respellByKey: true);

        private static Counts Fill(Composition composition, bool respellByKey)
        {
            int notes = 0, rests = 0, chords = 0, lengths = 0, noValue = 0, tuplets = 0, pitches = 0;

            foreach (var measure in composition.Measures)
            {
                foreach (var bar in measure.ChannelBars)
                {
                    if (bar == null || bar.EventCount == 0) continue;
                    StaffLetterMap? letters = null;

                    foreach (var ev in bar.Events)
                    {
                        switch (ev)
                        {
                            case ZyNote note:
                                notes++;
                                Count(FillLength(note), ref lengths, ref noValue, ref tuplets);
                                if (respellByKey || !note.Notated.HasPitch)
                                {
                                    letters ??= StaffLetterMap.Resolve(composition, bar.ChannelIndex, measure.StartTime);
                                    FillPitch(note, letters);
                                }
                                if (note.Notated.HasPitch) pitches++;
                                break;

                            case ZyChord chord:
                                chords++;
                                var chordLength = FillLength(chord);
                                Count(chordLength, ref lengths, ref noValue, ref tuplets);
                                foreach (var tone in chord.Notes)
                                {
                                    if (respellByKey || !tone.Notated.HasPitch)
                                    {
                                        letters ??= StaffLetterMap.Resolve(composition, bar.ChannelIndex, measure.StartTime);
                                        FillPitch(tone, letters);
                                    }
                                    tone.Notated = tone.Notated.WithLengthOf(chord.Notated);
                                    if (tone.Notated.HasPitch) pitches++;
                                }
                                break;

                            case ZyRest rest:
                                rests++;
                                Count(FillLength(rest), ref lengths, ref noValue, ref tuplets);
                                break;
                        }
                    }
                }
            }

            return new Counts(notes, rests, chords, lengths, noValue, tuplets, pitches);
        }

        private static void Count(NotatedValue value, ref int lengths, ref int noValue, ref int tuplets)
        {
            if (value.HasLength)
            {
                lengths++;
                if (value.Tuplet != 0) tuplets++;
            }
            else noValue++;
        }

        /// <summary>
        /// Fills <paramref name="ev"/>'s length part from its written value when that value is
        /// exactly its length; returns the event's notated value as it then stands.
        /// </summary>
        public static NotatedValue FillLength(ChannelEvent ev)
        {
            if (ev.Notated.HasLength || ev.MetricChronons is not ulong chronons) return ev.Notated;
            var written = ev.WrittenValue;
            if (written != null
                && written.GetDurationInChronons() == chronons
                && NotatedValue.TryLengthOf(written, out var length))
            {
                ev.Notated = ev.Notated.WithLengthOf(length);
            }
            return ev.Notated;
        }

        /// <summary>
        /// Fills <paramref name="note"/>'s pitch part with the letter, accidental and octave
        /// <paramref name="letters"/> writes its key number with.
        /// </summary>
        public static void FillPitch(ZyNote note, StaffLetterMap letters) => NotePitchSpeller.Spell(note, letters);
    }
}
