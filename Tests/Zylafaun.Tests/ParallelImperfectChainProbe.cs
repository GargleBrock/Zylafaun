using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

// ─────────────────────────────────────────────────────────────────────────────
// The parallel-imperfect chain probe (his order 2026-10-26: count the chains
// the generator writes in the Palestrina style and compare them with the
// corpus; then find out why it writes so few parallel thirds).
//
// THE CORPUS FIGURE: 19,792 chains of two or more parallel thirds or sixths
// in 427,025 both-moved motions — 89.6% of length 2–4, 10.4% longer, the
// longest 22 (PALESTRINA_CORPUS_HEURISTICS.md §8.2; the audit script
// Tools/PalestrinaCorpus/IndependentAudit/round2/texture-voices-imitation/
// v04_motion.pl, reading "generic, same_kind_only", gap 0).
//
// THE MEASUREMENT: the Late Renaissance polyphony preset (Baseline R, which does not
// name limit-parallel-imperfects, so those chains go uncharged) deployed
// headlessly over a run of seeds at the four-voice standard, and every voice
// pair of each solved piece counted by the audit script's rule, ported line
// for line: a transition is a tick where at least one voice of the pair
// attacks while both sound immediately before (no rest between) and both
// sound after; a re-struck dyad is skipped; both voices moving the same way
// from any third to any third (or sixth to sixth) is a parallel motion; a
// chain is consecutive parallel motions of one kind, broken by any other
// motion; its length is the number of parallel motions in it.
//
// The second report section breaks the similar motion down the way the
// script's "generic" reading does (parallel 3rds, 6ths, 4ths, 5ths, 8ves,
// unisons, similar non-parallel) and lists what interval the generator moves
// FROM and TO when it moves both voices the same way without staying in one
// family — the "what instead" of the missing parallel thirds.
//
// Run BY HAND with:
//   dotnet test --filter "FullyQualifiedName~ParallelImperfectChainProbe"
// with CHAIN_PROBE_OUT set to the report file path (and CHAIN_PROBE_SEEDS to
// the seed count, default 20; CHAIN_PROBE_THREADS to the number of pieces
// composed at once, default one per core). The fact self-skips
// without CHAIN_PROBE_OUT so the ordinary suite never pays for these deploys.
// ─────────────────────────────────────────────────────────────────────────────
public class ParallelImperfectChainProbe
{
    // The corpus's figures (out_v04.txt, gap 0, generic reading), for the
    // comparison lines.
    private const int CorpusTransitions = 1_162_961;
    private const int CorpusOblique = 735_936;
    private const int CorpusBothMoved = 427_025;
    private const int CorpusContrary = 241_310;
    private const int CorpusParallelThirds = 81_224;
    private const int CorpusParallelSixths = 20_767;
    private const int CorpusParallelFourths = 9_906;
    private const int CorpusParallelFifths = 76;
    private const int CorpusParallelOctaves = 76;
    private const int CorpusUnison = 110;
    private const int CorpusSimilarNonParallel = 73_556;
    private static readonly SortedDictionary<int, int> CorpusChains = new()
    {
        [2] = 11_932, [3] = 3_670, [4] = 2_125, [5] = 924, [6] = 498, [7] = 321,
        [8] = 152, [9] = 90, [10] = 30, [11] = 21, [12] = 15, [13] = 9, [16] = 2,
        [17] = 1, [21] = 1, [22] = 1,
    };

    private sealed record Chain(long Seed, string Pair, char Kind, int Length, long StartChronons);

    private sealed class Tally
    {
        public int Transitions, Restruck, Oblique, BothMoved, Contrary;
        public int ParallelThirds, ParallelSixths, ParallelFourths, ParallelFifths, ParallelOctaves, Unison, SimilarNonParallel;
        public int ParallelImperfectBothStep;     // both voices move by step (2 semitones or less)
        public int SimilarBothStep;               // any similar motion with both voices stepping
        public int SimilarBothStepParallelImperfect;
        public readonly Dictionary<string, int> NonParallelPairs = new(StringComparer.Ordinal); // "3→5" etc.
        public readonly Dictionary<string, (int BothMoved, int Similar, int ParallelImperfect)> ByPairKind = new(StringComparer.Ordinal);
        public readonly List<Chain> Chains = new();
        // Each voice kind's melodic intervals inside a contiguous line (no rest
        // between the two notes): repeat, step, 3rd, 4th, 5th, 6th, 8ve, other.
        public readonly Dictionary<string, int[]> Melodic = new(StringComparer.Ordinal);
        // Every parallel fifth, octave and unison-to-unison, with whether the
        // arrival tick is the first attack of some voice's phrase.
        // Pinned: how many of the two arrival notes were single-candidate
        // decisions (planned tones) — 0, 1 or 2; -1 when no trace was taken.
        public readonly List<(long Seed, string Pair, string PairKind, string Kind, long T, bool AtPhraseStart, int Pinned)> PerfectParallels = new();
        // The step-alternative analysis (CHAIN_PROBE_TRACE): for each final
        // note reached from its own contiguous previous note, whether it is a
        // step, and when it is not, what became of each diatonic step pitch at
        // that decision — refused (by which gate), ranked BELOW the chosen
        // pitch (priced out), ranked ABOVE it (tried and lost later), or
        // absent from both lists.
        public int TracedNotes, TracedSteps, TracedRepeats, TracedLeaps, TracedSoleCandidate;
        // The same three classes split by whether the decision had one
        // candidate only (a planned tone) or several (the search's choice).
        public int SoleSteps, SoleRepeats, SoleLeaps, FreeSteps, FreeRepeats, FreeLeaps;
        public readonly Dictionary<string, int> StepFate = new(StringComparer.Ordinal);

        public void AddFate(string fate) => StepFate[fate] = StepFate.GetValueOrDefault(fate) + 1;

        // The priced-out steps, broken down (CHAIN_PROBE_TRACE, through the
        // engine's candidate-scoring hook): for each step pitch ranked below
        // the chosen pitch, how much MORE each charge cost the step than the
        // chosen pitch, summed; and how often each charge was the largest
        // single excess.
        public int LostStepsCompared;
        public readonly Dictionary<string, double> LostStepExcess = new(StringComparer.Ordinal);
        public readonly Dictionary<string, int> LostStepLargest = new(StringComparer.Ordinal);
        public readonly List<double> LostStepGap = new();

        // Stage 1a: notes reached from the voice's own previous note without a
        // rest, by metric class (strong minim = a given note's start, weak
        // minim = its middle, else off the tactus), by entry (step, leap,
        // repeat), and how many are dissonant at their attack by the corpus's
        // §4 definition. Keys "class|n", "class|entry", "class|entry|judged",
        // "class|entry|diss" — the same keys the corpus script prints.
        public readonly Dictionary<string, int> Metric = new(StringComparer.Ordinal);
        public void AddMetric(string key, int by = 1) => Metric[key] = Metric.GetValueOrDefault(key) + by;

        // The search's own choices by how many other voices the chosen pitch
        // was judged against (0 = nothing else sounding, so no pair-scored
        // rule — the melodic ones included — charged anything). Keys
        // "pairs=N|step" etc.
        public readonly Dictionary<string, int> ByJudgedPairs = new(StringComparer.Ordinal);
        // C94 pair diagnosis: counts ("n", "partner placed", ...) and, per charge name,
        // the amount the best interval-candidate pays beyond the chosen pitch.
        public readonly Dictionary<string, double> PairDiag = new(StringComparer.Ordinal);

