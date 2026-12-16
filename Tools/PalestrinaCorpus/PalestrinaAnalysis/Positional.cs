namespace PalestrinaAnalysis;

/// <summary>The inter-cadence span: the shared coordinate of the positional measurement
/// commissioned by the counterpoint thread (ISS-143, C34 item 4).
///
/// A span runs from one cadential arrival to the NEXT one. The boundary is a SUSPENSION
/// cadence that is NOT evaded — his ruling 2026-08-14, taken on the reading of the practice:
/// an evaded arrival is one the music declines to stop on, so it does not end a span. The 687
/// evaded arrivals are still measured, in their own column of the arrival table.
///
/// The first span of a movement runs from the first onset to the first arrival (Opening = true).
/// Material after the LAST arrival has no next arrival, so it carries no position and is
/// excluded from every table; its size is reported.</summary>
public sealed class CadenceSpan
{
    public required Movement Mov;
    public long Start, End;               // Start = previous arrival (or first onset); End = this arrival
    public int Index;                     // 0-based within the movement
    public bool Opening;                  // no previous arrival
    public bool Declamatory;              // the movement does not open with a point of imitation
    public long Dur => End - Start;

    public double PositionOf(long t) => Dur <= 0 ? 0.0 : Math.Clamp((t - Start) / (double)Dur, 0.0, 1.0);
    public int DecileOf(long t) => Math.Min(9, (int)(PositionOf(t) * 10));
    public double QuartersToArrival(long t) => (End - t) / (double)PositionalAnalyzer.Tpq;

    public static string BucketOf(double quartersToArrival) =>
        quartersToArrival < 2 ? "0-2" : quartersToArrival < 4 ? "2-4" : quartersToArrival < 8 ? "4-8" : "8+";
}

public static class PositionalAnalyzer
{
    public const long Tpq = NoteValue.Tpq;

    /// <summary>A rest of this length or longer ends a phrase. LEFT AT A SEMIMINIM deliberately
    /// under ISS-164, where every other threshold moved: the phrase count was measured against
    /// 96, 192 and 384 ticks and came out 45,719 / 45,719 / 45,671, so the choice cannot affect
    /// a published figure and moving it would perturb 48 phrase boundaries for nothing.</summary>
    public const long PhraseGap = NoteValue.Semiminim;

    /// <summary>Spans shorter than this carry no decile coordinate (his question 3). ONE BAR:
    /// written `4 * Tpq` when a bar of the transcription was four quarters, which is half a bar
    /// of 4/2 (ISS-164).</summary>
    public const long DecileFloor = NoteValue.Breve;

    /// <summary>A semibreve — correctly named only since the corpus moved to original values.
    /// The same 768 ticks was a BREVE in the old transcription, so every §13 Table 4 figure
    /// computed before 2026-08-15 used a window twice this long under this name.</summary>
    public const long SemibreveTicks = NoteValue.Semibreve;

    // ---------------------------------------------------------------- row types ----

    /// <summary>One note placed on the span coordinate. Emitted twice per corpus — once for the
    /// written reading, once for the tie-merged reading (see <see cref="MergeTies"/>).</summary>
    public sealed class PosNoteRow
    {
        public required string File, Group;
        public long OnTick, Dur;
        public int Decile = -1;                // -1 = span shorter than the floor, or outside every span
        public string Bucket = "";             // "" = outside every span
        public bool MinimSyncope, Declamatory, InSpan;
        public string DurClass = "";
    }

    /// <summary>One suspension — cadential or body — with how its preparation tone was entered.
    /// This is ISS-139's permanent number.</summary>
    public sealed class SuspensionPrepRow
    {
        public required string File, Voice, Group, Entry;
        public int Rank, Measure;
        public long DissStart, PrepOnset, GapTicks;
        public bool Cadential;                 // the dissonance onset belongs to a detected cadential suspension
        public bool HiddenByRestrike;          // only a suspension when a restrike is read as a tie
        public int Decile = -1;
        public string Bucket = "";
    }

