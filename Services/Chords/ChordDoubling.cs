using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Chords
{
    /// <summary>
    /// Decides where a chord's DOUBLING goes — the note the keypad's + adds to a chord
    /// selected whole (ruling D178). The doubled pitch class is one the chord already
    /// holds; what this class decides is the DIRECTION: a new soprano note above the
    /// chord's top, or a new bass note below its bottom.
    ///
    /// <para><b>The rule is his (2026-08-15), and it is notational:</b> "use the pitches in
    /// the chord to determine which staff they would fit on, most closely centered on that
    /// staff, or if they exceed it, such that the number of ledger lines required to notate
    /// it are minimal and equally spaced above and below to the extent possible." So each
    /// candidate — the chord plus the next chord pitch class above, the chord plus the next
    /// below — is scored on the staff it best fits (treble or bass): first by the total
    /// ledger lines it needs there, then by how evenly those ledger lines fall above and
    /// below the staff, then by how closely the chord centers on the staff. The candidate
    /// scoring better wins; a dead tie goes up, which with a symmetric score is an
    /// arbitrary pick and is named as one.</para>
    ///
    /// <para>Ledger lines are counted on DIATONIC staff positions (letter steps), the way
    /// notation actually draws them — one new line for every second letter step past the
    /// staff's outer line — with each pitch class on its plain letter (the flat/sharp of a
    /// spelling moves no notehead off its line or space).</para>
    /// </summary>
    public static class ChordDoubling
    {
        // The two staves, as diatonic positions (octave * 7 + letter, C = 0 … B = 6):
        // treble E4..F5, bass G2..A3.
        private const int TrebleBottomLine = 30;   // E4
        private const int TrebleTopLine = 38;      // F5
        private const int BassBottomLine = 18;     // G2
        private const int BassTopLine = 26;        // A3

        /// <summary>
        /// The pitch the + key adds to <paramref name="pitches"/>: the nearest pitch above
        /// the top, or below the bottom, whose pitch class the chord already holds —
        /// whichever direction keeps the enlarged chord best seated on its staff. Null when
        /// the chord is empty or neither direction has room in the MIDI range.
        /// </summary>
        public static int? Choose(IReadOnlyList<int> pitches)
        {
            if (pitches == null || pitches.Count == 0) return null;

            var pitchClasses = new HashSet<int>(pitches.Select(Mod12));
            int top = pitches.Max();
            int bottom = pitches.Min();

            int? up = null;
            for (int p = top + 1; p <= 127; p++)
                if (pitchClasses.Contains(Mod12(p))) { up = p; break; }

            int? down = null;
            for (int p = bottom - 1; p >= 0; p--)
                if (pitchClasses.Contains(Mod12(p))) { down = p; break; }

            if (up == null) return down;
            if (down == null) return up;

            var upScore = ScoreOnBestStaff(pitches.Append(up.Value));
            var downScore = ScoreOnBestStaff(pitches.Append(down.Value));

            // Lower is better on every component, compared in his order: ledger total,
            // then above/below imbalance, then distance from the staff's center. A dead
            // tie goes UP — with a symmetric score the choice is arbitrary, and this one
            // is fixed so the key never wavers between two chords.
            return Compare(upScore, downScore) <= 0 ? up : down;
        }

        /// <summary>
        /// How <paramref name="pitches"/> sit on the staff that suits them best:
        /// (total ledger lines, |ledger lines above − below|, distance of the chord's
        /// center from the staff's center in letter steps).
        /// </summary>
        private static (int LedgerTotal, int Imbalance, double CenterDistance) ScoreOnBestStaff(
            IEnumerable<int> pitches)
        {
            var diatonic = pitches.Select(DiatonicPosition).ToList();
            var onTreble = ScoreOnStaff(diatonic, TrebleBottomLine, TrebleTopLine);
            var onBass = ScoreOnStaff(diatonic, BassBottomLine, BassTopLine);
            return Compare(onTreble, onBass) <= 0 ? onTreble : onBass;
        }

        private static (int LedgerTotal, int Imbalance, double CenterDistance) ScoreOnStaff(
            IReadOnlyList<int> diatonic, int bottomLine, int topLine)
        {
            int above = 0, below = 0;
            foreach (int d in diatonic)
            {
                if (d > topLine) above += (d - topLine) / 2;
                else if (d < bottomLine) below += (bottomLine - d) / 2;
            }
            double center = (bottomLine + topLine) / 2.0;
            double centerDistance = Math.Abs(diatonic.Average() - center);
            return (above + below, Math.Abs(above - below), centerDistance);
        }

        private static int Compare(
            (int LedgerTotal, int Imbalance, double CenterDistance) a,
            (int LedgerTotal, int Imbalance, double CenterDistance) b)
        {
            if (a.LedgerTotal != b.LedgerTotal) return a.LedgerTotal.CompareTo(b.LedgerTotal);
            if (a.Imbalance != b.Imbalance) return a.Imbalance.CompareTo(b.Imbalance);
            return a.CenterDistance.CompareTo(b.CenterDistance);
        }

        /// <summary>
        /// The MIDI pitch's diatonic staff position: octave * 7 + letter, each pitch class
        /// on its plain letter (C♯ on C's position, E♭ on E's — an accidental moves no
        /// notehead off its line or space).
        /// </summary>
        private static int DiatonicPosition(int midi)
        {
            int letter = Mod12(midi) switch
            {
                0 or 1 => 0,        // C, C♯
                2 or 3 => 1,        // D, D♯
                4 => 2,             // E
                5 or 6 => 3,        // F, F♯
                7 or 8 => 4,        // G, G♯
                9 or 10 => 5,       // A, A♯
                _ => 6,             // B
            };
            return (midi / 12 - 1) * 7 + letter;
        }

        private static int Mod12(int v) => ((v % 12) + 12) % 12;
    }
}
