using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// D508 seventh amendment, run by hand (GIVEN_UP_PROBE_OUT set; _SEEDS, default 6; _SECONDS
/// per piece, default 60): pieces composed headlessly, and in each the entries and closes the
/// tree records as given up set against the search's own account of the piece it emitted, the
/// Inspector lines "Imitation entry losses" (entries) and "D124 cadence tags" (closes). Eighth
/// amendment: the closes' planned notes, and those written at their planned pitch, against the
/// same cadence line; the entries recorded as not all at their planned pitch beside the
/// search's count of tones "not realized as planned".
/// </summary>
public class GivenUpEntriesAndClosesProbe
{
    private static CounterpointStyleAgentDefinition Agent()
    {
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        var unit = new TextureUnitEntry("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1);
        return CounterpointStyleAgentDefinition.CreateNew("given-up probe", new List<TextureUnitEntry> { unit }) with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = preset.DissonanceMethodId,
            StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
            StyleYear = 1570,
            UsesStylePresets = true,
            RuleWeightValues = new Dictionary<string, double>(StringComparer.Ordinal),
        };
    }

    [Fact]
    public void Measure()
    {
        string? outPath = Environment.GetEnvironmentVariable("GIVEN_UP_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        int seeds = int.TryParse(Environment.GetEnvironmentVariable("GIVEN_UP_PROBE_SEEDS"), out int s) ? s : 6;
        int seconds = int.TryParse(Environment.GetEnvironmentVariable("GIVEN_UP_PROBE_SECONDS"), out int sec) && sec > 0 ? sec : 60;

        var console = Console.Out;
        var captured = new StringWriter();
        Console.SetOut(TextWriter.Synchronized(captured));
        var rows = new string[seeds];
        try
        {
            // One piece at a time: the Inspector lines of one piece must not mix with another's.
            for (int seed = 1; seed <= seeds; seed++)
            {
                captured.GetStringBuilder().Clear();
                // The planned notes of the closes, and those written at their planned pitch,
                // last composition only.
                int plannedPins = 0, writtenPins = 0;
                GenerationRecordWriter.ProbeCloseJudged = (planned, written) =>
                {
                    if (planned < 0) plannedPins = writtenPins = 0;
                    else { plannedPins += planned; writtenPins += written; }
                };
                var result = CounterpointAgentDeployment.Deploy(
                    new InMemoryBlackboard(), Agent(), seed,
                    suppliedCantusFirmus: null,
                    new GregorianCantusFirmusCommissioner(),
                    timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false),
                    captureAnnotations: false);
                string log = captured.ToString();
                if (!result.Success || result.Piece?.StructureTree is not { } tree)
                {
                    rows[seed - 1] = $"seed {seed}: not solved";
                    continue;
                }
                var records = Records(tree).ToList();
                int entries = records.Count(r => r.EntersWithSubject);
                int entriesDropped = records.Count(r => r.EntryDropped);
                int entriesChanged = records.Count(r => r.EntryNotAllAtPlannedPitch);
                int closes = records.Count(r => r.PartInClose is not null);
                int closesDropped = records.Count(r => r.CloseNotesPlanned > 0 && r.CloseNotesAtPlannedPitch == 0);
                int closesPartly = records.Count(r => r.CloseNotesAtPlannedPitch > 0 && r.CloseNotesAtPlannedPitch < r.CloseNotesPlanned);

                // The last emission's lines are the piece's.
                int lastTags = log.LastIndexOf("D124 statement tags", StringComparison.Ordinal);
                string tail = lastTags >= 0 ? log[lastTags..] : "";
                var losses = Regex.Match(tail, @"Imitation entry losses: (\d+) entry");
                string engineLosses = losses.Success ? losses.Groups[1].Value : "0";
                var statementUnrealized = Regex.Match(tail, @"D124 statement tags:[^\r\n]*?(\d+) not realized as planned");
                string tonesUnrealized = statementUnrealized.Success ? statementUnrealized.Groups[1].Value : "0";
                var cadenceLine = Regex.Matches(log, @"D124 cadence tags: [^\r\n]*").Cast<Match>().LastOrDefault()?.Value ?? "(no cadence line)";

                // The search's own close counts: X of Y tagged (Y counts the parts not given up),
                // A in abandoned plans. Every planned note is Y + A, and those written X.
                int Number(string pattern) => Regex.Match(cadenceLine, pattern) is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;
                int tagged = Number(@"tags: (\d+) of"), notGivenUp = Number(@"of (\d+) planned"), inAbandoned = Number(@"(\d+) in abandoned");
                bool closesAgree = writtenPins == tagged && plannedPins == notGivenUp + inAbandoned;

                rows[seed - 1] = $"seed {seed}: entries planned {entries}, recorded given up {entriesDropped}, "
                    + $"the search's losses {engineLosses}, recorded not all at planned pitch {entriesChanged} "
                    + $"(the search's tones not realized as planned {tonesUnrealized}) | closes planned {closes}, "
                    + $"recorded none written {closesDropped}, partly written {closesPartly}; planned notes {plannedPins}, "
                    + $"written at planned pitch {writtenPins} | {cadenceLine}"
                    + (entriesDropped.ToString() == engineLosses ? "" : "   <-- ENTRIES DIFFER")
                    + (closesAgree ? "" : "   <-- CLOSES DIFFER");
            }
        }
        finally
        {
            Console.SetOut(console);
            GenerationRecordWriter.ProbeCloseJudged = null;
        }
        File.WriteAllLines(outPath, rows);
    }

