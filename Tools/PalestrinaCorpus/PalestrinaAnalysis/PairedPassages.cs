namespace PalestrinaAnalysis;

/// <summary>Paired passages (2026-10-26) — how often and how long two voices move as a pair, by
/// which pairs, and whether in the same rhythm. Commissioned by the counterpoint thread's Stage 3
/// design (`WRITING_THE_VOICES_TOGETHER_PLAN.md` §7.0, "How the relational goals are drawn"): the
/// default rates of the PAIRED-MOTION goal a voice's design may carry. It sets rates, not the
/// goal's data shape.
///
/// THE READING (each choice named, so it can be changed):
/// - Voices are paired in REGISTRAL order within the movement (mean pitch, top first — the
///   order <see cref="Movement.Voices"/> holds), because the engine's slots are registral. Not
///   score order: pairing is not crossing.
/// - The pair is heard on the MINIM grid (the tactus, <see cref="NoteValue.Minim"/>), every minim
///   from the movement's start. What happens between two minim beats — passing notes, a dotted
///   figure, one voice's decoration — is not judged; that is how a pair in thirds can differ in
///   rhythm and still be a pair.
/// - A PASSAGE is a maximal run of consecutive minim beats at which both voices sound, with no
///   rest in either between them, and the interval folded to the octave lies in ONE imperfect
///   family: thirds (3 or 4 semitones, so tenths count) or sixths (8 or 9). A unison, fifth,
///   fourth, second or seventh at a beat ends it; so does a switch of family.
/// - It must MOVE: at least <see cref="MinParallelMoves"/> beat-to-beat changes in which both
///   voices change pitch in the same direction. Three beats is the shortest passage.
/// - SAME RHYTHM: every attack of either voice after the passage's first beat, up to its end,
///   is an attack of the other. How the pair entered (its first beat) is not counted.
///
/// A cross-check rides along: the strict event-by-event chain of heuristics §8.2's ordinary
/// sense (any third after any third, or sixth after sixth, in the same direction, both voices
/// attacking together; an oblique motion ends it), counted per pair. Its corpus total must
/// reproduce §8.2's 19,792 chains, which the audit counted with its own code.</summary>
public static class PairedPassages
{
    public const int MinParallelMoves = 2;

    public sealed class Passage
    {
        public required string File, UpperVoice, LowerVoice, PairClass, Slots, Family, Size, Station;
        public int VoiceCount, UpperIndex, LowerIndex, Measure;
        public bool EqualNamed, JointEntry;
        public long StartTick, EndTick;
        public int Beats, ParallelMoves;
        public int UpperAttacks, LowerAttacks, SharedAttacks;
        public int UpperPhraseStart = -1, LowerPhraseStart = -1;
        public long Dur => EndTick - StartTick;
        public int UnionAttacks => UpperAttacks + LowerAttacks - SharedAttacks;
        public double SharedShare => UnionAttacks == 0 ? 1.0 : SharedAttacks / (double)UnionAttacks;
        public bool SameRhythm => UpperAttacks == SharedAttacks && LowerAttacks == SharedAttacks;
    }

    /// <summary>One registral pair of one movement: the denominators, and the strict chains.</summary>
    public sealed class PairRow
    {
        public required string File, UpperVoice, LowerVoice, PairClass, Slots;
        public int VoiceCount, UpperIndex, LowerIndex, Passages;
        public bool EqualNamed;
        public long BothSoundingTicks, PassageTicks;
        public readonly List<int> StrictChains = new();   // lengths >= 2, in parallel moves
        public readonly List<int> AuditChains = new();    // the same, a rest not ending a chain
    }

    /// <summary>One phrase of one voice (four notes or more) and the passages it holds.</summary>
    public sealed class PhraseRow
    {
        public required string File, Voice, Position, Slot;
        public int VoiceCount, VoiceIndex, Passages, Partners, MaxBeats;
        public long Ticks, PairedTicks;
    }

    public sealed class Result
    {
        public readonly List<Passage> Passages = new();
        public readonly List<PairRow> Pairs = new();
        public readonly List<PhraseRow> Phrases = new();
        public readonly Dictionary<string, long> PassageByStation = new();
        public readonly Dictionary<string, long> BothByStation = new();
        public long MusicTicks, AnyPairedTicks;
    }

