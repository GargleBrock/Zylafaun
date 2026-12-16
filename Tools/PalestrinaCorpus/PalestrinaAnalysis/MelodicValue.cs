using System.Text;

namespace PalestrinaAnalysis;

/// <summary>The melodic-value measurement commission (spec:
/// `Design, etc\PALESTRINA_MELODIC_VALUE_MEASUREMENT_SPEC.md`, written 2026-08-17 in the
/// counterpoint thread; executed here 2026-08-18). Two batteries:
///
/// Battery A — duration patterns and subdivision, the ISS-152 consumer: run lengths of fast
/// values, the span-division census (the corpus counterpart of the engine's shape-on-slot
/// table), and the fusa dossier.
///
/// Battery B — melodic interval conditioned on note value, the ISS-170 consumer: the
/// interval-by-value cross table (canonical conditioning = the SHORTER of the two flanking
/// notes, first-note conditioning published beside it as the bound, the D171 pattern), leap
/// recovery by value, successive same-direction leaps by value, and the absence inventory.
///
/// Everything melodic is taken WITHIN phrases (never across a rest), matching §3.1–3.2, so
/// the duration-blind totals those sections published are exact checksums for these cuts.
/// Voices bucket by POSITION (ISS-162); formal stations are §13's regimes via
/// <see cref="Vocabulary.StationAt"/>.</summary>
public static class MelodicValueAnalyzer
{
    /// <summary>Value classes for conditioning, coarsest first. A class covers its plain value
    /// together with the dotted and triplet prolongations that do not reach the next plain
    /// value: "semiminim" is any duration above a fusa up to a dotted semiminim (288 ticks),
    /// "minim" anything above that up to a dotted minim, and so on. The exact durations inside
    /// each class are published in the report so the grouping hides nothing.</summary>
    public static readonly string[] ValueOrder = { "fusa", "semiminim", "minim", "semibreve", "breve+" };

    public static string ValueClass(long dur) =>
        dur <= NoteValue.Fusa ? "fusa"
        : dur <= NoteValue.Semiminim + NoteValue.Fusa ? "semiminim"
        : dur <= NoteValue.Minim + NoteValue.Semiminim ? "minim"
        : dur <= NoteValue.Semibreve + NoteValue.Minim ? "semibreve"
        : "breve+";

    /// <summary>Interval families for the cross table, direction kept. The spec's list plus the
    /// three families that occur only as defects (tritone, 7th, beyond the octave), kept so the
    /// table's rows sum to every interval and an absence is visible as a zero.</summary>
    public static string IntervalFamily(int d)
    {
        int a = Math.Abs(d);
        string b = a switch
        {
            0 => "repeat", 1 or 2 => "step", 3 or 4 => "3rd", 5 => "4th", 6 => "tritone",
            7 => "5th", 8 => "m6", 9 => "M6", 10 or 11 => "7th", 12 => "8ve", _ => ">8ve",
        };
        return a == 0 ? b : b + (d > 0 ? " up" : " down");
    }

    /// <summary>IntervalFamily with the direction folded off, for compact report columns.</summary>
    public static string IntervalFamilyAbs(int d) => IntervalFamily(Math.Abs(d));

    // ---------------------------------------------------------------- rows ----

    /// <summary>One maximal chain of consecutive notes at or below a value ceiling — no rest
    /// and no longer note inside it (a(a) of the spec).</summary>
    public sealed class RunRow
    {
        public required string File, Voice, Position, Ceiling;   // ceiling: "semiminim" / "fusa"
        public long StartTick;
        public int Measure, Length;
    }

    /// <summary>One fusa (a note at or below 96 ticks), with everything the dossier asks
    /// (a(c) of the spec). Approach/Departure are signed semitones within the phrase, null at
    /// a phrase edge.</summary>
    public sealed class FusaRow
    {
        public required string File, Voice, Position, BeatClass, Station;
        public long Tick;
        public int Measure;
        public double Beat, DurQ;
        public int RunLength, RunIndex;          // standing within its maximal fusa chain
        public int? Approach, Departure;
        public double? QuartersToArrival;        // to the NEXT suspension-cadence arrival, if any
    }

    /// <summary>One interval whose existence the practice all but forbids at its speed
    /// (b(g) of the spec): a leap of a 4th or larger flanked by a fusa, or a 5th or larger
    /// flanked by a semiminim-class note. Every occurrence is listed; nothing is truncated.</summary>
    public sealed class AbsenceRow
    {
        public required string Rule, File, Voice, Position, Station;
        public long Tick;                        // onset of the SECOND note of the pair
        public int Measure;
        public double Beat;
        public int IntervalSemis;
        public required string PrevName, NextName;
        public double PrevDurQ, NextDurQ;
    }

