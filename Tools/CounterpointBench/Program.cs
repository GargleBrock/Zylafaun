// ─────────────────────────────────────────────────────────────────────────────
// The counterpoint search's timing bench (2026-11-04, wip/note-length-lookup,
// his "yes" to a timing profile before anything in the engine is redesigned).
//
// Deploys the Late Renaissance polyphony preset headlessly over a run of seeds, the
// way the voice-extrema probe does, and reports per-piece wall time, the
// process's CPU time, what it allocated, and how long the garbage collector
// paused it. Build it in Release — a Debug build of the app runs the search
// about twice as slowly, and that is the one thing this bench must not
// measure by accident; the first line printed says whether the optimizer was
// on.
//
//   dotnet build Tools/CounterpointBench -c Release
//   dotnet Tools/CounterpointBench/bin/Release/net10.0-windows7.0/CounterpointBench.dll
//       <seeds> <at once> <seconds each> <free voices above> <free voices below>
//
// Environment: CPBENCH_ALLOC=1 samples which object types the run allocates
// (the runtime's allocation-tick events, about one sample per 100 KB) and
// prints the top 25 at the end, scaled to the run's total. DOTNET_gcServer=1
// switches the process to the server garbage collector, which the 2026-11-04
// measurement found about 30% faster per piece with 32 searches at once.
// CPBENCH_REPORT_DIR=<folder> writes each solved piece's violation report there,
// one file per seed, one sorted line per entry (voice, column, rule, detail), so two
// builds can be checked for an identical report as the fingerprints check the notes
// (used 2026-11-05 when the report moved to the phase's commit).
//
// The engine writes its Inspector lines to the console; filter the output
// with grep -E "^seed |^solved |^wall |^allocated |^ALLOC".
// ─────────────────────────────────────────────────────────────────────────────

using System.Diagnostics;
using System.Diagnostics.Tracing;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

if (args.Length < 5)
{
    Console.WriteLine("usage: CounterpointBench <seeds> <at once> <seconds each> <free voices above> <free voices below>");
    return 2;
}
int seeds = int.Parse(args[0]), threads = int.Parse(args[1]), limit = int.Parse(args[2]);
int above = int.Parse(args[3]), below = int.Parse(args[4]);

CounterpointPlanSettings.Current = CounterpointPlanSettings.Values.PracticeDefault;
// CPBENCH_STYLE=<style label> and CPBENCH_YEAR=<year> deploy another style of the
// style timeline in place of Late Renaissance polyphony 1570; CPBENCH_METHOD=<method name>
// (simple-lookup, grammar-parser, experimental) puts another dissonance method in place
// of the style's own, and CPBENCH_TABLE=<table name> (renaissance, medieval, franconian,
// enchiriadis) another interval table (2026-11-20, C149: the fingerprints of every
// style before and after the interval table left the method).
string styleLabel = Environment.GetEnvironmentVariable("CPBENCH_STYLE") is { Length: > 0 } sl
    ? sl : StyleSettingsPresets.LateRenaissancePolyphony;
int styleYear = int.TryParse(Environment.GetEnvironmentVariable("CPBENCH_YEAR"), out int sy) ? sy : 1570;
// CPBENCH_MANNER=Fux deploys in the Fux manner; CPBENCH_MANNER=legacy with no manner at
// all (an agent saved before the manners existed). Unset: the style approximation.
// MEASURED 2026-11-20 over every style: the dissonance method and the interval table
// change the notes only in a two-voice piece (1+0 or 0+1) of an agent with no manner;
// in the Fux manner, in the style approximation, and with three voices or more, the
// fingerprints are the same under every method and table.
string? manner = Environment.GetEnvironmentVariable("CPBENCH_MANNER") switch
{
    "Fux" => "Fux",
    "legacy" => null,
    _ => "StyleApproximation",
};
var preset = StyleSettingsPresets.For(styleLabel, styleYear)!;
string? methodOverride = Environment.GetEnvironmentVariable("CPBENCH_METHOD") is { Length: > 0 } m ? m : null;
string? tableOverride = Environment.GetEnvironmentVariable("CPBENCH_TABLE") is { Length: > 0 } tb ? tb : null;
var unit = new TextureUnitEntry("cf-free-above-below", 1.0, FreeVoicesAbove: above, FreeVoicesBelow: below);
var agent = CounterpointStyleAgentDefinition.CreateNew("bench", new List<TextureUnitEntry> { unit }) with
{
    RealizationManner = manner,
    DissonanceMethodId = methodOverride ?? preset.DissonanceMethodId,
    IntervalTableId = tableOverride ?? preset.IntervalTableId,
    StyleLabel = styleLabel,
    StyleYear = styleYear,
    UsesStylePresets = true,
    RuleWeightValues = new Dictionary<string, double>(StringComparer.Ordinal),
};

var dbg = typeof(CounterpointAgentDeployment).Assembly.GetCustomAttributes(typeof(DebuggableAttribute), false)
    .Cast<DebuggableAttribute>().FirstOrDefault();
Console.WriteLine($"Zylafaun.dll: JIT optimizer disabled = {dbg?.IsJITOptimizerDisabled ?? false}; "
    + $"{seeds} seeds, {threads} at once, {limit} s each, texture {above}+{below}; "
    + $"server GC = {System.Runtime.GCSettings.IsServerGC}");

