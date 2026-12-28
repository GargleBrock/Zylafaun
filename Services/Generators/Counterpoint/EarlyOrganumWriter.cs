using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services.Generators.Counterpoint
{
    // ─────────────────────────────────────────────────────────────────────────
    // Early organum as Musica enchiriadis teaches it (chapters 13 to 18; read in
    // Rob C. Wegman's edition and translation).
    //
    // The added voice (vox organalis) is not searched for and not weighed: the
    // treatise says which note it sings against each note of the chant (vox
    // principalis). So this writer has no seed, and the same chant always has the
    // same organum.
    //
    // AT THE FIFTH (chapter 15): a perfect fifth below every note, throughout.
    //
    // AT THE FOURTH (chapters 13, 17 and 18): a perfect fourth below, wherever a
    // correct fourth is to be had. The treatise's scale is built of like
    // tetrachords (tone, semitone, tone) whose fourth sound, the TETRARDUS, is C,
    // G, d and a. The fourth below a DEUTERUS (E, B) is a tritone, so the added
    // voice "never descends to a position below the tetrardus sound" and "lingers
    // on one and the same sound so long as it finds no correct response in its
    // undersecond". Which tetrardus is the boundary, the end of the phrase says:
    // the one the phrase ends on, or the nearest one under its end. At the end the
    // two voices "come together in one". Its unit is the particula, a colon or a comma
    // of the text, not the whole melody; here every breath of the chant ends one (Parts).
    //
    // Rules read out of the treatise's seven worked examples, which its words do
    // not state outright, are marked [EXAMPLES].
    //
    // Pure: no UI, no blackboard, no asset. MIDI pitches and chronons.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>The interval at which the added voice of early organum follows the chant.</summary>
    public enum OrganumInterval
    {
        /// <summary>A fourth below, with the boundary tone and the meeting in unison.</summary>
        Fourth,
        /// <summary>A fifth below, parallel throughout.</summary>
        Fifth,
    }

    /// <summary>What a style says of its early organum. A style that holds one has its
    /// added voices written by <see cref="EarlyOrganumWriter"/>.</summary>
    public sealed record OrganumProfile(OrganumInterval Interval = OrganumInterval.Fourth);

    /// <summary>Writes the added voice of early organum, one part of the chant at a time.</summary>
    public static class EarlyOrganumWriter
    {
        // The treatise's own register: the finals D, E, F, G are D3 to G3.
        private const int FinalD = 50, FinalE = 52, FinalF = 53, FinalG = 55;

        /// <summary>The lowest sound of the treatise's scale (G2).</summary>
        private const int LowestSound = 43;

        /// <summary>The lowest tetrardus (C3); the others stand a fifth apart above it.</summary>
        private const int LowestTetrardus = 48;

        private const int PerfectFourth = 5, PerfectFifth = 7, Octave = 12;

        /// <summary>The shortest rest of the chant that ends a part (a crotchet); a shorter one is
        /// the articulation of a note.</summary>
        private const long Breath = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

        /// <summary>The longest second sung against the boundary (a crotchet), as the chant passes.</summary>
        private const long LongestPassingSecond = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

        /// <summary>The share of a part's notes on E or B from which it is sung without organum.
        /// The treatise says "mostly"; in its example 5 notes of 11 stand on B.</summary>
        private const double DwellingShare = 0.4;

        /// <summary>
        /// The parts of a phrase, each with its own boundary and its own meeting in unison: the
        /// chant's notes between one breath and the next.
        /// </summary>
        public static IReadOnlyList<IReadOnlyList<VoiceEvent>> Parts(IReadOnlyList<VoiceEvent> phrase)
        {
            if (phrase is null) throw new ArgumentNullException(nameof(phrase));
            var parts = new List<IReadOnlyList<VoiceEvent>>();
            var part = new List<VoiceEvent>();
            foreach (var note in phrase)
            {
                if (part.Count > 0
                    && note.StartChronons - part[^1].StartChronons - part[^1].LengthChronons >= Breath)
                {
                    parts.Add(part);
                    part = new List<VoiceEvent>();
                }
                part.Add(note);
            }
            if (part.Count > 0) parts.Add(part);
            return parts;
        }

        /// <summary>
        /// How many semitones the chant stands above the treatise's register: its final is
        /// taken for D, E, F or G by the tones around it in the mode, so a chant on any final
        /// (A with the scale of D, for one) is read as the treatise would write it.
        /// </summary>
        public static int SemitonesAboveTheTreatise(int finalis, ModeContext mode)
        {
            bool Holds(int step) => mode.IsInMode(finalis + step);
            int treatiseFinal;
            if (mode.PitchClasses.IsDefaultOrEmpty)
            {
                // A mode that names no tones: by the final's own letter.
                treatiseFinal = (((finalis % Octave) + Octave) % Octave) switch
                {
                    2 or 9 => FinalD,
                    4 or 11 => FinalE,
                    5 or 0 => FinalF,
                    7 => FinalG,
                    _ => FinalD,
                };
            }
            else if (Holds(1) && !Holds(2)) treatiseFinal = FinalE;
            else if (Holds(3) && !Holds(4)) treatiseFinal = FinalD;
            else if (Holds(-1) && !Holds(-2)) treatiseFinal = FinalF;
            else treatiseFinal = FinalG;
            return finalis - treatiseFinal;
        }

        /// <summary>
        /// The added voice for one phrase, one entry for each note of the chant; null entries
        /// where the added voice is silent.
        /// </summary>
        /// <param name="principal">The chant's pitches.</param>
        /// <param name="interval">The fourth or the fifth.</param>
        /// <param name="aboveTheTreatise"><see cref="SemitonesAboveTheTreatise"/>.</param>
        /// <param name="closes">False for a part of a phrase that does not end it: the voices
        /// then do not meet on its last note.</param>
        /// <param name="lengths">The chant's note lengths in chronons. Null = every note is short,
        /// as the treatise's examples, which show no lengths, are read.</param>
        public static IReadOnlyList<int?> Write(
            IReadOnlyList<int> principal, OrganumInterval interval, int aboveTheTreatise, bool closes = true,
            IReadOnlyList<long>? lengths = null)
        {
            if (principal is null) throw new ArgumentNullException(nameof(principal));
            if (interval == OrganumInterval.Fifth)
                return principal.Select(p => (int?)(p - PerfectFifth)).ToList();

            var chant = principal.Select(p => p - aboveTheTreatise).ToList();
            return AtTheFourth(chant, closes, lengths).Select(o => o + aboveTheTreatise).ToList();
        }

        private static int?[] AtTheFourth(IReadOnlyList<int> chant, bool closes, IReadOnlyList<long>? lengths)
        {
            var organal = new int?[chant.Count];
            if (chant.Count == 0 || TakesNoOrganum(chant)) return organal;

            int[] boundary = Boundaries(chant);
            bool CorrectFourth(int note) => chant[note] - PerfectFourth >= boundary[note]
                && IsNatural(chant[note] - PerfectFourth);

            for (int i = 0; i < chant.Count; i++)
                organal[i] = CorrectFourth(i)
                    ? chant[i] - PerfectFourth
                    : chant[i] < boundary[i] ? chant[i] : TetrardusAtOrUnder(chant[i]);

            // [EXAMPLES] The opening. The voices begin in unison, unless the phrase can be begun
            // at the fourth: "Tu patris" begins D over A and rises to F over C; "Rex caeli" (C, D,
            // E), "modulis" (G, B) and "Tu patris" on E and on G rise, or stand, where no correct
            // fourth is to be had, and begin in unison.
            int afterOpening = 0;
            while (afterOpening < chant.Count && chant[afterOpening] == chant[0]) afterOpening++;
            bool rises = afterOpening < chant.Count && chant[afterOpening] > chant[0];
            bool fourthAfterwards = afterOpening < chant.Count && CorrectFourth(afterOpening);
            int fourthBelow = chant[0] - PerfectFourth;
            bool opensAtTheFourth = CorrectFourth(0)
                ? !rises || fourthAfterwards
                : rises && fourthAfterwards && fourthBelow >= LowestSound && IsNatural(fourthBelow)
                    // The tritus under C is B flat in the treatise's scale: no fourth under E.
                    && fourthBelow != LowestTetrardus - 1;
            for (int i = 0; i < afterOpening; i++)
                organal[i] = opensAtTheFourth ? fourthBelow : chant[i];

            if (closes)
            {
                // The end: "they come together in one". A chant that comes up to its last note from
                // under the boundary is met one note sooner (the program's choice).
                organal[^1] = chant[^1];
                if (chant.Count >= 2 && chant[^2] < boundary[^1]) organal[^2] = chant[^2];
            }
            MeetWhereASecondWouldStand(chant, organal, lengths);
            return organal;
        }

        /// <summary>
        /// [EXAMPLES] Where the chant stands a step above the boundary, the added voice stays on the
        /// boundary only while the chant passes through that step: one note, by step from the
        /// boundary to the third above it ("Rex caeli" C, D, E; "humiles" G, A, B) or back ("filius"
        /// on G: B, A, G). Every other such note of the examples is sung in unison ("undisoni" and
        /// "piis" F, D, E). A passing note longer than a crotchet is sung in unison too (the
        /// program's choice; the examples show no lengths).
        /// </summary>
        private static void MeetWhereASecondWouldStand(
            IReadOnlyList<int> chant, int?[] organal, IReadOnlyList<long>? lengths)
        {
            var before = (int?[])organal.Clone();
            for (int i = 0; i < chant.Count; i++)
            {
                if (chant[i] - before[i] is not (1 or 2)) continue;
                bool passes = i > 0 && i < chant.Count - 1
                    && before[i - 1] == before[i] && before[i + 1] == before[i]
                    && chant[i - 1] != chant[i]
                    && Math.Sign(chant[i + 1] - chant[i]) == Math.Sign(chant[i] - chant[i - 1])
                    && Math.Abs(chant[i + 1] - chant[i - 1]) <= 4
                    && (lengths is null || lengths[i] <= LongestPassingSecond);
                if (!passes) organal[i] = chant[i];
            }
        }

        /// <summary>
        /// The boundary under each note: the tetrardus the part ends on, or the nearest one under
        /// its end. No part of the treatise's examples goes under its boundary. A longer part that
        /// does takes, back from its last note under the boundary, the boundary of that note, as if
        /// a part ended there (the program's choice); so the added voice does not sing long
        /// stretches in unison with a chant that ends high.
        /// </summary>
        private static int[] Boundaries(IReadOnlyList<int> chant)
        {
            var boundary = new int[chant.Count];
            int note = chant.Count - 1;
            while (note >= 0)
            {
                int tetrardus = TetrardusAtOrUnder(chant[note]);
                do boundary[note--] = tetrardus;
                while (note >= 0 && chant[note] >= tetrardus);
            }
            return boundary;
        }

        /// <summary>A part that "mostly proceeds on the deuterus sound does not allow any organal
        /// response" (chapter 18, "Tu patris" on F): the chant is sung alone.</summary>
        private static bool TakesNoOrganum(IReadOnlyList<int> chant)
        {
            var counts = chant.GroupBy(s => s).Select(g => (Sound: g.Key, Count: g.Count()))
                .OrderByDescending(g => g.Count).ToList();
            return IsDeuterusWithoutAFourth(counts[0].Sound)
                && counts[0].Count >= DwellingShare * chant.Count
                && (counts.Count == 1 || counts[0].Count > counts[1].Count);
        }

        /// <summary>E and B of the treatise's two lower tetrachords, whose fourth below is a tritone.</summary>
        private static bool IsDeuterusWithoutAFourth(int sound) => sound is FinalE or FinalE + PerfectFifth;

        /// <summary>The tetrardus on a sound or the nearest one under it; the lowest for a sound under them all.</summary>
        private static int TetrardusAtOrUnder(int sound) =>
            sound < LowestTetrardus ? LowestTetrardus : sound - (sound - LowestTetrardus) % PerfectFifth;

        /// <summary>True for the tones C D E F G A B.</summary>
        private static bool IsNatural(int sound) =>
            (((sound % Octave) + Octave) % Octave) is 0 or 2 or 4 or 5 or 7 or 9 or 11;

        /// <summary>
        /// The notes of one written voice over one phrase. Composite organum (chapters 14 and 15)
        /// doubles either voice at the octave: from the chant outwards, downwards the added voice,
        /// then the chant an octave lower; upwards the added voice an octave higher, then the chant
        /// an octave higher.
        /// </summary>
        /// <param name="phrase">The chant's notes in the phrase.</param>
        /// <param name="organal"><see cref="Write"/> for the same notes.</param>
        /// <param name="above">Whether the voice stands above the chant.</param>
        /// <param name="place">Its place on that side, 1 the nearest to the chant.</param>
        public static IReadOnlyList<VoiceEvent> Voice(
            IReadOnlyList<VoiceEvent> phrase, IReadOnlyList<int?> organal, bool above, int place)
        {
            bool doublesTheChant = place % 2 == 0;
            int octaves = above ? (place + 1) / 2 : -(place / 2);
            var notes = new List<VoiceEvent>(phrase.Count);
            for (int i = 0; i < phrase.Count; i++)
                if ((doublesTheChant ? phrase[i].Pitch : organal[i]) is int pitch)
                    notes.Add(new VoiceEvent(phrase[i].StartChronons, phrase[i].LengthChronons, pitch + Octave * octaves));
            return notes;
        }
    }
}