    public sealed class LeapRow
    {
        public required string PairClass, Position;
        public int Leap;                         // signed semitones, |leap| >= 5
        public int? Next;                        // following interval in the phrase, if any
    }

    public sealed class Result
    {
        // (a) run-length distribution: (ceiling, position, length) -> count of runs
        public readonly Dictionary<(string Ceil, string Pos, int Len), long> RunLengths = new();
        public readonly List<RunRow> FusaRunsOf3Plus = new();
        public RunRow? LongestFusaRun, LongestSemiminimRun;

        // (b) span-division census: (spanValue, position, station, pattern) -> count of spans
        public readonly Dictionary<(string Span, string Pos, string Station, string Pattern), long> Spans = new();

        // (c) the fusa dossier
        public readonly List<FusaRow> Fusas = new();

        // (d) interval-by-value: (conditioning, position, station, valueClass, family) -> count
        public readonly Dictionary<(string Cond, string Pos, string Station, string VClass, string Family), long> IntervalByValue = new();

        // exact durations inside each value class, so the class grouping hides nothing
        public readonly Dictionary<(string VClass, long DurTicks), long> ClassContents = new();

        // (e) leap recovery by value — kept per leap, aggregated by the report
        public readonly List<LeapRow> Leaps = new();

        // (f) successive same-direction leaps (>= 3rd each, §3.1's definition): class of the
        // triple = the shortest of its three notes' classes
        public readonly Dictionary<(string VClass, int A, int B), long> Successive = new();
        public readonly Dictionary<string, long> IntervalsByTripleClass = new();   // denominator per class

        // (g) the absence inventory
        public readonly List<AbsenceRow> Absences = new();

        public long IntervalTotal;               // checksum against §3.1's 624,804
    }

    // ------------------------------------------------------------- analysis ----

    /// <summary>Measures one movement into the shared result. <paramref name="arrivals"/> is
    /// the sorted suspension-cadence arrival ticks §13's stations are defined on.</summary>
    public static void Analyze(Movement mov, List<long> arrivals, Result r)
    {
        foreach (var v in mov.Voices)
        {
            Runs(mov, v, "semiminim", NoteValue.Semiminim, r);
            Runs(mov, v, "fusa", NoteValue.Fusa, r);
            SpanCensus(mov, v, "minim", NoteValue.Minim, arrivals, r);
            SpanCensus(mov, v, "semibreve", NoteValue.Semibreve, arrivals, r);
            FusaDossier(mov, v, arrivals, r);
            Intervals(mov, v, arrivals, r);
        }
    }

    /// <summary>(a) Maximal chains of consecutive notes with Dur &lt;= ceiling. "Consecutive"
    /// is literal: the next note attacks the tick this one ends; any rest breaks the chain, and
    /// so does any longer note.</summary>
    static void Runs(Movement mov, VoicePart v, string ceilName, long ceiling, Result r)
    {
        int i = 0;
        while (i < v.Notes.Count)
        {
            if (v.Notes[i].Dur > ceiling) { i++; continue; }
            int start = i;
            while (i + 1 < v.Notes.Count && v.Notes[i + 1].Dur <= ceiling
                   && v.Notes[i + 1].OnTick == v.Notes[i].OffTick) i++;
            int len = i - start + 1;
            var key = (ceilName, v.Position, len);
            r.RunLengths[key] = r.RunLengths.GetValueOrDefault(key) + 1;
            var row = new RunRow
            {
                File = mov.RelPath, Voice = v.Name, Position = v.Position, Ceiling = ceilName,
                StartTick = v.Notes[start].OnTick, Measure = mov.Locate(v.Notes[start].OnTick).Measure,
                Length = len,
            };
            if (ceilName == "fusa")
            {
                if (len >= 3) r.FusaRunsOf3Plus.Add(row);
                if (r.LongestFusaRun == null || len > r.LongestFusaRun.Length) r.LongestFusaRun = row;
            }
            else if (r.LongestSemiminimRun == null || len > r.LongestSemiminimRun.Length) r.LongestSemiminimRun = row;
            i++;
        }
    }

