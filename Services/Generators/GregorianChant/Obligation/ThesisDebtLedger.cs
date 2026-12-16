using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// ISS-070 Stage 3b — the structure-layer debt pre-pass (the "debt ledger").
///
/// <para>Walks a chant unit's phrases left→right carrying a running per-dimension
/// debt and produces a <b>resolved effective lean per phrase</b> (the per-dimension
/// <see cref="Dial.Bias"/> residual at each phrase boundary) which the phrase-local
/// velocity renderer (Stage 3a) then breathes — the renderer knows nothing about debt.
/// This is the conservation law the Stage-3a clamp stood in for: arsis impulse incurred
/// at one phrase is <i>repaid</i> as thesis settling at its successor(s).</para>
///
/// <para><b>The model (ISS-070 RESUME, settled 2026-06-19).</b>
/// <list type="bullet">
/// <item><b>Incurrence is statistical</b> — a seeded draw against
/// <see cref="ThesisViolationProfile.Rate"/> at each non-terminal phrase. The incurred
/// debt vector is the profile's <see cref="ViolationSculpt"/> (the sculpt IS the debt's
/// currency: it says how much each dimension participates).</item>
/// <item><b>Repayment is intentional</b> — debt propagates rightward to the immediate
/// one or two successors (parent-mediated spread), <b>in-kind first</b> (the same
/// dimension it was incurred in) and <b>spillover second</b> (whatever a successor
/// cannot absorb in-kind overflows into its other dimensions' remaining capacity).</item>
/// <item><b>Room to repay is a gate</b> — a phrase may incur only if its one/two
/// successors' <i>total</i> thesis capacity covers the debt. Consequence: the terminal
/// phrase is positionally barred from incurring, so a violation can never leave a unit
/// open.</item>
/// </list></para>
///
/// <para><b>Determinism.</b> Pure function of (authored controls, profile, seed) — the
/// "RNG" is a deterministic hash of the structural phrase index, so the same recipe and
/// the same structural position always resolve identically (the seed-reproducibility
/// invariant — keyed on structural index, never on a random node Guid). Inert when
/// <see cref="ThesisViolationProfile.Rate"/> is 0 or the sculpt is empty: it returns the
/// authored controls unchanged, so seeded-default output is byte-identical.</para>
/// </summary>
public static class ThesisDebtLedger
{
    private const int Dims = ObligationDimensions.Count;

    /// <summary>
    /// Resolves the per-phrase effective lean for one chant unit's phrases (in document
    /// order). Returns one <see cref="ArsisThesisControls"/> per input phrase: the same
    /// dials, but with each dimension's <see cref="Dial.Bias"/> adjusted by the debt
    /// incurred/repaid at that phrase. Dial weights are preserved untouched.
    /// </summary>
    /// <param name="phrases">The cascaded (suite→unit→phrase) authored controls, in order.</param>
    /// <param name="profile">The resolved (suite→unit) violation profile for the unit.</param>
    /// <param name="seed">A deterministic per-unit seed (derived from structural index).</param>
    public static IReadOnlyList<ArsisThesisControls> Resolve(
        IReadOnlyList<ArsisThesisControls> phrases,
        ThesisViolationProfile profile,
        int seed)
    {
        ArgumentNullException.ThrowIfNull(phrases);
        ArgumentNullException.ThrowIfNull(profile);

        int n = phrases.Count;
        if (n == 0)
            return Array.Empty<ArsisThesisControls>();

        var p = profile.Clamped();

        // Working per-phrase, per-dimension bias, seeded from the authored lean.
        var bias = new double[n][];
        for (int i = 0; i < n; i++)
        {
            bias[i] = new double[Dims];
            for (int d = 0; d < Dims; d++)
                bias[i][d] = phrases[i][ObligationDimensions.All[d]].Bias;
        }

        // Inert path: no rate ⇒ no incurrence ⇒ resolved == authored (byte-identical).
        if (p.Rate > 0.0)
        {
            for (int i = 0; i < n - 1; i++) // terminal phrase (n-1) is barred from incurring
            {
                if (Draw(seed, i) >= p.Rate)
                    continue;

                // Incurred debt vector = the sculpt's per-dimension participation.
                var debt = new double[Dims];
                double total = 0.0;
                for (int d = 0; d < Dims; d++)
                {
                    debt[d] = p.Sculpt[ObligationDimensions.All[d]];
                    total += debt[d];
                }
                if (total <= 0.0)
                    continue; // empty sculpt — nothing to incur

                // Repayment window: the immediate one or two successors.
                int repayEnd = Math.Min(i + 2, n - 1); // inclusive
                if (!HasRoom(bias, i + 1, repayEnd, total))
                    continue; // no room to repay ⇒ may not incur (terminal stays closed)

                // Incur: this phrase ends elevated by the debt (arsis residual, +).
                for (int d = 0; d < Dims; d++)
                    bias[i][d] = Math.Clamp(bias[i][d] + debt[d], -1.0, 1.0);

                // Repay rightward: in-kind first, spillover second, nearest successor first.
                var remaining = (double[])debt.Clone();
                for (int j = i + 1; j <= repayEnd; j++)
                    AbsorbInto(bias[j], remaining);
            }
        }

        var result = new ArsisThesisControls[n];
        for (int i = 0; i < n; i++)
        {
            var ctl = phrases[i];
            for (int d = 0; d < Dims; d++)
            {
                var dim = ObligationDimensions.All[d];
                var dial = ctl[dim];
                ctl = ctl.With(dim, dial with { Bias = Math.Clamp(bias[i][d], -1.0, 1.0) });
            }
            result[i] = ctl;
        }
        return result;
    }

