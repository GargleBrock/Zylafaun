using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;

namespace Zylafaun.Services.Notation
{
    /// <summary>
    /// What the clef chooser needs to know of one bar of a part: the key numbers of its notes
    /// (a chord's every tone), whether it begins with a rest, ends with a rest, whether its
    /// first note is tied over from the bar before, and which of <paramref name="Pitches"/>
    /// come straight after a rest inside the bar (<paramref name="AfterRest"/>, indices; a
    /// voice's phrases end at rests, D552 sixth amendment; null where none is known).
    /// </summary>
    public readonly record struct ClefBar(IReadOnlyList<int> Pitches, bool BeginsWithRest, bool EndsWithRest, bool BeginsTied,
        IReadOnlyList<int>? AfterRest = null);

    /// <summary>
    /// Chooses the clef of every bar of one part where nothing names it (D552): the clefs
    /// its instrument is written in by common practice (<see cref="ClefPractice"/>), so that
    /// the notes stand on as few ledger lines as they can, the part changes clef as seldom
    /// as it can, never for a few notes, and the instrument's own clef is kept where another
    /// gains little. A change falls at a bar line (alphaTab's clef is per bar), cheaper after
    /// a rest and dearer inside a tied note. The whole part is weighed at once (the cheapest
    /// path through the bars, by dynamic programming), so a change is placed where the
    /// passage that needs it begins, not where its first high note happens to fall.
    ///
    /// <para>The weights are the session's choices, his to change (D552): a note on one
    /// ledger line costs nothing, on two 1, three 3, four 6, five 10 and so on (a note on four
    /// or more is hard to read, the usual reason for a change); a note in a clef other than
    /// the instrument's own costs what its practice says (<see cref="ClefPracticeEntry.CostPerNote"/>:
    /// a cello's or a bassoon's tenor clef 0.5 and its treble clef 2, a viola's treble clef
    /// 1, a horn's bass clef 0.5), and in another clef a note beyond the staff on the own
    /// clef's side counts one line more; a change costs 6, half that at a rest, twice that
    /// inside a tied note, and beginning the part in a clef other than its own costs a
    /// change. So a cello stays in the bass clef for a few notes on three ledger lines,
    /// goes to the tenor clef for a passage of them, and to the treble clef only where the
    /// tenor clef would put a passage on three or more.</para>
    /// </summary>
    public static class AutomaticClefs
    {
        /// <summary>The cost of one note by its ledger lines (index = lines; beyond the table, the last step grows by one more each line).</summary>
        private static readonly double[] LedgerCost = { 0, 0, 1, 3, 6, 10, 15, 21 };
        /// <summary>The cost of one note written in an instrument's second clef, and twice it in its third, where its practice names no costs of its own.</summary>
        public const double OtherClefCostPerNote = 0.3;
        /// <summary>The cost of a change of clef at a bar line.</summary>
        public const double ChangeCost = 6.0;
        /// <summary>A change at a rest (the bar before ends with one, or this bar begins with one) costs this share of <see cref="ChangeCost"/>.</summary>
        public const double ChangeAtRestFactor = 0.5;
        /// <summary>A change inside a note tied over the bar line costs this many times <see cref="ChangeCost"/>.</summary>
        public const double ChangeInsideTieFactor = 2.0;
        /// <summary>
        /// D552 third amendment (his words 2026-11-28, "at least two bars, that also applies
        /// to low passages"): once a part changes clef, every stretch in one clef lasts at
        /// least this many bars, counted from the stretch's first bar with notes; the bars
        /// after that count whether they hold notes or rests (so a change during a rest
        /// stays possible), the bars of rest before a part first comes in do not.
        /// </summary>
        public const int MinBarsInAClef = 2;

        /// <summary>
        /// D552 sixth amendment (his words 2026-12-11: "We don't care about counts over spans.
        /// We care about limiting the extrema ... phrases over which there are more than three
        /// ledger lines. A single note over four ledger lines would be tolerated."): a voice, or
        /// a part of unknown name, changes clef for a phrase in which more than this many
        /// ledger lines stand under...
        /// </summary>
        public const int LedgerLinesTolerated = 3;