using var allocs = Environment.GetEnvironmentVariable("CPBENCH_ALLOC") == "1" ? new AllocListener() : null;
var results = new (bool Ok, double Seconds)[seeds];
long alloc0 = GC.GetTotalAllocatedBytes(true);
var pause0 = GC.GetTotalPauseDuration();
int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
var cpu0 = Process.GetCurrentProcess().TotalProcessorTime;
var wall = Stopwatch.StartNew();
Parallel.For(1, seeds + 1, new ParallelOptions { MaxDegreeOfParallelism = threads }, i =>
{
    var sw = Stopwatch.StartNew();
    var r = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), agent, i,
        suppliedCantusFirmus: null, new GregorianCantusFirmusCommissioner(),
        timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limit), _ => false),
        captureAnnotations: false);
    results[i - 1] = (r.Success && r.Piece is not null, sw.Elapsed.TotalSeconds);
    // The piece's fingerprint: every voice's (start, length, pitch), so two builds
    // can be checked for byte-identical output over a run of seeds.
    string fp = results[i - 1].Ok ? Fingerprint(r.Piece!) : "-";
    // Each solved piece's violation report, one sorted line per entry (CPBENCH_REPORT_DIR).
    if (results[i - 1].Ok && Environment.GetEnvironmentVariable("CPBENCH_REPORT_DIR") is { Length: > 0 } dir)
    {
        var lines = r.Piece!.Voices.SelectMany(v => v.Violations.Select(x =>
                $"{v.Name}\t{x.AtIndex}\t{x.RuleId}\t{x.Detail}"))
            .OrderBy(s => s, StringComparer.Ordinal).ToList();
        System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, $"seed{i:000}.txt"), lines);
    }
    Console.WriteLine($"seed {i,3}: {(results[i - 1].Ok ? "solved" : "FAILED")} in {sw.Elapsed.TotalSeconds,6:0.00} s  fp {fp}");
});
wall.Stop();

var cpu = Process.GetCurrentProcess().TotalProcessorTime - cpu0;
long alloc = GC.GetTotalAllocatedBytes(true) - alloc0;
var pause = GC.GetTotalPauseDuration() - pause0;
var solved = results.Where(r => r.Ok).ToArray();
double median = solved.Length > 0 ? solved.OrderBy(r => r.Seconds).ElementAt(solved.Length / 2).Seconds : 0;
Console.WriteLine($"solved {solved.Length} of {seeds}; solved seeds' time: total {solved.Sum(r => r.Seconds):0.0} s, median {median:0.00} s");
Console.WriteLine($"wall {wall.Elapsed.TotalSeconds:0.0} s; CPU {cpu.TotalSeconds:0.0} s");
Console.WriteLine($"allocated {alloc / 1e9:0.00} GB ({alloc / Math.Max(1.0, cpu.TotalSeconds) / 1e6:0} MB per CPU-second); "
    + $"collections gen0 {GC.CollectionCount(0) - g0}, gen1 {GC.CollectionCount(1) - g1}, gen2 {GC.CollectionCount(2) - g2}; "
    + $"paused {pause.TotalSeconds:0.00} s ({100 * pause.TotalSeconds / wall.Elapsed.TotalSeconds:0.0}% of wall)");
// The memory the run took at its height, and the garbage collector in use (for weighing the
// server collector, DOTNET_gcServer=1, and its heap count, DOTNET_GCHeapCount, 2026-11-05).
Console.WriteLine($"memory: peak working set {System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64 / 1048576.0:0} MB; "
    + $"{(System.Runtime.GCSettings.IsServerGC ? "server" : "workstation")} GC");

if (allocs != null)
{
    Thread.Sleep(1500); // let the last samples arrive
    long sampled = allocs.Bytes.Values.Sum();
    Console.WriteLine("ALLOC top object types, share of sampled bytes, scaled to the run's total:");
    foreach (var kv in allocs.Bytes.OrderByDescending(k => k.Value).Take(25))
        Console.WriteLine($"ALLOC {100.0 * kv.Value / sampled,5:F1}%  {kv.Value * (alloc / (double)sampled) / 1e9,6:F2} GB  {kv.Key}");
}
return 0;

// A 64-bit hash over the cantus and every free voice's (start, length, pitch), the
// voices in stack order, each voice's notes in time order.
static string Fingerprint(MultiVoicePiece piece)
{
    ulong h = 14695981039346656037UL;
    void Mix(long v) { h ^= (ulong)v; h *= 1099511628211UL; }
    void Voice(IReadOnlyList<VoiceEvent> events)
    {
        foreach (var e in events.OrderBy(e => e.StartChronons).ThenBy(e => e.Pitch))
        { Mix(e.StartChronons); Mix(e.LengthChronons); Mix(e.Pitch); }
        Mix(-1);
    }
    Voice(piece.CantusFirmus);
    foreach (var v in piece.Voices.OrderByDescending(v => v.Above).ThenBy(v => v.StackIndex))
        Voice(v.Events);
    return h.ToString("x16");
}

/// <summary>Sums the runtime's allocation-tick samples by object type.</summary>
sealed class AllocListener : EventListener
{
    public readonly Dictionary<string, long> Bytes = new();
    protected override void OnEventSourceCreated(EventSource s)
    {
        if (s.Name == "Microsoft-Windows-DotNETRuntime")
            EnableEvents(s, EventLevel.Verbose, (EventKeywords)0x1); // GC keyword
    }
    protected override void OnEventWritten(EventWrittenEventArgs e)
    {
        if (e.EventName == null || !e.EventName.StartsWith("GCAllocationTick")) return;
        string t = e.Payload![e.PayloadNames!.IndexOf("TypeName")]?.ToString() ?? "?";
        long amt = Convert.ToInt64(e.Payload[e.PayloadNames.IndexOf("AllocationAmount64")]);
        lock (Bytes) Bytes[t] = Bytes.GetValueOrDefault(t) + amt;
    }
}
