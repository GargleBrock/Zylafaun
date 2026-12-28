using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint.Designs
{
    // ─────────────────────────────────────────────────────────────
    // Ruling C207 (2026-12-26, his "do it Palestrina's way, one early and one near the end"):
    // the top voice's high points are chosen before the cadences and the soggetto's
    // statements are laid, and those are laid under them.
    //
    // Until then the design of ruling C94 was planned inside the search, after the cadences
    // and the statements had fixed a good part of the top voice; switched on, it changed next
    // to nothing (measured 2026-12-26, 192 pieces).
    //
    // For every phrase of the form: how high the top voice goes in it. One phrase or more reach
    // the highest note of its range, as many as the style's own pieces have; in Palestrina's
    // style two at the most, one in the first third of the piece and one in the last, in
    // Lassus's and Gesualdo's (first amendment) wherever they fall, for their pieces show no
    // such order. A longer phrase is taken rather than a shorter: with ten notes or more of
    // the top voice the note was reached in 77% of the phrases, with four to six in 37%. The
    // others stop a number of scale steps short of it, drawn from the style's own phrases. The heights ride on the voice (FreeVoiceSlotSpec.HighestByPhrase),
    // where the cadence planner, the imitation planner and the search read them. A height is a
    // preference: a note above it pays, none is refused (C94, C121).
    // ─────────────────────────────────────────────────────────────

    /// <summary>Chooses how high the top voice goes in each phrase of a piece.</summary>
    public static class TopVoiceHighPoints
    {
        /// <summary>The least room a phrase keeps above the voice's lowest note, in semitones.</summary>
        private const int LeastRoom = 7;

        /// <summary>The highest pitch planned for each phrase; the range's own highest note where the
        /// phrase is to reach it. Deterministic in the seed.</summary>
        public static IReadOnlyList<int> Draw(long seed, IReadOnlyList<ulong> phraseLengths, Ambitus range, ModeContext mode, MelodicProfile style)
        {
            ArgumentNullException.ThrowIfNull(phraseLengths);
            int phraseCount = phraseLengths.Count;
            ArgumentNullException.ThrowIfNull(style);
            if (phraseCount <= 0) return Array.Empty<int>();
            // Two pieces of one seed in two modes have plans of their own.
            seed = unchecked(seed * 31 + range.Lowest * 131L + range.Highest);
            var reaching = PhrasesReachingTheTop(seed, phraseLengths, style);
            var steps = new List<int>();   // the pitches of the mode under the highest note, from the top
            for (int pitch = range.Highest - 1; pitch >= range.Lowest + LeastRoom; pitch--)
                if (mode.IsInMode(pitch)) steps.Add(pitch);
            var heights = new int[phraseCount];
            for (int p = 0; p < phraseCount; p++)
            {
                heights[p] = range.Highest;
                if (reaching.Contains(p) || steps.Count == 0) continue;
                var shares = style.OtherPhrasesStepsBelowTheHighestShares.Take(steps.Count).ToArray();
                if (shares.Sum() <= 0) { heights[p] = steps[0]; continue; }
                heights[p] = steps[Weighted(shares, Roll(seed, p, 1))];
            }
            return heights;
        }

        /// <summary>The highest note a piece's top voice is to have: that of the range drawn for it, or the
        /// next of the mode under it where that stands a tritone above the final, as in one of
        /// Palestrina's 499 four-voice movements.</summary>
        public static int HighestNote(Ambitus range, ModeContext mode)
        {
            int highest = range.Highest;
            if (((highest - mode.Finalis) % 12 + 12) % 12 != 6) return highest;
            do highest--; while (highest > range.Lowest && !mode.IsInMode(highest));
            return highest;
        }

        /// <summary>The phrases planned to reach the highest note: one at the style's share of the pieces,
        /// anywhere in the piece; else two or more, by the style's shares, of which one stands in the
        /// first third of the phrases and one in the last where the style has it so. A phrase is
        /// weighed by its length.</summary>
        internal static IReadOnlySet<int> PhrasesReachingTheTop(long seed, IReadOnlyList<ulong> phraseLengths, MelodicProfile style)
        {
            int phraseCount = phraseLengths.Count;
            if (phraseCount == 1) return new HashSet<int> { 0 };
            var reaching = new HashSet<int>();
            if (Roll(seed, -1, 2) < style.TopVoiceCeilingOnceShare)
                return new HashSet<int> { PhraseIn(0, phraseCount - 1, Array.Empty<double>(), Roll(seed, -1, 3)) };
            var more = style.HighestNoteInMorePhrasesShares;
            int wanted = Math.Min(phraseCount, more.Sum() <= 0 ? 2 : 2 + Weighted(more, Roll(seed, -1, 7)));
            if (style.HighestNoteEarlyAndLate)
            {
                int third = (phraseCount + 2) / 3;
                reaching.Add(PhraseIn(0, third - 1, style.HighestPhraseFirstShares, Roll(seed, -1, 4)));
                reaching.Add(PhraseIn(phraseCount - third, phraseCount - 1, style.HighestPhraseLastShares, Roll(seed, -1, 5)));
            }
            for (int k = 0; reaching.Count < wanted; k++)
                reaching.Add(PhraseIn(0, phraseCount - 1, Array.Empty<double>(), Roll(seed, -1, 100 + k)));
            return reaching;

            // A phrase from..to that is not chosen yet, each weighed by its length and by the tenth of the piece it stands in.
            int PhraseIn(int from, int to, IReadOnlyList<double> tenths, double roll)
            {
                var weights = Enumerable.Range(from, to - from + 1)
                    .Select(p => reaching.Contains(p) ? 0.0 : phraseLengths[p] * (tenths.Count == 0 ? 1.0
                        : tenths[Math.Min(tenths.Count - 1, (int)((double)p / (phraseCount - 1) * tenths.Count))])).ToArray();
                return from + (weights.Sum() <= 0 ? (int)(roll * weights.Length) : Weighted(weights, roll));
            }
        }

        /// <summary>The plan chosen again, where a piece could not go on with it (ruling C207 second
        /// amendment): the phrases of the music that is kept keep their heights; every highest note still
        /// to come goes to a phrase beside the one it was first planned for, or back to that one, and the
        /// two phrases trade heights; and the phrase the search was stuck in trades with one beside it. The
        /// pitches are the plan's own, only their places move, for of a high point the pitch matters and
        /// the place only roughly (his ruling C94, fourth amendment). Null where nothing can move.</summary>
        /// <param name="first">The heights as first chosen.</param>
        /// <param name="now">The heights the search had.</param>
        /// <param name="keptBefore">The phrases before this one are kept music.</param>
        /// <param name="stuckIn">The phrase the search was stuck in.</param>
        /// <param name="choice">1 for the first time the plan is chosen again, 2 for the second, and so on.</param>
        public static IReadOnlyList<int>? ChosenAgain(IReadOnlyList<int> first, IReadOnlyList<int> now, int keptBefore, int stuckIn, int choice,
            long seed, IReadOnlyList<ulong> phraseLengths, Ambitus range, MelodicProfile style)
        {
            ArgumentNullException.ThrowIfNull(first); ArgumentNullException.ThrowIfNull(now);
            ArgumentNullException.ThrowIfNull(phraseLengths); ArgumentNullException.ThrowIfNull(style);
            seed = unchecked(seed * 31 + range.Lowest * 131L + range.Highest);
            var heights = now.ToArray();
            var moved = new HashSet<int>();
            var planned = Reaching(first); var standing = Reaching(now);
            for (int n = 0; n < standing.Count && n < planned.Count; n++)
                if (standing[n] >= keptBefore) Trade(standing[n], planned[n], p => heights[p] != range.Highest, n);
            if (stuckIn >= keptBefore && stuckIn < heights.Length && !moved.Contains(stuckIn) && heights[stuckIn] != range.Highest)
                Trade(stuckIn, stuckIn, p => heights[p] != range.Highest && heights[p] != heights[stuckIn], standing.Count);
            return moved.Count > 0 ? heights : null;

            List<int> Reaching(IReadOnlyList<int> plan) => Enumerable.Range(0, plan.Count).Where(p => plan[p] == range.Highest).ToList();

            // The phrase's height goes to one beside the phrase it was planned for, a longer one the rather.
            void Trade(int from, int plannedFor, Func<int, bool> admits, int stream)
            {
                var places = new[] { plannedFor - 1, plannedFor, plannedFor + 1 }.Where(p => p != from && p >= keptBefore && p < heights.Length
                    && !moved.Contains(p) && admits(p)
                    // Early and late: a highest note stays in its half of the piece.
                    && (!style.HighestNoteEarlyAndLate || p < heights.Length / 2 == plannedFor < heights.Length / 2)).ToList();
                if (places.Count == 0) return;
                int to = places[Weighted(places.Select(p => (double)phraseLengths[p]).ToArray(), Roll(seed, stream, 200 + choice))];
                (heights[from], heights[to]) = (heights[to], heights[from]);
                moved.Add(from); moved.Add(to);
            }
        }

        private static int Weighted(IReadOnlyList<double> weights, double roll)
        {
            double r = roll * weights.Sum();
            for (int i = 0; i < weights.Count; i++)
            {
                r -= weights[i];
                if (r < 0) return i;
            }
            return weights.Count - 1;
        }

        internal static double Roll(long seed, int phrase, int stream)
            => Cadences.LineEndingClosePlanner.Roll(seed, phrase, stream, 0x207);
    }
}