        /// <summary>... at least this many notes; one such note alone is tolerated.</summary>
        public const int NotesBeyondToChange = 2;

        /// <summary>
        /// The clef of every bar, in order. A part with no notes takes its instrument's own
        /// clef. An instrument's part changes clef by its common practice (D552). A voice, or a
        /// part of unknown name (<see cref="ClefPracticeEntry.ChangesClef"/> false), opens in
        /// the clef its range needs and changes only for a phrase beyond three ledger lines
        /// (D552 sixth amendment, <see cref="ChooseByRange"/>).
        /// </summary>
        public static ClefType[] Choose(IReadOnlyList<ClefBar> bars, ClefPracticeEntry practice)
        {
            if (bars == null) throw new ArgumentNullException(nameof(bars));
            if (practice == null) throw new ArgumentNullException(nameof(practice));
            var clefs = practice.Clefs;
            int n = bars.Count, k = clefs.Count;
            var result = new ClefType[n];
            if (n == 0) return result;
            if (k == 1 || !bars.Any(b => b.Pitches.Count > 0))
            {
                Array.Fill(result, clefs[0]);
                return result;
            }

            if (!practice.ChangesClef) return ChooseByRange(bars, practice);

            // The cost of each bar in each clef. In a clef other than the instrument's own, a
            // note beyond the staff on the side of the own clef (under a cello's tenor staff,
            // over a horn's bass staff) counts one ledger line more: there the player expects
            // the own clef back, and parts avoid it.
            int ownMiddle = MiddleLineStep(clefs[0]);
            var barCost = new double[n, k];
            for (int b = 0; b < n; b++)
            {
                var pitches = bars[b].Pitches;
                for (int c = 0; c < k; c++)
                {
                    double cost = 0;
                    double other = practice.CostOf(c);
                    int middle = MiddleLineStep(clefs[c]);
                    int towardOwn = other > 0 ? Math.Sign(ownMiddle - middle) : 0;
                    foreach (int p in pitches)
                    {
                        int lines = LedgerLines(p, clefs[c]);
                        double fromMiddle = DiatonicStep(p) - middle;
                        if (towardOwn != 0 && Math.Sign(fromMiddle) == towardOwn && Math.Abs(fromMiddle) > 4) lines++;
                        cost += NoteCost(lines) + other;
                    }
                    barCost[b, c] = cost;
                }
            }

            // The cheapest path through the bars. D552 third amendment (his words 2026-11-28:
            // "at least two bars, that also applies to low passages"): once a part changes
            // clef, every stretch in one clef lasts at least MinBarsInAClef bars from its first
            // bar with notes, the stretch before the first change and the one after the last
            // included; a part that never changes clef is not bound. A state is (clef, bars
            // of the current stretch counted so far, capped at MinBarsInAClef; whether the
            // part has changed clef);
            // total[b, s] is the least cost of bars 0..b ending in state s, from[b, s] the
            // state of bar b-1 on that path. A part begins in its own clef unless its opening
            // needs another: beginning in another costs a change (but is not one, for the
            // stretch rule).
            int runs = MinBarsInAClef + 1;
            int states = k * runs * 2;
            int State(int c, int r, int changed) => (c * runs + r) * 2 + changed;
            var total = new double[n, states];
            var from = new int[n, states];
            for (int b = 0; b < n; b++)
                for (int s = 0; s < states; s++) total[b, s] = double.PositiveInfinity;
            int has0 = bars[0].Pitches.Count > 0 ? 1 : 0;
            for (int c = 0; c < k; c++)
                total[0, State(c, has0, 0)] = barCost[0, c] + (practice.CostOf(c) > 0 ? ChangeCost : 0);
            for (int b = 1; b < n; b++)
            {
                double change = ChangeCost;
                if (bars[b].BeginsTied) change *= ChangeInsideTieFactor;
                else if (bars[b].BeginsWithRest || bars[b - 1].EndsWithRest) change *= ChangeAtRestFactor;
                // Over bars of rest a change costs the same anywhere; a part puts it where it
                // comes in again, so a bar with no notes is a hair dearer to change at.
                if (bars[b].Pitches.Count == 0) change += 0.01;
                int has = bars[b].Pitches.Count > 0 ? 1 : 0;
                for (int q = 0; q < k; q++)
                    for (int r = 0; r < runs; r++)
                        for (int changed = 0; changed < 2; changed++)
                        {
                            int sPrev = State(q, r, changed);
                            double before = total[b - 1, sPrev];
                            if (double.IsPositiveInfinity(before)) continue;
                            for (int c = 0; c < k; c++)
                            {
                                int sNext;
                                double cost;
                                if (c == q)
                                {
                                    // A stretch is counted from its first bar with notes; the
                                    // bars after it count whether they hold notes or rests.
                                    int counted = r == 0 && has == 0 ? 0 : Math.Min(MinBarsInAClef, r + 1);
                                    sNext = State(c, counted, changed);
                                    cost = before + barCost[b, c];
                                }
                                else
                                {
                                    if (r < MinBarsInAClef) continue;   // the stretch being left is too short
                                    sNext = State(c, has, 1);
                                    cost = before + change + barCost[b, c];
                                }
                                if (cost < total[b, sNext] - 1e-9)
                                {
                                    total[b, sNext] = cost;
                                    from[b, sNext] = sPrev;
                                }
                            }
                        }
            }
            // The last stretch, after a change, also holds the minimum; a part that never
            // changed clef may end anywhere (keeping one clef throughout is always possible).
            int last = -1;
            for (int c = 0; c < k; c++)
                for (int r = 0; r < runs; r++)
                    for (int changed = 0; changed < 2; changed++)
                    {
                        if (changed == 1 && r < MinBarsInAClef) continue;
                        int s = State(c, r, changed);
                        if (double.IsPositiveInfinity(total[n - 1, s])) continue;
                        if (last < 0 || total[n - 1, s] < total[n - 1, last] - 1e-9) last = s;
                    }
            for (int b = n - 1; b >= 0; b--)
            {
                result[b] = clefs[last / (runs * 2)];
                last = from[b, last];
            }
            return result;
        }