    // -------------------------------------------------------------- analysis ----

    public static void Analyze(Movement mov, List<long> arrivals, Result r)
    {
        var voices = mov.Voices;
        int n = voices.Count;
        var movPassages = new List<Passage>();
        for (int a = 0; a < n; a++)
            for (int b = a + 1; b < n; b++)
                AnalyzePair(mov, a, b, arrivals, r, movPassages);

        r.MusicTicks += mov.LastOffTick;
        r.AnyPairedTicks += UnionTicks(movPassages.Select(p => (p.StartTick, p.EndTick)));

        for (int i = 0; i < n; i++)
        {
            var v = voices[i];
            var mine = movPassages.Where(p => p.UpperIndex == i || p.LowerIndex == i).ToList();
            foreach (var ph in v.Phrases.Where(ph => ph.NoteCount >= 4))
            {
                var inPh = mine.Where(p => (p.UpperIndex == i ? p.UpperPhraseStart : p.LowerPhraseStart) == ph.StartIndex).ToList();
                r.Phrases.Add(new PhraseRow
                {
                    File = mov.RelPath, Voice = v.Name, Position = v.Position, Slot = SlotName(i, n),
                    VoiceCount = n, VoiceIndex = i,
                    Passages = inPh.Count,
                    Partners = inPh.Select(p => p.UpperIndex == i ? p.LowerIndex : p.UpperIndex).Distinct().Count(),
                    MaxBeats = inPh.Count == 0 ? 0 : inPh.Max(p => p.Beats),
                    Ticks = ph.EndTick - ph.StartTick,
                    PairedTicks = UnionTicks(inPh.Select(p => (p.StartTick, p.EndTick))),
                });
            }
        }
        r.Passages.AddRange(movPassages);
    }

    static void AnalyzePair(Movement mov, int a, int b, List<long> arrivals, Result r, List<Passage> movPassages)
    {
        var up = mov.Voices[a]; var lo = mov.Voices[b];
        int n = mov.Voices.Count;
        var row = new PairRow
        {
            File = mov.RelPath, UpperVoice = up.Name, LowerVoice = lo.Name,
            PairClass = PairClassOf(a, b, n), Slots = n == 4 ? $"{SlotName(a, n)}-{SlotName(b, n)}" : "",
            VoiceCount = n, UpperIndex = a, LowerIndex = b,
            EqualNamed = CrossingAnalyzer.EqualNamed(up.Name, lo.Name),
        };

        StrictChainsAndSounding(up, lo, arrivals, row, r);

        // ---- the minim-grid passages ----
        long lastTick = Math.Min(up.Notes.Count == 0 ? 0 : up.Notes[^1].OffTick, lo.Notes.Count == 0 ? 0 : lo.Notes[^1].OffTick);
        int startBeat = -1, beats = 0, moves = 0, fam = 0, minIv = 0, maxIv = 0;
        int prevU = 0, prevL = 0;
        long prevG = -1;

        void Close()
        {
            if (startBeat >= 0 && moves >= MinParallelMoves)
            {
                long start = startBeat * NoteValue.Minim;
                long lastG = start + (beats - 1) * NoteValue.Minim;
                long end = Math.Min(SoundsUntil(up, lastG, lastG + NoteValue.Minim), SoundsUntil(lo, lastG, lastG + NoteValue.Minim));
                var p = new Passage
                {
                    File = mov.RelPath, UpperVoice = up.Name, LowerVoice = lo.Name,
                    PairClass = row.PairClass, Slots = row.Slots,
                    Family = fam == 3 ? "thirds" : "sixths",
                    Size = maxIv < 12 ? "simple" : minIv > 12 ? "compound" : "mixed",
                    VoiceCount = n, UpperIndex = a, LowerIndex = b, EqualNamed = row.EqualNamed,
                    StartTick = start, EndTick = end, Beats = beats, ParallelMoves = moves,
                    Measure = mov.Locate(start).Measure,
                    Station = Vocabulary.StationSplit(arrivals, start, end)
                        .GroupBy(x => x.Station).OrderByDescending(g => g.Sum(x => x.Ticks)).First().Key,
                    JointEntry = EnteredWithin(up, start) && EnteredWithin(lo, start),
                };
                var ua = Attacks(up, start, end); var la = Attacks(lo, start, end);
                p.UpperAttacks = ua.Count; p.LowerAttacks = la.Count;
                p.SharedAttacks = ua.Count(la.Contains);
                p.UpperPhraseStart = up.PhraseOfNoteIndex(up.IndexOfNoteAt(start))?.StartIndex ?? -1;
                p.LowerPhraseStart = lo.PhraseOfNoteIndex(lo.IndexOfNoteAt(start))?.StartIndex ?? -1;
                movPassages.Add(p);
                row.Passages++;
                row.PassageTicks += p.Dur;
                foreach (var (st, tk) in Vocabulary.StationSplit(arrivals, p.StartTick, p.EndTick))
                    r.PassageByStation[st] = r.PassageByStation.GetValueOrDefault(st) + tk;
            }
            startBeat = -1; beats = 0; moves = 0; fam = 0;
        }

        for (int k = 0; k * NoteValue.Minim < lastTick; k++)
        {
            long g = k * NoteValue.Minim;
            var nu = up.NoteAt(g); var nl = lo.NoteAt(g);
            int iv = nu != null && nl != null ? Math.Abs(nu.Pitch - nl.Pitch) : -1;
            int f = iv < 0 ? 0 : FamilyOf(iv);

            bool extends = startBeat >= 0 && f != 0 && f == fam
                        && Contiguous(up, prevG, g) && Contiguous(lo, prevG, g);
            if (extends)
            {
                int du = nu!.Pitch - prevU, dl = nl!.Pitch - prevL;
                if (du != 0 && dl != 0 && Math.Sign(du) == Math.Sign(dl)) moves++;
                beats++;
                minIv = Math.Min(minIv, iv); maxIv = Math.Max(maxIv, iv);
            }
            else
            {
                Close();
                if (f != 0) { startBeat = k; beats = 1; fam = f; minIv = maxIv = iv; }
            }
            if (nu != null && nl != null) { prevU = nu.Pitch; prevL = nl.Pitch; }
            prevG = g;
        }
        Close();
        r.Pairs.Add(row);
    }

