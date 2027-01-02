using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Serialization;
using Zylafaun.Services.Styles;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (LASSUS_FIT_OUT set), 2026-12-22, for the fit of Lassus's trusted
/// traits. It composes seeds 1.. in every mode (ruling C152) on the app's own path and writes
/// each finished piece as text, one folder a mode, one line a note: voice|start|length|pitch,
/// start and length in crotchets. The measuring tool that measured Lassus's Masses then reads
/// those folders, so the pieces and the Masses are measured by one method.
///   LASSUS_FIT_OUT      the folder of the set
///   LASSUS_FIT_STYLE    the style of the agent (default Lassus)
///   LASSUS_FIT_SET      path=value;path=value, changes of that style through the Style Library
///   LASSUS_FIT_SETFILE  the same, one a line, from a file (read before LASSUS_FIT_SET)
///   LASSUS_FIT_LIBRARY  a Style Library file whose Palestrina changes are put in force first
///   LASSUS_FIT_MODES    modes separated by ; (default all twelve)
///   LASSUS_FIT_SEEDS    seeds a mode (default 16); LASSUS_FIT_FIRST_SEED the first (default 1); LASSUS_FIT_SECONDS a piece (default 60)
///   LASSUS_FIT_SCORES   a folder: each piece also saved there as a composition
///   LASSUS_FIT_TITLE    words added to the title and the file name of each such composition
///   LASSUS_FIT_VOICES   voices above and below the tenor (default 2,1: a piece of four)
///   LASSUS_FIT_TECHNIQUE  ByLengthPitchTogether (default) or ByRhythmFigureFirst
///   LASSUS_FIT_AGENT    a stored agent whose settings are used (default: a new agent's)
///   LASSUS_FIT_AGENT_NAME  the name the pieces record for their agent, for a piece handed over (default Lassus fit agent)
///   LASSUS_FIT_TRACE    a folder for the search's decisions, one file a piece, one line a decision
///   LASSUS_FIT_TRACE_ONLY  highest: of them only those that could take the top voice's highest note, or follow it
///   LASSUS_FIT_TRACE_CROTCHETS  of them only those whose note begins before this many crotchets of the piece
///   LASSUS_FIT_WINDOWS  1: on each piece's line of the report, each generated voice's range as first drawn
///   LASSUS_FIT_TRIADS   name=value;name=value, other costs of the look ahead for complete triads
///   LASSUS_FIT_ENTRIES  a file: what each piece's planned entries came to, one line a piece
///   LASSUS_FIT_PLANNED  1: beside each piece a file of its planned entries of imitation
///   LASSUS_FIT_CADENCES 1: beside each piece a file of what became of each phrase's cadence plan, and the joins drawn as evaded
///   LASSUS_FIT_IMITATION  name=value;name=value, other values of the imitation planner (test only)
///   LASSUS_FIT_TRIES, LASSUS_FIT_BUDGET   the search's patience with a statement's note, and its work a phrase
///   LASSUS_FIT_AGAIN    four numbers: tries at a place, empty arrivals before the voices go back, bars at a time, bars ahead
///   LASSUS_FIT_RESTTRIES, _RESTBARS, _ANYTRIES, _GOINGS, _NEAR, _OTHER, _OTHERSHARE, _OWNREST   the other numbers of the going back
///   LASSUS_FIT_PIECES   only these pieces: Dorian 2;Aeolian 5
///   LASSUS_FIT_CHOICES  how often the high points are chosen again where a piece is stuck (0: dropped at once)
///   LASSUS_FIT_LIST     a file for the style's values, path | kind | shipped | current
///   LASSUS_FIT_SOURCES  1: beside each piece a file of what fixed each note (cadence, soggetto, nothing)
///   LASSUS_FIT_BEFORE_QUAVERS  a folder: each piece as it stands before its quavers, for QuaverRunsProbe
///   LASSUS_FIT_ABOVE, LASSUS_FIT_BELOW   the free voices above and below the chant voice (else LASSUS_FIT_VOICES)
/// </summary>
public class LassusFitProbe
{
    private static string Env(string name) => Environment.GetEnvironmentVariable(name) ?? "";

