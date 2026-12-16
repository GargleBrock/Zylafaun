namespace PalestrinaAnalysis;

/// <summary>The voice-crossing measurement commission (spec:
/// `Design, etc\PALESTRINA_VOICE_CROSSING_MEASUREMENT_SPEC.md`, written 2026-08-18 in the
/// counterpoint thread; executed here). Two batteries:
///
/// The crossing battery (a)-(f) — the data for the `no-voice-crossing` rule-form design
/// session (ruling C55). Voice identity is the WRITTEN SCORE ORDER
/// (<see cref="VoicePart.ScoreIndex"/>), never sounding rank: crossing is precisely the
/// disagreement between written order and sounding order, so the written order is the
/// reference frame. This is a different frame from the report's section 3, which pairs
/// voices by registral rank — rank order CANNOT show a crossing between the voices whose
/// mean pitches interleave, because rank was computed from those means.
///
/// Battery R (g)-(h) — repetition runs and the oscillation figure, the data for the C53
/// `avoid-immediate-repetition` per-class prices. Lands as heuristics section 16.10.
///
/// Voices bucket by score-order position; stations are section 13's regimes via
/// <see cref="Vocabulary.StationAt"/>/<see cref="Vocabulary.StationSplit"/>.</summary>
public static class CrossingBattery
{
    // ------------------------------------------------------------------ rows ----

    /// <summary>One maximal continuously-crossed span of one score-ordered voice pair.
    /// CROSSED is strict: the written-upper voice sounding BELOW the written-lower (a unison
    /// is not a cross). A rest in either voice ends the episode; so does return to written
    /// order or to a unison.</summary>
    public sealed class Episode
    {
        public required string File, UpperVoice, LowerVoice, PairKind, PairClass;
        public int UpperScoreIndex, LowerScoreIndex;
        public long StartTick, EndTick;
        public int Measure;
        public int MaxDepth;                     // deepest inversion in semitones
        public required string Entry;            // upper-moves | lower-moves | both-move | re-entry
        public string Exit = "";                 // upper-yields | lower-yields | both-yield | rest
        public string ExitState = "";            // written | unison | rest
        public string Station = "";              // overlap-weighted majority over the span
        public bool NearLowerEntry, NearUpperEntry;   // begins within one semibreve of that voice's entry from a rest
        public long Dur => EndTick - StartTick;
    }

    /// <summary>Prevalence for one score-ordered pair of one movement — the (a) denominators.</summary>
    public sealed class PairRow
    {
        public required string File, UpperVoice, LowerVoice, PairKind, PairClass;
        public int UpperScoreIndex, LowerScoreIndex;
        public long BothSoundingTicks, CrossedTicks, UnisonTicks;
        public int Episodes;
    }

    /// <summary>One maximal chain of consecutive same-pitch re-attacks in one voice (g).
    /// A tie is already ONE note here — the kern reader merges every tie chain when it loads
    /// (the section 13 / D171 written-reading convention), so a repetition is always a
    /// re-attack. Any rest breaks the chain.</summary>
    public sealed class RepetitionRun
    {
        public required string File, Voice, Position, ValueClass, Station;
        public int ScoreIndex, Pitch, Length, Measure;
        public long StartTick;
    }

    /// <summary>One maximal chain alternating between exactly TWO pitches a step apart,
    /// length at least 4 notes (h) — the "line stands still" figure of the seed-1984 report.</summary>
    public sealed class OscillationRun
    {
        public required string File, Voice, Position, ValueClass, Station;
        public int ScoreIndex, PitchA, PitchB, Length, Measure;
        public long StartTick;
    }

    public sealed class Result
    {
        public readonly List<Episode> Episodes = new();
        public readonly List<PairRow> Pairs = new();
        public readonly List<RepetitionRun> Repetitions = new();
        public readonly List<OscillationRun> Oscillations = new();

        // (e): crossed and both-sounding time by station, adjacent pairs only, so the crossed
        // share can be stated WITHIN each station rather than against a station-blind base.
        public readonly Dictionary<string, long> CrossedByStation = new();
        public readonly Dictionary<string, long> BothByStation = new();

        // the order check: movements where written order and mean-pitch rank order agree
        public int MovementsChecked, MovementsOrderAgrees;

        // (g) denominator: notes per (value class, station) is overkill; note totals suffice
        public long NotesTotal;
    }

    // -------------------------------------------------------------- analysis ----

    public static void Analyze(Movement mov, List<long> arrivals, Result r)
    {
        // Voices in WRITTEN order, top staff first.
        var byScore = mov.Voices.OrderBy(v => v.ScoreIndex).ToList();
        int n = byScore.Count;

        // The order check: does the written top-to-bottom order match the registral rank
        // order? Where it does not, voices interleave in mean pitch — measured, not assumed.
        r.MovementsChecked++;
        bool agrees = true;
        for (int i = 1; i < n; i++) if (byScore[i].Rank < byScore[i - 1].Rank) { agrees = false; break; }
        if (agrees) r.MovementsOrderAgrees++;

        for (int a = 0; a < n; a++)
        for (int b = a + 1; b < n; b++)
            AnalyzePair(mov, byScore, a, b, arrivals, r);

        foreach (var v in byScore)
        {
            r.NotesTotal += v.Notes.Count;
            RepetitionRuns(mov, v, arrivals, r);
            OscillationRuns(mov, v, arrivals, r);
        }
    }