    /// <summary>The §8.2 ordinary-sense chain, event by event, mirroring
    /// <see cref="ParallelAnalyzer"/> with the family test in place of the same-size test; also
    /// the pair's both-sounding time, split by station.</summary>
    static void StrictChainsAndSounding(VoicePart up, VoicePart lo, List<long> arrivals, PairRow row, Result r)
    {
        var set = new SortedSet<long>();
        foreach (var x in up.Notes) { set.Add(x.OnTick); set.Add(x.OffTick); }
        foreach (var x in lo.Notes) { set.Add(x.OnTick); set.Add(x.OffTick); }
        var ticks = set.ToList();

        (int u, int l)? prev = null;
        int run = 0;
        void End() { if (run >= 2) row.StrictChains.Add(run); run = 0; }

        // The audit's rule beside it (v04_motion.pl, "generic same_kind_only"): a rest does not
        // end a chain, a parallel of the other family does. Kept only to show that this rule is
        // the whole difference between the two published counts.
        int aRun = 0, aFam = 0;
        void AuditEnd(int restart, int fam) { if (aRun >= 2) row.AuditChains.Add(aRun); aRun = restart; aFam = fam; }

        for (int i = 0; i < ticks.Count; i++)
        {
            long t = ticks[i];
            var nu = up.NoteAt(t); var nl = lo.NoteAt(t);
            if (nu == null || nl == null) { prev = null; End(); continue; }
            if (i + 1 < ticks.Count)
            {
                row.BothSoundingTicks += ticks[i + 1] - t;
                foreach (var (st, tk) in Vocabulary.StationSplit(arrivals, t, ticks[i + 1]))
                    r.BothByStation[st] = r.BothByStation.GetValueOrDefault(st) + tk;
            }
            var cur = (u: nu.Pitch, l: nl.Pitch);
            if (prev == null) { prev = cur; continue; }
            if (cur == prev.Value) continue;
            int du = cur.u - prev.Value.u, dl = cur.l - prev.Value.l;
            if (du == 0 || dl == 0) { prev = cur; End(); AuditEnd(0, 0); continue; }
            int fPrev = FamilyOf(Math.Abs(prev.Value.u - prev.Value.l)), fCur = FamilyOf(Math.Abs(cur.u - cur.l));
            bool parallel = Math.Sign(du) == Math.Sign(dl) && fCur != 0 && fCur == fPrev;
            if (parallel) run++;
            else End();
            if (parallel && (aRun == 0 || aFam == fCur)) { aRun++; aFam = fCur; }
            else AuditEnd(parallel ? 1 : 0, parallel ? fCur : 0);
            prev = cur;
        }
        End();
        AuditEnd(0, 0);
    }

