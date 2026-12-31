using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;

namespace Zylafaun.Services.Composing
{
    /// <summary>
    /// Ruling C180 fourth amendment (2026-12-08; his "yes, build it on a switch"). The plan
    /// cut from the given melody (ruling C154) ends a section where the melody has a note
    /// the mode closes on, and the section's cadence stood on that note itself: the mode's
    /// final, fifth or third, and no other degree. Measured: 29% of the program's full
    /// cadences stood on the third (Palestrina's 0 to 12% by mode) and 1% on the fourth
    /// (his 2 to 38%). With the technique's switch on, the cuts stay where they are and the
    /// cadence's tone is DRAWN among the tones whose chord holds the melody's note there:
    /// the note itself, the tone a third below it (the note is that tone's third) and the
    /// tone a fifth below it (the note is its fifth), at Palestrina's shares of the degrees
    /// his full cadences inside a movement stand on, for the piece's mode.
    /// <para>The shares are not used as weights directly: the final's chord holds every
    /// note the cuts fall on, so plain weights would put nearly every cadence on the final
    /// (his ruling of 2026-08-21: a realized rate must equal its measured value). The
    /// shares each note's tones are drawn at are fitted to the piece's own cuts, by
    /// alternately scaling the degrees to his shares and the notes to their counts, so
    /// that the degrees of the piece's cadences come as near to his shares as the
    /// melody's notes at the cuts allow.</para>
    /// <para>A pure function of the melody's notes at the cuts, the mode and the shares
    /// (ruling D78); the draws are of the melody and the place.</para>
    /// </summary>
    internal static class CadenceDegreeDraw
    {
        /// <summary>His shares (the final, 2, 3, 4, 5, 6, 7) for one of the technique's
        /// fitted modes ("Dorian", "Hypodorian" and so on); any other name reads the
        /// shares of all his movements together. Lassus has tables of his own, one for each
        /// of the eight modes (ruling C200 and its first amendment).</summary>
        public static double[] DegreesFor(string fittedMode, string? style = null)
        {
            if (style == Styles.StyleLibrary.Lassus)
                return LassusDegrees.TryGetValue(fittedMode, out var his) ? his : Lassus;
            string family = fittedMode.StartsWith("Hypo", StringComparison.Ordinal) && fittedMode.Length > 4
                ? char.ToUpperInvariant(fittedMode[4]) + fittedMode[5..]
                : fittedMode;
            if (style == Styles.StyleLibrary.Gesualdo)
                return GesualdoDegrees.TryGetValue(family, out var counted) ? counted : Gesualdo;
            Generators.Counterpoint.PalestrinaValueReads.Note("cadence degrees drawn by mode");
            return family switch
            {
                "Dorian" => Dorian, "Phrygian" => Phrygian, "Lydian" => Lydian,
                "Mixolydian" => Mixolydian, "Aeolian" => Aeolian, "Ionian" => Ionian,
                _ => AllModes,
            };
        }

        // Palestrina's full cadences INSIDE a movement (more than four semibreves before its
        // end), 499 four-voice movements, by the degree over the mode's final they stand on
        // (the scratch probe Audit1208Probe, FULL-DEGREES-INSIDE): Dorian 789, Phrygian 144,
        // Lydian 278, Mixolydian 624, Aeolian 559, Ionian 231 (all 2,653). A full cadence:
        // a close that arrives, its rising voice suspended, its lowest voice leaping a fourth
        // up or a fifth down into it or itself the falling voice.
        public static readonly double[] Dorian = { 36.5, 8.1, 6.0, 6.8, 37.6, 0.0, 4.9 };
        public static readonly double[] Phrygian = { 20.1, 2.1, 12.5, 38.2, 0.0, 16.7, 10.4 };
        public static readonly double[] Lydian = { 38.1, 6.8, 11.5, 4.7, 35.6, 2.9, 0.4 };
        public static readonly double[] Mixolydian = { 41.2, 7.5, 0.0, 26.3, 19.2, 4.3, 1.4 };
        public static readonly double[] Aeolian = { 40.3, 0.4, 10.0, 26.1, 12.2, 5.0, 6.1 };
        public static readonly double[] Ionian = { 42.0, 6.5, 8.2, 2.2, 30.3, 10.8, 0.0 };
        public static readonly double[] AllModes = { 38.0, 5.6, 6.6, 16.6, 24.8, 4.3, 4.0 };

        // Lassus's, for a mode no table names, ruling C200 (2026-12-23): his suspension cadences
        // inside a piece, 26 four-voice pieces, 119 cadences, all modes together. On the final 48%,
        // the fifth 26, the fourth 9.
        public static readonly double[] Lassus = { 48.0, 5.0, 3.5, 9.0, 26.0, 3.5, 5.0 };

