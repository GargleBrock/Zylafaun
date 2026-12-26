using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.Imitation;

namespace Zylafaun.Tests;

/// <summary>
/// 2026-11-04, his question "why do we set the limit at two semibreves?" about the plan
/// to move a cadence inside a point clear of the soggetto
/// (`Design, etc\MOVING_INNER_CADENCES_PLAN.md`). Run by hand (REACH_PROBE_OUT set; the
/// SOLO_PROBE_ switches choose the agent and the form — SOLO_PROBE_SPANS=on is needed, and
/// SOLO_PROBE_SECONDS=1 keeps the search short, since only the plans are measured).
/// For each piece, from the first solve attempt's plans: every cadence inside a point is
/// judged by the test of 2026-11-03 (a soggetto tone struck at the arrival against the
/// closing tones of the voices making the cadence: a second, seventh or tritone, or a
/// fourth whose lower tone is the lowest of them). For each one that clashes, the boundary
/// before it is moved one semibreve at a time, earlier and later, and the cadences, entries
/// and release planned again exactly as the attempt does, until the nearest place where
/// the cadence is clear, still made, and no other cadence is worse. Then the moves are
/// applied in order under reaches of 1, 2, 3, 4 semibreves and no limit, and the lengths of
/// the stretches compared with the drawn ones and the form's table of distances between
/// cadences. Nothing here changes a production path.
/// </summary>
public partial class SoloStretchProbe
{
    private static volatile bool ReachProbeOn;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, ReachResult> Reach = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, string> ReachErrors = new();

    private enum CadenceState { Clear, Clash, Dropped }

    private static readonly int[] ReachCaps = { 1, 2, 3, 4, int.MaxValue };

    private sealed class ReachResult
    {
        public int Interior;
        public int Clashing;
        public int ClashingSecondMinim;
        public int DroppedAtDraw;
        public bool ScaffoldMatches = true;
        /// <summary>Per clashing cadence: the nearest distance meeting all three
        /// conditions (null = none in the room), the nearest clearing it alone,
        /// and the room either way.</summary>
        public readonly List<(int? Fit, int? ClearAlone, int RoomEarlier, int RoomLater, int FitSign)> Clashes = new();
        /// <summary>Per clashing cadence: which boundary of its point (0 = after
        /// the first stretch), the two stretches' drawn lengths, and whether the
        /// soggetto tone clashes with the cadence's own closing degree (then no
        /// voicing of the close can clear it).</summary>
        public readonly List<(int K, int Before, int After, bool AgainstDegree)> ClashDetail = new();
        public readonly List<int> DrawnStretches = new();
        public readonly Dictionary<int, (List<int> Stretches, Dictionary<int, int> MovedBy, int Left)> ByCap = new();
    }

