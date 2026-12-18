using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Services.Analysis.Cogency;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (CADENCE_FLOW_FILE set): prints every flow event
/// from CADENCE_FLOW_FROM (a measure, default 54) to the end, as the Harmonic Flow
/// Analysis window measures them, into CADENCE_FLOW_OUT.
/// </summary>
public class CadenceFlowProbe
{
    [Fact]
    public void PrintCadenceEvents()
    {
        string? path = Environment.GetEnvironmentVariable("CADENCE_FLOW_FILE");
        if (string.IsNullOrEmpty(path)) return;
        int from = int.TryParse(Environment.GetEnvironmentVariable("CADENCE_FLOW_FROM"), out var f) ? f : 54;
        string outPath = Environment.GetEnvironmentVariable("CADENCE_FLOW_OUT") ?? "cadence-flow.txt";

        var (comp, _) = Zylafaun.Services.Serialization.CompositionFileService.Load(path);
        var mf = HarmonicCogencyService.DetermineModeAndFinal(comp);
        Assert.NotNull(mf);
        var channels = HarmonicCogencyService.DefaultChannelIndices(comp);
        var m = HarmonicCogencyService.Measure(comp, channels, mf!.Value.Mode, mf.Value.FinalPc);

        var sb = new StringBuilder();
        sb.AppendLine($"{m.Provenance}");
        sb.AppendLine("m  beat  root qual pos fifth kind | auth deg | hRoot hRank hStr | oblIn oblOut oblKind | toClose | prosp retro revel soFar | stretch");
        foreach (var e in m.Events.Where(e => e.Measure >= from))
        {
            static string N(double v) => double.IsNaN(v) ? "  -  " : v.ToString("0.00");
            sb.AppendLine($"{e.Measure,2} {e.Beat,4:0.##}  {e.RootName,-3} {e.Quality,-4} {e.Position,-3} {(e.FifthPresent ? "y" : "n")} {e.Kind,-8} | {N(e.Authority)} {e.Degree,2} | "
                + $"{e.HindemithRootPc,2} {N(e.HindemithRank)} {N(e.HindemithStrength)} | {e.DissonanceRelease,-5} {e.DissonantCapture,-5} {e.DissonanceReleaseKind,-10} | {e.EventsToClose,2} | "
                + $"{N(e.Prospect)} {N(e.Retrospect)} {N(e.Revelation)} {N(e.PieceSoFar)} | {e.Stretch}");
        }
        // The sounding slices, before and after ornament removal, and every dissonance
        // the grammar finds there.
        var svc = typeof(HarmonicCogencyService);
        const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
        svc.GetMethod("EnsureClassingConfigured", Any)!.Invoke(null, null);
        var mov = (PalestrinaAnalysis.Movement)svc.GetMethod("BuildMovement", Any)!
            .Invoke(null, new object[] { comp, channels, mf.Value.Mode, mf.Value.FinalPc })!;
        var locate = svc.GetMethod("LocateInComposition", Any)!;
        (int, double) Loc(long tick) => ((int, double))locate.Invoke(null,
            new object[] { comp, checked((ulong)(tick * SonoritySequence.HarmonicCogency.ChrononsPerTick)) })!;
        var read = typeof(SonoritySequence.RootTrace).GetMethod("ReadRoot", Any)!;

        var diss = PalestrinaAnalysis.DissonanceAnalyzer.Analyze(mov);
        var suppress = PalestrinaAnalysis.Vocabulary.OrnamentTones(diss, new());
        SonoritySequence.RootTrace.KeepFrameTones(mov, suppress);
        foreach (var (label, slices) in new[] {
            ("RAW", PalestrinaAnalysis.SonorityAnalyzer.BuildSlices(mov)),
            ("REDUCED", PalestrinaAnalysis.SonorityAnalyzer.BuildSlices(mov, suppress)) })
        {
            sb.AppendLine($"--- {label} slices");
            foreach (var s in slices)
            {
                var (sm, sbt) = Loc(s.Start);
                if (sm < from) continue;
                var r = read.Invoke(null, new object[] { s.Pcs, ((s.Pitches[0] % 12) + 12) % 12 });
                string kind = r is null ? "ROOTLESS" : r.GetType().GetProperty("Kind")!.GetValue(r)!.ToString()!;
                sb.AppendLine($"{sm,2} {sbt,5:0.##} dur {s.Dur,6} pitches [{string.Join(" ", s.Pitches)}] pcs [{string.Join(" ", s.Pcs)}] -> {kind}");
            }
        }
        // Each voice's notes, so a stretch with no event can be read voice by voice.
        var channelNotes = svc.GetMethod("ChannelNotes", Any)!;
        foreach (int ci in channels)
        {
            string name = comp.ChannelMetadata.TryGetValue(ci, out var meta) ? meta.Name : $"Channel {ci}";
            sb.AppendLine($"--- voice {ci} {name}");
            var notes = ((System.Collections.Generic.IEnumerable<Zylafaun.Models.ZyNote>)channelNotes
                .Invoke(null, new object[] { comp, ci })!).OrderBy(n => n.AbsoluteStartTime);
            foreach (var n in notes)
            {
                var (nm, nb) = ((int, double))locate.Invoke(null, new object[] { comp, n.AbsoluteStartTime })!;
                if (nm < from) continue;
                sb.AppendLine($"{nm,2} {nb,5:0.##} pitch {n.MidiNoteNum} dur {n.MetricChronons ?? 0UL}");
            }
        }
        sb.AppendLine("--- dissonances");
        foreach (var d in diss)
        {
            var (dm, db) = Loc(d.Tick);
            if (dm < from) continue;
            sb.AppendLine($"{dm,2} {db,5:0.##} {d.Voice,-10} pitch {d.Pitch} {d.Kind} struck={d.Struck} dur {d.DurTicks} (voice {d.VoiceIndex} note {d.NoteIndex})");
        }
        File.WriteAllText(outPath, sb.ToString());
    }
}
