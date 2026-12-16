using System.Collections.Immutable;

namespace Zylafaun.Models.Resources.Rhythms
{
    /// <summary>
    /// One notational value: a note/rest denomination (1 = whole … 256 = 256th) with
    /// its dot count and its length in lattice positions.
    ///
    /// <para><paramref name="Dots"/> was a <c>bool Dotted</c> until 2026-08-13, which
    /// is what kept the Rhythm Studio's double-dot key unbuilt: the type could not say
    /// "two dots".</para>
    /// </summary>
    public readonly record struct NotationValue(int Denominator, int Dots, int Positions);

    /// <summary>
    /// One symbol on the percussion line, derived from the rhythm grid: an attack
    /// (with accent level), a rest, or an unrepresentable filler residue.
    /// </summary>
    public sealed record RhythmSymbol(
        int StartPosition,
        int Positions,
        int Denominator,
        int Dots,
        bool IsRest,
        int Level,
        bool IsFiller);

    /// <summary>
    /// Pure lattice arithmetic for the percussion-line view: which note values a
    /// meter's grid can represent, the written value shown for an attack, and the
    /// greedy rest decomposition of silent gaps (split at barlines). No WPF here —
    /// the line control only lays these results out.
    /// <para>Grids from the Meter dialog are 256th-note lattices, where everything
    /// binary (plus single dots) is representable. Coarser or triplet-based grids
    /// (a BeatMap stored at 3 counts per beat) representable subsets shrink
    /// accordingly; residues that no single value can express become fillers.</para>
    /// </summary>
    public static class RhythmNotationMath
    {
        private static readonly int[] Denominators = { 1, 2, 4, 8, 16, 32, 64, 128, 256 };

        /// <summary>
        /// Lattice positions per WHOLE note for this signature/grid, or 0 when the
        /// grid does not divide the whole note evenly (positions per measure ×
        /// denominator must be divisible by the numerator).
        /// </summary>
        public static int PositionsPerWholeNote(TimeSignature signature, int gridResolution)
        {
            int num = signature.BeatsPerMeasure;
            int den = signature.BeatUnit;
            if (gridResolution < 1 || num < 1 || den < 1)
                return 0;

            long scaled = (long)gridResolution * den;
            return scaled % num == 0 ? (int)(scaled / num) : 0;
        }

        /// <summary>The most dots a value may carry here: none, one, or two.</summary>
        public const int MaxDots = 2;

        /// <summary>
        /// Length in lattice positions of a value carrying <paramref name="dots"/> dots,
        /// or null if the grid cannot represent it exactly.
        ///
        /// <para>Each dot adds half of what the dot before it added, so a value with
        /// n dots lasts plain × (2^(n+1) − 1) / 2^n: one dot is 3/2 of the plain value,
        /// two dots 7/4. The halving is what decides representability — the plain length
        /// must divide by 2^n for the additions to land on lattice positions, so a
        /// double dot needs a grid twice as fine as a single dot does.</para>
        /// </summary>
        public static int? DurationPositions(TimeSignature signature, int gridResolution, int denominator, int dots)
        {
            if (dots < 0 || dots > MaxDots)
                return null;

            int perWhole = PositionsPerWholeNote(signature, gridResolution);
            if (perWhole <= 0 || denominator < 1 || perWhole % denominator != 0)
                return null;

            int plain = perWhole / denominator;

            // 2^dots — the divisor the plain length must clear for every dot's addition
            // to be a whole number of positions.
            int smallestAddition = 1 << dots;
            if (plain % smallestAddition != 0)
                return null;

            int length = plain;
            int addition = plain;
            for (int i = 0; i < dots; i++)
            {
                addition /= 2;
                length += addition;
            }
            return length;
        }

        /// <summary>
        /// All values the grid can represent, longest first (plain, single- and
        /// double-dotted, whole through 256th).
        ///
        /// <para>Where two entries come out the same length — a double-dotted value can
        /// equal a plain or single-dotted one on a coarse grid — the sort is made stable
        /// on the dot count, fewest dots first, so the simpler spelling is the one
        /// <see cref="LargestValueWithin"/> returns. Without that tie-break the order
        /// would depend on the enumeration and a plain note could be written as a
        /// double-dotted shorter one.</para>
        /// </summary>
        public static ImmutableArray<NotationValue> RepresentableValues(TimeSignature signature, int gridResolution)
        {
            var builder = ImmutableArray.CreateBuilder<NotationValue>();
            foreach (int denominator in Denominators)
            {
                for (int dots = MaxDots; dots >= 0; dots--)
                {
                    if (DurationPositions(signature, gridResolution, denominator, dots) is int length)
                        builder.Add(new NotationValue(denominator, dots, length));
                }
            }
            builder.Sort((a, b) => a.Positions != b.Positions
                ? b.Positions.CompareTo(a.Positions)
                : a.Dots.CompareTo(b.Dots));
            return builder.ToImmutable();
        }

