using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using PalestrinaAnalysis;
using Xunit;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (CONSONANT_FOURTH_CORPUS set to a corpus root): counts,
/// over the whole corpus, the struck dissonances that behave as the "consonant fourth"
/// cadence figure the §4 grammar has no name for — a tone struck dissonant on a WEAK
/// tactus position, held across the strong one that follows while still dissonant,
/// and resolving DOWN by step — by the kind the grammar gives them today, by whether
/// the onset dissonance is a fourth over the lowest voice, and by whether a detected
/// cadence belongs to them. Credo_56_d m57 beat 3 (the alto's G, F–G–F#, a fourth over
/// the held bass D, graded "neighbor") is the found case. Writes CONSONANT_FOURTH_OUT.
/// </summary>
public class ConsonantFourthProbe
{
    [Fact]
    public void CountTheFigure()
    {
        string? root = Environment.GetEnvironmentVariable("CONSONANT_FOURTH_CORPUS");
        if (string.IsNullOrEmpty(root)) return;
        string outPath = Environment.GetEnvironmentVariable("CONSONANT_FOURTH_OUT") ?? "consonant-fourth.txt";

        var movements = CorpusLoader.LoadAll(root);

        // CONSONANT_FOURTH_DUMP: every graded tone, one line each, for a before/after diff.
        string? dumpPath = Environment.GetEnvironmentVariable("CONSONANT_FOURTH_DUMP");
        if (!string.IsNullOrEmpty(dumpPath))
        {
            using var w = new StreamWriter(dumpPath);
            foreach (var mov in movements)
                foreach (var ev in DissonanceAnalyzer.Analyze(mov))
                    w.WriteLine($"{mov.RelPath}\t{ev.VoiceIndex}\t{ev.NoteIndex}\t{ev.Kind}\t{ev.Tick}\t{ev.DurTicks}\t{ev.Struck}\t{ev.BeatClass}");
        }

        // C99 parity: the same movement read as the Harmonic Flow window reads a composition
        // (one 2/2 signature from tick 0) — which consonant fourths both readings find.
        int cfKern = 0, cf22 = 0, cfBoth = 0;
        foreach (var mov in movements)
        {
            var as22 = new Movement
            {
                RelPath = mov.RelPath, Mass = mov.Mass, Name = mov.Name, Division = mov.Division,
                Voices = mov.Voices, TimeSigs = new List<TimeSigEvent> { new(0, 2, 2) },
                LastOffTick = mov.LastOffTick, FinalPc = mov.FinalPc, KeySignatureFlats = mov.KeySignatureFlats,
            };
            var a = DissonanceAnalyzer.Analyze(mov).Where(e => e.ConsonantFourth).Select(e => (e.VoiceIndex, e.NoteIndex)).ToHashSet();
            var b = DissonanceAnalyzer.Analyze(as22).Where(e => e.ConsonantFourth).Select(e => (e.VoiceIndex, e.NoteIndex)).ToHashSet();
            cfKern += a.Count; cf22 += b.Count; cfBoth += a.Intersect(b).Count();
        }

        // keys: (kind today, fourth over the bass at onset, at a cadence)
        var counts = new Dictionary<(string Kind, bool Fourth, string Cadence), int>();
        var durs = new Dictionary<(string Kind, bool Fourth), List<long>>();
        int struckAll = 0, weakHeldDown = 0, suspensionsHeld = 0, suspensionsHeldFourth = 0, consonantFourths = 0;
        var examples = new List<string>();

        foreach (var mov in movements)
        {
            var cadences = CadenceAnalyzer.Analyze(mov);
            var byArrival = cadences.Select(c => c.T).ToHashSet();
            var bySuspOnset = cadences.Where(c => c.SuspOnset >= 0).Select(c => c.SuspOnset).ToHashSet();

            foreach (var ev in DissonanceAnalyzer.Analyze(mov))
            {
                if (ev.VoiceIndex < 0 || ev.NoteIndex < 0) continue;
                var voice = mov.Voices[ev.VoiceIndex];
                var n = voice.Notes[ev.NoteIndex];

                if (ev.ConsonantFourth) consonantFourths++;
                if (!ev.Struck)
                {
                    // The grammar's own suspensions, for scale: how many are a fourth
                    // over the lowest voice where the clash begins.
                    if (ev.Kind == "suspension")
                    {
                        suspensionsHeld++;
                        if (FourthOverLowest(mov, voice, n, ev.Tick)) suspensionsHeldFourth++;
                    }
                    continue;
                }
                struckAll++;

                // Weak onset, held across the next strong position with the dissonance
                // still sounding there, resolving down by step into the adjacent note.
                if (ev.Tick != n.OnTick) continue;
                if (mov.BeatStrengthAt(n.OnTick) == "strong-quarter") continue;
                long strong = NextStrongTick(mov, n.OnTick, n.OffTick);
                if (strong < 0) continue;
                if (ev.Tick + ev.DurTicks <= strong) continue;
                if (ev.NoteIndex + 1 >= voice.Notes.Count) continue;
                var next = voice.Notes[ev.NoteIndex + 1];
                if (next.OnTick - n.OffTick > NoteValue.Semiminim) continue;
                if ((n.Pitch - next.Pitch) is not (1 or 2)) continue;
                weakHeldDown++;

                bool fourth = FourthOverLowest(mov, voice, n, n.OnTick);
                string cadence = bySuspOnset.Contains(n.OnTick) ? "susp-onset"
                    : byArrival.Contains(next.OffTick) ? "arrival"
                    : "none";
                var key = (ev.Kind, fourth, cadence);
                counts[key] = counts.GetValueOrDefault(key) + 1;
                if (!durs.TryGetValue((ev.Kind, fourth), out var list)) durs[(ev.Kind, fourth)] = list = new();
                list.Add(n.OffTick - n.OnTick);

                if (fourth && examples.Count < 40)
                {
                    var loc = mov.Locate(n.OnTick);
                    examples.Add($"{mov.RelPath} m{loc.Measure} b{loc.Beat:0.##} {voice.Name} pitch {n.Pitch} " +
                                 $"dur {(n.OffTick - n.OnTick) / (double)NoteValue.Semiminim:0.#}q kind {ev.Kind} cadence {cadence}");
                }
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"corpus {root}: {movements.Count} movements");
        sb.AppendLine($"struck dissonances: {struckAll:N0}; of them weak-onset, held across the next strong position while dissonant, resolving down by step: {weakHeldDown:N0}");
        sb.AppendLine($"the grammar's held suspensions: {suspensionsHeld:N0}, of which a fourth over the lowest voice where the clash begins: {suspensionsHeldFourth:N0}");
        sb.AppendLine($"of those, consonant fourths graded suspensions (C99): {consonantFourths:N0}");
        sb.AppendLine($"read in 2/2 as the window reads a composition: {cf22:N0}; found by both readings: {cfBoth:N0} (corpus meter {cfKern:N0})");
        sb.AppendLine();
        sb.AppendLine("kind today        fourth  cadence      n   med dur(q)");
        foreach (var g in counts.GroupBy(kv => (kv.Key.Kind, kv.Key.Fourth)).OrderByDescending(g => g.Sum(kv => kv.Value)))
        {
            var ds = durs[g.Key].OrderBy(d => d).ToList();
            double med = ds[ds.Count / 2] / (double)NoteValue.Semiminim;
            foreach (var kv in g.OrderBy(kv => kv.Key.Cadence))
                sb.AppendLine($"{kv.Key.Kind,-17} {(kv.Key.Fourth ? "yes" : "no "),-6}  {kv.Key.Cadence,-11} {kv.Value,5}   {med:0.#}");
        }
        sb.AppendLine();
        sb.AppendLine("examples (fourth over the lowest voice):");
        foreach (var e in examples) sb.AppendLine("  " + e);
        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>Whether the tone stands a perfect fourth above the lowest other sounding
    /// voice at the tick — the fourth-over-bass dissonance, the tritone excluded.</summary>
    static bool FourthOverLowest(Movement mov, VoicePart voice, CorpusNote n, long t)
    {
        int lowest = int.MaxValue;
        foreach (var v in mov.Voices)
        {
            if (ReferenceEquals(v, voice)) continue;
            var o = v.NoteAt(t);
            if (o != null && o.Pitch < lowest) lowest = o.Pitch;
        }
        return lowest != int.MaxValue && n.Pitch > lowest && ((n.Pitch - lowest) % 12 + 12) % 12 == 5;
    }

    /// <summary>The first strong-quarter tick strictly inside the note, or −1.</summary>
    static long NextStrongTick(Movement mov, long on, long off)
    {
        for (long t = on + NoteValue.Semiminim; t < off; t += NoteValue.Semiminim)
            if (mov.BeatStrengthAt(t) == "strong-quarter") return t;
        return -1;
    }
}
