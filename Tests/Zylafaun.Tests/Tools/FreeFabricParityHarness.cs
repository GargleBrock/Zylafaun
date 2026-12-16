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

namespace Zylafaun.Tests;

/// <summary>
/// <para>Free-fabric Phase 1 parity (plan §6, rulings C34/C37): for every
/// phrase of a commissioned chant, the same single-phrase problem is solved
/// twice — once CHANT-CLOCKED (the phrase's own given notes, sounding) and
/// once FREE-FABRIC (the FormPlan mirror of the phrase, emitted as the
/// silent scaffold) — and the solve rates, step counts, wall times, and
/// planned closing tones are compared. Single phrase against single phrase,
/// both rebased to the origin, so the one variable is the given voice's
/// nature. Cadence and imitation plans are planned per arm from that arm's
/// own given notes (the fabric arm from the scaffold — the destination
/// shape); the vocabulary likewise.</para>
///
/// <para><b>Gated:</b> no-ops unless the <c>ZYLAFAUN_FREE_FABRIC_PARITY</c>
/// environment variable is set (any value). Chant seeds 1–7, engine seeds
/// 12345/2002/777 — the standing gate methodology's frame. Needs the real
/// melody-asset store (the commissioner's template), so it runs on the
/// user's machine only. The report is written to
/// <c>%TEMP%\FreeFabricParity.txt</c> and echoed to the console.</para>
/// </summary>
public class FreeFabricParityHarness
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private sealed record ArmOutcome(bool Solved, long Steps, long Ms, int? ClosingTone);

    [Fact]
    public void MeasureParity()
    {
        if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable("ZYLAFAUN_FREE_FABRIC_PARITY")))
            return; // normal suite run — inert

        long[] chantSeeds = { 1, 2, 3, 4, 5, 6, 7 };
        long[] engineSeeds = { 12345, 2002, 777 };
        var report = new StringBuilder();
        void Line(string s) { report.AppendLine(s); Console.WriteLine(s); }

        var commissioner = new GregorianCantusFirmusCommissioner();
        var fallbackMode = new ModeContext(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

        int chantSolved = 0, fabricSolved = 0, pairs = 0, closeAgree = 0, unmirrorable = 0;
        long chantSteps = 0, fabricSteps = 0, chantMs = 0, fabricMs = 0;

        Line($"Free-fabric Phase 1 parity — {DateTime.Now:yyyy-MM-dd HH:mm}");
        Line($"{"chant",5} {"phr",3} {"eng seed",8}  {"chant-clocked",-22} {"free-fabric",-22} closes");

        foreach (long chantSeed in chantSeeds)
        {
            var asset = commissioner.Commission(
                fallbackMode, ContrapuntalCapabilities.ModalTwoVoice, chantSeed);
            if (asset is null)
            {
                Line($"{chantSeed,5}  — no CF commissioned (no store template?) — skipped");
                continue;
            }
            var normalized = CantusFirmusSemibreveNormalizer.Normalize(asset);
            var cfEvents = MultiVoiceComposer.ReadCfEvents(normalized);
            var mode = CounterpointAssetAdapter.ReadModeContext(normalized, fallbackMode);
            var phrases = PhraseSpanExtractor.Extract(normalized)
                .Select(l => (l.Span.Start, l.Span.End)).ToList();
            var vocabulary = FigureVocabularyPlanner.Plan(
                cfEvents, phrases, mode,
                FigureVocabularyOptions.PracticeDefault, chantSeed);

            for (int p = 0; p < phrases.Count; p++)
            {
                var plan = ChantPhraseMirror.MirrorPhrase(cfEvents, phrases, p, vocabulary);
                if (plan is null) { unmirrorable++; continue; }

                IReadOnlyList<VoiceEvent> scaffold;
                IReadOnlyList<(ulong Start, ulong End)> scaffoldSpans;
                try
                {
                    (scaffold, scaffoldSpans) = FormPlanScaffoldEmitter.Emit(plan, mode);
                }
                catch (ArgumentException)
                {
                    unmirrorable++; // the point cannot hold soggetto + close
                    continue;
                }

                // The chant arm: the phrase's own events, rebased to the origin.
                long shift = (long)phrases[p].Start;
                var chantArm = cfEvents
                    .Where(e => e.StartChronons >= (long)phrases[p].Start
                             && e.StartChronons < (long)phrases[p].End)
                    .Select(e => new VoiceEvent(
                        e.StartChronons - shift, e.LengthChronons, e.Pitch))
                    .ToList();
                var chantSpans = new List<(ulong, ulong)>
                    { (0UL, phrases[p].End - phrases[p].Start) };

                // Identical windows for both arms, from the CHANT phrase's ambitus.
                int hi = chantArm.Max(e => e.Pitch), lo = chantArm.Min(e => e.Pitch);
                var slots = new List<FreeVoiceSlotSpec>
                {
                    new("Free voice 1 (above)", Above: true, StackIndex: 1,
                        new Ambitus(hi + 5 - 7, hi + 5 + 7),
                        SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
                    new("Free voice 1 (below)", Above: false, StackIndex: 1,
                        new Ambitus(lo - 5 - 7, lo - 5 + 7),
                        SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
                };

                foreach (long engineSeed in engineSeeds)
                {
                    var chantOut = SolveArm(chantArm, chantSpans, sounding: true,
                        slots, mode, engineSeed);
                    var fabricOut = SolveArm(scaffold, scaffoldSpans, sounding: false,
                        slots, mode, engineSeed);

                    pairs++;
                    if (chantOut.Solved) { chantSolved++; chantSteps += chantOut.Steps; chantMs += chantOut.Ms; }
                    if (fabricOut.Solved) { fabricSolved++; fabricSteps += fabricOut.Steps; fabricMs += fabricOut.Ms; }
                    bool agree = chantOut.ClosingTone.HasValue
                        && chantOut.ClosingTone == fabricOut.ClosingTone;
                    if (agree) closeAgree++;

                    Line($"{chantSeed,5} {p,3} {engineSeed,8}  "
                        + $"{Describe(chantOut),-22} {Describe(fabricOut),-22} "
                        + $"{chantOut.ClosingTone?.ToString() ?? "—"}/{fabricOut.ClosingTone?.ToString() ?? "—"}"
                        + (agree ? "" : "  ≠"));
                }
            }
        }

        Line("");
        Line($"Pairs: {pairs} (phrases skipped as unmirrorable: {unmirrorable})");
        Line($"Chant-clocked: {chantSolved}/{pairs} solved"
            + (chantSolved > 0 ? $", mean {chantSteps / chantSolved:N0} steps, {chantMs / chantSolved} ms" : ""));
        Line($"Free-fabric:   {fabricSolved}/{pairs} solved"
            + (fabricSolved > 0 ? $", mean {fabricSteps / fabricSolved:N0} steps, {fabricMs / fabricSolved} ms" : ""));
        Line($"Planned closing tones agree: {closeAgree}/{pairs}");

        File.WriteAllText(
            Path.Combine(Path.GetTempPath(), "FreeFabricParity.txt"), report.ToString());
    }

    private static ArmOutcome SolveArm(
        IReadOnlyList<VoiceEvent> given,
        IReadOnlyList<(ulong Start, ulong End)> spans,
        bool sounding,
        IReadOnlyList<FreeVoiceSlotSpec> slots,
        ModeContext mode,
        long seed)
    {
        var cadences = CadencePlanner.Plan(given, spans, slots, mode,
            CadencePlannerOptions.PracticeDefault, seed, cantusSounds: sounding);
        var imitation = ImitationPlanner.Plan(given, spans, slots, mode,
            ImitationPlannerOptions.PracticeDefault, seed, cantusSounds: sounding);
        var vocabulary = FigureVocabularyPlanner.Plan(given, spans, mode,
            FigureVocabularyOptions.PracticeDefault, seed);

        var engine = new JointVoiceSearchEngine(
            new SonorityTensionOracle(mode).CreatePolicy());
        var watch = Stopwatch.StartNew();
        var outcome = engine.Solve(new JointVoiceSearchRequest(
            new List<FixedVoiceSpec>
                { new("Cantus", given, JudgePairwise: true, Sounding: sounding) },
            slots, spans, mode, RuleWeights.None,
            seed,
            CadencePlans: cadences,
            ImitationPlans: imitation,
            FigureVocabulary: vocabulary));
        watch.Stop();

        int? close = cadences.Count > 0 ? cadences[0].ClosingTone : null;
        return outcome is JointVoiceSearchSuccess ok
            ? new ArmOutcome(true, ok.Diagnostics.StepsUsed, watch.ElapsedMilliseconds, close)
            : new ArmOutcome(false,
                ((JointVoiceSearchDeadEnd)outcome).Diagnostics.StepsUsed,
                watch.ElapsedMilliseconds, close);
    }

    private static string Describe(ArmOutcome o)
        => o.Solved ? $"solved {o.Steps:N0} st {o.Ms} ms" : $"DEAD {o.Steps:N0} st {o.Ms} ms";
}
