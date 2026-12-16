using System;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Corpus;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic.CorpusDefaults;

/// <summary>
/// The corpus initium figure tables (D248, his 1b(i); renamed from "incipit"
/// under D287 — these are opening-word-scale formulas, initium material): per
/// mode, the measured distribution of opening degree figures over the
/// known-mode full melodies of the embedded Cantus corpus. A phrase-initial Opening walk draws ONE value
/// from its rng: with probability equal to the table's measured coverage the
/// draw selects a figure (weighted by corpus frequency), and with the
/// remaining probability it selects nothing — the walker's own opening
/// mechanism runs (the fallback). A mode thinner than the melody floor uses
/// the GLOBAL table (his 3b). Aggregate statistics only, per his D220 fair-use
/// ruling of 2026-08-26: a figure is a degree pattern shared across melodies,
/// never a melody.
/// </summary>
public static class InitiumFigureTables
{
    /// <summary>One table: figures with cumulative corpus counts, plus the
    /// number of eligible melodies (the draw's denominator — the uncovered
    /// remainder is the walker-fallback mass).</summary>
    public sealed record FigureTable(
        ImmutableArray<(ImmutableArray<int> Degrees, int CumulativeCount)> Figures,
        int EligibleMelodies)
    {
        public bool IsEmpty => Figures.IsDefaultOrEmpty || EligibleMelodies <= 0;
    }

    private static readonly ConcurrentDictionary<(int Mode, int Length, int MinCount, int MinPerMode), FigureTable>
        Cache = new();

    /// <summary>
    /// Draws an opening figure for the mode, or null for the fallback mass —
    /// exactly ONE rng draw either way (none when no corpus is available, so a
    /// corpus-less build is byte-identical to the pre-D248 walker).
    /// </summary>
    public static ImmutableArray<int>? TryDraw(
        int mode, WalkerOpeningParameters opening, Random rng)
    {
        var table = TableFor(
            mode, opening.InitiumFigureLength,
            opening.InitiumFigureMinCount, opening.InitiumFigureMinMelodiesPerMode);
        if (table.IsEmpty) return null;

        int roll = rng.Next(table.EligibleMelodies);
        foreach (var (degrees, cumulative) in table.Figures)
        {
            if (roll >= cumulative) continue;
            // Never-acceptable guard: a figure drawn from a THIN mode uses the
            // global table, where another mode's degree pattern can land on this
            // mode's tritone pair. A figure whose adjacent pair sounds a tritone
            // under THIS mode's contract falls back to the walker instead (the
            // D239 cure classes; deterministic — no further rng).
            var contract = ModalContract.IsValidMode(mode) ? ModalContract.Get(mode) : null;
            if (contract is not null)
                for (int i = 1; i < degrees.Length; i++)
                    if (contract.IsTritone(degrees[i - 1], degrees[i]))
                        return null;
            return degrees;
        }
        return null; // the uncovered mass — walker fallback
    }

    /// <summary>The table serving <paramref name="mode"/> under the given knobs
    /// (the global table when the mode is thin or unknown). Exposed for tests.</summary>
    public static FigureTable TableFor(int mode, int length, int minCount, int minPerMode)
        => Cache.GetOrAdd((mode, length, minCount, minPerMode), key =>
        {
            var corpus = CantusGeneratedDataAccess.TryGetGeneratedMelodyCorpus();
            if (corpus is null) return new FigureTable(default, 0);

            var knownMode = corpus.Melodies
                .Where(m => !m.IsDuctus()
                            && m.Mode is >= 1 and <= 8
                            && m.RelativeSteps.Length >= key.Length)
                .ToList();

            var sample = knownMode.Where(m => m.Mode == key.Mode).ToList();
            if (sample.Count < key.MinPerMode)
                sample = knownMode; // thin mode → the global table (his 3b)
            if (sample.Count == 0) return new FigureTable(default, 0);

            var figures = ImmutableArray.CreateBuilder<(ImmutableArray<int>, int)>();
            int cumulative = 0;
            foreach (var g in sample
                         .GroupBy(m => string.Join(",", m.RelativeSteps.Take(key.Length)))
                         .Where(g => g.Count() >= key.MinCount)
                         .OrderByDescending(g => g.Count())
                         .ThenBy(g => g.Key, StringComparer.Ordinal))
            {
                cumulative += g.Count();
                figures.Add(([.. g.Key.Split(',').Select(int.Parse)], cumulative));
            }

            return new FigureTable(figures.ToImmutable(), sample.Count);
        });
}
