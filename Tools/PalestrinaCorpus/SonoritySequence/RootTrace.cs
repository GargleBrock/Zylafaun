using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
using System.Text;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// ROOT TRACE: the sounding root read FROM THE SCORE, followed event to event
// across the phrase (rulings C80/C81/C82, 2026-09-02; renamed from `phrase-root`
// by the C81 fifth amendment, 2026-09-03 — there is no object here that is "the
// root of a phrase", and "root motion" as a name carries the functional-harmonic
// association this measurement exists to avoid).
//
// C81 rejects the Hindemith root as the basis of root motion for this corpus:
// "Hindemith's theories were developed for tonal music or rather, for
// demonstrating a basis for tonal music," so a root-finder built to demonstrate
// a basis for tonality is the wrong instrument for measuring what modal
// counterpoint does. His commission: "find the root where it actually exists in
// the score and trace its motion through the score over each phrase, tracking
// its sonorities as we've discussed."
//
// C80 fixes what "its sonorities" means: a sonority's identity is its ROOT
// together with its interval configuration — major against minor, the
// distinctions of the fifth (present, absent, bare), and ROOT POSITION.
//
// C82 removes the incidental dissonance: "time-limited, properly resolved
// dissonances should be removed from the analysis. We'll consider them
// incidental for now." Applied through the §4 grammar's own ornament kinds
// (passing, neighbor, cambiata, escape, anticipation), whole note removed.
// Suspensions stay — a suspended tone is one note whose earlier portion is its
// consonant preparation, so removing it would delete real harmony too.
//
// WHERE THE ROOT ACTUALLY EXISTS. Every reading here is taken from the sounding
// voicing, never from a re-voiced abstraction:
//   - the root is a pitch class that IS SOUNDING in the slice;
//   - its position is read from the ACTUAL lowest sounding pitch, so root
//     position, third in the bass and fifth in the bass are three different
//     identities, not one;
//   - the root's own sounding pitch (its lowest octave instance) is carried, so
//     root motion can be reported registrally — the direction the root actually
//     moved in the score — as well as by pitch class.
// No chord is completed, implied, or invented: a sonority with no root present
// in it is recorded as rootless rather than assigned one.
//
// ROOT STRENGTH (his order 2026-08-19, brought into this probe 2026-09-02 at his
// "make the repair and recalculate"). Root authority differs by construction: a
// complete triad's root is a solid fact, a bare third's is an inference, and a
// bare fourth's root is the note the theory names rather than anything the score
// asserts. Until now this probe weighted them all alike, so a bare third's root
// carried the same vote as a triad's in every table. Each reading kind now
// carries a WEIGHT, in the shape of the C82 first amendment — a knob, not an
// include-or-exclude:
//   - an EVENT's weight is the duration-weighted mean of its slices' weights, so
//     an event that is mostly a complete triad is mostly trusted;
//   - a STEP's weight is the PRODUCT of its two events' weights: a motion is no
//     stronger than the weaker end it is read from;
//   - every share in the ROOT-MOTION tables is a weighted share.
// THE SPLIT (C81 fourth amendment, 2026-09-03). Root authority grades certainty
// about the ROOT and multiplies ONLY testimony about the root — the motion
// steps, the identity sequences, the closes-on-the-final. The CONFIGURATION
// columns (quality, bass position, fifth present or absent) are read directly
// from the score and are certain whatever the root's certainty, so their
// per-position shares are shares of EVENTS, unweighted; multiplying them by the
// weight had emptied the fifth-absent column to 0.0% everywhere, since the
// fifth-absent kinds are exactly the two graded 0. The duration census (§4) was
// never weighted and stays as the corpus-wide totals.
// The DEFAULT weights reproduce his 2026-08-19 grading exactly (strongly rooted
// constructions 1, the rest 0) so that the default is his ruling and not a
// session's invention. Any value is his to set from the command line:
// `root-trace <corpus> third=0.5 fourth=0.75`. By the C81 seventh amendment the
// bare third/sixth no longer takes the table's 0 by default: each dyad event's
// authority is its own sounding-reading weight from the §14 measured-rate table
// (per-event, set from measured numbers as the third amendment required), and
// `third=` is the MANUAL OVERRIDE that, when supplied, replaces the per-event
// values. The three-grading exhibits in §§0 and 6 keep the original grading
// (dyad at 0) as their `graded` baseline.
//
// THE ALONGSIDE DISTRIBUTION (C81 first/second/sixth amendments, 2026-09-03).
// A bare third/sixth carries TWO candidate readings in a real ~2:1 mixture; the
// event carries both as a weighted distribution MEASURED ALONGSIDE the single
// root field, which stays the operative reading everywhere else. Weights come
// from a measured-rate table keyed by the departure witness alone (the one
// signal that survived its displaced-attack control); the no-signal fallback is
// the measured rate pair. §14 of the report holds the table, the admission
// tests for further keys (his call), and the trace consumed against forced.
//
// Measure only. Nothing here touches engine code, and no flux object is chosen
// on the strength of this probe.
// ─────────────────────────────────────────────────────────────────────────────
static class RootTrace
{
    // Quality: maj | min | dim | aug (a third is present) | open (a bare fifth
    // or fourth, no third). FifthPresent is false exactly for the third/sixth
    // dyads — his "distinctions of the fifth."
    // Position: root | third | fifth | other (the bass is an added tone).
    sealed record Reading(int RootPc, string Quality, string Position,
        bool FifthPresent, bool AddedTone, bool Ambiguous, string Kind);

    internal sealed record Ev(long Start, long Dur, int RootPc, string Quality, string Position,
        bool FifthPresent, string Kind, int RootPitch, int BassPitch, bool Ambiguous,
        double Weight,
        // ── the alongside candidate-root distribution (C81 first, second and sixth
        // amendments). A bare third/sixth carries TWO candidate readings; the fields
        // below hold what the departure-witness test observed at this event's start,
        // from which the measured-rate table derives the two weights. AltRootPc is the
        // absent-root candidate (-1 for every other kind); WitClass: -1 = not a dyad
        // (or a blended event whose first slice was not the bare dyad), 0 = neither
        // witness departed, 1 = the sounding-reading's fifth departed into the third,
        // 2 = the absent root departed into it, 3 = both. CtrlN/CtrlResA/CtrlResB are
        // the same test at the displaced control attacks.
        int AltRootPc = -1, int WitClass = -1, int CtrlN = 0, int CtrlResA = 0,
        int CtrlResB = 0, bool NearCad = false,
        // ── the Hindemith parameters, measured ALONGSIDE (his commission 2026-09-06, the
        // harmonic-cogency battery). C81's rejection of the Hindemith root as the OPERATIVE
        // root stands: RootPc above remains the score-read root everywhere. These fields
        // carry, from the event's first sounding voicing: the Hindemith root pc, the
        // best-interval rank it was read from (lower = felt more strongly), and the
        // analyzer's numeric root strength. -1 = no reading (raw pass, or a refusal).
        int HRootPc = -1, double HRank = -1, double HStrength = -1)
    {
        public long End => Start + Dur;
        /// <summary>The C80 identity with the root left out: quality, position, and whether
        /// the fifth is there. This is the alphabet the transition tables run over.</summary>
        public string Config => $"{Quality} {Position}{(FifthPresent ? "" : " no5")}";
        /// <summary>A distribution-carrying event: the settled kind is the bare dyad and the
        /// witness test ran at its start.</summary>
        public bool CarriesDistribution => Kind == "bare third/sixth" && AltRootPc >= 0;
    }

    internal sealed class Phrase
    {
        public required string File;
        public required string Mode;
        public int FinalPc;
        public long Start, End;
        public required List<Ev> Events;
        public bool EndsAtCadence;
        public long Dur => End - Start;
        public double Breves => Dur / (double)NoteValue.Breve;
    }

    /// <summary>Everything one reading of the corpus accumulates, so the reduced reading
    /// (C82) and the unreduced one can be gathered by the same code and compared.</summary>
    internal sealed class Acc
    {
        public SortedDictionary<string, long> KindTicks = new();
        public long Sounding, AmbiguousTicks;
        public Dictionary<string, long> IdentTicks = new();
        public Dictionary<string, int> IdentCount = new();
        public long BothRooted, SameRoot, HindemithOnly, ScoreOnly;
        public List<Phrase> Union = new(), Cadence = new(), Pause = new();
        public Dictionary<string, List<Phrase>> ByMode = new();
        public int RemovedNotes;
        /// <summary>Tones the grammar marked as ornaments only because they clash with
        /// another ornament, kept in the sonority (C82 fourth amendment).</summary>
        public int KeptFrameNotes;
        /// <summary>D598 sixth amendment: the suspended notes left out while their dissonance
        /// lasts, and for how many ticks in all.</summary>
        public int SuspendedNotesLeftOut;
        public long SuspendedTicksLeftOut;
    }

    internal sealed record Step(int Fold, int Reg, int BassMove, string FromPos, string ToPos,
        string FromCfg, string ToCfg, int Third, int FromEnd, double Weight,
        string FromKind, string ToKind);

    /// <summary>Root authority per reading kind. The defaults are his 2026-08-19 grading
    /// mapped onto the kinds this probe reads: triad-or-larger, fifth-dyad and fourth-dyad
    /// are strongly rooted and score 1; the third-or-sixth dyad is not and scores 0. Every
    /// value is overridable from the command line, which is the point of the knob.</summary>
    static readonly Dictionary<string, double> RootWeight = new()
    {
        ["complete triad"] = 1.0,
        ["triad with added tone"] = 1.0,
        ["bare fifth"] = 1.0,
        ["fifth with added tone"] = 1.0,
        ["bare fourth"] = 1.0,
        ["bare third/sixth"] = 0.0,
        ["third with added tone"] = 0.0,
    };

    /// <summary>Command-line overrides: `triad=`, `triad-added=`, `fifth=`, `fifth-added=`,
    /// `fourth=`, `third=`, `third-added=`.</summary>
    static readonly Dictionary<string, string> WeightAlias = new()
    {
        ["triad"] = "complete triad",
        ["triad-added"] = "triad with added tone",
        ["fifth"] = "bare fifth",
        ["fifth-added"] = "fifth with added tone",
        ["fourth"] = "bare fourth",
        ["third"] = "bare third/sixth",
        ["third-added"] = "third with added tone",
    };

    static readonly (int[] pat, string qual)[] Triads =
    {
        (new[] { 0, 4, 7 }, "maj"),
        (new[] { 0, 3, 7 }, "min"),
        (new[] { 0, 3, 6 }, "dim"),
        (new[] { 0, 4, 8 }, "aug"),
    };

    static readonly string[] DegreeName =
    { "final", "m2", "M2", "m3", "M3", "P4", "TT", "P5", "m6", "M6", "m7", "M7" };

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static void Run(string[] args)
    {
        bool thirdOverridden = false;
        foreach (string a in args.Where(a => a.Contains('=')))
        {
            var kv = a.Split('=', 2);
            if (WeightAlias.TryGetValue(kv[0].ToLowerInvariant(), out string? kind)
                && double.TryParse(kv[1], out double w))
            {
                RootWeight[kind] = w;
                // C81 seventh amendment: `third=` is the manual override that replaces the
                // per-event table weights; supplying it turns the per-event path off.
                if (kind == "bare third/sixth") thirdOverridden = true;
                Console.WriteLine($"root weight override: {kind} = {w:0.###}");
            }
            else Console.WriteLine($"ignored argument '{a}' (not a root-weight override)");
        }
        string corpusRoot = CorpusPaths.ResolveCorpusRoot(args.Where(a => !a.Contains('=')).ToArray());
        var an = Analyze(corpusRoot, thirdOverridden);
        WriteEventCsv(an.Reduced.Union, an.Dist);
        WritePhraseCsv(an.Reduced.Union);
        string md = BuildReport(an.Movements, an.Reduced, an.Raw, an.RemovedByKind, an.Dist, thirdOverridden);
        File.WriteAllText(Path.Combine(CorpusPaths.ResultsDir, "ROOT_TRACE.md"), md);
        Console.WriteLine(md);
        Console.WriteLine($"written to {CorpusPaths.ResultsDir}");
        CorpusPaths.PrintReportReminder();
    }

