using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>
/// The dimension-10 test machinery (D294 first amendment: mode-dependence is
/// measured "with stated statistics and sample sizes, never asserted from
/// impression"). One test compares ONE mode's binned distribution on one
/// dimension against the pooled distribution of the other modes, by the
/// likelihood-ratio G-test; p-values come from the chi-square survival
/// function computed exactly (regularized upper incomplete gamma), effect
/// size is Cramér's V, and distribution distance is the Jensen–Shannon
/// divergence in bits. Holm's step-down correction runs over each
/// kind × dimension family of mode tests. Deterministic double arithmetic
/// throughout; no randomness.
/// </summary>
public static class ModeDependenceStatistics
{
    /// <summary>One G-test outcome over merged bins.</summary>
    public sealed record GTestResult(
        int GroupN,
        int RestN,
        double G,
        int Dof,
        double PValue,
        double CramersV,
        double JsdBits,
        int MergedBins);

    /// <summary>
    /// Runs the 2 × bins G-test of <paramref name="group"/> against
    /// <paramref name="rest"/>. Adjacent bins are merged (left to right, in
    /// the given order) until every expected count reaches
    /// <paramref name="minExpectedPerBin"/>; returns null when fewer than two
    /// bins survive (the cell is untestable).
    /// </summary>
    public static GTestResult? Test(long[] group, long[] rest, double minExpectedPerBin)
    {
        if (group is null) throw new ArgumentNullException(nameof(group));
        if (rest is null) throw new ArgumentNullException(nameof(rest));
        if (group.Length != rest.Length) throw new ArgumentException("Bin counts differ.");

        long nGroup = group.Sum();
        long nRest = rest.Sum();
        long n = nGroup + nRest;
        if (nGroup == 0 || nRest == 0) return null;

        var g = new List<long>(group);
        var r = new List<long>(rest);
        MergeUntilExpected(g, r, nGroup, nRest, minExpectedPerBin);
        if (g.Count < 2) return null;

        double gStat = 0;
        for (int i = 0; i < g.Count; i++)
        {
            long colTotal = g[i] + r[i];
            double eGroup = (double)colTotal * nGroup / n;
            double eRest = (double)colTotal * nRest / n;
            if (g[i] > 0) gStat += 2.0 * g[i] * Math.Log(g[i] / eGroup);
            if (r[i] > 0) gStat += 2.0 * r[i] * Math.Log(r[i] / eRest);
        }

        int dof = g.Count - 1;
        double p = ChiSquareSurvival(gStat, dof);
        double v = Math.Sqrt(Math.Max(0, gStat) / n); // 2-row table: min(r,c)−1 = 1
        double jsd = JensenShannonBits(g, r);

        return new GTestResult((int)nGroup, (int)nRest, gStat, dof, p, v, jsd, g.Count);
    }

    private static void MergeUntilExpected(
        List<long> g, List<long> r, long nGroup, long nRest, double minExpected)
    {
        long n = nGroup + nRest;
        bool Ok(int i)
        {
            long colTotal = g[i] + r[i];
            double eGroup = (double)colTotal * nGroup / n;
            double eRest = (double)colTotal * nRest / n;
            return eGroup >= minExpected && eRest >= minExpected;
        }

        int guard = g.Count + 1;
        while (g.Count > 1 && guard-- > 0)
        {
            int bad = -1;
            for (int i = 0; i < g.Count; i++)
            {
                if (!Ok(i)) { bad = i; break; }
            }
            if (bad < 0) return;
            int into = bad == g.Count - 1 ? bad - 1 : bad + 1;
            g[into] += g[bad];
            r[into] += r[bad];
            g.RemoveAt(bad);
            r.RemoveAt(bad);
        }
    }

    private static double JensenShannonBits(List<long> a, List<long> b)
    {
        double na = a.Sum(v => (double)v), nb = b.Sum(v => (double)v);
        if (na <= 0 || nb <= 0) return 0;
        double jsd = 0;
        for (int i = 0; i < a.Count; i++)
        {
            double p = a[i] / na, q = b[i] / nb, m = (p + q) / 2.0;
            if (p > 0) jsd += 0.5 * p * Math.Log2(p / m);
            if (q > 0) jsd += 0.5 * q * Math.Log2(q / m);
        }
        return jsd;
    }