    /// <summary>(b) The attack pattern inside every grid-aligned span of one voice — the direct
    /// counterpart of the engine's shape-on-slot table. The grid runs from tick 0 in steps of
    /// the span value (the minim grid is the tactus grid in every meter this corpus uses); only
    /// spans overlapping the voice's own sounding range [first onset, last release) are
    /// counted, so a voice that has not yet entered contributes nothing.
    ///
    /// The pattern is a literal token string read left to right across the span:
    /// `A&lt;q&gt;` a note attacked inside the span sounding q quarters OF THE SPAN (truncated
    /// at the span's end — the division of the span is what is being measured), `H&lt;q&gt;` a
    /// note held over the span's start (the syncopated case), `R&lt;q&gt;` silence. So a
    /// sustained minim is `A2`, two semiminims `A1A1`, the dotted figure `A1.5A0.5`, a minim
    /// held from the previous span `H2`.</summary>
    static void SpanCensus(Movement mov, VoicePart v, string spanName, long spanLen, List<long> arrivals, Result r)
    {
        if (v.Notes.Count == 0) return;
        long firstOn = v.Notes[0].OnTick, lastOff = v.Notes[^1].OffTick;
        for (long t0 = firstOn / spanLen * spanLen; t0 < lastOff; t0 += spanLen)
        {
            long t1 = t0 + spanLen;
            string pattern = SpanPattern(v, t0, t1);
            // A span is a SPAN: its station is the one covering most of it (overlap-weighted,
            // the §15 lesson), not the station of its first tick.
            string station = Vocabulary.StationSplit(arrivals, t0, t1)
                .GroupBy(x => x.Station).OrderByDescending(g => g.Sum(x => x.Ticks)).First().Key;
            var key = (spanName, v.Position, station, pattern);
            r.Spans[key] = r.Spans.GetValueOrDefault(key) + 1;
        }
    }

    static string FmtQ(long ticks) => (ticks / 192.0).ToString("0.###");

    static string SpanPattern(VoicePart v, long t0, long t1)
    {
        var sb = new StringBuilder();
        long t = t0;
        int idx = v.IndexOfNoteAt(t0);
        if (idx >= 0 && v.Notes[idx].OnTick < t0)
        {
            long e = Math.Min(v.Notes[idx].OffTick, t1);
            sb.Append('H').Append(FmtQ(e - t0));
            t = e;
            idx++;
        }
        else if (idx < 0)
        {
            idx = 0;
            while (idx < v.Notes.Count && v.Notes[idx].OffTick <= t0) idx++;
        }
        while (t < t1)
        {
            while (idx < v.Notes.Count && v.Notes[idx].OffTick <= t) idx++;
            if (idx >= v.Notes.Count || v.Notes[idx].OnTick >= t1)
            {
                sb.Append('R').Append(FmtQ(t1 - t));
                break;
            }
            var n = v.Notes[idx];
            if (n.OnTick > t) { sb.Append('R').Append(FmtQ(n.OnTick - t)); t = n.OnTick; }
            long e = Math.Min(n.OffTick, t1);
            sb.Append('A').Append(FmtQ(e - t));
            t = e;
            idx++;
        }
        return sb.ToString();
    }

    /// <summary>(c) Every fusa in the corpus, with its metric placement, its standing inside
    /// its maximal fusa chain, its approach and departure, and its distance to the nearest
    /// cadence arrival in §13's regime terms.</summary>
    static void FusaDossier(Movement mov, VoicePart v, List<long> arrivals, Result r)
    {
        int i = 0;
        while (i < v.Notes.Count)
        {
            if (v.Notes[i].Dur > NoteValue.Fusa) { i++; continue; }
            int start = i;
            while (i + 1 < v.Notes.Count && v.Notes[i + 1].Dur <= NoteValue.Fusa
                   && v.Notes[i + 1].OnTick == v.Notes[i].OffTick) i++;
            int len = i - start + 1;
            for (int k = start; k <= i; k++)
            {
                var n = v.Notes[k];
                var loc = mov.Locate(n.OnTick);
                var ph = v.PhraseOfNoteIndex(k);
                int? appr = null, dep = null;
                if (ph != null)
                {
                    if (k > ph.StartIndex) appr = n.Pitch - v.Notes[k - 1].Pitch;
                    if (k < ph.EndIndex) dep = v.Notes[k + 1].Pitch - n.Pitch;
                }
                int bi = arrivals.FindIndex(a => a > n.OnTick);
                r.Fusas.Add(new FusaRow
                {
                    File = mov.RelPath, Voice = v.Name, Position = v.Position,
                    Tick = n.OnTick, Measure = loc.Measure, Beat = loc.Beat,
                    BeatClass = mov.BeatStrengthAt(n.OnTick),
                    Station = Vocabulary.StationAt(arrivals, n.OnTick),
                    DurQ = n.Dur / 192.0,
                    RunLength = len, RunIndex = k - start,
                    Approach = appr, Departure = dep,
                    QuartersToArrival = bi < 0 ? null : (arrivals[bi] - n.OnTick) / 192.0,
                });
            }
            i++;
        }
    }