    /// <summary>Everything one full pass over the corpus produces, packaged so another probe
    /// mode (FluxSpan) can consume the settled root-trace layer without re-implementing it:
    /// the reduced and unreduced readings, the ornament-removal census, the alongside
    /// distribution table, and the movement count.</summary>
    internal sealed class Analysis
    {
        public required Acc Reduced, Raw;
        public required Dictionary<string, int> RemovedByKind;
        public required DistTable Dist;
        public int Movements;
        /// <summary>The loaded movements themselves (keyed downstream by RelPath), so a
        /// battery building on this layer can locate ticks in measures and re-read the
        /// dissonance grammar without a second corpus load.</summary>
        public required List<Movement> Loaded;
    }

    /// <summary>The whole corpus pass: load, stamp finals, build the reduced and raw slice
    /// streams, trace events and phrases, compute the alongside distribution, and — unless
    /// `third=` was overridden — apply the seventh amendment's per-event dyad authority.
    /// This is the settled measurement layer every downstream flux probe builds on.</summary>
    internal static Analysis Analyze(string corpusRoot, bool thirdOverridden = false)
    {
        Directory.CreateDirectory(CorpusPaths.ResultsDir);
        Classing.Configure();                       // only for the disagreement section

        var anchors = LoadAnchorTicks();
        Console.WriteLine($"anchors: {anchors.Sum(kv => kv.Value.Count):N0} completed suspension cadences");

        var movs = CorpusLoader.LoadAll(corpusRoot);
        Console.WriteLine($"corpus: {movs.Count} movements");

        var reduced = new Acc();
        var raw = new Acc();
        var removedByKind = new Dictionary<string, int>();

        int done = 0;
        foreach (var mov in movs)
        {
            // The final, stamped the way the corpus analyzer stamps it, so Movement.Mode
            // resolves instead of reading "unclassified".
            long lastOn = mov.Voices.SelectMany(v => v.Notes).Max(n => n.OnTick);
            var closing = mov.Voices.Select(v => v.NoteAt(lastOn + 1)).Where(n => n != null)
                .Select(n => n!.Pitch).OrderBy(p => p).ToList();
            mov.FinalPc = closing.Count > 0 ? ((closing[0] % 12) + 12) % 12 : 0;

            var aticks = anchors.TryGetValue(mov.RelPath, out var al) ? al : new List<long>();
            var (slicesRaw, pauseStarts) = ProcessReduced(mov, aticks, reduced, removedByKind);
            Process(mov, slicesRaw, aticks, pauseStarts, raw, withHindemith: false, new HashSet<(int, int)>());

            if (++done % 200 == 0) Console.WriteLine($"  {done}/{movs.Count}");
        }

        Console.WriteLine($"{reduced.Union.Count:N0} phrases (union, reduced), " +
                          $"{reduced.Union.Sum(p => p.Events.Count):N0} rooted events; " +
                          $"{reduced.RemovedNotes:N0} ornament tones removed");

        var dist = ComputeDistribution(reduced.Union.SelectMany(p => p.Events).ToList());
        if (!thirdOverridden) Reweight(reduced, dist);
        return new Analysis
        { Reduced = reduced, Raw = raw, RemovedByKind = removedByKind, Dist = dist,
          Movements = movs.Count, Loaded = movs };
    }

    /// <summary>One movement's REDUCED reading — the exact per-movement sequence the corpus
    /// pass runs: raw slices, general-pause detection from the unreduced stream, the C82
    /// ornament suppression, reduced slices, and the event/phrase trace into
    /// <paramref name="reduced"/>. Returns the raw slices and pause set so the corpus pass
    /// can run its unreduced comparison reading without rebuilding them. Extracted for C91:
    /// the in-app measuring service runs THIS method on its adapted movement, so the service
    /// and the battery cannot diverge. Callers with no cadence anchors pass an empty list —
    /// phrase closes then come from sounding pauses alone.</summary>
    internal static (List<Slice> SlicesRaw, HashSet<long> PauseStarts) ProcessReduced(
        Movement mov, List<long> aticks, Acc reduced, Dictionary<string, int> removedByKind)
    {
        var slicesRaw = SonorityAnalyzer.BuildSlices(mov);

        // A general pause is decided from the UNREDUCED stream, so that a slice emptied
        // by ornament removal can never be mistaken for a rest.
        var pauseStarts = new HashSet<long>();
        for (int j = 1; j < slicesRaw.Count; j++)
            if (!slicesRaw[j - 1].ContiguousWith(slicesRaw[j])) pauseStarts.Add(slicesRaw[j].Start);

        var diss = DissonanceAnalyzer.Analyze(mov);
        var suppress = Vocabulary.OrnamentTones(diss, removedByKind);
        var kept = KeepFrameTones(mov, suppress);
        UncountKept(diss, kept, removedByKind);
        reduced.KeptFrameNotes += kept.Count;
        // D598 sixth amendment: a suspended note is left out while its dissonance lasts.
        var leftOut = SuspendedNoteIsLeftOut ? SuspendedStretches(mov, diss, suppress) : null;
        if (leftOut is not null)
        {
            reduced.SuspendedNotesLeftOut += leftOut.Count;
            reduced.SuspendedTicksLeftOut += leftOut.Values.Sum(l => l.Sum(x => x.To - x.From));
        }
        var slicesRed = SonorityAnalyzer.BuildSlices(mov, suppress, leftOut);
        reduced.RemovedNotes += suppress.Count;

        Process(mov, slicesRed, aticks, pauseStarts, reduced, withHindemith: true, suppress);
        return (slicesRaw, pauseStarts);
    }

    // ── the frame tones the grammar's pairwise test caught (C82 fourth amendment) ──
    // The §4 grammar judges each note against every other sounding note, so BOTH tones
    // of a clash are marked dissonant, and a consonant tone struck against an ornament
    // takes an ornament kind of its own and is removed with it. Credo_56_d m57-m58 is
    // the found case: the alto's G (a fourth over the bass D, the real dissonance) and
    // the tenor's A (a fifth over the bass, clashing only with that G) were both
    // removed, leaving D alone — no root, the trace broken, the final cadence orphaned.
    // His order 2026-10-31: set the G aside and read what is left, D and A.
    //
    // So each marked tone, in onset order, is tested against the FRAME — the tones
    // not marked, plus those already kept — at its onset and at every boundary inside
    // it, by the grammar's own test (a second or seventh against any frame tone, a
    // fourth or tritone above the lowest). A tone clashing with no frame tone anywhere
    // is kept. Session's choice: a tone that never sounds against any frame tone (every
    // other voice silent or marked too) stays removed, as before — there is nothing to
    // judge it against.

    // ── the suspended note, left out while its dissonance lasts (D598 sixth amendment) ──
    // His ruling 2026-12-25, "Root Trace: the window and the corpus tables together", after
    // D598's third amendment had ruled the same for the Chord at the cursor window. A
    // suspension (the grammar's held dissonance that then steps down) is not a tone of the
    // sonority it is held against: over the stretch the grammar finds it dissonant, and at
    // each moment of it where the note clashes with a FRAME tone (a tone not set aside as
    // an ornament; the test of KeepFrameTones), the note is left out of the slice. Before
    // the stretch (its preparation) and after it (the note it steps down to) nothing is
    // left out. This is the reading SonorityInContext gives the Chord at the cursor window,
    // moment for moment. The corpus and any piece measured in the program go through this
    // one method, so the shipped tables and the window's readings change together.

    /// <summary>D598 sixth amendment: true (as shipped) leaves a suspended note out of the
    /// sonority while its dissonance lasts; false counts it, as C82 read until 2026-12-25.
    /// A switch in the code, not on screen. The shipped tables are those of the reading
    /// that is switched on (<see cref="HarmonicCogency.ShippedTables"/>).</summary>
    public static bool SuspendedNoteIsLeftOut = true;

    /// <summary>For each suspended note, the stretches in ticks over which it is left out.</summary>
    internal static Dictionary<(int Voice, int Note), List<(long From, long To)>> SuspendedStretches(
        Movement mov, List<DissonanceEvent> diss, HashSet<(int, int)> suppress)
    {
        var leftOut = new Dictionary<(int, int), List<(long From, long To)>>();
        List<long>? bl = null;
        foreach (var e in diss)
        {
            if (e.Kind != "suspension" || e.VoiceIndex < 0 || e.NoteIndex < 0) continue;
            if (suppress.Contains((e.VoiceIndex, e.NoteIndex))) continue;
            if (bl is null)
            {
                var bounds = new SortedSet<long>();
                foreach (var v in mov.Voices) foreach (var n in v.Notes) { bounds.Add(n.OnTick); bounds.Add(n.OffTick); }
                bl = bounds.ToList();
            }
            long end = e.Tick + e.DurTicks;
            int bi = bl.BinarySearch(e.Tick);
            if (bi < 0) bi = ~bi;
            long at = e.Tick;
            while (at < end)
            {
                while (bi < bl.Count && bl[bi] <= at) bi++;
                long next = bi < bl.Count ? Math.Min(bl[bi], end) : end;
                if (ClashesWithFrame(mov, e.VoiceIndex, e.Pitch, at, suppress) == true)
                {
                    if (!leftOut.TryGetValue((e.VoiceIndex, e.NoteIndex), out var list))
                        leftOut[(e.VoiceIndex, e.NoteIndex)] = list = new List<(long, long)>();
                    if (list.Count > 0 && list[^1].To == at) list[^1] = (list[^1].From, next);
                    else list.Add((at, next));
                }
                at = next;
            }
        }
        return leftOut;
    }

    /// <summary>Removes from <paramref name="suppress"/>, and returns, every marked tone
    /// that clashes with no frame tone over its whole length.</summary>
    internal static List<(int Voice, int Note)> KeepFrameTones(Movement mov, HashSet<(int, int)> suppress)
    {
        var kept = new List<(int, int)>();
        if (suppress.Count == 0) return kept;
        var bounds = new SortedSet<long>();
        foreach (var v in mov.Voices) foreach (var n in v.Notes) { bounds.Add(n.OnTick); bounds.Add(n.OffTick); }
        var bl = bounds.ToList();

        var order = suppress
            .OrderBy(t => mov.Voices[t.Item1].Notes[t.Item2].OnTick).ThenBy(t => t.Item1).ToList();
        foreach (var (vi, ni) in order)
        {
            var n = mov.Voices[vi].Notes[ni];
            bool clash = false, judged = false;
            int bi = bl.BinarySearch(n.OnTick);
            if (bi < 0) bi = ~bi;
            for (; bi < bl.Count && bl[bi] < n.OffTick && !clash; bi++)
            {
                var c = ClashesWithFrame(mov, vi, n.Pitch, bl[bi], suppress);
                if (c is null) continue;
                judged = true;
                clash = c.Value;
            }
            if (judged && !clash) { suppress.Remove((vi, ni)); kept.Add((vi, ni)); }
        }
        return kept;
    }

