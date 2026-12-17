using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// SCRATCH (2026-12-04, ruling C168): the agent on By length pitch together applied to a span
/// of a score that holds a melody, tried over seeds. Runs only when SPAN_TRIAL_OUT names a
/// report file. SPAN_TRIAL_GIVEN: a melody file of lines 'start|length|pitch' (crotchets,
/// MIDI); SPAN_TRIAL_SECOND: a second file, put on the second staff; SPAN_TRIAL_SEEDS (8);
/// SPAN_TRIAL_SECONDS (60); SPAN_TRIAL_FIRST_BAR (3); SPAN_TRIAL_AGENT: a stored agent's name;
/// SPAN_TRIAL_SAVE: a folder for the scores (.zycomp), SPAN_TRIAL_SAVE_NAME with {seed}.
/// </summary>
public class SpanTechniqueTrial
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private static readonly long C = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 4);

    internal static List<VoiceEvent> ReadMelody(string path) => File.ReadAllLines(path)
        .Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#'))
        .Select(l => l.Split('|'))
        .Select(p => new VoiceEvent(
            (long)Math.Round(double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture) * C),
            (long)Math.Round(double.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture) * C),
            int.Parse(p[2])))
        .OrderBy(e => e.StartChronons)
        .ToList();

    internal static Composition ScoreWith(int bars, string modeSymbol, int tonicMidi, int firstBar,
        IReadOnlyList<VoiceEvent> melody, IReadOnlyList<VoiceEvent>? second, string melodyName = "Given melody",
        int emptyAbove = 0, int emptyBelow = 0)
    {
        int given = second is null ? 1 : 2;
        var score = new Composition(surfaceChannelCount: emptyAbove + given + emptyBelow, initialMeasureCount: bars);
        var record = score.Idioms[0];
        record.Name = "Modal";
        record.Idiom = Zylafaun.Models.Pitch.IdiomDefaults.DefaultCMajorLike();
        record.StyleName = "Late Renaissance polyphony";
        var attribute = new Zylafaun.Models.Sketch.ZyAttribute { Name = "Mode", AttributeType = Zylafaun.Models.Sketch.AttributeType.Idiomatic };
        attribute.Atoms.Add(new Zylafaun.Models.Sketch.Atom { Symbol = ZySymbol.Mode, ValueType = "Symbol", Value = modeSymbol });
        attribute.Atoms.Add(new Zylafaun.Models.Sketch.Atom { Symbol = ZySymbol.Tonic, ValueType = "int64", Value = tonicMidi.ToString() });
        record.Attributes.TryAdd(attribute);
        var allChannels = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
        // Empty staves for the generated voices (D560 first amendment: he picks each voice's
        // staff in the Apply box; the agent makes none): emptyAbove over the given staves,
        // emptyBelow under them, each named "Empty staff N" from the top.
        var empty = allChannels.Take(emptyAbove).Concat(allChannels.Skip(emptyAbove + given)).ToList();
        for (int i = 0; i < empty.Count; i++)
            if (score.GetChannelMetadata(empty[i]) is { } emptyMeta) emptyMeta.Name = $"Empty staff {i + 1}";
        var channels = allChannels.Skip(emptyAbove).Take(given).ToList();
        ulong origin = score.GetMeasure(firstBar)!.StartTime;
        var staves = new List<(int Channel, IReadOnlyList<VoiceEvent> Notes)> { (channels[0], melody) };
        if (second is not null) staves.Add((channels[1], second));
        foreach (var (channel, notes) in staves)
        {
            var absolute = notes.Select(e => e with { StartChronons = e.StartChronons + (long)origin }).ToList();
            PieceAssembler.ReplaceRange(score, channel, absolute, 0UL, (ulong)bars * W);
        }
        if (score.GetChannelMetadata(channels[0]) is { } meta) meta.Name = melodyName;
        if (second is not null && score.GetChannelMetadata(channels[1]) is { } secondMeta) secondMeta.Name = "Second line";
        // The given notes are read from MIDI numbers: a G sharp or C sharp is spelled as the
        // style spells its raised tones (C126 ninth amendment), not as A flat or D flat.
        CounterpointAgentApplication.SpellAlteredNotes(score, channels, new ChrononSpan(0, (ulong)bars * W),
            CounterpointModeReader.ModeOver(score, new ChrononSpan(0, 1), out _)!);
        return score;
    }

    [Fact]
    public void Run()
    {
        // SPAN_TRIAL_LIST_STYLE: a file; the paths of the style Palestrina's values that hold
        // the text SPAN_TRIAL_LIST_HOLDS, each with its shipped and its current value
        // (2026-12-04, ruling C170: the paths the fit of a mode sets). Nothing else is run.
        if (Environment.GetEnvironmentVariable("SPAN_TRIAL_LIST_STYLE") is { Length: > 0 } listTo)
        {
            string holds = Environment.GetEnvironmentVariable("SPAN_TRIAL_LIST_HOLDS") ?? "";
            File.WriteAllLines(listTo, Zylafaun.Services.Styles.StyleLibrary.Current
                .ValuesOf(Zylafaun.Services.Styles.StyleLibrary.Palestrina)
                .Where(v => v.Path.Contains(holds, StringComparison.Ordinal))
                .Select(v => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{v.Path} | {v.Kind} | {v.Shipped} | {v.Current}")));
            return;
        }
        string? outPath = Environment.GetEnvironmentVariable("SPAN_TRIAL_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        var melody = ReadMelody(Environment.GetEnvironmentVariable("SPAN_TRIAL_GIVEN")!);
        var second = Environment.GetEnvironmentVariable("SPAN_TRIAL_SECOND") is { Length: > 0 } s ? ReadMelody(s) : null;
        int seeds = int.Parse(Environment.GetEnvironmentVariable("SPAN_TRIAL_SEEDS") ?? "8");
        double seconds = double.Parse(Environment.GetEnvironmentVariable("SPAN_TRIAL_SECONDS") ?? "60");
        int firstBar = int.Parse(Environment.GetEnvironmentVariable("SPAN_TRIAL_FIRST_BAR") ?? "3");
        string? saveTo = Environment.GetEnvironmentVariable("SPAN_TRIAL_SAVE");
        string saveName = Environment.GetEnvironmentVariable("SPAN_TRIAL_SAVE_NAME") ?? "Span trial seed {seed}";
        string melodyName = Path.GetFileNameWithoutExtension(Environment.GetEnvironmentVariable("SPAN_TRIAL_GIVEN")!);

        CounterpointStyleAgentDefinition agent;
        if (Environment.GetEnvironmentVariable("SPAN_TRIAL_AGENT") is { Length: > 0 } agentName)
        {
            var stored = CounterpointAgentLibrary.Instance.All.First(a => a.Name == agentName);
            agent = stored with
            {
                PlanSettings = (stored.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault)
                    with { WritingTechnique = Environment.GetEnvironmentVariable("SPAN_TRIAL_TECHNIQUE") == "first" ? WritingTechnique.ByRhythmFigureFirst : WritingTechnique.ByLengthPitchTogether },
            };
        }
        else
            agent = CounterpointStyleAgentDefinition.CreateNew(
                "Span trial agent",
                new List<TextureUnitEntry> { new("cf-free-above-below", 1.0, FreeVoicesAbove: 2, FreeVoicesBelow: 1) })
            with
            {
                RealizationManner = "StyleApproximation",
                DissonanceMethodId = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.DissonanceMethodId,
                StyleLabel = StyleSettingsPresets.LateRenaissancePolyphony,
                StyleYear = 1570,
                UsesStylePresets = true,
                PlanSettings = CounterpointPlanSettings.Values.PracticeDefault with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
            };

        long end = melody.Concat(second ?? new List<VoiceEvent>()).Max(e => e.StartChronons + e.LengthChronons);
        int melodyBars = (int)((end + (long)W - 1) / (long)W);
        int bars = firstBar - 1 + melodyBars + 2;
        // SPAN_TRIAL_SPAN_FROM: the measure the span starts at (the melody's first measure
        // where unset); SPAN_TRIAL_SPAN_MORE: measures of the span after the melody's last.
        int spanFrom = int.Parse(Environment.GetEnvironmentVariable("SPAN_TRIAL_SPAN_FROM") ?? firstBar.ToString());
        int spanMore = int.Parse(Environment.GetEnvironmentVariable("SPAN_TRIAL_SPAN_MORE") ?? "0");
        var span = new ChrononSpan((ulong)(spanFrom - 1) * W, (ulong)(firstBar - spanFrom + melodyBars + spanMore) * W);
        // SPAN_TRIAL_GIVEN_SAVE: the score with the given notes alone, saved under this name
        // in the save folder (for applying the agent by hand in the app). With
        // SPAN_TRIAL_FROM_FILE=on every seed is applied to that file opened again, so the
        // file is shown to hold everything the agent needs.
        string? givenFile = null;
        string? givenStaves = null;
        if (Environment.GetEnvironmentVariable("SPAN_TRIAL_GIVEN_SAVE") is { Length: > 0 } givenName && !string.IsNullOrEmpty(saveTo))
        {
            Directory.CreateDirectory(saveTo);
            // SPAN_TRIAL_GIVEN_EMPTY: "A,B", empty staves above and below the given ones in
            // that file, for the voices the agent generates (2026-12-05).
            int[] emptyStaves = (Environment.GetEnvironmentVariable("SPAN_TRIAL_GIVEN_EMPTY") ?? "0,0").Split(',').Select(int.Parse).ToArray();
            var alone = ScoreWith(bars, Environment.GetEnvironmentVariable("SPAN_TRIAL_MODE") is { Length: > 0 } modeAsked ? modeAsked : "Dorian", int.Parse(Environment.GetEnvironmentVariable("SPAN_TRIAL_TONIC") ?? "62"), firstBar, melody, second, melodyName,
                emptyStaves[0], emptyStaves[1]);
            alone.Title = givenName;
            if (alone.Definition is { } aloneDefinition) alone.RestoreDefinition(aloneDefinition with { Title = givenName });
            givenFile = Path.Combine(saveTo, givenName + ".zycomp");
            Zylafaun.Services.Serialization.CompositionFileService.Save(alone, givenFile,
                storeDerivedAnnotations: true, storeGenerativeTree: true);
            // The file opened again: its staves from the top, and the staff the Apply box first
            // offers each generated voice (D560 first amendment), for the listening guide.
            var reopened = Zylafaun.Services.Serialization.CompositionFileService.Load(givenFile).Composition;
            var offers = CounterpointAgentApplication.StavesOf(reopened, span);
            var voices = CounterpointAgentApplication.GeneratedVoicesOf(agent);
            var firstChoice = CounterpointAgentApplication.DefaultStaves(voices, offers);
            string NameOf(int? channel) => channel is int c ? reopened.GetChannelMetadata(c)?.Name ?? $"channel {c}" : "none";
            givenStaves = $"{givenName}: staves from the top: "
                + string.Join(", ", reopened.GetSurfaceChannelsByScoreOrder().Select(c => NameOf(c.ChannelIndex)))
                + "; the Apply box first offers: "
                + string.Join(", ", voices.Select((v, i) => $"{v.Name} on {NameOf(firstChoice[i])}"));
        }
        bool fromFile = givenFile is not null && Environment.GetEnvironmentVariable("SPAN_TRIAL_FROM_FILE") == "on";
        // SPAN_TRIAL_STYLE_SET: path=value;path=value, values of the style Palestrina changed
        // for this run through the Style Library (no library file is read or written), as
        // SilentFrameProbe's SILENT_FRAME_STYLE_SET does: TextureProfile/ChordalBlocksPlanned=yes.
        foreach (string pair in (Environment.GetEnvironmentVariable("SPAN_TRIAL_STYLE_SET") ?? "")
                     .Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=', 2);
            if (Zylafaun.Services.Styles.StyleLibrary.Current.Change(
                    Zylafaun.Services.Styles.StyleLibrary.Palestrina, kv[0].Trim(), kv[1].Trim()) is string refusal)
                throw new InvalidOperationException($"SPAN_TRIAL_STYLE_SET '{pair}': {refusal}");
        }
        // SPAN_TRIAL_SEQUENTIAL=on: one seed at a time, and the Inspector's line on the
        // chordal blocks planned (the first attempt's) is put on the seed's report line.
        bool sequential = Environment.GetEnvironmentVariable("SPAN_TRIAL_SEQUENTIAL") == "on";
        // Ruling C169 first amendment, SPAN_TRIAL_BLOCK_OPENINGS=all / none: the question about a
        // phrase the melody opens in long even notes answered "a chordal block" at every such
        // phrase, or "the point of imitation" at every one; each seed's line then says, for each
        // such phrase, how many of the melody's attacks over the block's measures every generated
        // voice strikes with, and whether a generated voice strikes anywhere else there.
        string? blockOpenings = Environment.GetEnvironmentVariable("SPAN_TRIAL_BLOCK_OPENINGS");
        var openingsOffered = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();
        var askerBefore = ChordalBlockOpeningOffer.Asker;
        var offerBefore = ChordalBlockOpeningOffer.OfferSettingOverride;
        var saveBefore = ChordalBlockOpeningOffer.SaveSettingOverride;
        if (blockOpenings is "all" or "none")
        {
            ChordalBlockOpeningOffer.OfferSettingOverride = () => true;
            ChordalBlockOpeningOffer.SaveSettingOverride = _ => { };
            ChordalBlockOpeningOffer.Asker = q =>
            {
                openingsOffered[int.Parse(q.BlockFrom.Replace("measure ", ""))] = q.Measures;
                return new ChordalBlockOpeningAnswer(blockOpenings == "all", KeepOffering: true);
            };
        }
        var lines = new string[seeds];
        Parallel.For(0, seeds, new ParallelOptions { MaxDegreeOfParallelism = sequential ? 1 : Math.Min(seeds, 16) }, i =>
        {
            long seed = i + 1;
            try
            {
                var score = fromFile
                    ? Zylafaun.Services.Serialization.CompositionFileService.Load(givenFile!).Composition
                    : ScoreWith(bars, Environment.GetEnvironmentVariable("SPAN_TRIAL_MODE") is { Length: > 0 } modeAsked ? modeAsked : "Dorian", int.Parse(Environment.GetEnvironmentVariable("SPAN_TRIAL_TONIC") ?? "62"), firstBar, melody, second, melodyName);
                var before = score.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                CounterpointAgentApplication.Outcome outcome;
                string blocksLine = "";
                var consoleBefore = Console.Out;
                var captured = sequential ? new StringWriter() : null;
                try
                {
                    if (captured is not null) Console.SetOut(captured);
                    outcome = CounterpointAgentApplication.Apply(score, span, agent, seed, melodyChannel: before[0],
                        timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false), captureAnnotations: false);
                }
                finally
                {
                    if (captured is not null) Console.SetOut(consoleBefore);
                }
                if (captured is not null)
                {
                    var planned = captured.ToString().Split('\n').Where(l => l.Contains("Chordal blocks planned:")).ToList();
                    blocksLine = planned.Count == 0 ? (blockOpenings is null ? " | no blocks line" : "")
                        : " | " + planned[0].Substring(planned[0].IndexOf("Chordal blocks planned:", StringComparison.Ordinal)).Trim()
                          + (planned.Count > 1 ? $" ({planned.Count} such lines)" : "");
                    var chosen = captured.ToString().Split('\n').Where(l => l.Contains("chordal blocks you chose")).ToList();
                    if (chosen.Count > 0)
                        blocksLine += " | " + chosen[0].Substring(chosen[0].IndexOf("C169 first amendment", StringComparison.Ordinal)).Trim();
                }
                if (!outcome.Success)
                {
                    lines[i] = $"seed {seed}: NOT written in {clock.Elapsed.TotalSeconds:0.0} s; {outcome.Message.Split('\n')[0]}{blocksLine}";
                    return;
                }
                var written = outcome.ChannelsWritten!;
                var counts = written.Select(c => score.Measures.Select(m => m.GetChannelBar(c)).Where(b => b is not null)
                    .SelectMany(b => b!.Events.OfType<ZyNote>()).Count()).ToList();
                // C169 first amendment: over each phrase offered a block, the melody's attacks
                // every generated voice strikes with, and the generated attacks off the melody's.
                string openingsLine = "";
                foreach (var (fromMeasure, measures) in openingsOffered.OrderBy(o => o.Key))
                {
                    ulong from = (ulong)(fromMeasure - 1) * W, to = from + (ulong)measures * W;
                    HashSet<ulong> Attacks(int channel) => score.Measures.Select(m => m.GetChannelBar(channel)).Where(b => b is not null)
                        .SelectMany(b => b!.Events.OfType<ZyNote>())
                        .Where(n => n.AbsoluteStartTime >= from && n.AbsoluteStartTime < to && !n.TiedLeft)
                        .Select(n => n.AbsoluteStartTime).ToHashSet();
                    var melodyAttacks = Attacks(before[0]);
                    var voices = written.Select(Attacks).ToList();
                    int together = melodyAttacks.Count(t => voices.All(v => v.Contains(t)));
                    int off = voices.Sum(v => v.Count(t => !melodyAttacks.Contains(t)));
                    openingsLine += $" | measure {fromMeasure}+{measures}: {together}/{melodyAttacks.Count} together, {off} off";
                }
                lines[i] = $"seed {seed}: WRITTEN in {clock.Elapsed.TotalSeconds:0.0} s; {written.Count} staves, notes {string.Join("/", counts)}; "
                    + (ByLengthPitchTogetherWriting.LastScouting is { } found ? (found.AsNow ? "scouted: chant note lengths" : "scouted: " + found.Report()) : "")
                    + blocksLine + openingsLine;
                // SPAN_TRIAL_DUMP: a folder; each seed's generated voices as lines
                // 'V|name' and 'N|start|length|pitch', times from the span's start, tied
                // segments joined, for comparison with SilentFrameProbe's dumps.
                if (Environment.GetEnvironmentVariable("SPAN_TRIAL_DUMP") is { Length: > 0 } dumpTo)
                {
                    Directory.CreateDirectory(dumpTo);
                    var dump = new System.Text.StringBuilder();
                    foreach (int c in written)
                    {
                        dump.AppendLine($"V|{score.GetChannelMetadata(c)?.Name}");
                        foreach (var e in CounterpointAgentApplication.EventsIn(score, c, new ChrononSpan(span.Start, (ulong)bars * W - span.Start)))
                            dump.AppendLine($"N|{e.StartChronons}|{e.LengthChronons}|{e.Pitch}");
                    }
                    File.WriteAllText(Path.Combine(dumpTo, $"seed {seed:00}.txt"), dump.ToString());
                }
                if (!string.IsNullOrEmpty(saveTo))
                {
                    Directory.CreateDirectory(saveTo);
                    string name = saveName.Replace("{seed}", seed.ToString());
                    score.Title = name;
                    if (score.Definition is { } definition) score.RestoreDefinition(definition with { Title = name });
                    Zylafaun.Services.Serialization.CompositionFileService.Save(score, Path.Combine(saveTo, name + ".zycomp"),
                        storeDerivedAnnotations: true, storeGenerativeTree: true);
                }
            }
            catch (Exception ex)
            {
                lines[i] = $"seed {seed}: THREW {ex.GetType().Name}: {ex.Message.Split('\n')[0]}";
            }
        });
        ChordalBlockOpeningOffer.Asker = askerBefore;
        ChordalBlockOpeningOffer.OfferSettingOverride = offerBefore;
        ChordalBlockOpeningOffer.SaveSettingOverride = saveBefore;
        File.WriteAllLines(outPath, lines.Prepend($"{melodyName}: {melody.Count} note(s), {melodyBars} measure(s), span from measure {firstBar}"
            + (second is null ? "" : $"; a second staff of {second.Count} note(s)")
            + (blockOpenings is null ? ""
                : $"; phrases opened in long even notes: {(openingsOffered.IsEmpty ? "none" : string.Join(", ", openingsOffered.OrderBy(o => o.Key).Select(o => $"measure {o.Key} ({o.Value} measures)")))}, "
                  + (blockOpenings == "all" ? "a chordal block chosen at each" : "the point of imitation chosen at each")))
            .Concat(givenStaves is null ? Array.Empty<string>() : new[] { givenStaves }));
    }
}