    /// <summary>Pair class from the SCORE positions of the two voices: which written slots
    /// the pair joins. A two-voice movement's one pair is "outer-top/outer-bottom".</summary>
    static string PairClassOf(int a, int b, int n) =>
        (a == 0 ? "outer-top" : "internal") + "/" + (b == n - 1 ? "outer-bottom" : "internal");

    static void AnalyzePair(Movement mov, List<VoicePart> byScore, int a, int b, List<long> arrivals, Result r)
    {
        var up = byScore[a]; var lo = byScore[b];
        int n = byScore.Count;
        string kind = b == a + 1 ? "adjacent" : "non-adjacent";
        string cls = PairClassOf(a, b, n);
        var row = new PairRow
        {
            File = mov.RelPath, UpperVoice = up.Name, LowerVoice = lo.Name,
            PairKind = kind, PairClass = cls, UpperScoreIndex = a, LowerScoreIndex = b,
        };

        var ticks = new SortedSet<long>();
        foreach (var note in up.Notes) { ticks.Add(note.OnTick); ticks.Add(note.OffTick); }
        foreach (var note in lo.Notes) { ticks.Add(note.OnTick); ticks.Add(note.OffTick); }
        var bounds = ticks.ToList();

        // Entry ticks from a rest, for the (f) flag: the first note, and any note whose
        // predecessor ends before it begins (any rest at all, not only a phrase gap).
        var loEntries = EntryTicks(lo);
        var upEntries = EntryTicks(up);

        Episode? cur = null;
        for (int i = 0; i + 1 < bounds.Count; i++)
        {
            long t = bounds[i], t2 = bounds[i + 1];
            var nu = up.NoteAt(t); var nl = lo.NoteAt(t);
            bool both = nu != null && nl != null;
            bool crossed = both && nu!.Pitch < nl!.Pitch;

            if (both && kind == "adjacent")
                foreach (var (st, tk) in Vocabulary.StationSplit(arrivals, t, t2))
                {
                    r.BothByStation[st] = r.BothByStation.GetValueOrDefault(st) + tk;
                    if (crossed) r.CrossedByStation[st] = r.CrossedByStation.GetValueOrDefault(st) + tk;
                }

            if (both)
            {
                row.BothSoundingTicks += t2 - t;
                if (nu!.Pitch == nl!.Pitch) row.UnisonTicks += t2 - t;
            }
            if (crossed)
            {
                row.CrossedTicks += t2 - t;
                if (cur == null)
                {
                    cur = new Episode
                    {
                        File = mov.RelPath, UpperVoice = up.Name, LowerVoice = lo.Name,
                        PairKind = kind, PairClass = cls, UpperScoreIndex = a, LowerScoreIndex = b,
                        StartTick = t, Measure = mov.Locate(t).Measure,
                        Entry = EntryShape(up, lo, t),
                        NearLowerEntry = NearEntry(loEntries, t),
                        NearUpperEntry = NearEntry(upEntries, t),
                    };
                }
                cur.EndTick = t2;
                cur.MaxDepth = Math.Max(cur.MaxDepth, nl!.Pitch - nu!.Pitch);
                continue;
            }
            if (cur != null) { CloseEpisode(cur, up, lo, both, nu, nl, arrivals, r); row.Episodes++; cur = null; }
        }
        if (cur != null)
        {
            // The movement ends inside the crossing: both voices' last notes end at the same
            // tick still crossed. Exit is "rest" — nothing yielded.
            CloseEpisode(cur, up, lo, false, null, null, arrivals, r);
            row.Episodes++;
        }
        r.Pairs.Add(row);
    }

    static void CloseEpisode(Episode ep, VoicePart up, VoicePart lo, bool bothAtEnd,
        CorpusNote? nu, CorpusNote? nl, List<long> arrivals, Result r)
    {
        long t = ep.EndTick;
        if (!bothAtEnd)
        {
            ep.Exit = "rest"; ep.ExitState = "rest";
        }
        else
        {
            int ui = up.IndexOfNoteAt(t), li = lo.IndexOfNoteAt(t);
            bool upMoved = ui >= 0 && up.Notes[ui].OnTick == t;
            bool loMoved = li >= 0 && lo.Notes[li].OnTick == t;
            ep.Exit = upMoved && loMoved ? "both-yield" : upMoved ? "upper-yields" : loMoved ? "lower-yields" : "held";
            ep.ExitState = nu!.Pitch == nl!.Pitch ? "unison" : "written";
        }
        ep.Station = Vocabulary.StationSplit(arrivals, ep.StartTick, ep.EndTick)
            .GroupBy(x => x.Station).OrderByDescending(g => g.Sum(x => x.Ticks)).First().Key;
        r.Episodes.Add(ep);
    }

