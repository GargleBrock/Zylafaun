// ─────────────────────────────────────────────────────────────────────────────
// Ruling C10-8's measurement: which re-proposal policy and which exhaustion
// policy the windowed leader/follower negotiation should default to.
//
// His ruling: "we want the one that's most efficient, assuming one of these will
// be more efficient than the others. Can create the machinery to do empirical
// testing." With the standing condition that a policy which LOSES SOLUTIONS is
// not the winner however fast it is — so this reports the solve set, not only
// the cost.
//
// WHAT IT MEASURES OVER. Every stored Asset Testing record carries the cantus
// firmus the user actually auditioned; those are the real material. The
// negotiation only does anything when the follower FAILS to fit a window, so
// each cantus is run at a range of difficulties, set by how much room the free
// voices are given: at a comfortable width the follower fits every window first
// time and all four policies are identical by construction.
//
// CONSTRUCTIONS IN THIS HARNESS, all flagged because they are the harness's and
// not the app's:
//  - Phrase boundaries are derived from the cantus's own rests: a gap of at
//    least a whole given note starts a new phrase. The app gets its phrases from
//    the form tree, which the stored snapshot does not carry.
//  - The mode is read as the cantus's last pitch over the white-key set, which
//    is what a Gregorian cantus firmus is.
//  - The register windows are centred on the cantus's own range, an octave out
//    on each side, then narrowed by the difficulty step.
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

internal static class PolicySweep
{
    private static readonly ImmutableArray<int> WhiteKeys =
        ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    /// <summary>The LEADER keeps room throughout; the difficulty is put on the
    /// FOLLOWER, because the policies differ only when the follower fits part of
    /// a window and the leader has to give ground. Measured while stage 3 was
    /// built: with both voices comfortable the follower fits every window on its
    /// first try and all four settings are identical by construction.</summary>
    private const int LeaderWidth = 7;

    /// <summary>How much room the follower gets, in semitones either side of its
    /// anchor. 0 leaves it a single pitch.</summary>
    private static readonly int[] FollowerWidths = { 6, 4, 3, 2, 1, 0 };

    private readonly record struct Combination(
        string Name, OuterVoiceConstruction Construction,
        WindowReproposal Reproposal, WindowExhaustion Exhaustion);

    private static readonly Combination[] Combinations =
    {
        new("linear (reference)", OuterVoiceConstruction.Linear,
            WindowReproposal.VaryTheFirstNote, WindowExhaustion.FailThePhrase),
        // Ruling C10-12's ladder — what the engine actually does now.
        new("linear then negotiation", OuterVoiceConstruction.LinearThenNegotiation,
            WindowReproposal.VaryTheFirstNote, WindowExhaustion.BackUpPastTheWindow),
        new("first-note / fail", OuterVoiceConstruction.WindowedNegotiation,
            WindowReproposal.VaryTheFirstNote, WindowExhaustion.FailThePhrase),
        new("first-note / back-up", OuterVoiceConstruction.WindowedNegotiation,
            WindowReproposal.VaryTheFirstNote, WindowExhaustion.BackUpPastTheWindow),
        new("last-note / fail", OuterVoiceConstruction.WindowedNegotiation,
            WindowReproposal.VaryTheLastNoteFirst, WindowExhaustion.FailThePhrase),
        new("last-note / back-up", OuterVoiceConstruction.WindowedNegotiation,
            WindowReproposal.VaryTheLastNoteFirst, WindowExhaustion.BackUpPastTheWindow),
    };

    private sealed class Tally
    {
        public int Solved, DeadEnds;
        public long Steps, OracleCalls;
        // The negotiation's own counters, so the report shows whether the
        // mechanism fired at all rather than leaving it to be assumed.
        public long Partials, Reproposals, BackUps, Exhaustions;
        public int RunsWhereTheWindowGaveUp;
        public readonly HashSet<string> SolvedInputs = new(StringComparer.Ordinal);

        public void Add(SearchDiagnostics d)
        {
            Steps += d.StepsUsed;
            OracleCalls += d.OracleCalls;
            Partials += Count(d, "window-partial");
            Reproposals += Count(d, "window-reproposal");
            BackUps += Count(d, "window-backup");
            long gaveUp = Count(d, "window-exhausted");
            Exhaustions += gaveUp;
            if (gaveUp > 0) RunsWhereTheWindowGaveUp++;
        }

        private static long Count(SearchDiagnostics d, string key)
            => d.RefusalCounts.TryGetValue(key, out var c) ? c : 0;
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

        var seeds = new long[] { 12345, 2002, 777 };
        int total = cantuses.Count * FollowerWidths.Length * seeds.Length;
        Console.WriteLine($"Ruling C10-8 policy measurement: {cantuses.Count} cantus firmus(es) "
            + $"× {FollowerWidths.Length} follower widths × {seeds.Length} seeds = {total} inputs, "
            + $"under {Combinations.Length} settings.");
        Console.WriteLine();

        var tallies = Combinations.ToDictionary(c => c.Name, _ => new Tally(), StringComparer.Ordinal);