    /// <summary>One phrase entry and the rest that preceded it.</summary>
    public sealed class EntryRestRow
    {
        public required string File, Voice, Group, RestClass;
        public int Rank;
        public long Tick, RestTicks;
        public bool Imitative, MovementOpening;
        public int Decile = -1;
        public string Bucket = "";
    }

    /// <summary>One arrival, with the elision measurements that indict our seams.</summary>
    public sealed class ArrivalOverlapRow
    {
        public required string File;
        public long Tick;
        public int Measure;
        public bool Evaded;
        public double? QuartersToNextEntry;    // null = no phrase entry inside the window at all
        /// <summary>An entry begins within a SEMIBREVE of the arrival — the window this column
        /// has always been named for. Before the corpus moved to original values the code passed
        /// 768 ticks under this name and 768 ticks was a BREVE, so every elision figure published
        /// before 2026-08-15 used the wider window (ISS-164). Both are now measured.</summary>
        public bool EntryWithinSemibreveAfter;

        /// <summary>An entry begins within a BREVE — the window the pre-2026-08-15 figures
        /// actually used. Carried so the two are comparable instead of merely different.</summary>
        public bool EntryWithinBreveAfter;

        public bool GeneralPause;              // every voice silent at some instant within a semibreve after, before the movement's end
        public int VoicesAtArrival, VoicesAfterMinim;
    }

    /// <summary>One adjacent pair of same-pitch, exactly contiguous notes in a voice — the
    /// restruck-or-tied ambiguity. Either one sung note the transcription wrote as two, or two
    /// genuine repeated notes. These rows are the evidence for which reading the corpus supports.</summary>
    public sealed class TiePairRow
    {
        public required string File, Voice, Group;
        public long FirstOnset, SecondOnset, FirstDur, SecondDur;
        public double SecondBeat;
        public bool SecondOnStrongQuarter;
        public bool MergedIsStandardValue;      // does merging produce a duration the corpus actually writes?
        public bool AtCadenceArrival;           // the second note begins exactly at a detected arrival
        public bool IsCantizansAtArrival;       // ...in the cantizans voice of it — caveat 4's restruck arrival
        public bool SecondIsSuspension;         // the second note is dissonant at onset and resolves down by step
    }

    /// <summary>Time-weighted sounding-voice count in one cell of the coordinate.</summary>
    public sealed class TextureCellRow
    {
        public required string Coordinate, Key;
        public double MeanVoices;
        public long Ticks;
    }

    /// <summary>A run of notes each a quarter or shorter — the moving-note passage.
    /// NOTE: the commission cites a "§5.1 episode detector" that does not exist in the
    /// heuristics document or in this analyzer. The definition here is this thread's and is
    /// stated in the report: a maximal run of >= 3 consecutive notes inside one phrase, each of
    /// duration &lt;= a quarter.</summary>
    public sealed class CrotchetEpisodeRow
    {
        public required string File, Voice, Group;
        public int Rank, NoteCount;
        public long StartTick, Ticks;
        public int Decile = -1;
        public string Bucket = "";
    }

    public sealed class PositionalResult
    {
        public List<CadenceSpan> Spans = new();
        public List<PosNoteRow> NotesWritten = new();
        public List<PosNoteRow> NotesTieMerged = new();
        public List<SuspensionPrepRow> Preps = new();
        public List<EntryRestRow> Entries = new();
        public List<ArrivalOverlapRow> Arrivals = new();
        public List<TextureCellRow> Texture = new();
        public List<CrotchetEpisodeRow> Episodes = new();
        public List<TiePairRow> TiePairs = new();

        public int MovementsWithNoBoundary;
        public long TailTicks, TotalTicks;      // material after the last arrival, and all movement time
        public int ContiguousSamePitchPairs, AdjacentPairs;
        public int SpansBelowFloor;
    }

    // ------------------------------------------------------------------- driver ----