        public void Merge(Tally o)
        {
            Transitions += o.Transitions; Restruck += o.Restruck; Oblique += o.Oblique;
            BothMoved += o.BothMoved; Contrary += o.Contrary;
            ParallelThirds += o.ParallelThirds; ParallelSixths += o.ParallelSixths;
            ParallelFourths += o.ParallelFourths; ParallelFifths += o.ParallelFifths;
            ParallelOctaves += o.ParallelOctaves; Unison += o.Unison; SimilarNonParallel += o.SimilarNonParallel;
            ParallelImperfectBothStep += o.ParallelImperfectBothStep;
            SimilarBothStep += o.SimilarBothStep; SimilarBothStepParallelImperfect += o.SimilarBothStepParallelImperfect;
            foreach (var (k, v) in o.NonParallelPairs) NonParallelPairs[k] = NonParallelPairs.GetValueOrDefault(k) + v;
            foreach (var (k, v) in o.ByPairKind)
            {
                var have = ByPairKind.GetValueOrDefault(k);
                ByPairKind[k] = (have.BothMoved + v.BothMoved, have.Similar + v.Similar, have.ParallelImperfect + v.ParallelImperfect);
            }
            Chains.AddRange(o.Chains);
            foreach (var (k, bins) in o.Melodic)
            {
                if (!Melodic.TryGetValue(k, out var mine)) Melodic[k] = mine = new int[bins.Length];
                for (int i = 0; i < bins.Length; i++) mine[i] += bins[i];
            }
            PerfectParallels.AddRange(o.PerfectParallels);
            TracedNotes += o.TracedNotes; TracedSteps += o.TracedSteps; TracedRepeats += o.TracedRepeats;
            TracedLeaps += o.TracedLeaps; TracedSoleCandidate += o.TracedSoleCandidate;
            SoleSteps += o.SoleSteps; SoleRepeats += o.SoleRepeats; SoleLeaps += o.SoleLeaps;
            FreeSteps += o.FreeSteps; FreeRepeats += o.FreeRepeats; FreeLeaps += o.FreeLeaps;
            foreach (var (k, v) in o.StepFate) StepFate[k] = StepFate.GetValueOrDefault(k) + v;
            LostStepsCompared += o.LostStepsCompared;
            foreach (var (k, v) in o.LostStepExcess) LostStepExcess[k] = LostStepExcess.GetValueOrDefault(k) + v;
            foreach (var (k, v) in o.LostStepLargest) LostStepLargest[k] = LostStepLargest.GetValueOrDefault(k) + v;
            LostStepGap.AddRange(o.LostStepGap);
            foreach (var (k, v) in o.Metric) Metric[k] = Metric.GetValueOrDefault(k) + v;
            foreach (var (k, v) in o.ByJudgedPairs) ByJudgedPairs[k] = ByJudgedPairs.GetValueOrDefault(k) + v;
            foreach (var (k, v) in o.PairDiag) PairDiag[k] = PairDiag.GetValueOrDefault(k) + v;
        }
    }

