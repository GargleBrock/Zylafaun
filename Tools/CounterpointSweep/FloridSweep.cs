// ─────────────────────────────────────────────────────────────────────────────
// The FLORID budget measurement (2026-08-02, ordered after the first real
// Late Renaissance polyphony audit dead-ended at StepBudgetExhausted).
//
// The engine's search bounds — MaxSteps 250,000 and MaxPlacementsPerPhrase
// 2,000 — were sized and measured on note-against-note material. Under the
// florid mixture every given note offers several rhythm shapes times several
// pitches, so the space is several times larger, and the user's first
// Late Renaissance polyphony audit starved at the second onset of its second phrase
// (3.3 million pair refusals, 66,890 window partials, dead end).
//
// WHAT THIS MEASURES. Over the stored cantus firmi: both free voices at
// SpeciesLevel.Florid with the Late Renaissance polyphony weight table — exactly what
// RealizationMannerPolicy.Resolve produces for that style — at a range of
// budget scales and under each outer-voice construction, so the report shows
// (a) what budget florid needs before the solve rate stops rising, and
// (b) whether the C10-12 negotiation rung helps or thrashes under florid.
//
// Budget scales step the two bounds TOGETHER (steps and per-phrase
// placements), since florid multiplies both the same way.
//
// HARNESS CONSTRUCTIONS shared with PolicySweep (phrases from cantus rests,
// mode from the last pitch over the white keys, registers anchored on the
// cantus range) — flagged there, unchanged here. Both voices get comfortable
// room (±7): the difficulty measured here is the florid branching itself,
// not a cramped register.
// ─────────────────────────────────────────────────────────────────────────────

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace CounterpointSweep;

