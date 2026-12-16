using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace Zylafaun.Models
{
    /// <summary>
    /// One of the twelve 12 TONE COMPOSITION SETS a motivic tone row may take
    /// (his ruling 2026-08-12, D150). Each is a COMPOSITION of 12 — an
    /// ORDERED sequence of positive integers summing to 12 — whose every part
    /// is of size 3 through 6. Order is what makes two of them different:
    /// 3, 3, 6 and 6, 3, 3 are two separate sets, not one.
    ///
    /// The type's name begins with an underscore by his naming convention
    /// (D151): where a name is best begun with a number, an underscore is
    /// prepended so C# will take it. The underscore carries no other meaning in
    /// that position — it is not a privacy mark, not a field convention, and
    /// says nothing about the type beyond letting its name start with "12".
    ///
    /// The twelve are FIXED and CLOSED: <see cref="All"/> is the whole allowed
    /// vocabulary, in his order, and it is the one place the list lives.
    /// </summary>
    /// <param name="Parts">
    /// The part sizes in order, first to last. Every part is 3..6 and they sum
    /// to 12.
    /// </param>
    public sealed record _12ToneCompositionSet(ImmutableArray<int> Parts)
    {
        /// <summary>
        /// The set written the way he writes it and the way a button carrying
        /// it is labelled: the parts separated by a comma and a space —
        /// "3, 3, 3, 3", "6, 6".
        /// </summary>
        public string Label => string.Join(", ", Parts);

        /// <summary>How many parts the set has: 2, 3 or 4.</summary>
        public int PartCount => Parts.Length;

        /// <summary>
        /// How many DIFFERENT part sizes the set uses: 1, 2 or 3. This is what
        /// bands the twelve into families — one size (3, 3, 3, 3 / 4, 4, 4 /
        /// 6, 6), two sizes (the three orderings of 3-3-6), three sizes (the
        /// six orderings of 3-4-5) — and the order <see cref="All"/> stands in.
        /// </summary>
        public int DistinctPartSizes => Parts.Distinct().Count();

        /// <summary>The parts as a plain array, for a caller that wants one.</summary>
        public int[] ToArray() => Parts.ToArray();

        /// <summary>
        /// This set's SPAN MARKERS over a row, in order (his order 2026-08-12,
        /// D152): one span per part, laid end to end from order position 0,
        /// each covering as many positions as its part is wide. So 3, 3, 3, 3
        /// gives four spans over positions 1-3, 4-6, 7-9 and 10-12, and 6, 6
        /// gives two over 1-6 and 7-12. The spans tile the row exactly — they
        /// do not overlap and they leave no position uncovered.
        ///
        /// These are ordinary <see cref="RowMarker"/> spans, so the surface
        /// that draws a row's saved spans draws these the same way and needs no
        /// change. They are NOT PERSISTED and nothing here writes them
        /// anywhere: a caller displays what this returns and drops it.
        ///
        /// The NAME each span carries is the order positions it covers,
        /// 1-based ("1-3") — MY construction, flagged to him. It states only
        /// what the staff already shows and claims nothing about the music. It
        /// deliberately omits the trailing colon of the authored-marker form
        /// ("1-3:"), whose purpose is to separate a fixed prefix from a typed
        /// name; there is no typed name here, and the colon would draw under
        /// the span as a stray mark.
        /// </summary>
        public ImmutableArray<RowMarker> Spans()
        {
            var spans = ImmutableArray.CreateBuilder<RowMarker>(Parts.Length);
            int first = 0;
            foreach (int part in Parts)
            {
                int last = first + part - 1;
                spans.Add(new RowMarker(RowMarkerKind.Span, first, last, $"{first + 1}-{last + 1}"));
                first = last + 1;
            }
            return spans.ToImmutable();
        }

        public override string ToString() => Label;

        /// <summary>The total every set sums to.</summary>
        public const int Total = 12;

        /// <summary>The smallest part allowed.</summary>
        public const int SmallestPart = 3;

        /// <summary>The largest part allowed.</summary>
        public const int LargestPart = 6;

        /// <summary>
        /// The TWELVE allowed sets, in the order he gave them (2026-08-12):
        /// by part count descending, then by the sorted part sizes, then by the
        /// ordering itself, each read left to right. Nothing outside this list
        /// is an allowed set, and the list is not extended without his
        /// word.
        ///
        /// Read as families: 3, 3, 3, 3 is the only four-part set; 3, 3, 6 /
        /// 3, 6, 3 / 6, 3, 3 are the three orderings of 3-3-6; the next six are
        /// the six orderings of 3-4-5; 4, 4, 4 and 6, 6 are one ordering each.
        /// </summary>
        public static ImmutableArray<_12ToneCompositionSet> All { get; } =
            ImmutableArray.Create(
                Of(3, 3, 3, 3),
                Of(3, 3, 6),
                Of(3, 6, 3),
                Of(6, 3, 3),
                Of(3, 4, 5),
                Of(3, 5, 4),
                Of(4, 3, 5),
                Of(4, 5, 3),
                Of(5, 3, 4),
                Of(5, 4, 3),
                Of(4, 4, 4),
                Of(6, 6));

        /// <summary>
        /// The twelve in the order the button grid stands them in (D150): the
        /// three sets built from ONE part size first, then the three orderings
        /// of 3-3-6, then the six orderings of 3-4-5 — that is,
        /// <see cref="All"/> re-read by <see cref="DistinctPartSizes"/>
        /// ascending, each band keeping its order within <see cref="All"/>.
        /// Three per row fills a 3-wide, 4-tall grid with no ragged cell, and
        /// every band ends where a row ends.
        /// </summary>
        public static ImmutableArray<_12ToneCompositionSet> InGridOrder { get; } =
            All.OrderBy(s => s.DistinctPartSizes)
               .ThenBy(s => All.IndexOf(s))
               .ToImmutableArray();

        /// <summary>How many stand in one row of the button grid (D150).</summary>
        public const int GridColumnCount = 3;

        /// <summary>
        /// The set whose <see cref="Label"/> is the given text, or null when no
        /// allowed set carries it.
        /// </summary>
        public static _12ToneCompositionSet? ByLabel(string label)
            => All.FirstOrDefault(s => string.Equals(s.Label, label, StringComparison.Ordinal));

        /// <summary>
        /// Builds one set and checks it against the rule: every part 3..6, and
        /// the parts summing to 12. A caller cannot make an illegal set
        /// silently — a bad one throws where it is written, not later where it
        /// is used.
        /// </summary>
        public static _12ToneCompositionSet Of(params int[] parts)
        {
            if (parts == null || parts.Length == 0)
                throw new ArgumentException("A composition set needs at least one part.", nameof(parts));

            foreach (int part in parts)
            {
                if (part < SmallestPart || part > LargestPart)
                    throw new ArgumentOutOfRangeException(nameof(parts),
                        $"Part {part} is outside the allowed sizes {SmallestPart}..{LargestPart}.");
            }

            int sum = parts.Sum();
            if (sum != Total)
                throw new ArgumentException(
                    $"The parts sum to {sum}, not {Total}: {string.Join(", ", parts)}.", nameof(parts));

            return new _12ToneCompositionSet(parts.ToImmutableArray());
        }

        /// <summary>
        /// Value equality over the PARTS IN ORDER. The compiler-written record
        /// equality would compare the ImmutableArray by reference, so two sets
        /// built separately from the same numbers would come out unequal.
        /// </summary>
        public bool Equals(_12ToneCompositionSet? other)
            => other is not null && Parts.SequenceEqual(other.Parts);

        public override int GetHashCode()
        {
            var hash = new HashCode();
            foreach (int part in Parts) hash.Add(part);
            return hash.ToHashCode();
        }
    }
}