    /// <summary>(d)–(g): every within-phrase interval, cut against the value classes of its
    /// flanking notes. The station of an interval is the station of its second note's onset —
    /// an interval is an instant between two notes, and the second onset is where it sounds.</summary>
    static void Intervals(Movement mov, VoicePart v, List<long> arrivals, Result r)
    {
        foreach (var ph in v.Phrases)
        {
            for (int i = ph.StartIndex + 1; i <= ph.EndIndex; i++)
            {
                var a = v.Notes[i - 1];
                var b = v.Notes[i];
                int d = b.Pitch - a.Pitch;
                r.IntervalTotal++;
                string ca = ValueClass(a.Dur), cb = ValueClass(b.Dur);
                string shorter = a.Dur <= b.Dur ? ca : cb;
                string family = IntervalFamily(d);
                string station = Vocabulary.StationAt(arrivals, b.OnTick);
                foreach (var (cond, cls) in new[] { ("shorter", shorter), ("first", ca) })
                {
                    var key = (cond, v.Position, station, cls, family);
                    r.IntervalByValue[key] = r.IntervalByValue.GetValueOrDefault(key) + 1;
                }
                foreach (var n in new[] { a, b })
                {
                    var ck = (ValueClass(n.Dur), n.Dur);
                    r.ClassContents[ck] = r.ClassContents.GetValueOrDefault(ck) + 1;
                }

                // (e) leap with recovery, §3.2's population exactly
                if (Math.Abs(d) >= 5)
                    r.Leaps.Add(new LeapRow
                    {
                        PairClass = shorter, Position = v.Position, Leap = d,
                        Next = i < ph.EndIndex ? v.Notes[i + 1].Pitch - b.Pitch : null,
                    });

                // (f) consecutive same-direction leaps/skips (>= 3rd each), §3.1's definition;
                // the triple's class is the shortest of its three notes' classes
                if (i > ph.StartIndex + 1)
                {
                    var p0 = v.Notes[i - 2];
                    int p = a.Pitch - p0.Pitch;
                    if (Math.Abs(p) >= 3 && Math.Abs(d) >= 3 && Math.Sign(p) == Math.Sign(d))
                    {
                        long minDur = Math.Min(p0.Dur, Math.Min(a.Dur, b.Dur));
                        var key = (ValueClass(minDur), p, d);
                        r.Successive[key] = r.Successive.GetValueOrDefault(key) + 1;
                    }
                }
                if (i > ph.StartIndex + 1)
                {
                    long minDur3 = Math.Min(v.Notes[i - 2].Dur, Math.Min(a.Dur, b.Dur));
                    string c3 = ValueClass(minDur3);
                    r.IntervalsByTripleClass[c3] = r.IntervalsByTripleClass.GetValueOrDefault(c3) + 1;
                }

                // (g) the absence inventory — every occurrence listed, nothing truncated
                void Absence(string rule)
                {
                    var loc = mov.Locate(b.OnTick);
                    r.Absences.Add(new AbsenceRow
                    {
                        Rule = rule, File = mov.RelPath, Voice = v.Name, Position = v.Position,
                        Station = station, Tick = b.OnTick, Measure = loc.Measure, Beat = loc.Beat,
                        IntervalSemis = d,
                        PrevName = PitchName(a.Pitch), NextName = PitchName(b.Pitch),
                        PrevDurQ = a.Dur / 192.0, NextDurQ = b.Dur / 192.0,
                    });
                }
                bool fusaFlank = a.Dur <= NoteValue.Fusa || b.Dur <= NoteValue.Fusa;
                bool semiminimFlank = ValueClass(a.Dur) == "semiminim" || ValueClass(b.Dur) == "semiminim";
                if (Math.Abs(d) >= 5 && fusaFlank) Absence("4th+ against a fusa");
                if (Math.Abs(d) >= 7 && (semiminimFlank || fusaFlank)) Absence("5th+ against a semiminim or shorter");
            }
        }
    }

    static readonly string[] Pc = { "C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B" };
    static string PitchName(int midi) => $"{Pc[((midi % 12) + 12) % 12]}{midi / 12 - 1}";
}
