using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (RECORDED_RUN_NAME set): replays one Asset Testing
/// record — the frozen agent it carries, its plan settings and its seed, the corpus
/// cantus commissioner as the studio uses it — and writes to RECORDED_RUN_OUT the
/// outcome, every voice's rests, and every Inspector line the composer logged, so a
/// question about a piece he heard can be answered from the composer's own account.
/// RECORDED_RUN_DIR names the Asset Testing folder (default: the app's own);
/// RECORDED_RUN_SECONDS the time allotment (default 120); RECORDED_RUN_SEED replays
/// the record's agent at another seed.
/// </summary>
public class RecordedRunReplayProbe
{
    [Fact]
    public void ReplayRecordedRun()
    {
        string? name = Environment.GetEnvironmentVariable("RECORDED_RUN_NAME");
        if (string.IsNullOrEmpty(name)) return;
        string outPath = Environment.GetEnvironmentVariable("RECORDED_RUN_OUT") ?? "recorded-run.txt";
        string dir = Environment.GetEnvironmentVariable("RECORDED_RUN_DIR")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Zylafaun", "AssetTesting");
        int seconds = int.TryParse(Environment.GetEnvironmentVariable("RECORDED_RUN_SECONDS"), out int s) && s > 0 ? s : 120;

        var record = new AssetTestingRegistry(dir).GetAll()
            .FirstOrDefault(r => r.Name.StartsWith(name, StringComparison.Ordinal));
        Assert.NotNull(record);
        Assert.NotNull(record!.Agent);
        var agent = record.Agent!.ToDefinition();
        long seed = record.Composition.Seed;
        // RECORDED_RUN_SEED: the same frozen agent at another seed (a failed attempt
        // leaves no record of its own; the next seed of a recorded one replays it).
        if (long.TryParse(Environment.GetEnvironmentVariable("RECORDED_RUN_SEED"), out long seedOverride))
            seed = seedOverride;

        var savedPlan = CounterpointPlanSettings.Current;
        if (agent.PlanSettings is { } plan) CounterpointPlanSettings.Current = plan;
        var console = Console.Out;
        var captured = new StringWriter();
        Console.SetOut(captured);
        CounterpointAgentDeployment.DeploymentResult result;
        try
        {
            result = CounterpointAgentDeployment.Deploy(
                new InMemoryBlackboard(), agent, seed,
                suppliedCantusFirmus: null,
                new GregorianCantusFirmusCommissioner(),
                timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false),
                captureAnnotations: false);
        }
        finally
        {
            Console.SetOut(console);
            CounterpointPlanSettings.Current = savedPlan;
        }

        var sb = new StringBuilder();
        sb.AppendLine($"record {record.Name}, seed {seed}: "
            + (result.Success ? "SOLVED" : $"dead end {result.DeadEnd?.Cause} at {result.DeadEnd?.VoiceName} onset {result.DeadEnd?.OnsetIndex}"));
        sb.AppendLine(result.Message);
        if (result.Piece is { } piece)
        {
            long bar = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
            double beat = bar / 4.0;
            string Place(long t) => $"bar {t / bar + 1} beat {(t % bar) / beat + 1:0.##}";
            void Rests(string voiceName, System.Collections.Generic.IEnumerable<VoiceEvent> events)
            {
                long end = 0;
                var gaps = new System.Collections.Generic.List<string>();
                foreach (var e in events.OrderBy(e => e.StartChronons))
                {
                    if (e.StartChronons > end)
                        gaps.Add($"{Place(end)} to {Place(e.StartChronons)} ({(e.StartChronons - end) / beat:0.##} beats)");
                    end = Math.Max(end, e.StartChronons + e.LengthChronons);
                }
                sb.AppendLine($"{voiceName}: rests: {(gaps.Count == 0 ? "none" : string.Join("; ", gaps))}");
            }
            Rests("Cantus", piece.CantusFirmus);
            foreach (var v in piece.Voices) Rests(v.Name, v.Events);
            // C106: every note that names its point of imitation.
            sb.AppendLine("--- point-of-imitation tags");
            var taggedVoices = new List<(string Name, IReadOnlyList<VoiceEvent> Events)> { ("Cantus", piece.CantusFirmus) };
            taggedVoices.AddRange(piece.Voices.Select(v => (v.Name, (IReadOnlyList<VoiceEvent>)v.Events)));
            foreach (var v in taggedVoices)
                foreach (var e in v.Events.OrderBy(e => e.StartChronons))
                {
                    var view = Zylafaun.Services.Generators.Counterpoint.NoteRoles.CounterpointNoteRole.Read(e.Role);
                    if (view?.Entry is not { } tag) continue;
                    sb.AppendLine($"{v.Name} {Place(e.StartChronons)} pitch {e.Pitch}: point {tag.Point}, entry {tag.Ordinal + 1} of {tag.Count}, +{tag.Distance}, {tag.State}"
                        + (tag.FirstAppearance ? ", first appearance" : "") + (tag.PreStatement ? ", pre-statement" : "")
                        + (tag.Refusal != Zylafaun.Services.Generators.Counterpoint.NoteRoles.RefusalCode.None ? $", {tag.Refusal}" : "")
                        + (view.Value.Figure is { } fk ? $", figure {fk} #{view.Value.FigureIndex}" : ""));
                }
        }
        sb.AppendLine("--- Inspector lines");
        sb.Append(captured.ToString());
        File.WriteAllText(outPath, sb.ToString());
    }
}