        // Lassus's by mode, ruling C200 first amendment (2026-12-23): Andreas Pfisterer, Studien zur
        // Kompositionstechnik bei Orlando di Lasso (2008), Table 3.6, p. 110: the inner cadences of
        // the Glorias of his Masses, those that stand at a break of the text, of every kind, in
        // percent of each mode's. His modes by number and final; in brackets how many Glorias:
        // Dorian I on G (6), Hypodorian II on G (11), Phrygian and Hypophrygian III on E (4), Lydian V
        // on F (3), Hypolydian VI on F (5), Mixolydian VII on G (4), Hypomixolydian VIII on G (8),
        // Aeolian and Hypoaeolian I on A (2). The mode on C stands in one Mass only (VI on C), so
        // Ionian and Hypoionian take the mean of that Mass and the eight on F, which he mostly
        // writes with B flat. By these the Phrygian piece closes on the fourth, the sixth and the
        // third, and on the final once in nine; the mode on A closes on the fourth more than on
        // the fifth, as Palestrina's does.
        private static readonly double[] LassusOnA = { 38, 0, 19, 21, 11, 6, 4 };
        private static readonly double[] LassusOnE = { 11, 3, 21, 33, 1, 24, 7 };
        private static readonly double[] LassusOnC = { 44, 8, 3, 7, 36, 3, 0 };
        public static readonly IReadOnlyDictionary<string, double[]> LassusDegrees = new Dictionary<string, double[]>
        {
            ["Dorian"] = new double[] { 28, 8, 19, 3, 38, 0, 5 },
            ["Hypodorian"] = new double[] { 29, 6, 20, 5, 30, 0, 11 },
            ["Phrygian"] = LassusOnE, ["Hypophrygian"] = LassusOnE,
            ["Lydian"] = new double[] { 44, 3, 3, 4, 41, 4, 0 },
            ["Hypolydian"] = new double[] { 42, 11, 3, 9, 32, 3, 0 },
            ["Mixolydian"] = new double[] { 32, 11, 0, 16, 33, 4, 3 },
            ["Hypomixolydian"] = new double[] { 41, 9, 0, 30, 17, 2, 4 },
            ["Aeolian"] = LassusOnA, ["Hypoaeolian"] = LassusOnA,
            ["Ionian"] = LassusOnC, ["Hypoionian"] = LassusOnC,
        };

        // Gesualdo's (ruling C204 twenty-ninth amendment, 2026-12-31): the suspension cadences
        // inside his 107 five-voice madrigals (more than two semibreves before the end, lengths
        // doubled), 473 of them, by the degree over the final they stand on, every degree counted.
        // Until then the final, fifth and fourth alone were counted, and the rest was split as
        // Lassus's table splits it. All modes together, for a mode no table names:
        public static readonly double[] Gesualdo = { 23.3, 9.3, 17.3, 15.2, 14.4, 9.3, 11.2 };

        // By mode, the authentic and the plagal together. In the modes with a minor third his cadences go
        // to the third and the seventh, in those with a major third to the second and the sixth.
        public static readonly IReadOnlyDictionary<string, double[]> GesualdoDegrees = new Dictionary<string, double[]>
        {
            ["Dorian"] = new[] { 23.0, 5.6, 23.8, 17.5, 15.9, 0.8, 13.5 },      // 126 cadences
            ["Phrygian"] = new[] { 16.7, 0.0, 30.6, 11.1, 5.6, 13.9, 22.2 },    // 36
            ["Lydian"] = new[] { 25.0, 10.5, 9.2, 11.8, 17.1, 21.1, 5.3 },      // 76
            ["Mixolydian"] = new[] { 17.5, 22.8, 5.3, 24.6, 14.0, 8.8, 7.0 },   // 57
            ["Aeolian"] = new[] { 24.8, 2.7, 23.0, 17.7, 13.3, 3.5, 15.0 },     // 113
            ["Ionian"] = new[] { 30.4, 23.9, 2.2, 2.2, 15.2, 21.7, 4.4 },       // 46
        };

        /// <summary>The tones a cadence may stand on where the melody has
        /// <paramref name="note"/>: the note itself; the mode's tone a third below it, where
        /// that tone's fifth is in the mode too; the mode's tone a perfect fifth below it.
        /// The two other tones are given in the octave nearest the mode's final, as the
        /// form planner places a cadence's tone, so that the voices' closing tones stay in
        /// their ranges (measured: with the tone taken a fifth under a low melody note, 19 of
        /// 96 pieces did not finish, the lowest voice being asked under its range).</summary>
        public static IReadOnlyList<int> Candidates(int note, ModeContext mode)
        {
            int NearestTheFinal(int tone)
            {
                int offset = ((tone - mode.Finalis) % 12 + 12) % 12;
                return offset <= 6 ? mode.Finalis + offset : mode.Finalis + offset - 12;
            }
            var tones = new List<int> { note };
            foreach (int third in new[] { 4, 3 })
                if (mode.IsInMode(note - third) && mode.IsInMode(note - third + 7))
                {
                    tones.Add(NearestTheFinal(note - third));
                    break;
                }
            if (mode.IsInMode(note - 7)) tones.Add(NearestTheFinal(note - 7));
            return tones;
        }

