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
    // AT THE FIFTH (chapter 15): a perfect fifth below every note, throughout: strict
    // parallel organum, the form the style ships with (ruling C213). With either voice
    // doubled at the octave every two voices next to each other are a fifth or a fourth apart.
    //
    // AT THE FOURTH (chapters 13, 17 and 18), which cannot be strictly parallel: "one cannot
    // make symphonious song in as absolute a sense as with the others". A perfect fourth below, wherever a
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
        /// <summary>A fifth below, strictly parallel throughout.</summary>
        Fifth,
        /// <summary>A fourth below, with the boundary tone and the meeting in unison.</summary>
        Fourth,
    }

    /// <summary>What the added voice sings at the fourth where the interval of the treatise's rule is
    /// not permitted: it is not a perfect one (ruling C213), or it is a held second.</summary>
    public enum OrganumWhereRejected
    {
        /// <summary>The chant's own note.</summary>
        Unison,
        /// <summary>The perfect fourth below, under the boundary: A under D, E under A; where the fourth
        /// is a tritone, the perfect fifth: A under E, E under B.</summary>
        FourthOrFifth,
    }

    /// <summary>What a style says of its early organum. A style that holds one has its
    /// added voices written by <see cref="EarlyOrganumWriter"/>.</summary>
    /// <param name="PerfectIntervalsOnly">Whether only the unison, the fourth, the fifth and the octave are
    /// sung (ruling C213). Read at the fourth only: at the fifth no other interval arises.</param>
    /// <param name="WhereAnIntervalIsRejected">What is sung there instead. Read at the fourth only (ruling C210,
    /// second amendment).</param>
    /// <param name="Alternation">Where in the chant the added voices sing.</param>
    public sealed record OrganumProfile(
        OrganumInterval Interval = OrganumInterval.Fifth,
        bool PerfectIntervalsOnly = true,
        OrganumWhereRejected WhereAnIntervalIsRejected = OrganumWhereRejected.Unison,
        ChoirAlternation Alternation = ChoirAlternation.Throughout);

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
        public static IReadOnlyList<IReadOnlyList<VoiceEvent>> Parts(IReadOnlyList<VoiceEvent> phrase) =>
            Split(phrase, (before, note) => RestBetween(before, note) >= Breath);

        /// <summary>The runs of the notes that the added voices sing: all of them where
        /// <paramref name="inOrganum"/>, the starts of the notes in organum, is null.</summary>
        public static IEnumerable<IReadOnlyList<VoiceEvent>> Sung(IReadOnlyList<VoiceEvent> part, IReadOnlySet<long>? inOrganum) =>
            inOrganum is null
                ? new[] { part }
                : Split(part, (before, note) => inOrganum.Contains(before.StartChronons) != inOrganum.Contains(note.StartChronons))
                    .Where(run => inOrganum.Contains(run[0].StartChronons));

        private static long RestBetween(VoiceEvent before, VoiceEvent note) =>
            note.StartChronons - before.StartChronons - before.LengthChronons;

        /// <summary>The notes cut wherever <paramref name="cut"/> says so of two that follow one another.</summary>
        private static IReadOnlyList<IReadOnlyList<VoiceEvent>> Split(
            IReadOnlyList<VoiceEvent> notes, Func<VoiceEvent, VoiceEvent, bool> cut)
        {
            if (notes is null) throw new ArgumentNullException(nameof(notes));
            var runs = new List<IReadOnlyList<VoiceEvent>>();
            var run = new List<VoiceEvent>();
            foreach (var note in notes)
            {
                if (run.Count > 0 && cut(run[^1], note))
                {
                    runs.Add(run);
                    run = new List<VoiceEvent>();
                }
                run.Add(note);
            }
            if (run.Count > 0) runs.Add(run);
            return runs;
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
        /// <param name="whereRejected">What is sung in place of a rejected interval.</param>
        /// <param name="perfectOnly">Whether every interval but the unison, the fourth, the fifth and the
        /// octave is rejected (ruling C213). False = a held second alone is, as the treatise sings.</param>
        public static IReadOnlyList<int?> Write(
            IReadOnlyList<int> principal, OrganumInterval interval, int aboveTheTreatise, bool closes = true,
            IReadOnlyList<long>? lengths = null,
            OrganumWhereRejected whereRejected = OrganumWhereRejected.Unison, bool perfectOnly = false)
        {
            if (principal is null) throw new ArgumentNullException(nameof(principal));
            if (interval == OrganumInterval.Fifth)
                return principal.Select(p => (int?)(p - PerfectFifth)).ToList();

            var chant = principal.Select(p => p - aboveTheTreatise).ToList();
            return AtTheFourth(chant, closes, lengths, whereRejected, perfectOnly).Select(o => o + aboveTheTreatise).ToList();
        }

        /// <summary>The unison, the fourth, the fifth, and their octaves.</summary>
        private static bool IsPerfect(int semitones) => semitones % Octave is 0 or PerfectFourth or PerfectFifth;

        private static int?[] AtTheFourth(
            IReadOnlyList<int> chant, bool closes, IReadOnlyList<long>? lengths, OrganumWhereRejected whereRejected, bool perfectOnly)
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
            ReplaceRejected(chant, organal, closes, lengths, whereRejected, perfectOnly);
            return organal;
        }

        /// <summary>
        /// [EXAMPLES] Where the chant stands a step above the boundary, the added voice stays on the
        /// boundary only while the chant passes through that step: one note, by step from the
        /// boundary to the third above it ("Rex caeli" C, D, E; "humiles" G, A, B) or back ("filius"
        /// on G: B, A, G). Every other such note of the examples is sung in unison ("undisoni" and
        /// "piis" F, D, E). A passing note longer than a crotchet is sung in unison too (the
        /// program's choice; the examples show no lengths).
        /// <para>With <paramref name="perfectOnly"/> no interval but a perfect one is sung: the passing second
        /// and the treatise's own third under E and B are not (ruling C213).</para>
        /// <para><see cref="OrganumWhereRejected.FourthOrFifth"/> departs from the treatise: the added
        /// voice goes under its boundary. The last note, with its repetitions before it, is in unison
        /// either way: there the voices come together. So is a note from which the added voice would then
        /// leap more than a fifth (<see cref="LeapTooFar"/>).</para>
        /// </summary>
        private static void ReplaceRejected(
            IReadOnlyList<int> chant, int?[] organal, bool closes, IReadOnlyList<long>? lengths, OrganumWhereRejected whereRejected, bool perfectOnly)
        {
            var before = (int?[])organal.Clone();
            int close = chant.Count;
            while (closes && close > 0 && chant[close - 1] == chant[^1]) close--;
            var below = new bool[chant.Count];
            for (int i = 0; i < chant.Count; i++)
            {
                if (chant[i] - before[i] is not int interval) continue;
                bool rejected = perfectOnly && !IsPerfect(interval);
                if (!rejected && interval is not (1 or 2)) continue;
                bool passes = i > 0 && i < chant.Count - 1
                    && before[i - 1] == before[i] && before[i + 1] == before[i]
                    && chant[i - 1] != chant[i]
                    && Math.Sign(chant[i + 1] - chant[i]) == Math.Sign(chant[i] - chant[i - 1])
                    && Math.Abs(chant[i + 1] - chant[i - 1]) <= 4
                    && (lengths is null || lengths[i] <= LongestPassingSecond);
                if (passes && !rejected) continue;
                int? consonance = whereRejected == OrganumWhereRejected.FourthOrFifth && i < close
                    ? ConsonanceBelow(chant[i]) : null;
                below[i] = consonance is not null;
                organal[i] = consonance ?? chant[i];
            }

            // One note given up may make the leap to its neighbour too wide in turn.
            for (int i = 0; i < chant.Count; i++)
            {
                if (!below[i] || !(LeapTooFar(organal, i - 1) || LeapTooFar(organal, i))) continue;
                int first = i, last = i;
                while (first > 0 && below[first - 1] && chant[first - 1] == chant[i]) first--;
                while (last < chant.Count - 1 && below[last + 1] && chant[last + 1] == chant[i]) last++;
                for (int n = first; n <= last; n++) (below[n], organal[n]) = (false, chant[n]);
                i = -1;
            }
        }

        /// <summary>The perfect fourth below a sound, or the perfect fifth where the fourth is a tritone;
        /// null where the treatise's scale has neither.</summary>
        private static int? ConsonanceBelow(int sound)
        {
            foreach (int down in new[] { PerfectFourth, PerfectFifth })
                if (sound - down >= LowestSound && IsNatural(sound - down)
                    // The tritus under C is B flat in the treatise's scale: no fourth under E.
                    && sound - down != LowestTetrardus - 1)
                    return sound - down;
            return null;
        }

        /// <summary>Whether the added voice leaps more than a fifth from a note to the next (the
        /// program's choice: in the treatise's examples it never leaps as far as that).</summary>
        private static bool LeapTooFar(IReadOnlyList<int?> organal, int note) =>
            note >= 0 && note < organal.Count - 1 && organal[note] is int from && organal[note + 1] is int to
            && Math.Abs(to - from) > PerfectFifth;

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

        /// <summary>
        /// The notes of an added voice at an interval chosen for it (ruling C218): the same distance from
        /// the chant under every note. The fourth below is the exception, sung by the treatise's
        /// rule as <paramref name="style"/> has it, because under E and B it is a tritone.
        /// </summary>
        /// <param name="part">The chant's notes in one part.</param>
        /// <param name="aboveTheTreatise"><see cref="SemitonesAboveTheTreatise"/>.</param>
        public static IReadOnlyList<VoiceEvent> Voice(
            IReadOnlyList<VoiceEvent> part, ParallelInterval interval, OrganumProfile style, int aboveTheTreatise)
        {
            if (part is null) throw new ArgumentNullException(nameof(part));
            if (style is null) throw new ArgumentNullException(nameof(style));
            return interval == ParallelInterval.FourthBelow
                ? Voice(part, Write(part.Select(n => n.Pitch).ToList(), OrganumInterval.Fourth, aboveTheTreatise,
                        lengths: part.Select(n => n.LengthChronons).ToList(),
                        whereRejected: style.WhereAnIntervalIsRejected, perfectOnly: style.PerfectIntervalsOnly),
                    above: false, place: 1)
                : part.Select(n => new VoiceEvent(n.StartChronons, n.LengthChronons, n.Pitch + ParallelIntervals.Semitones(interval))).ToList();
        }
    }
}
