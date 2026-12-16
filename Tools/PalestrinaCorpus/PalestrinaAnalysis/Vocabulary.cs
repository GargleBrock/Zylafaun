using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace PalestrinaAnalysis;

/// <summary>The vertical-sonority vocabulary census and the sonority transition table —
/// Part 2 of `Design, etc\PALESTRINA_SONORITY_MEASUREMENT_SPEC.md`, commissioned by the
/// counterpoint thread for the ISS-156 modal-harmony design session.
///
/// TWO STANDING CAUTIONS FROM THE SPEC, both structural here:
/// (1) no voice is ever bucketed or labelled by rank; every "against the lowest voice" statement
///     means the lowest SOUNDING voice of that slice, determined by pitch (ISS-162).
/// (2) no tick constant predating the corpus enlargement is inherited; every duration is a
///     <see cref="NoteValue"/> (ISS-164).
///
/// THE DELIBERATE ASYMMETRY between the census and the transition table, which is the spec's and
/// not this code's invention. The CENSUS is bass-relative: a sonority is named by the intervals
/// standing above its lowest sounding pitch, because the idiom-context design needs bass-relative
/// facts and because the corpus's own dissonance rule is bass-relative (a 4th or tritone is
/// dissonant above the lowest voice and consonant between upper voices). The TRANSITION TABLE
/// merges inversions and re-voicings, by his ruling of 2026-08-16: the same pitch classes over
/// any bass are one sonority, and a re-spacing is not a transition.</summary>
public static class Vocabulary
{
    // ---------------------------------------------------------------- naming ----

    /// <summary>The intervals above the lowest sounding pitch, in semitones mod 12, sorted and
    /// distinct, with the bass's own 0 dropped: "4,7" is a root-position major triad, "3,8" the
    /// same triad in first inversion. An empty string is a unison or octave doubling.</summary>
    public static string BassFigure(Slice s)
    {
        int bass = s.Pitches[0];
        var above = s.Pitches.Select(p => ((p - bass) % 12 + 12) % 12)
                             .Where(i => i != 0).Distinct().OrderBy(i => i).ToArray();
        return string.Join(",", above);
    }

    /// <summary>The complete triads and the dyads, which have names the practice already uses.
    /// Everything else is named algorithmically as figured bass, below: 248 distinct figures occur
    /// in the corpus and hand-naming them would mean inventing labels for configurations the
    /// practice does not name. The Figure column carries the exact semitones either way, so the
    /// pair is unambiguous whatever the name says.</summary>
    static readonly Dictionary<string, string> FigureNames = new()
    {
        [""] = "unison/octave",
        ["1"] = "2 minor", ["2"] = "2 major", ["3"] = "3 minor", ["4"] = "3 major",
        ["5"] = "4", ["6"] = "tritone", ["7"] = "5", ["8"] = "6 minor", ["9"] = "6 major",
        ["10"] = "7 minor", ["11"] = "7 major",
        ["4,7"] = "5/3 major", ["3,7"] = "5/3 minor", ["3,6"] = "5/3 diminished", ["4,8"] = "5/3 augmented",
        ["3,8"] = "6/3 major", ["4,9"] = "6/3 minor", ["3,9"] = "6/3 diminished",
        ["5,9"] = "6/4 major", ["5,8"] = "6/4 minor", ["6,9"] = "6/4 diminished",
    };

    /// <summary>Figured bass for any set of intervals above the lowest voice, computed rather than
    /// tabulated: each semitone becomes its figure (1–2 → 2, 3–4 → 3, 5 → 4, 6 → TT, 7 → 5,
    /// 8–9 → 6, 10–11 → 7), highest first, duplicates dropped.
    ///
    /// The tritone is written TT and not as an augmented 4th or a diminished 5th deliberately: the
    /// slice stream carries sounding pitches, not spellings, so which one it is cannot be told
    /// from here. The kern corpus does carry spelling (§1.2) and a later measurement could use it;
    /// this one does not, and says so rather than guessing.</summary>
    public static string FiguredBass(string figure)
    {
        if (figure.Length == 0) return "unison/octave";
        var figs = new List<string>();
        foreach (int semi in figure.Split(',').Select(int.Parse).OrderByDescending(x => x))
        {
            string f = semi switch
            {
                1 or 2 => "2", 3 or 4 => "3", 5 => "4", 6 => "TT",
                7 => "5", 8 or 9 => "6", 10 or 11 => "7", _ => "8",
            };
            if (!figs.Contains(f)) figs.Add(f);
        }
        return string.Join("/", figs);
    }