    /// <summary>A pitch as the search's trace names it.</summary>
    private static string PitchName(int pitch) => new[] { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" }[pitch % 12] + (pitch / 12 - 1);

    [Fact]
    public void Compose()
    {
        string outPath = Env("LASSUS_FIT_OUT");
        if (outPath.Length == 0) return; // by-hand probe: suite self-skip
        string style = Env("LASSUS_FIT_STYLE") is { Length: > 0 } s ? s : StyleLibrary.Lassus;
        int seeds = int.TryParse(Env("LASSUS_FIT_SEEDS"), out int n) && n > 0 ? n : 16;
        long firstSeed = long.TryParse(Env("LASSUS_FIT_FIRST_SEED"), out long f) && f > 0 ? f : 1;
        double seconds = double.TryParse(Env("LASSUS_FIT_SECONDS"), NumberStyles.Float, CultureInfo.InvariantCulture, out double sec) ? sec : 60;
        string[] modes = Env("LASSUS_FIT_MODES") is { Length: > 0 } m ? m.Split(';')
            : ByLengthPitchTogetherWritingSettings.FittedModes.ToArray();
        var technique = Env("LASSUS_FIT_TECHNIQUE") == "ByRhythmFigureFirst"
            ? WritingTechnique.ByRhythmFigureFirst : WritingTechnique.ByLengthPitchTogether;
        Directory.CreateDirectory(outPath);

        var library = StyleLibrary.Current;
        var planBefore = CounterpointPlanSettings.Current;
        try
        {
            if (Env("LASSUS_FIT_LIBRARY") is { Length: > 0 } libraryFile)
            {
                using var file = JsonDocument.Parse(File.ReadAllText(libraryFile));
                // A value the file names and the program no longer holds is passed over, as the
                // program passes over it (C180 eighth amendment took one out, 2026-12-29).
                var held = library.ValuesOf(StyleLibrary.Palestrina).Select(v => v.Path).ToHashSet(StringComparer.Ordinal);
                foreach (var entry in file.RootElement.GetProperty("Styles").EnumerateArray())
                    if (entry.GetProperty("Style").GetString() == StyleLibrary.Palestrina)
                        foreach (var v in entry.GetProperty("ChangedValues").EnumerateObject())
                            if (held.Contains(v.Name))
                                Change(StyleLibrary.Palestrina, v.Name, v.Value.ToString());
            }
            // LASSUS_FIT_FIGURES: a file of figures the user entered (C204 twenty-second amendment); their weights
            // are set like every other value.
            if (Env("LASSUS_FIT_FIGURES") is { Length: > 0 } figuresFile)
            {
                EnteredFigureLibrary.Current.LoadFrom(figuresFile, mayWrite: false);
                Assert.Null(EnteredFigureLibrary.Current.FileNotRead);
            }
            var pairs = new List<string>();
            if (Env("LASSUS_FIT_SETFILE") is { Length: > 0 } setFile) pairs.AddRange(File.ReadAllLines(setFile));
            pairs.AddRange(Env("LASSUS_FIT_SET").Split(';'));
            foreach (string pair in pairs.Where(p => p.Trim().Length > 0 && !p.StartsWith('#')))
            {
                string[] kv = pair.Split('=', 2);
                Change(OwnerOf(style), kv[0].Trim(), kv[1].Trim());
            }
            if (Env("LASSUS_FIT_LIST") is { Length: > 0 } list)
                File.WriteAllLines(list, library.ValuesOf(OwnerOf(style))
                    .Select(v => string.Create(CultureInfo.InvariantCulture, $"{v.Path} | {v.Kind} | {v.Shipped} | {v.Current}")));

            if (Env("LASSUS_FIT_TRIADS") is { Length: > 0 } costs)
            {
                var given = new CompleteTriadsAheadTable.Costs();
                foreach (string pair in costs.Split(';', StringSplitOptions.RemoveEmptyEntries))
                    typeof(CompleteTriadsAheadTable.Costs).GetProperty(pair.Split('=')[0].Trim())!
                        .SetValue(given, double.Parse(pair.Split('=')[1], CultureInfo.InvariantCulture));
                JointVoiceSearchEngine.ProbeCompleteTriadCosts = given;
            }

            int[] free = Env("LASSUS_FIT_VOICES") is { Length: > 0 } voices ? voices.Split(',').Select(int.Parse).ToArray() : new[] { 2, 1 };
            var agent = CounterpointStyleAgentDefinition.CreateNew(Env("LASSUS_FIT_AGENT_NAME") is { Length: > 0 } called ? called : "Lassus fit agent",
                new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: int.TryParse(Env("LASSUS_FIT_ABOVE"), out int above) ? above : free[0], FreeVoicesBelow: int.TryParse(Env("LASSUS_FIT_BELOW"), out int below) ? below : free[1]) })
            with
            {
                RealizationManner = "StyleApproximation",
                DissonanceMethodId = StyleSettingsPresets.For(style)!.DissonanceMethodId,
                StyleLabel = style,
                StyleYear = style == StyleLibrary.Gesualdo ? 1595 : 1575,
                UsesStylePresets = true,
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = technique },
            };
            if (Env("LASSUS_FIT_AGENT") is { Length: > 0 } storedName)
                agent = agent with { PlanSettings = CounterpointAgentLibrary.Instance.All.First(a => a.Name == storedName).PlanSettings! with { WritingTechnique = technique } };

