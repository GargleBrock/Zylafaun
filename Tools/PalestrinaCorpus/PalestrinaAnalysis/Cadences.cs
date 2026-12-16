namespace PalestrinaAnalysis;

public enum SuspensionKind { None, SevenSix, FourThree, TwoThree, Other }

/// <summary>A detected cadential arrival (or an evaded preparation).</summary>
public sealed class CadenceEvent
{
    public required Movement Mov;
    public long T;                          // arrival tick (tenorizans/bassizans final onset)
    public int ResolutionPc;                // pitch class of the cadence unison/octave
    public VoicePart? Cantizans;
    public VoicePart? Tenorizans;           // null for the bassizans-only (4-3) form
    public int CantizansRise;               // +1 semitone or +2 whole tone into the final
    public int TenorizansFall;              // 1 = half step (phrygian family), 2 = whole step
    public bool CantizansAbove;             // cantizans sounds above the tenorizans
    public int KernelIntervalBefore;        // semitones between penults (signed, cantizans - tenorizans)
    public SuspensionKind Susp = SuspensionKind.None;
    public long SuspOnset = -1;             // tick where the dissonance begins
    public long SuspLen;                    // dissonance length in ticks
    public string OrnamentFigure = "";      // cantizans notes between suspension and arrival, relative to final
    public bool ArrivalTied;                // cantizans reaches the final pitch before T and holds through it
    public string BassMotion = "none";      // motion of the lowest voice into T
    public string BassVoiceName = "";
    public bool BassIsKernelVoice;
    public string Sonority = "";            // pitch-class content at arrival, relative to final
    public string SonoritySet = "";         // the raw relative pitch classes, e.g. "0+4+7"
    public bool MovementFinal;
    public bool FullStop;                   // all voices rest shortly after the arrival
    public bool PhraseFinal;                // arrival ends the phrase of a kernel voice
    public bool Evaded;
    public string EvasionKind = "";
    public int KernelCount = 1;             // merged simultaneous kernels (e.g. doubled detection)

    public (int Measure, double Beat) Where => Mov.Locate(T);
}

public static class CadenceAnalyzer
{
    // ISS-164. Adjacent was written 96 ticks and described as "an eighth at div 192" — the
    // transcription's shortest ordinary value, which is a SEMIMINIM in original values, so it
    // doubles.
    const long Adjacent = NoteValue.Semiminim;   // max rest between "joined" notes inside a formula

    /// <summary>How far back the cantizans's final-pitch run may reach before the arrival: past
    /// this it is a static voice, not an ascent into the cadence tone. Written 768 ticks and
    /// described as "a whole note", which is the ambiguity ISS-164 is about — 768 ticks was a
    /// BREVE of music in the transcription and is a SEMIBREVE now, while the words "a whole note"
    /// describe the notation and are true of both. Left at a semibreve, which is what the words
    /// say and what the tighter reading of the cadence approach wants; the report measures the
    /// breve alternative beside it so the choice rests on the difference rather than on a
    /// preference. Settable for exactly that probe.</summary>
    public static long RunSpanMax = NoteValue.Semibreve;