    /// <summary>
    /// Holm's step-down adjustment. Input and output are index-aligned; an
    /// entry of double.NaN (no test ran) stays NaN and does not count toward
    /// the family size.
    /// </summary>
    public static double[] HolmAdjust(IReadOnlyList<double> pValues)
    {
        if (pValues is null) throw new ArgumentNullException(nameof(pValues));
        var indexed = pValues
            .Select((p, i) => (P: p, Index: i))
            .Where(t => !double.IsNaN(t.P))
            .OrderBy(t => t.P)
            .ToList();
        var adjusted = Enumerable.Repeat(double.NaN, pValues.Count).ToArray();
        int m = indexed.Count;
        double running = 0;
        for (int k = 0; k < m; k++)
        {
            double adj = Math.Min(1.0, (m - k) * indexed[k].P);
            running = Math.Max(running, adj);
            adjusted[indexed[k].Index] = running;
        }
        return adjusted;
    }

    // ── Chi-square survival = regularized upper incomplete gamma Q(k/2, x/2) ─

    /// <summary>P(X ≥ x) for X ~ chi-square with <paramref name="dof"/> degrees of freedom.</summary>
    public static double ChiSquareSurvival(double x, int dof)
    {
        if (dof <= 0) return double.NaN;
        if (x <= 0) return 1.0;
        return GammaQ(dof / 2.0, x / 2.0);
    }

    private static double GammaQ(double a, double x)
    {
        if (x < a + 1.0)
            return 1.0 - GammaSeriesP(a, x);
        return GammaContinuedFractionQ(a, x);
    }

    /// <summary>Lower regularized gamma P(a, x) by series expansion (x &lt; a + 1).</summary>
    private static double GammaSeriesP(double a, double x)
    {
        const int maxIterations = 500;
        const double epsilon = 3.0e-14;
        double ap = a;
        double sum = 1.0 / a;
        double del = sum;
        for (int i = 0; i < maxIterations; i++)
        {
            ap += 1.0;
            del *= x / ap;
            sum += del;
            if (Math.Abs(del) < Math.Abs(sum) * epsilon) break;
        }
        return sum * Math.Exp(-x + a * Math.Log(x) - GammaLn(a));
    }

    /// <summary>Upper regularized gamma Q(a, x) by continued fraction (x ≥ a + 1).</summary>
    private static double GammaContinuedFractionQ(double a, double x)
    {
        const int maxIterations = 500;
        const double epsilon = 3.0e-14;
        const double tiny = 1.0e-300;
        double b = x + 1.0 - a;
        double c = 1.0 / tiny;
        double d = 1.0 / b;
        double h = d;
        for (int i = 1; i <= maxIterations; i++)
        {
            double an = -i * (i - a);
            b += 2.0;
            d = an * d + b;
            if (Math.Abs(d) < tiny) d = tiny;
            c = b + an / c;
            if (Math.Abs(c) < tiny) c = tiny;
            d = 1.0 / d;
            double del = d * c;
            h *= del;
            if (Math.Abs(del - 1.0) < epsilon) break;
        }
        return Math.Exp(-x + a * Math.Log(x) - GammaLn(a)) * h;
    }

    /// <summary>ln Γ(x) by the Lanczos approximation.</summary>
    private static double GammaLn(double x)
    {
        ReadOnlySpan<double> coefficients =
        [
            76.18009172947146, -86.50532032941677, 24.01409824083091,
            -1.231739572450155, 0.1208650973866179e-2, -0.5395239384953e-5
        ];
        double y = x;
        double tmp = x + 5.5;
        tmp -= (x + 0.5) * Math.Log(tmp);
        double ser = 1.000000000190015;
        for (int j = 0; j < coefficients.Length; j++)
        {
            y += 1.0;
            ser += coefficients[j] / y;
        }
        return -tmp + Math.Log(2.5066282746310005 * ser / x);
    }
}