            if (Env("LASSUS_FIT_IMITATION") is { Length: > 0 } imitation)
            {
                var options = agent.PlanSettings!.Imitation with { };
                foreach (string pair in imitation.Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var property = typeof(Services.Generators.Counterpoint.Imitation.ImitationPlannerOptions).GetProperty(pair.Split('=')[0].Trim())!;
                    property.SetValue(options, Convert.ChangeType(pair.Split('=')[1], property.PropertyType, CultureInfo.InvariantCulture));
                }
                agent = agent with { PlanSettings = agent.PlanSettings! with { Imitation = options } };
            }
            var entryLines = new string[seeds * modes.Length];

            var lines = new string[seeds * modes.Length];
            var clock = System.Diagnostics.Stopwatch.StartNew();
            // One pool over every mode and seed, the pieces handed out one at a time.
            Parallel.ForEach(Partitioner.Create(Enumerable.Range(0, lines.Length), EnumerablePartitionerOptions.NoBuffering),
                new ParallelOptions { MaxDegreeOfParallelism = 30 }, i =>
            {
                string mode = modes[i / seeds];
                long seed = i % seeds + firstSeed;
                if (Env("LASSUS_FIT_PIECES") is { Length: > 0 } pieces && !pieces.Split(';').Contains($"{mode} {seed}")) { lines[i] = $"{mode} seed {seed}: left out"; return; }
                bool plagal = mode.StartsWith("Hypo", StringComparison.Ordinal);
                string bare = plagal ? char.ToUpperInvariant(mode[4]) + mode[5..] : mode;
                var ambitus = plagal ? ModeAmbitus.Plagal : ModeAmbitus.Authentic;
                PolyphonyModeSignature signature = bare switch
                {
                    "Dorian" => new(1, 0, PolyphonyMode.Dorian, ambitus),
                    "Phrygian" => new(2, 0, PolyphonyMode.Phrygian, ambitus),
                    "Lydian" => new(3, 0, PolyphonyMode.Lydian, ambitus),
                    "Mixolydian" => new(4, 0, PolyphonyMode.Mixolydian, ambitus),
                    "Aeolian" => new(5, 0, PolyphonyMode.Aeolian, ambitus),
                    "Ionian" => new(0, 0, PolyphonyMode.Ionian, ambitus),
                    _ => throw new InvalidOperationException($"'{mode}' is not one of the twelve modes."),
                };
                var own = System.Diagnostics.Stopwatch.StartNew();
                // C201: what became of the opening in two pairs, on the piece's line of the report.
                var openingTold = new List<string>();
                MultiVoiceComposer.ProbePairedOpeningTold = openingTold.Add;
                // LASSUS_FIT_PLANNED: each planned entry of the finished piece, one line each:
                // point|voice|start in crotchets|rest before in minims|the planned notes.
                var planned = new StringBuilder();
                if (Env("LASSUS_FIT_PLANNED").Length > 0)
                    MultiVoiceComposer.ProbeImitationRecorded = (points, line, slotOf) =>
                    {
                        double quarter = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0;
                        planned.AppendLine(string.Create(CultureInfo.InvariantCulture, $"line|{string.Join(' ', line.Select(e => (e.StartChronons / quarter).ToString("0.##", CultureInfo.InvariantCulture) + ":" + e.Pitch))}"));
                        foreach (var point in points ?? Array.Empty<Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                            foreach (var entry in point.Entries)
                                planned.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                    $"{point.Phrase + 1}|{slotOf.FirstOrDefault(v => v.Value == entry.Slot).Key}|{line[entry.EntryGivenIndex].StartChronons / quarter:0.##}|{entry.RestMinims}|{string.Join(' ', entry.Pins.OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal).Select(p => (line[p.GivenIndex].StartChronons / quarter).ToString("0.##", CultureInfo.InvariantCulture) + "+" + (entry.Shapes.Any(s => s.GivenIndex == p.GivenIndex && s.Shape == GivenNoteRhythm.RestThenNote) ? 1 : p.AttackOrdinal) + ":" + p.Pitch))}|{string.Join(' ', entry.Pins.OrderBy(p => p.GivenIndex).ThenBy(p => p.AttackOrdinal).Select(p => PlaceOf(entry, p, line, quarter).ToString("0.##", CultureInfo.InvariantCulture) + ":" + p.Pitch))}"));
                    };
                if (Env("LASSUS_FIT_PLANNED").Length > 0) JointVoiceSearchEngine.ProbeEntryLost = why => planned.AppendLine("lost|" + why);
                // And each time the voices could not get past a place, what the search did there ("relief|" lines;
                // "the voices go back" is left out unless LASSUS_FIT_PLANNED is "all").
                if (Env("LASSUS_FIT_PLANNED").Length > 0)
                    JointVoiceSearchEngine.ProbeRelief = what =>
                    {
                        if (Env("LASSUS_FIT_PLANNED") == "all" || !what.StartsWith("the voices go back", StringComparison.Ordinal)) planned.AppendLine("relief|" + what);
                        else planned.AppendLine("back|" + what.Split('|')[1]);
                    };
                // LASSUS_FIT_CLOSE_FIRST: a stuck voice gives up its part of a planned cadence before a statement is given up.
                // LASSUS_FIT_GIVENUP: beside each piece a file of the cadence parts the search gave up, at every
                // attempt: form|role and device|where|what refused the note.
                var givenUp = new List<string>();
                if (Env("LASSUS_FIT_GIVENUP").Length > 0) JointVoiceSearchEngine.ProbeCadencePartGivenUp = givenUp.Add;
                // LASSUS_FIT_GIVENUP=pairs: also each refusal of a cadence's fixed note by the judgment of a pair ("PAIR|" lines).
                if (Env("LASSUS_FIT_GIVENUP") == "pairs") JointVoiceSearchEngine.ProbeCadencePinPairRefused = line => givenUp.Add("PAIR|" + line);
                // LASSUS_FIT_PREPARATION: "prescribed" = the preparation's bar in two minims; "lowest" = only the lowest voice told.
                Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbePreparationRhythmPrescribed = Env("LASSUS_FIT_PREPARATION").Contains("prescribed");
                Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeOnlyTheLowestVoiceToldThePreparation = Env("LASSUS_FIT_PREPARATION").Contains("lowest");
                // LASSUS_FIT_CANTUS_PHRASES: a section begins only where a phrase of the Cantus begins (measuring switch).
                ChantLedPlanBuilder.ProbeSectionsBeginOnlyWithCantusPhrases = Env("LASSUS_FIT_CANTUS_PHRASES").Length > 0;
                JointVoiceSearchEngine.ProbeClosePartBeforeAStatement = Env("LASSUS_FIT_CLOSE_FIRST").Length > 0;
                JointVoiceSearchEngine.ProbeWholeCloseBeforeAStatement = Env("LASSUS_FIT_CLOSE_FIRST") == "whole";
                if (int.TryParse(Env("LASSUS_FIT_TRIES"), out int tries)) JointVoiceSearchEngine.ProbeEntryPinFailureLimit = tries;
                if (double.TryParse(Env("LASSUS_FIT_BUDGET"), NumberStyles.Float, CultureInfo.InvariantCulture, out double budget)) JointVoiceSearchEngine.ProbePhraseBudgetScale = budget;
                if (Env("LASSUS_FIT_AGAIN").Split(',').Select(x => int.TryParse(x, out int n) ? n : -1).ToArray() is { Length: 4 } again)
                    (JointVoiceSearchEngine.TriesAtAPlace, JointVoiceSearchEngine.EmptyArrivalsBeforeGoingBack, JointVoiceSearchEngine.BarsAtATime, JointVoiceSearchEngine.BarsAhead) = (again[0], again[1], again[2], again[3]);
                if (int.TryParse(Env("LASSUS_FIT_RESTTRIES"), out int restTries)) JointVoiceSearchEngine.TriesBeforeARest = restTries;
                if (int.TryParse(Env("LASSUS_FIT_GOINGS"), out int goings)) JointVoiceSearchEngine.GoingsBackBeforeFewerTries = goings;
                if (int.TryParse(Env("LASSUS_FIT_RESTBARS"), out int restBars)) JointVoiceSearchEngine.MostBarsRested = restBars;
                if (double.TryParse(Env("LASSUS_FIT_OWNREST"), NumberStyles.Float, CultureInfo.InvariantCulture, out double ownRest)) JointVoiceSearchEngine.OwnRestWithheldShare = ownRest;
                if (int.TryParse(Env("LASSUS_FIT_CHOICES"), out int choices)) MultiVoiceComposer.HighPointsChosenAgainAtMost = choices;
                if (int.TryParse(Env("LASSUS_FIT_ANYTRIES"), out int anyTries)) JointVoiceSearchEngine.TriesBeforeAnyInterval = anyTries;
                if (double.TryParse(Env("LASSUS_FIT_NEAR"), NumberStyles.Float, CultureInfo.InvariantCulture, out double nearTries)) JointVoiceSearchEngine.NearTries = nearTries;
                string turnsTold = "", quaversTold = "", halvedTold = ""; var turnGivenUp = new List<string>();
                JointVoiceSearchEngine.ProbeChromaticTurnToneGivenUp = why => turnGivenUp.Add(why);
                MultiVoiceComposer.ProbeQuavers = q => quaversTold = $" | quavers in {q.QuickSections} of {q.Sections} sections: {q.One} single, {q.Two} of two, {q.Four} of four, {q.Repeated} repeated";
                string runsTold = "", enteredTold = "";
                MultiVoiceComposer.ProbeEnteredFigures = r => enteredTold += $" | taken up: {r.Select(x => x.Passing).Distinct().Count()} times, {r.Count} statements";
                MultiVoiceComposer.ProbeOrnaments = r => enteredTold += $" | ornaments: {r.Count}";
                MultiVoiceComposer.ProbeQuaverRuns = r => runsTold = $" | runs: {r.Count}, {r.GroupBy(x => x.Passing).Where(g => g.Count() > 1).Sum(g => g.Count())} in {r.GroupBy(x => x.Passing).Count(g => g.Count() > 1)} answered shapes";
                if (Env("LASSUS_FIT_BEFORE_QUAVERS") is { Length: > 0 } before)
                    MultiVoiceComposer.ProbeBeforeQuavers = (lines, also, pitches, sections, halved, pieceSeed) =>
                        QuaverRunsProbe.Keep(Path.Combine(before, $"{mode} seed {seed:000}.json"), lines, also, pitches, sections, halved, pieceSeed);
                MultiVoiceComposer.ProbeHalvedSections = h => halvedTold = $" | halved sections: {h}";
                var increments = new List<string>();
                MultiVoiceComposer.ProbeSeedIncrementTrace = increments.Add;
                MultiVoiceComposer.ProbeChromaticTurns = t => turnsTold = $" | turns: {t.Turned} of {t.FullStops} full stops (not drawn {t.NotDrawn}, chant elsewhere {t.ChantNotOnTheArrivalTone}, no major third {t.NoMajorThird}, a voice free {t.AVoiceIsFree}, too far {t.SecondTriadTooFar}; lowest falls {t.LowestVoiceFalls})";
                // LASSUS_FIT_SOURCES: beside each piece a file of what fixed each note: rank|start|pitch|source.
                var sources = new SortedDictionary<(int Rank, long Start), (int Pitch, string Source)>();
                if (Env("LASSUS_FIT_SOURCES").Length > 0)
                    JointVoiceSearchEngine.ProbeNoteSource = (rank, start, pitch, source) => sources[(rank, start)] = (pitch, source);
                // C207: the heights planned for the top voice, "start end height" a phrase, and its range.
                string heights = "";
                // LASSUS_FIT_DRAWS: beside each piece a file of the piece's last draw of the cadence degrees:
                // the melody's note at the cut|the tone drawn|the tones the note admits.
                var draws = new List<string>();
                if (Env("LASSUS_FIT_DRAWS").Length > 0)
                    CadenceDegreeDraw.ProbeDrawn = (cuts, modeOfThePiece, tones) =>
                    {
                        draws.Clear();
                        for (int k = 0; k < cuts.Count; k++)
                            draws.Add($"{cuts[k]}|{tones[k]}|{(cuts[k] < 0 ? "" : string.Join(' ', CadenceDegreeDraw.Candidates(cuts[k], modeOfThePiece)))}");
                    };
                // LASSUS_FIT_CADENCES: each part of each phrase's cadence plan at the end of the last finished
                // search, and the seam plans of the last attempt (a join's cadence drawn as evaded).
                var cadenceOutcomes = new List<JointVoiceSearchEngine.CadencePlanOutcome>();
                IReadOnlyList<Services.Generators.Counterpoint.Texture.SeamPlanEntry>? seamsPlanned = null;
                if (Env("LASSUS_FIT_CADENCES").Length > 0)
                {
                    JointVoiceSearchEngine.ProbeCadencePlanOutcome = cadenceOutcomes.Add;
                    MultiVoiceComposer.ProbeSeamPlans = planned => seamsPlanned = planned;
                }
                string highestName = "?", windowsTold = "";
                MultiVoiceComposer.ProbeHighPoints = (voices, phrases) =>
                {
                    // LASSUS_FIT_WINDOWS: on the piece's line of the report, each generated voice's range as first drawn.
                    if (windowsTold.Length == 0 && Env("LASSUS_FIT_WINDOWS").Length > 0)
                        windowsTold = " | ranges: " + string.Join("; ", voices.Select(v => $"{v.Name} {v.Window.Lowest}-{v.Window.Highest}"));
                    var planned = voices.FirstOrDefault(v => v.HighestByPhrase is not null);
                    if (planned is not null) highestName = PitchName(planned.Window.Highest);
                    heights = planned is null ? "" : string.Join(Environment.NewLine, phrases.Select((p, k) => string.Create(CultureInfo.InvariantCulture,
                        $"{p.Start / (ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0):0.##} {p.End / (ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0):0.##} {planned.HighestIn(k)} {planned.Window.Lowest} {planned.Window.Highest}")));
                };
                // C206: the cadences at which the top voice was not to close on its highest note.
                var yields = new List<string>();
                Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeTopVoiceYields = yields.Add;
                // LASSUS_FIT_TRACE: every decision of the search, one line each, in this folder; LASSUS_FIT_TRACE_ONLY=highest: those alone
                // that could take the top voice's highest note or come after it.
                bool ofTheHighest = Env("LASSUS_FIT_TRACE_ONLY") == "highest";
                StringBuilder? trace = Env("LASSUS_FIT_TRACE").Length > 0 ? new StringBuilder() : null;
                if (trace is not null)
                {
                    JointVoiceSearchEngine.ProbeDecisionTraceFrom = 0;
                    // LASSUS_FIT_TRACE_CROTCHETS: only the decisions whose note begins before this many crotchets.
                    JointVoiceSearchEngine.ProbeDecisionTraceTo = long.TryParse(Env("LASSUS_FIT_TRACE_CROTCHETS"), out long traceCrotchets)
                        ? traceCrotchets * (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4) : long.MaxValue;
                    JointVoiceSearchEngine.ProbeDecisionTrace = line =>
                    {
                        if (!ofTheHighest || line.Contains($", after {highestName} ", StringComparison.Ordinal) || line.Contains($", after {highestName},", StringComparison.Ordinal)
                            || line.Contains($" {highestName}=", StringComparison.Ordinal)) trace.AppendLine(line);
                    };
                }
                try
                {
                    var result = CounterpointAgentDeployment.Deploy(new InMemoryBlackboard(), new CounterpointRequest(
                        agent, seed, Mode: signature, Commissioner: new GregorianCantusFirmusCommissioner(),
                        TimeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false),
                        // A piece saved to be heard keeps its cadences: the annotation lane marks them from these records.
                        CaptureAnnotations: Env("LASSUS_FIT_SCORES").Length > 0));
                    if (!result.Success || result.Piece is not { } piece)
                    {
                        if (planned.Length > 0) File.WriteAllText(Path.Combine(outPath, $"failed {mode} {seed:000}.txt"), planned.ToString());
                        lines[i] = $"{mode} seed {seed}: NOT written in {own.Elapsed.TotalSeconds:0.0} s; {result.Message.Split('\n')[0]}";
                        return;
                    }
                    entryLines[i] = EntriesOf(mode, seed, piece.StructureTree);
                    double crotchet = ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0;
                    var text = new StringBuilder();
                    var voices = piece.Voices.Select(v => (v.Name, Events: (IReadOnlyList<VoiceEvent>)v.Events)).ToList();
                    if (piece.CantusFirmus.Count > 0) voices.Insert(0, ("Cantus voice", piece.CantusFirmus));
                    foreach (var (name, events) in voices)
                        foreach (var e in events.OrderBy(e => e.StartChronons))
                            text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                                $"{name}|{e.StartChronons / crotchet:0.######}|{e.LengthChronons / crotchet:0.######}|{e.Pitch}"));
                    string folder = Path.Combine(outPath, mode);
                    Directory.CreateDirectory(folder);
                    File.WriteAllText(Path.Combine(folder, $"seed {seed:000}.txt"), text.ToString());
                    if (planned.Length > 0) File.WriteAllText(Path.Combine(folder, $"planned {seed:000}.txt"), planned.ToString());
                    if (heights.Length > 0) File.WriteAllText(Path.Combine(folder, $"heights {seed:000}.txt"), heights);
                    if (draws.Count > 0) File.WriteAllLines(Path.Combine(folder, $"draws {seed:000}.txt"), draws);
                    if (givenUp.Count > 0) File.WriteAllLines(Path.Combine(folder, $"givenup {seed:000}.txt"), givenUp);
                    if (Env("LASSUS_FIT_CADENCES").Length > 0)
                    {
                        int from = 0;
                        for (int at = 1; at < cadenceOutcomes.Count; at++) if (cadenceOutcomes[at].Phrase < cadenceOutcomes[at - 1].Phrase) from = at;
                        var evaded = (seamsPlanned ?? Array.Empty<Services.Generators.Counterpoint.Texture.SeamPlanEntry>()).Where(e => e.Evasion is not null)
                            .GroupBy(e => e.Boundary).ToDictionary(g => g.Key, g => g.First().Evasion!.Kind.ToString());
                        // phrase|phrases|grade|evasion drawn|closing tone|role,device,fixed tones,kept or given up;...
                        File.WriteAllLines(Path.Combine(folder, $"cadences {seed:000}.txt"), cadenceOutcomes.Skip(from).GroupBy(o => o.Phrase).OrderBy(g => g.Key)
                            .Select(g => $"{g.Key + 1}|{g.First().PhraseCount}|{g.First().Grade}|{(evaded.TryGetValue(g.Key, out string? kind) ? kind : "")}|{g.First().ClosingTone}|"
                                + string.Join(";", g.Select(o => $"{o.Role},{o.Device},{o.FixedTones},{(o.VoiceNotGenerated ? "not generated" : o.GivenUp ? "given up" : "kept")}")))
                            .Append("seams|" + (seamsPlanned is null ? "none" : string.Join(";", seamsPlanned.Select(e => $"{e.Boundary + 1}:{e.Evasion?.Kind.ToString() ?? "-"}")))));
                    }
                    if (sources.Count > 0)
                        File.WriteAllLines(Path.Combine(folder, $"sources {seed:000}.txt"), sources.Select(s => string.Create(CultureInfo.InvariantCulture,
                            $"{s.Key.Rank}|{s.Key.Start / crotchet:0.##}|{s.Value.Pitch}|{s.Value.Source}")));
                    // LASSUS_FIT_SCORES: the piece also saved as a composition, named by its style, mode and seed.
                    if (Env("LASSUS_FIT_SCORES") is { Length: > 0 } scores && result.Assembled is { } assembled)
                    {
                        string title = $"{mode} seed {seed}, {OwnerOf(style)}{(Env("LASSUS_FIT_TITLE") is { Length: > 0 } words ? ", " + words : "")}";
                        var score = assembled.Composition;
                        score.GenerativeTree = piece.StructureTree;
                        score.Title = title;
                        if (score.Definition is { } definition) score.RestoreDefinition(definition with { Title = title });
                        Directory.CreateDirectory(scores);
                        CompositionFileService.Save(score, Path.Combine(scores, title + ".zycomp"), storeDerivedAnnotations: true, storeGenerativeTree: true);
                    }
                    lines[i] = $"{mode} seed {seed}: written in {own.Elapsed.TotalSeconds:0.0} s";
                }
                catch (Exception ex)
                {
                    lines[i] = $"{mode} seed {seed}: FAULT {ex.GetType().Name} {ex.Message}";
                }
                finally
                {
                    lines[i] += windowsTold;
                    if (openingTold.Count > 0) lines[i] += " | opening: " + string.Join("; ", openingTold);
                    Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeTopVoiceYields = null;
                    if (yields.Count > 0) lines[i] += " | top voice below: " + string.Join(", ", yields.GroupBy(y => y).Select(g => $"{g.Key} {g.Count()}"));
                    lines[i] += (increments.Count > 0 ? " | stuck: " + string.Join(" / ", increments) : "") + enteredTold + runsTold + quaversTold + halvedTold + turnsTold + (turnGivenUp.Count > 0 ? $"; {turnGivenUp.Count} turn tone(s) given up: " + string.Join(" / ", turnGivenUp.Distinct()) : "");
                    JointVoiceSearchEngine.ProbeChromaticTurnToneGivenUp = null;
                    MultiVoiceComposer.ProbePairedOpeningTold = null;
                    MultiVoiceComposer.ProbeImitationRecorded = null;
                    MultiVoiceComposer.ProbeEnteredFigures = null;
                    MultiVoiceComposer.ProbeOrnaments = null;
                    MultiVoiceComposer.ProbeHighPoints = null;
                    JointVoiceSearchEngine.ProbeCadencePlanOutcome = null;
                    MultiVoiceComposer.ProbeSeamPlans = null;
                    JointVoiceSearchEngine.ProbeNoteSource = null;
                    JointVoiceSearchEngine.ProbeEntryLost = null;
                    JointVoiceSearchEngine.ProbeRelief = null;
                    JointVoiceSearchEngine.ProbeClosePartBeforeAStatement = false;
                    JointVoiceSearchEngine.ProbeWholeCloseBeforeAStatement = false;
                    ChantLedPlanBuilder.ProbeSectionsBeginOnlyWithCantusPhrases = false;
                    JointVoiceSearchEngine.ProbeCadencePartGivenUp = null;
                    JointVoiceSearchEngine.ProbeCadencePinPairRefused = null;
                    Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbePreparationRhythmPrescribed = false;
                    Services.Generators.Counterpoint.Cadences.CadencePlanner.ProbeOnlyTheLowestVoiceToldThePreparation = false;
                    JointVoiceSearchEngine.ProbeEntryPinFailureLimit = 0;
                    MultiVoiceComposer.ProbeChromaticTurns = null;
                    MultiVoiceComposer.ProbeSeedIncrementTrace = null;
                    MultiVoiceComposer.ProbeQuavers = null;
                    MultiVoiceComposer.ProbeQuaverRuns = null;
                    MultiVoiceComposer.ProbeBeforeQuavers = null;
                    MultiVoiceComposer.ProbeHalvedSections = null;
                    JointVoiceSearchEngine.ProbeDecisionTrace = null;
                    if (trace is not null)
                    {
                        Directory.CreateDirectory(Path.Combine(Env("LASSUS_FIT_TRACE"), mode));
                        File.WriteAllText(Path.Combine(Env("LASSUS_FIT_TRACE"), mode, $"seed {seed:000}.txt"), trace.ToString());
                    }
                }
            });
            if (Env("LASSUS_FIT_ENTRIES") is { Length: > 0 } entriesFile) File.WriteAllLines(entriesFile, entryLines.Where(l => l is not null));
            int written = lines.Count(l => l.Contains(": written", StringComparison.Ordinal));
            File.WriteAllLines(Path.Combine(outPath, "report.txt"),
                lines.Prepend($"{style}, {technique}: {written} of {lines.Length} written in {clock.Elapsed:mm\\:ss}"));
        }
        finally
        {
            JointVoiceSearchEngine.ProbeCompleteTriadCosts = null;
            library.RestoreDefaults(StyleLibrary.Gesualdo);
            library.RestoreDefaults(StyleLibrary.Lassus);
            library.RestoreDefaults(StyleLibrary.Palestrina);
            CounterpointPlanSettings.Current = planBefore;
        }

        // The moment a planned note begins, in crotchets, by the rhythm its bar was given.
        static double PlaceOf(Services.Generators.Counterpoint.Imitation.ImitationEntry entry,
            Services.Generators.Counterpoint.Cadences.PlannedPitch pin, IReadOnlyList<VoiceEvent> line, double quarter)
        {
            double bar = line[pin.GivenIndex].StartChronons / quarter, length = line[pin.GivenIndex].LengthChronons / quarter;
            foreach (var given in entry.Shapes)
                if (given.GivenIndex == pin.GivenIndex)
                {
                    if (Services.Generators.Counterpoint.Imitation.ImitationPlanner.HoldsANote(given.Shape)
                        && Services.Generators.Counterpoint.Imitation.ImitationPlanner.TimeOf(pin, bar => given.Shape, bar => (line[bar].StartChronons, line[bar].LengthChronons)) is (var start, _))
                        return start / quarter;
                    if (given.Shape == GivenNoteRhythm.RestThenNote) return bar + length / 2;
                    if (given.Shape == GivenNoteRhythm.TwoNotes) return bar + pin.AttackOrdinal * length / 2;
                    if (Services.Generators.Counterpoint.Imitation.ImitationPlanner.QuartersOf(given.Shape) is { } places
                        && pin.AttackOrdinal >= 0 && pin.AttackOrdinal < places.Length)
                        return bar + places[pin.AttackOrdinal].At * length / 4;
                }
            return bar + Math.Max(0, pin.AttackOrdinal) * length / 2;
        }

        static string EntriesOf(string mode, long seed, DeepStructureNode root)
        {
            int phrases = 0, none = 0, dropped = 0, partly = 0, whole = 0;
            var first = new List<string>();
            void Walk(DeepStructureNode node)
            {
                if (node.PhraseRecord is { } part)
                {
                    phrases++;
                    string state = !part.EntersWithSoggetto ? "none" : part.EntryDropped ? "dropped" : part.EntryNotAllAtPlannedPitch ? "partly" : "whole";
                    if (state == "none") none++; else if (state == "dropped") dropped++; else if (state == "partly") partly++; else whole++;
                    if (part.Section == 1) first.Add(state + (part.EntryStart is ulong at ? "@" + (at / (ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4.0)).ToString("0.#", CultureInfo.InvariantCulture) : ""));
                }
                foreach (var child in node.Children) Walk(child);
            }
            Walk(root);
            return $"{mode} seed {seed}|{phrases}|{none}|{dropped}|{partly}|{whole}|{string.Join(' ', first)}";
        }

        // The style whose values a piece in that style reads: Lassus and Gesualdo their own, any other Palestrina's.
        static string OwnerOf(string style) => style is StyleLibrary.Lassus or StyleLibrary.Gesualdo ? style : StyleLibrary.Palestrina;

        void Change(string owner, string path, string value)
        {
            if (library.Change(owner, path, value) is string refusal)
                throw new InvalidOperationException($"LASSUS_FIT: '{path}={value}' for {owner}: {refusal}");
        }
    }
}
