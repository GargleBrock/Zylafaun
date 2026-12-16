using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;

namespace Zylafaun.Services
{
    /// <summary>
    /// The counting rules of a SPAN in the Motivic Row Studio's spans lane (his order
    /// 2026-10-25, D406): a span is defined first with its own number of row
    /// repetitions, motifs are placed in it, and it is complete when every motif on
    /// the spans staff stands in it that many times (D181, now counted per span); a
    /// dropped whole row counts once for every motif (D406 twelfth amendment).
    /// Kept out of the view so a caller with no window can apply them (D78).
    /// </summary>
    public static class MotivicSpanRules
    {
        /// <summary>How many times each motif stands among <paramref name="placed"/> —
        /// the markers of the span's motif copies, in any order.</summary>
        public static Dictionary<RowMarker, int> Placements(IEnumerable<RowMarker> placed)
        {
            var counts = new Dictionary<RowMarker, int>();
            foreach (var marker in placed)
            {
                counts.TryGetValue(marker, out int n);
                counts[marker] = n + 1;
            }
            return counts;
        }

        /// <summary>
        /// How many times each motif stands in a span holding <paramref name="placedMotifs"/>
        /// and <paramref name="rows"/> dropped whole rows. A dropped row counts as ONE
        /// placement of every motif of the span's composition, whatever form it was dragged
        /// in (his report 2026-11-04, D406 twelfth amendment: a span holding a complete row
        /// was left unfinished): the motifs of a composition divide the row, so a row holds
        /// each motif's notes once.
        /// </summary>
        public static Dictionary<RowMarker, int> Placements(IEnumerable<RowMarker> placedMotifs, int rows,
            IEnumerable<RowMarker> compositionMotifs)
        {
            var counts = Placements(placedMotifs);
            if (rows <= 0) return counts;
            foreach (var motif in compositionMotifs.Distinct())
            {
                counts.TryGetValue(motif, out int n);
                counts[motif] = n + rows;
            }
            return counts;
        }

        /// <summary>True when one more whole row may go into a span of
        /// <paramref name="repetitions"/> repetitions: the floor, for every motif of the
        /// composition at once, since a row places each of them once (D406 twelfth
        /// amendment).</summary>
        public static bool CanPlaceRow(IReadOnlyDictionary<RowMarker, int> placements,
            IEnumerable<RowMarker> compositionMotifs, int repetitions)
            => compositionMotifs.All(motif => CanPlace(placements, motif, repetitions));

        /// <summary>True when a span holding <paramref name="placedMotifs"/> and
        /// <paramref name="rows"/> dropped rows is complete under the composition whose
        /// motifs are <paramref name="compositionMotifs"/>: every one of them stands
        /// <paramref name="repetitions"/> times, rows counted, and the span holds no motif
        /// of another composition.</summary>
        public static bool IsSpanComplete(IReadOnlyList<RowMarker> compositionMotifs,
            IEnumerable<RowMarker> placedMotifs, int rows, int repetitions)
        {
            var motifs = placedMotifs.ToList();
            return IsComplete(compositionMotifs, Placements(motifs, rows, compositionMotifs), repetitions)
                && BelongsToDrawn(motifs, compositionMotifs);
        }

        /// <summary>True when one more copy of <paramref name="motif"/> may go into a span
        /// of <paramref name="repetitions"/> repetitions — the floor of D181's second
        /// amendment: a motif stands at most as many times as there are repetitions.</summary>
        public static bool CanPlace(IReadOnlyDictionary<RowMarker, int> placements, RowMarker motif, int repetitions)
        {
            placements.TryGetValue(motif, out int placed);
            return placed < repetitions;
        }

        /// <summary>True when every motif drawn on the spans staff stands in the span
        /// <paramref name="repetitions"/> times. False with no motifs drawn.</summary>
        public static bool IsComplete(IReadOnlyList<RowMarker> drawn, IReadOnlyDictionary<RowMarker, int> placements, int repetitions)
        {
            if (drawn.Count == 0) return false;
            foreach (var motif in drawn)
            {
                placements.TryGetValue(motif, out int placed);
                if (placed < repetitions) return false;
            }
            return true;
        }

        /// <summary>True when every motif the span holds is one of the motifs now drawn
        /// on the spans staff, so its counts mean something against them. A span whose
        /// motifs were placed against spans no longer on the staff takes no more drops.</summary>
        public static bool BelongsToDrawn(IEnumerable<RowMarker> placed, IReadOnlyList<RowMarker> drawn)
            => placed.All(drawn.Contains);

