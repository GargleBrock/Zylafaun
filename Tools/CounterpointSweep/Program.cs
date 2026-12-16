// ─────────────────────────────────────────────────────────────────────────────
// CounterpointSweep — the standing measurement machinery for the counterpoint
// engine, authorized by ruling C10-8 ("Can create the machinery to do empirical
// testing"). Every earlier version of this was a throwaway scratchpad console
// exe rewritten from memory each session; it lives here now because C10-8 makes
// it a thing that gets re-run whenever an engine policy changes.
//
// It re-deploys every stored Asset Testing record — each carries the frozen
// agent, seed and cantus firmus choice that produced it — through the real
// deployment path, so what it measures is what the app does.
//
//   CounterpointSweep hash [<out.json>]
//       Deploy every record and print a SHA-256 per record over its composed
//       voices. Writing the optional file records a baseline; running it again
//       with the same path present compares against that baseline and reports
//       every record whose output moved. This is the determinism gate for any
//       engine change that is supposed to change nothing.
//
//   CounterpointSweep stats
//       Deploy every record and print the search diagnostics — steps, oracle
//       calls, refusal histogram, per-phrase costs — for judging search cost.
//
//   CounterpointSweep policies
//       RULING C10-8's measurement. Runs the windowed leader/follower
//       negotiation under all four combinations of its two undecided policies —
//       and the linear construction as a reference — over every stored record's
//       cantus firmus at a range of difficulties, and reports which combination
//       costs least AND which inputs each one can solve. C10-8 is explicit that
//       a policy losing solutions is not the winner however fast it is, so the
//       report names those inputs rather than folding them into an average.
//
// All modes are deterministic: the engine's bounds are counts, never clocks,
// so two runs of the same input always agree.
// ─────────────────────────────────────────────────────────────────────────────

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "hash";
string? baselinePath = args.Length > 1 ? args[1] : null;

string recordsPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
    "Zylafaun", "AssetTesting", "AssetTestingResults.json");

if (!File.Exists(recordsPath))
{
    Console.Error.WriteLine($"No stored audit records at {recordsPath}.");
    return 2;
}

var records = JsonSerializer.Deserialize<List<AssetTestRecord>>(
    File.ReadAllText(recordsPath)) ?? new List<AssetTestRecord>();
var withAgents = records.Where(r => r.Agent is not null).ToList();

Console.WriteLine($"{records.Count} stored record(s), {withAgents.Count} carrying an agent.");
Console.WriteLine();

if (mode == "policies") return CounterpointSweep.PolicySweep.Run(records);
if (mode == "florid") return CounterpointSweep.FloridSweep.Run(records);

// The stored records alone are a thin gate — the user keeps only the audits he
// is currently examining. Every agent is therefore also deployed under a fixed
// set of extra seeds, including the four that dead-ended before the 2026-07-28
// efficiency work, so an engine change has many more outputs to move.
long[] extraSeeds = { 2002, 777, 424242, 65646456, 345 };

var results = new Dictionary<string, string>(StringComparer.Ordinal);
int deadEnds = 0, failures = 0;

foreach (var (record, seed, label) in withAgents
    .OrderBy(r => r.Name, StringComparer.Ordinal)
    .SelectMany(r => new[] { (r, r.Composition.Seed, r.Name) }
        .Concat(extraSeeds.Select(s => (r, s, $"{r.Name} @ seed {s}")))))
{
    try
    {
        var outcome = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(),
            record.Agent!.ToDefinition(),
            seed,
            suppliedCantusFirmus: null,
            commissioner: new GregorianCantusFirmusCommissioner());

        if (outcome.DeadEnd is not null)
        {
            deadEnds++;
            Console.WriteLine($"DEAD END  {label}");
            results[label] = $"dead-end:{outcome.DeadEnd.Cause}";
            continue;
        }

        var piece = outcome.Piece
            ?? throw new InvalidOperationException("deployment returned neither a piece nor a dead end");

        if (mode == "stats")
        {
            Console.WriteLine(label);
            foreach (var line in DescribeVoices(piece)) Console.WriteLine("    " + line);
            Console.WriteLine();
        }
        else
        {
            string hash = HashPiece(piece);
            results[label] = hash;
            Console.WriteLine($"{hash[..16]}  {label}");
        }
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"FAILED    {label}: {ex.GetType().Name}: {ex.Message}");
        results[label] = "failed";
    }
}

Console.WriteLine();
Console.WriteLine($"{results.Count} deployment(s), {deadEnds} dead end(s), {failures} failure(s).");

if (mode == "hash" && baselinePath is not null)
{
    if (File.Exists(baselinePath))
    {
        var baseline = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(baselinePath)) ?? new();
        int moved = 0, missing = 0;
        foreach (var (name, hash) in results.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!baseline.TryGetValue(name, out var was)) { missing++; Console.WriteLine($"NEW       {name}"); }
            else if (was != hash) { moved++; Console.WriteLine($"MOVED     {name}  {was[..16]} -> {hash[..16]}"); }
        }
        Console.WriteLine();
        Console.WriteLine(moved == 0 && missing == 0
            ? $"IDENTICAL to the baseline ({results.Count} record(s))."
            : $"{moved} record(s) moved, {missing} not in the baseline.");
        return moved == 0 && missing == 0 ? 0 : 1;
    }

    File.WriteAllText(baselinePath, JsonSerializer.Serialize(
        results, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Baseline written to {baselinePath}.");
}

return 0;

// The hash covers the cantus firmus and every composed voice note-for-note, in
// voice order — the quantity an engine change must not move when it is meant to
// move nothing.
static string HashPiece(MultiVoicePiece piece)
{
    var sb = new StringBuilder();
    sb.Append("Cantus\n");
    foreach (var ev in piece.CantusFirmus)
        sb.Append(ev.StartChronons).Append(',').Append(ev.LengthChronons)
          .Append(',').Append(ev.Pitch).Append(';');
    sb.Append('\n');
    foreach (var voice in piece.Voices)
    {
        sb.Append(voice.Name).Append('\n');
        foreach (var ev in voice.Events)
            sb.Append(ev.StartChronons).Append(',').Append(ev.LengthChronons)
              .Append(',').Append(ev.Pitch).Append(';');
        sb.Append('\n');
    }
    return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
}

static IEnumerable<string> DescribeVoices(MultiVoicePiece piece)
{
    yield return $"Cantus: {piece.CantusFirmus.Count} note(s)";
    foreach (var voice in piece.Voices)
        yield return $"{voice.Name}: {voice.Events.Count} note(s) in "
                   + $"{voice.Phrases.Count} phrase(s), {voice.Violations.Count} strain(s)";
}
