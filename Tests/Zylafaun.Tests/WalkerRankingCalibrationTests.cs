using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Zylafaun.DataAnalytics.Tonal;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Stochastic;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// ISS / walker-derived scorer — Phase 5 (RANK) STEP 1: CALIBRATION ONLY.
//
// Phase 5 would, at the cento/corpus pick sites, prefer the candidate with the
// LOWEST walker MeanSurprisal among those that already pass the (Phase-4) hard
// gate. The documented risk (plan §Risks, handoff): a walker-likelihood ranker
// rewards walker-TYPICAL output, so an unusual-but-authentic corpus word can
// read as improbable and be demoted below a blander option — a quiet false
// reject of good material.
//
// This is a READ-ONLY measurement. It touches NO selection logic. It reports the
// surprisal distribution of authentic corpus words (the band a ranker would be
// choosing within), compares it to the walker's own output (the "typical" band),
// and demonstrates the load-bearing design constraint: surprisal alone does NOT
// separate good from bad shapes — the hard gate must remain the filter and
// surprisal can only ever be a tiebreaker BEHIND it.
//
// Run:  dotnet test --filter FullyQualifiedName~WalkerRankingCalibrationTests
// Read the numbers from the test's stdout (ITestOutputHelper).
// ─────────────────────────────────────────────────────────────────────────────
[Collection("WalkerGolden")]
public class WalkerRankingCalibrationTests
{
    private readonly ITestOutputHelper _out;
    public WalkerRankingCalibrationTests(ITestOutputHelper output) => _out = output;

    private static ImmutableArray<int> Deg(params int[] d) => [.. d];

    private static bool HasNeverAcceptable(SequenceLikelihood lk) =>
        lk.Notes.Any(n => !n.Legal && n.FailedRule is { } r
            && StochasticWordGenerator.IsNeverAcceptable(r));

    private static double Pct(IReadOnlyList<double> sorted, double p)
    {
        if (sorted.Count == 0) return double.NaN;
        if (sorted.Count == 1) return sorted[0];
        double rank = p * (sorted.Count - 1);
        int lo = (int)Math.Floor(rank);
        int hi = (int)Math.Ceiling(rank);
        double frac = rank - lo;
        return sorted[lo] + (sorted[hi] - sorted[lo]) * frac;
    }

    private readonly record struct Scored(int Length, double MeanSurprisal, int Illegal, bool GatePass);

    // Score a corpus word the way a ranker would: density-OFF (matching the
    // enforce gate's regime, so legality is judged identically), then read the
    // mean surprisal over its legal notes. IllegalNoteCount here is the gate's
    // never-acceptable test material.
    private static Scored Measure(int mode, ImmutableArray<int> degrees)
    {
        var lk = StochasticWordGenerator.ScoreLikelihood(
            mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, degrees,
            conjunctWindow: 0, conjunctBudget: -1);
        return new Scored(degrees.Length, lk.MeanSurprisal, lk.IllegalNoteCount,
            GatePass: !HasNeverAcceptable(lk));
    }

