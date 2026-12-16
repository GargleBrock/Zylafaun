namespace TensionAnalysis;

/// <summary>One measured value carrying the tick duration over which it held.</summary>
public readonly record struct Weighted(double Value, double Weight);

public static class Stats
{
    public static double Mean(IEnumerable<Weighted> xs)
    {
        double s = 0, w = 0;
        foreach (var x in xs) { s += x.Value * x.Weight; w += x.Weight; }
        return w > 0 ? s / w : double.NaN;
    }

    public static double Sum(IEnumerable<Weighted> xs) { double s = 0; foreach (var x in xs) s += x.Weight; return s; }

    /// <summary>Duration-weighted quantile: the value at which the accumulated weight first
    /// reaches the requested fraction of the total.</summary>
    public static double Quantile(IEnumerable<Weighted> xs, double q)
    {
        var arr = xs.Where(x => x.Weight > 0).OrderBy(x => x.Value).ToArray();
        if (arr.Length == 0) return double.NaN;
        double total = arr.Sum(x => x.Weight), acc = 0, target = q * total;
        foreach (var x in arr) { acc += x.Weight; if (acc >= target) return x.Value; }
        return arr[^1].Value;
    }

    /// <summary>Share of total weight whose value satisfies the predicate.</summary>
    public static double Share(IEnumerable<Weighted> xs, Func<double, bool> pred)
    {
        double hit = 0, all = 0;
        foreach (var x in xs) { all += x.Weight; if (pred(x.Value)) hit += x.Weight; }
        return all > 0 ? hit / all : double.NaN;
    }

    public static double Sd(IEnumerable<Weighted> xs)
    {
        var a = xs.Where(x => x.Weight > 0).ToArray();
        double m = Mean(a), w = a.Sum(x => x.Weight);
        if (w <= 0) return double.NaN;
        double v = a.Sum(x => x.Weight * (x.Value - m) * (x.Value - m)) / w;
        return Math.Sqrt(v);
    }

    /// <summary>Pearson autocorrelation of an evenly sampled series at the given lag.</summary>
    public static double AutoCorr(IReadOnlyList<double> s, int lag)
    {
        int n = s.Count - lag;
        if (n < 8) return double.NaN;
        double m = s.Average();
        double num = 0, den = 0;
        for (int i = 0; i < s.Count; i++) den += (s[i] - m) * (s[i] - m);
        for (int i = 0; i < n; i++) num += (s[i] - m) * (s[i + lag] - m);
        return den > 0 ? num / den : double.NaN;
    }

    public static string F(double v, int dp = 2) => double.IsNaN(v) ? "—" : v.ToString("F" + dp);
    public static string Pct(double v, int dp = 1) => double.IsNaN(v) ? "—" : (100 * v).ToString("F" + dp) + "%";
}
