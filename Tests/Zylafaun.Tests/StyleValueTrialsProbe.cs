using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (STYLE_TRIALS_OUT set), 2026-12-31: the same pieces composed in one
/// process with many different sets of a style's values, each set in a folder of its own, one text
/// file a piece, one line a note: voice|start|length|pitch, in crotchets.
///   STYLE_TRIALS_OUT     the folder
///   STYLE_TRIALS_STYLE   the style (default Gesualdo)
///   STYLE_TRIALS_SETS    a file, one set a line: name|pieces|path=value;path=value
///                        pieces: "Dorian 1,Aeolian 5", or empty for STYLE_TRIALS_PIECES
///   STYLE_TRIALS_PIECES  the pieces of a set that names none
///   STYLE_TRIALS_ALWAYS  path=value;..., put in force in every set as well
///   STYLE_TRIALS_SECONDS a piece (default 60); STYLE_TRIALS_AT_ONCE pieces at one time (default 30)
/// report.txt holds one line a piece: set|piece|finished or not|seconds|values not read.
/// </summary>
public class StyleValueTrialsProbe
{
    private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";

    [Fact]
    public void Compose()
    {
        string outPath = Env("STYLE_TRIALS_OUT");
        if (outPath.Length == 0) return; // by-hand probe: suite self-skip
        string style = Env("STYLE_TRIALS_STYLE") is { Length: > 0 } s ? s : StyleLibrary.Gesualdo;
        double seconds = double.TryParse(Env("STYLE_TRIALS_SECONDS"), NumberStyles.Float, CultureInfo.InvariantCulture, out double sec) ? sec : 60;
        int atOnce = int.TryParse(Env("STYLE_TRIALS_AT_ONCE"), out int a) ? a : 30;
        var always = Pairs(Env("STYLE_TRIALS_ALWAYS"));
        var jobs = File.ReadAllLines(Env("STYLE_TRIALS_SETS")).Where(l => l.Trim().Length > 0).Select(l => l.Split('|', 3))
            .SelectMany(l => (l[1].Trim().Length > 0 ? l[1] : Env("STYLE_TRIALS_PIECES")).Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => (Set: l[0].Trim(), Piece: p.Trim(), Values: always.Concat(Pairs(l.Length > 2 ? l[2] : "")).ToList()))).ToArray();
        Directory.CreateDirectory(outPath);
        var agent = CounterpointStyleAgentDefinition.CreateNew("Style trial agent",
            new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
        with
        {
            RealizationManner = "StyleApproximation",
            DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
            StyleLabel = style,
            StyleYear = style == StyleLibrary.Gesualdo ? 1595 : 1575,
            UsesStylePresets = true,
            PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
        };
        var report = new string[jobs.Length];
        // STYLE_TRIALS_PALESTRINA_RULES=1: the rules fitted to Palestrina's formula cadences in force too.
        JointVoiceSearchEngine.ProbeFormulaChordRulesInEveryStyle = Env("STYLE_TRIALS_PALESTRINA_RULES") == "1";
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            Parallel.ForEach(Partitioner.Create(Enumerable.Range(0, jobs.Length), EnumerablePartitionerOptions.NoBuffering),
                new ParallelOptions { MaxDegreeOfParallelism = atOnce }, i =>
            {
                var (set, name, values) = jobs[i];
                var clock = System.Diagnostics.Stopwatch.StartNew();
                int notRead = 0;
                string told;
                string formulas = "";
                // "Fitting=second,fourth,fifth,held,through,step,any,fourth held after,fifth held after": the figures a style's own formulas are drawn by.
                CadenceFormulaPlanner.ProbeFitting = null;
                if (values.FirstOrDefault(v => v.Key == "Fitting").Value is { } fitting)
                {
                    var g = fitting.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    CadenceFormulaPlanner.ProbeFitting = new CadenceFormulaFitting(g[0], g[1], g[2], g[3], g[4], g[5], g[6] > 0, g[7], g[8]);
                    values = values.Where(v => v.Key != "Fitting").ToList();
                }
                var noneFits = new List<string>();
                CadenceFormulaPlanner.ProbeNoFormulaFits = noneFits.Add;
                var plannedFormulas = new List<string>();
                CadenceFormulaPlanner.ProbeFormulaPlanned = plannedFormulas.Add;
                string opens = "";
                MultiVoiceComposer.ProbePieceOpening = t => opens = $"opens {t.Manner} {string.Join('/', t.Waits)} led {(t.LedByThePoint ? 1 : 0)} notkept {t.NotKept} first {string.Join('/', (t.FirstNotes ?? System.Array.Empty<int?>()).Select(n => n?.ToString() ?? "-"))} stated {string.Join('/', (t.Stated ?? System.Array.Empty<int?>()).Select(n => n?.ToString() ?? "-"))}";
                var heldNotes = new List<string>();
                JointVoiceSearchEngine.ProbeRelief = Env("STYLE_TRIALS_HELD") == "1" ? said => heldNotes.Add("RELIEF " + string.Join(" ", said.Split('|')).Replace(";", ",")) : null;
                JointVoiceSearchEngine.ProbeHeldOverTheArrival = Env("STYLE_TRIALS_HELD") == "1" ? said => { if (said.StartsWith("AFTER THE SEARCH", System.StringComparison.Ordinal)) heldNotes.Add(said[18..]); } : null;
                MultiVoiceComposer.ProbeSeedIncrementTrace = Env("STYLE_TRIALS_HELD") == "1" ? said => heldNotes.Add($"{clock.Elapsed.TotalSeconds:0} s: {said}") : null;
                MultiVoiceComposer.ProbeCadenceFormulas = t => formulas = string.Create(CultureInfo.InvariantCulture,
                    $"cadences {t.Cadences} planned {t.Planned} three {t.PlannedWithThreeVoices} other {t.OtherKind} end {t.PieceEnd} lowest {t.LowestVoiceNotOnTheGoal} notdrawn {t.NotDrawn} held {t.AVoiceHeld} nofit {t.NoFormulaFits} moved {t.RisingVoiceMoved} kinds {string.Join('/', t.ByKind ?? Array.Empty<int>())} place {string.Join('/', t.ByPlace)} resting {t.HeldVoicesResting} entry {t.HeldVoicesSingingAnEntry} cadenceplan {t.HeldVoicesInAnotherCadencePlan}");
                try
                {
                    int space = name.LastIndexOf(' ');
                    string mode = name[..space]; long seed = long.Parse(name[(space + 1)..], CultureInfo.InvariantCulture);
                    using var scope = StyleLibrary.Current.ComposeWithStoredValues(style, values, out notRead);
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                        agent, seed, Mode: SignatureOf(mode), Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false)));
                    if (result.Success && result.Piece is { } piece)
                    {
                        told = "finished";
                        double crotchet = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0;
                        var text = new StringBuilder();
                        var voices = piece.Voices.Select(v => (v.Name, Events: (IReadOnlyList<VoiceEvent>)v.Events)).ToList();
                        if (piece.CantusFirmus.Count > 0) voices.Insert(0, ("Cantus voice", piece.CantusFirmus));
                        foreach (var (voice, events) in voices)
                            foreach (var e in events.OrderBy(e => e.StartChronons))
                                text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                    $"{voice}|{e.StartChronons / crotchet:0.######}|{e.LengthChronons / crotchet:0.######}|{e.Pitch}"));
                        string folder = Path.Combine(outPath, set);
                        Directory.CreateDirectory(folder);
                        File.WriteAllText(Path.Combine(folder, name + ".txt"), text.ToString());
                    }
                    else told = "not finished: " + result.Message.Split('\n')[0].Trim();
                }
                catch (Exception ex) { told = $"FAULT {ex.GetType().Name} {ex.Message.Split('\n')[0]}"; }
                report[i] = string.Create(CultureInfo.InvariantCulture, $"{set}|{name}|{told}|{clock.Elapsed.TotalSeconds:0.0}|{notRead}|{formulas}|{string.Join(";", noneFits)}|{string.Join(";", plannedFormulas)}|{string.Join(";", heldNotes)}|{opens}");
                MultiVoiceComposer.ProbePieceOpening = null;
                MultiVoiceComposer.ProbeCadenceFormulas = null;
            });
        }
        finally { CounterpointPlanSettings.Current = planBefore; }
        File.WriteAllLines(Path.Combine(outPath, "report.txt"), report);

        static List<KeyValuePair<string, string>> Pairs(string text) => text.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Split('=', 2)).Select(p => new KeyValuePair<string, string>(p[0].Trim(), p[1].Trim())).ToList();
    }

    private static PolyphonyModeSignature SignatureOf(string mode)
    {
        bool plagal = mode.StartsWith("Hypo", StringComparison.Ordinal);
        string bare = plagal ? char.ToUpperInvariant(mode[4]) + mode[5..] : mode;
        var ambitus = plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic;
        return bare switch
        {
            "Dorian" => new(1, 0, PolyphonyMode.Dorian, ambitus),
            "Phrygian" => new(2, 0, PolyphonyMode.Phrygian, ambitus),
            "Lydian" => new(3, 0, PolyphonyMode.Lydian, ambitus),
            "Mixolydian" => new(4, 0, PolyphonyMode.Mixolydian, ambitus),
            "Aeolian" => new(5, 0, PolyphonyMode.Aeolian, ambitus),
            "Ionian" => new(0, 0, PolyphonyMode.Ionian, ambitus),
            _ => throw new InvalidOperationException($"'{mode}' is not one of the twelve modes."),
        };
    }
}
