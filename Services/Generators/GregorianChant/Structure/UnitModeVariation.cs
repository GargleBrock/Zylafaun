using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Structure;

/// <summary>
/// D572 (his order 2026-12-11, the Experimental tab's "Vary mode between chant units"): a mode
/// for each chant unit of a suite, drawn at random, so that two units in a row never share a
/// mode and the last unit's mode is the first unit's.
///
/// <para>Choices made here, his to change: the first unit takes the suite's mode (the one in
/// the Mode box) and the last returns to it, so only the units between are drawn; a draw is one
/// of the eight modes, each as likely; a unit that repeats an earlier one (a reprise) takes that
/// unit's mode, since it sings the same notes; a unit given in <c>keep</c> keeps its mode. Where
/// those fixed modes leave no choice (two units in all, or a reprise beside its own source),
/// they win over "never twice in a row".</para>
/// </summary>
public static class UnitModeVariation
{
    /// <summary>The modes a unit's mode is drawn from: the eight church modes.</summary>
    public const int LowestMode = 1, HighestMode = 8;

    /// <summary>
    /// The mode of each of <paramref name="repriseSource"/>.Count units.
    /// </summary>
    /// <param name="firstMode">The suite's mode: the first unit's and the last unit's.</param>
    /// <param name="repriseSource">For each unit, the index of the earlier unit it repeats, or -1.</param>
    /// <param name="keep">For each unit, a mode it must keep (a locked unit), or null to draw; may be null.</param>
    /// <param name="rng">The draw's random stream.</param>
    public static int[] Draw(int firstMode, IReadOnlyList<int> repriseSource, IReadOnlyList<int?>? keep, Random rng)
    {
        ArgumentNullException.ThrowIfNull(repriseSource);
        ArgumentNullException.ThrowIfNull(rng);
        int n = repriseSource.Count;
        var modes = new int[n];
        if (n == 0) return modes;

        // Fixed before any draw: the first unit, the last (= the first), kept units, and
        // reprises (resolved in order, since a reprise's source comes before it).
        var fixedMode = new int?[n];
        fixedMode[0] = keep?[0] ?? firstMode;
        for (int i = 1; i < n; i++)
        {
            if (keep?[i] is int k) fixedMode[i] = k;
            else if (i == n - 1 && !IsReprise(repriseSource, i)) fixedMode[i] = fixedMode[0];
        }

        modes[0] = fixedMode[0]!.Value;
        var candidates = new List<int>(HighestMode - LowestMode + 1);
        for (int i = 1; i < n; i++)
        {
            if (fixedMode[i] is int f) { modes[i] = f; continue; }
            if (IsReprise(repriseSource, i)) { modes[i] = modes[repriseSource[i]]; continue; }

            // The unit after this one, when its mode is already known: fixed, or a reprise of a
            // unit before this one.
            int? next = null;
            if (i + 1 < n)
            {
                if (fixedMode[i + 1] is int nf) next = nf;
                else if (IsReprise(repriseSource, i + 1) && repriseSource[i + 1] < i) next = modes[repriseSource[i + 1]];
            }

            candidates.Clear();
            for (int m = LowestMode; m <= HighestMode; m++)
                if (m != modes[i - 1] && m != next) candidates.Add(m);
            modes[i] = candidates[rng.Next(candidates.Count)];
        }
        return modes;
    }

    private static bool IsReprise(IReadOnlyList<int> repriseSource, int i) =>
        repriseSource[i] >= 0 && repriseSource[i] < i;
}