    /// <summary>The grammar's dissonance test (DissonanceAnalyzer.DissonantAt) against the
    /// frame only: null when no frame tone sounds at <paramref name="t"/>.</summary>
    static bool? ClashesWithFrame(Movement mov, int vi, int pitch, long t, HashSet<(int, int)> suppress)
    {
        int lowest = pitch; bool any = false;
        var others = new List<int>();
        for (int oi = 0; oi < mov.Voices.Count; oi++)
        {
            if (oi == vi) continue;
            int idx = mov.Voices[oi].IndexOfNoteAt(t);
            if (idx < 0 || suppress.Contains((oi, idx))) continue;
            int p = mov.Voices[oi].Notes[idx].Pitch;
            others.Add(p);
            if (p < lowest) lowest = p;
            any = true;
        }
        if (!any) return null;
        foreach (var p in others)
            if (SonorityAnalyzer.Ic(p - pitch) is 1 or 2) return true;
        return pitch > lowest && ((pitch - lowest) % 12 + 12) % 12 is 5 or 6;
    }

    /// <summary>Takes the kept tones back out of the removed-by-kind tally, under the kind
    /// <see cref="Vocabulary.OrnamentTones"/> counted each under (its first ornament event).</summary>
    static void UncountKept(List<DissonanceEvent> diss, List<(int Voice, int Note)> kept,
        Dictionary<string, int> removedByKind)
    {
        if (kept.Count == 0) return;
        var keptSet = new HashSet<(int, int)>(kept);
        var seen = new HashSet<(int, int)>();
        foreach (var e in diss)
        {
            if (!Vocabulary.OrnamentKinds.Contains(e.Kind) || e.VoiceIndex < 0 || e.NoteIndex < 0) continue;
            if (!seen.Add((e.VoiceIndex, e.NoteIndex)) || !keptSet.Contains((e.VoiceIndex, e.NoteIndex))) continue;
            removedByKind[e.Kind]--;
        }
    }

    // ── one movement, one reading ───────────────────────────────────────────
    static void Process(Movement mov, List<Slice> slices, List<long> aticks,
        HashSet<long> pauseStarts, Acc acc, bool withHindemith, HashSet<(int, int)> suppress)
    {
        long movStart = slices.Count > 0 ? slices[0].Start : 0;
        long movSpan = slices.Count > 0 ? slices[^1].End - movStart : 0;
        var evs = new List<Ev>();
        var gapBefore = new List<bool>();
        // Per event, the ingredients of its root authority: the weighted sum over its
        // ROOTED duration, that duration, and how long each reading kind held it. Absorbed
        // rootless tissue lengthens an event without diluting or strengthening its root.
        var wSum = new List<double>();
        var rootedDur = new List<long>();
        var kindDur = new List<Dictionary<string, long>>();
        bool pendingGap = false;

        foreach (var s in slices)
        {
            if (pauseStarts.Contains(s.Start)) pendingGap = true;
            acc.Sounding += s.Dur;

            var r = ReadRoot(s.Pcs, ((s.Pitches[0] % 12) + 12) % 12);
            string kind = r?.Kind ?? "rootless";
            acc.KindTicks[kind] = acc.KindTicks.GetValueOrDefault(kind) + s.Dur;
            if (r is { Ambiguous: true }) acc.AmbiguousTicks += s.Dur;

            if (withHindemith)
            {
                var hc = Classing.Get(s.Pcs);
                bool hStrong = hc.RootPc >= 0 && hc.StrongRoot;
                if (r is not null && hStrong)
                { acc.BothRooted += s.Dur; if (hc.RootPc == r.RootPc) acc.SameRoot += s.Dur; }
                else if (r is null && hStrong) acc.HindemithOnly += s.Dur;
                else if (r is not null) acc.ScoreOnly += s.Dur;
            }

            if (r is null)
            {
                // A rootless slice shorter than a semiminim is tissue: it is absorbed into
                // the event it interrupts rather than breaking the trace.
                if (s.Dur <= NoteValue.Semiminim && evs.Count > 0 && !pendingGap
                    && evs[^1].End == s.Start)
                    evs[^1] = evs[^1] with { Dur = evs[^1].Dur + s.Dur };
                else pendingGap = pendingGap || s.Dur > NoteValue.Semiminim;
                continue;
            }

            int rootPitch = s.Pitches.First(p => ((p % 12) + 12) % 12 == r.RootPc);
            string ident = $"{r.Quality}|{r.Position}|{(r.FifthPresent ? "5" : "no5")}";
            acc.IdentTicks[ident] = acc.IdentTicks.GetValueOrDefault(ident) + s.Dur;

            bool merge = evs.Count > 0 && !pendingGap && evs[^1].End == s.Start
                         && evs[^1].RootPc == r.RootPc && evs[^1].Quality == r.Quality
                         && evs[^1].Position == r.Position
                         && evs[^1].FifthPresent == r.FifthPresent;
            double kw = RootWeight.GetValueOrDefault(r.Kind, 1.0);
            if (merge)
            {
                evs[^1] = evs[^1] with { Dur = evs[^1].Dur + s.Dur };
            }
            else
            {
                // The departure-witness test (C81 sixth amendment), run once at the event's
                // start, only when the event begins as the bare dyad. The definitions are
                // ThirdContext's own, so both probes measure the identical departure event.
                int altRoot = -1, witClass = -1, ctrlN = 0, ctrlResA = 0, ctrlResB = 0;
                bool nearCad = false;
                if (r.Kind == "bare third/sixth")
                {
                    int low = r.RootPc, high = (r.RootPc + (r.Quality == "maj" ? 4 : 3)) % 12;
                    int witA = (low + 7) % 12;      // the fifth the sounding-root reading predicts
                    int witB = (high + 5) % 12;     // the absent root the other reading predicts
                    altRoot = witB;
                    bool ra = ThirdContext.ResolvedInto(mov, s.Start, witA, low, high, suppress);
                    bool rb = ThirdContext.ResolvedInto(mov, s.Start, witB, low, high, suppress);
                    witClass = ra && rb ? 3 : ra ? 1 : rb ? 2 : 0;
                    for (int c = 0; c < ThirdContext.ControlOffsetBreves.Length && movSpan > 0; c++)
                    {
                        long ct = movStart + (s.Start - movStart
                                  + ThirdContext.ControlOffsetBreves[c] * NoteValue.Breve) % movSpan;
                        long snapped = ThirdContext.NextSliceStart(slices, ct);
                        if (snapped < 0) continue;
                        ctrlN++;
                        if (ThirdContext.ResolvedInto(mov, snapped, witA, low, high, suppress)) ctrlResA++;
                        if (ThirdContext.ResolvedInto(mov, snapped, witB, low, high, suppress)) ctrlResB++;
                    }
                    nearCad = aticks.Any(t => t >= s.Start - NoteValue.Breve
                                              && t <= s.End + NoteValue.Semiminim);
                }
                acc.IdentCount[ident] = acc.IdentCount.GetValueOrDefault(ident) + 1;
                // The alongside Hindemith reading, taken once from the event's first sounding
                // voicing — the same instant the witness test reads (his commission 2026-09-06).
                var (hRoot, hRank, hStrength) = withHindemith
                    ? Classing.HindemithSounding(s.Pitches) : (-1, -1.0, -1.0);
                evs.Add(new Ev(s.Start, s.Dur, r.RootPc, r.Quality, r.Position,
                    r.FifthPresent, r.Kind, rootPitch, s.Pitches[0], r.Ambiguous, 0,
                    altRoot, witClass, ctrlN, ctrlResA, ctrlResB, nearCad,
                    hRoot, hRank, hStrength));
                gapBefore.Add(pendingGap);
                wSum.Add(0); rootedDur.Add(0); kindDur.Add(new Dictionary<string, long>());
            }
            wSum[^1] += kw * s.Dur;
            rootedDur[^1] += s.Dur;
            kindDur[^1][r.Kind] = kindDur[^1].GetValueOrDefault(r.Kind) + s.Dur;
            pendingGap = false;
        }

        // Settle each event's root authority and the kind that held it longest.
        for (int i = 0; i < evs.Count; i++)
            evs[i] = evs[i] with
            {
                Weight = rootedDur[i] > 0 ? wSum[i] / rootedDur[i] : 0,
                Kind = kindDur[i].OrderByDescending(k => k.Value).First().Key,
            };

        acc.Cadence.AddRange(Segment(mov, evs, gapBefore, aticks, byPause: false, byCadence: true));
        acc.Pause.AddRange(Segment(mov, evs, gapBefore, aticks, byPause: true, byCadence: false));
        var union = Segment(mov, evs, gapBefore, aticks, byPause: true, byCadence: true);
        acc.Union.AddRange(union);
        if (!acc.ByMode.TryGetValue(mov.Mode, out var ml)) acc.ByMode[mov.Mode] = ml = new List<Phrase>();
        ml.AddRange(union);
    }

    // ── the root, read from the sounding voicing ────────────────────────────
    /// <summary>The root as it actually exists in the slice, or null when no root is
    /// present. <paramref name="bassPc"/> is the pitch class of the LOWEST SOUNDING PITCH,
    /// which is what decides root position from inversion.</summary>
    static Reading? ReadRoot(int[] pcs, int bassPc)
    {
        if (pcs.Length < 2) return null;

        if (pcs.Length == 2)
        {
            int lo = pcs[0], hi = pcs[1], d = hi - lo;
            return d switch
            {
                7 => Make(lo, "open", true, false, false, "bare fifth"),
                5 => Make(hi, "open", true, false, false, "bare fourth"),
                4 => Make(lo, "maj", false, false, false, "bare third/sixth"),
                3 => Make(lo, "min", false, false, false, "bare third/sixth"),
                8 => Make(hi, "maj", false, false, false, "bare third/sixth"),
                9 => Make(hi, "min", false, false, false, "bare third/sixth"),
                _ => null,
            };
        }

        var found = new List<(int root, string qual)>();
        foreach (int r in pcs)
            foreach (var (pat, qual) in Triads)
                if (pcs.Contains((r + pat[1]) % 12) && pcs.Contains((r + pat[2]) % 12))
                    found.Add((r, qual));

        if (found.Count > 0)
        {
            var pick = Prefer(found, bassPc);
            string kind = pcs.Length == 3 ? "complete triad" : "triad with added tone";
            return Make(pick.root, pick.qual, true, pcs.Length > 3, found.Count > 1, kind);
        }

        var fifths = new List<(int root, string qual)>();
        foreach (int r in pcs) if (pcs.Contains((r + 7) % 12)) fifths.Add((r, "open"));
        if (fifths.Count > 0)
        {
            var pick = Prefer(fifths, bassPc);
            return Make(pick.root, "open", true, true, fifths.Count > 1, "fifth with added tone");
        }

        var thirds = new List<(int root, string qual)>();
        foreach (int r in pcs)
        {
            if (pcs.Contains((r + 4) % 12)) thirds.Add((r, "maj"));
            if (pcs.Contains((r + 3) % 12)) thirds.Add((r, "min"));
        }
        if (thirds.Count > 0)
        {
            var pick = Prefer(thirds, bassPc);
            return Make(pick.root, pick.qual, false, true, thirds.Count > 1, "third with added tone");
        }

        return null;

        Reading Make(int root, string qual, bool fifth, bool added, bool amb, string kind)
        {
            int rel = ((bassPc - root) % 12 + 12) % 12;
            string pos = rel == 0 ? "root"
                       : rel is 3 or 4 ? "third"
                       : rel is 6 or 7 or 8 ? "fifth"
                       : "other";
            return new Reading(root, qual, pos, fifth, added, amb, kind);
        }
    }

