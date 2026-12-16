using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Form;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// The seed-2002 close-plan probe (his order 2026-09-03: "do the measurement
// first and get back to me").
//
// The observed failure: seed 2002 under Chant paraphrase (the run he made with
// 'Free invention' selected, which deployment ignores — LOOSE_ENDS 0el) dead-
// ends at Cantus voice note 1 with VisitCapExhausted after every relief, the
// refusal census dominated by mode-ban (52%). The drawn form plan commanded
// phrase closes at 65, 67, 62, 62, 60, 59, 62 — against the mode-2 final D(62)
// that is F, G, D, D, C, B — where the session's SUCCESSFUL free-fabric run
// had drawn closes on D, F and A only.
//
// THE HYPOTHESIS UNDER TEST: at least one of the unusual drawn closes (G, C,
// B) commands a cadence the mode's apparatus cannot realize, and that is what
// kills the whole search.
//
// THE MEASUREMENT: the identical deploy re-run headlessly, with the
// FormPlanner.ProbePlanFilter hook rewriting chosen closes to the final (62)
// — one suspect at a time, then all three — and nothing else changed. If one
// substitution alone rescues the solve, that close is the killer; if only the
// full substitution rescues it, the plan is jointly over-constrained; if none
// rescues it, the hypothesis is dead and the cause lies elsewhere.
//
// Run BY HAND with:
//   dotnet test --filter "FullyQualifiedName~Seed2002ClosePlanProbe"
// with SEED2002_PROBE_OUT set to the report file path. The fact self-skips
// without that variable so the ordinary suite never pays for these deploys.
// ─────────────────────────────────────────────────────────────────────────────
public class Seed2002ClosePlanProbe
{
    private const long Seed = 2002;

    [Fact]
    public void MeasureCloseSubstitutions()
    {
        string? outPath = Environment.GetEnvironmentVariable("SEED2002_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return; // by-hand probe: suite self-skip

        var sb = new StringBuilder();
        void L(string s = "") { sb.AppendLine(s); }

        L("# Seed-2002 close-plan probe");
        L($"Run {DateTime.Now:yyyy-MM-dd HH:mm}. Deploy: Chant paraphrase (settings defaults:");
        L($"form points {CounterpointPlanSettings.Current.FormPointCount}, " +
          $"subject source {CounterpointPlanSettings.Current.SubjectSource}), " +
          "texture cf-free-above-below 1+1, corpus CF commissioner, seed 2002.");
        L();

        // The variants: which drawn point indices (0-based) get their close
        // rewritten to the final. Named for the report.
        var variants = new (string Name, int[] Points)[]
        {
            ("V0 baseline (as drawn)", Array.Empty<int>()),
            ("V1 point 2 close 67(G) -> 62", new[] { 1 }),
            ("V2 point 5 close 60(C) -> 62", new[] { 4 }),
            ("V3 point 6 close 59(B) -> 62", new[] { 5 }),
            ("V4 all three -> 62", new[] { 1, 4, 5 }),
        };

        // Two voice complements: the 1+1 the probe first ran, and the 1 above +
        // 2 below the session's earlier successful deploy used — the studio's
        // 2002 run most plausibly carried the same counts, and two below-voices
        // against the paraphrase register is a documented crowding failure mode.
        foreach (var (above, below) in new[] { (1, 1), (1, 2) })
        foreach (var (name, pts) in variants)
        {
            List<int>? drawnCloses = null;
            List<int>? usedCloses = null;
            FormPlanner.ProbePlanFilter = plan =>
            {
                drawnCloses = plan.Points.Select(p => p.CadenceTone).ToList();
                var pointsOut = plan.Points.ToList();
                foreach (int i in pts)
                    if (i < pointsOut.Count)
                        pointsOut[i] = pointsOut[i] with { CadenceTone = 62 };
                var outPlan = new FormPlan(pointsOut);
                usedCloses = outPlan.Points.Select(p => p.CadenceTone).ToList();
                return outPlan;
            };
            try
            {
                var unit = new TextureUnitEntry("cf-free-above-below", 1.0,
                    FreeVoicesAbove: above, FreeVoicesBelow: below);
                // The studio audit's configuration, per the session trace: florid
                // StyleApproximation under the Classical-polyphony preset, judge
                // treatment-grammar. CreateNew alone leaves RealizationManner null
                // (the pre-C10 realization), which never reaches the form planner.
                var agent = CounterpointStyleAgentDefinition.CreateNew(
                    "seed-2002 probe", new List<TextureUnitEntry> { unit }) with
                {
                    RealizationManner = "StyleApproximation",
                    DissonanceMethodId = GrammarParser.Id,
                    StyleLabel = "Late Renaissance polyphony",
                    StyleYear = 1570,
                    UsesStylePresets = true,
                };
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var result = CounterpointAgentDeployment.Deploy(
                    new InMemoryBlackboard(), agent, Seed,
                    suppliedCantusFirmus: null,
                    new GregorianCantusFirmusCommissioner(),
                    captureAnnotations: false);
                sw.Stop();
                L($"## {above} above + {below} below — {name}");
                L($"- drawn closes: {(drawnCloses is null ? "(planner never ran)" : string.Join(",", drawnCloses))}");
                L($"- used closes:  {(usedCloses is null ? "(planner never ran)" : string.Join(",", usedCloses))}");
                L($"- outcome: {(result.Success ? "SOLVED" : "FAILED")} in {sw.Elapsed.TotalSeconds:0.0}s");
                if (!result.Success) L($"- message: {result.Message}");
                if (result.Success && result.Piece is not null)
                    L($"- piece: {result.Piece.Voices.Count} voice(s), " +
                      $"{result.Piece.Voices.Sum(v => v.Events.Count)} events");
                L();
            }
            finally
            {
                FormPlanner.ProbePlanFilter = null;
            }
        }

        File.WriteAllText(outPath, sb.ToString());
    }
}