        /// <summary>True when a span takes a dropped motif or row: it is not complete, it
        /// carries the 12 Tone Composition Set it was defined under, and the spans staff now
        /// shows exactly that set's motifs. A span holds the motifs of ONE composition only
        /// (his orders 2026-10-31, D406 sixth and seventh amendments): while the staff shows
        /// anything else the span's motifs stand gray and it takes nothing; pressing its
        /// composition's button puts that composition back on the staff.</summary>
        public static bool TakesDrops(bool isComplete, _12ToneCompositionSet? composition, IReadOnlyList<RowMarker> drawn)
            => !isComplete && composition is not null && ShowsComposition(drawn, composition);

        /// <summary>True when the spans drawn on the staff are exactly the given set's
        /// spans, in its order.</summary>
        public static bool ShowsComposition(IReadOnlyList<RowMarker> drawn, _12ToneCompositionSet composition)
            => drawn.SequenceEqual(composition.Spans());

        /// <summary>True when deleting a part REOPENS a span (his order 2026-11-01, D406
        /// eighth amendment): the span was complete, and every part counts — a motif toward
        /// its own count, a dropped row toward every motif's (D406 twelfth amendment, which
        /// retired the eighth amendment's choice that a row counts toward nothing) — so a
        /// count now stands one short of the repetitions.</summary>
        public static bool ReopensOnDelete(bool wasComplete) => wasComplete;

        /// <summary>
        /// What a press of a 12 Tone Composition Set button does (his order 2026-10-31,
        /// D406 seventh amendment). <paramref name="heldBySpan"/> says whether a span holds
        /// the selected set — the span from New Span until it is complete, and a complete
        /// span reopened (the eighth amendment);
        /// <paramref name="spanComposition"/> is the set that span carries, null when it
        /// carries none (a span saved before the span carried its set);
        /// <paramref name="spanMotifs"/> are the motifs it holds; <paramref name="spanPartCount"/>
        /// counts every part it holds, dropped rows included. An EMPTY span takes another set
        /// with no box and nothing cleared (his order 2026-11-01, D406 ninth amendment: "If it
        /// has no contents, it shouldn't matter. Once the contents have all been deleted, a new
        /// arithmetic composition of the row is allowed").
        /// </summary>
        public static CompositionPress OnCompositionPress(bool heldBySpan,
            _12ToneCompositionSet? spanComposition, IEnumerable<RowMarker> spanMotifs, int spanPartCount,
            _12ToneCompositionSet pressed)
        {
            if (!heldBySpan) return CompositionPress.Select;
            if (pressed.Equals(spanComposition)) return CompositionPress.ShowAgain;
            if (spanPartCount == 0) return CompositionPress.Assign;
            if (spanComposition is not null) return CompositionPress.ClearAndStartOver;

            // A span saved before it carried its set: it takes the pressed set without being
            // cleared when that set holds every motif already in it — nothing is lost.
            var spans = pressed.Spans();
            return spanMotifs.All(spans.Contains) ? CompositionPress.Assign : CompositionPress.ClearAndStartOver;
        }

        /// <summary>
        /// The set a span saved before the span carried its set is given when it is read
        /// back: the one set that holds every motif in it; failing that, the set the spans
        /// staff shows when that set holds them all; otherwise none, and it waits for a
        /// press. An empty span is given none unless the staff shows a set.
        /// </summary>
        public static _12ToneCompositionSet? InferComposition(IEnumerable<RowMarker> placed, IReadOnlyList<RowMarker> drawn)
        {
            var motifs = placed.ToList();
            var holding = CompositionSetsHolding(motifs);
            var shown = holding.FirstOrDefault(set => ShowsComposition(drawn, set));
            if (shown is not null) return shown;
            return motifs.Count > 0 && holding.Count == 1 ? holding[0] : null;
        }

        /// <summary>The 12 Tone Composition Sets whose motifs include every motif in
        /// <paramref name="placed"/> — the sets under which a span holding them takes drops.
        /// Empty when no set does.</summary>
        public static IReadOnlyList<_12ToneCompositionSet> CompositionSetsHolding(IEnumerable<RowMarker> placed)
        {
            var motifs = placed.Distinct().ToList();
            return _12ToneCompositionSet.All
                .Where(set => { var spans = set.Spans(); return motifs.All(spans.Contains); })
                .ToList();
        }

        /// <summary>Where a motif released at <paramref name="pointerX"/> goes among motifs
        /// whose centres stand at <paramref name="centers"/> (left to right): before the
        /// first whose centre lies right of the pointer, or last.</summary>
        public static int InsertionIndex(IReadOnlyList<double> centers, double pointerX)
            => centers.Count(c => c < pointerX);