    /// <summary>Among several candidate roots present in one sonority, prefer the reading the
    /// bass supports — a root that IS the bass — and otherwise the lowest pitch class.
    /// Recorded as ambiguous either way.</summary>
    static (int root, string qual) Prefer(List<(int root, string qual)> cands, int bassPc)
    {
        foreach (var c in cands) if (c.root == bassPc) return c;
        return cands.OrderBy(c => c.root).First();
    }

    // ── phrases ─────────────────────────────────────────────────────────────
    static List<Phrase> Segment(Movement mov, List<Ev> evs, List<bool> gapBefore,
        List<long> anchors, bool byPause, bool byCadence)
    {
        var outp = new List<Phrase>();
        var cur = new List<Ev>();
        int ai = 0;

        for (int i = 0; i < evs.Count; i++)
        {
            if (byPause && gapBefore[i] && cur.Count > 0) Flush(false);
            cur.Add(evs[i]);

            bool atCadence = false;
            if (byCadence)
            {
                while (ai < anchors.Count && anchors[ai] < evs[i].Start) ai++;
                if (ai < anchors.Count && anchors[ai] >= evs[i].Start && anchors[ai] < evs[i].End)
                { atCadence = true; ai++; }
            }
            if (atCadence) Flush(true);
        }
        Flush(false);
        return outp;

        void Flush(bool cadence)
        {
            if (cur.Count == 0) return;
            outp.Add(new Phrase
            {
                File = mov.RelPath,
                Mode = mov.Mode,
                FinalPc = mov.FinalPc,
                Start = cur[0].Start,
                End = cur[^1].End,
                Events = new List<Ev>(cur),
                EndsAtCadence = cadence,
            });
            cur.Clear();
        }
    }

    // ── the alongside candidate-root distribution (C81 sixth/seventh amendments) ─
    /// <summary>The measured-rate table, keyed by the departure witness and — the seventh
    /// amendment's admission — by BASS POSITION: group 0 has the third in the bass (the
    /// dyad's lower member; RootTrace position "root"), group 1 the sixth (position
    /// "third"). Every number is measured; the one CONVENTION — how a controlled rate
    /// becomes a weight — is fully determined by the measured inputs and contains no
    /// tunable constant. Stated in §14 of the report and revisable on his word. WSounding
    /// is indexed [group][WitClass] (0 neither, 1 sounding-witness, 2 absent-witness, 3
    /// both); the absent reading's weight is its complement.</summary>
    internal sealed class DistTable
    {
        public double[] RateS = new double[2], CtrlS = new double[2];
        public double[] RateA = new double[2], CtrlA = new double[2];
        public double[] PriorS = new double[2];     // fallback per group
        public double[] AttrS = new double[2], AttrA = new double[2];
        public double[][] WSounding = { new double[4], new double[4] };
        public int[][] ClassCount = { new int[4], new int[4] };
        public int[] Dyads = new int[2];
        public int Blended;
        public static int GroupOf(Ev e) => e.Position == "third" ? 1 : 0;
        /// <summary>The sounding reading's weight for a dyad event: its class's table cell;
        /// a blended dyad (no witness reading) sits at its group's fallback. 1.0 for every
        /// other kind.</summary>
        public double WFor(Ev e) => e.Kind != "bare third/sixth" ? 1.0
            : e.AltRootPc >= 0 ? WSounding[GroupOf(e)][e.WitClass] : PriorS[GroupOf(e)];
    }

    static DistTable ComputeDistribution(List<Ev> allEvents)
    {
        var t = new DistTable();
        var dy = allEvents.Where(e => e.Kind == "bare third/sixth").ToList();
        t.Blended = dy.Count(e => e.AltRootPc < 0);
        for (int g = 0; g < 2; g++)
        {
            var m = dy.Where(e => e.AltRootPc >= 0 && DistTable.GroupOf(e) == g).ToList();
            t.Dyads[g] = m.Count;
            if (m.Count == 0) { for (int c = 0; c < 4; c++) t.WSounding[g][c] = 1; t.PriorS[g] = 1; continue; }
            foreach (var e in m) t.ClassCount[g][e.WitClass]++;
            t.RateS[g] = (double)(t.ClassCount[g][1] + t.ClassCount[g][3]) / m.Count;
            t.RateA[g] = (double)(t.ClassCount[g][2] + t.ClassCount[g][3]) / m.Count;
            double ctrlN = m.Sum(e => (double)e.CtrlN);
            t.CtrlS[g] = ctrlN > 0 ? m.Sum(e => e.CtrlResA) / ctrlN : 0;
            t.CtrlA[g] = ctrlN > 0 ? m.Sum(e => e.CtrlResB) / ctrlN : 0;
            // The fallback pair: the group's two adjacent departure rates, renormalized.
            t.PriorS[g] = t.RateS[g] + t.RateA[g] > 0 ? t.RateS[g] / (t.RateS[g] + t.RateA[g]) : 0.5;
            // Beyond-chance attribution: of the observed departures, the share the displaced
            // control cannot account for.
            t.AttrS[g] = t.RateS[g] > 0 ? Math.Max(0, (t.RateS[g] - t.CtrlS[g]) / t.RateS[g]) : 0;
            t.AttrA[g] = t.RateA[g] > 0 ? Math.Max(0, (t.RateA[g] - t.CtrlA[g]) / t.RateA[g]) : 0;
            // THE CONVENTION: an observed witness is a true residue with probability equal to
            // its attribution; with the remaining probability the observation is chance and
            // the instance falls back to the prior. Both witnesses observed: the attributions
            // compete, renormalized.
            t.WSounding[g][0] = t.PriorS[g];
            t.WSounding[g][1] = t.AttrS[g] + (1 - t.AttrS[g]) * t.PriorS[g];
            t.WSounding[g][2] = 1 - (t.AttrA[g] + (1 - t.AttrA[g]) * (1 - t.PriorS[g]));
            t.WSounding[g][3] = t.AttrS[g] + t.AttrA[g] > 0
                ? t.AttrS[g] / (t.AttrS[g] + t.AttrA[g]) : t.PriorS[g];
        }
        return t;
    }

    /// <summary>The seventh amendment's per-event root authority: each bare third/sixth
    /// event's weight becomes its own sounding-reading weight from the table. Skipped when
    /// `third=` was supplied on the command line — the knob is the manual override that
    /// replaces the per-event values. The third-with-added-tone kind keeps its table
    /// weight (0 by default): no distribution is measured for it. Cadence and Pause hold
    /// their own Ev instances, so all three phrase sets are rewritten; ByMode shares
    /// Union's Phrase objects and follows it.</summary>
    internal static void Reweight(Acc acc, DistTable t)
    {
        foreach (var set in new[] { acc.Union, acc.Cadence, acc.Pause })
            foreach (var p in set)
                for (int i = 0; i < p.Events.Count; i++)
                    if (p.Events[i].Kind == "bare third/sixth")
                        p.Events[i] = p.Events[i] with { Weight = t.WFor(p.Events[i]) };
    }

    static readonly string[] WitClassName = { "neither", "sounding-witness", "absent-witness", "both" };

    /// <summary>An event's candidate roots with their weights: the two-entry list for a
    /// distribution-carrying bare dyad, the degenerate one-entry list for everything else.</summary>
    static IEnumerable<(int Pc, double W)> Cands(Ev e, DistTable t)
    {
        if (!e.CarriesDistribution) { yield return (e.RootPc, 1.0); yield break; }
        double w = t.WFor(e);
        yield return (e.RootPc, w);
        yield return (e.AltRootPc, 1.0 - w);
    }

    internal static int Fold(int d) { d = ((d % 12) + 12) % 12; return d > 6 ? d - 12 : d; }

    static string MotionName(int f) => f switch
    {
        0 => "same root",
        1 => "up m2", -1 => "down m2",
        2 => "up M2", -2 => "down M2",
        3 => "up m3", -3 => "down m3",
        4 => "up M3", -4 => "down M3",
        5 => "up P4", -5 => "down P4",
        6 => "tritone",
        _ => f.ToString(),
    };

    /// <summary>The three families of root relation the probe distinguishes: a step, a
    /// fourth-or-fifth relation, and a third-or-sixth relation.</summary>
    internal static string Family(int f) => f switch
    {
        0 => "same root",
        1 or -1 or 2 or -2 => "step",
        3 or -3 or 4 or -4 => "third",
        5 or -5 => "fourth/fifth",
        _ => "tritone",
    };

    internal static List<Step> StepsOf(List<Phrase> phrases)
    {
        var steps = new List<Step>();
        foreach (var p in phrases)
            for (int i = 1; i < p.Events.Count; i++)
            {
                var a = p.Events[i - 1]; var b = p.Events[i];
                double rel = p.Dur > 0 ? (b.Start - p.Start) / (double)p.Dur : 0;
                steps.Add(new Step(Fold(b.RootPc - a.RootPc), b.RootPitch - a.RootPitch,
                    b.BassPitch - a.BassPitch, a.Position, b.Position, a.Config, b.Config,
                    Math.Min(2, (int)(rel * 3)), p.Events.Count - 1 - i,
                    a.Weight * b.Weight, a.Kind, b.Kind));
            }
        return steps;
    }