    /// <summary>A readable name for a bass-relative figure. Never invents a functional label —
    /// a configuration the practice does not name gets its figured bass, not a story about what
    /// it is doing.</summary>
    public static string FigureName(string figure) =>
        FigureNames.TryGetValue(figure, out var n) ? n : FiguredBass(figure);

    /// <summary>The transposition-normal form of a pitch-class set: the rotation whose intervals
    /// from the lowest member are smallest, read left to right. Pools a sonority across roots so
    /// the transition table has a vocabulary rather than 12 copies of one. Inversions and
    /// re-voicings collapse here by construction, which is exactly the ruling.</summary>
    public static string SetClass(int[] pcs)
    {
        var d = pcs.Distinct().OrderBy(x => x).ToArray();
        if (d.Length == 0) return "";
        int[] best = null!;
        for (int r = 0; r < d.Length; r++)
        {
            var rot = new int[d.Length];
            for (int k = 0; k < d.Length; k++) rot[k] = ((d[(r + k) % d.Length] - d[r]) % 12 + 12) % 12;
            if (best is null || Less(rot, best)) best = rot;
        }
        return string.Join(",", best);

        static bool Less(int[] a, int[] b)
        {
            for (int i = a.Length - 1; i >= 0; i--)     // compare from the widest interval inward
                if (a[i] != b[i]) return a[i] < b[i];
            return false;
        }
    }

    static readonly Dictionary<string, string> SetClassNames = new()
    {
        [""] = "silence",
        ["0"] = "unison/octave",
        ["0,3"] = "3rd/6th dyad (minor)", ["0,4"] = "3rd/6th dyad (major)",
        ["0,5"] = "bare 5th/4th",
        ["0,1"] = "dissonant dyad (semitone)", ["0,2"] = "dissonant dyad (tone)",
        ["0,6"] = "dissonant dyad (tritone)",
        ["0,4,7"] = "major triad", ["0,3,7"] = "minor triad",
        ["0,3,6"] = "diminished triad", ["0,4,8"] = "augmented triad",
        ["0,2,7"] = "add-2 set", ["0,3,5"] = "4/3 set", ["0,2,5"] = "4/2 set",
        ["0,3,7,10"] = "minor seventh set", ["0,4,7,10"] = "dominant seventh set",
        ["0,3,6,10"] = "half-diminished set", ["0,4,7,11"] = "major seventh set",
        ["0,2,4,7"] = "triad + 2nd", ["0,3,5,8"] = "triad + 4th", ["0,2,5,7"] = "stacked 4ths/5ths",
        ["0,3,5,7"] = "triad + added 4th", ["0,4,5,7"] = "triad + added 4th (major)",
        ["0,2,5,9"] = "6/4/2 set", ["0,3,7,9"] = "triad + 6th (minor)", ["0,4,7,9"] = "triad + 6th (major)",
    };

    public static string SetClassName(string sc) =>
        SetClassNames.TryGetValue(sc, out var n) ? n : $"set [{sc}]";

    /// <summary>True when the figure stands a 7th above the lowest voice — the thing spec item
    /// (e) asks about. Measured against the bass, like every other statement here.</summary>
    public static bool HasSeventhOverBass(string figure) =>
        figure.Split(',').Any(t => t == "10" || t == "11");

    // ------------------------------------------------------------- the census ----

    public sealed class CensusRow
    {
        public required string Figure, Name;
        public int Cardinality;                       // distinct sounding pitch classes
        public long Ticks; public int Slices;
        public long StruckTicks, OneVoiceTicks, HeldTicks;   // >=2 attack / exactly 1 / none
        public readonly List<long> Durs = new();
        public readonly Dictionary<int, long> ByBassDegree = new();
        public readonly Dictionary<string, long> ByStation = new();
    }