    /// <summary>How the crossing arose at its first tick: which voice attacked there. A voice
    /// attacking its first note after any rest makes the entry "re-entry" — the new-entry
    /// figure item (f) prices — whichever voice it was; otherwise the mover names the entry.
    /// Both attacking mid-line is "both-move". Motion direction (the upper descending, the
    /// lower ascending) is implied by strict crossing and is in the episode CSV's pitches.</summary>
    static string EntryShape(VoicePart up, VoicePart lo, long t)
    {
        int ui = up.IndexOfNoteAt(t), li = lo.IndexOfNoteAt(t);
        bool upAttacked = ui >= 0 && up.Notes[ui].OnTick == t;
        bool loAttacked = li >= 0 && lo.Notes[li].OnTick == t;
        bool upFromRest = upAttacked && (ui == 0 || up.Notes[ui - 1].OffTick < t);
        bool loFromRest = loAttacked && (li == 0 || lo.Notes[li - 1].OffTick < t);
        if (upFromRest || loFromRest) return "re-entry";
        return upAttacked && loAttacked ? "both-move" : upAttacked ? "upper-moves" : loAttacked ? "lower-moves" : "held";
    }

    static List<long> EntryTicks(VoicePart v)
    {
        var entries = new List<long>();
        for (int i = 0; i < v.Notes.Count; i++)
            if (i == 0 || v.Notes[i - 1].OffTick < v.Notes[i].OnTick) entries.Add(v.Notes[i].OnTick);
        return entries;
    }

    /// <summary>True when the episode's start lies within one semibreve AFTER one of the
    /// voice's entries from a rest — the classic licensed imitative-entry case, item (f).</summary>
    static bool NearEntry(List<long> entries, long t)
    {
        int lo = 0, hi = entries.Count - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (entries[mid] > t) hi = mid - 1; else lo = mid + 1;
        }
        return hi >= 0 && t - entries[hi] <= NoteValue.Semibreve;
    }

    // -------------------------------------------------------------- battery R ----

    static void RepetitionRuns(Movement mov, VoicePart v, List<long> arrivals, Result r)
    {
        int i = 0;
        while (i < v.Notes.Count)
        {
            int j = i;
            while (j + 1 < v.Notes.Count
                   && v.Notes[j + 1].OnTick == v.Notes[j].OffTick
                   && v.Notes[j + 1].Pitch == v.Notes[j].Pitch) j++;
            if (j > i)
            {
                long shortest = long.MaxValue;
                for (int k = i; k <= j; k++) shortest = Math.Min(shortest, v.Notes[k].Dur);
                long t0 = v.Notes[i].OnTick, t1 = v.Notes[j].OffTick;
                r.Repetitions.Add(new RepetitionRun
                {
                    File = mov.RelPath, Voice = v.Name, Position = v.Position,
                    ScoreIndex = v.ScoreIndex, Pitch = v.Notes[i].Pitch, Length = j - i + 1,
                    StartTick = t0, Measure = mov.Locate(t0).Measure,
                    ValueClass = MelodicValueAnalyzer.ValueClass(shortest),
                    Station = Vocabulary.StationSplit(arrivals, t0, t1)
                        .GroupBy(x => x.Station).OrderByDescending(g => g.Sum(x => x.Ticks)).First().Key,
                });
            }
            i = j + 1;
        }
    }

    static void OscillationRuns(Movement mov, VoicePart v, List<long> arrivals, Result r)
    {
        int i = 0;
        while (i + 1 < v.Notes.Count)
        {
            int pa = v.Notes[i].Pitch, pb = v.Notes[i + 1].Pitch;
            int step = Math.Abs(pa - pb);
            if (step is not (1 or 2) || v.Notes[i + 1].OnTick != v.Notes[i].OffTick) { i++; continue; }
            int j = i + 1;
            while (j + 1 < v.Notes.Count
                   && v.Notes[j + 1].OnTick == v.Notes[j].OffTick
                   && v.Notes[j + 1].Pitch == (v.Notes[j].Pitch == pa ? pb : pa)) j++;
            int len = j - i + 1;
            if (len >= 4)
            {
                long shortest = long.MaxValue;
                for (int k = i; k <= j; k++) shortest = Math.Min(shortest, v.Notes[k].Dur);
                long t0 = v.Notes[i].OnTick, t1 = v.Notes[j].OffTick;
                r.Oscillations.Add(new OscillationRun
                {
                    File = mov.RelPath, Voice = v.Name, Position = v.Position,
                    ScoreIndex = v.ScoreIndex, PitchA = pa, PitchB = pb, Length = len,
                    StartTick = t0, Measure = mov.Locate(t0).Measure,
                    ValueClass = MelodicValueAnalyzer.ValueClass(shortest),
                    Station = Vocabulary.StationSplit(arrivals, t0, t1)
                        .GroupBy(x => x.Station).OrderByDescending(g => g.Sum(x => x.Ticks)).First().Key,
                });
            }
            // A maximal alternation can share its last note with the next chain's first pair,
            // but a strict two-pitch alternation cannot continue past j by construction; the
            // scan resumes at the note that broke it.
            i = j;
        }
    }
}
