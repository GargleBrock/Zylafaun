using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// The arithmetic of the profile's tables (D294 seventy-first to eighty-sixth amendments):
/// the BLEND of a thin row with a coarser one, the counted fields' LOW / TYPICAL / HIGH
/// re-weighting, the per-share sliders and the NAMED KNOBS. Every function returns shares
/// summing to one (or an empty table), and none adds a value its table does not hold, save
/// the counted fields' empty-region rule (seventy-third amendment (3)).
/// </summary>
public static class WordMorphologyReweighting
{
    /// <summary>A thin row's weight against its prior: thirty words (seventy-second amendment);
    /// for the move and inner-notes tables, thirty moves and thirty notes.</summary>
    public const double BlendStrength = 30;

    /// <summary>The share each region gets once a counted field's knob is moved: below low,
    /// low to typical, typical to high, above high (seventy-third amendment (1)).</summary>
    public static readonly ImmutableArray<double> RegionShares = [0.10, 0.40, 0.40, 0.10];

    public static ImmutableDictionary<int, double> SharesOf(IEnumerable<WeightedCount> counts)
    {
        var list = counts.Where(c => c.Weight > 0).ToList();
        double total = list.Sum(c => c.Weight);
        if (total <= 0) return ImmutableDictionary<int, double>.Empty;
        return list.GroupBy(c => c.Value).ToImmutableDictionary(g => g.Key, g => g.Sum(c => c.Weight) / total);
    }

    /// <summary>
    /// Own counts BLENDED with a prior's shares: (own + strength × prior) ÷ (own total +
    /// strength), so a row of 30 is half its own, of 90 three quarters (seventy-second
    /// amendment (3)). No prior: the own shares. No own counts: the prior.
    /// </summary>
    public static ImmutableDictionary<int, double> Blend(
        IEnumerable<WeightedCount> own, IReadOnlyDictionary<int, double>? prior, double strength = BlendStrength)
    {
        var counts = own.Where(c => c.Weight > 0).ToList();
        double total = counts.Sum(c => c.Weight);
        if (prior is null || prior.Count == 0) return SharesOf(counts);
        if (total <= 0) return prior.ToImmutableDictionary();
        var result = new Dictionary<int, double>();
        foreach (var c in counts) result[c.Value] = result.GetValueOrDefault(c.Value) + c.Weight;
        foreach (var (v, p) in prior) result[v] = result.GetValueOrDefault(v) + strength * p;
        double denominator = total + strength;
        return result.ToImmutableDictionary(kv => kv.Key, kv => kv.Value / denominator);
    }

    /// <summary>The same blend for a table of fixed width (contour classes, apex thirds).</summary>
    public static ImmutableArray<double> Blend(
        IReadOnlyList<double> own, IReadOnlyList<double>? prior, double strength = BlendStrength)
    {
        double total = own.Sum();
        if (prior is null || prior.Sum() <= 0) return Normalized(own);
        var p = Normalized(prior);
        if (total <= 0) return p;
        return [.. own.Select((w, i) => (w + strength * p[i]) / (total + strength))];
    }

    public static ImmutableArray<double> Normalized(IReadOnlyList<double> weights)
    {
        double total = weights.Sum();
        return total <= 0 ? [.. weights.Select(_ => 0.0)] : [.. weights.Select(w => w / total)];
    }

    /// <summary>The smallest value whose cumulative share reaches <paramref name="percentile"/>
    /// — the measurement's nearest-rank rule.</summary>
    public static int Percentile(IReadOnlyDictionary<int, double> shares, int percentile)
    {
        if (shares.Count == 0) return 0;
        double target = percentile / 100.0 - 1e-12, cumulative = 0;
        foreach (var (v, s) in shares.OrderBy(kv => kv.Key))
        {
            cumulative += s;
            if (cumulative >= target) return v;
        }
        return shares.Keys.Max();
    }

    /// <summary>
    /// A counted field's LOW / TYPICAL / HIGH re-weighting (seventy-third amendment). With no
    /// knob moved off the table's own P10 / median / P90 the table is returned UNCHANGED
    /// (seventy-first amendment (2)). Otherwise the table is cut into four regions at the
    /// three knob values — below low, low to typical, typical to high inclusive, above
    /// high — each region gets 10 / 40 / 40 / 10 % and its values keep their shares relative
    /// to one another; a region holding no value of the table gives its share to the knob's
    /// own value (low for the first two, typical for the third, high for the last) — the one
    /// place a value can enter, and only at the user's hand.
    /// </summary>
    public static ImmutableDictionary<int, double> ReweightCounted(
        IReadOnlyDictionary<int, double> shares, CountedFieldKnobs? knobs, int lowPercentile = 10, int highPercentile = 90)
    {
        var table = shares.ToImmutableDictionary();
        if (knobs is null || (knobs.Low is null && knobs.Typical is null && knobs.High is null) || table.Count == 0)
            return table;
        int measuredLow = Percentile(table, lowPercentile);
        int measuredTypical = Percentile(table, 50);
        int measuredHigh = Percentile(table, highPercentile);
        int[] k = [knobs.Low ?? measuredLow, knobs.Typical ?? measuredTypical, knobs.High ?? measuredHigh];
        if (k[0] == measuredLow && k[1] == measuredTypical && k[2] == measuredHigh) return table;
        Array.Sort(k);
        int low = k[0], typical = k[1], high = k[2];

        int RegionOf(int v) => v < low ? 0 : v < typical ? 1 : v <= high ? 2 : 3;
        int[] ownValue = [low, low, typical, high];
        var mass = new double[4];
        foreach (var (v, s) in table) mass[RegionOf(v)] += s;
        var result = new Dictionary<int, double>();
        foreach (var (v, s) in table)
        {
            int r = RegionOf(v);
            if (mass[r] > 0) result[v] = result.GetValueOrDefault(v) + RegionShares[r] * s / mass[r];
        }
        for (int r = 0; r < 4; r++)
            if (mass[r] <= 0) result[ownValue[r]] = result.GetValueOrDefault(ownValue[r]) + RegionShares[r];
        return result.ToImmutableDictionary();
    }