    // ── the report ──────────────────────────────────────────────────────────
    static string BuildReport(int movCount, Acc red, Acc raw, Dictionary<string, int> removedByKind,
        DistTable dist, bool thirdOverridden)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);
        string Pct(double num, double den) => den > 0 ? $"{100.0 * num / den:0.0}%" : "—";

        var union = red.Union;
        var steps = StepsOf(union);
        var allEvents = union.SelectMany(p => p.Events).ToList();

        // Weighted sums. Root authority (C82 first amendment's shape, his 08-19 grading as
        // the default) applies ONLY to testimony about the root (C81 fourth amendment):
        // motion shares are shares of WEIGHT, configuration shares are shares of EVENTS.
        // The raw count is printed beside a weighted share wherever the sample size matters.
        double WS(IEnumerable<Step> g) => g.Sum(s => s.Weight);
        double WE(IEnumerable<Ev> g) => g.Sum(e => e.Weight);
        double stepW = WS(steps);
        // The ORIGINAL 2026-08-19 grading (the dyad at 0), kept as the `graded` baseline in
        // the §0 and §6 three-grading exhibits after the seventh amendment's per-event
        // reweight. Exact: a dyad-settled event's slices are all dyad or third-with-added
        // kinds, both 0 under that grading, and no other kind was reweighted.
        double W0E(IEnumerable<Ev> g) => g.Sum(e => e.Kind == "bare third/sixth" ? 0 : e.Weight);
        double W0S(IEnumerable<Step> g) => g.Sum(s =>
            s.FromKind == "bare third/sixth" || s.ToKind == "bare third/sixth" ? 0 : s.Weight);

        L("# Root trace: the sounding root followed across the phrase");
        L();
        L("Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run root-trace`; " +
          "the command was `phrase-root` until the C81 fifth amendment, 2026-09-03). Rulings " +
          "C80 (a sonority's identity is its root together with its interval " +
          "configuration — major against minor, the distinctions of the fifth, and root " +
          "position), C81 (the Hindemith root is rejected for this corpus; the root is to be " +
          "found where it actually exists in the score and traced across the phrase) and C82 " +
          "(time-limited, properly resolved dissonances are incidental and removed). Root " +
          "authority weights root testimony only; configuration shares count events (C81 " +
          "fourth amendment). Measure " +
          "only; nothing is wired into the engine and no flux object is chosen here.");
        L();
        L("**How the root is found.** Every reading comes from the sounding voicing. A root is " +
          "only ever a pitch class that is actually sounding; its position is read from the real " +
          "lowest sounding pitch, so root position, third in the bass and fifth in the bass are " +
          "three identities and not one; and the root's own lowest sounding pitch is carried, so " +
          "its motion can be reported registrally as well as by pitch class. Nothing is completed " +
          "or implied — a sonority with no root present is rootless.");
        L();
        L("**What an event is.** Contiguous slices sharing one identity (root, quality, position, " +
          "fifth present or absent) are one event. A rootless slice shorter than a semiminim is " +
          "absorbed into the event it interrupts; a longer one ends the event.");
        L();
        L("**The reduction (C82).** Ornament tones are removed whole from the sonority before " +
          $"anything is measured: {red.RemovedNotes:N0} notes — " +
          string.Join(", ", removedByKind.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value:N0}")) +
          ". Suspensions are not removed; see the Limitations. §2 states what the reduction changed. " +
          $"Kept (C82 fourth amendment): {red.KeptFrameNotes:N0} tones the grammar marked only because " +
          "they clash with another ornament — tested against the unmarked tones alone, they clash with none.");
        L();

        // 0. root authority
        L("## 0. Root authority — the weights the root-testimony shares are computed under");
        L();
        L("His grading of 2026-08-19: root authority differs by construction, so a complete " +
          "triad's root is a solid fact while a bare third's is an inference and a bare " +
          "fourth's root is what the theory names rather than what the score asserts. Until " +
          "2026-09-02 this probe weighted them all alike. Each reading kind now carries a " +
          "weight; an event's weight is the duration-weighted mean of its slices' weights, and " +
          "a step's weight is the PRODUCT of its two events' — a motion is no stronger than the " +
          "weaker end it is read from. The defaults reproduce his grading exactly (strongly " +
          "rooted constructions 1, the rest 0); every value is a command-line knob.");
        L();
        L(thirdOverridden
          ? "**The bare third/sixth is running under a `third=` MANUAL OVERRIDE** (C81 seventh " +
            "amendment): the per-event table weights are replaced by the command-line value " +
            "shown in the table below."
          : "**The bare third/sixth takes a PER-EVENT weight, not the table's 0** (C81 seventh " +
            "amendment): each dyad event's root authority is its own sounding-reading weight " +
            "from §14's measured-rate table — its witness class's cell in its bass-position " +
            "group, the group's fallback when neither witness was observed. The 0 in the " +
            "table below is only what the `third=` knob would restore as a manual override. " +
            "The third-with-added-tone kind keeps its 0: no distribution is measured for it.");
        L();
        L("**The weight's scope (C81 fourth amendment, 2026-09-03).** The weight multiplies " +
          "ONLY testimony about the root: the motion tables (§§5, 6, 8, the second table of " +
          "§9), the identity sequences (§11) and the closes-on-the-final (§§12–13). The " +
          "configuration columns — quality, bass position, fifth present or absent — are read " +
          "directly from the score and are certain whatever the root's certainty, so their " +
          "shares (§9's first table, the position shares of §§12–13) are shares of EVENTS, " +
          "unweighted. Before this split the fifth-absent column read 0.0% at every position, " +
          "because the fifth-absent kinds are exactly the two graded 0.");
        L();
        L("| reading kind | weight | events | share of event weight |");
        L("|---|---|---|---|");
        double evW = WE(allEvents);
        foreach (var kv in RootWeight.OrderByDescending(k => k.Value).ThenBy(k => k.Key))
        {
            var g = allEvents.Where(e => e.Kind == kv.Key).ToList();
            L($"| {kv.Key} | {kv.Value:0.###} | {g.Count:N0} | {Pct(WE(g), evW)} |");
        }
        L($"| — all events — | | {allEvents.Count:N0} | {evW:N0} of {allEvents.Count:N0} raw |");
        L();
        L("**What the grading changed.** The same four headline numbers under three gradings: " +
          "all readings equal (the pre-repair reading), the ORIGINAL 2026-08-19 grading (the " +
          "dyad at 0, kept here as the baseline), and complete triads only. The whole table " +
          "is an exhibit: the report's own position shares are the unweighted event shares " +
          "(C81 fourth amendment), and its operative motion shares from §5 onward use the " +
          "per-event dyad authority (seventh amendment), which none of the three columns " +
          "shows.");
        L();
        var rootPos = allEvents.Where(e => e.Position == "root").ToList();
        var closes2 = union.Where(p => p.Events.Count > 0).Select(p => p.Events[^1]).ToList();
        var triEv = allEvents.Where(e => e.Kind == "complete triad").ToList();
        var closeTri = closes2.Where(e => e.Kind == "complete triad").ToList();
        var upM2 = steps.Where(s => s.Fold == 2 && s.FromPos == "root" && s.ToPos == "root").ToList();
        var upP4 = steps.Where(s => s.Fold == 5 && s.FromPos == "root" && s.ToPos == "root").ToList();
        var upM2T = upM2.Where(s => s.FromKind == "complete triad" && s.ToKind == "complete triad").ToList();
        var upP4T = upP4.Where(s => s.FromKind == "complete triad" && s.ToKind == "complete triad").ToList();
        L("| headline | all equal | graded | complete triads only |");
        L("|---|---|---|---|");
        L($"| events in root position | {Pct(rootPos.Count, allEvents.Count)} | {Pct(W0E(rootPos), W0E(allEvents))} | {Pct(triEv.Count(e => e.Position == "root"), triEv.Count)} |");
        L($"| phrase closes in root position | {Pct(closes2.Count(e => e.Position == "root"), closes2.Count)} | {Pct(W0E(closes2.Where(e => e.Position == "root")), W0E(closes2))} | {Pct(closeTri.Count(e => e.Position == "root"), closeTri.Count)} |");
        L($"| root up M2: the sounding root rises | {Pct(upM2.Count(s => s.Reg > 0), upM2.Count)} | {Pct(W0S(upM2.Where(s => s.Reg > 0)), W0S(upM2))} | {Pct(upM2T.Count(s => s.Reg > 0), upM2T.Count)} |");
        L($"| root up P4: the sounding root rises | {Pct(upP4.Count(s => s.Reg > 0), upP4.Count)} | {Pct(W0S(upP4.Where(s => s.Reg > 0)), W0S(upP4))} | {Pct(upP4T.Count(s => s.Reg > 0), upP4T.Count)} |");
        L();

        // 1. does a root exist
        L("## 1. Where a root exists at all");
        L();
        L($"- Movements: {movCount:N0}. Sounding time measured: {red.Sounding / (double)NoteValue.Breve:N0} breves.");
        L($"- Ambiguous readings (more than one root present in the sonority): {Pct(red.AmbiguousTicks, red.Sounding)} of sounding time.");
        L();
        L("| reading | share of sounding time | the same, unreduced |");
        L("|---|---|---|");
        foreach (var kv in red.KindTicks.OrderByDescending(k => k.Value))
            L($"| {kv.Key} | {Pct(kv.Value, red.Sounding)} | {Pct(raw.KindTicks.GetValueOrDefault(kv.Key), raw.Sounding)} |");
        L();

        // 2. what the reduction changed
        L("## 2. What removing the incidental dissonance changed");
        L();
        L("The same corpus read twice: with the ornament tones removed (C82) and without. " +
          "Everything else in this report is the reduced reading.");
        L();
        var rawSteps = StepsOf(raw.Union);
        var redMulti = union.Where(p => p.Events.Count >= 2).ToList();
        var rawMulti = raw.Union.Where(p => p.Events.Count >= 2).ToList();
        L("| measure | reduced | unreduced |");
        L("|---|---|---|");
        L($"| rooted events | {union.Sum(p => p.Events.Count):N0} | {raw.Union.Sum(p => p.Events.Count):N0} |");
        L($"| phrases (union) | {union.Count:N0} | {raw.Union.Count:N0} |");
        L($"| mean events per phrase | {union.Average(p => (double)p.Events.Count):0.00} | {raw.Union.Average(p => (double)p.Events.Count):0.00} |");
        L($"| rootless share of time | {Pct(red.KindTicks.GetValueOrDefault("rootless"), red.Sounding)} | {Pct(raw.KindTicks.GetValueOrDefault("rootless"), raw.Sounding)} |");
        L($"| complete triad share of time | {Pct(red.KindTicks.GetValueOrDefault("complete triad"), red.Sounding)} | {Pct(raw.KindTicks.GetValueOrDefault("complete triad"), raw.Sounding)} |");
        L($"| triad with added tone | {Pct(red.KindTicks.GetValueOrDefault("triad with added tone"), red.Sounding)} | {Pct(raw.KindTicks.GetValueOrDefault("triad with added tone"), raw.Sounding)} |");
        L($"| root-position share of events | {Pct(union.SelectMany(p => p.Events).Count(e => e.Position == "root"), union.Sum(p => p.Events.Count))} | {Pct(raw.Union.SelectMany(p => p.Events).Count(e => e.Position == "root"), raw.Union.Sum(p => p.Events.Count))} |");
        L($"| closes in root position | {Pct(union.Count(p => p.Events.Count > 0 && p.Events[^1].Position == "root"), union.Count)} | {Pct(raw.Union.Count(p => p.Events.Count > 0 && p.Events[^1].Position == "root"), raw.Union.Count)} |");
        L($"| same-root steps | {Pct(steps.Count(s => s.Fold == 0), steps.Count)} | {Pct(rawSteps.Count(s => s.Fold == 0), rawSteps.Count)} |");
        L($"| fourth/fifth steps | {Pct(steps.Count(s => Family(s.Fold) == "fourth/fifth"), steps.Count)} | {Pct(rawSteps.Count(s => Family(s.Fold) == "fourth/fifth"), rawSteps.Count)} |");
        L($"| step-relation steps | {Pct(steps.Count(s => Family(s.Fold) == "step"), steps.Count)} | {Pct(rawSteps.Count(s => Family(s.Fold) == "step"), rawSteps.Count)} |");
        L($"| last root = first root | {Pct(redMulti.Count(p => p.Events[^1].RootPc == p.Events[0].RootPc), redMulti.Count)} | {Pct(rawMulti.Count(p => p.Events[^1].RootPc == p.Events[0].RootPc), rawMulti.Count)} |");
        L();

        // 3. score root against the Hindemith root
        L("## 3. Does the score root agree with the Hindemith root?");
        L();
        L($"- Both readings give a root: {Pct(red.BothRooted, red.Sounding)} of sounding time; of that, they name the SAME root {Pct(red.SameRoot, red.BothRooted)} of the time.");
        L($"- Hindemith gives a root where the score reading finds none: {Pct(red.HindemithOnly, red.Sounding)}.");
        L($"- The score reading gives a root where Hindemith's strong-root grading refuses one: {Pct(red.ScoreOnly, red.Sounding)}.");
        L();

        // 4. identity census
        L("## 4. Sonority identity — quality by position by fifth (C80)");
        L();
        L("| quality | position | fifth | share of rooted time | events |");
        L("|---|---|---|---|---|");
        long identTotal = red.IdentTicks.Values.Sum();
        foreach (var kv in red.IdentTicks.OrderByDescending(k => k.Value).Take(20))
        {
            var f = kv.Key.Split('|');
            L($"| {f[0]} | {f[1]} | {(f[2] == "5" ? "present" : "absent")} | {Pct(kv.Value, identTotal)} | {red.IdentCount.GetValueOrDefault(kv.Key):N0} |");
        }
        L();

        // 5. root motion
        L("## 5. Root motion between successive events, inside a phrase");
        L();
        L("Only steps between two events of the SAME phrase are counted. Two readings of each " +
          "step: the pitch-class relation, and the REGISTRAL motion of the root's own lowest " +
          "sounding pitch — the direction the root actually moved in the score.");
        L();
        L($"Steps measured: {steps.Count:N0} raw, {stepW:N0} by weight after root authority " +
          "is applied. Every share in this table is a share of weight.");
        L();
        L("| motion | share | root rises | root falls | root stays | bass rises | bass falls | raw steps |");
        L("|---|---|---|---|---|---|---|---|");
        foreach (int f in new[] { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6 })
        {
            var g = steps.Where(s => s.Fold == f).ToList();
            if (g.Count == 0) continue;
            double gw = WS(g);
            L($"| {MotionName(f)} | {Pct(gw, stepW)} | {Pct(WS(g.Where(s => s.Reg > 0)), gw)} | " +
              $"{Pct(WS(g.Where(s => s.Reg < 0)), gw)} | {Pct(WS(g.Where(s => s.Reg == 0)), gw)} | " +
              $"{Pct(WS(g.Where(s => s.BassMove > 0)), gw)} | {Pct(WS(g.Where(s => s.BassMove < 0)), gw)} | {g.Count:N0} |");
        }
        L();

        // 6. the 7a probe: is the registral neutrality of the fourth an artifact of inversion?
        L("## 6. Step relations against fourth-and-fifth relations (the 7a question)");
        L();
        L("The finding this deepens: a fourth-or-fifth root relation showed no registral " +
          "direction preference while a step relation did. The test here is whether that is an " +
          "artifact of inversion — a root that is not in the bass is free to lie in any octave — " +
          "so each family is split by whether BOTH sonorities are in root position.");
        L();
        L("| family | raw steps | both in root position | root rises | root falls | root stays | bass follows the root |");
        L("|---|---|---|---|---|---|---|");
        foreach (string fam in new[] { "step", "fourth/fifth", "third", "tritone" })
            foreach (bool bothRoot in new[] { true, false })
            {
                var g = steps.Where(s => Family(s.Fold) == fam
                        && ((s.FromPos == "root" && s.ToPos == "root") == bothRoot)).ToList();
                if (g.Count == 0) continue;
                double gw = WS(g);
                var moved = g.Where(s => s.Reg != 0).ToList();
                L($"| {fam} | {g.Count:N0} | {(bothRoot ? "yes" : "no")} | {Pct(WS(g.Where(s => s.Reg > 0)), gw)} | " +
                  $"{Pct(WS(g.Where(s => s.Reg < 0)), gw)} | {Pct(WS(g.Where(s => s.Reg == 0)), gw)} | " +
                  $"{Pct(WS(moved.Where(s => Math.Sign(s.BassMove) == Math.Sign(s.Reg))), WS(moved))} |");
            }
        L();
        L("Directed detail, root-position pairs only, at three gradings of root authority: " +
          "**all readings equal** (what this probe did before the repair), **graded** (the " +
          "weights in §0, his 2026-08-19 grading by default), and **complete triads only** " +
          "(both sides a complete triad — the strictest reading available).");
        L();
        L("| motion | all equal | graded | complete triads only | raw steps | triad-only steps | mean registral size |");
        L("|---|---|---|---|---|---|---|");
        foreach (int f in new[] { 1, -1, 2, -2, 5, -5 })
        {
            var g = steps.Where(s => s.Fold == f && s.FromPos == "root" && s.ToPos == "root").ToList();
            if (g.Count == 0) continue;
            var triOnly = g.Where(s => s.FromKind == "complete triad" && s.ToKind == "complete triad").ToList();
            var moved = triOnly.Count > 0 ? triOnly.Where(s => s.Reg != 0).ToList() : g.Where(s => s.Reg != 0).ToList();
            L($"| {MotionName(f)} rises | {Pct(g.Count(s => s.Reg > 0), g.Count)} | " +
              $"{Pct(W0S(g.Where(s => s.Reg > 0)), W0S(g))} | " +
              $"{Pct(triOnly.Count(s => s.Reg > 0), triOnly.Count)} | {g.Count:N0} | {triOnly.Count:N0} | " +
              $"{(moved.Count > 0 ? moved.Average(s => Math.Abs(s.Reg)).ToString("0.00") : "—")} |");
        }
        L();

        // 7. configuration transitions — the C80 cross
        L("## 7. Configuration to configuration (the C80 cross)");
        L();
        L("What actually follows what, with quality, position and the fifth held together as one " +
          "identity and the root left out. Rows are the departing configuration, columns the " +
          "arriving one; each cell is a share of the row. Configurations covering at least 2% of " +
          "steps are shown; the rest are pooled as `other`.");
        L();
        var cfgCount = new Dictionary<string, int>();
        foreach (var s in steps) cfgCount[s.FromCfg] = cfgCount.GetValueOrDefault(s.FromCfg) + 1;
        var main = cfgCount.Where(k => k.Value >= steps.Count * 0.02)
            .OrderByDescending(k => k.Value).Select(k => k.Key).ToList();
        string Bucket(string c) => main.Contains(c) ? c : "other";
        var cols = main.Concat(new[] { "other" }).ToList();
        L("| from \\ to | " + string.Join(" | ", cols) + " | row share |");
        L("|---|" + string.Concat(Enumerable.Repeat("---|", cols.Count + 1)));
        foreach (string from in cols)
        {
            var g = steps.Where(s => Bucket(s.FromCfg) == from).ToList();
            if (g.Count == 0) continue;
            L($"| {from} | " + string.Join(" | ", cols.Select(to =>
                Pct(g.Count(s => Bucket(s.ToCfg) == to), g.Count))) + $" | {Pct(g.Count, steps.Count)} |");
        }
        L();

        // 8. root motion crossed with configuration
        L("## 8. Root motion crossed with position (the cross C79 never made)");
        L();
        L("Each root-motion family against what the bass was carrying on either side.");
        L();
        L("| from → to | steps | same root | step | third | fourth/fifth | tritone |");
        L("|---|---|---|---|---|---|---|");
        foreach (string a in new[] { "root", "third", "fifth" })
            foreach (string b in new[] { "root", "third", "fifth" })
            {
                var g = steps.Where(s => s.FromPos == a && s.ToPos == b).ToList();
                if (g.Count < 500) continue;
                double gw = WS(g);
                L($"| {a} → {b} | {g.Count:N0} | " + string.Join(" | ",
                    new[] { "same root", "step", "third", "fourth/fifth", "tritone" }
                        .Select(fam => Pct(WS(g.Where(s => Family(s.Fold) == fam)), gw))) + " |");
            }
        L();

        // 9. the 3a probe: position by distance from the phrase end
        L("## 9. Root position by distance from the end of the phrase (the 3a question)");
        L();
        L("Not thirds but exact distance: the last event of the phrase, the one before it, and so " +
          "on. Phrases of at least six events only, so every column draws on the same phrases. " +
          "Configuration shares are shares of events (C81 fourth amendment), so each cell reads " +
          "directly as a share of phrases.");
        L();
        var longP = union.Where(p => p.Events.Count >= 6).ToList();
        L($"Phrases counted: {longP.Count:N0}.");
        L();
        L("| distance from the end | events | root position | third in bass | fifth in bass | fifth absent | quality maj | quality dim |");
        L("|---|---|---|---|---|---|---|---|");
        void PositionRow(string label, List<Ev> g)
        {
            L($"| {label} | {g.Count:N0} | " +
              $"{Pct(g.Count(e => e.Position == "root"), g.Count)} | {Pct(g.Count(e => e.Position == "third"), g.Count)} | " +
              $"{Pct(g.Count(e => e.Position == "fifth"), g.Count)} | {Pct(g.Count(e => !e.FifthPresent), g.Count)} | " +
              $"{Pct(g.Count(e => e.Quality == "maj"), g.Count)} | {Pct(g.Count(e => e.Quality == "dim"), g.Count)} |");
        }
        for (int d = 0; d <= 5; d++)
            PositionRow(d == 0 ? "last event" : $"{d} before the end",
                longP.Select(p => p.Events[p.Events.Count - 1 - d]).ToList());
        PositionRow("first event", longP.Select(p => p.Events[0]).ToList());
        L();
        L("Root motion INTO each of those events:");
        L();
        L("| distance from the end | same root | step | third | fourth/fifth | tritone |");
        L("|---|---|---|---|---|---|");
        for (int d = 0; d <= 5; d++)
        {
            var g = steps.Where(s => s.FromEnd == d).ToList();
            if (g.Count == 0) continue;
            double gw = WS(g);
            L($"| {(d == 0 ? "into the last event" : $"{d} before the end")} | " + string.Join(" | ",
                new[] { "same root", "step", "third", "fourth/fifth", "tritone" }
                    .Select(fam => Pct(WS(g.Where(s => Family(s.Fold) == fam)), gw))) + " |");
        }
        L();

        // 10. degree
        L("## 10. The root as a degree of the mode");
        L();
        var degThirds = new int[3][];
        for (int t = 0; t < 3; t++) degThirds[t] = new int[12];
        var degClose = new int[12]; var degOpen = new int[12];
        foreach (var p in union)
        {
            foreach (var e in p.Events)
            {
                int deg = ((e.RootPc - p.FinalPc) % 12 + 12) % 12;
                double rel = p.Dur > 0 ? (e.Start - p.Start) / (double)p.Dur : 0;
                degThirds[Math.Min(2, (int)(rel * 3))][deg]++;
            }
            if (p.Events.Count > 0)
            {
                degOpen[((p.Events[0].RootPc - p.FinalPc) % 12 + 12) % 12]++;
                degClose[((p.Events[^1].RootPc - p.FinalPc) % 12 + 12) % 12]++;
            }
        }
        int[] tot = { degThirds[0].Sum(), degThirds[1].Sum(), degThirds[2].Sum() };
        L("| degree above the final | first third | middle third | last third | phrase opening | phrase close |");
        L("|---|---|---|---|---|---|");
        for (int d = 0; d < 12; d++)
        {
            if (degThirds[0][d] + degThirds[1][d] + degThirds[2][d] == 0) continue;
            L($"| {DegreeName[d]} | {Pct(degThirds[0][d], tot[0])} | {Pct(degThirds[1][d], tot[1])} | {Pct(degThirds[2][d], tot[2])} | {Pct(degOpen[d], degOpen.Sum())} | {Pct(degClose[d], degClose.Sum())} |");
        }
        L();

        // 11. full-identity n-grams
        L("## 11. Recurring identity sequences inside the phrase");
        L();
        L("The full C80 identity as one symbol: degree above the final, quality, and what the " +
          "bass carries (r = root, 3 = third, 5 = fifth, o = other; `no5` = the fifth absent). " +
          "Counted only inside a phrase.");
        L();
        var bi = new Dictionary<string, double>();
        var tri = new Dictionary<string, double>();
        foreach (var p in union)
        {
            var ids = p.Events.Select(e => Sym(e, p.FinalPc)).ToList();
            for (int i = 1; i < ids.Count; i++)
            {
                string k = $"{ids[i - 1]} → {ids[i]}";
                bi[k] = bi.GetValueOrDefault(k) + p.Events[i - 1].Weight * p.Events[i].Weight;
            }
            for (int i = 2; i < ids.Count; i++)
            {
                string k = $"{ids[i - 2]} → {ids[i - 1]} → {ids[i]}";
                tri[k] = tri.GetValueOrDefault(k)
                    + p.Events[i - 2].Weight * p.Events[i - 1].Weight * p.Events[i].Weight;
            }
        }
        double biTot = bi.Values.Sum(), triTot = tri.Values.Sum();
        L($"Distinct two-event sequences: {bi.Count:N0} over {biTot:N0} occurrences; " +
          $"three-event: {tri.Count:N0} over {triTot:N0}. The twelve commonest of each:");
        L();
        L("| two-event sequence | share | | three-event sequence | share |");
        L("|---|---|---|---|---|");
        var biTop = bi.OrderByDescending(k => k.Value).Take(12).ToList();
        var triTop = tri.OrderByDescending(k => k.Value).Take(12).ToList();
        for (int i = 0; i < 12; i++)
        {
            string b = i < biTop.Count ? $"{biTop[i].Key} | {Pct(biTop[i].Value, biTot)}" : " | ";
            string t = i < triTop.Count ? $"{triTop[i].Key} | {Pct(triTop[i].Value, triTot)}" : " | ";
            L($"| {b} | | {t} |");
        }
        L();
        L("The commonest sequences ENDING a phrase (the last two events):");
        L();
        var closeBi = new Dictionary<string, double>();
        foreach (var p in union.Where(p => p.Events.Count >= 2))
        {
            string k = $"{Sym(p.Events[^2], p.FinalPc)} → {Sym(p.Events[^1], p.FinalPc)}";
            closeBi[k] = closeBi.GetValueOrDefault(k) + p.Events[^2].Weight * p.Events[^1].Weight;
        }
        double cTot = closeBi.Values.Sum();
        L("| closing pair | share of phrase closes |");
        L("|---|---|");
        foreach (var kv in closeBi.OrderByDescending(k => k.Value).Take(12))
            L($"| {kv.Key} | {Pct(kv.Value, cTot)} |");
        L();

        // 12. recurrence and segmentation
        L("## 12. Recurrence, and which phrase definition holds up");
        L();
        L($"- Phrases with two or more events: {redMulti.Count:N0}.");
        L($"- The last root equals the first root: {Pct(redMulti.Count(p => p.Events[^1].RootPc == p.Events[0].RootPc), redMulti.Count)}.");
        L($"- The opening root is revisited later in the phrase: {Pct(redMulti.Count(p => p.Events.Skip(1).Any(e => e.RootPc == p.Events[0].RootPc)), redMulti.Count)}.");
        L($"- Distinct roots per phrase: mean {redMulti.Average(p => p.Events.Select(e => e.RootPc).Distinct().Count()):0.00}.");
        L($"- The phrase's most-held root occupies, on average, {redMulti.Average(p => p.Events.GroupBy(e => e.RootPc).Max(g => g.Sum(e => (double)e.Dur)) / p.Events.Sum(e => (double)e.Dur)) * 100:0.0}% of its rooted time.");
        L();
        var sets = new[] { red.Cadence, red.Pause, red.Union };
        L("| measure | cadence | pause | union |");
        L("|---|---|---|---|");
        L("| phrases | " + string.Join(" | ", sets.Select(s => $"{s.Count:N0}")) + " |");
        L("| mean length (breves) | " + string.Join(" | ", sets.Select(s => s.Count > 0 ? $"{s.Average(p => p.Breves):0.00}" : "—")) + " |");
        L("| mean events | " + string.Join(" | ", sets.Select(s => s.Count > 0 ? $"{s.Average(p => (double)p.Events.Count):0.00}" : "—")) + " |");
        L("| closes in root position | " + string.Join(" | ", sets.Select(s =>
        {
            var m = s.Where(p => p.Events.Count > 0).Select(p => p.Events[^1]).ToList();
            return Pct(m.Count(e => e.Position == "root"), m.Count);
        })) + " |");
        L("| closes on the final | " + string.Join(" | ", sets.Select(s =>
        {
            var m = s.Where(p => p.Events.Count > 0).ToList();
            return Pct(m.Where(p => p.Events[^1].RootPc == p.FinalPc).Sum(p => p.Events[^1].Weight),
                       m.Sum(p => p.Events[^1].Weight));
        })) + " |");
        L();

        // 13. by mode
        L("## 13. By mode");
        L();
        L("| mode | phrases | mean events | closes in root position | close on the final | root-position share |");
        L("|---|---|---|---|---|---|");
        foreach (var kv in red.ByMode.Where(k => k.Key is not ("unknown" or "unclassified"))
                     .OrderByDescending(k => k.Value.Count))
        {
            var ps = kv.Value.Where(p => p.Events.Count > 0).ToList();
            if (ps.Count == 0) continue;
            var evAll = ps.SelectMany(p => p.Events).ToList();
            var lastEv = ps.Select(p => p.Events[^1]).ToList();
            double lw = WE(lastEv);
            L($"| {kv.Key} | {ps.Count:N0} | {ps.Average(p => (double)p.Events.Count):0.00} | " +
              $"{Pct(lastEv.Count(e => e.Position == "root"), lastEv.Count)} | " +
              $"{Pct(ps.Where(p => p.Events[^1].RootPc == p.FinalPc).Sum(p => p.Events[^1].Weight), lw)} | " +
              $"{Pct(evAll.Count(e => e.Position == "root"), evAll.Count)} |");
        }
        L();

        // 14. the alongside candidate-root distribution
        L("## 14. The alongside candidate-root distribution (C81 amendments 1, 2, 3 and 6)");
        L();
        L("A bare third or sixth carries TWO candidate readings — for `{G, B}`: G, the " +
          "sounding root, and E, the absent root of the E minor reading — in a real mixture " +
          "the departure evidence graded roughly 2:1 (BARE_THIRD_CONTEXT.md §§7–9). By the " +
          "C81 first amendment the dyad carries both as a weighted distribution; by the " +
          "second, that distribution is measured ALONGSIDE the single root field, which " +
          "remains the operative reading everywhere else in this report; by the sixth, the " +
          "weights come from a MEASURED-RATE TABLE keyed by the departure witness; by the " +
          "seventh, BASS POSITION is the table's second key (the sounding-witness lifts " +
          "separate beyond the control and the fallback pair itself splits), the " +
          "distribution STAYS alongside (consuming it moved gross family shares at most one " +
          "point), and each dyad event's root authority is its own sounding-reading weight " +
          "from this table.");
        L();
        L("**The signal.** At the event's start, did a voice holding a reading's predicted " +
          "tone — the sounding reading's fifth, or the absent root — resolve into one of the " +
          "dyad's own two notes? The definition and the four displaced control attacks are " +
          "ThirdContext's own, so this table and that report measure the identical event.");
        L();
        var dyEvents = allEvents.Where(e => e.CarriesDistribution).ToList();
        string[] groupName = { "third in the bass", "sixth in the bass" };
        L($"Distribution-carrying dyad events: {dist.Dyads[0] + dist.Dyads[1]:N0} " +
          $"({dist.Dyads[0]:N0} with the third in the bass, {dist.Dyads[1]:N0} with the " +
          $"sixth; {dist.Blended:N0} further dyad-kind events began on a blended slice, " +
          "carry no witness reading, and sit at their group's fallback).");
        L();
        L("**The measured inputs**, this run's own universe of merged events, per key group:");
        L();
        L("| group | witness | adjacent departure rate | displaced control | lift | beyond-chance attribution |");
        L("|---|---|---|---|---|---|");
        for (int g = 0; g < 2; g++)
        {
            L($"| {groupName[g]} | the sounding reading's fifth | {dist.RateS[g] * 100:0.0}% | " +
              $"{dist.CtrlS[g] * 100:0.0}% | " +
              $"{(dist.CtrlS[g] > 0 ? $"{dist.RateS[g] / dist.CtrlS[g]:0.00}" : "—")} | {dist.AttrS[g] * 100:0.0}% |");
            L($"| {groupName[g]} | the absent root | {dist.RateA[g] * 100:0.0}% | " +
              $"{dist.CtrlA[g] * 100:0.0}% | " +
              $"{(dist.CtrlA[g] > 0 ? $"{dist.RateA[g] / dist.CtrlA[g]:0.00}" : "—")} | {dist.AttrA[g] * 100:0.0}% |");
        }
        L();
        L($"Fallback pairs (each group's two adjacent rates renormalized): " +
          $"third in the bass, sounding {dist.PriorS[0] * 100:0.0}% / absent {(1 - dist.PriorS[0]) * 100:0.0}%; " +
          $"sixth in the bass, sounding {dist.PriorS[1] * 100:0.0}% / absent {(1 - dist.PriorS[1]) * 100:0.0}%.");
        L();
        L("**The convention** (stated in full, revisable on his word; every input above is " +
          "measured and no constant is tunable): an observed witness is taken to be a true " +
          "residue with probability equal to its beyond-chance attribution; with the " +
          "remaining probability the observation is chance and the instance falls back to " +
          "the fallback pair. With both witnesses observed the attributions compete, " +
          "renormalized. No instance carries ground truth, so these weights are conventions " +
          "derived from measured evidence, never measured probabilities of the true reading.");
        L();
        L("**The table itself** (a dyad event's root-authority weight is its own " +
          "`weight, sounding root` cell — the seventh amendment's per-event authority):");
        L();
        L("| group | class | events | share of group | weight, sounding root | weight, absent root |");
        L("|---|---|---|---|---|---|");
        for (int g = 0; g < 2; g++)
            for (int c = 0; c < 4; c++)
                L($"| {groupName[g]} | {WitClassName[c]} | {dist.ClassCount[g][c]:N0} | " +
                  $"{Pct(dist.ClassCount[g][c], dist.Dyads[g])} | " +
                  $"{dist.WSounding[g][c]:0.000} | {1 - dist.WSounding[g][c]:0.000} |");
        L();
        L("**Where the witness-bearing dyads sit in the phrase** (distribution-carrying dyad " +
          "events only; phrases of at least six events, as §9):");
        L();
        L("| distance from the end | dyad events | witness present | sounding-witness | absent-witness |");
        L("|---|---|---|---|---|");
        void DistRow(string label, List<Ev> g)
        {
            var d2 = g.Where(e => e.CarriesDistribution).ToList();
            L($"| {label} | {d2.Count:N0} | {Pct(d2.Count(e => e.WitClass > 0), d2.Count)} | " +
              $"{Pct(d2.Count(e => e.WitClass is 1 or 3), d2.Count)} | " +
              $"{Pct(d2.Count(e => e.WitClass is 2 or 3), d2.Count)} |");
        }
        for (int d = 0; d <= 5; d++)
            DistRow(d == 0 ? "last event" : $"{d} before the end",
                longP.Select(p => p.Events[p.Events.Count - 1 - d]).ToList());
        DistRow("first event", longP.Select(p => p.Events[0]).ToList());
        L();
        L("**The admitted key and the held candidate** (C81 seventh amendment: bass position " +
          "is ADMITTED — the two groups above ARE the key; cadence proximity is HELD BACK — " +
          "it splits only the absent-witness side, lands on a small class, and is entangled " +
          "with bass and phrase position; its case is re-raisable on his word against the " +
          "rows below):");
        L();
        L("| group | dyads | rate, sounding witness | control | lift | rate, absent witness | control | lift |");
        L("|---|---|---|---|---|---|---|---|");
        void KeyRow(string label, List<Ev> g)
        {
            if (g.Count == 0) return;
            double rS = (double)g.Count(e => e.WitClass is 1 or 3) / g.Count;
            double rA = (double)g.Count(e => e.WitClass is 2 or 3) / g.Count;
            double n = g.Sum(e => (double)e.CtrlN);
            double cS = n > 0 ? g.Sum(e => e.CtrlResA) / n : 0;
            double cA = n > 0 ? g.Sum(e => e.CtrlResB) / n : 0;
            L($"| {label} | {g.Count:N0} | {rS * 100:0.0}% | {cS * 100:0.0}% | " +
              $"{(cS > 0 ? $"{rS / cS:0.00}" : "—")} | {rA * 100:0.0}% | {cA * 100:0.0}% | " +
              $"{(cA > 0 ? $"{rA / cA:0.00}" : "—")} |");
        }
        // For a dyad, position "root" = the third's lower member in the bass (the third in
        // the bass, in ThirdContext's terms); position "third" = the upper member in the
        // bass (the sixth in the bass).
        KeyRow("third in the bass", dyEvents.Where(e => e.Position == "root").ToList());
        KeyRow("sixth in the bass", dyEvents.Where(e => e.Position == "third").ToList());
        KeyRow("within a breve of a cadence", dyEvents.Where(e => e.NearCad).ToList());
        KeyRow("elsewhere", dyEvents.Where(e => !e.NearCad).ToList());
        L();
        L("**The trace, consumed against forced.** Every step's root-motion family computed " +
          "twice: from the single forced root (the operative reading), and as a mixture over " +
          "the candidate pairs weighted by the table above. UNWEIGHTED, so the comparison is " +
          "of the READINGS alone, independent of root-authority weighting. The " +
          "`touching a dyad` columns restrict to steps with a distribution-carrying end.");
        L();
        var famNames = new[] { "same root", "step", "third", "fourth/fifth", "tritone" };
        var forcedAll = new Dictionary<string, double>();
        var consAll = new Dictionary<string, double>();
        var forcedDy = new Dictionary<string, double>();
        var consDy = new Dictionary<string, double>();
        int nStepsAll = 0, nStepsDy = 0;
        foreach (var p in union)
            for (int i = 1; i < p.Events.Count; i++)
            {
                var a = p.Events[i - 1]; var b = p.Events[i];
                string ff = Family(Fold(b.RootPc - a.RootPc));
                bool touches = a.CarriesDistribution || b.CarriesDistribution;
                nStepsAll++;
                forcedAll[ff] = forcedAll.GetValueOrDefault(ff) + 1;
                if (touches) { nStepsDy++; forcedDy[ff] = forcedDy.GetValueOrDefault(ff) + 1; }
                foreach (var (pa, wa) in Cands(a, dist))
                    foreach (var (pb, wb) in Cands(b, dist))
                    {
                        string fc = Family(Fold(pb - pa));
                        double w = wa * wb;
                        consAll[fc] = consAll.GetValueOrDefault(fc) + w;
                        if (touches) consDy[fc] = consDy.GetValueOrDefault(fc) + w;
                    }
            }
        L($"Steps: {nStepsAll:N0} in all, {nStepsDy:N0} touching a dyad " +
          $"({Pct(nStepsDy, nStepsAll)}).");
        L();
        L("| family | forced, all | consumed, all | forced, touching a dyad | consumed, touching a dyad |");
        L("|---|---|---|---|---|");
        foreach (string fam in famNames)
            L($"| {fam} | {Pct(forcedAll.GetValueOrDefault(fam), nStepsAll)} | " +
              $"{Pct(consAll.GetValueOrDefault(fam), nStepsAll)} | " +
              $"{Pct(forcedDy.GetValueOrDefault(fam), nStepsDy)} | " +
              $"{Pct(consDy.GetValueOrDefault(fam), nStepsDy)} |");
        L();

        L("## Limitations");
        L("- **Suspensions are not removed by C82's reduction.** A suspended tone is one note " +
          "whose earlier portion is its consonant preparation, so removing the note would delete " +
          "real harmony with the dissonance; the §4 grammar's spec already rules that the " +
          "suspended tone stays in the sonority. The consequence is that the strong-position " +
          "dissonance of the cadence formula is still in every number here while the weak-position " +
          "ornament tissue is not. Reversing that is his call.");
        L("- The root is found from sounding pitch classes only. Spelling is not read, so an " +
          "augmented sonority and its enharmonic reading are one object, and a diminished fifth " +
          "and an augmented fourth are told apart only by which pitch is in the bass.");
        L("- The registral root motion follows the root's LOWEST sounding instance. When the root " +
          "is doubled at the octave and only the upper instance moves, the reported registral " +
          "motion is zero — which is why §6 splits every family by whether both sides are in root " +
          "position.");
        L("- The cadence segmentation uses the detected completed suspension cadences only, so " +
          "phrases ending in an evaded or a plain cadence are not cut there.");
        L("- Ambiguous readings (more than one root present, §1) are resolved toward the bass. " +
          "That is a choice, not a measurement.");
        L("- The identity symbols in §11 carry the root's degree above the final, so a movement " +
          "whose mode does not classify still contributes symbols measured against its final.");
        L("- **Root authority is applied to root testimony only (C81 fourth amendment).** " +
          "The census sections (§§1–4) report what the readings ARE, so weighting them by how " +
          "much they are trusted would be circular; the configuration shares (§9's first " +
          "table, the position shares of §§12–13) are shares of events, because quality, " +
          "position and fifth-presence are read directly from the score and are certain " +
          "whatever the root's certainty; §2's comparison of the reduced and unreduced " +
          "readings is likewise a raw count on both sides.");
        L("- The bare third/sixth's root authority is PER-EVENT (C81 seventh amendment): its " +
          "sounding-reading weight from §14's table, set from measured numbers as the third " +
          "amendment required, unless a `third=` override replaces it. The `graded` columns " +
          "of §0's and §6's three-grading exhibits still show the ORIGINAL 2026-08-19 " +
          "grading with the dyad at 0, kept as the comparison baseline; the report's " +
          "operative weighted shares use the per-event values. Dyad events count fully in " +
          "every configuration share either way.");
        L("- A step's weight is the product of its two events' weights, so one weak end halves " +
          "or zeroes the step. The alternative — the minimum of the two, or the mean — would " +
          "grade differently and is not measured here.");
        L("- **The §14 distribution is alongside, not operative.** Every other number in this " +
          "report still reads the single forced root; nothing consumes the distribution except " +
          "§14's own comparison table. No instance carries ground truth, so the §14 weights " +
          "are conventions derived from measured evidence — the convention is stated there in " +
          "full and is revisable on his word. The departure witness exists for a minority of " +
          "dyads; the rest sit at the fallback pair, so the distribution varies with context " +
          "only where a witness was observed.");
        L("- **§14's universe is merged events, not ThirdContext's maximal slice runs**, and " +
          "the witness test runs at the merged event's start only — a dyad event beginning on " +
          "a blended slice carries no witness reading. The rates here and in " +
          "BARE_THIRD_CONTEXT.md §7 measure the same departure event over slightly different " +
          "universes and need not agree to the decimal.");
        L("- This is one probe among several. Nothing in it settles what harmonic flux is.");
        return sb.ToString();
    }

    /// <summary>The full C80 identity as one printable symbol: degree above the final, quality,
    /// and what the bass carries.</summary>
    static string Sym(Ev e, int finalPc)
    {
        int deg = ((e.RootPc - finalPc) % 12 + 12) % 12;
        char pos = e.Position switch { "root" => 'r', "third" => '3', "fifth" => '5', _ => 'o' };
        return $"{DegreeName[deg]}-{e.Quality}-{pos}{(e.FifthPresent ? "" : "no5")}";
    }

    static void WriteEventCsv(List<Phrase> phrases, DistTable dist)
    {
        using var w = new StreamWriter(Path.Combine(CorpusPaths.ResultsDir, "root_trace_events.csv"));
        w.WriteLine("File,PhraseStart,PhraseBreves,EventIndex,EventCount,Start,DurQuarters," +
                    "RootPc,Degree,Quality,Position,FifthPresent,Kind,RootWeight,RootPitch,BassPitch," +
                    "Ambiguous,MotionClass,MotionRegistral,BassMove,EndsAtCadence," +
                    // the alongside candidate-root distribution (C81 sixth amendment); empty
                    // for every event that carries none
                    "AltRootPc,WitnessClass,WeightSounding");
        int n = 0;
        foreach (var p in phrases)
            for (int i = 0; i < p.Events.Count; i++)
            {
                if (n++ % 16 != 0) continue;
                var e = p.Events[i];
                int mc = i > 0 ? Fold(e.RootPc - p.Events[i - 1].RootPc) : int.MinValue;
                int mr = i > 0 ? e.RootPitch - p.Events[i - 1].RootPitch : int.MinValue;
                int bm = i > 0 ? e.BassPitch - p.Events[i - 1].BassPitch : int.MinValue;
                string alt = e.CarriesDistribution
                    ? $"{e.AltRootPc},{WitClassName[e.WitClass]},{dist.WFor(e):0.###}"
                    : ",,";
                w.WriteLine($"\"{p.File}\",{p.Start},{p.Breves:0.000},{i},{p.Events.Count}," +
                            $"{e.Start},{e.Dur / (double)NoteValue.Tpq:0.000},{e.RootPc}," +
                            $"{((e.RootPc - p.FinalPc) % 12 + 12) % 12},{e.Quality},{e.Position}," +
                            $"{e.FifthPresent},{e.Kind},{e.Weight:0.###},{e.RootPitch},{e.BassPitch},{e.Ambiguous}," +
                            $"{(mc == int.MinValue ? "" : mc.ToString())}," +
                            $"{(mr == int.MinValue ? "" : mr.ToString())}," +
                            $"{(bm == int.MinValue ? "" : bm.ToString())},{p.EndsAtCadence},{alt}");
            }
    }

    static void WritePhraseCsv(List<Phrase> phrases)
    {
        using var w = new StreamWriter(Path.Combine(CorpusPaths.ResultsDir, "root_trace_phrases.csv"));
        w.WriteLine("File,Mode,FinalPc,Start,Breves,Events,DistinctRoots,FirstRootDegree," +
                    "LastRootDegree,ReturnsToFirst,OpenPosition,ClosePosition,CloseQuality," +
                    "CloseFifthPresent,EndsAtCadence,IdentitySequence");
        foreach (var p in phrases)
        {
            if (p.Events.Count == 0) continue;
            var seq = string.Join(" ", p.Events.Select(e => Sym(e, p.FinalPc)));
            w.WriteLine($"\"{p.File}\",{p.Mode},{p.FinalPc},{p.Start},{p.Breves:0.000}," +
                        $"{p.Events.Count},{p.Events.Select(e => e.RootPc).Distinct().Count()}," +
                        $"{((p.Events[0].RootPc - p.FinalPc) % 12 + 12) % 12}," +
                        $"{((p.Events[^1].RootPc - p.FinalPc) % 12 + 12) % 12}," +
                        $"{p.Events[^1].RootPc == p.Events[0].RootPc},{p.Events[0].Position}," +
                        $"{p.Events[^1].Position},{p.Events[^1].Quality}," +
                        $"{p.Events[^1].FifthPresent},{p.EndsAtCadence},\"{seq}\"");
        }
    }

    static Dictionary<string, List<long>> LoadAnchorTicks()
    {
        var map = new Dictionary<string, List<long>>();
        string path = Path.Combine(CorpusPaths.ResultsDir, "cadences.csv");
        var lines = File.ReadAllLines(path);
        var head = SplitCsv(lines[0].TrimStart('﻿'));
        int iFile = Array.IndexOf(head, "File"), iTick = Array.IndexOf(head, "Tick");
        int iSusp = Array.IndexOf(head, "Susp"), iEvaded = Array.IndexOf(head, "Evaded");
        for (int i = 1; i < lines.Length; i++)
        {
            if (lines[i].Length == 0) continue;
            var f = SplitCsv(lines[i]);
            if (f[iSusp] == "None" || f[iEvaded] == "True") continue;
            if (!map.TryGetValue(f[iFile], out var l)) map[f[iFile]] = l = new List<long>();
            l.Add(long.Parse(f[iTick]));
        }
        foreach (var l in map.Values) l.Sort();
        return map;
    }

    static string[] SplitCsv(string line)
    {
        var outp = new List<string>(); bool q = false; var sb = new StringBuilder();
        foreach (char c in line)
        {
            if (c == '"') q = !q;
            else if (c == ',' && !q) { outp.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        outp.Add(sb.ToString());
        return outp.ToArray();
    }
}
