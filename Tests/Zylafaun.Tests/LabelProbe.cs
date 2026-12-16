using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Analysis.Cogency;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Designs;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (LABEL_PROBE_OUT = a folder): deploys one of his saved
/// agents (LABEL_PROBE_AGENT, default Xooon, read from the app's own agent library under
/// the user profile's local application data) at one seed (LABEL_PROBE_SEED, default 5433)
/// with the annotation capture on, and writes the assembled piece as a .zycomp file in that
/// folder, so the per-note roles and charges can be read back exactly as the Annotations
/// tab reads them — his 2026-11-05 "look at the annotations in measures 51 and 52". The
/// seed's piece changes with the engine; the point is to read the labels of whatever piece
/// the current engine writes.
/// </summary>
public class LabelProbe
{
    [Fact]
    public void WriteOneAnnotatedPiece()
    {
        string? outDir = Environment.GetEnvironmentVariable("LABEL_PROBE_OUT");
        if (string.IsNullOrEmpty(outDir)) return; // by-hand probe: suite self-skip
        string agentName = Environment.GetEnvironmentVariable("LABEL_PROBE_AGENT") ?? "Xooon";
        long seed = long.TryParse(Environment.GetEnvironmentVariable("LABEL_PROBE_SEED"), out long s) ? s : 5433;
        int limitSeconds = int.TryParse(Environment.GetEnvironmentVariable("LABEL_PROBE_SECONDS"), out int ls) && ls > 0 ? ls : 300;

        string libraryDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Zylafaun", "CounterpointAgents");
        var library = new CounterpointAgentLibrary(libraryDir);
        var agent = library.All.FirstOrDefault(a => string.Equals(a.Name, agentName, StringComparison.OrdinalIgnoreCase));
        Assert.True(agent is not null, $"no agent named '{agentName}' in {libraryDir}");

        var result = CounterpointAgentDeployment.Deploy(
            new InMemoryBlackboard(), agent!, seed,
            suppliedCantusFirmus: null,
            new GregorianCantusFirmusCommissioner(),
            traceRecorder: null,
            timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(limitSeconds), _ => false),
            captureAnnotations: true);
        Directory.CreateDirectory(outDir);
        if (!result.Success || result.Assembled is null)
        {
            File.WriteAllText(Path.Combine(outDir, $"{seed} failed.txt"),
                $"{result.DeadEnd?.Cause.ToString() ?? "failed"}: {result.Message}");
            return;
        }
        string? path = new AuditCompositionFileStore(outDir).Save(result.Assembled.Composition, $"{seed} · {agent!.Name}");
        Assert.True(path is not null, "the companion file was not written");
    }
}
