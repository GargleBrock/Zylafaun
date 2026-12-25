using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PalestrinaAnalysis;
using System.Text;
using Zylafaun.Services.Analysis.Harmony;

namespace SonoritySequence;

// ─────────────────────────────────────────────────────────────────────────────
// HARMONIC COGENCY — round one (his commission 2026-09-06).
//
// The question: what gives Palestrina's harmonic successions their felt cogency
// — the sense of being moved along, and of revelation? This battery measures
// the round-one candidate carriers on the settled C81/C82 root layer
// (RootTrace.Analyze), nothing wired into the engine:
//
//   1b. OBLIGATION CHAINING. A suspension or appoggiatura is a sounding
//       obligation: the following event is partly forced before it sounds. A
//       link between adjacent root events is OBLIGED when such a dissonance
//       sounds before the later event and its resolution onset lands inside
//       it. Chains = consecutive obliged links, read against the analytic
//       geometric expectation from each movement's own link rate.
//   1e. REVELATION. Not narrowing expectation but its two-sided form: an event
//       improbable in PROSPECT (given only what precedes) yet coherent in
//       RETROSPECT (given both sides) is the reductive skeleton of "unforeseen,
//       then heard as belonging". R = prospect surprisal − retrospect surprisal,
//       in bits, per event.
//   1f/2f. TWO EXPECTATION SOURCES: the corpus schema (per-mode trigram over
//       root degrees, target-weighted by C81 root authority) and the intra-opus
//       model (a bigram built causally from the piece so far — the expectation
//       the piece itself installs; entrainment in the literal sense).
//   ROOT STRENGTH (his addition, same commission: "a modally important
//       parameter"). The Hindemith reading — which tone is felt as the root and
//       how strongly — measured ALONGSIDE the operative score-read root, from
//       the sounding voicing: the Hindemith root pc, the rank of the interval
//       it was read from (lower = stronger), and the analyzer's numeric root
//       strength. C81's rejection of the Hindemith root as the OPERATIVE root
//       stands untouched.
//
// The round NOMINATES ITS OWN passages (his word): the top revelation moments
// and the most ordinary stretches, printed with enough context to find and
// read them in the source, for his verdicts. Corpus averages cannot say which
// candidate IS the cogency; his reading of the nominations can.
//
// Every criterion below was fixed before the run. Deterministic throughout —
// no random draw anywhere.
// ─────────────────────────────────────────────────────────────────────────────
static class HarmonicCogency
{
    // ── knobs (every one his to move) ────────────────────────────────────────
    const double Smoothing = 0.5;         // add-λ per candidate degree (12 candidates)
    const int IntraMinPairs = 20;         // bigram pairs heard before intra-opus scoring
    const int NominationCount = 40;       // top revelation moments printed
    const int NominationPerMovementCap = 2;
    const int OrdinaryWindowEvents = 8;   // window length of the most-ordinary exhibit

    // ── FIT, the shown form of the three expectation scores (C91 ninth amendment) ──
    // His word 2026-10-31: "The better it fits the ear's anticipation, the higher the
    // prospect value." Surprisal (SF, SR, SIntra) runs the other way, so what the user
    // SEES — the flow plot's curves, its value column and the per-note annotation lines
    // — is fit: the bits by which the harmony beats a blind guess among the 12 possible
    // root degrees, log2(12) minus the surprisal. 0 = no better than chance (an unseen
    // context reads uniform, so it scores exactly 0); below 0 = rarer than chance. The
    // battery, its report and CSVs, and the service's event fields keep surprisal, the
    // research record and the verify gate's terms. Revelation needs no conversion:
    // SF - SR is the same number as fit-in-hindsight minus fit-in-prospect.
    internal static readonly double ChanceBits = Math.Log2(12);

    /// <summary>The fit of a surprisal, in bits over chance; NaN stays NaN.</summary>
    internal static double FitBits(double surprisal)
        => double.IsNaN(surprisal) ? double.NaN : ChanceBits - surprisal;
    const int OrdinaryCount = 10;
    const int ChainExhibitCount = 10;
    const int ContourFollowing = 3;       // events of the discharge contour

    internal sealed class Row
    {
        public required RootTrace.Ev E;
        public required RootTrace.Phrase P;
        public int Deg;                   // (root pc − final pc) mod 12
        public int Stretch;               // tick-contiguous run ordinal within the movement
        public int IdxInStretch;
        public int EventsToClose;         // 0 = its phrase's last event
        public bool CadClose;             // its phrase ends at a suspension cadence
        public int Decile;                // movement time decile 0..9
        public int Measure; public double Beat;
        // D593: a dissonant capture is marked only where its dissonance is released in the
        // very next event; the release is marked on that next event.
        public bool DissonanceRelease, DissonantCapture;
        public string DissonanceReleaseKind = "";     // kind of the dissonance released in this event
        public double SF = double.NaN, SR = double.NaN, R = double.NaN,
                      SIntra = double.NaN, Contour = double.NaN;
    }

    sealed record Chain(string File, string Mode, Row FirstA, Row LastB, int Links);

    /// <summary>Everything one battery pass computes, so the report writer and the
    /// listening-exhibit writer (mode harmonic-cogency-excerpts) work from the
    /// identical deterministic result.</summary>
    sealed class Computed
    {
        public required RootTrace.Analysis An;
        public required Dictionary<string, Movement> MovByFile;
        public required Dictionary<string, List<Row>> MovRows;
        public required List<Row> All, Scored;
        public required List<Chain> Chains;
        public long OblSusp, OblApp, IntraEvent, CarriedFarther, Unlocated, NoResolution,
                    LinkSusp, LinkApp;
    }

    public static void Run(string[] args)
    {
        var c = Compute(CorpusPaths.ResolveCorpusRoot(args));
        WriteReport(c.An, c.MovByFile, c.MovRows, c.All, c.Scored, c.Chains,
            c.OblSusp, c.OblApp, c.IntraEvent, c.CarriedFarther, c.Unlocated, c.NoResolution,
            c.LinkSusp, c.LinkApp);
        WriteCsvs(c.MovRows, c.Chains);
        CorpusPaths.PrintReportReminder();
    }

    static Computed Compute(string corpusRoot)
    {
        var an = RootTrace.Analyze(corpusRoot);
        var movByFile = an.Loaded.ToDictionary(m => m.RelPath);
        var phrasesByFile = an.Reduced.Union.GroupBy(p => p.File)
            .ToDictionary(g => g.Key, g => g.ToList());

        // ── assemble per-movement rows ──────────────────────────────────────
        var movRows = new Dictionary<string, List<Row>>();
        foreach (var (file, phrases) in phrasesByFile)
        {
            var rows = BuildRows(movByFile[file], phrases);
            if (rows.Count > 0) movRows[file] = rows;
        }

        // ── obligations: suspensions and appoggiaturas, classified ──────────
        var tallies = new DissonanceTallies();
        foreach (var (file, rows) in movRows)
            MarkDissonanceCaptures(movByFile[file], rows, tallies);
        long oblSusp = tallies.Susp, oblApp = tallies.App, intraEvent = tallies.IntraEvent,
             carriedFarther = tallies.CarriedFarther, unlocated = tallies.Unlocated,
             noResolution = tallies.NoResolution, linkSusp = tallies.LinkSusp,
             linkApp = tallies.LinkApp;

        // ── the corpus-schema model: per-mode trigram over degrees, target-
        //    weighted by C81 root authority ─────────────────────────────────
        var model = TrigramModel.Build(movRows.Values);

        // ── scoring: prospect, retrospect, revelation, intra-opus ───────────
        foreach (var rows in movRows.Values)
            ScoreRows(rows, model);

        var allRows = movRows.Values.SelectMany(r => r).ToList();
        var scoredRows = allRows.Where(r => !double.IsNaN(r.R)).ToList();
        Console.WriteLine($"{allRows.Count:N0} events, {scoredRows.Count:N0} with a revelation score");

        // ── chains ──────────────────────────────────────────────────────────
        var chains = new List<Chain>();
        foreach (var (file, rows) in movRows)
        {
            int runStart = -1;
            for (int i = 0; i <= rows.Count; i++)
            {
                bool inRun = i < rows.Count && rows[i].DissonanceRelease
                    && (runStart < 0 || rows[i].Stretch == rows[runStart].Stretch);
                if (inRun) { if (runStart < 0) runStart = i; continue; }
                if (runStart >= 0)
                {
                    chains.Add(new Chain(file, rows[runStart].P.Mode,
                        rows[runStart - 1], rows[i - 1], i - runStart));
                    runStart = -1;
                }
                if (i < rows.Count && rows[i].DissonanceRelease) runStart = i;
            }
        }

        return new Computed
        {
            An = an, MovByFile = movByFile, MovRows = movRows, All = allRows,
            Scored = scoredRows, Chains = chains,
            OblSusp = oblSusp, OblApp = oblApp, IntraEvent = intraEvent,
            CarriedFarther = carriedFarther, Unlocated = unlocated,
            NoResolution = noResolution, LinkSusp = linkSusp, LinkApp = linkApp,
        };
    }

