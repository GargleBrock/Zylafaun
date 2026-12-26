using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.Form;
using Zylafaun.Services.Generators.Counterpoint.Imitation;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Tests;

/// <summary>
/// <para>Free-fabric Phase 2 gate (plan §6, rulings C34/C37/C39): the
/// multi-point form solved end to end. Per commissioned chant and engine
/// seed, a seven-point form (the census median) is drawn from the corpus
/// tables, emitted as the silent scaffold, planned by the standard planners
/// in the composer's own sequence (cadences → imitation → seams → evasions →
/// seams re-planned), and solved. Measured: solve rates, steps, wall times,
/// and the corpus-fit of what was drawn — length quantiles against §2.9
/// (p10 1 / median 4 / p90 12 semibreves), soggetto-repeat rate against the
/// §9.1 census (10.9%), cadence-degree mix against §2.8.</para>
///
/// <para><b>Gated:</b> no-ops unless the <c>ZYLAFAUN_FREE_FABRIC_FORM</c>
/// environment variable is set (any value). Needs the real melody-asset
/// store (the commissioner's template). The report is written to
/// <c>%TEMP%\FreeFabricForm.txt</c> and echoed to the console.</para>
/// </summary>
public class FreeFabricFormHarness
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    [Fact]
    public void MeasureMultiPointForm()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("ZYLAFAUN_FREE_FABRIC_FORM")))
            return; // normal suite run — inert

        const int PointCount = 7; // §9.1: median points per movement
        long[] chantSeeds = { 1, 2, 3, 4, 5, 6, 7 };
        long[] engineSeeds = { 12345, 2002, 777 };
        var report = new StringBuilder();
        void Line(string s) { report.AppendLine(s); Console.WriteLine(s); }

        var commissioner = new GregorianCantusFirmusCommissioner();
        var fallbackMode = new ModeContext(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);
        long w = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);

        int runs = 0, solved = 0;
        long stepsSolved = 0, msSolved = 0, msAll = 0;
        var deadCauses = new Dictionary<string, int>();
        var drawnLengths = new List<int>();
        int repeatPoints = 0, totalPoints = 0;
        var degreeMix = new Dictionary<string, int>
            { ["final"] = 0, ["5th"] = 0, ["4th"] = 0, ["other"] = 0 };
        int seamEvasions = 0, seamBridges = 0, seamRests = 0, boundaries = 0;
        // Ruling C46's own gate: how much of a solved piece has no new note in
        // ANY voice (the joint freeze his 2026-08-13 report named), and how many
        // of the inter-point breaths carry sound across the boundary.
        long frozenChronons = 0, solvedChronons = 0;
        int breathsSounded = 0, breathsMeasured = 0;

        Line($"Free-fabric Phase 2 — {PointCount}-point forms, {DateTime.Now:yyyy-MM-dd HH:mm}");
        Line($"{"chant",5} {"eng seed",8} {"points",6}  outcome");

        foreach (long chantSeed in chantSeeds)
        {
            var asset = commissioner.Commission(
                fallbackMode, ContrapuntalCapabilities.ModalTwoVoice, chantSeed);
            if (asset is null)
            {
                Line($"{chantSeed,5}  — no CF commissioned — skipped");
                continue;
            }
            var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);
            var cfEvents = MultiVoiceComposer.ReadCfEvents(normalized);
            var mode = CounterpointAssetAdapter.ReadModeContext(normalized, fallbackMode);
            var chantPhrases = PhraseSpanExtractor.Extract(normalized)
                .Select(l => (l.Span.Start, l.Span.End)).ToList();
            var chantVocab = FigureVocabularyPlanner.Plan(
                cfEvents, chantPhrases, mode,
                FigureVocabularyOptions.PracticeDefault, chantSeed);

            foreach (long engineSeed in engineSeeds)
            {
                // The plan draw mixes BOTH seeds — seeding it from the engine
                // seed alone made every chant draw the same three forms, and
                // the corpus-fit statistics collapsed to three samples.
                long planSeed = unchecked(chantSeed * 1_000_003 + engineSeed);
                var plan = FormPlanner.Plan(PointCount, cfEvents, chantVocab, mode,
                    FormPlannerOptions.PracticeDefault, planSeed);
                if (plan is null)
                {
                    Line($"{chantSeed,5} {engineSeed,8}      —  no soggetto in the vocabulary — skipped");
                    continue;
                }
                var (scaffold, spans) = FormPlanScaffoldEmitter.Emit(plan, mode);

                // What was drawn, for the corpus-fit half of the gate.
                var seen = new HashSet<int>();
                foreach (var pt in plan.Points)
                {
                    totalPoints++;
                    drawnLengths.Add((int)(pt.LengthChronons / w));
                    if (!seen.Add(pt.Soggetto.Phrase)) repeatPoints++;
                    int off = ((pt.CadenceTone - mode.Finalis) % 12 + 12) % 12;
                    degreeMix[off switch { 0 => "final", 7 => "5th", 5 => "4th", _ => "other" }]++;
                }

                int hi = scaffold.Max(e => e.Pitch), lo = scaffold.Min(e => e.Pitch);
                var slots = new List<FreeVoiceSlotSpec>
                {
                    new("Free voice 1 (above)", Above: true, StackIndex: 1,
                        new Ambitus(hi + 5 - 7, hi + 5 + 7),
                        SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
                    new("Free voice 1 (below)", Above: false, StackIndex: 1,
                        new Ambitus(lo - 5 - 7, lo - 5 + 7),
                        SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
                };

                // The composer's own planning sequence.
                var cadences = CadencePlanner.Plan(scaffold, spans, slots, mode,
                    CadencePlannerOptions.PracticeDefault, engineSeed, cantusSounds: false);
                var imitation = ImitationPlanner.Plan(scaffold, spans, slots, mode,
                    ImitationPlannerOptions.PracticeDefault, engineSeed, cantusSounds: false);
                var seams = SeamPlanner.Plan(scaffold, spans, slots, cadences, imitation,
                    SeamPlannerOptions.PracticeDefault, engineSeed);
                if (seams is { Count: > 0 } && cadences is not null)
                {
                    cadences = CadencePlanner.ApplyEvasions(cadences, seams, mode);
                    seams = SeamPlanner.Plan(scaffold, spans, slots, cadences, imitation,
                        SeamPlannerOptions.PracticeDefault, engineSeed);
                }
                foreach (var seam in seams)
                {
                    boundaries++;
                    if (seam.Evasion is not null) seamEvasions++;
                    seamBridges += seam.Bridges.Count;
                    seamRests += seam.RestingSlots.Count;
                }

                var engine = new JointVoiceSearchEngine(
                    new SonorityTensionOracle(mode).CreatePolicy());
                var watch = Stopwatch.StartNew();
                var outcome = engine.Solve(new JointVoiceSearchRequest(
                    new List<FixedVoiceSpec>
                        { new("Cantus", scaffold, JudgePairwise: true, Sounding: false) },
                    slots, spans, mode, RuleWeights.None,
                    engineSeed,
                    CadencePlans: cadences,
                    ImitationPlans: imitation,
                    FigureVocabulary: FormPlanner.BuildPointVocabulary(plan, chantVocab),
                    SeamPlans: seams));
                watch.Stop();

                runs++; msAll += watch.ElapsedMilliseconds;
                if (outcome is JointVoiceSearchSuccess ok)
                {
                    solved++; stepsSolved += ok.Diagnostics.StepsUsed;
                    msSolved += watch.ElapsedMilliseconds;

                    // ── The C46 texture gate ──
                    var notes = ok.Voices.SelectMany(v => v.Events).ToList();
                    if (notes.Count > 0)
                    {
                        long pieceEnd = notes.Max(e => e.StartChronons + e.LengthChronons);
                        long unit = w / 8;
                        var onset = new bool[(int)(pieceEnd / unit) + 1];
                        foreach (var e in notes)
                        {
                            int k = (int)(e.StartChronons / unit);
                            if (k >= 0 && k < onset.Length) onset[k] = true;
                        }
                        // Maximal runs of a semibreve or more with no onset at all.
                        for (int k = 0; k < onset.Length; )
                        {
                            if (onset[k]) { k++; continue; }
                            int j = k; while (j < onset.Length && !onset[j]) j++;
                            long len = (long)(j - k) * unit;
                            if (len >= w) frozenChronons += len;
                            k = j;
                        }
                        solvedChronons += pieceEnd;

                        // Does anything sound INSIDE each boundary breath?
                        for (int b = 0; b + 1 < spans.Count; b++)
                        {
                            long gapEnd = (long)spans[b].End;
                            long gapStart = gapEnd - w;
                            breathsMeasured++;
                            if (notes.Any(e => e.StartChronons < gapEnd
                                            && e.StartChronons + e.LengthChronons > gapStart))
                                breathsSounded++;
                        }
                    }
                    Line($"{chantSeed,5} {engineSeed,8} {plan.Points.Count,6}  "
                        + $"solved {ok.Diagnostics.StepsUsed:N0} st {watch.ElapsedMilliseconds} ms "
                        + $"({plan.TotalChronons / w} semibreves)");
                }
                else
                {
                    var dead = (JointVoiceSearchDeadEnd)outcome;
                    string cause = dead.Cause.ToString();
                    deadCauses[cause] = deadCauses.TryGetValue(cause, out int c) ? c + 1 : 1;
                    Line($"{chantSeed,5} {engineSeed,8} {plan.Points.Count,6}  "
                        + $"DEAD {cause} at phrase {dead.PhraseIndex + 1} "
                        + $"({dead.Diagnostics.StepsUsed:N0} st, {watch.ElapsedMilliseconds} ms)");
                }
            }
        }

        var sorted = drawnLengths.OrderBy(x => x).ToList();
        Line("");
        Line($"Solved: {solved}/{runs}"
            + (solved > 0 ? $", mean {stepsSolved / solved:N0} steps, {msSolved / solved} ms" : "")
            + $"; total wall {msAll} ms");
        if (deadCauses.Count > 0)
            Line("Dead-end causes: " + string.Join(", ",
                deadCauses.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")));
        if (solvedChronons > 0)
            Line($"C46 texture: {100.0 * frozenChronons / solvedChronons:F1}% of solved score has "
                + $"no new note in any voice for a semibreve or more; "
                + $"{breathsSounded}/{breathsMeasured} inter-point breaths carry sound across them");
        if (sorted.Count > 0)
            Line($"Drawn point lengths (semibreves): p10 {sorted[(int)(sorted.Count * 0.1)]}, "
                + $"median {sorted[sorted.Count / 2]}, p90 {sorted[(int)(sorted.Count * 0.9)]} "
                + $"(corpus: 1 / 4 / 12; floor truncation raises the low end)");
        if (totalPoints > 0)
        {
            Line($"Soggetto repeats: {repeatPoints}/{totalPoints} "
                + $"({100.0 * repeatPoints / totalPoints:F1}%; census 10.9%)");
            Line($"Cadence degrees: final {100.0 * degreeMix["final"] / totalPoints:F1}% / "
                + $"5th {100.0 * degreeMix["5th"] / totalPoints:F1}% / "
                + $"4th {100.0 * degreeMix["4th"] / totalPoints:F1}% / "
                + $"other {100.0 * degreeMix["other"] / totalPoints:F1}% "
                + $"(corpus 44/21/15/20)");
        }
        if (boundaries > 0)
            Line($"Seams: {boundaries} boundaries, {seamBridges} bridges, "
                + $"{seamRests} planned rests, {seamEvasions} evasions");

        File.WriteAllText(
            Path.Combine(Path.GetTempPath(), "FreeFabricForm.txt"), report.ToString());
    }
}