        /// <summary>Test tap, per thread; null in the app: the melody's notes at the cuts, the
        /// mode and the tones drawn, each time <see cref="Draw"/> has drawn.</summary>
        [ThreadStatic] internal static Action<IReadOnlyList<int>, ModeContext, IReadOnlyList<int>>? ProbeDrawn;

        /// <summary>For each of the melody's notes at the piece's cuts (a pitch; a negative
        /// number = a cut that takes no draw), the tone its cadence stands on; -1 where
        /// nothing is drawn (no draw asked, or no tone of the note's chord has a share).</summary>
        public static IReadOnlyList<int> Draw(
            IReadOnlyList<int> cutNotes, ModeContext mode, IReadOnlyList<double> shares, long seed)
        {
            var drawnTones = DrawTones(cutNotes, mode, shares, seed);
            ProbeDrawn?.Invoke(cutNotes, mode, drawnTones);
            return drawnTones;
        }

        private static IReadOnlyList<int> DrawTones(
            IReadOnlyList<int> cutNotes, ModeContext mode, IReadOnlyList<double> shares, long seed)
        {
            var result = Enumerable.Repeat(-1, cutNotes.Count).ToArray();
            if (shares is not { Count: 7 }) return result;
            static int Pc(int p) => ((p % 12) + 12) % 12;

            // One row for each pitch name the cuts fall on; its tones by degree.
            var rows = cutNotes.Where(n => n >= 0).Select(Pc).Distinct().OrderBy(pc => pc).ToList();
            if (rows.Count == 0) return result;
            var count = rows.Select(pc => (double)cutNotes.Count(n => n >= 0 && Pc(n) == pc)).ToArray();
            var fitted = new double[rows.Count, 7];
            var reachable = new bool[7];
            for (int r = 0; r < rows.Count; r++)
                foreach (int tone in Candidates(rows[r] + 60, mode))
                {
                    int d = LineEndingClosePlanner.DegreeIndex(tone, mode.Finalis);
                    if (shares[d] <= 0) continue;
                    fitted[r, d] = shares[d];
                    reachable[d] = true;
                }
            double all = count.Sum();
            double reachableSum = Enumerable.Range(0, 7).Where(d => reachable[d]).Sum(d => shares[d]);
            if (reachableSum <= 0) return result;
            var target = Enumerable.Range(0, 7).Select(d => reachable[d] ? all * shares[d] / reachableSum : 0.0).ToArray();

            // The fitting: the degrees scaled to his shares, then the notes to their counts,
            // by turns; it ends on the notes, so each row is a set of shares for its note.
            for (int pass = 0; pass < 60; pass++)
            {
                for (int d = 0; d < 7; d++)
                {
                    double column = 0;
                    for (int r = 0; r < rows.Count; r++) column += fitted[r, d];
                    if (column <= 0) continue;
                    for (int r = 0; r < rows.Count; r++) fitted[r, d] *= target[d] / column;
                }
                for (int r = 0; r < rows.Count; r++)
                {
                    double row = 0;
                    for (int d = 0; d < 7; d++) row += fitted[r, d];
                    if (row <= 0) continue;
                    for (int d = 0; d < 7; d++) fitted[r, d] *= count[r] / row;
                }
            }

            for (int i = 0; i < cutNotes.Count; i++)
            {
                int note = cutNotes[i];
                if (note < 0) continue;
                int r = rows.IndexOf(Pc(note));
                double sum = 0;
                for (int d = 0; d < 7; d++) sum += fitted[r, d];
                if (sum <= 0) continue;
                double mark = LineEndingClosePlanner.Roll(seed, i, Pc(note), 0x184) * sum;
                int drawn = -1;
                for (int d = 0; d < 7; d++)
                {
                    if (fitted[r, d] <= 0) continue;
                    drawn = d;
                    mark -= fitted[r, d];
                    if (mark < 0) break;
                }
                foreach (int tone in Candidates(note, mode))
                    if (LineEndingClosePlanner.DegreeIndex(tone, mode.Finalis) == drawn)
                    {
                        result[i] = tone;
                        break;
                    }
            }
            return result;
        }
    }
}