    // ── the shared measurement pieces (C91) ─────────────────────────────────
    // Everything below this banner down to the report writer is the ONE implementation
    // the corpus battery above and the in-app measuring service
    // (Services\Analysis\Cogency\HarmonicCogencyService) both run, so their numbers
    // cannot drift. Behavior is the battery's own, unchanged — the identity gate is the
    // byte-identical rerun of HARMONIC_COGENCY.md.

    internal sealed class DissonanceTallies
    {
        public long Susp, App, IntraEvent, CarriedFarther, Unlocated, NoResolution,
                    LinkSusp, LinkApp;
    }

    /// <summary>One movement's rows from its traced phrases: degree over the final, the
    /// tick-contiguous stretch bookkeeping, events-to-close, and the movement time decile.
    /// Empty when the movement traced no events.</summary>
    internal static List<Row> BuildRows(Movement mov, List<RootTrace.Phrase> phrases)
    {
        var rows = new List<Row>();
        int stretch = -1, idx = 0;
        Row? prev = null;
        foreach (var p in phrases)
            for (int i = 0; i < p.Events.Count; i++)
            {
                var e = p.Events[i];
                bool contiguous = prev != null && prev.E.End == e.Start;
                if (!contiguous) { stretch++; idx = 0; } else idx++;
                var (m, b) = mov.Locate(e.Start);
                rows.Add(prev = new Row
                {
                    E = e, P = p,
                    Deg = ((e.RootPc - p.FinalPc) % 12 + 12) % 12,
                    Stretch = stretch, IdxInStretch = idx,
                    EventsToClose = p.Events.Count - 1 - i,
                    CadClose = p.EndsAtCadence,
                    Measure = m, Beat = b,
                });
            }
        if (rows.Count == 0) return rows;
        long t0 = rows[0].E.Start, span = Math.Max(1, rows[^1].E.End - t0);
        foreach (var r in rows)
            r.Decile = Math.Min(9, (int)(10L * (r.E.Start - t0) / span));
        return rows;
    }

    /// <summary>Marks the dissonant captures and dissonance releases (D593: suspensions and
    /// appoggiaturas released in the very next event, between
    /// adjacent same-stretch events) on one movement's rows; <paramref name="t"/> gathers
    /// the census counts when a caller wants them (the battery report does; the service
    /// passes its own for provenance).</summary>
    internal static void MarkDissonanceCaptures(Movement mov, List<Row> rows, DissonanceTallies t)
    {
        foreach (var de in DissonanceAnalyzer.Analyze(mov))
        {
            if (de.Kind is not ("suspension" or "appoggiatura")) continue;
            if (de.Kind == "suspension") t.Susp++; else t.App++;
            var notes = de.VoiceIndex >= 0 ? mov.Voices[de.VoiceIndex].Notes : null;
            if (notes == null || de.NoteIndex < 0 || de.NoteIndex + 1 >= notes.Count)
            { t.NoResolution++; continue; }
            long tr = notes[de.NoteIndex + 1].OnTick;
            int iTd = LocateRow(rows, de.Tick), iTr = LocateRow(rows, tr);
            if (iTr < 0 || iTd < 0) { t.Unlocated++; continue; }
            if (iTd == iTr) t.IntraEvent++;
            else if (iTr == iTd + 1 && rows[iTr].Stretch == rows[iTd].Stretch)
            {
                if (!rows[iTr].DissonanceRelease)
                {
                    rows[iTr].DissonanceRelease = true;
                    rows[iTr].DissonanceReleaseKind = de.Kind;
                }
                rows[iTd].DissonantCapture = true;
                if (de.Kind == "suspension") t.LinkSusp++; else t.LinkApp++;
            }
            else if (iTr > iTd) t.CarriedFarther++;
        }
    }

    /// <summary>The corpus-schema expectation model: the per-mode trigram over degrees
    /// above the final, target-weighted by C81 root authority, with the battery's add-λ
    /// smoothing and its uniform fallback for an unseen context. Built from a corpus pass,
    /// or rehydrated from the shipped generated tables.</summary>
    internal sealed class TrigramModel
    {
        readonly Dictionary<(string Mode, int A, int B), double[]> _tri;
        TrigramModel(Dictionary<(string Mode, int A, int B), double[]> tri) => _tri = tri;