internal static class FloridSweep
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private const int Width = 7;

    private readonly record struct BudgetScale(string Name, long MaxSteps, int MaxPlacementsPerPhrase);

    private static readonly BudgetScale[] Budgets =
    {
        new("current (250k/2k)", 250_000, 2_000),
        new("×4 (1M/8k)", 1_000_000, 8_000),
        new("×16 (4M/32k)", 4_000_000, 32_000),
    };

    private readonly record struct Construction(string Name, OuterVoiceConstruction Outer);

    private static readonly Construction[] Constructions =
    {
        new("ladder (deployed)", OuterVoiceConstruction.LinearThenNegotiation),
        new("linear alone", OuterVoiceConstruction.Linear),
        new("negotiation alone", OuterVoiceConstruction.WindowedNegotiation),
    };

    private sealed class Tally
    {
        public int Solved, DeadEnds;
        public long StepsSolved, StepsDead;
        public readonly Dictionary<DeadEndCause, int> Causes = new();
        public readonly HashSet<string> SolvedInputs = new(StringComparer.Ordinal);
    }

    public static int Run(IReadOnlyList<AssetTestRecord> records)
    {
        var cantuses = records
            .Select(r => (r.Name, Events: CantusOf(r)))
            .Where(x => x.Events.Count >= 6)
            .ToList();

        if (cantuses.Count == 0)
        {
            Console.Error.WriteLine("No stored record carries a usable cantus firmus.");
            return 2;
        }

        var seeds = new long[] { 12345, 2002, 777, 424242, 65646456 };
        int total = cantuses.Count * seeds.Length;
        Console.WriteLine($"Florid budget measurement: {cantuses.Count} cantus firmus(es) × "
            + $"{seeds.Length} seeds = {total} inputs, both voices Florid "
            + $"(Late Renaissance polyphony weights), under {Constructions.Length} constructions × "
            + $"{Budgets.Length} budget scales.");
        Console.WriteLine();

        var tallies = new Dictionary<(string, string), Tally>();
        foreach (var c in Constructions)
        foreach (var b in Budgets)
            tallies[(c.Name, b.Name)] = new Tally();

        var chooser = new StyleFloridShapeChooser("Late Renaissance polyphony");

        foreach (var (name, events) in cantuses)
        foreach (long seed in seeds)
        {
            string input = $"{name} | seed {seed}";
            foreach (var construction in Constructions)
            foreach (var budget in Budgets)
            {
                var tally = tallies[(construction.Name, budget.Name)];
                try
                {
                    var engine = new JointVoiceSearchEngine(
                        PolicyFor(events),
                        new EngineLimits(
                            MaxSteps: budget.MaxSteps,
                            MaxPlacementsPerPhrase: budget.MaxPlacementsPerPhrase));
                    var result = engine.Solve(RequestFor(events, seed, construction.Outer, chooser));
                    if (result is JointVoiceSearchSuccess success)
                    {
                        tally.Solved++;
                        tally.StepsSolved += success.Diagnostics.StepsUsed;
                        tally.SolvedInputs.Add(input);
                    }
                    else if (result is JointVoiceSearchDeadEnd dead)
                    {
                        tally.DeadEnds++;
                        tally.StepsDead += dead.Diagnostics.StepsUsed;
                        tally.Causes[dead.Cause] = tally.Causes.GetValueOrDefault(dead.Cause) + 1;
                    }
                }
                catch (Exception ex)
                {
                    tally.DeadEnds++;
                    Console.WriteLine($"  FAILED {construction.Name} / {budget.Name} on {input}: "
                        + $"{ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        Console.WriteLine($"{"construction",-20} {"budget",-18} {"solved",9} {"steps/solve",12} "
            + $"{"steps/dead",12}  dead-end causes");
        Console.WriteLine(new string('-', 110));
        foreach (var construction in Constructions)
        foreach (var budget in Budgets)
        {
            var t = tallies[(construction.Name, budget.Name)];
            string causes = t.Causes.Count == 0 ? "—"
                : string.Join(", ", t.Causes.OrderByDescending(kv => kv.Value)
                    .Select(kv => $"{kv.Key} {kv.Value}"));
            string perSolve = t.Solved > 0 ? (t.StepsSolved / t.Solved).ToString("N0") : "—";
            string perDead = t.DeadEnds > 0 ? (t.StepsDead / t.DeadEnds).ToString("N0") : "—";
            Console.WriteLine($"{construction.Name,-20} {budget.Name,-18} {t.Solved,4}/{total,-4} "
                + $"{perSolve,12} {perDead,12}  {causes}");
        }

        // The C10-8 standing condition carried over: a budget/construction that
        // LOSES solutions is not the winner however fast it is.
        Console.WriteLine();
        Console.WriteLine("Coverage — inputs the deployed ladder at the highest budget solves "
            + "that each other cell does not (and the reverse):");
        var reference = tallies[(Constructions[0].Name, Budgets[^1].Name)];
        foreach (var construction in Constructions)
        foreach (var budget in Budgets)
        {
            var t = tallies[(construction.Name, budget.Name)];
            if (ReferenceEquals(t, reference)) continue;
            int missing = reference.SolvedInputs.Except(t.SolvedInputs).Count();
            int extra = t.SolvedInputs.Except(reference.SolvedInputs).Count();
            if (missing == 0 && extra == 0) continue;
            Console.WriteLine($"  {construction.Name} / {budget.Name}: misses {missing}, adds {extra}");
            foreach (var x in t.SolvedInputs.Except(reference.SolvedInputs).Take(4))
                Console.WriteLine($"      adds: {x}");
        }
        return 0;
    }

    private static IReadOnlyList<VoiceEvent> CantusOf(AssetTestRecord record)
        => record.Composition.Voices.Count == 0
            ? Array.Empty<VoiceEvent>()
            : record.Composition.Voices[0].Events
                .Select(e => new VoiceEvent(e.Start, e.Length, e.Pitch)).ToList();

    private static List<(ulong Start, ulong End)> PhrasesOf(IReadOnlyList<VoiceEvent> cantus)
    {
        var phrases = new List<(ulong, ulong)>();
        long typical = cantus.Select(e => e.LengthChronons).OrderBy(x => x).ElementAt(cantus.Count / 2);
        long start = cantus[0].StartChronons;
        for (int i = 0; i < cantus.Count; i++)
        {
            long end = cantus[i].StartChronons + cantus[i].LengthChronons;
            bool breaks = i == cantus.Count - 1
                || cantus[i + 1].StartChronons - end >= typical;
            if (!breaks) continue;
            phrases.Add(((ulong)start, (ulong)end));
            if (i + 1 < cantus.Count) start = cantus[i + 1].StartChronons;
        }
        return phrases.Count > 0
            ? phrases
            : new List<(ulong, ulong)>
              { ((ulong)cantus[0].StartChronons,
                 (ulong)(cantus[^1].StartChronons + cantus[^1].LengthChronons)) };
    }

    private static SonorityPolicy PolicyFor(IReadOnlyList<VoiceEvent> cantus)
        => new SonorityTensionOracle(ModeOf(cantus)).CreatePolicy();

    private static ModeContext ModeOf(IReadOnlyList<VoiceEvent> cantus)
        => new(Finalis: cantus[^1].Pitch, PitchClasses: WhiteKeys, AllowFicta: true);

    private static JointVoiceSearchRequest RequestFor(
        IReadOnlyList<VoiceEvent> cantus, long seed,
        OuterVoiceConstruction outer, IFloridShapeChooser chooser)
    {
        int lowest = cantus.Min(e => e.Pitch);
        int highest = cantus.Max(e => e.Pitch);

        var slots = new List<FreeVoiceSlotSpec>
        {
            new("Free voice 1 (above)", Above: true, StackIndex: 1,
                new Ambitus(highest + 5 - Width, highest + 5 + Width),
                Species: SpeciesLevel.Florid, FloridShapeChooser: chooser),
            new("Free voice 1 (below)", Above: false, StackIndex: 1,
                new Ambitus(lowest - 5 - Width, lowest - 5 + Width),
                Species: SpeciesLevel.Florid, FloridShapeChooser: chooser),
        };

        return new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots, PhrasesOf(cantus), ModeOf(cantus), RuleWeights.None,
            seed, outer);
    }
}