        foreach (var (name, events) in cantuses)
        foreach (int width in FollowerWidths)
        foreach (long seed in seeds)
        {
            string input = $"{name} | follower ±{width} | seed {seed}";
            foreach (var combination in Combinations)
            {
                var tally = tallies[combination.Name];
                try
                {
                    var result = new JointVoiceSearchEngine(PolicyFor(events))
                        .Solve(RequestFor(events, width, seed, combination));
                    if (result is JointVoiceSearchSuccess success)
                    {
                        tally.Solved++;
                        tally.Add(success.Diagnostics);
                        tally.SolvedInputs.Add(input);
                    }
                    else if (result is JointVoiceSearchDeadEnd dead)
                    {
                        tally.DeadEnds++;
                        tally.Add(dead.Diagnostics);
                    }
                }
                catch (Exception ex)
                {
                    tally.DeadEnds++;
                    Console.WriteLine($"  FAILED {combination.Name} on {input}: "
                        + $"{ex.GetType().Name}: {ex.Message}");
                }
            }
        }

        Console.WriteLine($"{"setting",-22} {"solved",8} {"dead",5} {"steps",10} {"oracle",10} "
            + $"{"partial",8} {"repropose",10} {"back-up",8} {"gave up",8}");
        Console.WriteLine(new string('-', 100));
        foreach (var combination in Combinations)
        {
            var t = tallies[combination.Name];
            Console.WriteLine($"{combination.Name,-22} {t.Solved,4}/{total,-3} {t.DeadEnds,5} "
                + $"{t.Steps,10:N0} {t.OracleCalls,10:N0} {t.Partials,8:N0} {t.Reproposals,10:N0} "
                + $"{t.BackUps,8:N0} {t.RunsWhereTheWindowGaveUp,8}");
        }
        Console.WriteLine();
        Console.WriteLine("\"gave up\" counts runs where the windowed phase exhausted and the "
            + "existing recovery ladder took over — those runs are not measuring the negotiation.");
        Console.WriteLine();

        // C10-8's standing condition: what each windowed setting can solve that
        // another cannot. Reported input by input, never averaged away.
        var windowed = Combinations.Where(
            c => c.Construction == OuterVoiceConstruction.WindowedNegotiation).ToList();
        Console.WriteLine("Solution coverage — inputs one setting solves and another does not:");
        bool anyDifference = false;
        foreach (var a in windowed)
        foreach (var b in windowed)
        {
            if (a.Name == b.Name) continue;
            var only = tallies[a.Name].SolvedInputs.Except(tallies[b.Name].SolvedInputs).ToList();
            if (only.Count == 0) continue;
            anyDifference = true;
            Console.WriteLine($"  {a.Name} solves {only.Count} that {b.Name} does not:");
            foreach (var input in only.OrderBy(x => x, StringComparer.Ordinal).Take(8))
                Console.WriteLine($"      {input}");
            if (only.Count > 8) Console.WriteLine($"      … and {only.Count - 8} more");
        }
        if (!anyDifference)
            Console.WriteLine("  none — every windowed setting solved exactly the same inputs.");

        Console.WriteLine();
        var cheapest = windowed
            .Where(c => tallies[c.Name].Solved == windowed.Max(w => tallies[w.Name].Solved))
            .OrderBy(c => tallies[c.Name].Steps)
            .FirstOrDefault();
        if (cheapest.Name is not null)
            Console.WriteLine($"Cheapest among the settings with the widest solve set: "
                + $"{cheapest.Name} ({tallies[cheapest.Name].Steps:N0} steps).");
        return 0;
    }

    /// <summary>Voice 0 of a stored audit is the cantus, written first by
    /// Audit_Click.</summary>
    private static IReadOnlyList<VoiceEvent> CantusOf(AssetTestRecord record)
        => record.Composition.Voices.Count == 0
            ? Array.Empty<VoiceEvent>()
            : record.Composition.Voices[0].Events
                .Select(e => new VoiceEvent(e.Start, e.Length, e.Pitch)).ToList();

    /// <summary>HARNESS CONSTRUCTION: a gap of at least one whole given note
    /// between consecutive cantus notes ends a phrase. The app reads its phrases
    /// off the form tree, which a stored snapshot does not carry.</summary>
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

    /// <summary>HARNESS CONSTRUCTION: the cantus's last pitch over the white-key
    /// set — what a Gregorian cantus firmus is.</summary>
    private static ModeContext ModeOf(IReadOnlyList<VoiceEvent> cantus)
        => new(Finalis: cantus[^1].Pitch, PitchClasses: WhiteKeys, AllowFicta: true);

    private static JointVoiceSearchRequest RequestFor(
        IReadOnlyList<VoiceEvent> cantus, int width, long seed, Combination combination)
    {
        int lowest = cantus.Min(e => e.Pitch);
        int highest = cantus.Max(e => e.Pitch);
        int above = highest + 5;
        int below = lowest - 5;

        var slots = new List<FreeVoiceSlotSpec>
        {
            // The leader keeps room; the difficulty sits on the follower.
            new("Free voice 1 (above)", Above: true, StackIndex: 1,
                new Ambitus(above - LeaderWidth, above + LeaderWidth)),
            new("Free voice 1 (below)", Above: false, StackIndex: 1,
                new Ambitus(below - width, below + width)),
        };

        return new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", cantus, JudgePairwise: true) },
            slots, PhrasesOf(cantus), ModeOf(cantus), RuleWeights.None,
            seed,
            combination.Construction, combination.Reproposal, combination.Exhaustion);
    }
}
