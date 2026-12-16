using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PalestrinaAnalysis;

/// <summary>One note's involvement in a dissonant configuration, with its melodic classification.
/// Dissonance = interval class 1 or 2 against any sounding voice, or a 4th/tritone above the
/// lowest sounding voice (the 4th between upper voices is consonant; the 4th/tritone-over-bass
/// dissonance is attributed to the upper note).</summary>
public sealed class DissonanceEvent
{
    public required string File, Voice;
    public int Rank, Pitch;
    public string Position = "";             // ISS-162: report on this, never on Rank
    public int VoiceIndex = -1, NoteIndex = -1;   // where the tone lives, so a caller can remove it
    public long Tick, DurTicks;
    public bool Struck;                      // dissonant at the note's own onset (else it became dissonant while held)
    public string Kind = "";
    // struck kinds: passing | neighbor | cambiata | escape | appoggiatura | anticipation | agent-of-suspension | entered-from-rest | other-struck
    // held kinds:   suspension | passive-hold | irregular-hold
    public string BeatClass = "";
    public int Measure; public double Beat;
    /// <summary>C99: Jeppesen's consonant fourth — a fourth over the lowest voice struck on a
    /// weak tactus position, held dissonant across the strong one and resolving down by step.
    /// Graded a held "suspension" from that strong position (Tick, BeatClass and Measure/Beat
    /// are the strong position's); its weak-position entry is taken as consonant, no event.</summary>
    public bool ConsonantFourth;
}

public static class DissonanceAnalyzer
{
    const long Adjacent = NoteValue.Semiminim;   // the house "joined notes" tolerance (ISS-164: was 96, a transcription eighth)
    public static List<DissonanceEvent> Analyze(Movement mov)
    {
        var events = new List<DissonanceEvent>();
        var bounds = new SortedSet<long>();
        foreach (var v in mov.Voices) foreach (var n in v.Notes) { bounds.Add(n.OnTick); bounds.Add(n.OffTick); }
        var bl = bounds.ToList();

        for (int vi = 0; vi < mov.Voices.Count; vi++)
        {
            var v = mov.Voices[vi];
            for (int ni = 0; ni < v.Notes.Count; ni++)
            {
                var n = v.Notes[ni];
                // sample ticks: onset plus every boundary strictly inside the note
                var ticks = new List<long> { n.OnTick };
                int bi = bl.BinarySearch(n.OnTick);
                if (bi < 0) bi = ~bi; else bi++;
                for (; bi < bl.Count && bl[bi] < n.OffTick; bi++) ticks.Add(bl[bi]);

                bool wasDiss = false; long dissStart = -1; bool struckAtOnset = false;
                foreach (var t in ticks)
                {
                    bool d = DissonantAt(mov, v, n, t);
                    if (d && !wasDiss) { dissStart = t; if (t == n.OnTick) struckAtOnset = true; }
                    if (!d && wasDiss)
                    {
                        Emit(events, mov, v, n, vi, ni, dissStart, t - dissStart, dissStart == n.OnTick && struckAtOnset, endedEarly: true);
                        dissStart = -1;
                    }
                    wasDiss = d;
                }
                if (wasDiss)
                    Emit(events, mov, v, n, vi, ni, dissStart, n.OffTick - dissStart, dissStart == n.OnTick && struckAtOnset, endedEarly: false);
            }
        }
        return events;
    }

    public static bool DissonantAt(Movement mov, VoicePart voice, CorpusNote n, long t)
    {
        int lowest = n.Pitch; bool any = false;
        var others = new List<int>();
        foreach (var v in mov.Voices)
        {
            if (ReferenceEquals(v, voice)) continue;
            var o = v.NoteAt(t);
            if (o == null) continue;
            others.Add(o.Pitch);
            if (o.Pitch < lowest) lowest = o.Pitch;
            any = true;
        }
        if (!any) return false;
        foreach (var p in others)
            if (SonorityAnalyzer.Ic(p - n.Pitch) is 1 or 2) return true;
        if (n.Pitch > lowest && ((n.Pitch - lowest) % 12 + 12) % 12 is 5 or 6) return true;
        return false;
    }