    public static List<CadenceEvent> Analyze(Movement mov)
    {
        var events = new List<CadenceEvent>();

        // ---- Pass 1: cantizans + tenorizans kernels (the two-voice clausula) ----
        foreach (var ten in mov.Voices)
        foreach (var can in mov.Voices)
        {
            if (ReferenceEquals(ten, can)) continue;
            for (int i = 1; i < ten.Notes.Count; i++)
            {
                var fin = ten.Notes[i];
                var prev = ten.Notes[i - 1];
                int fall = prev.Pitch - fin.Pitch;
                if (fall != 1 && fall != 2) continue;
                if (fin.OnTick - prev.OffTick > Adjacent) continue;
                long T = fin.OnTick;

                int ci = can.IndexOfNoteAt(T);
                if (ci < 0) continue;
                int q = can.Notes[ci].Pitch;
                if (Mod12(q - fin.Pitch) != 0) continue;

                // walk back through the final-pitch run (arrival note, tied anticipation, restruck anticipation)
                int runStart = ci;
                while (runStart > 0
                       && can.Notes[runStart - 1].Pitch == q
                       && can.Notes[runStart].OnTick - can.Notes[runStart - 1].OffTick <= Adjacent)
                    runStart--;
                if (runStart == 0) continue;
                if (T - can.Notes[runStart].OnTick > RunSpanMax) continue;   // static voice, not an ascent into T
                var penult = can.Notes[runStart - 1];
                if (can.Notes[runStart].OnTick - penult.OffTick > Adjacent) continue;
                int rise = q - penult.Pitch;
                if (rise != 1 && rise != 2) continue;

                var ev = new CadenceEvent
                {
                    Mov = mov,
                    T = T,
                    ResolutionPc = Mod12(q),
                    Cantizans = can,
                    Tenorizans = ten,
                    CantizansRise = rise,
                    TenorizansFall = fall,
                    CantizansAbove = q > fin.Pitch || (q == fin.Pitch && can.Rank < ten.Rank),
                    KernelIntervalBefore = penult.Pitch - prev.Pitch,
                    ArrivalTied = can.Notes[ci].OnTick < T,
                };

                DetectSuspension(ev, can, ten, prev, q, runStart);
                events.Add(ev);
            }
        }

        // ---- Pass 2: bassizans-only form — suspended 4th over the lowest voice, which then leaps to the final ----
        foreach (var bas in mov.Voices)
        foreach (var can in mov.Voices)
        {
            if (ReferenceEquals(bas, can)) continue;
            for (int i = 1; i < bas.Notes.Count; i++)
            {
                var fin = bas.Notes[i];
                var prev = bas.Notes[i - 1];
                int leap = fin.Pitch - prev.Pitch;
                if (leap != -7 && leap != 5) continue;              // falls a fifth or rises a fourth
                if (fin.OnTick - prev.OffTick > Adjacent) continue;
                long T = fin.OnTick;

                int ci = can.IndexOfNoteAt(T);
                if (ci < 0) continue;
                int q = can.Notes[ci].Pitch;
                if (Mod12(q - fin.Pitch) != 0) continue;
                if (q <= fin.Pitch) continue;                        // cantizans sits above the bass

                // suspension: cantizans held across the onset of prev, a 4th (or 11th) above it
                var held = can.NoteAt(prev.OnTick);
                if (held == null || held.OnTick >= prev.OnTick) continue;
                if (held.Pitch != q) continue;
                int over = Mod12(held.Pitch - prev.Pitch);
                if (over != 5 && over != 6) continue;

                // resolution figure: cantizans steps down within prev, then regains q at/before T
                int runStart = ci;
                while (runStart > 0
                       && can.Notes[runStart - 1].Pitch == q
                       && can.Notes[runStart].OnTick - can.Notes[runStart - 1].OffTick <= Adjacent)
                    runStart--;
                if (runStart == 0) continue;
                var penult = can.Notes[runStart - 1];
                if (penult.OnTick <= prev.OnTick) continue;   // resolution figure must come after the dissonance forms
                int rise = q - penult.Pitch;
                if (rise != 1 && rise != 2) continue;

                var ev = new CadenceEvent
                {
                    Mov = mov,
                    T = T,
                    ResolutionPc = Mod12(q),
                    Cantizans = can,
                    Tenorizans = null,
                    CantizansRise = rise,
                    TenorizansFall = 0,
                    CantizansAbove = true,
                    KernelIntervalBefore = penult.Pitch - prev.Pitch,
                    Susp = SuspensionKind.FourThree,
                    SuspOnset = prev.OnTick,
                    ArrivalTied = can.Notes[ci].OnTick < T,
                };
                FillSuspensionTail(ev, can, q, prev.OnTick, T);
                events.Add(ev);
            }
        }

        var merged = Merge(events);
        foreach (var ev in merged) Contextualize(ev);

        // ---- Pass 3: evaded cadences — cadential suspension whose expected arrival never comes ----
        foreach (var ev in DetectEvaded(mov, merged)) { Contextualize(ev); merged.Add(ev); }

        merged.Sort((a, b) => a.T.CompareTo(b.T));
        if (merged.Count > 0)
        {
            long maxT = merged.Where(e => !e.Evaded).Select(e => e.T).DefaultIfEmpty(-1).Max();
            foreach (var e in merged) e.MovementFinal = !e.Evaded && e.T == maxT;
        }
        return merged;
    }

    static void DetectSuspension(CadenceEvent ev, VoicePart can, VoicePart ten, CorpusNote tenPenult, int q, int runStart)
    {
        long t0 = tenPenult.OnTick;
        var held = can.NoteAt(t0);
        if (held == null || held.OnTick >= t0 || held.Pitch != q) return;   // no note held over into the dissonance
        if (can.Notes[runStart - 1].OnTick <= t0) return;   // held note never resolves down AFTER the dissonance forms — a pre-reached final, not a suspension
        int diff = q - tenPenult.Pitch;
        int cls = Mod12(Math.Abs(diff));
        if (diff > 0 && (cls == 10 || cls == 11)) ev.Susp = SuspensionKind.SevenSix;
        else if (diff > 0 && (cls == 5 || cls == 6)) ev.Susp = SuspensionKind.FourThree;
        else if (diff < 0 && (cls == 10 || cls == 11)) ev.Susp = SuspensionKind.TwoThree; // cantizans below: 2nd inverted
        else if (diff < 0 && (cls == 1 || cls == 2)) ev.Susp = SuspensionKind.TwoThree;
        else if (cls is 1 or 2) ev.Susp = SuspensionKind.Other;
        else return;                                                        // consonant hold — not a suspension
        ev.SuspOnset = t0;
        FillSuspensionTail(ev, can, q, t0, ev.T);
    }

