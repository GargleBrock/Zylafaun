using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// SCRATCH (2026-12-05, his "which is where we need to go next: Amanuensis mode over a span is
/// not built yet for the writing technique 'By length pitch together'"): amanuensis mode over a
/// span under that technique, driven with no window. A seed that finds no way through is taken;
/// at each dead end a note of the stuck voice is changed by hand in the working piece and the
/// search continues from the kept music; at each stretch the music is approved and the search
/// goes on. Reported at each step: what came back, where it stopped on the page, and whether
/// the music approved before stands unchanged. Runs only when SPAN_AMANUENSIS_OUT names a
/// report file. SPAN_AMANUENSIS_GIVEN: a melody file of lines 'start|length|pitch' (crotchets,
/// MIDI); SPAN_AMANUENSIS_SEED (7); SPAN_AMANUENSIS_BLOCKS: all / none (none);
/// SPAN_AMANUENSIS_SECONDS (30); SPAN_AMANUENSIS_STEPS (12).
/// </summary>
public class SpanAmanuensisTrial
{
    private static readonly ulong W = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static string Place(long page) => $"bar {page / (long)W + 1}, crotchet {(page % (long)W) / (double)((long)W / 4) + 1:0.##}";

    [Fact]
    public void Run()
    {
        string? outPath = Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        string givenPath = Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_GIVEN")!;
        var melody = SpanTechniqueTrial.ReadMelody(givenPath);
        long seed = long.Parse(Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_SEED") ?? "7");
        string blocks = Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_BLOCKS") ?? "none";
        double seconds = double.Parse(Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_SECONDS") ?? "30");
        int steps = int.Parse(Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_STEPS") ?? "12");
        const int firstBar = 3;

        // SPAN_AMANUENSIS_AGENT=test: the tests' own agent (ChordalBlockOpeningTests.Agent), so
        // that a seed measured here serves a test; otherwise the stored "Friday the 13th, #1".
        CounterpointStyleAgentDefinition agent;
        string? agentAsked = Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_AGENT");
        if (agentAsked == "test")
            agent = ChordalBlockOpeningTests.Agent();
        // Any other name: the stored agent of that name, as he saved it (2026-12-05, his
        // report from the running copy with the agent "Friday span").
        else if (!string.IsNullOrEmpty(agentAsked))
            agent = CounterpointAgentLibrary.Instance.All.First(a => a.Name == agentAsked);
        else
        {
            var stored = CounterpointAgentLibrary.Instance.All.First(a => a.Name == "Friday the 13th, #1");
            agent = stored with
            {
                PlanSettings = (stored.PlanSettings ?? CounterpointPlanSettings.Values.PracticeDefault)
                    with { WritingTechnique = WritingTechnique.ByLengthPitchTogether },
            };
        }
        long end = melody.Max(e => e.StartChronons + e.LengthChronons);
        int melodyBars = (int)((end + (long)W - 1) / (long)W);
        int bars = firstBar - 1 + melodyBars + 2;
        // SPAN_AMANUENSIS_SPAN_FROM: the measure the span starts at (the melody's first, 3,
        // where unset); the span ends with the melody.
        int spanFrom = int.Parse(Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_SPAN_FROM") ?? firstBar.ToString());
        var span = new ChrononSpan((ulong)(spanFrom - 1) * W, (ulong)(firstBar - spanFrom + melodyBars) * W);
        var score = SpanTechniqueTrial.ScoreWith(bars, "Dorian", 62, firstBar, melody, null,
            Path.GetFileNameWithoutExtension(givenPath));
        int melodyChannel = score.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;

        var lines = new List<string>();
        var askerBefore = ChordalBlockOpeningOffer.Asker;
        var offerBefore = ChordalBlockOpeningOffer.OfferSettingOverride;
        var saveBefore = ChordalBlockOpeningOffer.SaveSettingOverride;
        ChordalBlockOpeningOffer.OfferSettingOverride = () => true;
        ChordalBlockOpeningOffer.SaveSettingOverride = _ => { };
        // "first" / "second": a block at that opening only.
        ChordalBlockOpeningOffer.Asker = q => new ChordalBlockOpeningAnswer(
            blocks == "all" || (blocks == "first" && q.Number == 1) || (blocks == "second" && q.Number == 2), KeepOffering: true);
        try
        {
            SearchTimeGovernor Governor() => new(System.TimeSpan.FromSeconds(seconds), _ => false);
            // A deployment, with the Inspector's lines on the kept music and the stretch.
            CounterpointAgentDeployment.DeploymentResult Deployed(InMemoryBlackboard on, CounterpointRequest what)
            {
                var consoleBefore = Console.Out;
                var captured = new StringWriter();
                try
                {
                    Console.SetOut(captured);
                    return CounterpointAgentDeployment.Deploy(on, what);
                }
                finally
                {
                    Console.SetOut(consoleBefore);
                    foreach (string l in captured.ToString().Split('\n'))
                        if (l.Contains("C123") || l.Contains("C124") || l.Contains("relief") || l.Contains("C34"))
                            lines.Add("      | " + l.Trim());
                }
            }
            var prepared = CounterpointAgentApplication.Prepare(score, span, agent, seed, melodyChannel: melodyChannel,
                timeGovernor: Governor(), captureAnnotations: false);
            if (prepared.Request is null) { File.WriteAllText(outPath, "Not prepared: " + prepared.Message); return; }
            var request = prepared.Request;
            var board = new InMemoryBlackboard();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var result = Deployed(board, request);
            lines.Add($"{Path.GetFileNameWithoutExtension(givenPath)}: seed {seed}, blocks {blocks}; "
                + (ByLengthPitchTogetherWriting.LastScouting is { } found ? (found.AsNow ? "scouted: chant note lengths" : "scouted: " + found.Report()) : "not scouted"));

            var hand = new HandChanges();
            long approvedUntil = 0;
            Dictionary<string, List<VoiceEvent>>? approved = null;   // the voices before approvedUntil, at the approval
            for (int step = 0; step <= steps; step++)
            {
                string took = $"{clock.Elapsed.TotalSeconds:0.0} s";
                clock.Restart();
                // The music approved before must stand unchanged in whatever came back.
                string stands = "";
                if (approved is not null && result.Piece is { } now)
                {
                    int differing = 0;
                    foreach (var v in now.Voices)
                    {
                        // By start, length and pitch (a note's other fields are the run's own).
                        static (long, long, int) Key(VoiceEvent e) => (e.StartChronons, e.LengthChronons, e.Pitch);
                        var before = (approved.TryGetValue(v.Name, out var b) ? b : new List<VoiceEvent>()).Select(Key).ToList();
                        var after = v.Events.Where(e => e.StartChronons < approvedUntil).Select(Key).ToList();
                        var gone = before.Except(after).ToList();
                        var come = after.Except(before).ToList();
                        differing += gone.Count + come.Count;
                        if (gone.Count + come.Count > 0)
                            lines.Add($"      {v.Name}: gone {string.Join(" ", gone.Select(k => $"{Place(k.Item1)}/{k.Item2 / (double)((long)W / 4):0.##}/{k.Item3}"))}"
                                + $" | come {string.Join(" ", come.Select(k => $"{Place(k.Item1)}/{k.Item2 / (double)((long)W / 4):0.##}/{k.Item3}"))}");
                    }
                    stands = $"; approved music to {Place(approvedUntil)}: {(differing == 0 ? "unchanged" : $"{differing} NOTE(S) DIFFER")}";
                }
                bool whole = result.Success && result.Piece is not null && result.WrittenUntilChronons is null;
                // SPAN_AMANUENSIS_CHANGE_FINISHED=on: the seed found a way; a note a third of the
                // way through the middle voice is changed by hand all the same, and the search
                // continues from the piece's kept music (the stretch and the approval tried on
                // a seed that has no dead end).
                if (whole && step == 0 && Environment.GetEnvironmentVariable("SPAN_AMANUENSIS_CHANGE_FINISHED") == "on"
                    && result.Assembled is not null)
                {
                    int vi = result.Piece!.Voices.Count / 2;
                    string name = result.Piece.Voices[vi].Name;
                    int ch = result.Assembled.VoiceChannelIndices[vi];
                    var all = result.Assembled.Composition.Measures.Select(m => m.GetChannelBar(ch)).Where(b => b is not null)
                        .SelectMany(b => b!.Events.OfType<ZyNote>()).OrderBy(n => n.AbsoluteStartTime).ToList();
                    var note = all[all.Count / 3];
                    int raised = note.MidiNoteNum + 1;
                    while (new[] { 1, 3, 6, 8, 10 }.Contains(raised % 12)) raised++;
                    long at = (long)note.AbsoluteStartTime;
                    lines.Add($"step 0 ({took}): WHOLE; voices {string.Join("/", result.Piece.Voices.Select(v => v.Events.Count))} notes; "
                        + $"a note is changed in the finished piece: {name}, the note at {Place(at)}, {note.MidiNoteNum} -> {raised}");
                    note.MidiNoteNum = raised;
                    var (_, firstChanged) = hand.Take(result);
                    if (firstChanged is not long from) { lines.Add("   the change was not read; stopped"); break; }
                    // The music more than four bars before the change is out of the back-up's reach.
                    long reach = Math.Max(0, from / (long)W - 4) * (long)W;
                    var beforeReach = result.Piece.Voices.ToDictionary(v => v.Name,
                        v => v.Events.Where(e => e.StartChronons + e.LengthChronons <= reach).Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)).ToList());
                    var keptFinished = result.KeptVoices is { Count: > 0 } kf && kf.Any(v => v is not null) ? result.KeptVoices : Array.Empty<KeptVoice?>();
                    result = Deployed(board, request with
                    {
                        TimeGovernor = Governor(),
                        ContinueAfterChange = new(keptFinished, from, result.SeamPlansDropped,
                            PreviewBars: 2, BackUp: true, ApprovedUntilChronons: 0, UserNotes: hand.Notes),
                    });
                    if (result.Piece is { } came)
                    {
                        bool there = came.Voices.Any(v => v.Name == name && v.Events.Any(e => e.StartChronons == at && e.Pitch == raised));
                        int lost = came.Voices.Sum(v => beforeReach.TryGetValue(v.Name, out var b)
                            ? b.Except(v.Events.Select(e => (e.StartChronons, e.LengthChronons, e.Pitch))).Count() : 0);
                        lines.Add($"   his note stands in what came back: {(there ? "yes" : "NO")}; of the music ending before {Place(reach)}, "
                            + $"{(lost == 0 ? "every note stands" : $"{lost} NOTE(S) ARE GONE")}");
                    }
                    continue;
                }
                if (whole)
                {
                    lines.Add($"step {step} ({took}): WHOLE; voices {string.Join("/", result.Piece!.Voices.Select(v => v.Events.Count))} notes{stands}");
                    var outcome = CounterpointAgentApplication.PlaceIncomplete(score, span, prepared, result);
                    lines.Add($"written into the score: {outcome.Success}; {outcome.Message}");
                    break;
                }
                if (result.Assembled is null || result.Piece is null || (!result.Success && result.DeadEnd is null))
                {
                    lines.Add($"step {step} ({took}): NOTHING TO GO ON WITH; {result.Message.Split('\n')[0]}{stands}");
                    break;
                }
                if (step == steps) { lines.Add($"step {step}: the step limit; stopped{stands}"); break; }

                if (result.Success && result.WrittenUntilChronons is long until)
                {
                    // A stretch: approve it and go on.
                    lines.Add($"step {step} ({took}): STRETCH written to {Place(until)}; kept voices "
                        + $"{result.KeptVoices?.Count(v => v is not null) ?? 0} of {result.KeptVoices?.Count ?? 0}"
                        + $"; verdicts on his notes {result.Piece.UserNoteVerdicts?.Count ?? 0}{stands}");
                    hand.Take(result);
                    approvedUntil = until;
                    approved = result.Piece.Voices.ToDictionary(v => v.Name,
                        v => v.Events.Where(e => e.StartChronons < until).ToList());
                    bool anyKept = result.KeptVoices is { Count: > 0 } k && k.Any(v => v is not null);
                    result = Deployed(board, request with
                    {
                        TimeGovernor = Governor(),
                        ContinueAfterChange = anyKept || hand.Notes is not null
                            ? new(anyKept ? result.KeptVoices! : Array.Empty<KeptVoice?>(), until, result.SeamPlansDropped,
                                PreviewBars: 0, BackUp: false, ApprovedUntilChronons: until, UserNotes: hand.Notes)
                            : null,
                    });
                    continue;
                }

                // A dead end: change one note of the stuck voice by hand, then continue.
                var dead = result.DeadEnd!;
                var hot = dead.HotSpot;
                var working = result.Assembled.Composition;
                string voiceName = hot?.VoiceName ?? dead.VoiceName;
                int voiceIndex = Math.Max(0, result.Piece.Voices.ToList().FindIndex(v => v.Name == voiceName));
                int channel = result.Assembled.VoiceChannelIndices[voiceIndex];
                var notes = working.Measures.Select(m => m.GetChannelBar(channel)).Where(b => b is not null)
                    .SelectMany(b => b!.Events.OfType<ZyNote>()).OrderBy(n => n.AbsoluteStartTime).ToList();
                long lastEnd = result.Piece.Voices.SelectMany(v => v.Events).Select(e => e.StartChronons + e.LengthChronons).DefaultIfEmpty(0).Max();
                lines.Add($"step {step} ({took}): DEAD END at {dead.VoiceName} ({dead.Cause}), marker onset {Place(ByLengthPitchTogetherWriting.OnThePage(dead.OnsetChronons))} as the search counts it"
                    + $"; hot spot {(hot is null ? "none" : $"{hot.VoiceName} at {Place(hot.StartChronons)}")}"
                    + $"; the working piece's music ends at {Place(lastEnd)}; voices {string.Join("/", result.Piece.Voices.Select(v => v.Events.Count))} notes"
                    + $"; kept voices {dead.KeptVoices?.Count(v => v is not null) ?? 0} of {dead.KeptVoices?.Count ?? 0}"
                    + $"; suggestion for the melody: {(result.GivenToneSuggestion is { } s ? $"note {s.NoteNumber} at {Place(s.StartChronons)} {s.FromPitch}->{s.ToPitch}" : "none")}{stands}");
                // The piece's voices in the engine's order, and the working piece's staves from
                // the top with their names and notes (his report 2026-12-05: the top staff,
                // named Soprano, stood empty at a dead end in the bass).
                lines.Add("   voices of the piece: " + string.Join("; ", result.Piece.Voices.Select(v =>
                    $"{v.Name} ({(v.Above ? "above" : "below")} {v.StackIndex}): {v.Events.Count} note(s)"
                    + (v.Events.Count > 0 ? $", pitches {v.Events.Min(e => e.Pitch)} to {v.Events.Max(e => e.Pitch)}" : ""))));
                lines.Add("   staves of the working piece from the top: " + string.Join("; ", working.GetSurfaceChannelsByScoreOrder().Select(c =>
                {
                    var onStaff = working.Measures.Select(m => m.GetChannelBar(c.ChannelIndex)).Where(b => b is not null)
                        .SelectMany(b => b!.Events.OfType<ZyNote>()).ToList();
                    return $"'{working.GetChannelMetadata(c.ChannelIndex)?.Name}': {onStaff.Count} note(s)"
                        + (onStaff.Count > 0 ? $", pitches {onStaff.Min(n => n.MidiNoteNum)} to {onStaff.Max(n => n.MidiNoteNum)}" : "");
                })));
                if (notes.Count == 0) { lines.Add("the stuck voice holds no note to change; stopped"); break; }
                // The note changed: the stuck voice's last note that is not the very last (so
                // there is music after the change to write again), moved to the white key above.
                var changed = notes[Math.Max(0, notes.Count - 2)];
                int to = changed.MidiNoteNum + 1;
                while (new[] { 1, 3, 6, 8, 10 }.Contains(to % 12)) to++;
                long changedAt = (long)changed.AbsoluteStartTime;
                lines.Add($"   his change: {voiceName}, the note at {Place(changedAt)}, {changed.MidiNoteNum} -> {to}");
                changed.MidiNoteNum = to;
                var (changes, earliest) = hand.Take(result);
                if (earliest is not long first) { lines.Add("   the change was not read; stopped"); break; }
                if (first < approvedUntil) { approvedUntil = 0; approved = null; }
                var kept = dead.KeptVoices is { Count: > 0 } kv && kv.Any(v => v is not null) ? dead.KeptVoices : Array.Empty<KeptVoice?>();
                result = Deployed(board, request with
                {
                    TimeGovernor = Governor(),
                    ContinueAfterChange = new(kept, first, dead.SeamPlansDropped,
                        PreviewBars: 2, BackUp: true, ApprovedUntilChronons: approvedUntil, UserNotes: hand.Notes),
                });
                // His changed note must stand in what comes back.
                if (result.Piece is { } back)
                {
                    bool there = back.Voices.Any(v => v.Name == voiceName && v.Events.Any(e => e.StartChronons == changedAt && e.Pitch == to));
                    lines.Add($"   his note stands in what came back: {(there ? "yes" : "NO")}");
                }
            }
        }
        catch (Exception ex)
        {
            lines.Add("FAULT: " + ex);
        }
        finally
        {
            ChordalBlockOpeningOffer.Asker = askerBefore;
            ChordalBlockOpeningOffer.OfferSettingOverride = offerBefore;
            ChordalBlockOpeningOffer.SaveSettingOverride = saveBefore;
            File.WriteAllLines(outPath, lines);
        }
    }
}
