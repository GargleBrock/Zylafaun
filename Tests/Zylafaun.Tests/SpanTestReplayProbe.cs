using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, untracked (2026-11-12): replays Apply to Span on a saved composition with a
/// stored agent and prints every channel's notes in a range of bars. Runs only when
/// SPAN_REPLAY_FILE is set. SPAN_REPLAY_AGENT, _SEED, _BARS (span length in bars), _FROM, _TO, _OUT.
/// </summary>
public class SpanTestReplayProbe
{
    [Fact]
    public void Replay()
    {
        string? file = Environment.GetEnvironmentVariable("SPAN_REPLAY_FILE");
        if (string.IsNullOrEmpty(file)) return;
        string agentName = Environment.GetEnvironmentVariable("SPAN_REPLAY_AGENT") ?? "11-7-1";
        long seed = long.Parse(Environment.GetEnvironmentVariable("SPAN_REPLAY_SEED") ?? "7");
        int bars = int.Parse(Environment.GetEnvironmentVariable("SPAN_REPLAY_BARS") ?? "30");
        int from = int.Parse(Environment.GetEnvironmentVariable("SPAN_REPLAY_FROM") ?? "1");
        int to = int.Parse(Environment.GetEnvironmentVariable("SPAN_REPLAY_TO") ?? "30");
        string outPath = Environment.GetEnvironmentVariable("SPAN_REPLAY_OUT") ?? "span-replay.md";

        ulong w = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var score = CompositionFileService.Load(file).Composition;
        var agent = CounterpointAgentLibrary.Instance.All.First(a => a.Name == agentName);
        var sb = new StringBuilder();
        sb.AppendLine($"agent {agent.Name}; soggetto source {agent.PlanSettings?.SoggettoSource}; seed {seed}; span bars 1-{bars}");
        bool capture = Environment.GetEnvironmentVariable("SPAN_REPLAY_ANNOTATIONS") != "off";
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int firstBar = int.Parse(Environment.GetEnvironmentVariable("SPAN_REPLAY_FIRST") ?? "1");
        string? soggettoName = Environment.GetEnvironmentVariable("SPAN_REPLAY_SOGGETTO");
        sb.AppendLine("assets: " + string.Join(" | ", Zylafaun.Services.MelodyAssetManager.Instance.GetAll().Where(a => a.Recipe is not null && a.BarKind != Zylafaun.Services.Generators.GregorianChant.SurfaceBarKind.Ametric).Select(a => a.ResourceNameId).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).Take(40)));
        var soggetto = string.IsNullOrEmpty(soggettoName) ? null : Zylafaun.Services.MelodyAssetManager.Instance.Get(soggettoName);
        if (soggetto is not null)
        {
            var src = CounterpointAgentApplication.SoggettoSourceOf(soggetto, CounterpointModeReader.ModeOver(score, new ChrononSpan(0, 1), out _)!);
            sb.AppendLine($"soggetto asset {soggettoName}: moved {src.MovedSemitones}; notes " + string.Join(" ", src.Events.Select(e => e.Pitch)));
        }
        var outcome = CounterpointAgentApplication.Apply(score, new ChrononSpan((ulong)(firstBar - 1) * w, (ulong)bars * w), agent, seed, captureAnnotations: capture, soggettoAsset: soggetto);
        sb.AppendLine($"annotations {capture}: {clock.Elapsed.TotalMilliseconds:0} ms");
        sb.AppendLine($"success {outcome.Success}: {outcome.Message}");

        foreach (var ch in score.GetSurfaceChannelsByScoreOrder())
        {
            sb.AppendLine($"## channel {ch.ChannelIndex} '{score.GetChannelMetadata(ch.ChannelIndex)?.Name}'");
            var notes = score.Measures
                .Select(m => m.GetChannelBar(ch.ChannelIndex))
                .Where(b => b is not null)
                .SelectMany(b => b!.Events.OfType<ZyNote>())
                .OrderBy(n => n.AbsoluteStartTime);
            foreach (var n in notes)
            {
                double startBar = 1 + (double)n.AbsoluteStartTime / w;
                double endBar = startBar + (double)n.MetricChronons / w;
                if (endBar <= from || startBar >= to + 1) continue;
                sb.AppendLine($"  bar {startBar:0.000} to {endBar:0.000}  midi {n.MidiNoteNum}");
            }
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}