    /// <summary>Fills SuspLen and the ornament figure: cantizans notes strictly between leaving the suspended
    /// pitch and the arrival, written as semitone offsets from the final with durations in eighths.</summary>
    static void FillSuspensionTail(CadenceEvent ev, VoicePart can, int q, long t0, long T)
    {
        int firstAway = -1;
        for (int k = 0; k < can.Notes.Count; k++)
        {
            var n = can.Notes[k];
            if (n.OnTick <= t0) continue;
            if (n.OnTick >= T) break;
            if (n.Pitch != q) { firstAway = k; break; }
        }
        if (firstAway < 0) return;
        ev.SuspLen = can.Notes[firstAway].OnTick - t0;
        var parts = new List<string>();
        for (int k = firstAway; k < can.Notes.Count && can.Notes[k].OnTick < T; k++)
        {
            var n = can.Notes[k];
            parts.Add($"{n.Pitch - q}:{n.Dur / 96.0:0.##}");
        }
        ev.OrnamentFigure = string.Join(" ", parts);
    }

    static void Contextualize(CadenceEvent ev)
    {
        var mov = ev.Mov;
        long T = ev.T;

        // lowest voice at arrival and its motion into T
        var low = mov.LowestAt(T + 1);
        if (low != null)
        {
            var (lv, ln) = low.Value;
            ev.BassVoiceName = lv.Name;
            ev.BassIsKernelVoice = ReferenceEquals(lv, ev.Cantizans) || ReferenceEquals(lv, ev.Tenorizans);
            if (ln.OnTick < T) ev.BassMotion = "held";
            else
            {
                int idx = lv.Notes.IndexOf(ln);
                if (idx <= 0) ev.BassMotion = "first-note";
                else if (ln.OnTick - lv.Notes[idx - 1].OffTick > Adjacent) ev.BassMotion = "enters-from-rest";
                else
                {
                    int d = ln.Pitch - lv.Notes[idx - 1].Pitch;
                    ev.BassMotion = d switch
                    {
                        -7 => "falls-5th",
                        5 => "rises-4th",
                        7 => "rises-5th",
                        -5 => "falls-4th",
                        -12 => "falls-8ve",
                        12 => "rises-8ve",
                        _ when Math.Abs(d) <= 2 => d < 0 ? "steps-down" : d > 0 ? "steps-up" : "restruck",
                        _ => $"leap({d:+0;-0})",
                    };
                }
            }
        }

        // sonority at arrival, relative to the resolution pitch class
        var pcs = new SortedSet<int>();
        foreach (var v in mov.Voices)
        {
            var n = v.NoteAt(T + 1);
            if (n != null) pcs.Add(Mod12(n.Pitch - ev.ResolutionPc));
        }
        ev.SonoritySet = string.Join("+", pcs);
        bool has3 = pcs.Contains(3) || pcs.Contains(4);
        bool has5 = pcs.Contains(7);
        bool foreign = pcs.Any(pc => pc is not (0 or 3 or 4 or 7));
        ev.Sonority = foreign ? "other"
            : has3 && has5 ? "with-3rd-and-5th"
            : has3 ? "with-3rd"
            : has5 ? "with-5th"
            : "unison-8ve-only";

        // full stop: within a breve after T there is a span >= a quarter where no voice sounds
        long searchEnd = Math.Min(T + 1536, mov.LastOffTick);
        ev.FullStop = false;
        for (long t = T; t + 192 <= searchEnd; t += 96)
        {
            if (!mov.AnyVoiceSoundingIn(t, t + 192)) { ev.FullStop = true; break; }
        }
        if (!ev.FullStop && T + 192 > mov.LastOffTick) ev.FullStop = true;   // movement end

        // phrase-final: the arrival note ends a kernel voice's phrase
        ev.PhraseFinal = false;
        foreach (var v in new[] { ev.Cantizans, ev.Tenorizans })
        {
            if (v == null) continue;
            int idx = v.IndexOfNoteAt(T + 1);
            if (idx < 0) idx = v.IndexOfNoteAt(T);
            if (idx < 0) continue;
            var ph = v.PhraseOfNoteIndex(idx);
            if (ph != null && idx == ph.EndIndex) ev.PhraseFinal = true;
        }
    }

