using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (CANTUS_RHYTHM_MELODY a stored melody's name, _AGENT a stored
/// agent's name, _SEEDS how many, _OUT), 2026-11-13: the Audit's deployment on a chant melody
/// with its rhythm KEPT as written (the semibreve rule, C12, not applied), to measure whether
/// the search finds a way against a cantus firmus moving in quavers.
/// </summary>
public class CantusRhythmKeptProbe
{
    [Fact]
    public void Measure()
    {
        string? melodyName = Environment.GetEnvironmentVariable("CANTUS_RHYTHM_MELODY");
        if (string.IsNullOrEmpty(melodyName)) return;
        string agentName = Environment.GetEnvironmentVariable("CANTUS_RHYTHM_AGENT") ?? melodyName;
        int seeds = int.Parse(Environment.GetEnvironmentVariable("CANTUS_RHYTHM_SEEDS") ?? "16");
        string outPath = Environment.GetEnvironmentVariable("CANTUS_RHYTHM_OUT") ?? "cantus-rhythm.md";
        ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        bool commission = melodyName == "(commission)";
        var stored = commission ? Zylafaun.Services.MelodyAssetManager.Instance.GetAll().First(a => a.Recipe is not null) : Zylafaun.Services.MelodyAssetManager.Instance.Get(melodyName)!;
        var agent = CounterpointAgentLibrary.Instance.All.First(a => a.Name == agentName);
        string? treatmentName = Environment.GetEnvironmentVariable("CANTUS_RHYTHM_TREATMENT");
        var kept = CantusFirmusAsWritten.Keep(stored, string.IsNullOrEmpty(treatmentName)
            ? null : Enum.Parse<ShortCantusNoteTreatment>(treatmentName)).Melody;
        var events = MultiVoiceComposer.ReadCfEvents(kept);
        var sb = new StringBuilder();
        sb.AppendLine($"melody '{melodyName}': {events.Count} notes, {stored.TotalChronons / (double)w:0.##} bars as written; "
            + $"shortest {events.Min(e => e.LengthChronons) / (double)w:0.###} of a whole note; agent '{agent.Name}'");
        var normal = CantusFirmusSemibreveNormalizer.Normalize(stored);
        sb.AppendLine($"under the semibreve rule: {normal.TotalChronons / (double)w:0.##} bars");

        var lines = new string[seeds];
        Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = 32 }, i =>
        {
            long seed = i + 1;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string line;
            try
            {
                var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(),
                    new CounterpointRequest(agent, seed, GivenMelody: commission ? null : kept,
                        Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(90), _ => false),
                        CaptureAnnotations: false));
                line = result.Success
                    ? $"seed {seed}: WRITTEN in {clock.Elapsed.TotalSeconds:0.0} s; {result.Assembled!.Composition.Measures.Count} bars; cantus shortest {result.Piece!.CantusFirmus.Min(e => e.LengthChronons) / (double)w:0.###}, commonest {result.Piece.CantusFirmus.GroupBy(e => e.LengthChronons).OrderByDescending(g => g.Count()).First().Key / (double)w:0.###} of a whole note; {result.Message}"
                    : $"seed {seed}: not written in {clock.Elapsed.TotalSeconds:0.0} s; "
                      + (result.DeadEnd is { } d
                          ? $"{d.Cause} at bar {d.OnsetChronons / (double)w + 1:0.00}, voice {d.VoiceName}; "
                          : "")
                      + result.Message.Split('\n')[0];
            }
            catch (Exception ex)
            {
                line = $"seed {seed}: THREW {ex.GetType().Name}: {ex.Message.Split('\n')[0]}";
            }
            lines[i] = line;
        });
        foreach (var l in lines) sb.AppendLine(l);
        File.WriteAllText(outPath, sb.ToString());
    }
}
