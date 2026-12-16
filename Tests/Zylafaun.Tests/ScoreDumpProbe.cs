using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Serialization;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (SCORE_DUMP_FILE a saved composition, SCORE_DUMP_FROM and _TO
/// bar numbers, SCORE_DUMP_OUT the output), 2026-11-13: prints every channel's notes and
/// rests in a range of bars, so a place he reports by bar number can be read exactly.
/// </summary>
public class ScoreDumpProbe
{
    [Fact]
    public void Dump()
    {
        string? file = Environment.GetEnvironmentVariable("SCORE_DUMP_FILE");
        if (string.IsNullOrEmpty(file)) return;
        int from = int.Parse(Environment.GetEnvironmentVariable("SCORE_DUMP_FROM") ?? "1");
        int to = int.Parse(Environment.GetEnvironmentVariable("SCORE_DUMP_TO") ?? "4");
        string outPath = Environment.GetEnvironmentVariable("SCORE_DUMP_OUT") ?? "score-dump.md";
        string[] names = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "G#", "A", "Bb", "B" };

        var score = CompositionFileService.Load(file).Composition;
        var sb = new StringBuilder();
        sb.AppendLine($"{Path.GetFileName(file)}: {score.Measures.Count} bars");
        foreach (var ch in score.GetSurfaceChannelsByScoreOrder())
        {
            sb.AppendLine($"## channel {ch.ChannelIndex} '{score.GetChannelMetadata(ch.ChannelIndex)?.Name}'");
            foreach (var measure in score.Measures.Where(m => m.MeasureNumber >= from && m.MeasureNumber <= to))
            {
                var bar = measure.GetChannelBar(ch.ChannelIndex);
                if (bar is null) continue;
                foreach (var e in bar.Events.OrderBy(e => e.StartTime))
                {
                    double beat = 1 + 4.0 * e.StartTime / measure.Duration;
                    double beats = 4.0 * (e.MetricChronons ?? 0UL) / measure.Duration;
                    string what = e switch
                    {
                        ZyNote n => $"{names[((n.MidiNoteNum % 12) + 12) % 12]}{n.MidiNoteNum / 12 - 1} ({n.MidiNoteNum})"
                            + (n.Tie != TieFlags.None ? $" tie {n.Tie}" : "")
                            + (n.Annotation is { } a ? $" | bound by {a.Binding}, shape {a.ShapeDrawn}, tension {a.TensionAtAdmission:0.0} of {a.TensionCeiling:0.0}, charges: " + string.Join("; ", a.Charges.Select(c => $"{c.RuleId} {c.Penalty:0.#}{(c.AgainstHeldTone ? " (against a held tone)" : "")}")) : ""),
                        ZyRest => "rest",
                        _ => e.GetType().Name,
                    };
                    sb.AppendLine($"  bar {measure.MeasureNumber} beat {beat:0.##}, {beats:0.##} beat(s): {what}");
                }
            }
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}