    /// <summary>Run by hand (GIVEN_UP_LIST_FILE a saved piece, GIVEN_UP_LIST_OUT the list):
    /// every voice's phrase of the piece's tree with its Contents lines about the plan.</summary>
    [Fact]
    public void List()
    {
        string? file = Environment.GetEnvironmentVariable("GIVEN_UP_LIST_FILE");
        string? outPath = Environment.GetEnvironmentVariable("GIVEN_UP_LIST_OUT");
        if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(outPath)) return;
        var root = new CompositionFormTreeRoot("piece",
            Zylafaun.Services.Serialization.CompositionFileService.Load(file).Composition.GenerativeTree!).RootNode;
        var lines = new List<string>();
        foreach (var voice in CantusTrunk.VoicesOf(root))
            foreach (var phrase in voice.PhraseNodes.Where(p => p.PhraseRecord is not null))
            {
                var r = phrase.PhraseRecord!;
                // GIVEN_UP_LIST_SECTION n: every voice's phrase of section n, given up or not.
                bool closeShort = r.CloseNotesAtPlannedPitch < r.CloseNotesPlanned;
                bool listed = int.TryParse(Environment.GetEnvironmentVariable("GIVEN_UP_LIST_SECTION"), out int only)
                    ? r.Section == only
                    : r.EntryDropped || r.EntryNotAllAtPlannedPitch || closeShort;
                if (!listed) continue;
                lines.Add($"{voice.Name} / {phrase.Name}: section {r.Section}"
                    + (r.EntryDropped ? ", ENTRY GIVEN UP" : "") + (r.EntryNotAllAtPlannedPitch ? ", ENTRY NOT ALL AT PLANNED PITCH" : "")
                    + (closeShort ? $", CLOSE ({r.PartInClose}) {r.CloseNotesAtPlannedPitch} OF {r.CloseNotesPlanned}" : ""));
                foreach (var line in TreeNodeContents.Describe(root, phrase, null).Split('\n'))
                    if (line.Contains("entry", StringComparison.OrdinalIgnoreCase) || line.Contains("close", StringComparison.OrdinalIgnoreCase)
                        || line.StartsWith("Made from", StringComparison.Ordinal) || line.StartsWith("Enters", StringComparison.Ordinal))
                        lines.Add("    " + line.TrimEnd());
            }
        File.WriteAllLines(outPath, lines);
    }

    private static IEnumerable<VoicePhraseRecord> Records(DeepStructureNode node)
    {
        if (node.PhraseRecord is { } record) yield return record;
        foreach (var child in node.Children)
            foreach (var r in Records(child)) yield return r;
    }
}