    [Fact]
    public void MeasureChains()
    {
        string? outPath = Environment.GetEnvironmentVariable("CHAIN_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return; // by-hand probe: suite self-skip
        int seedCount = int.TryParse(Environment.GetEnvironmentVariable("CHAIN_PROBE_SEEDS"), out int n) && n > 0 ? n : 20;

        // CHAIN_PROBE_WEIGHTS: "rule-key=value;rule-key=value" — deviations
        // from the preset bag, the way a saved agent carries them (ablation
        // runs). CHAIN_PROBE_TRACE: any value turns on the step-alternative
        // analysis (records each seed's search). CHAIN_PROBE_DUMP: a seed
        // whose four voices are written to <report>.seed<N>.txt.
        var deviations = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var part in (Environment.GetEnvironmentVariable("CHAIN_PROBE_WEIGHTS") ?? "")
                     .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var kv = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (kv.Length == 2 && double.TryParse(kv[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out double w))
                deviations[kv[0]] = w;
        }
        bool traceOn = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CHAIN_PROBE_TRACE"));
        // CHAIN_PROBE_NO_FIGURE_PRICING: any value turns the C32 pitch
        // statement discount off for this run (the engine's probe hook).
        bool noFigurePricing = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CHAIN_PROBE_NO_FIGURE_PRICING"));
        JointVoiceSearchEngine.ProbeDisableFigureStatementPricing = noFigurePricing;
        // CHAIN_PROBE_PHASES: "outer-together" (the outer pair interleaved from
        // the first attempt), "all-together" (every free voice in one phase)
        // or "soprano-then-rest" (the soprano complete, then every other free
        // voice in one phase); absent = the production order.
        // CHAIN_PROBE_DESIGN: strength of the probe-drawn voice designs (C94);
        // CHAIN_PROBE_PAIRSHARE: share of an inner voice's phrases carrying a
        // paired-motion goal (default 0.5). Absent = no designs.
        JointVoiceSearchEngine.ProbeDesignStrength = double.TryParse(
            Environment.GetEnvironmentVariable("CHAIN_PROBE_DESIGN"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
            out double designStrength) ? designStrength : 0;
        JointVoiceSearchEngine.ProbePairShare = double.TryParse(
            Environment.GetEnvironmentVariable("CHAIN_PROBE_PAIRSHARE"),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture,
            out double pairShare) ? pairShare : 0.5;
        // CHAIN_PROBE_PAIRINTERVAL: third (default) / sixth / any.
        JointVoiceSearchEngine.ProbePairInterval =
            (Environment.GetEnvironmentVariable("CHAIN_PROBE_PAIRINTERVAL") ?? "") switch
            {
                "sixth" => Zylafaun.Services.Generators.Counterpoint.Designs.PairInterval.Sixth,
                "any" => Zylafaun.Services.Generators.Counterpoint.Designs.PairInterval.AnyImperfect,
                _ => Zylafaun.Services.Generators.Counterpoint.Designs.PairInterval.Third,
            };
        string phases = Environment.GetEnvironmentVariable("CHAIN_PROBE_PHASES") ?? "";
        JointVoiceSearchEngine.ProbePhaseShape = phases switch
        {
            "outer-together" => 1,
            "all-together" => 2,
            "soprano-then-rest" => 3,
            _ => 0,
        };
        long dumpSeed = long.TryParse(Environment.GetEnvironmentVariable("CHAIN_PROBE_DUMP"), out long ds) ? ds : -1;

        CounterpointPlanSettings.Current = CounterpointPlanSettings.Values.PracticeDefault;
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        // CHAIN_PROBE_VOICES: "above+below" free-voice counts (e.g. "1+0");
        // absent = the preset's standard texture.
        int above = preset.FreeVoicesAbove ?? 2, below = preset.FreeVoicesBelow ?? 1;
        var voiceCounts = (Environment.GetEnvironmentVariable("CHAIN_PROBE_VOICES") ?? "").Split('+');
        if (voiceCounts.Length == 2 && int.TryParse(voiceCounts[0], out int va) && int.TryParse(voiceCounts[1], out int vb))
            (above, below) = (va, vb);
        var unit = new TextureUnitEntry("cf-free-above-below", 1.0,
            FreeVoicesAbove: above, FreeVoicesBelow: below);
        var agent = CounterpointStyleAgentDefinition.CreateNew(
            "parallel-chain probe", new List<TextureUnitEntry> { unit }) with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = preset.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            RuleWeightValues = deviations,
        };

        // The seeds are independent pieces, so they are composed side by side,
        // one per core (CHAIN_PROBE_THREADS overrides the count; 1 = one after
        // another). Each seed keeps its own tally, merged in seed order, so the
        // report is the same whatever the thread count.
        int threads = int.TryParse(Environment.GetEnvironmentVariable("CHAIN_PROBE_THREADS"), out int th) && th > 0
            ? th : Environment.ProcessorCount;
        // Each piece gets a time allotment (CHAIN_PROBE_SECONDS, default 180 —
        // three of the studio's 60-second allotments, ruling C43); a search
        // still running then is declined and the seed reported as timed out.
        // Each finished seed appends one line to <report>.progress.
        int limitSeconds = int.TryParse(Environment.GetEnvironmentVariable("CHAIN_PROBE_SECONDS"), out int ls) && ls > 0
            ? ls : 180;
        string progressPath = outPath + ".progress";
        File.WriteAllText(progressPath, $"{DateTime.Now:HH:mm:ss} started, {seedCount} seeds, {threads} threads, {limitSeconds} s limit{Environment.NewLine}");
        var progressLock = new object();
        int finished = 0;
        var perSeed = new (Tally Tally, string Line, bool Solved)[seedCount];
        var total = System.Diagnostics.Stopwatch.StartNew();

        System.Threading.Tasks.Parallel.For(1, seedCount + 1,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads },
            i =>
        {
            long seed = i;
            var own = new Tally();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var recorder = traceOn ? new Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.SearchTraceRecorder() : null;
            // The engine's candidate-scoring hook is per thread; the latest
            // scoring of each (voice, onset, pitch) is kept.
            var scored = traceOn ? new Dictionary<(int, int, int), (double Rank, List<(double Amount, string Rules)> Parts)>() : null;
            JointVoiceSearchEngine.ProbeCandidateScored = scored is null ? null
                : (s, c, p, r, parts) => scored[(s, c, p)] = (r, parts);
            CounterpointAgentDeployment.DeploymentResult result;
            try
            {
                result = CounterpointAgentDeployment.Deploy(
                    new InMemoryBlackboard(), agent, seed,
                    suppliedCantusFirmus: null,
                    new GregorianCantusFirmusCommissioner(),
                    traceRecorder: recorder,
                    timeGovernor: new Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.SearchTimeGovernor(
                        System.TimeSpan.FromSeconds(limitSeconds), _ => false),
                    captureAnnotations: false);
            }
            finally
            {
                JointVoiceSearchEngine.ProbeCandidateScored = null;
            }
            sw.Stop();
            void Progress(string what)
            {
                lock (progressLock)
                    File.AppendAllText(progressPath,
                        $"{DateTime.Now:HH:mm:ss} seed {seed} {what} in {sw.Elapsed.TotalSeconds:0.0} s ({++finished} of {seedCount}){Environment.NewLine}");
            }
            if (!result.Success || result.Piece is null)
            {
                string why = result.DeadEnd?.Cause.ToString() ?? "failed";
                perSeed[i - 1] = (own, $"| {seed} | {why} | {sw.Elapsed.TotalSeconds:0.0} s | | | |", false);
                Progress(why);
                return;
            }
            Progress("solved");
            var voices = new List<(string Name, IReadOnlyList<VoiceEvent> Events)>
            {
                ("Cantus", result.Piece.CantusFirmus),
            };
            voices.AddRange(result.Piece.Voices.Select(v => (v.Name, v.Events)));
            var soleNotes = recorder is not null
                ? AnalyzeStepAlternatives(recorder, result.Piece.Mode, voices, scored!, own)
                : null;
            if (seed == dumpSeed)
            {
                var dump = new StringBuilder();
                foreach (var (name, events) in voices)
                {
                    dump.AppendLine($"== {name}");
                    foreach (var e in events.OrderBy(e => e.StartChronons))
                        dump.AppendLine($"  m{e.StartChronons / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1}" +
                            $"+{(e.StartChronons % (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE) * 4 / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0.##}q" +
                            $"  len {e.LengthChronons * 4 / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0.##}q  pitch {e.Pitch}");
                }
                File.WriteAllText(outPath + $".seed{seed}.txt", dump.ToString());
            }
            var phraseStarts = new HashSet<long>(result.Piece.Voices
                .SelectMany(v => v.Phrases).Where(p => p.Count > 0).Select(p => p[0].StartChronons));
            CountMetricEntries(voices, own);
            CountMelodic("cantus", result.Piece.CantusFirmus, own);
            foreach (var v in result.Piece.Voices)
                CountMelodic(v.Above ? "free voice above" : "free voice below", v.Events, own);
            for (int a = 0; a < voices.Count - 1; a++)
                for (int b = a + 1; b < voices.Count; b++)
                    CountPair(seed, $"{voices[a].Name}/{voices[b].Name}",
                        a == 0 ? "cantus with a free voice" : "two free voices",
                        voices[a].Events, voices[b].Events, phraseStarts, soleNotes, own);
            long length = voices.Max(v => v.Events.Count == 0 ? 0 : v.Events.Max(e => e.StartChronons + e.LengthChronons));
            perSeed[i - 1] = (own,
                $"| {seed} | {voices.Count} voices, {length / (double)ChrononTime.CHRONONS_PER_WHOLE_NOTE:0} semibreves | " +
                $"{sw.Elapsed.TotalSeconds:0.0} s | {own.BothMoved} | " +
                $"{own.ParallelThirds + own.ParallelSixths} | {own.Chains.Count} |", true);
        });
        total.Stop();

        var tally = new Tally();
        var runLines = new List<string>();
        int solved = 0;
        foreach (var (own, line, ok) in perSeed)
        {
            runLines.Add(line);
            if (!ok) continue;
            solved++;
            tally.Merge(own);
        }
        var sb = new StringBuilder();
        void L(string s = "") { sb.AppendLine(s); }

        int corpusChainTotal = CorpusChains.Values.Sum();
        int chainTotal = tally.Chains.Count;
        int shortChains = tally.Chains.Count(c => c.Length <= 4);
        int similar = tally.BothMoved - tally.Contrary;
        int corpusSimilar = CorpusBothMoved - CorpusContrary;
        int parImp = tally.ParallelThirds + tally.ParallelSixths;
        int corpusParImp = CorpusParallelThirds + CorpusParallelSixths;
        static string Pct(double num, double den) => den == 0 ? "—" : $"{100.0 * num / den:0.0}%";

        L("# Parallel-imperfect chain probe");
        if (deviations.Count > 0)
            L($"WEIGHT DEVIATIONS from the preset: {string.Join(", ", deviations.Select(kv => $"{kv.Key} = {kv.Value}"))}.");
        if (noFigurePricing)
            L("FIGURE STATEMENT PRICING OFF (the C32 Phase B pitch discount, by the engine's probe hook).");
        if (JointVoiceSearchEngine.ProbePhaseShape != 0)
            L($"VOICE ORDER CHANGED by the engine's probe hook: {phases} " +
              (JointVoiceSearchEngine.ProbePhaseShape == 1
                  ? "(the soprano and bass written together, then the inner voices)."
                  : "(every free voice written together in one phase)."));
        L($"Run {DateTime.Now:yyyy-MM-dd HH:mm}. Preset: {StyleSettingsPresets.LateRenaissancePolyphony} (Baseline R; " +
          $"limit-parallel-imperfects named: {preset.RuleWeightSettings.ContainsKey("limit-parallel-imperfects")}), " +
          $"texture cf-free-above-below {above}+{below}, plan settings at practice " +
          $"defaults (free fabric, {CounterpointPlanSettings.Current.FormPointCount} points), corpus CF commissioner, " +
          $"seeds 1–{seedCount}.");
        L($"Solved {solved} of {seedCount} in {total.Elapsed.TotalMinutes:0.0} min on {threads} thread(s), {limitSeconds} s allowed per piece.");
        L();
        L("## Generator against corpus");
        L();
        L("| | generator | corpus |");
        L("|---|---|---|");
        L($"| both-moved motions | {tally.BothMoved:N0} | {CorpusBothMoved:N0} |");
        L($"| parallel thirds, share of both-moved | {Pct(tally.ParallelThirds, tally.BothMoved)} | {Pct(CorpusParallelThirds, CorpusBothMoved)} |");
        L($"| parallel sixths, share of both-moved | {Pct(tally.ParallelSixths, tally.BothMoved)} | {Pct(CorpusParallelSixths, CorpusBothMoved)} |");
        L($"| contrary, share of both-moved | {Pct(tally.Contrary, tally.BothMoved)} | {Pct(CorpusContrary, CorpusBothMoved)} |");
        L($"| chains of 2 or more | {chainTotal:N0} | {corpusChainTotal:N0} |");
        L($"| chains per 1,000 both-moved motions | {(tally.BothMoved == 0 ? "—" : (1000.0 * chainTotal / tally.BothMoved).ToString("0.0"))} | {1000.0 * corpusChainTotal / CorpusBothMoved:0.0} |");
        L($"| chains of 2–4, share | {Pct(shortChains, chainTotal)} | {Pct(CorpusChains.Where(kv => kv.Key <= 4).Sum(kv => kv.Value), corpusChainTotal)} |");
        L($"| chains longer than 4, share | {Pct(chainTotal - shortChains, chainTotal)} | {Pct(CorpusChains.Where(kv => kv.Key > 4).Sum(kv => kv.Value), corpusChainTotal)} |");
        L($"| longest chain | {(chainTotal == 0 ? 0 : tally.Chains.Max(c => c.Length))} | {CorpusChains.Keys.Max()} |");
        L();
        L("## Where the motion goes");
        L();
        L("Transitions are ticks where at least one voice of a pair attacks with both voices sounding before and after; a re-struck dyad is not a transition.");
        L();
        L("| | generator | corpus |");
        L("|---|---|---|");
        L($"| transitions | {tally.Transitions:N0} | {CorpusTransitions:N0} |");
        L($"| oblique (one voice moves), share of transitions | {Pct(tally.Oblique, tally.Transitions)} | {Pct(CorpusOblique, CorpusTransitions)} |");
        L($"| both-moved, share of transitions | {Pct(tally.BothMoved, tally.Transitions)} | {Pct(CorpusBothMoved, CorpusTransitions)} |");
        L($"| contrary, share of both-moved | {Pct(tally.Contrary, tally.BothMoved)} | {Pct(CorpusContrary, CorpusBothMoved)} |");
        L($"| similar, share of both-moved | {Pct(similar, tally.BothMoved)} | {Pct(corpusSimilar, CorpusBothMoved)} |");
        L();
        L("Similar motion, broken down (shares of SIMILAR motion):");
        L();
        L("| | generator | corpus |");
        L("|---|---|---|");
        L($"| parallel thirds | {Pct(tally.ParallelThirds, similar)} | {Pct(CorpusParallelThirds, corpusSimilar)} |");
        L($"| parallel sixths | {Pct(tally.ParallelSixths, similar)} | {Pct(CorpusParallelSixths, corpusSimilar)} |");
        L($"| parallel fourths | {Pct(tally.ParallelFourths, similar)} | {Pct(CorpusParallelFourths, corpusSimilar)} |");
        L($"| parallel fifths | {tally.ParallelFifths} ({Pct(tally.ParallelFifths, similar)}) | {CorpusParallelFifths} ({Pct(CorpusParallelFifths, corpusSimilar)}) |");
        L($"| parallel octaves | {tally.ParallelOctaves} ({Pct(tally.ParallelOctaves, similar)}) | {CorpusParallelOctaves} ({Pct(CorpusParallelOctaves, corpusSimilar)}) |");
        L($"| unison to unison | {tally.Unison} ({Pct(tally.Unison, similar)}) | {CorpusUnison} ({Pct(CorpusUnison, corpusSimilar)}) |");
        L($"| similar, not parallel (the interval changes) | {Pct(tally.SimilarNonParallel, similar)} | {Pct(CorpusSimilarNonParallel, corpusSimilar)} |");
        L();
        L($"Similar motion with BOTH voices stepping (2 semitones or less): {tally.SimilarBothStep:N0} of {similar:N0} similar motions " +
          $"({Pct(tally.SimilarBothStep, similar)}); of those, parallel thirds or sixths: {tally.SimilarBothStepParallelImperfect:N0} " +
          $"({Pct(tally.SimilarBothStepParallelImperfect, tally.SimilarBothStep)}). Of the generator's parallel thirds and sixths, " +
          $"{Pct(tally.ParallelImperfectBothStep, parImp)} have both voices stepping.");
        L();
        L("By pair kind:");
        L();
        L("| pair | both-moved | similar, share | parallel 3rds+6ths, share of both-moved | share of similar |");
        L("|---|---|---|---|---|");
        foreach (var (kind, v) in tally.ByPairKind.OrderBy(kv => kv.Key))
            L($"| {kind} | {v.BothMoved:N0} | {Pct(v.Similar, v.BothMoved)} | {Pct(v.ParallelImperfect, v.BothMoved)} | {Pct(v.ParallelImperfect, v.Similar)} |");
        L($"| corpus, all pairs | {CorpusBothMoved:N0} | {Pct(corpusSimilar, CorpusBothMoved)} | {Pct(corpusParImp, CorpusBothMoved)} | {Pct(corpusParImp, corpusSimilar)} |");
        L();
        L("What the generator moves FROM and TO in similar motion when the interval changes (interval families: 1 unison, 3 third, 4 fourth, 5 fifth, 6 sixth, 8 octave, x a dissonance — second, seventh or tritone; compounds reduced):");
        L();
        L("| from → to | count | share of similar non-parallel |");
        L("|---|---|---|");
        foreach (var (k, v) in tally.NonParallelPairs.OrderByDescending(kv => kv.Value).Take(16))
            L($"| {k} | {v:N0} | {Pct(v, tally.SimilarNonParallel)} |");
        L();
        L("## Each voice's melodic intervals (inside a contiguous line; shares of the voice kind's intervals)");
        L();
        L("Corpus rows: PALESTRINA_CORPUS_HEURISTICS.md §3.1, within-phrase intervals by voice position.");
        L();
        L("| voice | n | repeat | step | 3rd | 4th | 5th | 6th | 8ve | other |");
        L("|---|---|---|---|---|---|---|---|---|---|");
        foreach (var (kind, bins) in tally.Melodic.OrderBy(kv => kv.Key))
        {
            int sum = bins.Sum();
            L($"| generator, {kind} | {sum:N0} | " + string.Join(" | ", bins.Select(b => Pct(b, sum))) + " |");
        }
        L("| corpus, outer-top | 136,642 | 11.8% | 72.3% | 10.1% | 3.6% | 1.6% | 0.2% | 0.4% | ~0 |");
        L("| corpus, internal | 377,115 | 11.9% | 67.7% | 11.3% | 4.9% | 3.2% | 0.1% | 0.9% | ~0 |");
        L("| corpus, outer-bottom | 111,047 | 9.5% | 60.3% | 10.4% | 9.0% | 9.4% | 0.1% | 1.2% | ~0 |");
        L("| corpus, all | 624,804 | 11.5% | 67.4% | 10.9% | 5.3% | 4.0% | 0.15% | 0.85% | ~0 |");
        L();
        if (traceOn)
        {
            L("## Why a step was not taken (from the search trace)");
            L();
            L($"Final free-voice notes reached from their own previous note without a rest: {tally.TracedNotes:N0} — " +
              $"steps {Pct(tally.TracedSteps, tally.TracedNotes)}, repeats {Pct(tally.TracedRepeats, tally.TracedNotes)}, " +
              $"leaps {Pct(tally.TracedLeaps, tally.TracedNotes)}. Decisions where the chosen pitch was the ONLY candidate " +
              $"(a pinned subject or cadence tone, or everything else refused): {tally.TracedSoleCandidate:N0}.");
            L();
            int soleN = tally.SoleSteps + tally.SoleRepeats + tally.SoleLeaps;
            int freeN = tally.FreeSteps + tally.FreeRepeats + tally.FreeLeaps;
            L("| decision | notes | steps | repeats | leaps |");
            L("|---|---|---|---|---|");
            L($"| one candidate only (a planned tone) | {soleN:N0} | {Pct(tally.SoleSteps, soleN)} | {Pct(tally.SoleRepeats, soleN)} | {Pct(tally.SoleLeaps, soleN)} |");
            L($"| several candidates (the search chose) | {freeN:N0} | {Pct(tally.FreeSteps, freeN)} | {Pct(tally.FreeRepeats, freeN)} | {Pct(tally.FreeLeaps, freeN)} |");
            L("| corpus, all voices | 624,804 | 67.4% | 11.5% | 21.1% |");
            L();
            L("The search's own choices by how many other voices the chosen pitch was judged against (0 = nothing else sounding, so no pair-scored rule — the melodic rules included — charged it):");
            L();
            L("| voices judged against | notes | steps | repeats | leaps |");
            L("|---|---|---|---|---|");
            foreach (var label in new[] { "0", "1", "2", "3+", "?" })
            {
                int nP = tally.ByJudgedPairs.GetValueOrDefault($"pairs={label}|n");
                if (nP == 0) continue;
                L($"| {label} | {nP:N0} | {Pct(tally.ByJudgedPairs.GetValueOrDefault($"pairs={label}|step"), nP)} | " +
                  $"{Pct(tally.ByJudgedPairs.GetValueOrDefault($"pairs={label}|repeat"), nP)} | {Pct(tally.ByJudgedPairs.GetValueOrDefault($"pairs={label}|leap"), nP)} |");
            }
            L();
            if (tally.PairDiag.Count > 0)
            {
                L("The paired-goal decisions (C94): voices carrying a paired goal in the phrase, the search's own choices:");
                L();
                L("| what | count |");
                L("|---|---|");
                foreach (var (k, v) in tally.PairDiag.Where(kv => !kv.Key.StartsWith("charge: ")).OrderByDescending(kv => kv.Value))
                    L($"| {k} | {v:N0} |");
                L();
                L("The charges the best interval candidate paid MORE of than the chosen pitch, where it ranked below it (total excess):");
                L();
                L("| charge | total excess |");
                L("|---|---|");
                foreach (var (k, v) in tally.PairDiag.Where(kv => kv.Key.StartsWith("charge: ")).OrderByDescending(kv => kv.Value).Take(14))
                    L($"| {k.Substring(8)} | {v:N0} |");
                L();
            }
            L("For every repeat or leap the SEARCH chose (planned tones counted once, as one line), each diatonic step pitch (one up, one down) at that decision:");
            L();
            L("| what became of the step pitch | count | share |");
            L("|---|---|---|");
            int fates = tally.StepFate.Values.Sum();
            foreach (var (k, v) in tally.StepFate.OrderByDescending(kv => kv.Value))
                L($"| {k} | {v:N0} | {Pct(v, fates)} |");
            L();
            if (tally.LostStepsCompared > 0)
            {
                var gaps = tally.LostStepGap.OrderBy(g => g).ToList();
                L($"The priced-out steps compared charge by charge with the pitch chosen instead: {tally.LostStepsCompared:N0}. " +
                  $"How much dearer the step was in base rank: median {gaps[gaps.Count / 2]:0.0}, " +
                  $"quartiles {gaps[gaps.Count / 4]:0.0} and {gaps[gaps.Count * 3 / 4]:0.0}. " +
                  "A charge label joining rules with + is one voice pair charging several rules at once.");
                L();
                L("| charge the step paid more of | times it was the largest excess | share | total excess | share of all excess |");
                L("|---|---|---|---|---|");
                double totalExcess = tally.LostStepExcess.Values.Sum();
                foreach (var k in tally.LostStepLargest.Keys.Union(tally.LostStepExcess.Keys)
                             .OrderByDescending(k => tally.LostStepLargest.GetValueOrDefault(k)).Take(20))
                    L($"| {k} | {tally.LostStepLargest.GetValueOrDefault(k):N0} | {Pct(tally.LostStepLargest.GetValueOrDefault(k), tally.LostStepsCompared)} | " +
                      $"{tally.LostStepExcess.GetValueOrDefault(k):N0} | {Pct(tally.LostStepExcess.GetValueOrDefault(k), totalExcess)} |");
                L();
            }
        }
        L("## Entries by metric position (Stage 1a)");
        L();
        L("Notes reached from the voice's own previous note without a rest. Strong minim = a given note's start, weak minim = its middle, otherwise off the tactus. Dissonant = a second or seventh against any sounding voice, or a fourth or tritone above the lowest sounding voice (the corpus's §4 definition).");
        L();
        L("| position | notes | step | leap | repeat | step-entered: dissonant | leap-entered: dissonant | repeat-entered: dissonant |");
        L("|---|---|---|---|---|---|---|---|");
        foreach (var cls in new[] { "strong minim", "weak minim", "off the tactus" })
        {
            int nC = tally.Metric.GetValueOrDefault($"{cls}|n");
            string D(string e) => $"{Pct(tally.Metric.GetValueOrDefault($"{cls}|{e}|diss"), tally.Metric.GetValueOrDefault($"{cls}|{e}|judged"))} " +
                                  $"({tally.Metric.GetValueOrDefault($"{cls}|{e}|diss"):N0} of {tally.Metric.GetValueOrDefault($"{cls}|{e}|judged"):N0})";
            L($"| {cls} | {nC:N0} | {Pct(tally.Metric.GetValueOrDefault($"{cls}|step"), nC)} | {Pct(tally.Metric.GetValueOrDefault($"{cls}|leap"), nC)} | " +
              $"{Pct(tally.Metric.GetValueOrDefault($"{cls}|repeat"), nC)} | {D("step")} | {D("leap")} | {D("repeat")} |");
        }
        L();
        L("## The parallel perfects");
        L();
        L($"{tally.PerfectParallels.Count:N0} parallel fifths, octaves and unison-to-unison motions in {solved} pieces " +
          $"(the corpus: 262 in 1,319 movements).");
        L();
        L("| kind | total | at a phrase's first attack | inside a phrase | cantus with a free voice | two free voices | both arrivals planned tones | one | neither |");
        L("|---|---|---|---|---|---|---|---|---|");
        foreach (var kind in new[] { "fifths", "octaves", "unisons" })
        {
            var of = tally.PerfectParallels.Where(p => p.Kind == kind).ToList();
            L($"| {kind} | {of.Count} | {of.Count(p => p.AtPhraseStart)} | {of.Count(p => !p.AtPhraseStart)} | " +
              $"{of.Count(p => p.PairKind.StartsWith("cantus", StringComparison.Ordinal))} | {of.Count(p => !p.PairKind.StartsWith("cantus", StringComparison.Ordinal))} | " +
              (traceOn ? $"{of.Count(p => p.Pinned == 2)} | {of.Count(p => p.Pinned == 1)} | {of.Count(p => p.Pinned == 0)} |" : "— | — | — |"));
        }
        L();
        L("The first twelve, for looking up:");
        L();
        L("| seed | voice pair | kind | measure | at a phrase's first attack |");
        L("|---|---|---|---|---|");
        foreach (var p in tally.PerfectParallels.OrderBy(p => p.Seed).ThenBy(p => p.T).Take(12))
            L($"| {p.Seed} | {p.Pair} | {p.Kind} | {p.T / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1} | {(p.AtPhraseStart ? "yes" : "no")} |");
        L();
        L("## Chain lengths (share of chains)");
        L();
        L("| length | generator | corpus |");
        L("|---|---|---|");
        var lengths = tally.Chains.Select(c => c.Length).Concat(CorpusChains.Keys).Distinct().OrderBy(x => x);
        foreach (int len in lengths)
        {
            int g = tally.Chains.Count(c => c.Length == len);
            CorpusChains.TryGetValue(len, out int cc);
            L($"| {len} | {g} ({Pct(g, chainTotal)}) | {cc:N0} ({Pct(cc, corpusChainTotal)}) |");
        }
        L();
        L("## The ten longest generated chains");
        L();
        L("| seed | voice pair | kind | length | starts at measure |");
        L("|---|---|---|---|---|");
        foreach (var c in tally.Chains.OrderByDescending(c => c.Length).ThenBy(c => c.Seed).Take(10))
            L($"| {c.Seed} | {c.Pair} | {(c.Kind == '3' ? "thirds" : "sixths")} | {c.Length} | " +
              $"{c.StartChronons / (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1} |");
        L();
        L("## Per seed");
        L();
        L("| seed | piece | time | both-moved | parallel 3rds+6ths | chains |");
        L("|---|---|---|---|---|---|");
        foreach (var line in runLines) L(line);

        File.WriteAllText(outPath, sb.ToString());
        JointVoiceSearchEngine.ProbeDisableFigureStatementPricing = false;
        JointVoiceSearchEngine.ProbePhaseShape = 0;
        JointVoiceSearchEngine.ProbeDesignStrength = 0;
        JointVoiceSearchEngine.ProbePairShare = 0.5;
        JointVoiceSearchEngine.ProbePairInterval = Zylafaun.Services.Generators.Counterpoint.Designs.PairInterval.Third;
    }