        /// <summary>
        /// D552 sixth amendment (his order 2026-12-11). (1) The part opens in the clef of its
        /// list on which its highest and lowest notes stand on the fewest ledger lines, the
        /// earlier clef in the list (the one its name gives first) winning a tie; or, where
        /// <see cref="ClefPracticeEntry.FirstClefOpens"/>, in its first clef. That clef stands
        /// in every bar but where (2) a phrase (the notes between two rests) has at least
        /// <see cref="NotesBeyondToChange"/> notes on more than <see cref="LedgerLinesTolerated"/>
        /// ledger lines in it: the bars of that phrase take the clef on which the phrase's own
        /// highest and lowest notes stand on the fewest lines, where that is fewer than in the
        /// opening clef. A change falls at a bar line (alphaTab's clef is per bar), so the
        /// phrase's bars change whole. (3) The opening clef holds the part's first
        /// <see cref="MinBarsInAClef"/> bars with notes ("The assigned clef is always shown at
        /// the beginning"), and every later stretch in one clef lasts at least that many bars
        /// (D552 third amendment): a one-bar change runs on into the next bar, a one-bar return
        /// to the opening clef keeps the clef before it.
        /// </summary>
        private static ClefType[] ChooseByRange(IReadOnlyList<ClefBar> bars, ClefPracticeEntry practice)
        {
            var clefs = practice.Clefs;
            int n = bars.Count;
            var all = bars.SelectMany(b => b.Pitches).ToList();
            int opening = practice.FirstClefOpens ? 0 : FewestAtTheExtremes(all, clefs);
            var result = new ClefType[n];
            Array.Fill(result, clefs[opening]);

            int firstNotesBar = 0;
            while (firstNotesBar < n && bars[firstNotesBar].Pitches.Count == 0) firstNotesBar++;
            int firstChangeBar = firstNotesBar + MinBarsInAClef;

            foreach (var (firstBar, lastBar, pitches) in PhrasesOf(bars))
            {
                int beyond = pitches.Count(p => LedgerLines(p, clefs[opening]) > LedgerLinesTolerated);
                if (beyond < NotesBeyondToChange) continue;
                int best = FewestAtTheExtremes(pitches, clefs);
                if (MostLedgerLines(pitches, clefs[best]) >= MostLedgerLines(pitches, clefs[opening])) continue;
                for (int b = Math.Max(firstBar, firstChangeBar); b <= lastBar; b++) result[b] = clefs[best];
            }

            HoldEachClefLongEnough(result, clefs[opening], firstChangeBar);
            return result;
        }

