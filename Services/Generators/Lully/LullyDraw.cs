namespace Zylafaun.Services.Generators.Lully;

/// <summary>Draws by chance from counted tables.</summary>
public static class LullyDraw
{
    public static T From<T>(IEnumerable<KeyValuePair<T, double>> table, Random random) where T : notnull
    {
        var list = table as IReadOnlyCollection<KeyValuePair<T, double>> ?? table.ToList();
        double at = random.NextDouble() * list.Sum(x => x.Value);
        foreach (var (key, value) in list) { at -= value; if (at < 0) return key; }
        return list.Last().Key;
    }

    /// <summary>Draws a place in a list of scores, where a score is the logarithm of a chance.</summary>
    public static int ByScore(ReadOnlySpan<double> scores, Random random, out double logChance)
    {
        double top = double.NegativeInfinity;
        foreach (double s in scores) if (s > top) top = s;
        double sum = 0;
        foreach (double s in scores) sum += Math.Exp(s - top);
        double at = random.NextDouble() * sum;
        int chosen = scores.Length - 1;
        for (int i = 0; i < scores.Length; i++) { at -= Math.Exp(scores[i] - top); if (at < 0) { chosen = i; break; } }
        logChance = scores[chosen] - top - Math.Log(sum);
        return chosen;
    }
}