    /// <summary>Where one TICK stands in the movement's form, aligned with §13's regimes: before
    /// the first cadential arrival, after the last, or by distance to the next one. "arrival" is
    /// the 0–2 quarter cell, the same operationalisation §13 uses for the arrival instant, and
    /// the same `&lt; 2` boundary so the two sections agree.</summary>
    public static string StationAt(List<long> boundaries, long tick)
    {
        if (boundaries.Count == 0 || tick >= boundaries[^1]) return "after-last-arrival";
        if (tick < boundaries[0]) return "opening";
        long next = boundaries[LowerBound(boundaries, tick)];
        double q = (next - tick) / (double)NoteValue.Tpq;
        return q < 2 ? "arrival" : q < 4 ? "suspension" : q < 8 ? "approach" : "body";
    }

    /// <summary>Split a slice's duration across the stations it actually covers.
    ///
    /// A slice is a SPAN, and attributing all of it to the station of its start tick is wrong here
    /// in a way that is not academic: the cadential resolution is commonly one held sonority
    /// beginning exactly one minim before the arrival, so its start falls on the 2-quarter
    /// boundary, lands in the suspension cell, and leaves the arrival cell nearly empty. Measured
    /// that way the arrival cell held 0.3% of sounding time; measured by overlap it holds 3.6%.
    /// Every other column of this census is duration-weighted, and so is this one.</summary>
    public static IEnumerable<(string Station, long Ticks)> StationSplit(List<long> boundaries, long start, long end)
    {
        var cuts = new SortedSet<long> { start, end };
        foreach (long a in boundaries)
        {
            foreach (long c in new[] { a, a - 2 * NoteValue.Tpq, a - 4 * NoteValue.Tpq, a - 8 * NoteValue.Tpq })
                if (c > start && c < end) cuts.Add(c);
        }
        var cl = cuts.ToList();
        for (int i = 0; i + 1 < cl.Count; i++)
            // The segment is classified by a point INSIDE it, not by its first tick. §13's
            // convention is `< 2 quarters to the arrival`, so the tick exactly one minim before
            // an arrival is the last tick of the suspension cell while the interval starting
            // there is the whole of the arrival cell. Reading the start tick gave that interval
            // to the suspension cell and left the arrival cell holding 0.3% instead of 3.6%.
            yield return (StationAt(boundaries, (cl[i] + cl[i + 1]) / 2), cl[i + 1] - cl[i]);
    }