    public static PositionalResult Analyze(
        List<Movement> movements,
        List<CadenceEvent> allCadences,
        Dictionary<Movement, List<Slice>> slicesByMovement,
        HashSet<string> declamatoryFiles)
    {
        var res = new PositionalResult();

        // The corpus's own written-duration inventory: a value the corpus writes for at least
        // 0.5% of its notes. Used to ask whether merging a same-pitch pair would manufacture a
        // duration the style does not use.
        var durCounts = new Dictionary<long, int>();
        int allNotes = 0;
        foreach (var mov in movements)
            foreach (var v in mov.Voices)
                foreach (var n in v.Notes) { durCounts[n.Dur] = durCounts.GetValueOrDefault(n.Dur) + 1; allNotes++; }
        var standardDurations = durCounts.Where(kv => kv.Value >= allNotes / 200).Select(kv => kv.Key).ToHashSet();

        foreach (var mov in movements)
        {
            res.TotalTicks += mov.LastOffTick;
            bool declam = declamatoryFiles.Contains(mov.RelPath);
            var cads = allCadences.Where(e => e.Mov == mov).ToList();

            // ---- boundaries: suspension cadences that are not evaded ----
            var boundaries = cads
                .Where(e => !e.Evaded && e.Susp != SuspensionKind.None)
                .Select(e => e.T).Distinct().OrderBy(t => t).ToList();

            long firstOnset = mov.Voices.SelectMany(v => v.Notes).Min(n => n.OnTick);
            var spans = new List<CadenceSpan>();
            for (int i = 0; i < boundaries.Count; i++)
            {
                long start = i == 0 ? firstOnset : boundaries[i - 1];
                if (boundaries[i] <= start) continue;               // duplicate or degenerate
                spans.Add(new CadenceSpan
                {
                    Mov = mov, Start = start, End = boundaries[i],
                    Index = spans.Count, Opening = i == 0, Declamatory = declam,
                });
            }
            res.Spans.AddRange(spans);
            if (spans.Count == 0) { res.MovementsWithNoBoundary++; res.TailTicks += mov.LastOffTick; continue; }
            res.TailTicks += Math.Max(0, mov.LastOffTick - spans[^1].End);
            res.SpansBelowFloor += spans.Count(s => s.Dur < DecileFloor);

            var locate = new SpanLocator(spans);

            // ---- tables 1 and 2: duration mix and syncope, both readings ----
            foreach (var v in mov.Voices)
            {
                string group = v.Position;
                AddNotes(res.NotesWritten, mov, v.Notes, group, locate, declam);
                AddNotes(res.NotesTieMerged, mov, MergeTies(v.Notes), group, locate, declam);
                res.AdjacentPairs += Math.Max(0, v.Notes.Count - 1);
            }

            // ---- table 3: suspension preparations ----
            var cadentialOnsets = cads.Where(e => e.Susp != SuspensionKind.None && e.SuspOnset >= 0)
                                      .Select(e => e.SuspOnset).ToHashSet();
            var preps = Preparations(mov, cadentialOnsets, locate, declam).ToList();
            res.Preps.AddRange(preps);

            // ---- the restruck-or-tied ambiguity, with the evidence that decides it ----
            var restruckSuspensions = preps.Where(p => p.HiddenByRestrike)
                                           .Select(p => (p.Voice, p.DissStart)).ToHashSet();
            var arrivalTicks = cads.Select(e => e.T).ToHashSet();
            var cantizansArrivals = cads.Where(e => e.Cantizans != null)
                                        .Select(e => (e.Cantizans!.Name, e.T)).ToHashSet();
            foreach (var v in mov.Voices)
            {
                string group = v.Position;
                for (int i = 1; i < v.Notes.Count; i++)
                {
                    var a = v.Notes[i - 1];
                    var b = v.Notes[i];
                    if (a.OffTick != b.OnTick || a.Pitch != b.Pitch) continue;
                    res.ContiguousSamePitchPairs++;
                    double beat = mov.Locate(b.OnTick).Beat;
                    res.TiePairs.Add(new TiePairRow
                    {
                        File = mov.RelPath, Voice = v.Name, Group = group,
                        FirstOnset = a.OnTick, SecondOnset = b.OnTick,
                        FirstDur = a.Dur, SecondDur = b.Dur, SecondBeat = beat,
                        SecondOnStrongQuarter = mov.BeatStrengthAt(b.OnTick) == "strong-quarter",
                        MergedIsStandardValue = standardDurations.Contains(a.Dur + b.Dur),
                        AtCadenceArrival = arrivalTicks.Contains(b.OnTick),
                        IsCantizansAtArrival = cantizansArrivals.Contains((v.Name, b.OnTick)),
                        SecondIsSuspension = restruckSuspensions.Contains((v.Name, b.OnTick)),
                    });
                }
            }

            // ---- table 4: rests before entries ----
            var entries = ImitationAnalyzer.Entries(mov);
            ImitationAnalyzer.Cluster(entries);
            var imitativeTicks = entries.GroupBy(e => e.Cluster).Where(g => g.Count() >= 2)
                                        .SelectMany(g => g).Select(e => (e.Voice, e.Tick)).ToHashSet();
            foreach (var v in mov.Voices)
            {
                string group = v.Position;
                foreach (var ph in v.Phrases)
                {
                    long restTicks = ph.StartIndex == 0 ? -1 : ph.StartTick - v.Notes[ph.StartIndex - 1].OffTick;
                    var row = new EntryRestRow
                    {
                        File = mov.RelPath, Voice = v.Name, Group = group, Rank = v.Rank,
                        Tick = ph.StartTick, RestTicks = Math.Max(0, restTicks),
                        MovementOpening = ph.StartIndex == 0,
                        Imitative = imitativeTicks.Contains((v.Name, ph.StartTick)),
                        RestClass = ph.StartIndex == 0 ? "movement-opening" : RestClassOf(restTicks),
                    };
                    var sp = locate.SpanAt(ph.StartTick);
                    if (sp != null)
                    {
                        row.Bucket = CadenceSpan.BucketOf(sp.QuartersToArrival(ph.StartTick));
                        if (sp.Dur >= DecileFloor) row.Decile = sp.DecileOf(ph.StartTick);
                    }
                    res.Entries.Add(row);
                }
            }

            // ---- table 5: the overlap rate ----
            var phraseStarts = mov.Voices.SelectMany(v => v.Phrases.Select(p => p.StartTick)).OrderBy(t => t).ToList();
            foreach (var e in cads.Where(e => e.Susp != SuspensionKind.None))
            {
                long T = e.T;
                var inWindow = phraseStarts.Where(t => t >= T - NoteValue.Minim && t <= T + NoteValue.Breve).ToList();
                double? nearest = inWindow.Count == 0
                    ? null
                    : inWindow.Select(t => (t - T) / (double)Tpq).OrderBy(Math.Abs).First();
                // The movement's own end is not a pause (his ruling 2026-10-25, ISS-166 audit
                // ledger row PS-22): until then the silence after the last note counted, which
                // was 16 of 73 resolved cases and 38 of 56 evaded ones.
                bool pause = false;
                for (long t = T; t <= T + SemibreveTicks && t < mov.LastOffTick; t += 48)
                    if (!mov.AnyVoiceSoundingIn(t, t + 1)) { pause = true; break; }
                res.Arrivals.Add(new ArrivalOverlapRow
                {
                    File = mov.RelPath, Tick = T, Measure = mov.Locate(T).Measure, Evaded = e.Evaded,
                    QuartersToNextEntry = nearest,
                    EntryWithinSemibreveAfter = inWindow.Any(t => t >= T && t <= T + SemibreveTicks),
                    EntryWithinBreveAfter = inWindow.Any(t => t >= T && t <= T + NoteValue.Breve),
                    GeneralPause = pause,
                    VoicesAtArrival = mov.Voices.Count(v => v.NoteAt(T) != null),
                    VoicesAfterMinim = mov.Voices.Count(v => v.NoteAt(T + 2 * Tpq) != null),
                });
            }

            // ---- table 6: texture density by position ----
            var slices = slicesByMovement[mov];
            foreach (var sp in spans)
            {
                if (sp.Dur < DecileFloor) continue;
                for (int d = 0; d < 10; d++)
                {
                    long from = sp.Start + sp.Dur * d / 10, to = sp.Start + sp.Dur * (d + 1) / 10;
                    var (sum, ticks) = VoiceTicksIn(slices, from, to);
                    if (ticks > 0) res.Texture.Add(new TextureCellRow { Coordinate = "decile", Key = d.ToString(), MeanVoices = sum / (double)ticks, Ticks = ticks });
                }
            }
            foreach (var sp in spans)
            {
                var (s1, t1) = VoiceTicksIn(slices, sp.End, sp.End + 1);
                if (t1 > 0) res.Texture.Add(new TextureCellRow { Coordinate = "arrival", Key = "at", MeanVoices = s1 / (double)t1, Ticks = t1 });
                var (s2, t2) = VoiceTicksIn(slices, sp.End + 2 * Tpq, sp.End + 2 * Tpq + 1);
                if (t2 > 0) res.Texture.Add(new TextureCellRow { Coordinate = "arrival", Key = "plus-minim", MeanVoices = s2 / (double)t2, Ticks = t2 });
            }

            // ---- table 7: crotchet episodes ----
            foreach (var v in mov.Voices)
            {
                string group = v.Position;
                foreach (var ph in v.Phrases)
                {
                    int run = 0;
                    for (int i = ph.StartIndex; i <= ph.EndIndex + 1; i++)
                    {
                        bool moving = i <= ph.EndIndex && v.Notes[i].Dur <= Tpq;
                        if (moving) { run++; continue; }
                        if (run >= 3)
                        {
                            int firstIdx = i - run;
                            long start = v.Notes[firstIdx].OnTick;
                            var row = new CrotchetEpisodeRow
                            {
                                File = mov.RelPath, Voice = v.Name, Group = group, Rank = v.Rank,
                                NoteCount = run, StartTick = start,
                                Ticks = v.Notes[i - 1].OffTick - start,
                            };
                            var sp = locate.SpanAt(start);
                            if (sp != null)
                            {
                                row.Bucket = CadenceSpan.BucketOf(sp.QuartersToArrival(start));
                                if (sp.Dur >= DecileFloor) row.Decile = sp.DecileOf(start);
                            }
                            res.Episodes.Add(row);
                        }
                        run = 0;
                    }
                }
            }
        }
        return res;
    }

