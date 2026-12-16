using System.IO;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PalestrinaAnalysis;

/// <summary>Per-mode aggregation with an honest error on every figure.
///
/// WHY THIS EXISTS. Every per-mode number in this report is a mean over movements, and
/// movements are NOT independent observations: the movements of one Mass resemble each other
/// far more than two movements picked at random. Measured over the 101 Masses, the correlation
/// within a work runs 0.12 for root motion and 0.67 for triad quality, and at ~13 movements per
/// Mass that inflates the variance of a mean by a factor of 2.4 to 9.0. The corpus's 1,310
/// classified movements therefore carry, for triad quality, the information of about 145
/// independent observations — which is close to the number of WORKS, not movements.
///
/// So the effective sample size is computed rather than assumed, and printed. A table that
/// shows a mean without its error invites a reader to treat a 2-point difference as a finding
/// when the error is 3 points; that is what happened to the by-final rows this replaces.
///
/// THE REPORTING FLOOR, decided 2026-08-16 on his order: a per-mode figure is published when
/// its bucket holds at least <see cref="WorkFloor"/> distinct works. Fifteen works buys a
/// standard error of about 3.5 points on the worst-dispersed quantity, which is a fifth of the
/// 18-point separation between the two triad-quality families — the finest real distinction the
/// corpus supports. A larger floor buys nothing, because the differences inside a family are
/// smaller than the error at EVERY bucket size available: Dorian has 360 movements and still
/// cannot be told from Phrygian on triad quality. The limit is Palestrina's own variation
/// between Masses, not our sample.</summary>
public static class ModeStats
{
    /// <summary>Distinct works a mode bucket needs before its figures are published.</summary>
    public const int WorkFloor = 15;

    /// <summary>One movement's contribution: which mode, which work, and the value measured.</summary>
    public readonly record struct Observation(string Mode, string Work, double Value);

    public sealed class ModeRow
    {
        public required string Mode;
        public required int Movements;
        public required int Works;
        public required double Mean;
        public required double StandardError;
        public bool Reportable => Works >= WorkFloor;
    }

    public sealed class Summary
    {
        public required List<ModeRow> Rows;
        /// <summary>Pooled within-mode standard deviation across movements.</summary>
        public required double WithinModeSd;
        /// <summary>Correlation between two movements of the same Mass (one-way random effects).</summary>
        public required double WorkIcc;
        /// <summary>Variance inflation from that clustering: 1 + (mean movements per work - 1) x ICC.</summary>
        public required double DesignEffect;
        public required double MeanMovementsPerWork;
        public required int TotalWorks;
    }

    /// <summary>Aggregate one measured quantity by mode, with the clustering-corrected error.
    /// Observations whose mode is "unknown" or "unclassified" are dropped from the rows but
    /// still counted toward the corpus-level variance components, because they are as much
    /// evidence about how much movements vary as any other movement is.</summary>
    public static Summary Aggregate(IEnumerable<Observation> observations)
    {
        var obs = observations.ToList();
        if (obs.Count == 0)
            return new Summary { Rows = new(), WithinModeSd = 0, WorkIcc = 0, DesignEffect = 1, MeanMovementsPerWork = 0, TotalWorks = 0 };

        // Pooled within-mode standard deviation: how much one movement differs from others of
        // its own mode. Removing the mode mean first is what makes this the right dispersion for
        // the error of a MODE mean rather than of the corpus mean.
        double withinSs = 0;
        int withinDf = 0;
        foreach (var g in obs.GroupBy(o => o.Mode))
        {
            if (g.Count() < 2) continue;
            double mu = g.Average(o => o.Value);
            withinSs += g.Sum(o => (o.Value - mu) * (o.Value - mu));
            withinDf += g.Count() - 1;
        }
        double sdWithin = withinDf > 0 ? Math.Sqrt(withinSs / withinDf) : 0;

        // Intraclass correlation by work, from a one-way random-effects decomposition. Work and
        // mode are CROSSED here, not nested — 89 of the 101 Masses span two or more modes — so
        // this measures a Mass's own character and not the mode's.
        var byWork = obs.GroupBy(o => o.Work).ToList();
        double grand = obs.Average(o => o.Value);
        double betweenSs = byWork.Sum(g => g.Count() * Math.Pow(g.Average(o => o.Value) - grand, 2));
        double totalSs = obs.Sum(o => (o.Value - grand) * (o.Value - grand));
        double withinWorkSs = totalSs - betweenSs;

        int nWorks = byWork.Count;
        double meanPerWork = (double)obs.Count / nWorks;
        double icc = 0;
        if (nWorks > 1 && obs.Count > nWorks && meanPerWork > 1)
        {
            double msBetween = betweenSs / (nWorks - 1);
            double msWithin = withinWorkSs / (obs.Count - nWorks);
            double denom = msBetween + (meanPerWork - 1) * msWithin;
            if (denom > 0) icc = Math.Max(0, (msBetween - msWithin) / denom);
        }
        double designEffect = 1 + (meanPerWork - 1) * icc;

        var rows = obs
            .Where(o => o.Mode is not ("unknown" or "unclassified"))
            .GroupBy(o => o.Mode)
            .Select(g => new ModeRow
            {
                Mode = g.Key,
                Movements = g.Count(),
                Works = g.Select(o => o.Work).Distinct().Count(),
                Mean = g.Average(o => o.Value),
                StandardError = g.Count() > 0 ? sdWithin * Math.Sqrt(designEffect / g.Count()) : 0,
            })
            .OrderByDescending(r => r.Movements)
            .ToList();

        return new Summary
        {
            Rows = rows,
            WithinModeSd = sdWithin,
            WorkIcc = icc,
            DesignEffect = designEffect,
            MeanMovementsPerWork = meanPerWork,
            TotalWorks = nWorks,
        };
    }

    /// <summary>The report block for one quantity: the variance components, then a row per mode
    /// carrying its movement count, its work count, its mean and its error, with anything under
    /// the floor marked rather than hidden.</summary>
    public static IEnumerable<string> Report(string title, Summary s, string unit = "%", double scale = 100.0)
    {
        yield return $"  {title}";
        yield return $"    within-mode SD across movements {scale * s.WithinModeSd:0.0}{unit}; "
                   + $"{s.TotalWorks} works, {s.MeanMovementsPerWork:0.0} movements each, "
                   + $"work ICC {s.WorkIcc:0.000}, design effect {s.DesignEffect:0.00}";
        yield return "    mode          mov  works    mean    +/-";
        foreach (var r in s.Rows)
            yield return $"    {r.Mode,-12} {r.Movements,4} {r.Works,6}  {scale * r.Mean,6:0.0}{unit} {scale * r.StandardError,5:0.0}"
                       + (r.Reportable ? "" : $"   BELOW FLOOR ({WorkFloor} works) — not reportable");
    }
}