    [Fact]
    public void Report_CorpusSurprisalDistribution_ForRankingCalibration()
    {
        double priorRep = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.0;

            _out.WriteLine("=== Phase 5 ranking calibration — corpus MeanSurprisal (density-off) ===");
            _out.WriteLine("mode |   N | gatePass | surprisal: min  p10  med   mean  p90   max | poolSpread(med) | len: lowSurp/hiSurp");

            var allGatePass = new List<Scored>();
            var perPoolSpread = new List<double>();
            int grandTotal = 0;

            for (int mode = 1; mode <= 8; mode++)
            {
                var candidates = ChantCorpusHydrator.QueryCorpusWords(
                    mode, contour: null, minNotes: 3, maxNotes: 12, requireCadence: null);

                var pool = new List<Scored>();
                foreach (var c in candidates.Take(120))
                {
                    if (c.Degrees.IsDefaultOrEmpty) continue;
                    grandTotal++;
                    pool.Add(Measure(mode, c.Degrees));
                }
                if (pool.Count == 0)
                {
                    _out.WriteLine($"{mode,4} |   0 | (no corpus candidates)");
                    continue;
                }

                var pass = pool.Where(s => s.GatePass).ToList();
                allGatePass.AddRange(pass);

                var surp = pass.Select(s => s.MeanSurprisal)
                               .Where(double.IsFinite).OrderBy(x => x).ToList();

                // In-pool ranking effect: among gate-passers, the spread between the
                // most and least walker-like — how much a lowest-surprisal pick can
                // move the choice within this mode's pool.
                double poolSpread = surp.Count > 1 ? surp[^1] - surp[0] : 0.0;
                perPoolSpread.Add(poolSpread);

                // Short-word bias check: is the lowest-surprisal third systematically
                // shorter (blander) than the highest-surprisal third?
                var bySurp = pass.Where(s => double.IsFinite(s.MeanSurprisal))
                                 .OrderBy(s => s.MeanSurprisal).ToList();
                double lowLen = double.NaN, hiLen = double.NaN;
                if (bySurp.Count >= 3)
                {
                    int third = bySurp.Count / 3;
                    lowLen = bySurp.Take(third).Average(s => s.Length);
                    hiLen = bySurp.Skip(bySurp.Count - third).Average(s => s.Length);
                }

                _out.WriteLine(
                    $"{mode,4} | {pool.Count,3} | {pass.Count,3}/{pool.Count,-3} | " +
                    $"{Pct(surp, 0.0),5:F2} {Pct(surp, 0.10),5:F2} {Pct(surp, 0.50),5:F2} " +
                    $"{surp.Average(),5:F2} {Pct(surp, 0.90),5:F2} {Pct(surp, 1.0),5:F2} | " +
                    $"{poolSpread,14:F2} | {lowLen,5:F1}/{hiLen,-5:F1}");
            }

            if (grandTotal == 0)
            {
                _out.WriteLine("Corpus unavailable in this environment — no numbers to report.");
                return;
            }

            // ── Aggregate corpus band ───────────────────────────────────────────────
            var allSurp = allGatePass.Select(s => s.MeanSurprisal)
                                     .Where(double.IsFinite).OrderBy(x => x).ToList();
            _out.WriteLine("");
            _out.WriteLine($"CORPUS (gate-passers, all modes): N={allSurp.Count}  " +
                $"min={Pct(allSurp, 0):F2}  p10={Pct(allSurp, 0.10):F2}  med={Pct(allSurp, 0.50):F2}  " +
                $"mean={allSurp.Average():F2}  p90={Pct(allSurp, 0.90):F2}  max={Pct(allSurp, 1.0):F2}");
            _out.WriteLine($"Median in-pool surprisal spread (per mode): {perPoolSpread.DefaultIfEmpty(0).OrderBy(x => x).ElementAt(perPoolSpread.Count / 2):F2}");

            // ── Walker baseline: where the walker's OWN output sits ─────────────────
            var walkerSurp = new List<double>();
            for (int mode = 1; mode <= 8; mode++)
                for (int seed = 0; seed < 40; seed++)
                {
                    var w = StochasticWordGenerator.Generate(
                        mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, null, 8, new Random(seed));
                    if (w.IsDefaultOrEmpty) continue;
                    var lk = StochasticWordGenerator.ScoreLikelihood(
                        mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, w,
                        conjunctWindow: 0, conjunctBudget: -1);
                    if (double.IsFinite(lk.MeanSurprisal)) walkerSurp.Add(lk.MeanSurprisal);
                }
            walkerSurp.Sort();
            _out.WriteLine($"WALKER  (own output, all modes):  N={walkerSurp.Count}  " +
                $"min={Pct(walkerSurp, 0):F2}  p10={Pct(walkerSurp, 0.10):F2}  med={Pct(walkerSurp, 0.50):F2}  " +
                $"mean={walkerSurp.Average():F2}  p90={Pct(walkerSurp, 0.90):F2}  max={Pct(walkerSurp, 1.0):F2}");

            // ── The load-bearing design check: surprisal does NOT replace the gate ──
            // Known-bad shapes the gate rejects. Report their surprisal over their
            // LEGAL notes against the corpus median: if any sits at/below the corpus
            // median, ranking by surprisal alone would rank a diabolus well — proving
            // surprisal must stay BEHIND the hard gate, never substitute for it.
            _out.WriteLine("");
            _out.WriteLine("Known-bad shapes (gate rejects these) — surprisal vs corpus median:");
            double corpusMed = Pct(allSurp, 0.50);
            (string name, ImmutableArray<int> deg)[] bad =
            {
                ("D-G-C  stacked fourths", Deg(0, 3, 6)),
                ("F-A-E-G angular",        Deg(2, 4, 1, 3)),
                ("A-D-A  fifth bounce",    Deg(4, 0, 4)),
                ("A-C-Bb-E-D tritone",     Deg(4, 6, 5, 1, 0)),
            };
            foreach (var (name, deg) in bad)
            {
                var lk = StochasticWordGenerator.ScoreLikelihood(
                    1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, deg,
                    conjunctWindow: 0, conjunctBudget: -1);
                string verdict = lk.MeanSurprisal <= corpusMed
                    ? "  <-- AT/BELOW corpus median: surprisal alone would NOT catch it"
                    : "";
                _out.WriteLine($"  {name,-24} meanSurp(legal)={lk.MeanSurprisal,5:F2}  " +
                    $"illegal={lk.IllegalNoteCount}  gateReject={HasNeverAcceptable(lk)}{verdict}");
            }

            // Soft sanity: gate-passing corpus words have a bounded median surprisal.
            // (Observational guard — the real product is the printed table above.)
            Assert.True(corpusMed >= 0.0 && corpusMed < 8.0,
                $"Corpus median surprisal {corpusMed:F2} outside the sane [0,8) band.");
        }
        finally
        {
            RepercussionParameters.Dial = priorRep;
        }
    }

    // The largest FINITE per-note surprise in a word (illegal/infinite notes and the
    // deterministic first note excluded) — the quantity a per-note spoiler gate keys on.
    private static double MaxFiniteSurprise(SequenceLikelihood lk)
    {
        double m = 0.0;
        foreach (var n in lk.Notes)
            if (n.Index > 0 && !n.ForcedContext && double.IsFinite(n.Surprisal) && n.Surprisal > m)
                m = n.Surprisal;
        return m;
    }

    // Whether the word contains a hard-illegal (infinite-surprise) edge — already the
    // hard gate's province, but a finite spoiler threshold would catch these too.
    private static bool HasInfiniteNote(SequenceLikelihood lk) =>
        lk.Notes.Any(n => n.Index > 0 && !n.ForcedContext && !double.IsFinite(n.Surprisal));

    // ── Spoiler-gate viability: per-note MAX surprise, NOT the mean ──────────────────
    // The "single note above a level spoils the word" proposal rides on the per-note
    // maximum, which the mean dilutes away. The decisive empirical question: is there a
    // threshold T that would spoil malformed words WITHOUT rejecting authentic chant?
    // This measures the false-reject rate (authentic gate-passing corpus words a spoiler
    // would newly reject) at a range of T, the walker's own per-note ceiling (the floor
    // any T must clear), and whether the known-bad shapes even carry a high FINITE note
    // (their defect is the infinite illegal edge the hard gate already owns). Read-only.
    [Fact]
    public void Report_PerNoteMaxSurprise_SpoilerGateViability()
    {
        double priorRep = RepercussionParameters.Dial;
        try
        {
            RepercussionParameters.Dial = 0.0;
            double[] T = { 2.5, 3.0, 3.5, 4.0, 4.5, 5.0, 6.0 };

            _out.WriteLine("=== Phase 5 — per-note MAX finite surprise: spoiler-gate viability (density-off) ===");
            _out.WriteLine("A spoiler rejects a HARD-GATE-PASSING word if any single note's surprise >= T.");
            _out.WriteLine("spoil% = AUTHENTIC gate-passing corpus words that would be NEWLY rejected (false rejects).");
            _out.WriteLine("");
            _out.WriteLine("mode | Npass | illegalNote% | maxFinite med/p90/p99/max | spoil% @ T=2.5/3/3.5/4/4.5/5/6");

            var all = new List<(double maxFinite, bool hasInf)>();
            int grand = 0;

            for (int mode = 1; mode <= 8; mode++)
            {
                var candidates = ChantCorpusHydrator.QueryCorpusWords(
                    mode, contour: null, minNotes: 3, maxNotes: 12, requireCadence: null);
                var pass = new List<(double maxFinite, bool hasInf)>();
                foreach (var c in candidates.Take(120))
                {
                    if (c.Degrees.IsDefaultOrEmpty) continue;
                    grand++;
                    var lk = StochasticWordGenerator.ScoreLikelihood(
                        mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, c.Degrees,
                        conjunctWindow: 0, conjunctBudget: -1);
                    if (HasNeverAcceptable(lk)) continue; // only words the hard gate keeps
                    pass.Add((MaxFiniteSurprise(lk), HasInfiniteNote(lk)));
                }
                if (pass.Count == 0) { _out.WriteLine($"{mode,4} | (no corpus candidates)"); continue; }
                all.AddRange(pass);

                var maxes = pass.Select(p => p.maxFinite).OrderBy(x => x).ToList();
                double illegalPct = 100.0 * pass.Count(p => p.hasInf) / pass.Count;
                string spoils = string.Join("/", T.Select(t =>
                    $"{100.0 * pass.Count(p => p.hasInf || p.maxFinite >= t) / pass.Count:F0}"));
                _out.WriteLine($"{mode,4} | {pass.Count,5} | {illegalPct,10:F0}% | " +
                    $"{Pct(maxes, 0.5),4:F2}/{Pct(maxes, 0.9),4:F2}/{Pct(maxes, 0.99),4:F2}/{Pct(maxes, 1.0),4:F2} | {spoils}");
            }

            if (grand == 0) { _out.WriteLine("Corpus unavailable in this environment."); return; }

            var aggMax = all.Select(p => p.maxFinite).OrderBy(x => x).ToList();
            double aggIllegal = 100.0 * all.Count(p => p.hasInf) / all.Count;
            _out.WriteLine("");
            _out.WriteLine($"CORPUS gate-passers: N={all.Count}  illegalNote%={aggIllegal:F0}  " +
                $"maxFinite med={Pct(aggMax, 0.5):F2} p90={Pct(aggMax, 0.9):F2} p99={Pct(aggMax, 0.99):F2} max={Pct(aggMax, 1.0):F2}");
            _out.WriteLine("CORPUS spoil% (false-reject rate) by T: " +
                string.Join("  ", T.Select(t =>
                    $"T={t}:{100.0 * all.Count(p => p.hasInf || p.maxFinite >= t) / all.Count:F0}%")));

            // Walker's OWN output: the per-note ceiling of normal generated material.
            // Any threshold below this rejects the walker's own typical notes.
            var walkerMax = new List<double>();
            for (int mode = 1; mode <= 8; mode++)
                for (int seed = 0; seed < 40; seed++)
                {
                    var w = StochasticWordGenerator.Generate(
                        mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, null, 8, new Random(seed));
                    if (w.IsDefaultOrEmpty) continue;
                    var lk = StochasticWordGenerator.ScoreLikelihood(
                        mode, MelodicSegmentKind.Body, TextureState.SemiOrnate, w,
                        conjunctWindow: 0, conjunctBudget: -1);
                    walkerMax.Add(MaxFiniteSurprise(lk));
                }
            walkerMax.Sort();
            _out.WriteLine($"WALKER own output:   N={walkerMax.Count}  " +
                $"maxFinite med={Pct(walkerMax, 0.5):F2} p90={Pct(walkerMax, 0.9):F2} p99={Pct(walkerMax, 0.99):F2} max={Pct(walkerMax, 1.0):F2}");

            // Known-bad shapes: does a finite spoiler even CATCH them? Their defect is the
            // infinite illegal edge (already the hard gate's job), not a high finite note.
            _out.WriteLine("");
            _out.WriteLine("Known-bad shapes — per-note surprises (inf = hard-illegal edge):");
            (string name, ImmutableArray<int> deg)[] bad =
            {
                ("D-G-C",       Deg(0, 3, 6)),
                ("F-A-E-G",     Deg(2, 4, 1, 3)),
                ("A-D-A",       Deg(4, 0, 4)),
                ("A-C-Bb-E-D",  Deg(4, 6, 5, 1, 0)),
            };
            foreach (var (name, deg) in bad)
            {
                var lk = StochasticWordGenerator.ScoreLikelihood(
                    1, MelodicSegmentKind.Termination, TextureState.SemiOrnate, deg,
                    conjunctWindow: 0, conjunctBudget: -1);
                string perNote = string.Join(" ", lk.Notes.Skip(1).Select(n =>
                    double.IsFinite(n.Surprisal) ? n.Surprisal.ToString("F2") : "inf"));
                _out.WriteLine($"  {name,-12} surprises=[{perNote}]  " +
                    $"maxFinite={MaxFiniteSurprise(lk):F2}  illegalEdge={HasInfiniteNote(lk)}");
            }

            Assert.True(all.Count > 0);
        }
        finally
        {
            RepercussionParameters.Dial = priorRep;
        }
    }
}