    // Thesis capacity of one phrase in one dimension: how far its lean can be pushed
    // toward the thesis pole (-1) from its current value.
    private static double Room(double bias) => bias + 1.0;

    // True when the successors in [start, end] (inclusive) have, across all their
    // dimensions, at least `debtTotal` of combined thesis capacity to absorb the debt.
    private static bool HasRoom(double[][] bias, int start, int end, double debtTotal)
    {
        if (start > end)
            return false;
        double room = 0.0;
        for (int j = start; j <= end; j++)
            for (int d = 0; d < Dims; d++)
                room += Room(bias[j][d]);
        return room + 1e-9 >= debtTotal;
    }

    // Absorbs as much of `remaining` debt as `phraseBias` can hold: in-kind per
    // dimension first (sink dimension == source dimension), then spillover — any debt a
    // dimension could not place in-kind overflows into this phrase's other dimensions'
    // leftover capacity. Mutates both arrays. Deterministic (fixed dimension order).
    private static void AbsorbInto(double[] phraseBias, double[] remaining)
    {
        // In-kind: settle each dimension against its own capacity.
        for (int d = 0; d < Dims; d++)
        {
            if (remaining[d] <= 0.0) continue;
            double take = Math.Min(remaining[d], Room(phraseBias[d]));
            if (take <= 0.0) continue;
            phraseBias[d] -= take;
            remaining[d] -= take;
        }

        // Spillover: leftover debt from any source dimension overflows into any sink
        // dimension that still has capacity on this same phrase.
        for (int sink = 0; sink < Dims; sink++)
        {
            double room = Room(phraseBias[sink]);
            if (room <= 0.0) continue;
            for (int src = 0; src < Dims && room > 0.0; src++)
            {
                if (remaining[src] <= 0.0) continue;
                double take = Math.Min(remaining[src], room);
                phraseBias[sink] -= take;
                remaining[src] -= take;
                room -= take;
            }
        }
    }

    // Deterministic uniform draw in [0,1) keyed on the structural phrase index — a
    // splitmix64 finaliser over (seed, index). No external RNG state, so the pre-pass
    // stays a pure function of the tree and the recipe.
    private static double Draw(int seed, int index)
    {
        unchecked
        {
            ulong x = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL
                    + (ulong)(uint)(index + 1) * 0xBF58476D1CE4E5B9UL;
            x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 27; x *= 0x94D049BB133111EBUL;
            x ^= x >> 31;
            return (x >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