    // -------------------------------------------------------------- table 1 / 2 ----

    static void AddNotes(List<PosNoteRow> into, Movement mov, List<CorpusNote> notes, string group,
                         SpanLocator locate, bool declam)
    {
        foreach (var n in notes)
        {
            double beat = mov.Locate(n.OnTick).Beat;
            var row = new PosNoteRow
            {
                File = mov.RelPath, Group = group, OnTick = n.OnTick, Dur = n.Dur,
                Declamatory = declam,
                DurClass = DurClassOf(n.Dur),
                MinimSyncope = mov.IsTactusSyncope(n.OnTick, n.Dur),
            };
            var sp = locate.SpanAt(n.OnTick);
            if (sp != null)
            {
                row.InSpan = true;
                row.Bucket = CadenceSpan.BucketOf(sp.QuartersToArrival(n.OnTick));
                if (sp.Dur >= DecileFloor) row.Decile = sp.DecileOf(n.OnTick);
            }
            into.Add(row);
        }
    }

    /// <summary>The tie reading of question 4: two notes of the SAME pitch whose first ends exactly
    /// where the second begins are one sung note written as two (these transcriptions restrike where
    /// the practice ties — heuristics §1 caveat 4). Only exact contiguity merges; the sub-eighth
    /// articulation gaps the caveat also names are left alone, since they are not unambiguous.</summary>
    public static List<CorpusNote> MergeTies(List<CorpusNote> notes)
    {
        var outp = new List<CorpusNote>();
        foreach (var n in notes)
        {
            if (outp.Count > 0 && outp[^1].Pitch == n.Pitch && outp[^1].OffTick == n.OnTick)
                outp[^1] = outp[^1] with { OffTick = n.OffTick };
            else outp.Add(n);
        }
        return outp;
    }