        public static TrigramModel Build(IEnumerable<List<Row>> movRows)
        {
            var tri = new Dictionary<(string Mode, int A, int B), double[]>();
            foreach (var rows in movRows)
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i].IdxInStretch < 2) continue;
                    var key = (rows[i].P.Mode, rows[i - 2].Deg, rows[i - 1].Deg);
                    if (!tri.TryGetValue(key, out var arr)) tri[key] = arr = new double[12];
                    arr[rows[i].Deg] += rows[i].E.Weight;
                }
            return new TrigramModel(tri);
        }

        /// <summary>The shipped corpus-trained tables (Generated\Cogency), written by the
        /// `harmonic-cogency-tables` mode. The in-app service scores against THESE, so any
        /// composition is measured against the same expectation the battery measured.</summary>
        public static TrigramModel FromShipped()
        {
            var tri = new Dictionary<(string Mode, int A, int B), double[]>();
            foreach (var (mode, a, b, w) in ShippedTables.Trigram)
                tri[(mode, a, b)] = w;
            return new TrigramModel(tri);
        }

        public double P3(string mode, int a, int b, int v)
        {
            if (!_tri.TryGetValue((mode, a, b), out var arr))
                return 1.0 / 12.0;
            double tot = 0; foreach (var c in arr) tot += c;
            return (arr[v] + Smoothing) / (tot + 12 * Smoothing);
        }

        /// <summary>The raw weighted counts, ordered for deterministic generation.</summary>
        public IEnumerable<(string Mode, int A, int B, double[] W)> Entries()
            => _tri.OrderBy(kv => kv.Key.Mode, StringComparer.Ordinal)
                   .ThenBy(kv => kv.Key.A).ThenBy(kv => kv.Key.B)
                   .Select(kv => (kv.Key.Mode, kv.Key.A, kv.Key.B, kv.Value));
    }

    /// <summary>Scores one movement's rows against the expectation model: prospect,
    /// retrospect, revelation, the causal intra-opus bigram, and the discharge contour —
    /// the battery's own loop, verbatim.</summary>
    internal static void ScoreRows(List<Row> rows, TrigramModel model)
    {
        var counts = new double[12, 12];
        var rowTot = new double[12];
        int pairs = 0;

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            string mode = r.P.Mode;
            bool hasP2 = r.IdxInStretch >= 2;
            bool hasN1 = i + 1 < rows.Count && rows[i + 1].Stretch == r.Stretch;
            bool hasN2 = i + 2 < rows.Count && rows[i + 2].Stretch == r.Stretch;

            if (hasP2)
            {
                int a = rows[i - 2].Deg, b = rows[i - 1].Deg;
                r.SF = -Math.Log2(model.P3(mode, a, b, r.Deg));
                if (hasN1)
                {
                    int n1 = rows[i + 1].Deg;
                    double sum = 0, wActual = 0;
                    for (int v = 0; v < 12; v++)
                    {
                        double w = model.P3(mode, a, b, v) * model.P3(mode, b, v, n1);
                        if (hasN2) w *= model.P3(mode, v, n1, rows[i + 2].Deg);
                        sum += w;
                        if (v == r.Deg) wActual = w;
                    }
                    r.SR = -Math.Log2(wActual / sum);
                    r.R = r.SF - r.SR;
                }
            }

            // intra-opus: score strictly before hearing this pair
            if (r.IdxInStretch >= 1)
            {
                int pd = rows[i - 1].Deg;
                if (pairs >= IntraMinPairs)
                    r.SIntra = -Math.Log2((counts[pd, r.Deg] + Smoothing)
                                          / (rowTot[pd] + 12 * Smoothing));
                counts[pd, r.Deg]++; rowTot[pd]++; pairs++;
            }
        }

        // discharge contour: following prospect surprisal against the
        // movement's own mean
        var sfAll = rows.Where(r => !double.IsNaN(r.SF)).Select(r => r.SF).ToList();
        if (sfAll.Count == 0) return;
        double movMean = sfAll.Average();
        for (int i = 0; i < rows.Count; i++)
        {
            if (double.IsNaN(rows[i].R)) continue;
            double sum = 0; int n = 0;
            for (int k = i + 1; k <= i + ContourFollowing && k < rows.Count
                 && rows[k].Stretch == rows[i].Stretch; k++)
                if (!double.IsNaN(rows[k].SF)) { sum += rows[k].SF; n++; }
            if (n > 0) rows[i].Contour = sum / n - movMean;
        }
    }

    /// <summary>The §6 nomination list — the identical selection the report prints.</summary>
    static List<Row> SelectNominations(List<Row> scored)
    {
        var noms = new List<Row>();
        var perFile = new Dictionary<string, int>();
        foreach (var r in scored.OrderByDescending(r => r.R))
        {
            int n = perFile.GetValueOrDefault(r.P.File);
            if (n >= NominationPerMovementCap) continue;
            perFile[r.P.File] = n + 1;
            noms.Add(r);
            if (noms.Count >= NominationCount) break;
        }
        return noms;
    }

    /// <summary>The §7 most-ordinary windows — the identical selection the report prints.</summary>
    static List<(Row First, List<Row> Win, double Score)> SelectOrdinary(
        Dictionary<string, List<Row>> movRows)
    {
        var ordinary = new List<(Row First, List<Row> Win, double Score)>();
        foreach (var (file, rows) in movRows)
        {
            (Row First, List<Row> Win, double Score)? best = null;
            for (int i = 0; i + OrdinaryWindowEvents <= rows.Count; i++)
            {
                var win = rows.GetRange(i, OrdinaryWindowEvents);
                if (win.Any(r => double.IsNaN(r.R)) || win.Any(r => r.Stretch != win[0].Stretch)) continue;
                double s = win.Average(r => Math.Abs(r.R));
                if (best == null || s < best.Value.Score) best = (win[0], win, s);
            }
            if (best != null) ordinary.Add(best.Value);
        }
        return ordinary.OrderBy(t => t.Score).Take(OrdinaryCount).ToList();
    }

    /// <summary>Index of the row whose event span holds the tick, else -1 (silence, or
    /// rootless tissue long enough to have broken the trace).</summary>
    static int LocateRow(List<Row> rows, long tick)
    {
        int lo = 0, hi = rows.Count - 1, best = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            if (rows[mid].E.Start <= tick) { best = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return best >= 0 && tick < rows[best].E.End ? best : -1;
    }

    // ── the report ──────────────────────────────────────────────────────────
    static void WriteReport(RootTrace.Analysis an, Dictionary<string, Movement> movByFile,
        Dictionary<string, List<Row>> movRows, List<Row> all, List<Row> scored,
        List<Chain> chains, long oblSusp, long oblApp, long intraEvent, long carriedFarther,
        long unlocated, long noResolution, long linkSusp, long linkApp)
    {
        var sb = new StringBuilder();
        void L(string s = "") => sb.AppendLine(s);

        int totalLinks = movRows.Values.Sum(r => r.Count == 0 ? 0
            : r.Count - r.Select(x => x.Stretch).Distinct().Count());
        int obligedLinks = all.Count(r => r.DissonanceRelease);

        L("# Palestrina corpus — harmonic cogency, round one (obligation chaining, revelation, root strength)");
        L();
        L($"Generated by `Tools\\PalestrinaCorpus\\SonoritySequence` (`dotnet run harmonic-cogency <corpus>`) " +
          $"over {an.Movements} movements, {DateTime.Now:yyyy-MM-dd}. His commission 2026-09-06: measure the " +
          "round-one candidate carriers of harmonic cogency — obligation chaining and the revelation indices — " +
          "with the Hindemith root-strength parameters carried alongside, and let the round nominate its own " +
          "passages for his reading. Measure only; nothing here steers the engine.");
        L();

        L("## 0. Definitions and knobs (fixed before the run)");
        L();
        L("- **Substrate**: the settled C81/C82 root layer (`RootTrace.Analyze`, union phrasing, seventh-" +
          "amendment per-event dyad authority active). The OPERATIVE root everywhere below is the score-read " +
          "root; C81's rejection of the Hindemith root as that basis stands.");
        L("- **Degree**: the root's pitch-class distance above the movement's final, 0–11.");
        L("- **Stretch**: a maximal run of tick-contiguous root events. Every model context, obligation link " +
          "and printed window stays inside one stretch; any gap (silence, or rootless tissue over a semiminim) " +
          "breaks it.");
        L("- **Obligation**: a suspension or appoggiatura event of the §4 grammar (both survive the C82 " +
          "reduction, so their instants exist in the traced stream). Its discharge is the following note's " +
          "onset in the same voice, guaranteed by the grammar's construction.");
        L("- **Obliged link**: adjacent events A→B in one stretch where an obligation's dissonance sounds " +
          "before B starts and its discharge onset lands inside B. An obligation discharging inside its own " +
          "event, or farther than the next event, is counted separately, not as a link.");
        L("- **Chain**: consecutive obliged links. The control is analytic, not shuffled: with each movement's " +
          "own obliged-link rate p over n links, the expected count of maximal runs of length exactly L is " +
          "taken as n·p^L·(1−p)² summed over movements (edge terms ignored — stated, and small).");
        L($"- **Corpus-schema model (1f)**: per-mode trigram over degrees, contexts inside stretches, each " +
          $"target counted at its C81 root-authority weight, add-{Smoothing} smoothing over the 12 candidates. " +
          "An unseen context reads uniform.");
        L("- **Prospect surprisal** S_f = −log₂ P(event | two preceding degrees). **Retrospect surprisal** " +
          "S_r = −log₂ of the same event's probability given both sides, computed exactly from the trigram " +
          "factors over the 12 candidates (one or two future factors, as many as exist before the stretch " +
          "ends). **Revelation R = S_f − S_r** in bits: large R = improbable in prospect, coherent once its " +
          "consequences are heard. R exists only where a full prospect context and at least one future factor " +
          "exist; with no future factor there is no retrospect evidence and no score.");
        L($"- **Intra-opus model (2f)**: an UNWEIGHTED bigram over degrees accumulated causally through the " +
          $"movement in sounding order; an event is scored only after {IntraMinPairs} pairs have been heard, " +
          "and always before its own pair is added. This is the expectation the piece itself installs.");
        L($"- **Discharge contour**: mean prospect surprisal of the next up-to-{ContourFollowing} events minus " +
          "the movement's own mean — negative after a high-R event means the surprise paid off into unusual " +
          "predictability.");
        L("- **Hindemith parameters** (his addition to this round): per event, from its first SOUNDING voicing " +
          "(never a canonicalized re-voicing): the Hindemith root pc; the interval-series rank of the best " +
          "interval the root was read from (lower = felt more strongly); the analyzer's numeric root strength " +
          "(the cursor-chord window's readout). Measured alongside; never operative.");
        L("- The interval-rank table active in this run (semitone interval → rank):");
        L();
        string[] intervalNames = { "", "minor 2nd", "major 2nd", "minor 3rd", "major 3rd", "fourth",
                                   "tritone", "fifth", "minor 6th", "major 6th", "minor 7th", "major 7th" };
        L("| interval | rank |");
        L("|---|---|");
        foreach (int iv in new[] { 7, 5, 4, 8, 3, 9, 2, 1, 10, 11, 6 })
            L($"| {intervalNames[iv]} | {Intervals.GetIntervalRank(iv):0.#} |");
        L();
        L("- Aggregations below are event-counted; the C81 authority weights enter as model training " +
          "weights only. All numbers deterministic; no random draw anywhere.");
        L();

        // ── §1 obligations ──────────────────────────────────────────────────
        L("## 1. Obligation chaining (candidate 1b)");
        L();
        L($"- Obligations found: **{oblSusp:N0} suspensions, {oblApp:N0} appoggiaturas**. " +
          $"Discharge unlocatable (in silence or trace-breaking rootless tissue): {unlocated:N0}; " +
          $"no following note: {noResolution:N0}.");
        L($"- Discharges inside their own root event (the obligation resolves without moving the root " +
          $"reading): {intraEvent:N0}. Discharges farther than the adjacent event: {carriedFarther:N0}.");
        L($"- **Obliged links: {obligedLinks:N0} of {totalLinks:N0} adjacent-event links " +
          $"({100.0 * obligedLinks / Math.Max(1, totalLinks):0.0}%)** — {linkSusp:N0} by suspension, " +
          $"{linkApp:N0} by appoggiatura.");
        L();
        L("Per mode: obliged-link share of a movement's links, per movement:");
        L();
        var obShare = new List<ModeStats.Observation>();
        foreach (var (file, rows) in movRows)
        {
            int links = rows.Count - rows.Select(x => x.Stretch).Distinct().Count();
            if (links > 0)
                obShare.Add(new(movByFile[file].Mode, movByFile[file].Mass,
                    rows.Count(r => r.DissonanceRelease) / (double)links));
        }
        foreach (var line in ModeStats.Report("Obliged-link share", ModeStats.Aggregate(obShare)))
            L(line);
        L();

        L("Chain lengths, observed against the geometric expectation from each movement's own rate " +
          "(a heavier-than-geometric tail = chaining beyond chance — obligations PLANTING obligations):");
        L();
        var chainHist = chains.GroupBy(c => Math.Min(c.Links, 7))
            .ToDictionary(g => g.Key, g => g.Count());
        var expect = new double[8];
        foreach (var (file, rows) in movRows)
        {
            int links = rows.Count - rows.Select(x => x.Stretch).Distinct().Count();
            if (links == 0) continue;
            double p = rows.Count(r => r.DissonanceRelease) / (double)links;
            if (p <= 0 || p >= 1) continue;
            for (int len = 1; len <= 6; len++)
                expect[len] += links * Math.Pow(p, len) * (1 - p) * (1 - p);
            expect[7] += links * Math.Pow(p, 7) * (1 - p);   // the whole 7+ tail
        }
        L("| links in chain | observed | geometric |");
        L("|---|---|---|");
        for (int len = 1; len <= 7; len++)
            L($"| {(len == 7 ? "7+" : len.ToString())} | {chainHist.GetValueOrDefault(len):N0} | {expect[len]:0.0} |");
        L();

        // §2 placement
        L("## 2. Where obligations sit");
        L();
        L("Obliged-link rate, mean revelation R, and mean Hindemith strength by the receiving event's " +
          "distance to its phrase close (0 = the phrase-final event), split by how the phrase ends:");
        L();
        L("| events to close | phrase ends | events | obliged-in | mean R | mean strength |");
        L("|---|---|---|---|---|---|");
        foreach (bool cad in new[] { true, false })
            foreach (int bucket in new[] { 0, 1, 2, 3, 4 })
            {
                var set = all.Where(r => r.CadClose == cad
                    && (bucket < 4 ? r.EventsToClose == bucket : r.EventsToClose >= 4)).ToList();
                if (set.Count == 0) continue;
                var rSet = set.Where(r => !double.IsNaN(r.R)).ToList();
                var sSet = set.Where(r => r.E.HStrength >= 0).ToList();
                L($"| {(bucket < 4 ? bucket.ToString() : "4+")} | {(cad ? "cadence" : "pause")} " +
                  $"| {set.Count:N0} | {100.0 * set.Count(r => r.DissonanceRelease) / set.Count:0.0}% " +
                  $"| {(rSet.Count > 0 ? rSet.Average(r => r.R).ToString("0.00") : "—")} " +
                  $"| {(sSet.Count > 0 ? sSet.Average(r => r.E.HStrength).ToString("0.00") : "—")} |");
            }
        L();
        L("Obliged-link rate by movement decile:");
        L();
        L("| decile | events | obliged-in |");
        L("|---|---|---|");
        foreach (var g in all.GroupBy(r => r.Decile).OrderBy(g => g.Key))
            L($"| {g.Key} | {g.Count():N0} | {100.0 * g.Count(r => r.DissonanceRelease) / g.Count():0.0}% |");
        L();

        // §3 revelation distribution
        L("## 3. Revelation (candidate 1e)");
        L();
        var rVals = scored.Select(r => r.R).OrderBy(x => x).ToList();
        double Pctl(double q) => rVals[Math.Min(rVals.Count - 1, (int)(q * rVals.Count))];
        L($"- Scored events: {scored.Count:N0}. R percentiles (bits): p10 {Pctl(0.10):0.00}, " +
          $"p50 {Pctl(0.50):0.00}, p90 {Pctl(0.90):0.00}, p99 {Pctl(0.99):0.00}, max {rVals[^1]:0.00}.");
        L($"- Share with R ≥ 1 bit: {100.0 * scored.Count(r => r.R >= 1) / scored.Count:0.0}%; " +
          $"≥ 2 bits: {100.0 * scored.Count(r => r.R >= 2) / scored.Count:0.00}%; " +
          $"≥ 4 bits: {100.0 * scored.Count(r => r.R >= 4) / scored.Count:0.000}%.");
        var top = scored.Where(r => r.R >= Pctl(0.90)).ToList();
        var rest = scored.Where(r => r.R < Pctl(0.90)).ToList();
        L($"- **The cross of the two candidates**: top-decile-R events are obligation discharges " +
          $"{100.0 * top.Count(r => r.DissonanceRelease) / top.Count:0.0}% of the time, against " +
          $"{100.0 * rest.Count(r => r.DissonanceRelease) / rest.Count:0.0}% below the decile.");
        var cTop = top.Where(r => !double.IsNaN(r.Contour)).ToList();
        var cRest = rest.Where(r => !double.IsNaN(r.Contour)).ToList();
        L($"- Discharge contour after top-decile-R events: {cTop.Average(r => r.Contour):+0.00;-0.00} bits " +
          $"against the movement mean (elsewhere {cRest.Average(r => r.Contour):+0.00;-0.00}) — negative = " +
          "the surprise discharges into unusual predictability.");
        L();
        L("Mean R by events-to-close (both phrase endings pooled):");
        L();
        L("| events to close | scored | mean R | mean S_f |");
        L("|---|---|---|---|");
        foreach (int bucket in new[] { 0, 1, 2, 3, 4 })
        {
            var set = scored.Where(r => bucket < 4 ? r.EventsToClose == bucket : r.EventsToClose >= 4).ToList();
            if (set.Count == 0) continue;
            L($"| {(bucket < 4 ? bucket.ToString() : "4+")} | {set.Count:N0} " +
              $"| {set.Average(r => r.R):0.00} | {set.Average(r => r.SF):0.00} |");
        }
        L();

        // §4 does the piece teach
        L("## 4. Does the piece teach? (expectation source 2f against 1f)");
        L();
        L("Mean surprisal by movement decile, under the corpus schema (S_f) and under the piece-so-far " +
          "model (S_intra). A falling S_intra curve with a flat S_f curve = the piece installing its own " +
          "norms as it goes — entrainment in the literal sense:");
        L();
        L("| decile | S_f (corpus) | S_intra (piece so far) | scored intra |");
        L("|---|---|---|---|");
        foreach (var g in all.Where(r => !double.IsNaN(r.SF)).GroupBy(r => r.Decile).OrderBy(g => g.Key))
        {
            var ii = all.Where(r => r.Decile == g.Key && !double.IsNaN(r.SIntra)).ToList();
            L($"| {g.Key} | {g.Average(r => r.SF):0.00} | " +
              $"{(ii.Count > 0 ? ii.Average(r => r.SIntra).ToString("0.00") : "—")} | {ii.Count:N0} |");
        }
        L();
        var both = all.Where(r => !double.IsNaN(r.SF) && !double.IsNaN(r.SIntra)).ToList();
        L($"- Corpus and intra-opus surprisal correlate at r = {Corr(both.Select(r => r.SF), both.Select(r => r.SIntra)):0.00} " +
          $"over {both.Count:N0} doubly-scored events.");
        L();

        // §5 root strength
        L("## 5. Hindemith root strength as a modal parameter (his addition)");
        L();
        var hs = all.Where(r => r.E.HStrength >= 0).ToList();
        var hr = all.Where(r => r.E.HRank >= 0).ToList();
        var agree = all.Where(r => r.E.HRootPc >= 0).ToList();
        L($"- Events with a Hindemith reading: {hr.Count:N0} of {all.Count:N0}. The Hindemith root " +
          $"agrees with the operative score-read root at {100.0 * agree.Count(r => r.E.HRootPc == r.E.RootPc) / Math.Max(1, agree.Count):0.0}% " +
          "of events overall.");
        L();
        L("By reading kind (sanity row — the construction the score root came from):");
        L();
        L("| kind | events | mean rank | mean strength | Hindemith agrees |");
        L("|---|---|---|---|---|");
        foreach (var g in all.GroupBy(r => r.E.Kind).OrderByDescending(g => g.Count()))
        {
            var gr = g.Where(r => r.E.HRank >= 0).ToList();
            var gs = g.Where(r => r.E.HStrength >= 0).ToList();
            var ga = g.Where(r => r.E.HRootPc >= 0).ToList();
            L($"| {g.Key} | {g.Count():N0} " +
              $"| {(gr.Count > 0 ? gr.Average(r => r.E.HRank).ToString("0.00") : "—")} " +
              $"| {(gs.Count > 0 ? gs.Average(r => r.E.HStrength).ToString("0.00") : "—")} " +
              $"| {(ga.Count > 0 ? (100.0 * ga.Count(r => r.E.HRootPc == r.E.RootPc) / ga.Count).ToString("0.0") + "%" : "—")} |");
        }
        L();
        L("Pooled by degree above the final (share of events, mean strength, mean rank, agreement):");
        L();
        L("| degree | share | mean strength | mean rank | agrees |");
        L("|---|---|---|---|---|");
        foreach (var g in all.GroupBy(r => r.Deg).OrderBy(g => g.Key))
        {
            var gs = g.Where(r => r.E.HStrength >= 0).ToList();
            var gr2 = g.Where(r => r.E.HRank >= 0).ToList();
            var ga = g.Where(r => r.E.HRootPc >= 0).ToList();
            L($"| +{g.Key} | {100.0 * g.Count() / all.Count:0.0}% " +
              $"| {(gs.Count > 0 ? gs.Average(r => r.E.HStrength).ToString("0.00") : "—")} " +
              $"| {(gr2.Count > 0 ? gr2.Average(r => r.E.HRank).ToString("0.00") : "—")} " +
              $"| {(ga.Count > 0 ? (100.0 * ga.Count(r => r.E.HRootPc == r.E.RootPc) / ga.Count).ToString("0.0") + "%" : "—")} |");
        }
        L();
        L("Per mode: mean strength at events whose root IS the final, per movement:");
        L();
        var obFinal = new List<ModeStats.Observation>();
        var obNonFinal = new List<ModeStats.Observation>();
        foreach (var (file, rows) in movRows)
        {
            var f = rows.Where(r => r.Deg == 0 && r.E.HStrength >= 0).ToList();
            var nf = rows.Where(r => r.Deg != 0 && r.E.HStrength >= 0).ToList();
            if (f.Count > 0) obFinal.Add(new(movByFile[file].Mode, movByFile[file].Mass, f.Average(r => r.E.HStrength)));
            if (nf.Count > 0) obNonFinal.Add(new(movByFile[file].Mode, movByFile[file].Mass, nf.Average(r => r.E.HStrength)));
        }
        foreach (var line in ModeStats.Report("Strength on the final's root", ModeStats.Aggregate(obFinal), unit: "", scale: 1.0))
            L(line);
        L();
        L("Per mode: mean strength at every other degree, per movement:");
        L();
        foreach (var line in ModeStats.Report("Strength off the final", ModeStats.Aggregate(obNonFinal), unit: "", scale: 1.0))
            L(line);
        L();
        var disch = hs.Where(r => r.DissonanceRelease).ToList();
        var nonDisch = hs.Where(r => !r.DissonanceRelease).ToList();
        L($"- Strength at obligation-discharge events: {disch.Average(r => r.E.HStrength):0.00} against " +
          $"{nonDisch.Average(r => r.E.HStrength):0.00} elsewhere.");
        var hsTop = hs.Where(r => !double.IsNaN(r.R) && r.R >= Pctl(0.90)).ToList();
        L($"- Strength at top-decile-R events: {hsTop.Average(r => r.E.HStrength):0.00}.");
        L("- Agreement between the Hindemith root and the score root by phrase position: " +
          string.Join(", ", new[] { (0, "final"), (1, "penultimate") }.Select(t =>
          {
              var set = agree.Where(r => r.EventsToClose == t.Item1).ToList();
              return $"{t.Item2} {100.0 * set.Count(r => r.E.HRootPc == r.E.RootPc) / Math.Max(1, set.Count):0.0}%";
          })) +
          $", interior {100.0 * agree.Where(r => r.EventsToClose >= 2).Count(r => r.E.HRootPc == r.E.RootPc) / Math.Max(1, agree.Count(r => r.EventsToClose >= 2)):0.0}%.");
        L();

        // §6 nominations
        L("## 6. Nominated moments — the round's own exemplars, for his reading");
        L();
        L($"The top {NominationCount} events by revelation R (at most {NominationPerMovementCap} per " +
          "movement). Each line prints the stretch around the moment: root, quality, bass position " +
          "(no5 = fifth absent), duration in minims; `=>` marks an obliged link; the nominated event " +
          "is in **bold**. Whether a nominated moment is a revelation to the ear or a defect of the " +
          "model is exactly the verdict this section asks of him.");
        L();
        var noms = SelectNominations(scored);
        int nom = 0;
        foreach (var r in noms)
        {
            var rows = movRows[r.P.File];
            int i = rows.IndexOf(r);
            L($"**{++nom}.** `{r.P.File}` ({r.P.Mode}, final {SkeletonBuilder.NameOfPc(r.P.FinalPc)}), " +
              $"m. {r.Measure} beat {r.Beat:0.#} — **R {r.R:0.0} bits** (prospect {r.SF:0.0} → retrospect {r.SR:0.0})" +
              (double.IsNaN(r.SIntra) ? "" : $", intra-opus {r.SIntra:0.0}"));
            L();
            L("   " + Window(rows, i, 3));
            L();
            L($"   degree +{r.Deg}; Hindemith root " +
              (r.E.HRootPc >= 0 ? SkeletonBuilder.NameOfPc(r.E.HRootPc) + (r.E.HRootPc == r.E.RootPc ? " (agrees)" : " (DIFFERS)") : "none") +
              $", rank {r.E.HRank:0.#}, strength {r.E.HStrength:0.00}; authority weight {r.E.Weight:0.00}; " +
              $"{(r.DissonanceRelease ? "an obligation discharges into it (" + r.DissonanceReleaseKind + "); " : "")}" +
              $"{r.EventsToClose} events to a {(r.CadClose ? "cadence" : "pause")} close" +
              (double.IsNaN(r.Contour) ? "." : $"; contour after {r.Contour:+0.00;-0.00} bits."));
            L();
        }

        // §7 ordinary windows
        L("## 7. The most ordinary stretches — the contrast exemplars");
        L();
        L($"The {OrdinaryCount} windows of {OrdinaryWindowEvents} consecutive scored events with the " +
          "smallest mean |R| (one per movement): correct, fully expected, revealing nothing. If §6's " +
          "moments are where the music discloses, these are where it merely proceeds.");
        L();
        var ordinary = SelectOrdinary(movRows);
        int on = 0;
        foreach (var (first, win, score) in ordinary)
        {
            var rows = movRows[first.P.File];
            L($"**{++on}.** `{first.P.File}` ({first.P.Mode}), m. {first.Measure} — mean |R| {score:0.00} bits");
            L();
            L("   " + string.Join(" | ", win.Select(EvText)));
            L();
        }

        // §8 chains exhibit
        L("## 8. The longest obligation chains");
        L();
        foreach (var c in chains.OrderByDescending(c => c.Links).Take(ChainExhibitCount))
            L($"- `{c.File}` ({c.Mode}), m. {c.FirstA.Measure}–{c.LastB.Measure}: **{c.Links} obliged links** " +
              $"ending {c.LastB.EventsToClose} events from a {(c.LastB.CadClose ? "cadence" : "pause")} close.");
        L();

        // §9 limits
        L("## 9. Honest limits, and what round two would add");
        L();
        L("- The revelation indices are relative to the model doing the expecting, and a per-mode trigram " +
          "over root degrees is shallow: a nominated moment may be a real revelation, a rarity the model is " +
          "too coarse to expect, or an artifact of the degree alphabet. That is why §6 exists — his ear is " +
          "the calibration, not the corpus average.");
        L("- The revealing event may live in the melodic or textural surface rather than the root stream; " +
          "these indices see only roots. The imitation dimension (the second entrainment dimension of his " +
          "commission) is a separate detector, not yet built; the concurrency assembly across dimensions " +
          "comes after it.");
        L("- Obligations here are the grammar's suspensions and appoggiaturas only; ficta tendency tones " +
          "are not inferred, deliberately.");
        L("- The reorganizing-power index (2e — how much an event's arrival improves the account of what " +
          "follows) is deferred to round two, stated 2026-09-06.");
        L("- The geometric chain control ignores run-edge terms and rate variation within a movement.");
        L("- Text underlay remains unparsed (standing gap since run-context).");
        L();

        string path = Path.Combine(CorpusPaths.ResultsDir, "HARMONIC_COGENCY.md");
        File.WriteAllText(path, sb.ToString());
        Console.WriteLine("  wrote HARMONIC_COGENCY.md");
    }

    static string EvText(Row r)
    {
        string q = r.E.Quality switch { "maj" => "maj", "min" => "min", "open" => "open", _ => r.E.Quality };
        return $"{SkeletonBuilder.NameOfPc(r.E.RootPc)} {q} {r.E.Position}{(r.E.FifthPresent ? "" : " no5")} " +
               $"{r.E.Dur / (double)NoteValue.Minim:0.#}m";
    }

    static string Window(List<Row> rows, int center, int radius)
    {
        var parts = new List<string>();
        int lo = center, hi = center;
        while (lo > 0 && rows[lo - 1].Stretch == rows[center].Stretch && center - lo < radius) lo--;
        while (hi + 1 < rows.Count && rows[hi + 1].Stretch == rows[center].Stretch && hi - center < radius) hi++;
        for (int i = lo; i <= hi; i++)
        {
            string t = EvText(rows[i]);
            if (i == center) t = "**[" + t + "]**";
            parts.Add(i > lo ? (rows[i].DissonanceRelease ? "=> " : "| ") + t : t);
        }
        return string.Join(" ", parts);
    }

    // ── the listening exhibits (his order 2026-09-06: the nominations "converted
    //    into our voice channels" so he can hear them in the app) ───────────────
    /// <summary>Chronons per corpus tick — CHRONONS_PER_QUARTER_NOTE over NoteValue.Tpq,
    /// exact by construction of the chronon base (2,554,675,200). Internal: the C91
    /// measuring service's adapter converts with the same constant in the other direction.</summary>
    internal const long ChrononsPerTick =
        (long)(Zylafaun.Models.ChrononTime.CHRONONS_PER_QUARTER_NOTE / (ulong)NoteValue.Tpq);

    /// <summary>Mode harmonic-cogency-tables (C91): measure the corpus and write the
    /// trained expectation tables as generated source into the app tree —
    /// Generated\Cogency\GeneratedCogencyTables.cs — so the in-app measuring service
    /// scores any composition against the same tables the battery measured. The file is
    /// deterministic for a given corpus: entries ordered, doubles round-trip formatted,
    /// no timestamp (regeneration over an unchanged corpus is byte-identical).</summary>
    public static void RunTables(string[] args)
    {
        // D598 sixth amendment: one file for each reading of a suspended note. The argument
        // "suspension=counted" makes the tables of the reading that counts it (C82 as it stood
        // until 2026-12-25); without it, the tables of the reading that leaves it out. The
        // program scores against the file of the reading RootTrace.SuspendedNoteIsLeftOut names.
        bool counted = args.Any(a => a == "suspension=counted");
        args = args.Where(a => a != "suspension=counted").ToArray();
        bool before = RootTrace.SuspendedNoteIsLeftOut;
        RootTrace.SuspendedNoteIsLeftOut = !counted;
        try { WriteTables(args, counted); }
        finally { RootTrace.SuspendedNoteIsLeftOut = before; }
    }

    /// <summary>The class and file name of the generated tables of each reading.</summary>
    internal const string TablesLeftOut = "GeneratedCogencyTables";
    internal const string TablesCounted = "GeneratedCogencyTablesSuspensionCounted";

    static void WriteTables(string[] args, bool counted)
    {
        string className = counted ? TablesCounted : TablesLeftOut;
        var an = RootTrace.Analyze(CorpusPaths.ResolveCorpusRoot(args));
        var movByFile = an.Loaded.ToDictionary(m => m.RelPath);
        var movRows = new Dictionary<string, List<Row>>();
        foreach (var g in an.Reduced.Union.GroupBy(p => p.File))
        {
            var rows = BuildRows(movByFile[g.Key], g.ToList());
            if (rows.Count > 0) movRows[g.Key] = rows;
        }
        var model = TrigramModel.Build(movRows.Values);
        var dist = an.Dist;

        var sb = new StringBuilder();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        string D(double d) => d.ToString("R", inv);
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine("// C91: the corpus-trained harmonic-cogency expectation tables, written by");
        sb.AppendLine("// `dotnet run harmonic-cogency-tables <corpus>` (Tools\\PalestrinaCorpus\\SonoritySequence).");
        sb.AppendLine("// Regenerate ONLY by that command over the corpus; never edit by hand. The in-app");
        sb.AppendLine("// measuring service (HarmonicCogencyService) scores against these, so any composition");
        sb.AppendLine("// is measured against the same expectation the battery measured on the corpus.");
        sb.AppendLine($"// Corpus: {an.Movements} movements, {movRows.Values.Sum(r => r.Count)} traced events.");
        sb.AppendLine(counted
            ? "// D598 sixth amendment: the reading that COUNTS a suspended note in the sonority (C82 until"
            : "// D598 sixth amendment: the reading that LEAVES a suspended note OUT of the sonority while its");
        sb.AppendLine(counted
            ? "// 2026-12-25), made with the argument suspension=counted. Read where RootTrace.SuspendedNoteIsLeftOut is false."
            : $"// dissonance lasts ({an.Reduced.SuspendedNotesLeftOut} notes). Read where RootTrace.SuspendedNoteIsLeftOut is true, as shipped.");
        sb.AppendLine();
        sb.AppendLine("namespace Zylafaun.Generated.Cogency");
        sb.AppendLine("{");
        sb.AppendLine($"    internal static class {className}");
        sb.AppendLine("    {");
        sb.AppendLine("        /// <summary>Per-mode trigram over degrees above the final, target-weighted by");
        sb.AppendLine("        /// C81 root authority: (mode, degree two back, degree one back) followed by the");
        sb.AppendLine("        /// 12 weighted counts, one per candidate target degree.</summary>");
        sb.AppendLine("        public static readonly (string Mode, int A, int B, double[] W)[] Trigram =");
        sb.AppendLine("        {");
        foreach (var (mode, a, b, w) in model.Entries())
            sb.AppendLine($"            (\"{mode}\", {a}, {b}, new double[] {{ {string.Join(", ", w.Select(D))} }}),");
        sb.AppendLine("        };");
        sb.AppendLine();
        sb.AppendLine("        /// <summary>The §14 dyad-authority table (C81 sixth/seventh amendments): the");
        sb.AppendLine("        /// sounding reading's weight for a bare third/sixth, indexed [bass-position");
        sb.AppendLine("        /// group][witness class], and each group's no-witness fallback. Everything the");
        sb.AppendLine("        /// per-event reweight consumes; the corpus report's other §14 columns are");
        sb.AppendLine("        /// diagnostics and do not ship.</summary>");
        sb.AppendLine("        public static readonly double[][] WSounding =");
        sb.AppendLine("        {");
        sb.AppendLine($"            new double[] {{ {string.Join(", ", dist.WSounding[0].Select(D))} }},");
        sb.AppendLine($"            new double[] {{ {string.Join(", ", dist.WSounding[1].Select(D))} }},");
        sb.AppendLine("        };");
        sb.AppendLine();
        sb.AppendLine($"        public static readonly double[] PriorS = {{ {D(dist.PriorS[0])}, {D(dist.PriorS[1])} }};");
        sb.AppendLine("    }");
        sb.AppendLine("}");

        string outPath = Path.Combine(CorpusPaths.RepoRoot, "Generated", "Cogency", className + ".cs");
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
        File.WriteAllText(outPath, sb.ToString());
        Console.WriteLine($"wrote {outPath} ({model.Entries().Count()} trigram contexts)");
    }

    /// <summary>D598 sixth amendment: the shipped tables of the reading that is switched on
    /// (<see cref="RootTrace.SuspendedNoteIsLeftOut"/>): a piece and Palestrina are always read
    /// the same way.</summary>
    internal static ((string Mode, int A, int B, double[] W)[] Trigram, double[][] WSounding, double[] PriorS) ShippedTables =>
        RootTrace.SuspendedNoteIsLeftOut
            ? (Zylafaun.Generated.Cogency.GeneratedCogencyTables.Trigram,
               Zylafaun.Generated.Cogency.GeneratedCogencyTables.WSounding,
               Zylafaun.Generated.Cogency.GeneratedCogencyTables.PriorS)
            : (Zylafaun.Generated.Cogency.GeneratedCogencyTablesSuspensionCounted.Trigram,
               Zylafaun.Generated.Cogency.GeneratedCogencyTablesSuspensionCounted.WSounding,
               Zylafaun.Generated.Cogency.GeneratedCogencyTablesSuspensionCounted.PriorS);

    /// <summary>The shipped §14 numbers as the DistTable shape the per-event reweight
    /// consumes (only WFor's inputs are populated — see the generated file's remark).</summary>
    internal static RootTrace.DistTable ShippedDistTable()
    {
        var shipped = ShippedTables;
        var t = new RootTrace.DistTable();
        for (int g = 0; g < 2; g++)
        {
            for (int c = 0; c < 4; c++)
                t.WSounding[g][c] = shipped.WSounding[g][c];
            t.PriorS[g] = shipped.PriorS[g];
        }
        return t;
    }

    /// <summary>Mode harmonic-cogency-verify-service (C91's acceptance gate, corrected):
    /// prove that a composition assembled from a corpus movement, measured by the in-app
    /// service (adapter, shipped tables, shared pipeline), reproduces the battery's own
    /// values for that movement EXACTLY. The original gate wording — service over an
    /// excerpt file equals the stamped lines — is unachievable by construction: an
    /// excerpt is a window, and prospect/retrospect/piece-so-far read context the window
    /// cuts off; this mode is the same intent on whole movements. Deterministic movement
    /// pick: every 300th by ordinal path order. Cadence-anchored fields (events-to-close,
    /// cadence closes) are excluded — the anchors are corpus results the app path does
    /// not load.</summary>
    public static void RunVerifyService(string[] args)
    {
        var c = Compute(CorpusPaths.ResolveCorpusRoot(args));
        var files = c.MovRows.Keys.OrderBy(f => f, StringComparer.Ordinal).ToList();
        int checkedMovs = 0, eventMismatches = 0, countMismatches = 0;

        for (int fi = 0; fi < files.Count; fi += 300)
        {
            string file = files[fi];
            var mov = c.MovByFile[file];
            var battery = c.MovRows[file];

            // The movement written out as a bare-voices composition, whole.
            var voices = new List<(string Name, IReadOnlyList<Zylafaun.Services.Generators.Counterpoint.VoiceEvent> Events)>();
            foreach (var v in mov.Voices)
            {
                var evs = new List<Zylafaun.Services.Generators.Counterpoint.VoiceEvent>();
                foreach (var n in v.Notes)
                    evs.Add(new Zylafaun.Services.Generators.Counterpoint.VoiceEvent(
                        n.OnTick * ChrononsPerTick, (n.OffTick - n.OnTick) * ChrononsPerTick, n.Pitch));
                voices.Add((string.IsNullOrWhiteSpace(v.Name) ? $"Voice {v.Rank + 1}" : v.Name, evs));
            }
            var assembled = Zylafaun.Services.Composing.PieceAssembler.AssembleBareVoices(
                voices, $"verify {file}");

            var channels = Zylafaun.Services.Analysis.Cogency.HarmonicCogencyService
                .DefaultChannelIndices(assembled.Composition);
            var meas = Zylafaun.Services.Analysis.Cogency.HarmonicCogencyService.Measure(
                assembled.Composition, channels, mov.Mode, mov.FinalPc);

            checkedMovs++;
            if (meas.Events.Count != battery.Count)
            {
                countMismatches++;
                Console.WriteLine($"COUNT MISMATCH {file}: battery {battery.Count} events, service {meas.Events.Count}");
                continue;
            }
            for (int i = 0; i < battery.Count; i++)
            {
                var b = battery[i]; var s = meas.Events[i];
                bool same = s.RootPc == b.E.RootPc && s.Quality == b.E.Quality
                    && s.Position == b.E.Position && s.FifthPresent == b.E.FifthPresent
                    && s.Kind == b.E.Kind && s.Degree == b.Deg && s.Stretch == b.Stretch
                    && s.Authority.Equals(b.E.Weight)
                    && s.HindemithRootPc == b.E.HRootPc && s.HindemithRank.Equals(b.E.HRank)
                    && s.HindemithStrength.Equals(b.E.HStrength)
                    && s.DissonanceRelease == b.DissonanceRelease && s.DissonantCapture == b.DissonantCapture
                    && SameOrBothNaN(s.Prospect, b.SF) && SameOrBothNaN(s.Retrospect, b.SR)
                    && SameOrBothNaN(s.Revelation, b.R) && SameOrBothNaN(s.PieceSoFar, b.SIntra)
                    && (ulong)(b.E.Start * ChrononsPerTick) == s.StartChronon
                    && (ulong)(b.E.End * ChrononsPerTick) == s.EndChronon;
                if (!same)
                {
                    eventMismatches++;
                    if (eventMismatches <= 10)
                        Console.WriteLine($"MISMATCH {file} event {i}: battery deg {b.Deg} SF {b.SF:0.####} " +
                            $"SR {b.SR:0.####} w {b.E.Weight:0.####} | service deg {s.Degree} SF {s.Prospect:0.####} " +
                            $"SR {s.Retrospect:0.####} w {s.Authority:0.####}");
                }
            }
        }

        Console.WriteLine(eventMismatches == 0 && countMismatches == 0
            ? $"VERIFIED: {checkedMovs} movements — the service reproduces the battery exactly."
            : $"FAILED: {checkedMovs} movements checked, {countMismatches} count mismatches, {eventMismatches} event mismatches.");

        static bool SameOrBothNaN(double a, double b)
            => a.Equals(b) || (double.IsNaN(a) && double.IsNaN(b));
    }

    /// <summary>Mode harmonic-cogency-excerpts: recompute the identical deterministic
    /// battery result, then write every §6 nomination and §7 ordinary window as a
    /// .zycomp composition — one surface channel per corpus voice, equal velocities,
    /// rests filled — into Results\CogencyExcerpts, and prove each file loads back
    /// through the app's own reader. The folder is DERIVED OUTPUT and is deleted and
    /// rewritten whole on every run.</summary>
    public static void RunExcerpts(string[] args)
    {
        var c = Compute(CorpusPaths.ResolveCorpusRoot(args));

        // The TOP THREE nominations only (his order 2026-09-07: keep the first two
        // or three, remove the rest — whole compositions replace the others as the
        // listening exhibits; mode harmonic-cogency-compositions writes those).
        var noms = SelectNominations(c.Scored).Take(3).ToList();

        string outDir = Path.Combine(CorpusPaths.ResultsDir, "CogencyExcerpts");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
        Directory.CreateDirectory(outDir);
        var store = new Zylafaun.Services.AuditCompositionFileStore(outDir);

        var written = new List<string>();
        int n = 0;
        foreach (var r in noms)
        {
            n++;
            string movName = Path.GetFileNameWithoutExtension(r.P.File);
            WriteExcerpt(store, c.MovByFile[r.P.File], c.MovRows[r.P.File], r, written,
                $"nom {n:00} {movName} m{r.Measure} R{r.R:0.0}",
                $"{movName} {ModeTitle(r.P.Mode, r.P.FinalPc)}, m. {r.Measure} - R {r.R:0.0} bits");
        }

        VerifyWritten(written, outDir, "excerpt");
    }

    /// <summary>The mode and final as a composition title carries them (his order
    /// 2026-11-01: no parentheses; an arrow after the mode's name when the final is a
    /// transposition, pointing the way it went): "Dorian↑ on G", "Mixolydian on G".
    /// The arrow is the app's own (HarmonicCogencyService.ModeWithTransposition), so
    /// the title and the Harmonic Flow window agree.</summary>
    static string ModeTitle(string mode, int finalPc)
        => $"{Zylafaun.Services.Analysis.Cogency.HarmonicCogencyService.ModeWithTransposition(mode, finalPc)} " +
           $"on {SkeletonBuilder.NameOfPc(finalPc)}";

    /// <summary>Mode harmonic-cogency-compositions (his order 2026-09-07): 20 WHOLE
    /// movements, drawn at random from the corpus's mode-classified movements with a
    /// FIXED seed — the same 20 on every run — written as .zycomp compositions into
    /// Results\CogencyCompositions: the same bare-voices construction, declared key,
    /// source spelling and C90 annotations the excerpts carry, over the full
    /// movement. The folder is DERIVED OUTPUT, deleted and rewritten whole per run.</summary>
    public static void RunCompositions(string[] args)
    {
        var c = Compute(CorpusPaths.ResolveCorpusRoot(args));

        // Only movements whose mode the tables know: an unclassified movement would
        // measure against the uniform fallback and teach nothing. Sorted first so
        // the draw depends on the corpus content and the seed alone.
        var classified = c.MovRows.Keys
            .Where(f => c.MovByFile[f].Mode
                is "Ionian" or "Dorian" or "Phrygian" or "Lydian" or "Mixolydian" or "Aeolian")
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
        var rng = new Random(20260907);
        var picks = new List<string>();
        for (int i = 0; i < 20 && classified.Count > 0; i++)
        {
            int k = rng.Next(classified.Count);
            picks.Add(classified[k]);
            classified.RemoveAt(k);
        }

        string outDir = Path.Combine(CorpusPaths.ResultsDir, "CogencyCompositions");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, recursive: true);
        Directory.CreateDirectory(outDir);
        var store = new Zylafaun.Services.AuditCompositionFileStore(outDir);

        var written = new List<string>();
        int n = 0;
        foreach (var file in picks)
        {
            n++;
            var mov = c.MovByFile[file];
            string movName = Path.GetFileNameWithoutExtension(file);
            // The title is the movement's name, its mode with the transposition
            // arrow, and its final — no prefix, no parentheses (his order 2026-11-01).
            WriteSpan(store, mov, c.MovRows[file], 0, mov.LastOffTick, written,
                $"comp {n:00} {movName}",
                $"{movName} {ModeTitle(mov.Mode, mov.FinalPc)}");
        }

        VerifyWritten(written, outDir, "whole-movement");
    }

    /// <summary>Round-trip verification shared by both writers: every written file
    /// must load back through the app's own reader WITH its C90 analysis
    /// annotations, or the run says so out loud.</summary>
    static void VerifyWritten(List<string> written, string outDir, string kind)
    {
        int ok = 0, annotated = 0;
        foreach (var path in written)
        {
            try
            {
                var (comp, _) = Zylafaun.Services.Serialization.CompositionFileService.Load(path);
                if (comp == null) continue;
                ok++;
                foreach (var measure in comp.Measures)
                    foreach (var bar in measure.ChannelBars)
                        if (bar != null)
                            foreach (var evd in bar.Events)
                                if (evd is Zylafaun.Models.ZyNote zn && zn.AnalysisAnnotation != null)
                                    annotated++;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"  LOAD FAILED: {Path.GetFileName(path)} - {ex.Message}");
            }
        }
        Console.WriteLine($"wrote {written.Count} {kind} compositions to {outDir}; " +
                          $"{ok} load back clean carrying {annotated:N0} annotated notes");
    }

    /// <summary>One excerpt: the 4/2 corpus bar holding the focus event plus two bars
    /// either side (clamped at the movement's start), every voice in score order,
    /// clipped to the window — a note crossing the window edge is shortened to it.
    /// The title names the app bar (4/4, half a corpus bar) where the focus event
    /// starts, since the assembled composition's bar numbers cannot match the
    /// source's. Every placed note whose ATTACK falls inside a traced root event
    /// carries that event's facts as its C90 analysis annotation (all barline
    /// segments of one note carry the same record — the attack's, never a later
    /// event's); a note attacking in rootless tissue carries none.</summary>
    static void WriteExcerpt(Zylafaun.Services.AuditCompositionFileStore store, Movement mov,
        List<Row> rows, Row focus, List<string> written, string fileName, string titleLead)
    {
        long barStart = focus.E.Start - focus.E.Start % NoteValue.Breve;
        long winStart = Math.Max(0, barStart - 2 * NoteValue.Breve);
        long winEnd = barStart + 3 * NoteValue.Breve;
        int appBar = (int)((focus.E.Start - winStart) / (NoteValue.Breve / 2)) + 1;
        WriteSpan(store, mov, rows, winStart, winEnd, written, fileName,
            $"{titleLead}; the moment starts in bar {appBar}");
    }

    /// <summary>One span of one movement — a window or the whole piece — written as a
    /// bare-voices .zycomp composition with the declared key, the source's spelling,
    /// and the C90 annotations. The shared body of the excerpt writer and the
    /// whole-composition writer (C91 fifth amendment).</summary>
    static void WriteSpan(Zylafaun.Services.AuditCompositionFileStore store, Movement mov,
        List<Row> rows, long winStart, long winEnd, List<string> written,
        string fileName, string title)
    {
        string movName = Path.GetFileNameWithoutExtension(mov.RelPath);

        var voices = new List<(string Name, IReadOnlyList<Zylafaun.Services.Generators.Counterpoint.VoiceEvent> Events)>();
        var spellings = new List<List<NoteSpelling?>>();
        foreach (var v in mov.Voices)
        {
            var evs = new List<Zylafaun.Services.Generators.Counterpoint.VoiceEvent>();
            var sps = new List<NoteSpelling?>();
            foreach (var note in v.Notes)
            {
                long s = Math.Max(note.OnTick, winStart), e = Math.Min(note.OffTick, winEnd);
                if (e <= s) continue;
                evs.Add(new Zylafaun.Services.Generators.Counterpoint.VoiceEvent(
                    (s - winStart) * ChrononsPerTick, (e - s) * ChrononsPerTick, note.Pitch));
                sps.Add(note.Spelling);
            }
            voices.Add((string.IsNullOrWhiteSpace(v.Name) ? $"Voice {v.Rank + 1}" : v.Name, evs));
            spellings.Add(sps);
        }

        var assembled = Zylafaun.Services.Composing.PieceAssembler.AssembleBareVoices(voices, title);

        // The excerpt DECLARES its source's mode and final in the composition's key
        // fields (his order 2026-09-07), so the cogency window — and any other
        // reader — takes them as composition data instead of re-deriving them.
        assembled.Composition.DeclareKey(SkeletonBuilder.NameOfPc(mov.FinalPc), mov.Mode);

        // Attach the C90 annotations and the SOURCE'S OWN SPELLING (his report
        // 2026-09-06: an F# rising to G was displaying as Gb — the staff spells
        // flat unless the note is stamped Sharp, and the kern source states the
        // spelling, so no rule is invented here). Each placed segment belongs to
        // exactly one source VoiceEvent (its span contains the segment's start);
        // the annotation comes from the ROOT EVENT containing that note's ATTACK.
        var byRow = new Dictionary<Row, Zylafaun.Models.AnalysisAnnotation>();
        for (int v = 0; v < voices.Count; v++)
        {
            int channel = assembled.VoiceChannelIndices[v];
            var evList = voices[v].Events;
            var spList = spellings[v];
            foreach (var note in assembled.PlaybackNotes)
            {
                if (note.Channel != channel) continue;
                long noteStart = checked((long)note.AbsoluteStartTime);
                int srcIdx = -1;
                for (int i = 0; i < evList.Count; i++)
                    if (evList[i].StartChronons <= noteStart
                        && noteStart < evList[i].StartChronons + evList[i].LengthChronons)
                    { srcIdx = i; break; }
                if (srcIdx < 0) continue;

                if (spList[srcIdx] is { } spelling && spelling.Alteration != 0)
                    note.Accidental = spelling.Alteration switch
                    {
                        >= 2 => Zylafaun.Models.Accidental.DoubleSharp,
                        1 => Zylafaun.Models.Accidental.Sharp,
                        -1 => Zylafaun.Models.Accidental.Flat,
                        _ => Zylafaun.Models.Accidental.DoubleFlat,
                    };

                long attackTick = winStart + evList[srcIdx].StartChronons / ChrononsPerTick;
                int ri = LocateRow(rows, attackTick);
                if (ri < 0) continue;
                var row = rows[ri];
                if (!byRow.TryGetValue(row, out var annotation))
                    byRow[row] = annotation = BuildAnnotation(row, movName);
                note.AnalysisAnnotation = annotation;
            }
        }

        string? path = store.Save(assembled.Composition, fileName);
        if (path != null) written.Add(path);
        else Console.WriteLine($"  WRITE FAILED: {fileName}");
    }

    /// <summary>The C90 record for one traced root event: the battery's facts as
    /// labeled text lines, worded here once, shown verbatim by the display. The
    /// row set is FIXED — every note carries the same rows in the same order,
    /// "—" where a value does not exist — so values hold their positions as he
    /// scans note to note (his order 2026-09-06: terser, and no jumping).</summary>
    /// <summary>A surprisal shown as fit — "+1.2 bits over chance", "—" where none
    /// exists. Signed, and the unit named in full, so a line stamped before the C91
    /// ninth amendment (bare "bits", surprisal) can never be mistaken for one after.</summary>
    internal static string FitText(double surprisal)
        => double.IsNaN(surprisal) ? "—" : $"{FitBits(surprisal):+0.0;-0.0;0.0} bits over chance";

    static Zylafaun.Models.AnalysisAnnotation BuildAnnotation(Row r, string movName)
    {
        var lines = new List<Zylafaun.Models.AnalysisLine>();
        void Add(string label, string value) =>
            lines.Add(new Zylafaun.Models.AnalysisLine(label, value));

        Add("Source", $"{movName} m. {r.Measure} beat {r.Beat:0.#}, {r.P.Mode} on "
            + SkeletonBuilder.NameOfPc(r.P.FinalPc));
        Add("Root", $"{SkeletonBuilder.NameOfPc(r.E.RootPc)} {r.E.Quality}, {r.E.Position} in bass"
            + $"{(r.E.FifthPresent ? "" : ", no 5th")} ({r.E.Kind})");
        Add("Degree", $"+{r.Deg} semitones over the final");
        Add("Authority", $"{r.E.Weight:0.00}");
        Add("Hindemith", r.E.HRootPc >= 0
            ? $"{SkeletonBuilder.NameOfPc(r.E.HRootPc)} "
              + $"{(r.E.HRootPc == r.E.RootPc ? "agrees" : "DIFFERS")}, rank {r.E.HRank:0.#}, "
              + $"strength {r.E.HStrength:0.00}"
            : "—");
        Add("Dissonance release", r.DissonanceRelease ? r.DissonanceReleaseKind : "—");
        Add("Dissonant capture", r.DissonantCapture ? "released next" : "—");
        Add("Prospect", FitText(r.SF));
        Add("Retrospect", FitText(r.SR));
        Add("Revelation", double.IsNaN(r.R) ? "—" : $"{r.R:0.0} bits");
        Add("Piece so far", FitText(r.SIntra));
        Add("Events to close", $"{r.EventsToClose}, {(r.CadClose ? "cadence" : "pause")}");

        return new Zylafaun.Models.AnalysisAnnotation(
            "harmonic-cogency round one, 2026-09-06", lines);
    }

    static double Corr(IEnumerable<double> xs, IEnumerable<double> ys)
    {
        var x = xs.ToList(); var y = ys.ToList();
        if (x.Count < 2) return double.NaN;
        double mx = x.Average(), my = y.Average(), sxy = 0, sxx = 0, syy = 0;
        for (int i = 0; i < x.Count; i++)
        { sxy += (x[i] - mx) * (y[i] - my); sxx += (x[i] - mx) * (x[i] - mx); syy += (y[i] - my) * (y[i] - my); }
        return sxy / Math.Sqrt(sxx * syy);
    }

    // ── CSVs ────────────────────────────────────────────────────────────────
    static void WriteCsvs(Dictionary<string, List<Row>> movRows, List<Chain> chains)
    {
        Csv("harmonic_cogency_events.csv",
            new[] { "File", "Mode", "Tick", "Measure", "Deg", "Quality", "Position", "Kind", "Weight",
                    "HRootPc", "Agree", "HRank", "HStrength", "DissonanceRelease", "DissonanceReleaseKind", "DissonantCapture",
                    "EventsToClose", "CadClose", "Decile", "SF", "SR", "R", "SIntra", "Contour" },
            movRows.Values.SelectMany(rows => rows).Select(r => new object?[]
            {
                r.P.File, r.P.Mode, r.E.Start, r.Measure, r.Deg, r.E.Quality, r.E.Position, r.E.Kind,
                r.E.Weight, r.E.HRootPc, r.E.HRootPc >= 0 && r.E.HRootPc == r.E.RootPc, r.E.HRank,
                r.E.HStrength, r.DissonanceRelease, r.DissonanceReleaseKind, r.DissonantCapture, r.EventsToClose, r.CadClose,
                r.Decile, Nan(r.SF), Nan(r.SR), Nan(r.R), Nan(r.SIntra), Nan(r.Contour),
            }));

        Csv("harmonic_cogency_chains.csv",
            new[] { "File", "Mode", "StartTick", "StartMeasure", "Links", "EndEventsToClose", "EndCadClose" },
            chains.Select(c => new object?[]
            { c.File, c.Mode, c.FirstA.E.Start, c.FirstA.Measure, c.Links, c.LastB.EventsToClose, c.LastB.CadClose }));

        static object? Nan(double d) => double.IsNaN(d) ? null : d;
    }

    static void Csv(string name, string[] header, IEnumerable<object?[]> rows)
    {
        string path = Path.Combine(CorpusPaths.ResultsDir, name);
        using var w = new StreamWriter(path);
        w.WriteLine(string.Join(",", header));
        foreach (var row in rows)
            w.WriteLine(string.Join(",", row.Select(o =>
            {
                string s = o switch
                {
                    null => "",
                    double d => d.ToString("0.###"),
                    bool b => b ? "True" : "False",
                    _ => o.ToString() ?? "",
                };
                return s.Contains(',') || s.Contains('"') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
            })));
        Console.WriteLine($"  wrote {name}");
    }
}