    static void Emit(List<DissonanceEvent> events, Movement mov, VoicePart v, CorpusNote n, int vi, int ni,
                     long start, long dur, bool struck, bool endedEarly)
    {
        CorpusNote? prev = ni > 0 && n.OnTick - v.Notes[ni - 1].OffTick <= Adjacent ? v.Notes[ni - 1] : null;
        CorpusNote? next = ni + 1 < v.Notes.Count && v.Notes[ni + 1].OnTick - n.OffTick <= Adjacent ? v.Notes[ni + 1] : null;

        // C99: the consonant fourth is graded as the suspension it becomes on the strong
        // position, so the held branch below names it.
        bool consonantFourth = false;
        if (struck && !endedEarly && ConsonantFourthStrongTick(mov, v, n, next) is long strong)
        {
            consonantFourth = true;
            start = strong; dur = n.OffTick - strong; struck = false;
        }

        var ev = new DissonanceEvent
        {
            File = mov.RelPath, Voice = v.Name, Rank = v.Rank, Position = v.Position, Pitch = n.Pitch,
            VoiceIndex = vi, NoteIndex = ni,
            Tick = start, DurTicks = dur, Struck = struck, ConsonantFourth = consonantFourth,
        };
        var loc = mov.Locate(start);
        ev.Measure = loc.Measure; ev.Beat = loc.Beat;
        // Measured at the tick the DISSONANCE begins, not at the note's onset — for a held
        // note those differ, and it is the clash that has a metric position worth recording.
        ev.BeatClass = mov.BeatStrengthAt(start);

        if (!struck)
        {
            if (endedEarly) ev.Kind = "passive-hold";          // the clashing voice moved away first
            else if (next != null && (n.Pitch - next.Pitch) is 1 or 2) ev.Kind = "suspension";
            else ev.Kind = "irregular-hold";
        }
        else
        {
            // agent test: the clash at onset is only with notes held over, one of which behaves as a suspension
            if (IsAgentOfSuspension(mov, v, n)) ev.Kind = "agent-of-suspension";
            else if (prev == null) ev.Kind = "entered-from-rest";
            else if (next == null) ev.Kind = "other-struck";
            else
            {
                int din = n.Pitch - prev.Pitch, dout = next.Pitch - n.Pitch;
                bool stepIn = Math.Abs(din) is 1 or 2, stepOut = Math.Abs(dout) is 1 or 2;
                if (dout == 0 && din is -1 or -2) ev.Kind = "anticipation";
                else if (stepIn && stepOut && Math.Sign(dout) == Math.Sign(din)) ev.Kind = "passing";
                else if (stepIn && stepOut) ev.Kind = "neighbor";
                else if (stepIn && dout is -3 or -4) ev.Kind = IsCambiata(mov, v, n) ? "cambiata" : "escape";
                else if (stepIn) ev.Kind = "escape";
                else if (stepOut) ev.Kind = "appoggiatura";
                else ev.Kind = "other-struck";
            }
        }
        events.Add(ev);
    }

    /// <summary>C99, Jeppesen's consonant fourth: the note is struck on a WEAK tactus position a
    /// perfect fourth above the lowest other sounding voice, sounds dissonant to its end (the
    /// caller's run), reaches a strong tactus position while doing so, and resolves into the
    /// joined next note by a step down. Returns that first strong position, or null.</summary>
    static long? ConsonantFourthStrongTick(Movement mov, VoicePart voice, CorpusNote n, CorpusNote? next)
    {
        if (next == null || (n.Pitch - next.Pitch) is not (1 or 2)) return null;
        if (mov.BeatStrengthAt(n.OnTick) != "weak-quarter") return null;
        int lowest = int.MaxValue;
        foreach (var v in mov.Voices)
        {
            if (ReferenceEquals(v, voice)) continue;
            var o = v.NoteAt(n.OnTick);
            if (o != null && o.Pitch < lowest) lowest = o.Pitch;
        }
        if (lowest == int.MaxValue || n.Pitch <= lowest || (n.Pitch - lowest) % 12 != 5) return null;
        for (long t = n.OnTick + NoteValue.Semiminim; t < n.OffTick; t += NoteValue.Semiminim)
            if (mov.BeatStrengthAt(t) == "strong-quarter") return t;
        return null;
    }

    /// <summary>True when the note's onset-clash is only with held-over notes and at least one of
    /// those resolves as a suspension (its own downward step) — the striking note is then the
    /// suspension's agent, not itself an ornamental dissonance.</summary>
    static bool IsAgentOfSuspension(Movement mov, VoicePart voice, CorpusNote n)
    {
        bool anyHeldSuspension = false;
        // C99: a fourth or tritone clashes only above the LOWEST sounding voice, as in
        // DissonantAt; between upper voices it is consonant.
        int lowest = n.Pitch;
        foreach (var v in mov.Voices)
            if (v.NoteAt(n.OnTick) is { } s && s.Pitch < lowest) lowest = s.Pitch;
        foreach (var v in mov.Voices)
        {
            if (ReferenceEquals(v, voice)) continue;
            var o = v.NoteAt(n.OnTick);
            if (o == null) continue;
            bool fourthPair = Math.Min(o.Pitch, n.Pitch) == lowest;
            bool clash = SonorityAnalyzer.Ic(o.Pitch - n.Pitch) is 1 or 2
                || (fourthPair && o.Pitch > n.Pitch && ((o.Pitch - n.Pitch) % 12 + 12) % 12 is 5 or 6)
                || (fourthPair && n.Pitch > o.Pitch && ((n.Pitch - o.Pitch) % 12 + 12) % 12 is 5 or 6);
            if (!clash) continue;
            if (o.OnTick >= n.OnTick) return false;            // a simultaneously struck clash: genuine struck dissonance
            int oi = v.Notes.IndexOf(o);
            if (oi + 1 < v.Notes.Count
                && v.Notes[oi + 1].OnTick - o.OffTick <= Adjacent
                && (o.Pitch - v.Notes[oi + 1].Pitch) is 1 or 2)
                anyHeldSuspension = true;
        }
        return anyHeldSuspension;
    }

    /// <summary>The nota cambiata: step down onto the dissonance, leap down a third, then step up.</summary>
    static bool IsCambiata(Movement mov, VoicePart v, CorpusNote n)
    {
        int i = v.Notes.IndexOf(n);
        if (i < 1 || i + 2 >= v.Notes.Count) return false;
        var prev = v.Notes[i - 1]; var n2 = v.Notes[i + 1]; var n3 = v.Notes[i + 2];
        if (n.OnTick - prev.OffTick > Adjacent || n2.OnTick - n.OffTick > Adjacent || n3.OnTick - n2.OffTick > Adjacent) return false;
        return (prev.Pitch - n.Pitch) is 1 or 2 && (n.Pitch - n2.Pitch) is 3 or 4 && (n3.Pitch - n2.Pitch) is 1 or 2;
    }
}