    public static string DurClassOf(long dur) =>
        dur >= 4 * Tpq ? "semibreve+" : dur >= 2 * Tpq ? "minim" : dur >= Tpq ? "crotchet" : "quaver";

    // ------------------------------------------------------------------ table 3 ----

    /// <summary>Every suspension in the movement, cadential and body alike, classified by how its
    /// preparation tone was entered. A suspension = a note already sounding when it becomes
    /// dissonant, whose dissonance lasts to the note's end, and which then steps down by a semitone
    /// or a tone — the same rule the dissonance analyzer uses for its "suspension" kind.
    ///
    /// The restrike reading (question 4) adds a second pass: a note STRUCK exactly where the
    /// dissonance begins, at the same pitch as the immediately preceding note which ends exactly
    /// there, and which resolves down by step. The written reading cannot see these at all — under
    /// it they are struck dissonances, not suspensions. They are counted and marked.</summary>
    static IEnumerable<SuspensionPrepRow> Preparations(Movement mov, HashSet<long> cadentialOnsets,
                                                       SpanLocator locate, bool declam)
    {
        const long Adjacent = NoteValue.Semiminim;   // the house "joined notes" tolerance (ISS-164)
        foreach (var v in mov.Voices)
        {
            string group = v.Position;
            for (int ni = 0; ni < v.Notes.Count; ni++)
            {
                var n = v.Notes[ni];
                var next = ni + 1 < v.Notes.Count && v.Notes[ni + 1].OnTick - n.OffTick <= Adjacent ? v.Notes[ni + 1] : null;
                if (next == null || (n.Pitch - next.Pitch) is not (1 or 2)) continue;   // does not resolve down by step

                long dissStart = FirstDissonanceAfterOnset(mov, v, n, out bool heldInto, out bool lastsToEnd);
                if (dissStart < 0 || !lastsToEnd) continue;

                bool hidden = !heldInto;
                if (hidden)
                {
                    // only a suspension if the restrike is read as a tie: same pitch, exactly contiguous
                    if (ni == 0) continue;
                    var prevN = v.Notes[ni - 1];
                    if (prevN.Pitch != n.Pitch || prevN.OffTick != n.OnTick) continue;
                }

                // the preparation tone is the note that carries the pitch into the dissonance
                int prepIdx = ni;
                if (hidden) prepIdx = ni - 1;
                var prep = v.Notes[prepIdx];
                string entry;
                long gap;
                if (prepIdx == 0) { entry = "movement-opening"; gap = -1; }
                else
                {
                    var before = v.Notes[prepIdx - 1];
                    gap = prep.OnTick - before.OffTick;
                    entry = gap >= PhraseGap ? "rest-entered"
                          : before.Pitch == prep.Pitch ? "sung-same-pitch"
                          : "sung-moving";
                }

                var row = new SuspensionPrepRow
                {
                    File = mov.RelPath, Voice = v.Name, Group = group, Rank = v.Rank,
                    Measure = mov.Locate(dissStart).Measure,
                    DissStart = dissStart, PrepOnset = prep.OnTick, GapTicks = gap,
                    Cadential = cadentialOnsets.Contains(dissStart),
                    HiddenByRestrike = hidden,
                    Entry = entry,
                };
                var sp = locate.SpanAt(dissStart);
                if (sp != null)
                {
                    row.Bucket = CadenceSpan.BucketOf(sp.QuartersToArrival(dissStart));
                    if (sp.Dur >= DecileFloor) row.Decile = sp.DecileOf(dissStart);
                }
                yield return row;
            }
        }
    }