    /// <summary>One voice pair, by the audit script's rule (v04_motion.pl,
    /// gap 0, generic reading, same-kind chains).</summary>
    private static void CountPair(long seed, string pair, string pairKind,
        IReadOnlyList<VoiceEvent> aEvents, IReadOnlyList<VoiceEvent> bEvents,
        HashSet<long> phraseStarts, HashSet<(long, int)>? soleNotes, Tally tally)
    {
        var A = aEvents.OrderBy(e => e.StartChronons).ThenBy(e => e.LengthChronons).ToList();
        var B = bEvents.OrderBy(e => e.StartChronons).ThenBy(e => e.LengthChronons).ToList();
        if (A.Count == 0 || B.Count == 0) return;
        var ticks = A.Select(e => e.StartChronons).Concat(B.Select(e => e.StartChronons)).Distinct().OrderBy(t => t);

        int chainLen = 0; char chainKind = ' '; long chainStart = 0;
        void Close()
        {
            if (chainLen >= 2) tally.Chains.Add(new Chain(seed, pair, chainKind, chainLen, chainStart));
        }
        var kindTally = tally.ByPairKind.GetValueOrDefault(pairKind);

        int pa = 0, pb = 0;
        foreach (long t in ticks)
        {
            while (pa + 1 < A.Count && A[pa + 1].StartChronons <= t) pa++;
            while (pb + 1 < B.Count && B[pb + 1].StartChronons <= t) pb++;
            bool aSounds = A[pa].StartChronons <= t && A[pa].StartChronons + A[pa].LengthChronons > t;
            bool bSounds = B[pb].StartChronons <= t && B[pb].StartChronons + B[pb].LengthChronons > t;
            if (!aSounds || !bSounds) continue;
            int qa = pa; while (qa >= 0 && A[qa].StartChronons >= t) qa--;
            int qb = pb; while (qb >= 0 && B[qb].StartChronons >= t) qb--;
            if (qa < 0 || qb < 0) continue;
            VoiceEvent ba = A[qa], bb = B[qb], na = A[pa], nb = B[pb];
            if (ba.StartChronons + ba.LengthChronons < t || bb.StartChronons + bb.LengthChronons < t) continue; // a rest before
            bool attackA = na.StartChronons == t, attackB = nb.StartChronons == t;
            if (!attackA && !attackB) continue;
            int moveA = na.Pitch - ba.Pitch, moveB = nb.Pitch - bb.Pitch;
            if (moveA == 0 && moveB == 0) { tally.Restruck++; continue; }
            tally.Transitions++;

            char which = ' ';
            if (moveA == 0 || moveB == 0) tally.Oblique++;
            else
            {
                tally.BothMoved++;
                kindTally.BothMoved++;
                if ((moveA > 0) != (moveB > 0)) tally.Contrary++;
                else
                {
                    kindTally.Similar++;
                    int i1 = Math.Abs(ba.Pitch - bb.Pitch), i2 = Math.Abs(na.Pitch - nb.Pitch);
                    char g1 = Family(i1), g2 = Family(i2);
                    bool bothStep = Math.Abs(moveA) <= 2 && Math.Abs(moveB) <= 2;
                    if (bothStep) tally.SimilarBothStep++;
                    if (g1 == g2 && g1 == '3') { which = '3'; tally.ParallelThirds++; }
                    else if (g1 == g2 && g1 == '6') { which = '6'; tally.ParallelSixths++; }
                    else if (g1 == g2 && g1 == '4') tally.ParallelFourths++;
                    else if (g1 == g2 && (g1 == '5' || g1 == '8' || g1 == '1'))
                    {
                        string kind = g1 == '5' ? "fifths" : g1 == '8' ? "octaves" : "unisons";
                        if (g1 == '5') tally.ParallelFifths++; else if (g1 == '8') tally.ParallelOctaves++; else tally.Unison++;
                        int pinned = soleNotes is null ? -1
                            : (soleNotes.Contains((t, na.Pitch)) ? 1 : 0) + (soleNotes.Contains((t, nb.Pitch)) ? 1 : 0);
                        tally.PerfectParallels.Add((seed, pair, pairKind, kind, t, phraseStarts.Contains(t), pinned));
                    }
                    else
                    {
                        tally.SimilarNonParallel++;
                        string key = $"{g1}→{g2}";
                        tally.NonParallelPairs[key] = tally.NonParallelPairs.GetValueOrDefault(key) + 1;
                    }
                    if (which != ' ')
                    {
                        kindTally.ParallelImperfect++;
                        if (bothStep) { tally.ParallelImperfectBothStep++; tally.SimilarBothStepParallelImperfect++; }
                    }
                }
            }

            bool isPar = which != ' ';
            if (isPar && (chainLen == 0 || chainKind == which))
            {
                if (chainLen == 0) chainStart = t;
                chainLen++; chainKind = which;
            }
            else
            {
                Close();
                chainLen = isPar ? 1 : 0; chainKind = which;
                if (isPar) chainStart = t;
            }
        }
        Close();
        tally.ByPairKind[pairKind] = kindTally;
    }