        /// <summary>
        /// A span's IDENTIFICATION LETTER, which stays with it wherever it moves (his
        /// order 2026-10-30, D406 fifth amendment): "A - Z; AA - AZ, BA - BZ, ... ZA -
        /// ZZ; AAA - AAZ ..." — the lettering of spreadsheet columns. Ordinal 0 is A,
        /// 25 is Z, 26 is AA, 51 AZ, 52 BA, 701 ZZ, 702 AAA.
        /// </summary>
        public static string LetterFor(int ordinal)
        {
            if (ordinal < 0) throw new System.ArgumentOutOfRangeException(nameof(ordinal));
            var letters = new System.Text.StringBuilder();
            for (int n = ordinal + 1; n > 0; n = (n - 1) / 26)
                letters.Insert(0, (char)('A' + (n - 1) % 26));
            return letters.ToString();
        }

        /// <summary>The ordinal of an identification letter — the inverse of
        /// <see cref="LetterFor"/> — or -1 for anything that is not one.</summary>
        public static int OrdinalOf(string? letter)
        {
            if (string.IsNullOrEmpty(letter) || letter.Length > 6) return -1;
            int n = 0;
            foreach (char c in letter)
            {
                if (c < 'A' || c > 'Z') return -1;
                n = n * 26 + (c - 'A' + 1);
            }
            return n - 1;
        }

        // ── The span box (his order 2026-11-06, D453) ──

        /// <summary>The most repetitions a span may hold: the New Span box's list runs 1 to
        /// 12, and the span box's Reps field keeps to the same.</summary>
        public const int MaxRepetitions = 12;

        /// <summary>The farthest a span's transposition goes either way: one signed digit,
        /// the width of the span box's Trans field.</summary>
        public const int TranspositionLimit = 9;

        /// <summary>
        /// Reads the span box's Trans field: an optional sign and one digit, blanks around
        /// them ignored — "+3", "-2", "7", "0"; an empty field is 0. False, with 0, for
        /// anything else (two digits, letters, a sign alone).
        /// </summary>
        public static bool TryParseTransposition(string? text, out int semitones)
        {
            semitones = 0;
            string s = (text ?? "").Trim();
            if (s.Length == 0) return true;
            int sign = 1, i = 0;
            if (s[0] == '+' || s[0] == '-')
            {
                sign = s[0] == '-' ? -1 : 1;
                i = 1;
            }
            if (s.Length != i + 1 || !char.IsAsciiDigit(s[i])) return false;
            semitones = sign * (s[i] - '0');
            return true;
        }

        /// <summary>A span's notes as it plays and is written out: each raised by its
        /// transposition in semitones. The notes given are not changed.</summary>
        public static IEnumerable<int> Transpose(IEnumerable<int> pitches, int semitones)
            => semitones == 0 ? pitches : pitches.Select(p => p + semitones);

        /// <summary>True when a span whose motifs stand as <paramref name="placements"/>
        /// (rows counted) may take <paramref name="repetitions"/> as its repetitions: at
        /// least one, and no motif standing in it more often than that — the floor of
        /// D181's second amendment, read the other way round.</summary>
        public static bool CanSetRepetitions(IReadOnlyDictionary<RowMarker, int> placements, int repetitions)
            => repetitions >= 1 && placements.Values.All(n => n <= repetitions);

        /// <summary>The tag a copied span takes: none when the original has none; otherwise
        /// the original's tag followed by a space and the lowest number from 2 that
        /// <paramref name="taken"/> does not answer true for — tags are unique among the
        /// spans.</summary>
        public static string CopyTag(string? tag, Func<string, bool> taken)
        {
            if (string.IsNullOrWhiteSpace(tag)) return "";
            for (int n = 2; ; n++)
            {
                string candidate = $"{tag.Trim()} {n}";
                if (!taken(candidate)) return candidate;
            }
        }
    }

    /// <summary>What a press of a 12 Tone Composition Set button does (D406 seventh
    /// amendment).</summary>
    public enum CompositionPress
    {
        /// <summary>No span holds the selection: the pressed set becomes the selected one,
        /// and the next span defined carries it.</summary>
        Select,

        /// <summary>The holding span's own set pressed again: its spans go back on the
        /// staff, and nothing else changes.</summary>
        ShowAgain,

        /// <summary>The holding span is empty, or carries no set and the pressed one holds
        /// all its motifs: the span takes the pressed set without being cleared.</summary>
        Assign,

        /// <summary>Another set pressed while a span holds the selection: the span is
        /// cleared and started over under the pressed set, once the user confirms it.</summary>
        ClearAndStartOver,
    }
}