    /// <summary>Tick at which this note first becomes dissonant, or -1. heldInto = the dissonance
    /// begins after the note's own onset (the written reading's requirement); lastsToEnd = the
    /// dissonance is still present at the note's release.</summary>
    static long FirstDissonanceAfterOnset(Movement mov, VoicePart v, CorpusNote n, out bool heldInto, out bool lastsToEnd)
    {
        heldInto = false; lastsToEnd = false;
        var ticks = new List<long> { n.OnTick };
        foreach (var other in mov.Voices)
        {
            if (ReferenceEquals(other, v)) continue;
            foreach (var o in other.Notes)
            {
                if (o.OnTick >= n.OffTick) break;
                if (o.OnTick > n.OnTick) ticks.Add(o.OnTick);
                if (o.OffTick > n.OnTick && o.OffTick < n.OffTick) ticks.Add(o.OffTick);
            }
        }
        ticks.Sort();
        long start = -1;
        foreach (var t in ticks.Distinct())
        {
            bool d = DissonanceAnalyzer.DissonantAt(mov, v, n, t);
            if (d && start < 0) start = t;
            else if (!d && start >= 0) return -1;    // the dissonance broke off before the release
        }
        if (start < 0) return -1;
        heldInto = start > n.OnTick;
        lastsToEnd = true;
        return start;
    }