        /// <summary>The most ledger lines any of <paramref name="pitches"/> stands on in <paramref name="clef"/>: its highest or its lowest note's.</summary>
        public static int MostLedgerLines(IEnumerable<int> pitches, ClefType clef)
        {
            int most = 0;
            foreach (int p in pitches) most = Math.Max(most, LedgerLines(p, clef));
            return most;
        }

        /// <summary>The index of the clef on which <paramref name="pitches"/>' highest and lowest notes stand on the fewest ledger lines; the earlier clef wins a tie.</summary>
        private static int FewestAtTheExtremes(IReadOnlyCollection<int> pitches, IReadOnlyList<ClefType> clefs)
        {
            int best = 0, bestLines = int.MaxValue;
            for (int c = 0; c < clefs.Count; c++)
            {
                int lines = MostLedgerLines(pitches, clefs[c]);
                if (lines < bestLines) { bestLines = lines; best = c; }
            }
            return best;
        }

        /// <summary>
        /// A part's phrases: its notes between two rests, each with the bars of its first and
        /// last note. A phrase ends at a rest inside a bar (<see cref="ClefBar.AfterRest"/>), at
        /// a bar that begins with a rest, and after a bar that ends with one or holds nothing.
        /// A chord's tones belong to one phrase.
        /// </summary>
        internal static List<(int FirstBar, int LastBar, List<int> Pitches)> PhrasesOf(IReadOnlyList<ClefBar> bars)
        {
            var phrases = new List<(int, int, List<int>)>();
            List<int>? current = null;
            int first = 0, last = 0;
            for (int b = 0; b < bars.Count; b++)
            {
                var bar = bars[b];
                for (int i = 0; i < bar.Pitches.Count; i++)
                {
                    bool breaks = current == null
                        || (i == 0 && (bar.BeginsWithRest || (b > 0 && bars[b - 1].EndsWithRest)))
                        || (bar.AfterRest != null && bar.AfterRest.Contains(i));
                    if (breaks)
                    {
                        if (current != null) phrases.Add((first, last, current));
                        current = new List<int>();
                        first = b;
                    }
                    current!.Add(bar.Pitches[i]);
                    last = b;
                }
            }
            if (current != null) phrases.Add((first, last, current));
            return phrases;
        }

        /// <summary>
        /// D552 sixth amendment, (3): every stretch in one clef after the part's opening lasts
        /// at least <see cref="MinBarsInAClef"/> bars. A changed stretch too short runs on into
        /// the next bar, or back into the bar before where it ends the piece (never into the
        /// opening's first bars, before <paramref name="firstChangeBar"/>); where it can do
        /// neither it is given up. A return to the opening clef too short keeps the clef before it.
        /// </summary>
        private static void HoldEachClefLongEnough(ClefType[] result, ClefType opening, int firstChangeBar)
        {
            int n = result.Length;
            for (int guard = 0; guard <= 2 * n + 2; guard++)
            {
                bool mended = false;
                int start = 0;
                while (start < n && !mended)
                {
                    int end = start;
                    while (end + 1 < n && result[end + 1] == result[start]) end++;
                    if (start > 0 && end - start + 1 < MinBarsInAClef)
                    {
                        if (result[start] != opening)
                        {
                            if (end + 1 < n) result[end + 1] = result[start];
                            else if (start - 1 >= firstChangeBar) result[start - 1] = result[start];
                            else for (int b = start; b <= end; b++) result[b] = opening;
                        }
                        else
                        {
                            for (int b = start; b <= end; b++) result[b] = result[start - 1];
                        }
                        mended = true;
                    }
                    start = end + 1;
                }
                if (!mended) return;
            }
        }