    /// <summary>
    /// Re-weights shares by per-share multipliers, then by named knobs: each share times
    /// its multiplier (1 where none is set) times e^(Σ knob × the share's feature), then
    /// renormalized. A zero share stays zero. With every knob at 0 and no multiplier the
    /// table is returned unchanged.
    /// </summary>
    public static ImmutableDictionary<int, double> Reweight(
        IReadOnlyDictionary<int, double> shares,
        IReadOnlyDictionary<int, double>? multipliers,
        IReadOnlyList<(double Knob, Func<int, double> Feature)> knobs)
    {
        var active = knobs.Where(k => k.Knob != 0).ToList();
        if ((multipliers is null || multipliers.Count == 0) && active.Count == 0) return shares.ToImmutableDictionary();
        var result = new Dictionary<int, double>();
        foreach (var (v, s) in shares)
        {
            double w = s * Math.Max(0, multipliers?.GetValueOrDefault(v, 1.0) ?? 1.0);
            double e = active.Sum(k => k.Knob * k.Feature(v));
            result[v] = w * Math.Exp(e);
        }
        double total = result.Values.Sum();
        if (total <= 0) return shares.ToImmutableDictionary();
        return result.ToImmutableDictionary(kv => kv.Key, kv => kv.Value / total);
    }

    /// <summary>The same for a table of fixed width, indexed 0…n−1.</summary>
    public static ImmutableArray<double> Reweight(
        IReadOnlyList<double> shares,
        IReadOnlyList<double>? multipliers,
        IReadOnlyList<(double Knob, Func<int, double> Feature)> knobs)
    {
        var asDictionary = Enumerable.Range(0, shares.Count).ToDictionary(i => i, i => shares[i]);
        var m = multipliers is null ? null : Enumerable.Range(0, multipliers.Count).ToDictionary(i => i, i => multipliers[i]);
        var r = Reweight(asDictionary, m, knobs);
        return [.. Enumerable.Range(0, shares.Count).Select(i => r.GetValueOrDefault(i))];
    }

    // ── the named knobs' features (eighty-second, eighty-fourth, eighty-fifth amendments) ──
    // Contour classes in the measurement's label order: Level, Ascent, Descent, Arch, Trough, Oscillation.

    /// <summary>Rising (Ascent, Arch) +1, falling (Descent, Trough) −1.</summary>
    public static double RisingFalling(int contour) => contour is 1 or 3 ? 1 : contour is 2 or 4 ? -1 : 0;

    /// <summary>Arched (Arch, Trough, Oscillation) +1, straight (Ascent, Descent) −1, Level 0.</summary>
    public static double ArchedStraight(int contour) => contour is 3 or 4 or 5 ? 1 : contour is 1 or 2 ? -1 : 0;

    /// <summary>Early +1, middle 0, late −1.</summary>
    public static double EarlyLate(int third) => third == 0 ? 1 : third == 2 ? -1 : 0;

    public static double Repeat(int move) => move == 0 ? 1 : 0;

    /// <summary>A third once, a fourth twice, a fifth three times …; a step or repeat 0.</summary>
    public static double LeapWidth(int move) => Math.Abs(move) >= 2 ? Math.Abs(move) - 1 : 0;

    public static double UpDown(int move) => Math.Sign(move);

    /// <summary>The direction of a move-after-move line's previous move: +1 up, −1 down, 0 none or repeat.</summary>
    public static int LineDirection(int line) => line is 2 or 4 ? 1 : line is 3 or 5 ? -1 : 0;

    /// <summary>On a line after a moving note: +1 against the previous move's direction, −1 with it.</summary>
    public static double TurnBackCarryOn(int line, int move)
    {
        int d = LineDirection(line);
        return d == 0 || move == 0 ? 0 : Math.Sign(move) == -d ? 1 : -1;
    }

    /// <summary>The same, on the two lines after a third or more only.</summary>
    public static double TurnBackAfterLeap(int line, int move) => line is 4 or 5 ? TurnBackCarryOn(line, move) : 0;

    public static double TowardFinal(int degree) => ((degree % 7) + 7) % 7 == 0 ? 1 : 0;

    public static double HighLow(int degree) => degree / 4.0;

    /// <summary>Narrow +, wide −: minus the square of the distance from the typical degree, in fours.</summary>
    public static double NarrowWide(int degree, int typical) => -Math.Pow((degree - typical) / 4.0, 2);
}
