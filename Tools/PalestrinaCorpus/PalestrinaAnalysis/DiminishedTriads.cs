namespace PalestrinaAnalysis;

/// <summary>How the corpus handles the diminished triad — the measurement ruling D108.3 requires
/// before ISS-135(b) can be designed. His words: "for them to be musical the context of use of
/// these diminished chords is crucially important, so we just don't stick them in without a full
/// understanding of how they are handled in the corpus."
///
/// The unit is a RUN, not a slice: a maximal chain of contiguous slices that are all the same
/// diminished triad (same root pitch class). A slice ends whenever ANY voice anywhere attacks or
/// releases, so one sounding diminished triad routinely spans several slices; voice-leading
/// questions — how each tritone tone is approached and left — are only meaningful on the run.
/// Slice-level counts are reported too, for continuity with §6.3.</summary>
public sealed class DiminishedRun
{
    public required Movement Mov;
    public long Start, End;
    public long Dur => End - Start;
    public int SliceCount;
    public int RootPc;                       // the diminished triad's root
    public string Inversion = "";            // root | first | second
    public int BassPitch, BassPc;
    public int DegreeRelFinal;               // root relative to the movement's final, semitones
    public int BassDegreeRelFinal;
    public int VoicesSounding;

    public string Onset = "";                // struck-together | one-voice-moves | by-release
    public int AttacksAtStart;
    public string PrecedeClass = "start", FollowClass = "end";
    public string BeatClass = "";
    public int Measure; public double Beat;
    public bool NearCadence;                 // a resolved suspension-cadence arrival within +/- 2 quarters

    // the two tones a tritone apart: the triad's root and its diminished fifth, as actually voiced
    public int LowerTritonePitch, UpperTritonePitch;
    public string TritoneVoicing = "";       // dim5 (root below) | aug4 (fifth below)
    public bool TritoneOverLowestVoice;      // one of the two IS the lowest sounding voice
    public string LowerVoice = "", UpperVoice = "";
    public string LowerApproach = "", UpperApproach = "";
    public string LowerDeparture = "", UpperDeparture = "";
    public string Resolution = "";           // contraction | expansion | similar | one-holds | broken

    public int RootDoubled, ThirdDoubled, FifthDoubled;
    public string DoubledMember = "";        // none | root | third | fifth | several
}

public static class DiminishedTriadAnalyzer
{
    const long Adjacent = NoteValue.Semiminim;   // the house "joined notes" tolerance, as elsewhere (ISS-164)

    public static List<DiminishedRun> Analyze(Movement mov, List<Slice> slices, List<long> resolvedArrivals)
    {
        var runs = new List<DiminishedRun>();
        int i = 0;
        while (i < slices.Count)
        {
            if (!(slices[i].IsTriad && slices[i].Quality == "dim")) { i++; continue; }
            int j = i;
            while (j + 1 < slices.Count
                   && slices[j].ContiguousWith(slices[j + 1])
                   && slices[j + 1].IsTriad && slices[j + 1].Quality == "dim"
                   && slices[j + 1].RootPc == slices[i].RootPc) j++;

            runs.Add(Build(mov, slices, i, j, resolvedArrivals));
            i = j + 1;
        }
        return runs;
    }