        /// <summary>The cost of one note standing on this many ledger lines.</summary>
        public static double NoteCost(int ledgerLines)
        {
            if (ledgerLines < LedgerCost.Length) return LedgerCost[Math.Max(0, ledgerLines)];
            double cost = LedgerCost[^1];
            double step = LedgerCost[^1] - LedgerCost[^2];
            for (int l = LedgerCost.Length; l <= ledgerLines; l++) cost += ++step;
            return cost;
        }

        /// <summary>
        /// How many ledger lines a key number stands on in a clef. The note's staff step is
        /// read from its key number, a black key half way between its two letters, which can
        /// count one line more or less than its spelling would at the edge.
        /// </summary>
        public static int LedgerLines(int midi, ClefType clef)
        {
            double fromMiddleLine = DiatonicStep(midi) - MiddleLineStep(clef);
            double outside = Math.Abs(fromMiddleLine) - 4;   // steps beyond the outer line
            return outside < 2 ? 0 : (int)Math.Floor(outside / 2);
        }

        // The white keys' steps in an octave from C; a black key sits half way.
        private static readonly double[] StepInOctave = { 0, 0.5, 1, 1.5, 2, 3, 3.5, 4, 4.5, 5, 5.5, 6 };

        /// <summary>The note's step on the staff counted from C0 by letters (C4, middle C, is 28).</summary>
        public static double DiatonicStep(int midi) => (midi / 12 - 1) * 7 + StepInOctave[midi % 12];

        /// <summary>The step of the note on a clef's middle line (C4 = 28).</summary>
        public static int MiddleLineStep(ClefType clef) => clef switch
        {
            ClefType.TrebleG or ClefType.SopranoC => 34,            // B4 (the soprano C clef is drawn as treble)
            ClefType.TrebleG_OctaveUp => 41,                         // B5
            ClefType.TrebleG_DoubleOctaveUp => 48,                   // B6
            ClefType.TrebleG_OctaveDown => 27,                       // B3
            ClefType.TrebleG_DoubleOctaveDown => 20,                 // B2
            ClefType.AltoC => 28,                                    // C4
            ClefType.TenorC => 26,                                   // A3
            ClefType.BassF or ClefType.BaritoneF => 22,              // D3 (the baritone F clef is drawn as bass)
            ClefType.BassF_OctaveUp => 29,                           // D4
            ClefType.BassF_OctaveDown => 15,                         // D2
            _ => 34
        };

        /// <summary>
        /// The bars of one channel as the chooser reads them, from every measure of the piece
        /// in order; a measure the channel has no bar in reads as an empty bar.
        /// </summary>
        public static List<ClefBar> BarsOf(IEnumerable<Measure> measures, int channel)
        {
            var bars = new List<ClefBar>();
            foreach (var m in measures)
            {
                var bar = m.GetChannelBar(channel);
                if (bar == null)
                {
                    bars.Add(new ClefBar(Array.Empty<int>(), true, true, false));
                    continue;
                }
                var pitches = new List<int>();
                var afterRest = new List<int>();
                ChannelEvent? first = null, lastEvent = null;
                bool beginsTied = false;
                foreach (var ev in bar.Events)
                {
                    switch (ev)
                    {
                        case ZyNote note:
                            if (lastEvent is ZyRest) afterRest.Add(pitches.Count);
                            pitches.Add(note.MidiNoteNum);
                            if (first == null) beginsTied = note.TiedLeft;
                            break;
                        case ZyChord chord:
                            if (lastEvent is ZyRest && chord.Notes.Count > 0) afterRest.Add(pitches.Count);
                            foreach (var tone in chord.Notes) pitches.Add(tone.MidiNoteNum);
                            if (first == null) beginsTied = chord.Notes.Any(t => t.TiedLeft);
                            break;
                        case ZyRest:
                            break;
                        default:
                            continue;   // markers and the like say nothing of the line
                    }
                    first ??= ev;
                    lastEvent = ev;
                }
                bars.Add(new ClefBar(pitches, first is null or ZyRest, lastEvent is null or ZyRest, beginsTied, afterRest));
            }
            return bars;
        }
    }
}