    // --------------------------------------------------------------- helpers ----

    /// <summary>3 for the thirds family (3 or 4 semitones folded, tenths included), 6 for the
    /// sixths (8 or 9), 0 for anything else.</summary>
    public static int FamilyOf(int absInterval) => (absInterval % 12) switch
    {
        3 or 4 => 3,
        8 or 9 => 6,
        _ => 0,
    };

    /// <summary>Registral pair class, pooled over voice counts.</summary>
    public static string PairClassOf(int a, int b, int n)
    {
        if (a == 0 && b == n - 1) return "outer";
        if (b == a + 1) return a == 0 ? "top-adjacent" : b == n - 1 ? "bottom-adjacent" : "inner-adjacent";
        return a == 0 ? "top-skip" : b == n - 1 ? "bottom-skip" : "inner-skip";
    }

    public static readonly string[] PairClassOrder =
        { "top-adjacent", "inner-adjacent", "bottom-adjacent", "outer", "top-skip", "inner-skip", "bottom-skip" };

    /// <summary>S, A, T, B in a four-voice movement; the registral index elsewhere.</summary>
    public static string SlotName(int i, int n) => n == 4 ? "SATB"[i].ToString() : $"v{i + 1}";

    /// <summary>True when the voice sounds without a rest from tick a to tick b.</summary>
    static bool Contiguous(VoicePart v, long a, long b)
    {
        if (a < 0) return false;
        int i = v.IndexOfNoteAt(a), j = v.IndexOfNoteAt(b);
        if (i < 0 || j < 0) return false;
        for (int k = i; k < j; k++)
            if (v.Notes[k + 1].OnTick != v.Notes[k].OffTick) return false;
        return true;
    }

    /// <summary>How far past tick g the voice sounds without a rest, capped at limit.</summary>
    static long SoundsUntil(VoicePart v, long g, long limit)
    {
        int k = v.IndexOfNoteAt(g);
        if (k < 0) return g;
        long reach = v.Notes[k].OffTick;
        while (reach < limit && k + 1 < v.Notes.Count && v.Notes[k + 1].OnTick == reach)
            reach = v.Notes[++k].OffTick;
        return Math.Min(reach, limit);
    }

    /// <summary>Attack ticks strictly after start and before end.</summary>
    static HashSet<long> Attacks(VoicePart v, long start, long end)
    {
        var s = new HashSet<long>();
        foreach (var x in v.Notes)
        {
            if (x.OnTick >= end) break;
            if (x.OnTick > start) s.Add(x.OnTick);
        }
        return s;
    }

    /// <summary>True when the voice's note at start began after a rest (or opens the voice)
    /// no more than a semibreve before start.</summary>
    static bool EnteredWithin(VoicePart v, long start)
    {
        int k = v.IndexOfNoteAt(start);
        if (k < 0) return false;
        while (k > 0 && v.Notes[k - 1].OffTick == v.Notes[k].OnTick) k--;
        return start - v.Notes[k].OnTick <= NoteValue.Semibreve;
    }

    public static long UnionTicks(IEnumerable<(long S, long E)> spans)
    {
        long total = 0, curS = -1, curE = -1;
        foreach (var (s, e) in spans.OrderBy(x => x.S))
        {
            if (s > curE) { if (curE > curS) total += curE - curS; curS = s; curE = e; }
            else curE = Math.Max(curE, e);
        }
        if (curE > curS) total += curE - curS;
        return total;
    }
}