        /// <summary>
        /// The single largest representable value that fits in <paramref name="cap"/>
        /// positions, or null if none does.
        /// </summary>
        public static NotationValue? LargestValueWithin(TimeSignature signature, int gridResolution, int cap)
        {
            if (cap < 1)
                return null;

            foreach (var value in RepresentableValues(signature, gridResolution))
            {
                if (value.Positions <= cap)
                    return value;
            }
            return null;
        }

        /// <summary>
        /// Derives the percussion-line symbols for a level grid + written-duration
        /// grid. Per attack: the shown value is the largest single representable
        /// value within min(duration, remainder of its measure) — v1 has no ties, so
        /// anything past that (or past the barline) renders as rests. Silent spans
        /// decompose greedily into rests, split at barlines; residues no value can
        /// express become filler symbols.
        /// </summary>
        public static List<RhythmSymbol> BuildSymbols(
            TimeSignature signature,
            int gridResolution,
            int[] levels,
            int?[]? durations)
        {
            var symbols = new List<RhythmSymbol>();
            if (levels.Length == 0 || gridResolution < 1)
                return symbols;

            int total = levels.Length;
            int position = 0;
            while (position < total)
            {
                if (levels[position] > 0)
                {
                    int nextAttack = NextAttackIndex(levels, position + 1);
                    int gap = nextAttack - position;
                    int duration = durations != null && position < durations.Length && durations[position] is int d && d > 0
                        ? Math.Min(d, gap)
                        : gap;

                    int measureRemainder = gridResolution - position % gridResolution;
                    int cap = Math.Min(duration, measureRemainder);

                    if (LargestValueWithin(signature, gridResolution, cap) is { } value)
                    {
                        symbols.Add(new RhythmSymbol(
                            position, value.Positions, value.Denominator, value.Dots,
                            IsRest: false, Level: Math.Clamp(levels[position], 0, 8), IsFiller: false));
                        AddRests(symbols, signature, gridResolution, position + value.Positions, nextAttack);
                    }
                    else
                    {
                        // The attack itself sits on a residue no value expresses.
                        symbols.Add(new RhythmSymbol(
                            position, Math.Max(1, cap), 0, 0,
                            IsRest: false, Level: Math.Clamp(levels[position], 0, 8), IsFiller: true));
                        AddRests(symbols, signature, gridResolution, position + Math.Max(1, cap), nextAttack);
                    }

                    position = nextAttack;
                }
                else
                {
                    int nextAttack = NextAttackIndex(levels, position);
                    AddRests(symbols, signature, gridResolution, position, nextAttack);
                    position = nextAttack;
                }
            }

            return symbols;
        }

        private static int NextAttackIndex(int[] levels, int from)
        {
            for (int i = from; i < levels.Length; i++)
            {
                if (levels[i] > 0)
                    return i;
            }
            return levels.Length;
        }

        /// <summary>
        /// Greedy largest-first rest decomposition of [start, end), never crossing a
        /// barline. A residue no representable value fits becomes one filler symbol
        /// up to the next barline (or the end).
        /// </summary>
        private static void AddRests(
            List<RhythmSymbol> symbols,
            TimeSignature signature,
            int gridResolution,
            int start,
            int end)
        {
            int position = start;
            while (position < end)
            {
                int measureRemainder = gridResolution - position % gridResolution;
                int cap = Math.Min(end - position, measureRemainder);

                if (LargestValueWithin(signature, gridResolution, cap) is { } value)
                {
                    symbols.Add(new RhythmSymbol(
                        position, value.Positions, value.Denominator, value.Dots,
                        IsRest: true, Level: 0, IsFiller: false));
                    position += value.Positions;
                }
                else
                {
                    symbols.Add(new RhythmSymbol(
                        position, cap, 0, 0,
                        IsRest: true, Level: 0, IsFiller: true));
                    position += cap;
                }
            }
        }
    }
}