    private static int[] LastGivenOf(IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong Start, ulong End)> phrases)
    {
        var last = Enumerable.Repeat(-1, phrases.Count).ToArray();
        for (int g = 0; g < cf.Count; g++)
            for (int q = phrases.Count - 1; q >= 0; q--)
                if ((ulong)cf[g].StartChronons >= phrases[q].Start) { last[q] = g; break; }
        return last;
    }

    private static CadenceState Judge(
        int[] lastOf, IReadOnlyList<CadencePlanEntry> cadences, IReadOnlyList<ImitationPlanEntry> imitation,
        int q, int ordinal)
    {
        var cad = cadences.FirstOrDefault(c => c.Phrase == q);
        if (cad is null) return CadenceState.Dropped;
        int last = lastOf[q];
        if (last < 0) return CadenceState.Clear;
        var stated = imitation.SelectMany(p => p.Entries)
            .SelectMany(e => e.Pins
                .Where(p => p.GivenIndex == last && p.AttackOrdinal == ordinal && p.StatementTone)
                .Select(p => (e.Slot, p.Pitch)))
            .ToList();
        if (stated.Count == 0) return CadenceState.Clear;
        var busy = stated.Select(s => s.Slot).ToHashSet();
        var closing = cad.Voices.Where(v => !busy.Contains(v.Slot))
            .SelectMany(v => v.Pins.Where(p => p.ClosingTone).Select(p => p.Pitch)).ToList();
        if (closing.Count == 0) return CadenceState.Clear;
        int lowest = Math.Min(closing.Min(), stated.Min(s => s.Pitch));
        foreach (var (_, s) in stated)
            foreach (int t in closing)
            {
                int ic = Math.Abs(s - t) % 12;
                if (ic is 1 or 2 or 6 or 10 or 11) return CadenceState.Clash;
                if (ic == 5 && Math.Min(s, t) == lowest) return CadenceState.Clash;
            }
        return CadenceState.Clear;
    }

    /// <summary>Does a soggetto tone struck at the arrival clash with the cadence's
    /// own closing degree? Such a clash survives every voicing of the close.</summary>
    private static bool AgainstDegree(
        int[] lastOf, IReadOnlyList<CadencePlanEntry> cadences, IReadOnlyList<ImitationPlanEntry> imitation, int q)
    {
        var cad = cadences.FirstOrDefault(c => c.Phrase == q);
        if (cad is null || lastOf[q] < 0) return false;
        int last = lastOf[q];
        return imitation.SelectMany(p => p.Entries)
            .SelectMany(e => e.Pins.Where(p => p.GivenIndex == last && p.AttackOrdinal == 0 && p.StatementTone))
            .Any(p => Math.Abs(p.Pitch - cad.ClosingTone) % 12 is 1 or 2 or 6 or 10 or 11);
    }

    private static CadenceState[] States(
        IReadOnlyList<VoiceEvent> cf, IReadOnlyList<(ulong Start, ulong End)> phrases,
        (IReadOnlyList<CadencePlanEntry> Cadences, IReadOnlyList<ImitationPlanEntry> Imitation) plans)
    {
        var lastOf = LastGivenOf(cf, phrases);
        return Enumerable.Range(0, phrases.Count)
            .Select(q => Judge(lastOf, plans.Cadences, plans.Imitation, q, 0)).ToArray();
    }

    /// <summary>No cadence but <paramref name="q"/> gains a clash or loses its plan.</summary>
    private static bool NoneWorse(CadenceState[] before, CadenceState[] after, int q)
    {
        for (int i = 0; i < before.Length && i < after.Length; i++)
        {
            if (i == q) continue;
            if (before[i] == CadenceState.Clear && after[i] == CadenceState.Clash) return false;
            if (before[i] != CadenceState.Dropped && after[i] == CadenceState.Dropped) return false;
        }
        return true;
    }

    /// <summary>C111's own move (InnerCadenceFitting.MoveBoundary): the boundary after
    /// stretch <paramref name="k"/> of point <paramref name="p"/> moved <paramref name="d"/>
    /// semibreves (positive = later). Run with SOLO_PROBE_CLEAR=off so the plan measured is
    /// the drawn one, not the fitted one.</summary>
    private static (FormPlan Plan, IReadOnlyList<VoiceEvent> Events, IReadOnlyList<(ulong Start, ulong End)> Phrases)?
        MoveBoundary(FormPlan plan, ModeContext mode, int p, int k, int d)
        => InnerCadenceFitting.MoveBoundary(plan, mode, p, k, d);

    private static int[] Signs(long seed, int q)
    {
        ulong z = (ulong)seed + 0xC111C111A5A5A5A5UL * (ulong)(q + 1);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        z ^= z >> 31;
        return (z >> 63) == 0 ? new[] { -1, 1 } : new[] { 1, -1 };
    }

    private static IEnumerable<int> InnerStretches(FormPlan plan) =>
        plan.Points.Where(pt => pt.Spans is { Count: > 1 }).SelectMany(pt => pt.Spans!.Select(s => s.Semibreves));

    private static ReachResult MeasureReach(MultiVoiceComposer.CadenceMoveProbeContext ctx)
    {
        var result = new ReachResult();
        var plan = ctx.Plan;
        var mode = ctx.Mode;
        // The scaffold the attempt planned from must be the plan's own emission.
        var (emitted, emittedPhrases) = FormPlanScaffoldEmitter.Emit(plan, mode);
        result.ScaffoldMatches = emitted.Count == ctx.Scaffold.Count
            && emitted.Zip(ctx.Scaffold).All(x => x.First.Pitch == x.Second.Pitch
                && x.First.StartChronons == x.Second.StartChronons && x.First.LengthChronons == x.Second.LengthChronons)
            && emittedPhrases.SequenceEqual(ctx.Phrases);

        var pointOfPhrase = FormPlanScaffoldEmitter.PointOfPhrase(plan);
        var firstPhraseOf = new Dictionary<int, int>();
        for (int q = 0; q < pointOfPhrase.Length; q++) firstPhraseOf.TryAdd(pointOfPhrase[q], q);
        bool Interior(int q) => q + 1 < pointOfPhrase.Length && pointOfPhrase[q + 1] == pointOfPhrase[q];

        var basePlans = ctx.PlanAll(ctx.Scaffold, ctx.Phrases);
        var baseStates = States(ctx.Scaffold, ctx.Phrases, basePlans);
        var baseLast = LastGivenOf(ctx.Scaffold, ctx.Phrases);
        result.DrawnStretches.AddRange(InnerStretches(plan));

        for (int q = 0; q < ctx.Phrases.Count; q++)
        {
            if (!Interior(q)) continue;
            result.Interior++;
            if (baseStates[q] == CadenceState.Dropped) result.DroppedAtDraw++;
            if (Judge(baseLast, basePlans.Cadences, basePlans.Imitation, q, 1) == CadenceState.Clash)
                result.ClashingSecondMinim++;
            if (baseStates[q] != CadenceState.Clash) continue;
            result.Clashing++;

            // The nearest place, from the drawn plan.
            int p = pointOfPhrase[q], k = q - firstPhraseOf[p];
            var drawnSpans = plan.Points[p].Spans!;
            result.ClashDetail.Add((k, drawnSpans[k].Semibreves, drawnSpans[k + 1].Semibreves,
                AgainstDegree(baseLast, basePlans.Cadences, basePlans.Imitation, q)));
            int? fit = null, clearAlone = null;
            int fitSign = 0, roomEarlier = 0, roomLater = 0;
            var legal = new Dictionary<int, bool> { [-1] = true, [1] = true };
            var signs = Signs(ctx.Seed, q);
            for (int d = 1; legal[-1] || legal[1]; d++)
            {
                foreach (int sign in signs)
                {
                    if (!legal[sign]) continue;
                    var moved = MoveBoundary(plan, mode, p, k, sign * d);
                    if (moved is null) { legal[sign] = false; continue; }
                    if (sign < 0) roomEarlier = d; else roomLater = d;
                    if (fit is not null) continue; // still counting the room
                    var st = States(moved.Value.Events, moved.Value.Phrases, ctx.PlanAll(moved.Value.Events, moved.Value.Phrases));
                    if (st[q] != CadenceState.Clear) continue;
                    clearAlone ??= d;
                    if (NoneWorse(baseStates, st, q)) { fit = d; fitSign = sign; }
                }
            }
            result.Clashes.Add((fit, clearAlone, roomEarlier, roomLater, fitSign));
        }

        // The moves applied in order, under each reach.
        foreach (int cap in ReachCaps)
        {
            var cur = plan;
            IReadOnlyList<VoiceEvent> curEvents = ctx.Scaffold;
            IReadOnlyList<(ulong Start, ulong End)> curPhrases = ctx.Phrases;
            var curStates = baseStates;
            var movedBy = new Dictionary<int, int>();
            int left = 0;
            for (int q = 0; q < curPhrases.Count; q++)
            {
                if (!Interior(q) || curStates[q] != CadenceState.Clash) continue;
                int p = pointOfPhrase[q], k = q - firstPhraseOf[p];
                bool found = false;
                var legal = new Dictionary<int, bool> { [-1] = true, [1] = true };
                var signs = Signs(ctx.Seed, q);
                for (int d = 1; d <= cap && (legal[-1] || legal[1]) && !found; d++)
                    foreach (int sign in signs)
                    {
                        if (!legal[sign]) continue;
                        var moved = MoveBoundary(cur, mode, p, k, sign * d);
                        if (moved is null) { legal[sign] = false; continue; }
                        var st = States(moved.Value.Events, moved.Value.Phrases, ctx.PlanAll(moved.Value.Events, moved.Value.Phrases));
                        if (st[q] != CadenceState.Clear || !NoneWorse(curStates, st, q)) continue;
                        (cur, curEvents, curPhrases, curStates) = (moved.Value.Plan, moved.Value.Events, moved.Value.Phrases, st);
                        movedBy[d] = movedBy.GetValueOrDefault(d) + 1;
                        found = true;
                        break;
                    }
                if (!found) left++;
            }
            result.ByCap[cap] = (InnerStretches(cur).ToList(), movedBy, left);
        }
        return result;
    }

    [Fact]
    public void MeasureInnerCadenceReach()
    {
        string? outPath = Environment.GetEnvironmentVariable("REACH_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        ReachProbeOn = true;
        var failures = new List<string>();
        try
        {
            CollectPieces(null, Environment.GetEnvironmentVariable("SOLO_PROBE_RECORDS"), Seeds(), Seconds(), failures);
        }
        finally { ReachProbeOn = false; }
        File.WriteAllText(outPath, ReachReport(failures));
    }

    private static string ReachReport(List<string> failures)
    {
        var all = Reach.OrderBy(kv => kv.Key).Select(kv => kv.Value).ToList();
        var clashes = all.SelectMany(r => r.Clashes).ToList();
        string Pct(int n, int of) => of == 0 ? "-" : $"{100.0 * n / of:0.0}%";
        var sb = new StringBuilder();
        sb.AppendLine("# How far a cadence inside a point must move to clear the soggetto");
        sb.AppendLine();
        sb.AppendLine($"Pieces measured: {all.Count} (scaffold matched the plan's emission in {all.Count(r => r.ScaffoldMatches)}); errors: {ReachErrors.Count}.");
        sb.AppendLine($"Cadences inside points: {all.Sum(r => r.Interior)}; clashing at the arrival: {all.Sum(r => r.Clashing)} "
            + $"({Pct(all.Sum(r => r.Clashing), all.Sum(r => r.Interior))}); with no close at the draw: {all.Sum(r => r.DroppedAtDraw)}; "
            + $"clashing on the arrival's second minim (not judged by the plan): {all.Sum(r => r.ClashingSecondMinim)}.");
        sb.AppendLine();
        sb.AppendLine("## The nearest place that fits, each clashing cadence moved alone from the drawn plan");
        sb.AppendLine();
        sb.AppendLine("Fits = this cadence clear, still made, no other cadence worse. Clears alone = this cadence clear and made, whatever happens to the others.");
        sb.AppendLine();
        sb.AppendLine("| semibreves moved | fits | cumulative | clears alone | cumulative |");
        sb.AppendLine("|---|---|---|---|---|");
        int maxD = clashes.Select(c => Math.Max(c.Fit ?? 0, c.ClearAlone ?? 0)).DefaultIfEmpty(0).Max();
        int cumFit = 0, cumAlone = 0;
        for (int d = 1; d <= maxD; d++)
        {
            int f = clashes.Count(c => c.Fit == d), a = clashes.Count(c => c.ClearAlone == d);
            cumFit += f; cumAlone += a;
            sb.AppendLine($"| {d} | {f} | {Pct(cumFit, clashes.Count)} | {a} | {Pct(cumAlone, clashes.Count)} |");
        }
        sb.AppendLine($"| none in the room | {clashes.Count(c => c.Fit is null)} | | {clashes.Count(c => c.ClearAlone is null)} | |");
        sb.AppendLine();
        sb.AppendLine($"Fits earlier {clashes.Count(c => c.FitSign < 0)}, later {clashes.Count(c => c.FitSign > 0)}. "
            + $"Room either way (semibreves the boundary can move before a stretch falls under two), median earlier "
            + $"{Median(clashes.Select(c => (double)c.RoomEarlier))}, later {Median(clashes.Select(c => (double)c.RoomLater))}; "
            + $"no room at all {clashes.Count(c => c.RoomEarlier == 0 && c.RoomLater == 0)}.");
        var noFit = clashes.Where(c => c.Fit is null).ToList();
        if (noFit.Count > 0)
            sb.AppendLine($"Of those with no place: room in total (both ways) median {Median(noFit.Select(c => (double)(c.RoomEarlier + c.RoomLater)))}.");
        sb.AppendLine();
        // Where the clashes sit and what they clash with.
        var detail = all.SelectMany(r => r.Clashes.Zip(r.ClashDetail, (c, d) => (c, d))).ToList();
        sb.AppendLine("Where the clashing cadences sit (K = the boundary's place in its point, 0 = after the first stretch, which holds the soggetto and is floored at its length plus a close):");
        sb.AppendLine();
        sb.AppendLine("| | all clashing | with a place | with none |");
        sb.AppendLine("|---|---|---|---|");
        sb.AppendLine($"| K = 0 (after the first stretch) | {detail.Count(x => x.d.K == 0)} | {detail.Count(x => x.d.K == 0 && x.c.Fit is not null)} | {detail.Count(x => x.d.K == 0 && x.c.Fit is null)} |");
        sb.AppendLine($"| K ≥ 1 | {detail.Count(x => x.d.K >= 1)} | {detail.Count(x => x.d.K >= 1 && x.c.Fit is not null)} | {detail.Count(x => x.d.K >= 1 && x.c.Fit is null)} |");
        sb.AppendLine($"| the next stretch drawn at 2 | {detail.Count(x => x.d.After == 2)} | {detail.Count(x => x.d.After == 2 && x.c.Fit is not null)} | {detail.Count(x => x.d.After == 2 && x.c.Fit is null)} |");
        sb.AppendLine($"| clashing with the close's own degree | {detail.Count(x => x.d.AgainstDegree)} | {detail.Count(x => x.d.AgainstDegree && x.c.Fit is not null)} | {detail.Count(x => x.d.AgainstDegree && x.c.Fit is null)} |");
        sb.AppendLine($"| clashing only with another closing tone | {detail.Count(x => !x.d.AgainstDegree)} | {detail.Count(x => !x.d.AgainstDegree && x.c.Fit is not null)} | {detail.Count(x => !x.d.AgainstDegree && x.c.Fit is null)} |");
        sb.AppendLine();
        sb.AppendLine($"Pieces with any clashing cadence: {all.Count(r => r.Clashing > 0)} of {all.Count}; clashes per such piece median {Median(all.Where(r => r.Clashing > 0).Select(r => (double)r.Clashing))}, most {all.Max(r => r.Clashing)}.");
        sb.AppendLine("Pieces left with no clash after the moves: "
            + string.Join(", ", ReachCaps.Select(cap => $"reach {(cap == int.MaxValue ? "no limit" : cap.ToString())}: {all.Count(r => r.ByCap[cap].Left == 0)}")) + ".");
        sb.AppendLine();

        sb.AppendLine("## The moves applied in order, under each reach");
        sb.AppendLine();
        var drawn = all.SelectMany(r => r.DrawnStretches).ToList();
        var table = Zylafaun.Services.Generators.Counterpoint.PalestrinaCorpusProfiles.Form.PointLengthWeights;
        int tableTotal = table.Sum(t => t.Weight);
        sb.AppendLine("Stretch lengths are those of every stretch of the points of several cadences. "
            + "The form's table of distances between cadences (C112: Palestrina's structural cadences, four-part movements; tenth percentile 3, median 7, ninetieth 19 semibreves) is shown for reference; "
            + "stretches are never under 2, so the drawn ones already differ from it. "
            + "Drift = the share of stretches whose length differs from the drawn distribution (half the summed absolute difference of the shares).");
        sb.AppendLine();
        sb.AppendLine("| reach | moved 1 | moved 2 | moved 3 | moved 4+ | left clashing | stretches | median | 10th | 90th | drift from drawn |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        sb.AppendLine($"| as drawn | | | | | {clashes.Count} | {drawn.Count} | {Median(drawn.Select(x => (double)x))} | {Quantile(drawn, 0.1)} | {Quantile(drawn, 0.9)} | 0 |");
        foreach (int cap in ReachCaps)
        {
            var moved = all.SelectMany(r => r.ByCap[cap].Stretches).ToList();
            int By(int d) => all.Sum(r => r.ByCap[cap].MovedBy.GetValueOrDefault(d));
            int byMore = all.Sum(r => r.ByCap[cap].MovedBy.Where(kv => kv.Key >= 4).Sum(kv => kv.Value));
            sb.AppendLine($"| {(cap == int.MaxValue ? "no limit" : cap.ToString())} | {By(1)} | {By(2)} | {By(3)} | {byMore} | "
                + $"{all.Sum(r => r.ByCap[cap].Left)} | {moved.Count} | {Median(moved.Select(x => (double)x))} | {Quantile(moved, 0.1)} | {Quantile(moved, 0.9)} | {Drift(drawn, moved):0.000} |");
        }
        sb.AppendLine();
        sb.AppendLine("Share of stretches at each length:");
        sb.AppendLine();
        var lengths = Enumerable.Range(1, 16).ToList();
        sb.AppendLine("| | " + string.Join(" | ", lengths.Select(l => l == 16 ? "16+" : l.ToString())) + " |");
        sb.AppendLine("|---|" + string.Join("", lengths.Select(_ => "---|")));
        string Row(string name, Func<int, double> share) =>
            $"| {name} | " + string.Join(" | ", lengths.Select(l => $"{100 * share(l):0.0}")) + " |";
        double ShareOf(List<int> xs, int l) => xs.Count == 0 ? 0 : (double)xs.Count(x => l == 16 ? x >= 16 : x == l) / xs.Count;
        sb.AppendLine(Row("table", l => (double)table.Where(t => l == 16 ? t.Semibreves >= 16 : t.Semibreves == l).Sum(t => t.Weight) / tableTotal));
        sb.AppendLine(Row("drawn", l => ShareOf(drawn, l)));
        foreach (int cap in ReachCaps)
        {
            var moved = all.SelectMany(r => r.ByCap[cap].Stretches).ToList();
            sb.AppendLine(Row(cap == int.MaxValue ? "no limit" : $"reach {cap}", l => ShareOf(moved, l)));
        }
        sb.AppendLine();
        foreach (var (seed, err) in ReachErrors.OrderBy(kv => kv.Key)) sb.AppendLine($"  seed {seed}: {err}");
        foreach (var f in failures.Where(f => f.StartsWith("("))) sb.AppendLine($"  {f}");
        return sb.ToString();
    }

    private static string Median(IEnumerable<double> xs)
    {
        var a = xs.OrderBy(x => x).ToList();
        if (a.Count == 0) return "-";
        double m = a.Count % 2 == 1 ? a[a.Count / 2] : (a[a.Count / 2 - 1] + a[a.Count / 2]) / 2;
        return m.ToString("0.#");
    }

    private static string Quantile(List<int> xs, double q)
    {
        var a = xs.OrderBy(x => x).ToList();
        return a.Count == 0 ? "-" : a[(int)Math.Min(a.Count - 1, Math.Floor(q * a.Count))].ToString();
    }

    private static double Drift(List<int> a, List<int> b)
    {
        if (a.Count == 0 || b.Count == 0) return 0;
        var keys = a.Concat(b).Distinct();
        return 0.5 * keys.Sum(k => Math.Abs((double)a.Count(x => x == k) / a.Count - (double)b.Count(x => x == k) / b.Count));
    }
}