    // ------------------------------------------------------------------ table 4 ----

    public static string RestClassOf(long restTicks) =>
        restTicks < PhraseGap ? "no-rest"
        : restTicks <= 2 * Tpq ? "<=minim"
        : restTicks <= 4 * Tpq ? "semibreve"
        : restTicks <= 8 * Tpq ? "breve"
        : "longer";

    // ------------------------------------------------------------------ table 6 ----

    /// <summary>Sum of (sounding voices x ticks) and the window's tick count, silence counting 0.</summary>
    static (long Sum, long Ticks) VoiceTicksIn(List<Slice> slices, long from, long to)
    {
        if (to <= from) return (0, 0);
        long sum = 0;
        foreach (var s in slices)
        {
            if (s.End <= from) continue;
            if (s.Start >= to) break;
            long overlap = Math.Min(s.End, to) - Math.Max(s.Start, from);
            if (overlap > 0) sum += overlap * s.VoicesSounding;
        }
        return (sum, to - from);
    }

    // ------------------------------------------------------------------- lookup ----

    sealed class SpanLocator
    {
        readonly List<CadenceSpan> _spans;
        public SpanLocator(List<CadenceSpan> spans) { _spans = spans; }

        /// <summary>The span holding this tick: Start &lt; t &lt;= End — the arrival tick itself
        /// belongs to the span it CLOSES, never to the one it opens. The first span also holds its
        /// own Start (the movement's first onset). Null after the last arrival.
        ///
        /// Until 2026-10-24 the search tested both ends closed (Start &lt;= t &lt;= End), so a note
        /// struck exactly on an arrival matched two spans and went to whichever the binary search
        /// visited first — an arbitrary choice per arrival (723 arrivals sent such notes to the
        /// closing span, 521 to the opening one, over about 11,700 notes). Found by the ISS-166
        /// independent audit (ledger row PS-7); it moved only the end deciles and the 0–2 / 8+
        /// buckets of §13's tables.</summary>
        public CadenceSpan? SpanAt(long t)
        {
            int lo = 0, hi = _spans.Count - 1;
            while (lo <= hi)
            {
                int mid = (lo + hi) / 2;
                bool belowStart = mid == 0 ? t < _spans[mid].Start : t <= _spans[mid].Start;
                if (belowStart) hi = mid - 1;
                else if (t > _spans[mid].End) lo = mid + 1;
                else return _spans[mid];
            }
            return null;
        }
    }
}