    static DiminishedRun Build(Movement mov, List<Slice> slices, int i, int j, List<long> arrivals)
    {
        var first = slices[i];
        var last = slices[j];
        var loc = mov.Locate(first.Start);
        var run = new DiminishedRun
        {
            Mov = mov, Start = first.Start, End = last.End, SliceCount = j - i + 1,
            RootPc = first.RootPc, Inversion = first.Inversion,
            BassPitch = first.Pitches[0], BassPc = CadenceAnalyzer.Mod12(first.Pitches[0]),
            VoicesSounding = first.VoicesSounding,
            AttacksAtStart = first.Attacks,
            Measure = loc.Measure, Beat = loc.Beat,
            BeatClass = mov.BeatStrengthAt(first.Start),
        };
        run.DegreeRelFinal = CadenceAnalyzer.Mod12(run.RootPc - mov.FinalPc);
        run.BassDegreeRelFinal = CadenceAnalyzer.Mod12(run.BassPc - mov.FinalPc);
        run.Onset = first.Attacks >= 2 ? "struck-together" : first.Attacks == 1 ? "one-voice-moves" : "by-release";
        if (i > 0 && slices[i - 1].ContiguousWith(first)) run.PrecedeClass = slices[i - 1].Class;
        else if (i > 0) run.PrecedeClass = "silence";
        if (j + 1 < slices.Count && last.ContiguousWith(slices[j + 1])) run.FollowClass = slices[j + 1].Class;
        else if (j + 1 < slices.Count) run.FollowClass = "silence";
        run.NearCadence = arrivals.Any(t => t >= run.Start - 2 * PositionalAnalyzer.Tpq
                                         && t <= run.End + 2 * PositionalAnalyzer.Tpq);

        // ---- doubling ----
        var (r, t3, f5) = SonorityAnalyzer.MemberCounts(first);
        run.RootDoubled = r; run.ThirdDoubled = t3; run.FifthDoubled = f5;
        var doubled = new List<string>();
        if (r >= 2) doubled.Add("root");
        if (t3 >= 2) doubled.Add("third");
        if (f5 >= 2) doubled.Add("fifth");
        run.DoubledMember = doubled.Count == 0 ? "none" : doubled.Count == 1 ? doubled[0] : "several";

        // ---- the tritone, as actually voiced ----
        int rootPc = run.RootPc, fifthPc = CadenceAnalyzer.Mod12(rootPc + 6);
        var rootVoice = LowestCarrying(mov, first.Start, rootPc);
        var fifthVoice = LowestCarrying(mov, first.Start, fifthPc);
        if (rootVoice == null || fifthVoice == null) return run;      // cannot happen in a complete triad

        var (rv, rn) = rootVoice.Value;
        var (fv, fn) = fifthVoice.Value;
        bool rootIsLower = rn.Pitch < fn.Pitch;
        var lower = rootIsLower ? (rv, rn) : (fv, fn);
        var upper = rootIsLower ? (fv, fn) : (rv, rn);

        run.LowerTritonePitch = lower.Item2.Pitch;
        run.UpperTritonePitch = upper.Item2.Pitch;
        run.TritoneVoicing = rootIsLower ? "dim5" : "aug4";
        run.TritoneOverLowestVoice = lower.Item2.Pitch == first.Pitches[0];
        run.LowerVoice = lower.Item1.Name;
        run.UpperVoice = upper.Item1.Name;

        run.LowerApproach = Approach(lower.Item1, lower.Item2, run.Start);
        run.UpperApproach = Approach(upper.Item1, upper.Item2, run.Start);
        run.LowerDeparture = Departure(lower.Item1, run.End, out int lowMove);
        run.UpperDeparture = Departure(upper.Item1, run.End, out int upMove);

        run.Resolution =
            run.LowerDeparture is "to-rest" or "ends" or "silent" || run.UpperDeparture is "to-rest" or "ends" or "silent" ? "broken"
            : lowMove == 0 || upMove == 0 ? "one-holds"
            : lowMove > 0 && upMove < 0 ? "contraction"
            : lowMove < 0 && upMove > 0 ? "expansion"
            : "similar";
        return run;
    }

    /// <summary>The lowest-sounding voice carrying this pitch class at a tick.</summary>
    static (VoicePart, CorpusNote)? LowestCarrying(Movement mov, long tick, int pc)
    {
        VoicePart? bv = null; CorpusNote? bn = null;
        foreach (var v in mov.Voices)
        {
            var n = v.NoteAt(tick);
            if (n == null || CadenceAnalyzer.Mod12(n.Pitch) != pc) continue;
            if (bn == null || n.Pitch < bn.Pitch) { bv = v; bn = n; }
        }
        return bn == null ? null : (bv!, bn);
    }

    /// <summary>How this tone was reached: held into the sonority, entered from a rest, or struck
    /// from a previous note (the signed melodic interval in semitones).</summary>
    static string Approach(VoicePart v, CorpusNote n, long runStart)
    {
        if (n.OnTick < runStart) return "held-into";
        int idx = v.Notes.IndexOf(n);
        if (idx <= 0) return "first-note";
        var prev = v.Notes[idx - 1];
        if (n.OnTick - prev.OffTick > Adjacent) return "from-rest";
        return (n.Pitch - prev.Pitch).ToString("+0;-0;0");
    }

    /// <summary>How this tone was left, and the signed semitone motion (0 when it holds on).</summary>
    static string Departure(VoicePart v, long runEnd, out int move)
    {
        move = 0;
        int idx = v.IndexOfNoteAt(runEnd - 1);
        if (idx < 0) return "silent";
        var held = v.Notes[idx];
        if (held.OffTick > runEnd) return "0";                  // still sounding past the sonority
        if (idx + 1 >= v.Notes.Count) return "ends";
        var next = v.Notes[idx + 1];
        if (next.OnTick - held.OffTick > Adjacent) return "to-rest";
        move = next.Pitch - held.Pitch;
        return move.ToString("+0;-0;0");
    }

    public static string IntervalClass(string signed) =>
        signed is "held-into" or "from-rest" or "first-note" or "to-rest" or "ends" or "silent" ? signed
        : !int.TryParse(signed, out int d) ? signed
        : d == 0 ? "held"
        : Math.Abs(d) <= 2 ? (d < 0 ? "step down" : "step up")
        : Math.Abs(d) <= 4 ? (d < 0 ? "third down" : "third up")
        : (d < 0 ? "leap down" : "leap up");
}