    /// <summary>Index of the first boundary strictly greater than tick. Callers guarantee one
    /// exists.</summary>
    static int LowerBound(List<long> boundaries, long tick)
    {
        int lo = 0, hi = boundaries.Count - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) / 2;
            if (boundaries[mid] > tick) hi = mid; else lo = mid + 1;
        }
        return lo;
    }

    public sealed class SeventhOnset
    {
        public required string File, Figure, Name, Station;
        public long Tick; public int Measure; public double Beat;
        public required string BeatClass;
        public bool Unprepared;                 // the 7th-forming voice attacks at this tick
        public bool PhraseOpening, MovementOpening;
        public int VoicesSounding;
        public required string Pitches;
    }

    public sealed class Census
    {
        public readonly Dictionary<string, CensusRow> Rows = new();
        public readonly List<SeventhOnset> Sevenths = new();
        public long TotalTicks;
    }

    public static void Accumulate(Census c, Movement mov, List<Slice> slices,
                                  List<long> boundaries, HashSet<long> phraseStarts)
    {
        long firstArrival = boundaries.Count > 0 ? boundaries[0] : long.MaxValue;
        string prevFigure = "";
        bool prevHadSeventh = false;
        long prevEnd = -1;

        foreach (var s in slices)
        {
            string fig = BassFigure(s);
            if (!c.Rows.TryGetValue(fig, out var row))
                c.Rows[fig] = row = new CensusRow { Figure = fig, Name = FigureName(fig), Cardinality = s.Pcs.Length };
            row.Ticks += s.Dur; row.Slices++; row.Durs.Add(s.Dur);
            c.TotalTicks += s.Dur;

            if (s.Attacks >= 2) row.StruckTicks += s.Dur;
            else if (s.Attacks == 1) row.OneVoiceTicks += s.Dur;
            else row.HeldTicks += s.Dur;

            int bassPc = ((s.Pitches[0] % 12) + 12) % 12;
            int deg = mov.FinalPc >= 0 ? ((bassPc - mov.FinalPc) % 12 + 12) % 12 : -1;
            row.ByBassDegree.TryGetValue(deg, out long dt); row.ByBassDegree[deg] = dt + s.Dur;

            foreach (var (station, ticks) in StationSplit(boundaries, s.Start, s.End))
            {
                row.ByStation.TryGetValue(station, out long st);
                row.ByStation[station] = st + ticks;
            }

            // ---- (e) sevenths above the bass, counted at their ONSET only
            bool hasSeventh = HasSeventhOverBass(fig);
            bool continuation = prevEnd == s.Start && prevHadSeventh && prevFigure == fig;
            if (hasSeventh && !continuation)
            {
                int bassPitch = s.Pitches[0];
                bool unprepared = false;
                foreach (var v in mov.Voices)
                {
                    int idx = v.IndexOfNoteAt(s.Start);
                    if (idx < 0) continue;
                    int rel = ((v.Notes[idx].Pitch - bassPitch) % 12 + 12) % 12;
                    if (rel is 10 or 11 && v.Notes[idx].OnTick == s.Start) { unprepared = true; break; }
                }
                var loc = mov.Locate(s.Start);
                c.Sevenths.Add(new SeventhOnset
                {
                    File = mov.RelPath, Figure = fig, Name = FigureName(fig),
                    // A seventh onset is an instant, not a span, so it takes the station of its
                    // own tick rather than an overlap split.
                    Station = StationAt(boundaries, s.Start), Tick = s.Start, Measure = loc.Measure, Beat = loc.Beat,
                    BeatClass = mov.BeatStrengthAt(s.Start),
                    Unprepared = unprepared,
                    PhraseOpening = phraseStarts.Contains(s.Start),
                    MovementOpening = s.Start < firstArrival && s.Start == slices[0].Start,
                    VoicesSounding = s.VoicesSounding,
                    Pitches = string.Join(" ", s.Pitches),
                });
            }
            prevFigure = fig; prevHadSeventh = hasSeventh; prevEnd = s.End;
        }
    }

    // --------------------------------------------------------- the transitions ----

    /// <summary>One maximal stretch of identical pitch-class content, after ornament removal and
    /// sandwich collapse. Inversions and re-voicings are inside a run, not between runs.</summary>
    public sealed class SonorityRun
    {
        public required string SetClass;
        public required int[] Pcs;
        public long Start, End;
        public long Dur => End - Start;
        public int BassPc = -1;                  // of the run's first slice, for root-motion only
        public int RootPc = -1; public string Quality = "";
        public bool GapBefore;                   // every voice rested between the previous run and this
    }

    /// <summary>Collapse contiguous slices into runs of identical pitch-class content, then apply
    /// the sandwich rule: A–X–A becomes one A where the flanking runs hold the same pitch classes
    /// and X lasts a minim or less. Returns the runs and how many collapses were made.</summary>
    public static (List<SonorityRun> Runs, int Collapses) BuildSonorityRuns(List<Slice> slices)
    {
        var runs = new List<SonorityRun>();
        int i = 0;
        while (i < slices.Count)
        {
            int j = i;
            while (j + 1 < slices.Count
                   && slices[j].ContiguousWith(slices[j + 1])
                   && slices[j + 1].Pcs.SequenceEqual(slices[i].Pcs)) j++;
            var r = new SonorityRun
            {
                SetClass = SetClass(slices[i].Pcs), Pcs = slices[i].Pcs,
                Start = slices[i].Start, End = slices[j].End,
                BassPc = ((slices[i].Pitches[0] % 12) + 12) % 12,
                RootPc = slices[i].RootPc, Quality = slices[i].Quality,
                GapBefore = runs.Count > 0 && runs[^1].End != slices[i].Start,
            };
            runs.Add(r);
            i = j + 1;
        }

        int collapses = 0;
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int k = 1; k + 1 < runs.Count; k++)
            {
                if (runs[k].Dur > NoteValue.Minim) continue;
                if (runs[k].GapBefore || runs[k + 1].GapBefore) continue;
                if (!runs[k - 1].Pcs.SequenceEqual(runs[k + 1].Pcs)) continue;
                if (runs[k - 1].End != runs[k].Start || runs[k].End != runs[k + 1].Start) continue;
                runs[k - 1].End = runs[k + 1].End;
                runs.RemoveRange(k, 2);
                collapses++; changed = true; k--;
            }
        }
        return (runs, collapses);
    }

    public sealed class TransitionTally
    {
        public readonly Dictionary<(string From, string To), int> Counts = new();
        public readonly Dictionary<int, int> RootMotion = new();      // triad→triad, semitones up
        public int TriadToTriad;
        public int Collapses, Runs, Transitions, GeneralPauses;
        public readonly Dictionary<string, int> ByFinalTriadRootMotion = new();

        public void Add(string from, string to)
        {
            Counts.TryGetValue((from, to), out int n);
            Counts[(from, to)] = n + 1;
            Transitions++;
        }
    }

    public const string PauseClass = "general pause";

    /// <summary>Tally one movement's run-to-run transitions, optionally also into a per-bucket
    /// table. The bucket used to be the movement's FINAL, which pooled different modes into one
    /// row — G with no flat is Mixolydian, G with one flat is Dorian transposed. It is now the
    /// MODE (ISS-166; heuristics §6.2, §15.6).</summary>
    public static void TallyTransitions(TransitionTally t, List<SonorityRun> runs,
                                        Dictionary<string, TransitionTally>? perBucket, string bucket)
    {
        t.Runs += runs.Count;
        for (int k = 1; k < runs.Count; k++)
        {
            var a = runs[k - 1]; var b = runs[k];
            if (b.GapBefore)
            {
                t.Add(a.SetClass, PauseClass);
                t.Add(PauseClass, b.SetClass);
                t.GeneralPauses++;
                continue;
            }
            t.Add(a.SetClass, b.SetClass);
            if (a.RootPc >= 0 && b.RootPc >= 0 && a.Quality.Length > 0 && b.Quality.Length > 0)
            {
                int mo = ((b.RootPc - a.RootPc) % 12 + 12) % 12;
                t.RootMotion.TryGetValue(mo, out int n); t.RootMotion[mo] = n + 1;
                t.TriadToTriad++;
                if (perBucket is not null && bucket.Length > 0)
                {
                    if (!perBucket.TryGetValue(bucket, out var pf)) perBucket[bucket] = pf = new TransitionTally();
                    pf.RootMotion.TryGetValue(mo, out int m); pf.RootMotion[mo] = m + 1;
                    pf.TriadToTriad++;
                }
            }
        }
    }

    /// <summary>The (voice, note) pairs the §4 grammar calls moving-voice ornaments. Suspensions
    /// are NOT here — the spec is explicit that the suspended tone stays in the sonority — and
    /// neither are the held kinds, which are the other voice's business. The whole NOTE is
    /// removed, not merely the span over which it happens to clash: an ornament tone is not part
    /// of the harmony for any of its length.</summary>
    public static readonly string[] OrnamentKinds = { "passing", "neighbor", "cambiata", "escape", "anticipation" };

    public static HashSet<(int, int)> OrnamentTones(List<DissonanceEvent> events, Dictionary<string, int> removedByKind)
    {
        var set = new HashSet<(int, int)>();
        foreach (var e in events)
        {
            if (!OrnamentKinds.Contains(e.Kind)) continue;
            if (e.VoiceIndex < 0 || e.NoteIndex < 0) continue;
            if (set.Add((e.VoiceIndex, e.NoteIndex)))
            {
                removedByKind.TryGetValue(e.Kind, out int n);
                removedByKind[e.Kind] = n + 1;
            }
        }
        return set;
    }
}