    /// <summary>Cadential suspensions that resolve their dissonance but never reach the unison/octave arrival.</summary>
    static IEnumerable<CadenceEvent> DetectEvaded(Movement mov, List<CadenceEvent> resolved)
    {
        foreach (var lowv in mov.Voices)
        foreach (var can in mov.Voices)
        {
            if (ReferenceEquals(lowv, can)) continue;
            for (int i = 0; i < lowv.Notes.Count; i++)
            {
                var mn = lowv.Notes[i];
                long t0 = mn.OnTick;
                var held = can.NoteAt(t0);
                if (held == null || held.OnTick >= t0) continue;
                int diff = held.Pitch - mn.Pitch;
                if (diff <= 0) continue;
                int cls = Mod12(diff);
                if (cls != 10 && cls != 11 && cls != 5 && cls != 6) continue;   // 7th or 4th above the moving voice

                // the held voice must resolve down by step while the lower note still sounds
                int hi = can.Notes.IndexOf(held);
                if (hi + 1 >= can.Notes.Count) continue;
                var res = can.Notes[hi + 1];
                if (res.OnTick - held.OffTick > Adjacent) continue;
                int down = held.Pitch - res.Pitch;
                if (down != 1 && down != 2) continue;
                if (res.OnTick >= mn.OffTick) continue;

                int expectedPc = Mod12(held.Pitch);
                // did a resolved cadence with this pitch class arrive within a breve?
                bool arrives = resolved.Any(e => !e.Evaded && e.ResolutionPc == expectedPc
                                                  && e.T > t0 && e.T <= t0 + 1536);
                if (arrives) continue;
                // also: the same pair might still complete regularly without being in 'resolved'
                // (should not happen — pass 1 is exhaustive), so classify what the lower voice did next.
                string kind;
                if (i + 1 >= lowv.Notes.Count) kind = "lower-voice-stops";
                else
                {
                    var nxt = lowv.Notes[i + 1];
                    if (nxt.OnTick - mn.OffTick > Adjacent) kind = "lower-voice-rests";
                    else
                    {
                        int d = nxt.Pitch - mn.Pitch;
                        if (d == 0) kind = "lower-restruck";
                        else if (d == -1 || d == -2)
                        {
                            // lower voice did step down. If the held voice now forms a new 7th over it,
                            // this is a link in a descending suspension chain, not an evaded cadence.
                            var upNow = can.NoteAt(nxt.OnTick + 1);
                            if (upNow != null)
                            {
                                int now = Mod12(upNow.Pitch - nxt.Pitch);
                                if (upNow.Pitch > nxt.Pitch && (now == 10 || now == 11)) continue;
                                if (now == 0) kind = "irregular-arrival(no-cantizans-step)";
                                else kind = "cantizans-deflected";
                            }
                            else kind = "cantizans-rests";
                        }
                        else if (d == 1 || d == 2) kind = "lower-steps-up";           // motion to the degree above
                        else kind = $"lower-leaps({d:+0;-0})";
                    }
                }
                yield return new CadenceEvent
                {
                    Mov = mov,
                    T = res.OnTick,
                    ResolutionPc = expectedPc,
                    Cantizans = can,
                    Tenorizans = lowv,
                    CantizansRise = 0,
                    TenorizansFall = 0,
                    CantizansAbove = true,
                    Susp = (cls == 10 || cls == 11) ? SuspensionKind.SevenSix : SuspensionKind.FourThree,
                    SuspOnset = t0,
                    SuspLen = res.OnTick - t0,
                    Evaded = true,
                    EvasionKind = kind,
                };
            }
        }
    }

    static List<CadenceEvent> Merge(List<CadenceEvent> raw)
    {
        var merged = new List<CadenceEvent>();
        foreach (var pcGrp in raw.GroupBy(e => e.ResolutionPc))
        {
            var sorted = pcGrp.OrderBy(e => e.T).ToList();
            int i = 0;
            while (i < sorted.Count)
            {
                int j = i + 1;
                while (j < sorted.Count && sorted[j].T - sorted[j - 1].T <= Adjacent) j++;
                var cluster = sorted.GetRange(i, j - i);
                var best = cluster.OrderByDescending(e => e.Susp != SuspensionKind.None)
                              .ThenByDescending(e => e.Tenorizans != null)
                              .ThenBy(e => e.Cantizans!.Rank)
                              .First();
                best.KernelCount = cluster.Count;
                merged.Add(best);
                i = j;
            }
        }
        return merged;
    }

    public static int Mod12(int v) => ((v % 12) + 12) % 12;
}