    /// <summary>The step-alternative analysis over one seed's search trace.
    /// Replays the events: the LAST decision prepared for a (voice, onset)
    /// before its surviving placement is the one that chose it; a retraction
    /// removes a placement. For each surviving note whose voice's previous
    /// surviving note ends exactly where it begins, the diatonic step pitches
    /// from that previous note are looked up in the decision's lists.</summary>
    private static HashSet<(long, int)> AnalyzeStepAlternatives(
        Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.SearchTraceRecorder recorder,
        ModeContext mode, IReadOnlyList<(string Name, IReadOnlyList<VoiceEvent> Events)> voices,
        Dictionary<(int, int, int), (double Rank, List<(double Amount, string Rules)> Parts)> scored,
        Tally tally)
    {
        var sole = new HashSet<(long, int)>();
        static Dictionary<string, double> ByCharge(List<(double Amount, string Rules)> parts)
        {
            var d = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var (amount, rules) in parts) d[rules] = d.GetValueOrDefault(rules) + amount;
            return d;
        }
        var lastDecision = new Dictionary<(int, int), DecisionPreparedTraceEvent>();
        var placed = new Dictionary<(int, int), (NotePlacedTraceEvent Note, DecisionPreparedTraceEvent? Decision)>();
        foreach (var ev in recorder.Events)
        {
            switch (ev)
            {
                case DecisionPreparedTraceEvent d:
                    lastDecision[(d.FreeSlot, d.OnsetIndex)] = d;
                    break;
                case NotePlacedTraceEvent p:
                    placed[(p.FreeSlot, p.OnsetIndex)] =
                        (p, lastDecision.TryGetValue((p.FreeSlot, p.OnsetIndex), out var dd) ? dd : null);
                    break;
                case NoteRetractedTraceEvent r:
                    placed.Remove((r.FreeSlot, r.OnsetIndex));
                    break;
            }
        }
        // Only placements that are notes of the finished piece are read, so a
        // trace holding more than one search (a rebuild) cannot mislead.
        var final = new HashSet<(long, long, int)>(voices.SelectMany(v => v.Events)
            .Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));

        int StepUp(int p) => mode.IsInMode(p + 1) ? p + 1 : p + 2;
        int StepDown(int p) => mode.IsInMode(p - 1) ? p - 1 : p - 2;

        foreach (var bySlot in placed.Values.GroupBy(x => x.Note.FreeSlot))
        {
            var notes = bySlot
                .Where(x => final.Contains((x.Note.StartChronons, x.Note.LengthChronons, x.Note.Pitch)))
                .OrderBy(x => x.Note.StartChronons).ToList();
            foreach (var (n, d) in notes)
                if (d is not null && d.CandidatePitches.Count == 1) sole.Add((n.StartChronons, n.Pitch));
            for (int i = 1; i < notes.Count; i++)
            {
                var prev = notes[i - 1].Note;
                var (cur, dec) = notes[i];
                if (prev.StartChronons + prev.LengthChronons != cur.StartChronons) continue;
                tally.TracedNotes++;
                int move = Math.Abs(cur.Pitch - prev.Pitch);
                bool isSole = dec is not null && dec.CandidatePitches.Count == 1;
                if (isSole) tally.TracedSoleCandidate++;
                if (!isSole && scored.TryGetValue((cur.FreeSlot, cur.OnsetIndex, cur.Pitch), out var chosenPair)
                    && chosenPair.Parts.Select(pt => pt.Rules).FirstOrDefault(r => r.StartsWith("#pair=", StringComparison.Ordinal)) is string pl)
                {
                    // C94 pair diagnosis: a decision of a voice carrying a paired goal.
                    var D = tally.PairDiag;
                    void Inc(string k, double v = 1) => D[k] = D.GetValueOrDefault(k) + v;
                    Inc("decisions");
                    if (pl == "#pair=later") Inc("partner attacks here but decides later");
                    else if (pl == "#pair=silent") Inc("partner silent (rests, or not yet entered)");
                    else
                    {
                        bool partnerAttacks = pl.EndsWith("|1", StringComparison.Ordinal);
                        Inc(partnerAttacks ? "partner standing, attacking here" : "partner standing, holding");
                        bool chosenIn = pl.StartsWith("#pair=standing|1|", StringComparison.Ordinal);
                        if (chosenIn) Inc(partnerAttacks ? "chosen makes the interval (partner attacking)" : "chosen makes the interval (partner holding)");
                        else
                        {
                            var alts = scored.Where(kv => kv.Key.Item1 == cur.FreeSlot && kv.Key.Item2 == cur.OnsetIndex
                                    && kv.Value.Parts.Any(pt => pt.Rules.StartsWith("#pair=standing|1|", StringComparison.Ordinal)))
                                .OrderBy(kv => kv.Value.Rank).ToList();
                            if (alts.Count == 0) Inc("no candidate makes the interval (refused or out of window)");
                            else
                            {
                                Inc("an interval candidate was ranked");
                                var best = alts[0];
                                double gap = best.Value.Rank - chosenPair.Rank;
                                Inc("gap total", gap);
                                if (gap <= 0) Inc("interval candidate ranked at or above the chosen (tried, lost later)");
                                else
                                {
                                    Inc("interval candidate ranked below the chosen");
                                    var cb = ByCharge(best.Value.Parts); var cc = ByCharge(chosenPair.Parts);
                                    foreach (var (rule, amt) in cb)
                                    {
                                        if (rule.StartsWith('#')) continue;
                                        double ex = amt - cc.GetValueOrDefault(rule);
                                        if (ex > 0) Inc("charge: " + rule, ex);
                                    }
                                }
                            }
                        }
                    }
                }
                if (!isSole && scored.TryGetValue((cur.FreeSlot, cur.OnsetIndex, cur.Pitch), out var chosenFacts))
                {
                    string pairsLabel = chosenFacts.Parts
                        .Select(pt => pt.Rules).FirstOrDefault(r => r.StartsWith("#judged-pairs=", StringComparison.Ordinal))
                        ?.Substring("#judged-pairs=".Length) ?? "?";
                    if (int.TryParse(pairsLabel, out int np) && np >= 3) pairsLabel = "3+";
                    string kind = move is 1 or 2 ? "step" : move == 0 ? "repeat" : "leap";
                    tally.ByJudgedPairs[$"pairs={pairsLabel}|n"] = tally.ByJudgedPairs.GetValueOrDefault($"pairs={pairsLabel}|n") + 1;
                    tally.ByJudgedPairs[$"pairs={pairsLabel}|{kind}"] = tally.ByJudgedPairs.GetValueOrDefault($"pairs={pairsLabel}|{kind}") + 1;
                }
                if (move is 1 or 2) { tally.TracedSteps++; if (isSole) tally.SoleSteps++; else tally.FreeSteps++; continue; }
                if (move == 0) { tally.TracedRepeats++; if (isSole) tally.SoleRepeats++; else tally.FreeRepeats++; }
                else { tally.TracedLeaps++; if (isSole) tally.SoleLeaps++; else tally.FreeLeaps++; }
                if (isSole) { tally.AddFate("planned tone (the only candidate)"); continue; }
                foreach (int step in new[] { StepUp(prev.Pitch), StepDown(prev.Pitch) })
                {
                    if (dec is null) { tally.AddFate("no decision recorded"); continue; }
                    var refusal = dec.RefusedPitches.FirstOrDefault(r => r.Pitch == step);
                    if (refusal.Reason is not null)
                    {
                        string reason = refusal.Reason;
                        int bracket = reason.IndexOf('[');
                        tally.AddFate($"refused: {(bracket > 0 ? reason[..bracket] : reason)}");
                        continue;
                    }
                    int idx = -1, chosen = -1;
                    for (int c = 0; c < dec.CandidatePitches.Count; c++)
                    {
                        if (dec.CandidatePitches[c] == step) idx = c;
                        if (dec.CandidatePitches[c] == cur.Pitch) chosen = c;
                    }
                    if (idx < 0)
                        tally.AddFate(dec.RefusedPitches.Count == 0
                            ? "not in the candidate list (no refusal detail recorded)"
                            : "not in either list (outside the window, or cut from the ranked list)");
                    else if (chosen >= 0 && idx > chosen)
                    {
                        tally.AddFate("a candidate, ranked BELOW the chosen pitch (priced out)");
                        if (scored.TryGetValue((cur.FreeSlot, cur.OnsetIndex, step), out var stepScore)
                            && scored.TryGetValue((cur.FreeSlot, cur.OnsetIndex, cur.Pitch), out var chosenScore))
                        {
                            tally.LostStepsCompared++;
                            tally.LostStepGap.Add(stepScore.Rank - chosenScore.Rank);
                            var s = ByCharge(stepScore.Parts);
                            var ch = ByCharge(chosenScore.Parts);
                            string? largest = null; double largestExcess = 0;
                            foreach (var (k, v) in s)
                            {
                                double excess = v - ch.GetValueOrDefault(k);
                                if (excess <= 0) continue;
                                tally.LostStepExcess[k] = tally.LostStepExcess.GetValueOrDefault(k) + excess;
                                if (excess > largestExcess) { largestExcess = excess; largest = k; }
                            }
                            string key = largest ?? "(no base charge larger: lost to the later pricing layers)";
                            tally.LostStepLargest[key] = tally.LostStepLargest.GetValueOrDefault(key) + 1;
                        }
                    }
                    else tally.AddFate("a candidate, ranked ABOVE the chosen pitch (tried, lost later)");
                }
            }
        }
        return sole;
    }

    /// <summary>Stage 1a: each note reached from its voice's own previous note
    /// without a rest, by metric class, by entry, and whether it is dissonant
    /// at its attack (interval class 1 or 2 against any sounding voice, or a
    /// fourth or tritone above the lowest sounding voice — the heuristics
    /// document's §4 definition, the same the corpus script applies).</summary>
    private static void CountMetricEntries(
        IReadOnlyList<(string Name, IReadOnlyList<VoiceEvent> Events)> voices, Tally tally)
    {
        long semibreve = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var sorted = voices.Select(v => v.Events.OrderBy(e => e.StartChronons).ToList()).ToList();
        for (int v = 0; v < sorted.Count; v++)
        {
            var line = sorted[v];
            for (int i = 1; i < line.Count; i++)
            {
                var prev = line[i - 1]; var cur = line[i];
                if (prev.StartChronons + prev.LengthChronons != cur.StartChronons) continue;
                long t = cur.StartChronons;
                long pos = t % semibreve;
                string cls = pos == 0 ? "strong minim" : pos == semibreve / 2 ? "weak minim" : "off the tactus";
                int mv = Math.Abs(cur.Pitch - prev.Pitch);
                string entry = mv == 0 ? "repeat" : mv <= 2 ? "step" : "leap";
                tally.AddMetric($"{cls}|n"); tally.AddMetric($"{cls}|{entry}");
                var others = new List<int>();
                for (int w = 0; w < sorted.Count; w++)
                {
                    if (w == v) continue;
                    foreach (var e in sorted[w])
                    {
                        if (e.StartChronons > t) break;
                        if (e.StartChronons + e.LengthChronons > t) others.Add(e.Pitch);
                    }
                }
                if (others.Count == 0) continue;
                int lowest = Math.Min(cur.Pitch, others.Min());
                bool diss = false;
                foreach (int o in others)
                {
                    int ic = Math.Abs(cur.Pitch - o) % 12;
                    if (ic is 1 or 2 or 10 or 11) { diss = true; break; }
                    if (ic is 5 or 6 && Math.Min(cur.Pitch, o) == lowest && cur.Pitch != o) { diss = true; break; }
                }
                tally.AddMetric($"{cls}|{entry}|judged");
                if (diss) tally.AddMetric($"{cls}|{entry}|diss");
            }
        }
    }

    /// <summary>One voice's melodic intervals inside its contiguous lines — a
    /// rest between two notes re-begins the line and that pair is not counted,
    /// matching the corpus's within-phrase count.</summary>
    private static void CountMelodic(string kind, IReadOnlyList<VoiceEvent> events, Tally tally)
    {
        var es = events.OrderBy(e => e.StartChronons).ToList();
        if (!tally.Melodic.TryGetValue(kind, out var bins)) tally.Melodic[kind] = bins = new int[8];
        for (int i = 1; i < es.Count; i++)
        {
            if (es[i - 1].StartChronons + es[i - 1].LengthChronons != es[i].StartChronons) continue;
            int d = Math.Abs(es[i].Pitch - es[i - 1].Pitch);
            bins[d switch { 0 => 0, 1 or 2 => 1, 3 or 4 => 2, 5 => 3, 7 => 4, 8 or 9 => 5, 12 => 6, _ => 7 }]++;
        }
    }

    /// <summary>The interval family of a vertical interval in semitones, the
    /// audit script's "generic" reading: '1' unison, '8' octave (or compound),
    /// '3' third, '4' fourth, '5' fifth, '6' sixth, 'x' a dissonance (second,
    /// seventh, tritone), compounds reduced.</summary>
    private static char Family(int semitones)
    {
        int ic = semitones % 12;
        return ic switch
        {
            0 => semitones == 0 ? '1' : '8',
            3 or 4 => '3',
            5 => '4',
            7 => '5',
            8 or 9 => '6',
            _ => 'x',
        };
    }
}
