using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using PA = PalestrinaAnalysis;

namespace Zylafaun.Tests;

/// <summary>
/// Scratch probe, run by hand (SOLO_PROBE_OUT set), his question of 2026-11-02 ("the
/// solo passages seem rather more common than the parts of the opus I've seen. Are you
/// sure they're justified?"): how often, and for how long, exactly ONE voice sounds —
/// in the corpus (SOLO_PROBE_CORPUS = the corpus root; all movements and the four-voice
/// ones apart), in his saved Asset Testing runs (SOLO_PROBE_RECORDS = the Asset Testing
/// folder), and in fresh pieces composed by the agent his newest record carries
/// (SOLO_PROBE_SEEDS, default 12; SOLO_PROBE_SECONDS per piece, default 60). A
/// one-voice stretch is a maximal span over which the number of sounding voices is
/// exactly one; the opening solo (from the first onset to the second voice's entry) is
/// counted apart from the interior ones. Two-voice time is reported beside it.
/// </summary>
public partial class SoloStretchProbe
{
    private sealed class PieceStats
    {
        public double TotalSemibreves;
        public double OneVoiceSemibreves;
        public double TwoVoiceSemibreves;
        public double OpeningSolo = -1;              // −1 = the piece opens with two or more voices
        public readonly List<double> Interior = new(); // lengths in semibreves
    }

    /// <summary>The sweep: each voice's sounding spans (abutting notes merged), then the
    /// count of sounding voices along the timeline.</summary>
    private static PieceStats Measure(IReadOnlyList<List<(long Start, long End)>> voices, double semibreve)
    {
        var stats = new PieceStats();
        var events = new List<(long Tick, int Delta)>();
        long first = long.MaxValue, last = long.MinValue;
        foreach (var voice in voices)
        {
            long spanStart = -1, spanEnd = -1;
            foreach (var (s, e) in voice.OrderBy(n => n.Start))
            {
                if (e <= s) continue;
                if (spanStart < 0) { spanStart = s; spanEnd = e; continue; }
                if (s <= spanEnd) { spanEnd = Math.Max(spanEnd, e); continue; }
                events.Add((spanStart, +1)); events.Add((spanEnd, -1));
                spanStart = s; spanEnd = e;
            }
            if (spanStart >= 0) { events.Add((spanStart, +1)); events.Add((spanEnd, -1)); }
        }
        if (events.Count == 0) return stats;
        foreach (var (t, _) in events) { first = Math.Min(first, t); last = Math.Max(last, t); }
        stats.TotalSemibreves = (last - first) / semibreve;

        // Ends before starts at the same tick, so an abutting change of voice does not
        // read as a moment of two.
        var ordered = events.OrderBy(e => e.Tick).ThenBy(e => e.Delta).ToList();
        int sounding = 0;
        long stretchStart = -1;
        bool stretchOpensThePiece = false;
        for (int i = 0; i < ordered.Count; i++)
        {
            long tick = ordered[i].Tick;
            sounding += ordered[i].Delta;
            // Apply every event at this tick before reading the count.
            while (i + 1 < ordered.Count && ordered[i + 1].Tick == tick) { i++; sounding += ordered[i].Delta; }
            long next = i + 1 < ordered.Count ? ordered[i + 1].Tick : tick;
            double seg = (next - tick) / semibreve;
            if (sounding == 2) stats.TwoVoiceSemibreves += seg;
            if (sounding == 1)
            {
                stats.OneVoiceSemibreves += seg;
                if (stretchStart < 0) { stretchStart = tick; stretchOpensThePiece = tick == first; }
            }
            else if (stretchStart >= 0)
            {
                double len = (tick - stretchStart) / semibreve;
                if (stretchOpensThePiece) stats.OpeningSolo = len; else stats.Interior.Add(len);
                stretchStart = -1;
            }
        }
        if (stretchStart >= 0)
        {
            double len = (last - stretchStart) / semibreve;
            if (stretchOpensThePiece) stats.OpeningSolo = len; else stats.Interior.Add(len);
        }
        if (stats.OpeningSolo < 0) stats.OpeningSolo = 0;
        return stats;
    }

    private sealed class Group
    {
        public readonly string Name;
        public readonly List<PieceStats> Pieces = new();
        public Group(string name) => Name = name;

        public string Row()
        {
            double total = Pieces.Sum(p => p.TotalSemibreves);
            if (total <= 0) return $"| {Name} | 0 | | | | | | | | |";
            var interior = Pieces.SelectMany(p => p.Interior).OrderBy(x => x).ToList();
            double per100 = interior.Count * 100.0 / total;
            double long2 = interior.Count(x => x >= 2) * 100.0 / total;
            double long4 = interior.Count(x => x >= 4) * 100.0 / total;
            double median = interior.Count == 0 ? 0 : interior[interior.Count / 2];
            double mean = interior.Count == 0 ? 0 : interior.Average();
            double max = interior.Count == 0 ? 0 : interior[^1];
            double opening = Pieces.Average(p => p.OpeningSolo);
            int opens = Pieces.Count(p => p.OpeningSolo > 0);
            return $"| {Name} | {Pieces.Count} | {total:0} | {Pieces.Sum(p => p.OneVoiceSemibreves) * 100 / total:0.0}% "
                + $"| {Pieces.Sum(p => p.TwoVoiceSemibreves) * 100 / total:0.0}% | {opens * 100.0 / Pieces.Count:0}% / {opening:0.0} "
                + $"| {per100:0.00} | {mean:0.0} / {median:0.0} / {max:0.0} | {long2:0.00} | {long4:0.00} |";
        }
    }

    private const string Header =
        "| pieces | n | semibreves | one-voice time | two-voice time | pieces opening solo / mean opening length (sb) "
        + "| interior solos per 100 sb | interior length mean / median / max (sb) | interior ≥ 2 sb per 100 | interior ≥ 4 sb per 100 |\n"
        + "|---|---|---|---|---|---|---|---|---|---|";

    /// <summary>One piece as the probes read it: each voice's notes as (start, end), and the
    /// length of a semibreve in the piece's own ticks.</summary>
    private sealed record ProbePiece(string Source, List<List<(long Start, long End)>> Voices, double Semibreve,
        JointVoiceSearchRequest? Request = null);

    /// <summary>The three sources, read once: the corpus ("corpus"), his saved Asset Testing
    /// runs ("saved"), and fresh pieces from the agent his newest record carries ("fresh").</summary>
    private static List<ProbePiece> CollectPieces(
        string? corpusRoot, string? recordsDir, int seeds, int seconds, List<string> failures)
    {
        var pieces = new List<ProbePiece>();
        if (!string.IsNullOrEmpty(corpusRoot))
            foreach (var mov in PA.CorpusLoader.LoadAll(corpusRoot))
                pieces.Add(new ProbePiece("corpus",
                    mov.Voices.Select(v => v.Notes.Select(x => (x.OnTick, x.OffTick)).ToList()).ToList(),
                    PA.NoteValue.Semibreve));

        double semibreve = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        CounterpointStyleAgentDefinition? agent = null;
        if (!string.IsNullOrEmpty(recordsDir))
        {
            foreach (var record in new AssetTestingRegistry(recordsDir).GetAll())
            {
                var composition = AuditCompositionFileStore.Instance.Recall(record.Composition, record.Name);
                if (composition is null) continue;
                var voices = new List<List<(long, long)>>();
                foreach (var meta in composition.ChannelMetadata.Values.OrderBy(m => m.ChannelIndex))
                {
                    if (!meta.IsSurface) continue;
                    var notes = new List<(long, long)>();
                    foreach (var measure in composition.Measures)
                    {
                        var bar = measure.GetChannelBar(meta.ChannelIndex);
                        if (bar is null) continue;
                        foreach (var e in bar.Events)
                            if (e is ZyNote note && (note.MetricChronons ?? 0UL) > 0UL)
                                notes.Add(((long)note.AbsoluteStartTime, (long)(note.AbsoluteStartTime + note.MetricChronons!.Value)));
                    }
                    if (notes.Count > 0) voices.Add(notes);
                }
                pieces.Add(new ProbePiece("saved", voices, semibreve));
                agent ??= record.Agent?.ToDefinition();
            }
        }

        if (seeds > 0 && agent is not null)
        {
            var savedPlan = CounterpointPlanSettings.Current;
            if (agent.PlanSettings is { } plan) CounterpointPlanSettings.Current = plan;
            // SOLO_PROBE_SINGTHROUGH=off: the C20 rest over the whole entry
            // delay, for the before side of the C107 measurement. Set on the
            // agent itself: the deployment puts the agent's plan settings in
            // force (C67), over whatever the caller set.
            if (Environment.GetEnvironmentVariable("SOLO_PROBE_SINGTHROUGH") == "off")
            {
                var current = agent.PlanSettings ?? CounterpointPlanSettings.Current;
                agent = agent with
                {
                    PlanSettings = current with { Imitation = current.Imitation with { SingThroughEntryDelay = false } },
                };
                CounterpointPlanSettings.Current = agent.PlanSettings!;
            }
            // SOLO_PROBE_ENTRIES=all: every voice enters every point, the late
            // ones paired (the before side of the C108 measurement).
            if (Environment.GetEnvironmentVariable("SOLO_PROBE_ENTRIES") == "all")
            {
                var current = agent.PlanSettings ?? CounterpointPlanSettings.Current;
                agent = agent with
                {
                    PlanSettings = current with { Imitation = current.Imitation with { CorpusEntryCount = false } },
                };
                CounterpointPlanSettings.Current = agent.PlanSettings!;
            }
            // SOLO_PROBE_POINTS=n: the form draws n points (the piece's length).
            if (int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_POINTS"), out int formPoints) && formPoints > 0)
            {
                var current = agent.PlanSettings ?? CounterpointPlanSettings.Current;
                agent = agent with { PlanSettings = current with { FormPointCount = formPoints } };
                CounterpointPlanSettings.Current = agent.PlanSettings!;
            }
            // The hot-spot advisor's test (2026-11-06, his "We can use that option
            // as our test, since the user should be involved in changing the
            // Cantus Firmus"): SOLO_PROBE_ADHERENCE=n sets the C.F. adherence (100 =
            // the chant as a true cantus firmus, a fixed sounding voice);
            // SOLO_PROBE_CFANSWER=accept|decline answers every suggested change to
            // the given line, and records each offer. C125 (2026-11-09): the
            // adherence value is gone; 100 means the Cantus firmus approach,
            // anything else Chant paraphrase.
            if (int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_ADHERENCE"), out int adherenceOverride))
            {
                var current = agent.PlanSettings ?? CounterpointPlanSettings.Current;
                agent = agent with
                {
                    PlanSettings = current with
                    {
                        SoggettoSource = adherenceOverride >= 100
                            ? SoggettoSourceApproach.CantusFirmus
                            : SoggettoSourceApproach.ChantParaphrase,
                    },
                };
                CounterpointPlanSettings.Current = agent.PlanSettings!;
            }
            failures.Add($"(Soggetto source: {CounterpointPlanSettings.Current.SoggettoSource})");
            // C119: SOLO_PROBE_CFOCTAVE=off leaves a given cantus firmus at the
            // extractor's pitch (the before side).
            MultiVoiceComposer.ProbeCantusFirmusOctaveOff = Environment.GetEnvironmentVariable("SOLO_PROBE_CFOCTAVE") == "off";
            MultiVoiceComposer.ProbeGivenChantPartWindowsOff = Environment.GetEnvironmentVariable("SOLO_PROBE_CFWINDOWS") == "off";
            MultiVoiceComposer.ProbeGivenChantTenorFromFinal = Environment.GetEnvironmentVariable("SOLO_PROBE_CFWINDOWS") == "final";
            // SOLO_PROBE_CFPLACE=lowest|edges: how the other parts' windows are placed
            // against a given chant that is the tenor (C120 second amendment: by
            // default each range's middle against the chant's middle).
            MultiVoiceComposer.ProbeGivenChantPlacement = Environment.GetEnvironmentVariable("SOLO_PROBE_CFPLACE") is "lowest" or "edges"
                ? Environment.GetEnvironmentVariable("SOLO_PROBE_CFPLACE") : null;
            failures.Add($"(the other parts placed against a given chant that is the tenor: {MultiVoiceComposer.ProbeGivenChantPlacement ?? "production (each range's middle against the chant's middle, C120 second amendment)"})");
            failures.Add($"(with the chant given, the free voices take their parts' compasses, C119: {!MultiVoiceComposer.ProbeGivenChantPartWindowsOff})");
            failures.Add($"(a given cantus firmus moved into its part's octave, C119: {!MultiVoiceComposer.ProbeCantusFirmusOctaveOff})");
            string? cfAnswer = Environment.GetEnvironmentVariable("SOLO_PROBE_CFANSWER");
            if (cfAnswer is "accept" or "decline")
            {
                bool accept = cfAnswer == "accept";
                Zylafaun.Services.Generators.Counterpoint.CantusToneNegotiation.Handler = s =>
                {
                    CfOffers.Add((ProbeSeed, s, accept));
                    return accept;
                };
            }
            failures.Add($"(suggested changes to the given line: {(cfAnswer is "accept" ? "all accepted inside the run" : cfAnswer is "decline" ? "all declined, counted" : cfAnswer is "redeploy" ? "all accepted by composing the seed again, as the Studio did before C123" : cfAnswer is "continue" ? "all accepted, each continuing from the bar before the changed note with the music before it kept, as the Studio does (C123)" : cfAnswer is "stretch" ? "all accepted; each continuation writes the changed bar and two more and stops, every stretch approved and continued from (C124)" : "no handler: returned with the dead end, not taken")})");
            failures.Add($"(form points: {CounterpointPlanSettings.Current.FormPointCount})");
            failures.Add($"(imitation options in force: {CounterpointPlanSettings.Current.Imitation})");
            // SOLO_PROBE_BRIDGES=2: the C34 even draw of one or two bridges per
            // seam, for the before side of the C107 bridge measurement.
            if (int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_BRIDGES"), out int bridges))
                MultiVoiceComposer.ProbeSeamOptions = Zylafaun.Services.Generators.Counterpoint.Texture
                    .SeamPlannerOptions.PracticeDefault with { MaxBridges = bridges };
            failures.Add($"(seam bridges at most: {(MultiVoiceComposer.ProbeSeamOptions ?? Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlannerOptions.PracticeDefault).MaxBridges})");
            // SOLO_PROBE_SPANS=on / off: points of several cadences (C109,
            // off by default since its first amendment) or one cadence per
            // point.
            if (Environment.GetEnvironmentVariable("SOLO_PROBE_SPANS") is "on" or "off")
                MultiVoiceComposer.ProbeFormOptions = Zylafaun.Services.Generators.Counterpoint.Form
                    .FormPlannerOptions.PracticeDefault with
                    { CorpusPointSpans = Environment.GetEnvironmentVariable("SOLO_PROBE_SPANS") == "on" };
            failures.Add($"(points span cadences: {(MultiVoiceComposer.ProbeFormOptions ?? Zylafaun.Services.Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault).CorpusPointSpans})");
            // SOLO_PROBE_TABLE=old: the cadence-distance table C112 replaced
            // (p10 1, median 4, p90 12, max 34 — half the corpus's structural
            // spacing), the before side of the C112 measurement.
            if (Environment.GetEnvironmentVariable("SOLO_PROBE_TABLE") == "old")
                MultiVoiceComposer.ProbeFormOptions = (MultiVoiceComposer.ProbeFormOptions
                    ?? Zylafaun.Services.Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault)
                    with
                    {
                        Form = Zylafaun.Services.Generators.Counterpoint.PalestrinaCorpusProfiles.Form with
                        {
                            PointLengthWeights = new (int, int)[]
                            {
                                (1, 20), (2, 28), (3, 28), (4, 28), (5, 18), (6, 14), (7, 12),
                                (8, 10), (9, 8), (10, 6), (11, 4), (12, 6), (13, 4), (14, 4),
                                (15, 3), (16, 3), (20, 2), (28, 1), (34, 1),
                            },
                        },
                    };
            failures.Add($"(cadence-distance table: {(Environment.GetEnvironmentVariable("SOLO_PROBE_TABLE") == "old" ? "the old half-scale one" : "C112, the corpus's structural spacing")})");
            // SOLO_PROBE_CLEAR=off: the cadences inside points and the
            // statements as drawn, clash or not (the before side of the C111
            // measurement; the reach probe reads the drawn plan this way).
            if (Environment.GetEnvironmentVariable("SOLO_PROBE_CLEAR") == "off")
                MultiVoiceComposer.ProbeFormOptions = (MultiVoiceComposer.ProbeFormOptions
                    ?? Zylafaun.Services.Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault)
                    with { ClearInnerCadencesOfSoggetto = false };
            failures.Add($"(inner cadences cleared of the soggetto, C111: {(MultiVoiceComposer.ProbeFormOptions ?? Zylafaun.Services.Generators.Counterpoint.Form.FormPlannerOptions.PracticeDefault).ClearInnerCadencesOfSoggetto})");
            // SOLO_PROBE_STRETCH=one: the new points' entries and lengths, but
            // no cadence inside a point.
            Zylafaun.Services.Generators.Counterpoint.Form.FormPlanner.ProbeOneStretchPerPoint =
                Environment.GetEnvironmentVariable("SOLO_PROBE_STRETCH") == "one";
            failures.Add($"(one stretch per point: {Zylafaun.Services.Generators.Counterpoint.Form.FormPlanner.ProbeOneStretchPerPoint})");
            // SOLO_PROBE_CLOSES=consonant: a close dissonant against a soggetto
            // tone at its arrival takes another degree.
            MultiVoiceComposer.ProbeConsonantCloses = Environment.GetEnvironmentVariable("SOLO_PROBE_CLOSES") == "consonant";
            failures.Add($"(dissonant closes re-chosen: {MultiVoiceComposer.ProbeConsonantCloses})");
            // SOLO_PROBE_RESOLUTION=off: the striking voice at a suspension's
            // resolution unjudged (the before side of the C113 cost measurement).
            bool resolutionOff = Environment.GetEnvironmentVariable("SOLO_PROBE_RESOLUTION") == "off";
            failures.Add($"(the striking voice at the resolution judged, C113: {!resolutionOff})");
            // SOLO_PROBE_EXIT=off: the struck dissonance's exit at a held note's
            // end unjudged (the before side of the C114 cost measurement).
            bool exitOff = Environment.GetEnvironmentVariable("SOLO_PROBE_EXIT") == "off";
            failures.Add($"(the struck dissonance's exit at a held note's end judged, C114: {!exitOff})");
            // SOLO_PROBE_PREVREF=off: the grammar's previous reference read as the
            // partner's previous NOTE, as before C114 (the before side of its cost).
            bool prevRefOff = Environment.GetEnvironmentVariable("SOLO_PROBE_PREVREF") == "off";
            failures.Add($"(the previous reference read as the partner's pitch at this voice's previous onset, C114: {!prevRefOff})");
            // SOLO_PROBE_NEXTREF=off: the suspension lookahead's next reference read as the
            // partner's next NOTE, as before C115 (the before side of its cost).
            bool nextRefOff = Environment.GetEnvironmentVariable("SOLO_PROBE_NEXTREF") == "off";
            failures.Add($"(the next reference read as the partner's pitch at this voice's next onset, C115: {!nextRefOff})");
            // C120: SOLO_PROBE_CFSIDE=on|off forces the side rule against a sounding
            // cantus firmus (C9-28) on or off, whatever the request says;
            // SOLO_PROBE_CROSSPRICE=top,inner,bottom sets the crossing prices.
            bool? cantusSideRule = Environment.GetEnvironmentVariable("SOLO_PROBE_CFSIDE") switch
            { "on" => true, "off" => false, _ => null };
            failures.Add($"(each voice kept to its side of a sounding cantus firmus, C9-28: {(cantusSideRule is bool kept ? kept.ToString() : "the request's own (C120: lifted where the parts' compasses are drawn around a given chant)")})");
            double[]? crossPrices = Environment.GetEnvironmentVariable("SOLO_PROBE_CROSSPRICE") is { Length: > 0 } cpText
                ? cpText.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray()
                : null;
            failures.Add($"(the cantus crossing prices top / inner / bottom, C120: {(crossPrices is null ? "the style's own" : string.Join(" / ", crossPrices))})");
            // C120 first amendment: SOLO_PROBE_UNISONPRICE=top,inner,bottom sets the
            // prices of the unison with the cantus.
            double[]? unisonPrices = Environment.GetEnvironmentVariable("SOLO_PROBE_UNISONPRICE") is { Length: > 0 } upText
                ? upText.Split(',').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray()
                : null;
            failures.Add($"(the cantus unison prices top / inner / bottom, C120 first amendment: {(unisonPrices is null ? "the style's own" : string.Join(" / ", unisonPrices))})");
            // SOLO_PROBE_PLANUNISON=off: no soggetto tone planned in unison with the
            // sounding chant (the diagnosis of the unison price's plateau).
            bool plannedUnisonRefused = Environment.GetEnvironmentVariable("SOLO_PROBE_PLANUNISON") == "off";
            failures.Add($"(a soggetto tone may be planned in unison with the sounding chant: {!plannedUnisonRefused})");
            // SOLO_PROBE_REFUSE=none: the Palestrina preset's refused devices (C115) lifted;
            // SOLO_PROBE_RUN=off: the crotchet run preference (C115) at 0 — the before side.
            bool refuseNone = Environment.GetEnvironmentVariable("SOLO_PROBE_REFUSE") == "none";
            string runEnv = Environment.GetEnvironmentVariable("SOLO_PROBE_RUN") ?? "";
            bool runOff = runEnv == "off";
            double? runValue = runOff ? 0.0
                : double.TryParse(runEnv, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double rv) ? rv : null;
            failures.Add($"(the preset's refused devices in force, C115: {!refuseNone}; the crotchet run preference, C115: {(runValue is double rvv ? rvv.ToString("0.#") : "the style's own")})");
            IReadOnlySet<string>? refusedOverride = refuseNone ? new HashSet<string>() : null;
            JointVoiceSearchEngine.ProbeCrotchetRunPreference = runValue;
            // SOLO_PROBE_SHAPE: the engine's probe-only voice order (0 = production: the
            // top voice whole, the bottom whole, then the inner voices together; 1 = the
            // outer pair together from the start; 2 = every free voice together in one
            // pass; 3 = the top voice whole, then every other voice together).
            int shape = int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_SHAPE"), out int sh) ? sh : 0;
            JointVoiceSearchEngine.ProbePhaseShape = shape;
            failures.Add($"(voice order, the engine's probe shape: {shape})");
            // 2026-11-07, the all-together diagnosis: SOLO_PROBE_JOINTRETRY=on gives
            // the all-together phase the rebuild ladder's fresh tries;
            // SOLO_PROBE_BUDGET=x multiplies the per-phrase placement budget.
            JointVoiceSearchEngine.ProbeJointRetries = Environment.GetEnvironmentVariable("SOLO_PROBE_JOINTRETRY") == "on";
            JointVoiceSearchEngine.ProbePhraseBudgetScale =
                double.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_BUDGET"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double budgetScale)
                && budgetScale > 0 ? budgetScale : 1.0;
            JointVoiceSearchEngine.ProbeMaxAttempts =
                int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_ATTEMPTS"), out int attempts) && attempts > 0 ? attempts : 0;
            UnisonWhyOn = Environment.GetEnvironmentVariable("SOLO_PROBE_UNISONWHY") == "1";
            // SOLO_PROBE_INNERUNISON=refuse: the inner voice above the cantus refuses
            // the cantus's pitch at its attack (2026-11-07).
            JointVoiceSearchEngine.ProbeInnerCantusUnisonRefused = Environment.GetEnvironmentVariable("SOLO_PROBE_INNERUNISON") is "refuse" or "forced-only";
            JointVoiceSearchEngine.ProbeInnerCantusUnisonOnlyIfForced = Environment.GetEnvironmentVariable("SOLO_PROBE_INNERUNISON") == "forced-only";
            JointVoiceSearchEngine.ProbeInnerCantusUnisonRefuseShare =
                double.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_INNERUNISONSHARE"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double refuseShare)
                ? refuseShare : 1.0;
            failures.Add($"(share of decisions the refusal applies at: {JointVoiceSearchEngine.ProbeInnerCantusUnisonRefuseShare:0.##})");
            failures.Add($"(the inner voice above the cantus refuses the cantus's pitch: {JointVoiceSearchEngine.ProbeInnerCantusUnisonRefused}; except where it is the only legal note: {JointVoiceSearchEngine.ProbeInnerCantusUnisonOnlyIfForced})");
            InnerAboveUnisons.Clear();
            InnerAboveAttackTopGaps.Clear();
            ContinueChecks.Clear();
            failures.Add($"(the all-together phase retried with fresh tries: {JointVoiceSearchEngine.ProbeJointRetries}; the per-phrase work budget times {JointVoiceSearchEngine.ProbePhraseBudgetScale:0.##}; attempts {(JointVoiceSearchEngine.ProbeMaxAttempts > 0 ? JointVoiceSearchEngine.ProbeMaxAttempts.ToString() : "the engine's own")})");
            // SOLO_PROBE_RETOUCH / SOLO_PROBE_PEAKSTEP (2026-11-05): the two peak terms of
            // the melodic profile on the app's path; unset = the style's own.
            JointVoiceSearchEngine.ProbePeakRetouchPrice =
                double.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_RETOUCH"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double retouch)
                ? retouch : null;
            JointVoiceSearchEngine.ProbePeakDepartureStepPreference =
                double.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_PEAKSTEP"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double peakStep)
                ? peakStep : null;
            failures.Add($"(the peak retouch price: {(JointVoiceSearchEngine.ProbePeakRetouchPrice is double rp ? rp.ToString("0.#") : "the style's own")}; the peak departure step preference: {(JointVoiceSearchEngine.ProbePeakDepartureStepPreference is double pp ? pp.ToString("0.#") : "the style's own")})");
            // SOLO_PROBE_PINLICENCE=on (2026-11-05): the future-pin gate prices a
            // licensable clash instead of refusing it.
            JointVoiceSearchEngine.ProbeFuturePinLicence = Environment.GetEnvironmentVariable("SOLO_PROBE_PINLICENCE") == "on";
            failures.Add($"(the future-pin gate licences a step-entered short clash: {JointVoiceSearchEngine.ProbeFuturePinLicence})");
            // SOLO_PROBE_THIRD (2026-11-05): the third-skip's price; unset = the style's own.
            JointVoiceSearchEngine.ProbeThirdSkipPrice =
                double.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_THIRD"),
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double thirdPrice)
                ? thirdPrice : null;
            failures.Add($"(the third-skip price: {(JointVoiceSearchEngine.ProbeThirdSkipPrice is double tsp ? tsp.ToString("0.#") : "the style's own")})");
            var console = Console.Out;
            Console.SetOut(TextWriter.Null);
            // SOLO_PROBE_THREADS pieces composed at once (default one per seed, at
            // most 32); the request hook is per thread, so each seed reads its own.
            int threads = int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_THREADS"), out int th) && th > 0
                ? th : Math.Min(seeds, 32);
            var fresh = new ProbePiece?[seeds + 1];
            var failed = new string?[seeds + 1];
            try
            {
                System.Threading.Tasks.Parallel.For(1, seeds + 1,
                    new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = threads },
                    seed =>
                    {
                        JointVoiceSearchRequest? lastRequest = null;
                        JointVoiceSearchRequest? firstRequest = null;
                        JointVoiceSearchEngine.ProbeAgentAtResolutionOff = resolutionOff;
                        JointVoiceSearchEngine.ProbeStrikeExitOff = exitOff;
                        JointVoiceSearchEngine.ProbePrevReferenceOff = prevRefOff;
                        JointVoiceSearchEngine.ProbeNextReferenceOff = nextRefOff;
                        JointVoiceSearchEngine.ProbeCantusSideRule = cantusSideRule;
                        JointVoiceSearchEngine.ProbeCantusCrossingPrice = crossPrices;
                        JointVoiceSearchEngine.ProbeCantusUnisonPrice = unisonPrices;
                        Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanner.ProbePlannedUnisonRefused = plannedUnisonRefused;
                        CounterpointStyleAgentDefinition.ProbeRefusedDevices = refusedOverride;
                        ProbeSeed = seed; // the seed a suggested change to the given line belongs to
                        // C123: each request's kept boundary (the given note the
                        // search starts at; "whole" = nothing kept), per deployment.
                        var keptTrail = new List<string>();
                        MultiVoiceComposer.ProbeRequestBuilt = r =>
                        {
                            lastRequest = r; firstRequest ??= r;
                            keptTrail.Add(r.Kept is { } k ? $"g{k.BeforeGivenIndex + 1}" : "whole");
                        };
                        MultiVoiceComposer.ProbeFormPlanBuilt = fp => FormPlans[seed] = fp;
                        // The C109 slowdown: every solve attempt's outcome and
                        // when it came, from the seed's start.
                        var clock = System.Diagnostics.Stopwatch.StartNew();
                        var outcomes = new List<(double Seconds, JointVoiceSearchResult Outcome)>();
                        MultiVoiceComposer.ProbeSearchOutcome = o => outcomes.Add((clock.Elapsed.TotalSeconds, o));
                        MultiVoiceComposer.ProbeClosesRetuned = (n, u) => Retunes.Add((n, u));
                        MultiVoiceComposer.ProbeInnerCadencesFitted = s => Fits.Add(s);
                        MultiVoiceComposer.ProbeStatementsEnded = (e, l) => Ended.Add((e, l));
                        // 2026-11-04: how far each cadence inside a point must
                        // move to clear the soggetto (the first attempt only).
                        if (ReachProbeOn)
                            MultiVoiceComposer.ProbeCadenceMoveContext = ctx =>
                            {
                                if (Reach.ContainsKey(seed)) return;
                                try { Reach[seed] = MeasureReach(ctx); }
                                catch (Exception ex) { ReachErrors[seed] = ex.GetType().Name + ": " + ex.Message; }
                            };
                        bool solved = false;
                        try
                        {
                            // SOLO_PROBE_CFANSWER=redeploy (C118, the app's own path since
                            // the Notation advisor): a dead end's suggested change to the
                            // given line is accepted by composing the seed AGAIN with it,
                            // as the Studio does, up to eight changes per seed.
                            var acceptedChanges = new List<Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion>();
                            CounterpointAgentDeployment.DeploymentResult result;
                            // 2026-11-07 (SOLO_PROBE_UNISONWHY=1): the search's trace, for
                            // why the voice next above strikes the cantus's pitch.
                            SearchTraceRecorder? unisonTrace = null;
                            // C123 (SOLO_PROBE_CFANSWER=continue): each accepted change
                            // continues from the bar before the changed note with the
                            // dead end's music kept, as the Studio does; the kept notes
                            // are checked against the next result.
                            ContinueAfterChange? continueFrom = null;
                            JointVoiceSearchDeadEnd? lastDeadForContinue = null;
                            // C124 (SOLO_PROBE_CFANSWER=stretch): each accepted change writes
                            // the changed bar and two more and stops; the probe approves every
                            // stretch and the search goes on from it, as the Studio does when
                            // the user approves. The approved music is checked against the
                            // next result.
                            Zylafaun.Services.Composing.MultiVoicePiece? stretchBefore = null;
                            long approvedUntil = 0;
                            int stretches = 0;
                            var clockContinue = System.Diagnostics.Stopwatch.StartNew();
                            while (true)
                            {
                                unisonTrace = UnisonWhyOn ? new SearchTraceRecorder() : null;
                                var keptAsked = continueFrom;
                                var deadBefore = keptAsked is null ? null : lastDeadForContinue;
                                var approvedBefore = keptAsked is { BackUp: false } ? stretchBefore : null;
                                keptTrail.Clear();
                                result = CounterpointAgentDeployment.Deploy(
                                    new InMemoryBlackboard(), agent, seed, null, new GregorianCantusFirmusCommissioner(),
                                    traceRecorder: unisonTrace,
                                    timeGovernor: new SearchTimeGovernor(System.TimeSpan.FromSeconds(seconds), _ => false),
                                    captureAnnotations: false,
                                    givenToneChanges: acceptedChanges.ToArray(),
                                    continueAfterChange: keptAsked);
                                if (keptAsked is not null && approvedBefore is not null)
                                    ContinueChecks.Add(CheckApproved(seed, approvedBefore, keptAsked.ChangedNoteStart, result, clockContinue.Elapsed.TotalSeconds)
                                        + $"; searches started at {string.Join(", ", keptTrail)}");
                                else if (keptAsked is not null && deadBefore is not null)
                                    ContinueChecks.Add(CheckKept(seed, deadBefore, keptAsked, result, clockContinue.Elapsed.TotalSeconds)
                                        + $"; searches started at {string.Join(", ", keptTrail)}");
                                if (cfAnswer is "redeploy" or "continue" or "stretch" && !result.Success
                                    && result.GivenToneSuggestion is { } offered && acceptedChanges.Count < 8)
                                {
                                    CfOffers.Add((seed, offered, true));
                                    acceptedChanges.Add(offered);
                                    int previewBars = cfAnswer == "stretch" ? 2 : 0;
                                    if (offered.StartChronons < approvedUntil) approvedUntil = 0;
                                    if (cfAnswer is "continue" or "stretch" && result.DeadEnd is { KeptVoices: { Count: > 0 } keptVoices } deadNow)
                                    {
                                        continueFrom = new ContinueAfterChange(keptVoices, offered.StartChronons, deadNow.SeamPlansDropped,
                                            PreviewBars: previewBars, BackUp: true, ApprovedUntilChronons: approvedUntil);
                                        lastDeadForContinue = deadNow;
                                    }
                                    else if (cfAnswer == "stretch")
                                    {
                                        continueFrom = new ContinueAfterChange(System.Array.Empty<KeptVoice?>(), offered.StartChronons,
                                            result.DeadEnd?.SeamPlansDropped ?? false, PreviewBars: previewBars, BackUp: true,
                                            ApprovedUntilChronons: approvedUntil);
                                        lastDeadForContinue = null;
                                    }
                                    else continueFrom = null;
                                    stretchBefore = null;
                                    clockContinue.Restart();
                                    continue;
                                }
                                if (cfAnswer == "stretch" && result.Success && result.Piece is { } stretchPiece
                                    && result.WrittenUntilChronons is long until && stretches < 60)
                                {
                                    // The Studio's "Approve and continue".
                                    stretches++;
                                    approvedUntil = until;
                                    stretchBefore = stretchPiece;
                                    lastDeadForContinue = null;
                                    continueFrom = result.KeptVoices is { Count: > 0 } kept && kept.Any(v => v is not null)
                                        ? new ContinueAfterChange(kept, until, result.SeamPlansDropped,
                                            PreviewBars: 0, BackUp: false, ApprovedUntilChronons: until)
                                        : null;
                                    clockContinue.Restart();
                                    continue;
                                }
                                break;
                            }
                            if (!result.Success || result.Piece is not { } piece)
                            {
                                // C109: where the search died — its phrase, whether
                                // that phrase's cadence lies inside a point (no
                                // point starts in the phrase after it), how far
                                // before the phrase's end, and the phrase's
                                // commonest refusals.
                                string where = "";
                                if (result.DeadEnd is { } de && lastRequest is { } rq && de.PhraseIndex >= 0 && de.PhraseIndex < rq.Phrases.Count)
                                {
                                    bool inner = de.PhraseIndex + 1 < rq.Phrases.Count
                                        && !(rq.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                                            .Any(pt => pt.Phrase == de.PhraseIndex + 1);
                                    double before = ((long)rq.Phrases[de.PhraseIndex].End - de.OnsetChronons) / semibreve;
                                    var top = de.Diagnostics.RefusalsByPhrase is { } byPhrase && byPhrase.TryGetValue(de.PhraseIndex, out var r)
                                        ? string.Join(", ", r.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key} {kv.Value}"))
                                        : "";
                                    var ph = rq.Phrases[de.PhraseIndex];
                                    var given = rq.FixedVoices[0].Events;
                                    string Sb(long t) => (t / (double)semibreve).ToString("0.#");
                                    var entriesHere = (rq.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                                        .SelectMany(pt => pt.Entries.Select(e => (pt, e)))
                                        .Where(x => x.e.EntryGivenIndex < given.Count
                                            && (ulong)given[x.e.EntryGivenIndex].StartChronons < ph.End
                                            && x.e.Pins.Any(pin => pin.GivenIndex < given.Count && (ulong)given[pin.GivenIndex].StartChronons >= ph.Start))
                                        .Select(x => $"slot{x.e.Slot}@{Sb(given[x.e.EntryGivenIndex].StartChronons)}({x.e.Pins.Count}p,r{x.e.RestMinims})");
                                    var cad = rq.CadencePlans?.FirstOrDefault(c => c.Phrase == de.PhraseIndex);
                                    // The frontier: how far the search got, and the
                                    // phrases with the most refusals (the mode ban,
                                    // background everywhere, left out).
                                    string hot = de.Diagnostics.RefusalsByPhrase is { } rbp
                                        ? string.Join(" | ", rbp.Select(kv => (kv.Key, Total: kv.Value.Where(x => x.Key != "mode-ban").Sum(x => x.Value), kv.Value))
                                            .OrderByDescending(x => x.Total).Take(3)
                                            .Select(x =>
                                            {
                                                bool xin = x.Key + 1 < rq.Phrases.Count
                                                    && !(rq.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>()).Any(pt => pt.Phrase == x.Key + 1);
                                                var xc = rq.CadencePlans?.FirstOrDefault(c => c.Phrase == x.Key);
                                                return $"ph{x.Key + 1}[{Sb((long)rq.Phrases[x.Key].Start)}-{Sb((long)rq.Phrases[x.Key].End)}]{(xin ? "in" : "end")} cad {(xc is null ? "none" : string.Join(",", xc.Voices.Select(v => v.Slot)))}: "
                                                    + string.Join(", ", x.Value.Where(r => r.Key != "mode-ban").OrderByDescending(r => r.Value).Take(3).Select(r => $"{r.Key} {r.Value}"));
                                            }))
                                        : "";
                                    where = $" seams crossed {de.Diagnostics.MaxSeamsCrossed}; hottest {hot};"
                                        + $" phrase {de.PhraseIndex + 1} of {rq.Phrases.Count} [{Sb((long)ph.Start)}-{Sb((long)ph.End)}] ({(inner ? "cadence inside a point" : "point's last cadence")}), "
                                        + $"died at {Sb(de.OnsetChronons)} ({before:0.0} sb before its end), {de.VoiceName}; entries {string.Join(" ", entriesHere)}; "
                                        + $"cadence voices {(cad is null ? "none" : string.Join(",", cad.Voices.Select(v => v.Slot)))}; {top}";
                                }
                                failed[seed] = $"seed {seed}: {result.DeadEnd?.Cause}{where}";
                                // The hot-spot advisor, S0 (2026-11-06): the final
                                // dead end's hot spot, and the fixed voices of the
                                // request (which of them sound, which are judged).
                                if (result.DeadEnd is { } hde)
                                    HotSpots[seed] = (hde, lastRequest?.FixedVoices
                                        .Select(fv => $"{fv.Name}{(fv.Sounding ? "" : " (silent scaffold)")}{(fv.JudgePairwise ? "" : " (not judged)")}")
                                        .ToList() ?? new List<string>());
                                return;
                            }
                            var voices = new List<List<(long, long)>>
                            {
                                piece.CantusFirmus.Select(e => (e.StartChronons, e.StartChronons + e.LengthChronons)).ToList(),
                            };
                            voices.AddRange(piece.Voices.Select(v => v.Events.Select(e => (e.StartChronons, e.StartChronons + e.LengthChronons)).ToList()));
                            fresh[seed] = new ProbePiece("fresh", voices, semibreve, lastRequest);
                            if (lastRequest is { } sideRq && sideRq.FixedVoices.Count > 0 && sideRq.FixedVoices[0].Sounding)
                            {
                                TallyCantusCrossings(piece);
                                if (unisonTrace is not null) ClassifyInnerAboveUnisons(piece, unisonTrace);
                            }
                            solved = true;
                        }
                        finally
                        {
                            Labor[seed] = new SeedLabor(clock.Elapsed.TotalSeconds, solved, outcomes, firstRequest);
                            JointVoiceSearchEngine.ProbeAgentAtResolutionOff = false;
                            JointVoiceSearchEngine.ProbeStrikeExitOff = false;
                            JointVoiceSearchEngine.ProbePrevReferenceOff = false;
                            JointVoiceSearchEngine.ProbeNextReferenceOff = false;
                            JointVoiceSearchEngine.ProbeCantusSideRule = null;
                            JointVoiceSearchEngine.ProbeCantusCrossingPrice = null;
                            JointVoiceSearchEngine.ProbeCantusUnisonPrice = null;
                            Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanner.ProbePlannedUnisonRefused = false;
                            CounterpointStyleAgentDefinition.ProbeRefusedDevices = null;
                            MultiVoiceComposer.ProbeRequestBuilt = null;
                            MultiVoiceComposer.ProbeFormPlanBuilt = null;
                            MultiVoiceComposer.ProbeSearchOutcome = null;
                            MultiVoiceComposer.ProbeClosesRetuned = null;
                            MultiVoiceComposer.ProbeCadenceMoveContext = null;
                            MultiVoiceComposer.ProbeInnerCadencesFitted = null;
                            MultiVoiceComposer.ProbeStatementsEnded = null;
                        }
                    });
            }
            finally
            {
                Console.SetOut(console);
                CounterpointPlanSettings.Current = savedPlan;
                Zylafaun.Services.Generators.Counterpoint.CantusToneNegotiation.Handler = null;
                MultiVoiceComposer.ProbeCantusFirmusOctaveOff = false;
                MultiVoiceComposer.ProbeGivenChantPartWindowsOff = false;
                MultiVoiceComposer.ProbeGivenChantTenorFromFinal = false;
                MultiVoiceComposer.ProbeGivenChantPlacement = null;
                MultiVoiceComposer.ProbeSeamOptions = null;
                MultiVoiceComposer.ProbeFormOptions = null;
                Zylafaun.Services.Generators.Counterpoint.Form.FormPlanner.ProbeOneStretchPerPoint = false;
                MultiVoiceComposer.ProbeConsonantCloses = false;
            }
            if (Retunes.Count > 0)
                failures.Add($"(closes re-chosen {Retunes.Sum(r => r.Retuned)}, left dissonant {Retunes.Sum(r => r.Unresolved)}, over {Retunes.Count} pieces)");
            if (Fits.Count > 0)
                failures.Add($"(C111 over {Fits.Count} pieces: cadences inside points {Fits.Sum(f => f.Interior)}, clashing {Fits.Sum(f => f.Clashing)}; "
                    + $"moved one semibreve {Fits.Sum(f => f.MovedOne)}, two {Fits.Sum(f => f.MovedTwo)}, three or more {Fits.Sum(f => f.MovedThreeOrMore)}, no place {Fits.Sum(f => f.Unmoved)}; "
                    + $"statements ended before the arrival {Ended.Sum(e => e.Ended)}, left clashing as the statement's first tone {Ended.Sum(e => e.Left)})");
            for (int seed = 1; seed <= seeds; seed++)
            {
                if (fresh[seed] is { } p) pieces.Add(p);
                if (failed[seed] is { } f) failures.Add(f);
            }
        }
        return pieces;
    }

    /// <summary>C109: each fresh seed's drawn form plan (the last attempt's).</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Zylafaun.Services.Generators.Counterpoint.Form.FormPlan> FormPlans = new();

    /// <summary>C109: what set each point's length — the point's length, its
    /// whole chant figure plus a close, and the entries' need — with the
    /// figure's notes in semibreves and the soggetto's lag.</summary>
    private static string FormPlanReport()
    {
        double w = (double)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var rows = new List<(int N, int L, int Figure, int Need, int Lag, int Tones, double FigureSb, bool Elides, bool Last)>();
        foreach (var plan in FormPlans.Values)
            for (int i = 0; i < plan.Points.Count; i++)
            {
                var pt = plan.Points[i];
                if (pt.Design is not { } d || pt.VoicesStating < 2) continue;
                long s = pt.Soggetto.CanonicalDurations.Sum();
                int figureSb = (int)Math.Ceiling(s / w);
                bool last = i == plan.Points.Count - 1;
                int need = (pt.EntryGaps is { Count: > 0 } eg ? eg.Sum() : (pt.VoicesStating - 1) * Math.Max(1, d.LagGivenNotes))
                    + (pt.ElidesIntoNext && !last ? 1
                        : Zylafaun.Services.Generators.Counterpoint.Imitation.SoggettoImitationDesign.NotesNeeded(d.HeadRhythm, Math.Min(4, pt.Soggetto.ToneCount)) + 3);
                rows.Add((pt.VoicesStating, (int)(pt.LengthChronons / (long)w), figureSb + 1,
                    need - pt.Soggetto.ToneCount + figureSb, d.LagGivenNotes, pt.Soggetto.ToneCount, s / w, pt.ElidesIntoNext, last));
            }
        string Med(IEnumerable<double> xs) { var a = xs.OrderBy(x => x).ToList(); return a.Count == 0 ? "-" : a[(a.Count - 1) / 2].ToString("0.#"); }
        var sb = new StringBuilder("Form plans (drawn, all seeds): ");
        foreach (var g in rows.GroupBy(r => r.N).OrderBy(g => g.Key))
            sb.Append($"{g.Key} voices n {g.Count()}: length {Med(g.Select(r => (double)r.L))}, whole figure + close {Med(g.Select(r => (double)r.Figure))}, "
                + $"entries' need {Med(g.Select(r => (double)r.Need))}, lag {Med(g.Select(r => (double)r.Lag))} notes; set by the figure {g.Count(r => r.L == r.Figure && r.Figure >= r.Need)}, by the need {g.Count(r => r.L == r.Need && r.Need > r.Figure)}. ");
        sb.Append($"Figures: tones median {Med(rows.Select(r => (double)r.Tones))}, length median {Med(rows.Select(r => r.FigureSb))} semibreves. ");
        // C110: the drawn gaps before the 2nd, 3rd, 4th entries, by voices stating.
        var gapRows = FormPlans.Values.SelectMany(p => p.Points).Where(pt => pt.EntryGaps is { Count: > 0 }).ToList();
        foreach (var g in gapRows.GroupBy(pt => pt.VoicesStating).OrderBy(g => g.Key))
            sb.Append($"Gaps, {g.Key} voices: "
                + string.Join(", ", Enumerable.Range(0, g.Key - 1).Select(k => Med(g.Where(pt => pt.EntryGaps!.Count > k).Select(pt => (double)pt.EntryGaps![k]))))
                + " (corpus four-part 2: 3; 3: 3, 4; 4: 2, 4, 4). ");
        return sb.ToString();
    }

    /// <summary>The hot-spot advisor, S0 (2026-11-06): every unsolved seed's
    /// final dead end — its hot spot, and the four candidate places of the
    /// 2026-11-05 plan's §4.1 in semibreves: (a) where backtracking ran out,
    /// (b) the deepest column placed, (c) the column whose decisions exhausted
    /// most, and the hot column (the most empty arrivals).</summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (JointVoiceSearchDeadEnd Dead, List<string> Fixed)> HotSpots = new();

    private static string HotSpotReport()
    {
        double w = (double)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        string Sb(long t) => t < 0 ? "-" : (t / w).ToString("0.#");
        var sb = new StringBuilder("## Hot spots of the unsolved seeds (the advisor's stage S0)\n\n");
        int withSpot = HotSpots.Count(kv => kv.Value.Dead.HotSpot is not null);
        int fixedInvolved = HotSpots.Count(kv => kv.Value.Dead.HotSpot is { InvolvesFixedVoice: true });
        sb.AppendLine($"{HotSpots.Count} unsolved; {withSpot} with a hot spot; a given (fixed) voice's tone among the obstacles in {fixedInvolved}.");
        sb.AppendLine();
        sb.AppendLine("| seed | cause | fixed voices | hot (sb) | ran out (a) | deepest (b) | exhausted most (c) | empty arrivals there / in phase |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var (seed, (d, fx)) in HotSpots.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value)))
        {
            var h = d.HotSpot;
            sb.AppendLine($"| {seed} | {d.Cause} | {string.Join(", ", fx)} | {(h is null ? "-" : Sb(h.StartChronons))} | {Sb(d.OnsetChronons)} | "
                + $"{(h is null ? "-" : Sb(h.DeepestChronons))} | {(h is null ? "-" : Sb(h.ExhaustionPeakChronons))} | "
                + $"{(h is null ? "-" : $"{h.EmptyArrivals} / {h.TotalEmptyArrivals}")} |");
        }
        sb.AppendLine();
        foreach (var (seed, (d, _)) in HotSpots.OrderBy(kv => kv.Key).Select(kv => (kv.Key, kv.Value)))
        {
            if (d.HotSpot is { } h) sb.AppendLine($"- seed {seed}: {h.Describe(10)}");
            // What the incomplete piece the user is shown holds (his 2026-11-06
            // "Complete score must be shown"): each free voice's notes and how far
            // they reach, in semibreves.
            if (d.PartialVoices is { } pv)
                sb.AppendLine($"  - the incomplete piece: " + string.Join("; ", pv.Select(v =>
                    $"{v.Slot.Name} {v.Events.Count} notes"
                    + (v.Events.Count > 0 ? $" to {Sb(v.Events[^1].StartChronons + v.Events[^1].LengthChronons)} sb" : ""))));
            else sb.AppendLine("  - no incomplete piece");
        }
        // Over every unsolved seed: the refusals at the hot columns, by gate
        // and by whose tone they were made against.
        var byGate = HotSpots.Values.Where(v => v.Dead.HotSpot is not null)
            .SelectMany(v => v.Dead.HotSpot!.Refusals)
            .GroupBy(r => (r.Reason, Against: r.PartnerName is null ? "own line / plan / sonority"
                : r.PartnerFixed ? "a fixed voice" : "an engine voice"))
            .Select(g => (g.Key, Count: g.Sum(r => r.Count)))
            .OrderByDescending(x => x.Count).ToList();
        long all = byGate.Sum(x => x.Count);
        sb.AppendLine();
        sb.AppendLine("| gate | against | pitch refusals | share |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var x in byGate)
            sb.AppendLine($"| {x.Key.Reason} | {x.Key.Against} | {x.Count} | {(all == 0 ? 0 : 100.0 * x.Count / all):0.0}% |");
        sb.AppendLine();
        sb.Append(CfOfferReport());
        sb.AppendLine();
        sb.Append(RegisterReport());
        sb.AppendLine();
        sb.Append(CantusCrossingReport());
        sb.AppendLine();
        sb.Append(InnerAboveReport());
        if (UnisonWhyOn) { sb.AppendLine(); sb.Append(InnerAboveUnisonReport()); }
        if (!ContinueChecks.IsEmpty) { sb.AppendLine(); sb.Append(ContinueReport()); }
        return sb.ToString();
    }

    /// <summary>His 2026-11-06 "Yes" to measuring how often the voice next above
    /// the cantus is given a window lying inside the cantus's range, against how
    /// far Palestrina's altus sits above his tenor (ambitus.csv, the 366
    /// four-voice movements with one tenor and one altus): per seed, that voice's
    /// window against the chant's lowest and highest tone, and, for the solved
    /// seeds, its sung median pitch against the chant's and its unison share.</summary>
    private static string InnerAboveReport()
    {
        var sb = new StringBuilder("## The voice next above the cantus, against the cantus (his altus against his tenor)\n\n");
        var rows = new List<(int Seed, int DLow, int DHigh, int ChantSpan, int WindowSpan, bool Solved)>();
        foreach (var (seed, labor) in Labor.Where(kv => kv.Value.Request is not null).Select(kv => (kv.Key, kv.Value)))
        {
            var r = labor.Request!;
            if (r.FixedVoices.Count == 0 || r.FixedVoices[0].Events.Count == 0 || !r.FixedVoices[0].Sounding) continue;
            if (r.FreeSlots.Count(s => s.Above) < 2) continue;
            var inner = r.FreeSlots.FirstOrDefault(s => s.Above && s.StackIndex == 1);
            if (inner is null) continue;
            var cf = r.FixedVoices[0].Events;
            int lo = cf.Min(e => e.Pitch), hi = cf.Max(e => e.Pitch);
            rows.Add((seed, inner.Window.Lowest - lo, inner.Window.Highest - hi, hi - lo,
                inner.Window.Highest - inner.Window.Lowest, labor.Solved));
        }
        if (rows.Count == 0) { sb.AppendLine("No seed with a sounding cantus and two voices above it."); return sb.ToString(); }
        string Q(IEnumerable<int> xs)
        {
            var a = xs.OrderBy(x => x).ToList();
            if (a.Count == 0) return "-";
            int At(double q) => a[(int)Math.Min(a.Count - 1, Math.Floor(q * a.Count))];
            return $"{At(0.1)} / {At(0.25)} / {At(0.5)} / {At(0.75)} / {At(0.9)}";
        }
        int n = rows.Count;
        int under = rows.Count(x => x.DHigh < 0), under3 = rows.Count(x => x.DHigh <= -3);
        int inside = rows.Count(x => x.DLow >= 0 && x.DHigh <= 0);
        sb.AppendLine($"Over {n} seeds (10th / 25th / 50th / 75th / 90th percentile, semitones):");
        sb.AppendLine();
        sb.AppendLine("| | ours | Palestrina (his altus against his tenor, 366 movements) |");
        sb.AppendLine("|---|---|---|");
        sb.AppendLine($"| window's lowest − the cantus's lowest | {Q(rows.Select(x => x.DLow))} | 0 / 2 / 3 / 5 / 7 |");
        sb.AppendLine($"| window's highest − the cantus's highest | {Q(rows.Select(x => x.DHigh))} | 2 / 3 / 3 / 5 / 5 |");
        sb.AppendLine($"| the cantus's span (his: the tenor's) | {Q(rows.Select(x => x.ChantSpan))} | 11 / 12 / 14 / 15 / 16 |");
        sb.AppendLine($"| the window's span (his: the altus's) | {Q(rows.Select(x => x.WindowSpan))} | 11 / 12 / 14 / 16 / 17 |");
        sb.AppendLine($"| highest below the cantus's highest | {under} ({100.0 * under / n:0.0}%) | 1 (0.3%) |");
        sb.AppendLine($"| highest 3+ semitones below it | {under3} ({100.0 * under3 / n:0.0}%) | 0 |");
        sb.AppendLine($"| the window inside the cantus's range | {inside} ({100.0 * inside / n:0.0}%) | 16 (4.4%) |");
        // The sung line, solved seeds: the voice's median pitch against the
        // chant's (duration-weighted), and its unison share by the window's top.
        var sung = CantusCrossings.Where(c => c.Above && c.Stack == 1 && c.SideCount == 2)
            .GroupBy(c => c.Seed).ToDictionary(g => g.Key, g => g.First());
        var gaps = rows.Where(x => sung.ContainsKey(x.Seed)).Select(x => sung[x.Seed].MedianGap).ToList();
        sb.AppendLine($"| sung median pitch − the cantus's (solved seeds) | {Q(gaps)} | 3 / 3 / 5 / 5 / 6 |");
        sb.AppendLine();
        string Share(IEnumerable<int> seeds, Func<(bool Above, int Stack, int SideCount, long Both, long Crossed, long Unison, int Episodes, long UnisonCantusMoved, long UnisonAtClose, int Seed, int MedianGap), long> pick)
        {
            var cs = seeds.Where(sung.ContainsKey).Select(s => sung[s]).ToList();
            long both = cs.Sum(c => c.Both);
            return cs.Count == 0 || both == 0 ? "-" : $"{100.0 * cs.Sum(pick) / both:0.0}% ({cs.Count} seeds)";
        }
        var underSeeds = rows.Where(x => x.DHigh < 0).Select(x => x.Seed).ToList();
        var otherSeeds = rows.Where(x => x.DHigh >= 0).Select(x => x.Seed).ToList();
        sb.AppendLine($"Unison with the cantus, solved seeds whose window's highest lies below the cantus's highest: {Share(underSeeds, c => c.Unison)}; the others: {Share(otherSeeds, c => c.Unison)}. Crossed: {Share(underSeeds, c => c.Crossed)}; the others: {Share(otherSeeds, c => c.Crossed)}.");
        sb.AppendLine();
        // By how far the voice sang above the cantus (its median pitch against
        // the chant's): the unison and crossed shares of each group.
        var solvedSeeds = rows.Where(x => sung.ContainsKey(x.Seed)).Select(x => x.Seed).ToList();
        foreach (var (label, lo, hi) in new[] { ("3 semitones or less", int.MinValue, 3), ("4 to 6", 4, 6), ("7 or more", 7, int.MaxValue) })
        {
            var group = solvedSeeds.Where(s => sung[s].MedianGap >= lo && sung[s].MedianGap <= hi).ToList();
            sb.AppendLine($"- sung median {label} above the cantus's: unison {Share(group, c => c.Unison)}, crossed {Share(group, c => c.Crossed)}");
        }
        sb.AppendLine();
        sb.AppendLine($"Unsolved seeds whose window's highest lies below the cantus's highest: {rows.Count(x => !x.Solved && x.DHigh < 0)} of {rows.Count(x => !x.Solved)} unsolved.");
        // Per solved seed, for comparing two runs on the same seeds: the time the
        // voice sounds with the cantus, and the time in unison and crossed (chronons).
        sb.AppendLine();
        sb.AppendLine("Per seed (seed:both:unison:crossed): " + string.Join(" ",
            sung.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}:{kv.Value.Both}:{kv.Value.Unison}:{kv.Value.Crossed}")));
        return sb.ToString();
    }

    /// <summary>His 2026-11-06 order, "crossing at Palestrina's rate is fine,
    /// desired": per solved piece with a sounding cantus firmus, each free voice's
    /// time sounding with the cantus, the part of it spent on the wrong side
    /// (a voice placed above sounding below the cantus, a voice below above it),
    /// the part in unison, and the number of crossings (a maximal stretch spent
    /// crossed).</summary>
    private static readonly System.Collections.Concurrent.ConcurrentBag<(bool Above, int Stack, int SideCount,
        long Both, long Crossed, long Unison, int Episodes, long UnisonCantusMoved, long UnisonAtClose,
        int Seed, int MedianGap)> CantusCrossings = new();

    /// <summary>The duration-weighted median pitch of a line.</summary>
    private static int WeightedMedianPitch(IEnumerable<Zylafaun.Services.Generators.Counterpoint.VoiceEvent> events)
    {
        var byPitch = events.GroupBy(e => e.Pitch).Select(g => (Pitch: g.Key, Length: g.Sum(e => e.LengthChronons)))
            .OrderBy(x => x.Pitch).ToList();
        long half = byPitch.Sum(x => x.Length) / 2, run = 0;
        foreach (var (pitch, length) in byPitch) { run += length; if (run >= half) return pitch; }
        return byPitch.Count == 0 ? 0 : byPitch[^1].Pitch;
    }

    private static void TallyCantusCrossings(Zylafaun.Services.Composing.MultiVoicePiece piece)
    {
        var cf = piece.CantusFirmus.OrderBy(e => e.StartChronons).ToList();
        int above = piece.Voices.Count(v => v.Above), below = piece.Voices.Count - above;
        foreach (var v in piece.Voices)
        {
            long both = 0, crossed = 0, unison = 0, lastCrossEnd = -1, unisonCantusMoved = 0, unisonAtClose = 0;
            // The voice's closing notes: the last note of each of its phrases.
            var phraseLast = new HashSet<long>(v.Phrases.Where(p => p.Count > 0).Select(p => p[^1].StartChronons));
            int episodes = 0, j = 0;
            foreach (var e in v.Events.OrderBy(e => e.StartChronons))
            {
                long s = e.StartChronons, t = e.StartChronons + e.LengthChronons;
                while (j < cf.Count && cf[j].StartChronons + cf[j].LengthChronons <= s) j++;
                for (int k = j; k < cf.Count && cf[k].StartChronons < t; k++)
                {
                    long a = Math.Max(s, cf[k].StartChronons), b = Math.Min(t, cf[k].StartChronons + cf[k].LengthChronons);
                    if (b <= a) continue;
                    both += b - a;
                    int d = e.Pitch - cf[k].Pitch;
                    if (d == 0)
                    {
                        unison += b - a;
                        // The cantus moved onto the voice's held note: the
                        // voice's own attack came earlier, against another tone.
                        if (a > s) unisonCantusMoved += b - a;
                        if (phraseLast.Contains(s)) unisonAtClose += b - a;
                    }
                    else if (v.Above ? d < 0 : d > 0)
                    {
                        crossed += b - a;
                        if (a != lastCrossEnd) episodes++;
                        lastCrossEnd = b;
                    }
                }
            }
            CantusCrossings.Add((v.Above, v.StackIndex, v.Above ? above : below, both, crossed, unison, episodes, unisonCantusMoved, unisonAtClose,
                ProbeSeed, v.Events.Count == 0 || cf.Count == 0 ? 0 : WeightedMedianPitch(v.Events) - WeightedMedianPitch(cf)));
        }
    }

    /// <summary>2026-11-07, his question on the soprano-first order ("is there anything
    /// we can do to bring down the ... alto in unison with Cantus percentage without
    /// mucking other things up?"): SOLO_PROBE_UNISONWHY=1 records each piece's search
    /// trace and sorts every attack of the voice next above the cantus that strikes the
    /// cantus's sounding pitch: its decision offered that pitch only (forced), offered
    /// several with the unison ranked first, or offered several and the unison came
    /// later after backtracking; with the top voice's distance above the cantus at that
    /// moment, beside the same distance at all of that voice's attacks.</summary>
    private static bool UnisonWhyOn;

    /// <summary>C123 (SOLO_PROBE_CFANSWER=continue): one line per continuation —
    /// its outcome, its time, and whether the notes before one bar and four bars
    /// back from the changed note came back exactly as the dead end showed them.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentBag<string> ContinueChecks = new();

    private static string CheckKept(int seed, JointVoiceSearchDeadEnd before, ContinueAfterChange asked,
        CounterpointAgentDeployment.DeploymentResult after, double seconds)
    {
        long whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var now = new Dictionary<string, IReadOnlyList<VoiceEvent>>(StringComparer.Ordinal);
        if (after.Success && after.Piece is { } piece)
            foreach (var v in piece.Voices) now[v.Name] = v.Events;
        else if (after.DeadEnd?.PartialVoices is { } partial)
            foreach (var v in partial) now[v.Slot.Name] = v.Events;
        string Compare(long boundary)
        {
            int kept = 0, same = 0;
            for (int i = 0; i < (before.PartialVoices?.Count ?? 0); i++)
            {
                if (i >= asked.Voices.Count || asked.Voices[i] is null) continue;
                var name = before.PartialVoices![i].Slot.Name;
                var was = before.PartialVoices[i].Events.Where(e => e.StartChronons < boundary)
                    .Select(e => (e.StartChronons, e.Pitch)).ToList();
                var isNow = now.TryGetValue(name, out var ev)
                    ? ev.Where(e => e.StartChronons < boundary).Select(e => (e.StartChronons, e.Pitch)).ToList()
                    : new List<(long, int)>();
                kept += was.Count;
                same += was.Zip(isNow, (a, b) => a == b).TakeWhile(x => x).Count();
            }
            return kept == 0 ? "nothing kept" : same == kept ? $"all {kept} notes the same" : $"{same} of {kept} notes the same";
        }
        string outcome = after.Success ? "solved"
            : after.DeadEnd is { } d ? $"dead end at bar {(d.HotSpot?.StartChronons ?? d.OnsetChronons) / whole + 1} ({d.Cause})" : "failed";
        return $"seed {seed}: changed note at bar {asked.ChangedNoteStart / whole + 1}; {outcome} in {seconds:0.0} s; "
            + $"before 1 bar back: {Compare(asked.ChangedNoteStart - whole)}; before 4 bars back: {Compare(asked.ChangedNoteStart - 4 * whole)}";
    }

    /// <summary>C124 (SOLO_PROBE_CFANSWER=stretch): one line per continuation after an
    /// approved stretch — its outcome, its time, and whether every note before the
    /// approved point came back exactly as the stretch showed it.</summary>
    private static string CheckApproved(int seed, Zylafaun.Services.Composing.MultiVoicePiece before, long approvedUntil,
        CounterpointAgentDeployment.DeploymentResult after, double seconds)
    {
        long whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        var now = new Dictionary<string, IReadOnlyList<VoiceEvent>>(StringComparer.Ordinal);
        if (after.Success && after.Piece is { } piece)
            foreach (var v in piece.Voices) now[v.Name] = v.Events;
        else if (after.DeadEnd?.PartialVoices is { } partial)
            foreach (var v in partial) now[v.Slot.Name] = v.Events;
        int kept = 0, same = 0;
        foreach (var v in before.Voices)
        {
            var was = v.Events.Where(e => e.StartChronons < approvedUntil).Select(e => (e.StartChronons, e.Pitch)).ToList();
            var isNow = now.TryGetValue(v.Name, out var ev)
                ? ev.Where(e => e.StartChronons < approvedUntil).Select(e => (e.StartChronons, e.Pitch)).ToList()
                : new List<(long, int)>();
            kept += was.Count;
            same += was.Zip(isNow, (a, b) => a == b).TakeWhile(x => x).Count();
        }
        string outcome = after.Success
            ? (after.WrittenUntilChronons is long u ? $"next stretch to bar {u / whole}" : "solved")
            : after.DeadEnd is { } d ? $"dead end at bar {(d.HotSpot?.StartChronons ?? d.OnsetChronons) / whole + 1} ({d.Cause})" : "failed";
        return $"seed {seed}: approved to bar {approvedUntil / whole}; {outcome} in {seconds:0.0} s; "
            + (kept == 0 ? "nothing approved" : same == kept ? $"all {kept} approved notes the same" : $"{same} of {kept} approved notes the same");
    }

    private static string ContinueReport()
    {
        var sb = new StringBuilder();
        sb.AppendLine("## Continuations after an accepted change to the given line (C123)");
        sb.AppendLine();
        foreach (var line in ContinueChecks.OrderBy(l => int.Parse(l.Split(':')[0].Substring(5)))) sb.AppendLine("- " + line);
        return sb.ToString();
    }
    private static readonly System.Collections.Concurrent.ConcurrentBag<(string Kind, int TopAbove, int Candidates)> InnerAboveUnisons = new();
    private static readonly System.Collections.Concurrent.ConcurrentBag<int> InnerAboveAttackTopGaps = new();

    private static void ClassifyInnerAboveUnisons(Zylafaun.Services.Composing.MultiVoicePiece piece, SearchTraceRecorder recorder)
    {
        if (piece.Voices.Count(v => v.Above) != 2) return;
        var inner = piece.Voices.FirstOrDefault(v => v.Above && v.StackIndex == 1);
        var top = piece.Voices.FirstOrDefault(v => v.Above && v.StackIndex == 2);
        if (inner is null || top is null) return;
        var cf = piece.CantusFirmus;
        static int? SoundingAt(IEnumerable<Zylafaun.Services.Generators.Counterpoint.VoiceEvent> line, long t)
        {
            foreach (var e in line)
                if (e.StartChronons <= t && t < e.StartChronons + e.LengthChronons) return e.Pitch;
            return null;
        }
        // The kept placements of the inner voice with the decision that placed each.
        var lastDecision = new Dictionary<int, DecisionPreparedTraceEvent>();
        var placed = new Dictionary<int, (NotePlacedTraceEvent Note, DecisionPreparedTraceEvent? Decision)>();
        foreach (var ev in recorder.Events)
        {
            switch (ev)
            {
                case DecisionPreparedTraceEvent d when d.VoiceName == inner.Name:
                    lastDecision[d.OnsetIndex] = d;
                    break;
                case NotePlacedTraceEvent p when p.VoiceName == inner.Name:
                    placed[p.OnsetIndex] = (p, lastDecision.TryGetValue(p.OnsetIndex, out var dd) ? dd : null);
                    break;
                case NoteRetractedTraceEvent r when r.VoiceName == inner.Name:
                    placed.Remove(r.OnsetIndex);
                    break;
            }
        }
        var byStart = placed.Values.GroupBy(x => (x.Note.StartChronons, x.Note.Pitch))
            .ToDictionary(g => g.Key, g => g.First());
        foreach (var e in inner.Events)
        {
            int? cantus = SoundingAt(cf, e.StartChronons);
            int? topPitch = SoundingAt(top.Events, e.StartChronons);
            if (cantus is null) continue;
            int topAbove = topPitch is int tp ? tp - cantus.Value : int.MinValue;
            InnerAboveAttackTopGaps.Add(topAbove);
            if (e.Pitch != cantus) continue;
            string kind = "not in the trace";
            int count = 0;
            if (byStart.TryGetValue((e.StartChronons, e.Pitch), out var hit) && hit.Decision is { } dec)
            {
                count = dec.CandidatePitches.Count;
                kind = count == 1 ? "forced (the only legal note)"
                     : dec.CandidatePitches[0] == e.Pitch ? "first choice of several"
                     : "a later choice, after backtracking";
            }
            InnerAboveUnisons.Add((kind, topAbove, count));
        }
    }

    private static string InnerAboveUnisonReport()
    {
        var sb = new StringBuilder("## Why the voice next above strikes the cantus's pitch (SOLO_PROBE_UNISONWHY)\n\n");
        if (InnerAboveUnisons.IsEmpty) { sb.AppendLine("No such attack recorded."); return sb.ToString(); }
        static string Band(int gap) => gap == int.MinValue ? "top voice silent"
            : gap <= 2 ? "0-2" : gap <= 4 ? "3-4" : gap <= 7 ? "5-7" : gap <= 9 ? "8-9" : "10+";
        string[] bands = { "top voice silent", "0-2", "3-4", "5-7", "8-9", "10+" };
        var all = InnerAboveAttackTopGaps.ToList();
        var uni = InnerAboveUnisons.ToList();
        sb.AppendLine($"Attacks of that voice with the cantus sounding: {all.Count}; of them on the cantus's pitch: {uni.Count} ({100.0 * uni.Count / Math.Max(1, all.Count):0.0}%).");
        sb.AppendLine();
        sb.AppendLine("| how it was chosen | attacks | share | median candidates offered |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var g in uni.GroupBy(u => u.Kind).OrderByDescending(g => g.Count()))
        {
            var counts = g.Select(u => u.Candidates).OrderBy(x => x).ToList();
            sb.AppendLine($"| {g.Key} | {g.Count()} | {100.0 * g.Count() / uni.Count:0.0}% | {counts[counts.Count / 2]} |");
        }
        sb.AppendLine();
        sb.AppendLine("The top voice's distance above the cantus (semitones) at the voice's unison attacks, against at all its attacks:");
        sb.AppendLine();
        sb.AppendLine("| top voice above the cantus | at all its attacks | at its unison attacks | unison rate in the band | of the unisons, forced |");
        sb.AppendLine("|---|---|---|---|---|");
        foreach (var b in bands)
        {
            int nAll = all.Count(x => Band(x) == b);
            var inBand = uni.Where(u => Band(u.TopAbove) == b).ToList();
            int forced = inBand.Count(u => u.Kind.StartsWith("forced"));
            sb.AppendLine($"| {b} | {nAll} ({100.0 * nAll / Math.Max(1, all.Count):0.0}%) | {inBand.Count} | {100.0 * inBand.Count / Math.Max(1, nAll):0.0}% | {forced} |");
        }
        return sb.ToString();
    }

    /// <summary>The voices' crossings of the cantus firmus beside Palestrina's
    /// crossings of a tenor (the counterpoint thread's reading of the Palestrina
    /// thread's crossing_prevalence.csv, §17's frame, 2026-11-06: the 411
    /// four-voice movements with one voice named tenor; the share of the time
    /// the two voices sound together).</summary>
    private static string CantusCrossingReport()
    {
        var sb = new StringBuilder("## Crossing the cantus firmus (solved pieces)\n\n");
        if (CantusCrossings.IsEmpty) { sb.AppendLine("No solved piece with a sounding cantus firmus."); return sb.ToString(); }
        sb.AppendLine("| voice | time with the cantus (sb) | crossed | unison | of it, the cantus moving onto the voice's held note | of it, on the voice's phrase-closing note | crossings | Palestrina, against a tenor: crossed / unison |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var g in CantusCrossings.GroupBy(c => (c.Above, c.Stack, c.SideCount))
                     .OrderByDescending(g => g.Key.Above).ThenBy(g => g.Key.Above ? -g.Key.Stack : g.Key.Stack))
        {
            long both = g.Sum(c => c.Both), crossed = g.Sum(c => c.Crossed), unison = g.Sum(c => c.Unison);
            string name = g.Key.Above
                ? (g.Key.Stack == g.Key.SideCount ? "the top voice" : $"above, {g.Key.Stack} from the cantus")
                : (g.Key.Stack == g.Key.SideCount ? "the bottom voice" : $"below, {g.Key.Stack} from the cantus");
            string corpus = (g.Key.Above, g.Key.Stack, g.Key.SideCount) switch
            {
                (true, 1, 2) => "11.5% / 4.6% (the altus)",
                (true, 2, 2) => "0.6% / 1.0% (the cantus)",
                (false, 1, 1) => "2.8% / 5.3% (the bassus)",
                _ => "-",
            };
            double sbLen = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
            sb.AppendLine($"| {name} | {both / sbLen:0} | {(both == 0 ? 0 : 100.0 * crossed / both):0.0}% | {(both == 0 ? 0 : 100.0 * unison / both):0.0}% | {(both == 0 ? 0 : 100.0 * g.Sum(c => c.UnisonCantusMoved) / both):0.0}% | {(both == 0 ? 0 : 100.0 * g.Sum(c => c.UnisonAtClose) / both):0.0}% | {g.Sum(c => c.Episodes)} | {corpus} |");
        }
        return sb.ToString();
    }

    /// <summary>His 2026-11-06 report ("the tenor line seems an octave too high"): the
    /// registers the request gave each voice — the given line's lowest and highest
    /// tone, every free voice's window — for the unsolved seeds and the first three
    /// solved ones, from the seed's first request.</summary>
    private static string RegisterReport()
    {
        string N(int p) => Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(p);
        var sb = new StringBuilder("## Registers (the given line, and each free voice's window)\n\n");
        var seeds = Labor.Where(kv => kv.Value.Request is not null)
            .OrderBy(kv => kv.Value.Solved).ThenBy(kv => kv.Key)
            .Where(kv => !kv.Value.Solved).Concat(Labor.Where(kv => kv.Value.Solved && kv.Value.Request is not null).OrderBy(kv => kv.Key).Take(3));
        foreach (var (seed, labor) in seeds.Select(kv => (kv.Key, kv.Value)))
        {
            var r = labor.Request!;
            var parts = new List<string>();
            foreach (var fv in r.FixedVoices)
                if (fv.Events.Count > 0)
                    parts.Add($"{fv.Name}{(fv.Sounding ? "" : " (silent)")} {N(fv.Events.Min(e => e.Pitch))}–{N(fv.Events.Max(e => e.Pitch))}");
            foreach (var s in r.FreeSlots)
                parts.Add($"{s.Name} window {N(s.Window.Lowest)}–{N(s.Window.Highest)}");
            sb.AppendLine($"- seed {seed} ({(labor.Solved ? "solved" : "unsolved")}): " + string.Join("; ", parts));
        }
        // Over every seed: the given line's lowest and highest tone and each free
        // voice's window edges, at the 10th, 50th and 90th percentile.
        var all = Labor.Values.Where(l => l.Request is not null).Select(l => l.Request!).ToList();
        if (all.Count > 0)
        {
            string Q(IEnumerable<int> xs)
            {
                var a = xs.OrderBy(x => x).ToList();
                if (a.Count == 0) return "-";
                string At(double q) => N(a[(int)Math.Min(a.Count - 1, Math.Floor(q * a.Count))]);
                return $"{At(0.1)} / {At(0.5)} / {At(0.9)}";
            }
            sb.AppendLine();
            sb.AppendLine($"Over {all.Count} seeds (10th / 50th / 90th percentile):");
            sb.AppendLine();
            sb.AppendLine("| voice | lowest | highest |");
            sb.AppendLine("|---|---|---|");
            var cf = all.Where(r => r.FixedVoices.Count > 0 && r.FixedVoices[0].Events.Count > 0).Select(r => r.FixedVoices[0].Events).ToList();
            sb.AppendLine($"| the given line | {Q(cf.Select(e => e.Min(x => x.Pitch)))} | {Q(cf.Select(e => e.Max(x => x.Pitch)))} |");
            foreach (var name in all.SelectMany(r => r.FreeSlots.Select(s => s.Name)).Distinct())
            {
                var ws = all.SelectMany(r => r.FreeSlots.Where(s => s.Name == name)).Select(s => s.Window).ToList();
                sb.AppendLine($"| {name} window | {Q(ws.Select(w => w.Lowest))} | {Q(ws.Select(w => w.Highest))} |");
            }
        }
        return sb.ToString();
    }

    /// <summary>The hot-spot advisor's test: the seed being composed on this
    /// thread, so a suggested change to the given line can be filed under it.</summary>
    [ThreadStatic] private static int ProbeSeed;

    /// <summary>Every suggested change to the given line (S1), its seed, and the
    /// answer the probe gave (SOLO_PROBE_CFANSWER).</summary>
    private static readonly System.Collections.Concurrent.ConcurrentBag<(int Seed,
        Zylafaun.Services.Generators.Counterpoint.CantusToneSuggestion Suggestion, bool Accepted)> CfOffers = new();

    private static string CfOfferReport()
    {
        if (CfOffers.IsEmpty) return "No change to the given line was suggested.\n";
        var bySeed = CfOffers.GroupBy(o => o.Seed).OrderBy(g => g.Key).ToList();
        int rescued = bySeed.Count(g => Labor.TryGetValue(g.Key, out var l) && l.Solved);
        var sb = new StringBuilder();
        sb.AppendLine($"Suggested changes to the given line: {CfOffers.Count} in {bySeed.Count} seeds, "
            + $"{(CfOffers.All(o => o.Accepted) ? "all accepted" : CfOffers.All(o => !o.Accepted) ? "all declined" : "mixed")}; "
            + $"of those seeds {rescued} solved in the end.");
        sb.AppendLine();
        foreach (var g in bySeed)
        {
            bool solved = Labor.TryGetValue(g.Key, out var l) && l.Solved;
            sb.AppendLine($"- seed {g.Key} ({(solved ? "solved" : "unsolved")}): "
                + string.Join("; ", g.Select(o =>
                    $"note {o.Suggestion.NoteNumber} {Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(o.Suggestion.FromPitch)}"
                    + $"→{Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.HotSpotAccount.PitchName(o.Suggestion.ToPitch)}"
                    + $" (bar {o.Suggestion.StartChronons / (long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE + 1}, stuck: {o.Suggestion.StuckVoiceName})")));
        }
        return sb.ToString();
    }

    /// <summary>The C109 slowdown: one seed's solve attempts.</summary>
    private sealed record SeedLabor(double Seconds, bool Solved,
        List<(double Seconds, JointVoiceSearchResult Outcome)> Outcomes, JointVoiceSearchRequest? Request);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, SeedLabor> Labor = new();

    /// <summary>The C109 slowdown: per piece, closes re-chosen and closes left dissonant.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentBag<(int Retuned, int Unresolved)> Retunes = new();

    /// <summary>C111: per piece, the move pass's counts and the first attempt's fallback counts.</summary>
    private static readonly System.Collections.Concurrent.ConcurrentBag<Zylafaun.Services.Generators.Counterpoint.Form.InnerCadenceFitting.Summary> Fits = new();
    private static readonly System.Collections.Concurrent.ConcurrentBag<(int Ended, int Left)> Ended = new();

    /// <summary>The C109 slowdown: how long the seeds took, how many steps the
    /// first attempt took per semibreve, and where its refusals fell — by the
    /// kind of close that ends each phrase (a cadence inside a point, a point's
    /// last cadence, the piece's last), and whether a statement begun in an
    /// earlier point is still sounding in the phrase.</summary>
    private static string LaborReport()
    {
        double w = (double)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE;
        string Q(IEnumerable<double> xs, double q)
        {
            var a = xs.OrderBy(x => x).ToList();
            return a.Count == 0 ? "-" : a[(int)Math.Min(a.Count - 1, Math.Floor(q * a.Count))].ToString("0.#");
        }
        SearchDiagnostics? Diag(JointVoiceSearchResult o) => o switch
        {
            JointVoiceSearchSuccess s => s.Diagnostics,
            JointVoiceSearchDeadEnd d => d.Diagnostics,
            _ => null,
        };
        var seeds = Labor.OrderBy(kv => kv.Key).ToList();
        var solved = seeds.Where(kv => kv.Value.Solved).Select(kv => kv.Value).ToList();
        var sb = new StringBuilder("Search labor: ");
        sb.Append($"solved {solved.Count} of {seeds.Count}; seconds to solve median {Q(solved.Select(s => s.Seconds), 0.5)}, "
            + $"75th {Q(solved.Select(s => s.Seconds), 0.75)}, 90th {Q(solved.Select(s => s.Seconds), 0.9)}, most {Q(solved.Select(s => s.Seconds), 1)}; "
            + $"solved at the first attempt {solved.Count(s => s.Outcomes.Count == 1)}, after a dead end {solved.Count(s => s.Outcomes.Count > 1)}. ");

        var first = seeds.Where(kv => kv.Value.Outcomes.Count > 0 && kv.Value.Request is { Phrases.Count: > 0 })
            .Select(kv => (Seed: kv.Key, kv.Value.Request, kv.Value.Outcomes[0].Seconds, kv.Value.Outcomes[0].Outcome)).ToList();
        double Length(JointVoiceSearchRequest r) => (long)r.Phrases[^1].End / w;

        // By the piece's length, so runs of different lengths compare: seeds,
        // solved, seconds (an unsolved seed counted at its full time), and the
        // first attempt's steps per semibreve.
        sb.Append("By length (semibreves: seeds, solved, median seconds, median first-attempt steps per sb): ");
        foreach (var g in seeds.Where(kv => kv.Value.Request is { Phrases.Count: > 0 })
                     .GroupBy(kv => (int)(Length(kv.Value.Request!) / 10) * 10).OrderBy(g => g.Key))
            sb.Append($"{g.Key}-{g.Key + 9}: {g.Count()}, {g.Count(kv => kv.Value.Solved)}, {Q(g.Select(kv => kv.Value.Seconds), 0.5)}, "
                + $"{Q(g.Where(kv => kv.Value.Outcomes.Count > 0).Select(kv => Diag(kv.Value.Outcomes[0].Outcome)!.StepsUsed / Length(kv.Value.Request!)), 0.5)}; ");
        sb.Append(". ");
        // Where the first attempt's dead end fell: the voice and the class of
        // the phrase where its backtracking exhausted.
        var deadAt = new Dictionary<string, int>();
        foreach (var f in first)
            if (f.Outcome is JointVoiceSearchDeadEnd d0)
            {
                string k = $"{d0.Cause} {d0.VoiceName} phrase {d0.PhraseIndex + 1} of {f.Request!.Phrases.Count}";
                deadAt[k] = deadAt.TryGetValue(k, out int n0) ? n0 + 1 : 1;
            }
        if (deadAt.Count > 0)
            sb.Append("First attempts' dead ends: " + string.Join("; ", deadAt.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} ×{kv.Value}")) + ". ");
        sb.Append($"First attempts {first.Count}: solved {first.Count(f => f.Outcome is JointVoiceSearchSuccess)}, "
            + $"dead ends {string.Join(", ", first.Where(f => f.Outcome is JointVoiceSearchDeadEnd).GroupBy(f => ((JointVoiceSearchDeadEnd)f.Outcome).Cause).Select(g => $"{g.Key} {g.Count()}"))}; "
            + $"steps per semibreve median {Q(first.Select(f => Diag(f.Outcome)!.StepsUsed / Length(f.Request!)), 0.5)}, "
            + $"90th {Q(first.Select(f => Diag(f.Outcome)!.StepsUsed / Length(f.Request!)), 0.9)}; "
            + $"solved first attempts' seconds per semibreve median {Q(first.Where(f => f.Outcome is JointVoiceSearchSuccess).Select(f => f.Seconds / Length(f.Request!)), 0.5)}, "
            + $"90th {Q(first.Where(f => f.Outcome is JointVoiceSearchSuccess).Select(f => f.Seconds / Length(f.Request!)), 0.9)}. ");

        // Refusals by phrase class, first attempts only (the mode ban,
        // background everywhere, left out).
        var cls = new SortedDictionary<string, (double Sb, long Refusals, int Phrases, int Hottest)>();
        var deepest = new Dictionary<string, int>();
        foreach (var f in first)
        {
            var r = f.Request!;
            if (Diag(f.Outcome)?.RefusalsByPhrase is not { } rbp) continue;
            if (!FormPlans.TryGetValue(f.Seed, out var plan)) continue;
            var pop = Zylafaun.Services.Generators.Counterpoint.Form.FormPlanScaffoldEmitter.PointOfPhrase(plan);
            if (pop.Length != r.Phrases.Count) continue;
            var given = r.FixedVoices[0].Events;
            string Class(int q)
            {
                string close = q == r.Phrases.Count - 1 ? "piece's last"
                    : pop[q + 1] == pop[q] ? "inside a point" : "a point's last";
                // A statement begun before this phrase's point began, still
                // pinned inside this phrase.
                int pointStart = Array.IndexOf(pop, pop[q]);
                ulong pointStartTime = r.Phrases[pointStart].Start;
                bool carried = (r.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                    .SelectMany(pt => pt.Entries)
                    .Any(e => e.EntryGivenIndex < given.Count && (ulong)given[e.EntryGivenIndex].StartChronons < pointStartTime
                        && e.Pins.Any(pin => pin.GivenIndex < given.Count
                            && (ulong)given[pin.GivenIndex].StartChronons >= r.Phrases[q].Start
                            && (ulong)given[pin.GivenIndex].StartChronons < r.Phrases[q].End));
                // At a close inside a point: does a voice stating the soggetto
                // sound a pinned statement tone at the arrival that makes a
                // second, a seventh or a tritone against a closing tone of the
                // cadence?
                string clash = "";
                if (close == "inside a point")
                {
                    int lastGiven = -1;
                    for (int g = 0; g < given.Count; g++)
                        if ((ulong)given[g].StartChronons >= r.Phrases[q].Start && (ulong)given[g].StartChronons < r.Phrases[q].End)
                            lastGiven = g;
                    var cad = r.CadencePlans?.FirstOrDefault(c => c.Phrase == q);
                    var closing = cad is null ? new List<int>()
                        : cad.Voices.SelectMany(v => v.Pins.Where(p => p.ClosingTone).Select(p => p.Pitch)).ToList();
                    var roleSlots = cad?.Voices.Select(v => v.Slot).ToHashSet() ?? new HashSet<int>();
                    var stated = (r.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                        .SelectMany(pt => pt.Entries)
                        .Where(e => !roleSlots.Contains(e.Slot))
                        .SelectMany(e => e.Pins.Where(p => p.GivenIndex == lastGiven && p.AttackOrdinal == 0).Select(p => p.Pitch))
                        .ToList();
                    if (stated.Count > 0 && closing.Count > 0)
                        clash = stated.Any(s => closing.Any(c => Math.Abs(s - c) % 12 is 1 or 2 or 6 or 10 or 11))
                            ? ", a statement tone dissonant at the arrival" : ", a statement tone consonant at the arrival";
                }
                return close + (carried ? ", a carried statement" : "") + clash;
            }
            long Total(int q) => rbp.TryGetValue(q, out var m) ? m.Where(x => x.Key != "mode-ban").Sum(x => x.Value) : 0;
            int hottest = Enumerable.Range(0, r.Phrases.Count).OrderByDescending(Total).First();
            for (int q = 0; q < r.Phrases.Count; q++)
            {
                string c = Class(q);
                var cur = cls.TryGetValue(c, out var v) ? v : default;
                cls[c] = (cur.Sb + ((long)r.Phrases[q].End - (long)r.Phrases[q].Start) / w, cur.Refusals + Total(q),
                    cur.Phrases + 1, cur.Hottest + (q == hottest ? 1 : 0));
            }
            if (f.Outcome is JointVoiceSearchDeadEnd de && de.DeepestPhraseReached >= 0 && de.DeepestPhraseReached < r.Phrases.Count)
            {
                string c = Class(de.DeepestPhraseReached);
                deepest[c] = deepest.TryGetValue(c, out int n) ? n + 1 : 1;
            }
        }
        // The degrees the closes stand on (all but the piece's last), against
        // the corpus's §2.8 mix: final 42, fifth 23, fourth 16, second 5,
        // third 6, sixth 4, seventh 4.
        var degreeNames = new[] { "final", "second", "second", "third", "third", "fourth", "tritone", "fifth", "sixth", "sixth", "seventh", "seventh" };
        foreach (string kind in new[] { "inside a point", "a point's last" })
        {
            var counts = new Dictionary<string, int>();
            int all = 0;
            foreach (var f in first)
            {
                var r = f.Request!;
                if (!FormPlans.TryGetValue(f.Seed, out var plan)) continue;
                var pop = Zylafaun.Services.Generators.Counterpoint.Form.FormPlanScaffoldEmitter.PointOfPhrase(plan);
                if (pop.Length != r.Phrases.Count) continue;
                var given = r.FixedVoices[0].Events;
                for (int q = 0; q < r.Phrases.Count - 1; q++)
                {
                    bool inner = pop[q + 1] == pop[q];
                    if (inner != (kind == "inside a point")) continue;
                    int lastGiven = -1;
                    for (int g = 0; g < given.Count; g++)
                        if ((ulong)given[g].StartChronons >= r.Phrases[q].Start && (ulong)given[g].StartChronons < r.Phrases[q].End)
                            lastGiven = g;
                    if (lastGiven < 0) continue;
                    string name = degreeNames[((given[lastGiven].Pitch - r.Mode.Finalis) % 12 + 12) % 12];
                    counts[name] = counts.TryGetValue(name, out int n1) ? n1 + 1 : 1;
                    all++;
                }
            }
            if (all > 0)
                sb.Append($"Close degrees, {kind} ({all}): "
                    + string.Join(", ", new[] { "final", "fifth", "fourth", "second", "third", "sixth", "seventh", "tritone" }
                        .Select(d => $"{d} {(counts.TryGetValue(d, out int c) ? c : 0) * 100.0 / all:0}%"))
                    + " (corpus final 42, fifth 23, fourth 16, second 5, third 6, sixth 4, seventh 4). ");
        }
        sb.Append("Refusals of first attempts by the phrase's close: ");
        foreach (var (c, v) in cls)
            sb.Append($"{c}: phrases {v.Phrases}, {v.Sb:0} sb, refusals per sb {v.Refusals / Math.Max(1, v.Sb):0}, the seed's hottest phrase {v.Hottest}; ");
        if (deepest.Count > 0)
            sb.Append("first attempts' dead ends, the deepest phrase reached: "
                + string.Join(", ", deepest.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}")) + ". ");
        return sb.ToString();
    }

    private static int Seeds() => int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_SEEDS"), out int n) ? n : 12;
    private static int Seconds() => int.TryParse(Environment.GetEnvironmentVariable("SOLO_PROBE_SECONDS"), out int s) && s > 0 ? s : 60;

    [Fact]
    public void MeasureOneVoiceStretches()
    {
        string? outPath = Environment.GetEnvironmentVariable("SOLO_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        int seeds = Seeds();
        var failures = new List<string>();
        var pieces = CollectPieces(Environment.GetEnvironmentVariable("SOLO_PROBE_CORPUS"),
            Environment.GetEnvironmentVariable("SOLO_PROBE_RECORDS"), seeds, Seconds(), failures);

        var sb = new StringBuilder();
        sb.AppendLine("One-voice stretches: a maximal span over which exactly one voice sounds (abutting notes of a voice merged; a change of voice at the same instant does not break it).");
        sb.AppendLine();
        sb.AppendLine(Header);

        var all = new Group("corpus, all movements");
        var four = new Group("corpus, four-voice movements");
        var saved = new Group("his saved Asset Testing runs");
        var fresh = new Group($"fresh pieces, his newest record's agent, seeds 1-{seeds}");
        foreach (var p in pieces)
        {
            var stats = Measure(p.Voices, p.Semibreve);
            switch (p.Source)
            {
                case "corpus":
                    all.Pieces.Add(stats);
                    if (p.Voices.Count == 4) four.Pieces.Add(stats);
                    break;
                case "saved": saved.Pieces.Add(stats); break;
                case "fresh": fresh.Pieces.Add(stats); break;
            }
        }
        foreach (var g in new[] { all, four, saved, fresh })
            if (g.Pieces.Count > 0) sb.AppendLine(g.Row());
        foreach (var f in failures) sb.AppendLine($"  {f}");

        File.WriteAllText(outPath, sb.ToString());
    }

    /// <summary>The texture of one group of four-voice pieces, read the corpus's way.</summary>
    private sealed class Texture
    {
        public readonly string Name;
        public int Pieces;
        public double Total;
        public readonly double[] TimeBySounding = new double[5];  // 0..4 voices sounding
        public int Openings;
        public readonly List<double> RestQuarters = new();        // non-opening entries
        public readonly int[] OthersAtEntry = new int[4];         // 0..3 other voices sounding
        public Texture(string name) => Name = name;

        public void Add(IReadOnlyList<List<(long Start, long End)>> voices, double semibreve)
        {
            Pieces++;
            double quarter = semibreve / 4;
            var notes = voices.Select(v => v.Where(n => n.End > n.Start).OrderBy(n => n.Start).ToList()).ToList();
            long first = notes.Where(v => v.Count > 0).Min(v => v[0].Start);
            long last = notes.Where(v => v.Count > 0).Max(v => v.Max(n => n.End));
            Total += (last - first) / semibreve;

            // Time by the number of voices sounding: ends before starts at one tick.
            var events = notes.SelectMany(v => v.SelectMany(n => new[] { (n.Start, +1), (n.End, -1) }))
                .OrderBy(e => e.Item1).ThenBy(e => e.Item2).ToList();
            int sounding = 0;
            for (int i = 0; i < events.Count; i++)
            {
                long tick = events[i].Item1;
                sounding += events[i].Item2;
                while (i + 1 < events.Count && events[i + 1].Item1 == tick) { i++; sounding += events[i].Item2; }
                long next = i + 1 < events.Count ? events[i + 1].Item1 : tick;
                TimeBySounding[Math.Clamp(sounding, 0, 4)] += (next - tick) / semibreve;
            }

            // An entry is a note after a rest of a quarter or longer (Positional.cs table 4,
            // PhraseGap = a semiminim); the first note of a voice is the movement-opening.
            for (int v = 0; v < notes.Count; v++)
            {
                long prevEnd = long.MinValue;
                foreach (var (s, e) in notes[v])
                {
                    if (prevEnd == long.MinValue) { Openings++; prevEnd = e; continue; }
                    long rest = s - prevEnd;
                    if (rest >= quarter)
                    {
                        RestQuarters.Add(rest / quarter);
                        int others = 0;
                        for (int w = 0; w < notes.Count; w++)
                            if (w != v && notes[w].Any(n => n.Start <= s && s < n.End)) others++;
                        OthersAtEntry[Math.Min(others, 3)]++;
                    }
                    prevEnd = Math.Max(prevEnd, e);
                }
            }
        }

        public string SoundingRow()
        {
            string Share(int k) => $"{TimeBySounding[k] * 100 / Total:0.0}%";
            return $"| {Name} | {Pieces} | {Total:0} | {Share(4)} | {Share(3)} | {Share(2)} | {Share(1)} | {Share(0)} |";
        }

        public string RestRow()
        {
            int entries = RestQuarters.Count + Openings;
            string Share(Func<double, bool> f) => $"{RestQuarters.Count(f) * 100.0 / entries:0.0}%";
            var sorted = RestQuarters.OrderBy(x => x).ToList();
            double median = sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
            return $"| {Name} | {entries} | {Share(q => q <= 2)} | {Share(q => q > 2 && q <= 4)} | {Share(q => q > 4 && q <= 8)} "
                + $"| {Share(q => q > 8 && q <= 16)} | {Share(q => q > 16 && q <= 32)} | {Share(q => q > 32)} "
                + $"| {Openings * 100.0 / entries:0.0}% | {median:0.#} | {(sorted.Count == 0 ? 0 : sorted.Average()):0.0} |";
        }

        public string EntryRow()
        {
            int n = OthersAtEntry.Sum();
            string Share(int k) => $"{OthersAtEntry[k] * 100.0 / Math.Max(1, n):0.0}%";
            double mean = n == 0 ? 0 : Enumerable.Range(0, 4).Sum(k => k * OthersAtEntry[k]) / (double)n;
            return $"| {Name} | {n} | {mean:0.00} | {Share(0)} | {Share(1)} | {Share(2)} | {Share(3)} |";
        }
    }

    /// <summary>His question of 2026-11-03 on the solo passages ("as always, the question is
    /// which better fits the corpus?" — sing through the breath and the entry delay, or shorten
    /// the lags): four-voice pieces read the corpus's way — the time by the number of voices
    /// sounding; the rest before each entry (a note after a rest of a quarter or longer, the
    /// corpus analyzer's table 4 classes, the "longer" class split further); and how many other
    /// voices are singing at the instant a voice enters. Run by hand (TEXTURE_PROBE_OUT set; the
    /// SOLO_PROBE_ switches choose the sources).</summary>
    [Fact]
    public void MeasureTextureAndEntryRests()
    {
        string? outPath = Environment.GetEnvironmentVariable("TEXTURE_PROBE_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        int seeds = Seeds();
        var failures = new List<string>();
        var pieces = CollectPieces(Environment.GetEnvironmentVariable("SOLO_PROBE_CORPUS"),
            Environment.GetEnvironmentVariable("SOLO_PROBE_RECORDS"), seeds, Seconds(), failures);

        var groups = new Dictionary<string, Texture>
        {
            ["corpus"] = new("corpus, four-voice movements"),
            ["saved"] = new("his saved Asset Testing runs"),
            ["fresh"] = new($"fresh pieces, his newest record's agent, seeds 1-{seeds}"),
        };
        int skipped = 0;
        foreach (var p in pieces)
        {
            if (p.Voices.Count(v => v.Count > 0) != 4) { if (p.Source != "corpus") skipped++; continue; }
            groups[p.Source].Add(p.Voices.Where(v => v.Count > 0).ToList(), p.Semibreve);
        }
        var used = groups.Values.Where(g => g.Pieces > 0).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("Four-voice pieces only. Time from the first onset to the last release.");
        sb.AppendLine();
        sb.AppendLine("Time by the number of voices sounding:");
        sb.AppendLine();
        sb.AppendLine("| pieces | n | semibreves | 4 | 3 | 2 | 1 | 0 |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (var g in used) sb.AppendLine(g.SoundingRow());
        sb.AppendLine();
        sb.AppendLine("The rest before an entry (an entry = a note after a rest of a quarter or longer; shares of all entries, the voices' first notes included; median and mean in quarters over the non-opening entries):");
        sb.AppendLine();
        sb.AppendLine("| pieces | entries | ≤ minim | semibreve | breve | ≤ 2 breves | ≤ 4 breves | longer | movement-opening | median | mean |");
        sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|");
        foreach (var g in used) sb.AppendLine(g.RestRow());
        sb.AppendLine();
        sb.AppendLine("Other voices sounding at the instant a voice enters (non-opening entries):");
        sb.AppendLine();
        sb.AppendLine("| pieces | entries | mean | none | one | two | three |");
        sb.AppendLine("|---|---|---|---|---|---|---|");
        foreach (var g in used) sb.AppendLine(g.EntryRow());
        if (skipped > 0) sb.AppendLine($"\n{skipped} generated pieces skipped (not four voices).");
        if (!FormPlans.IsEmpty) sb.AppendLine().AppendLine(FormPlanReport());
        if (!Labor.IsEmpty) sb.AppendLine().AppendLine(LaborReport());
        if (!HotSpots.IsEmpty || !CfOffers.IsEmpty) sb.AppendLine().AppendLine(HotSpotReport());
        else if (!CantusCrossings.IsEmpty)
            // Every seed solved: the C120 sections still report the sung lines.
        {
            sb.AppendLine().AppendLine(CantusCrossingReport()).AppendLine(InnerAboveReport());
            if (UnisonWhyOn) sb.AppendLine(InnerAboveUnisonReport());
            if (!ContinueChecks.IsEmpty) sb.AppendLine(ContinueReport());
        }
        foreach (var f in failures) sb.AppendLine($"  {f}");

        JointVoiceSearchEngine.ProbeCrotchetRunPreference = null;
        JointVoiceSearchEngine.ProbePhaseShape = 0;
        JointVoiceSearchEngine.ProbeJointRetries = false;
        JointVoiceSearchEngine.ProbePhraseBudgetScale = 1.0;
        JointVoiceSearchEngine.ProbeMaxAttempts = 0;
        JointVoiceSearchEngine.ProbeInnerCantusUnisonRefused = false;
        JointVoiceSearchEngine.ProbeInnerCantusUnisonOnlyIfForced = false;
        JointVoiceSearchEngine.ProbeInnerCantusUnisonRefuseShare = 1.0;
        JointVoiceSearchEngine.ProbePeakRetouchPrice = null;
        JointVoiceSearchEngine.ProbePeakDepartureStepPreference = null;
        JointVoiceSearchEngine.ProbeFuturePinLicence = false;
        JointVoiceSearchEngine.ProbeThirdSkipPrice = null;
        File.WriteAllText(outPath, sb.ToString());
        if (Environment.GetEnvironmentVariable("SOLO_CAUSE_OUT") is { Length: > 0 } causesOut)
            WriteSoloCauses(pieces, failures, causesOut);
    }

    /// <summary>Where the generator's one-voice time comes from (2026-11-03, before the
    /// sing-through build): fresh pieces only, each read against the joint-search request
    /// it was solved from (MultiVoiceComposer.ProbeRequestBuilt). Every stretch where one
    /// voice sounds is cut at the given notes' edges and each piece classed — outside every
    /// given note (the gap between two given notes: the phrase breath); inside one where a
    /// silent voice's given note is removed for an imitation entry's delay (C20); removed
    /// for a seam's planned rest (C34) only; or neither (rests the figures write). Run by
    /// hand (SOLO_CAUSE_OUT set; SOLO_PROBE_RECORDS supplies the agent, SOLO_PROBE_SEEDS
    /// and _SECONDS the pieces).</summary>
    [Fact]
    public void MeasureSoloCauses()
    {
        string? outPath = Environment.GetEnvironmentVariable("SOLO_CAUSE_OUT");
        if (string.IsNullOrEmpty(outPath)) return;
        // With TEXTURE_PROBE_OUT set too, the texture fact writes this report
        // from its own pieces, so the seeds are composed once.
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("TEXTURE_PROBE_OUT"))) return;
        var failures = new List<string>();
        var pieces = CollectPieces(null, Environment.GetEnvironmentVariable("SOLO_PROBE_RECORDS"),
            Seeds(), Seconds(), failures);
        WriteSoloCauses(pieces, failures, outPath);
    }

    private static void WriteSoloCauses(IEnumerable<ProbePiece> all, List<string> failures, string outPath)
    {
        var pieces = all.Where(p => p.Source == "fresh" && p.Request is not null).ToList();
        var time = new Dictionary<string, double>();
        double total = 0, oneVoice = 0;
        foreach (var p in pieces)
        {
            var req = p.Request!;
            var given = req.FixedVoices[0].Events;
            int slots = req.FreeSlots.Count;
            var entryRemoved = Enumerable.Range(0, slots).Select(_ => new HashSet<int>()).ToArray();
            var seamRemoved = Enumerable.Range(0, slots).Select(_ => new HashSet<int>()).ToArray();
            // C107's half-bar rests: the given note whose second half the voice rests.
            var halfRest = Enumerable.Range(0, slots).Select(_ => new Dictionary<int, long>()).ToArray();
            foreach (var point in req.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                foreach (var entry in point.Entries)
                {
                    for (int g = entry.RestFromGivenIndex(point.FirstGivenIndex); g < entry.EntryGivenIndex; g++) entryRemoved[entry.Slot].Add(g);
                    int h = entry.HalfRestGivenIndex(point.FirstGivenIndex);
                    if (h >= 0 && h < given.Count)
                        halfRest[entry.Slot][h] = given[h].StartChronons + given[h].LengthChronons / 2;
                }
            bool EntryRestAt(int s, int g, long t) =>
                entryRemoved[s].Contains(g) || (halfRest[s].TryGetValue(g, out long from) && t >= from);
            foreach (var seam in req.SeamPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Texture.SeamPlanEntry>())
                foreach (int slot in seam.RestingSlots)
                    for (int g = Math.Max(0, seam.RestFromGivenIndex); g < seam.RestEntryGivenIndex; g++) seamRemoved[slot].Add(g);

            // The one-voice spans, by the same sweep as above.
            var events = p.Voices.SelectMany(v => v.Where(n => n.End > n.Start).SelectMany(n => new[] { (n.Start, +1), (n.End, -1) }))
                .OrderBy(e => e.Item1).ThenBy(e => e.Item2).ToList();
            long first = events[0].Item1, last = events[^1].Item1;
            total += (last - first) / p.Semibreve;
            var cuts = new SortedSet<long>(given.SelectMany(e => new[] { e.StartChronons, e.StartChronons + e.LengthChronons }));
            foreach (var hr in halfRest) foreach (long from in hr.Values) cuts.Add(from);
            int sounding = 0;
            for (int i = 0; i < events.Count; i++)
            {
                long tick = events[i].Item1;
                sounding += events[i].Item2;
                while (i + 1 < events.Count && events[i + 1].Item1 == tick) { i++; sounding += events[i].Item2; }
                long next = i + 1 < events.Count ? events[i + 1].Item1 : tick;
                if (sounding != 1 || next <= tick) continue;
                var bounds = new List<long> { tick };
                bounds.AddRange(cuts.GetViewBetween(tick + 1, next - 1));
                bounds.Add(next);
                for (int k = 0; k + 1 < bounds.Count; k++)
                {
                    long a = bounds[k], b = bounds[k + 1];
                    long mid = (a + b) / 2;
                    int g = -1;
                    for (int x = 0; x < given.Count; x++)
                        if (given[x].StartChronons <= mid && mid < given[x].StartChronons + given[x].LengthChronons) { g = x; break; }
                    string cause;
                    if (g < 0) cause = "outside every given note (the breath between two given notes)";
                    else
                    {
                        int nE = Enumerable.Range(0, slots).Count(s => EntryRestAt(s, g, mid));
                        int nS = Enumerable.Range(0, slots).Count(s => seamRemoved[s].Contains(g) && !EntryRestAt(s, g, mid));
                        cause = nE > 0 ? $"an entry rest ({nE} voice{(nE == 1 ? "" : "s")} resting for an entry{(nS > 0 ? ", with a seam rest" : "")})"
                            : nS > 0 ? "a seam rest only"
                            : "neither (rests the figures write)";
                    }
                    double len = (b - a) / p.Semibreve;
                    time[cause] = time.GetValueOrDefault(cause) + len;
                    oneVoice += len;
                }
            }
        }

        var sb = new StringBuilder();
        sb.AppendLine($"Fresh pieces {pieces.Count}, {total:0} semibreves; one voice sounding {oneVoice:0.0} semibreves ({oneVoice * 100 / Math.Max(1, total):0.0}% of the time).");
        var delayed = pieces.SelectMany(p => (p.Request!.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
            .SelectMany(pt => pt.Entries.Where(e => e.EntryGivenIndex > pt.FirstGivenIndex)
                .Select(e => (Delay: e.EntryGivenIndex - pt.FirstGivenIndex, e.RestMinims)))).ToList();
        var points = pieces.SelectMany(p => p.Request!.ImitationPlans
            ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>()).ToList();
        int planned = points.Sum(pt => pt.Entries.Count);
        int sharing = points.Sum(pt => pt.Entries.Count - pt.Entries.Select(e => e.EntryGivenIndex).Distinct().Count());
        sb.AppendLine($"Points {points.Count}; entries per point {string.Join(" ", points.GroupBy(pt => pt.Entries.Count).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}; "
            + $"entries sharing their given note with an earlier entry of the point {sharing} of {planned} ({sharing * 100.0 / Math.Max(1, planned):0.0}%; "
            + $"the corpus's four-voice points 2.5%).");
        // C109: voices stating per point (distinct slots, points of two or
        // more), against the corpus's four-part points by PARTS.
        var stating = points.Select(pt => pt.Entries.Select(e => e.Slot).Distinct().Count()).Where(n => n >= 2).ToList();
        sb.AppendLine($"Voices stating, points of two or more ({stating.Count}): "
            + string.Join("  ", stating.GroupBy(n => n).OrderBy(g => g.Key).Select(g => $"{g.Key}: {g.Count() * 100.0 / Math.Max(1, stating.Count):0.0}%"))
            + "  (the corpus's four-part points 2: 47.5%, 3: 25.2%, 4: 27.3%).");
        // C109: each point's length, first entry to the next point's first
        // entry, by voices stating; and the entries carried into the next point.
        var lengths = new List<(int N, double Sb)>();
        int carried = 0;
        foreach (var p in pieces)
        {
            var g = p.Request!.FixedVoices[0].Events;
            var pts = (p.Request!.ImitationPlans ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Imitation.ImitationPlanEntry>())
                .OrderBy(pt => pt.FirstGivenIndex).ToList();
            for (int k = 0; k + 1 < pts.Count; k++)
            {
                int n = pts[k].Entries.Select(e => e.Slot).Distinct().Count();
                if (n >= 2) lengths.Add((n, (g[pts[k + 1].FirstGivenIndex].StartChronons - g[pts[k].FirstGivenIndex].StartChronons) / p.Semibreve));
                carried += pts[k].Entries.Count(e => e.Pins.Any(pin => pin.GivenIndex >= pts[k + 1].FirstGivenIndex));
            }
        }
        sb.AppendLine("Point length, first entry to the next point's first entry (median semibreves): "
            + string.Join("  ", lengths.GroupBy(x => x.N).OrderBy(x => x.Key).Select(x =>
            {
                var a = x.Select(y => y.Sb).OrderBy(y => y).ToList();
                return $"{x.Key} voices {a[(a.Count - 1) / 2]:0.#} (n {a.Count})";
            }))
            + $"  (corpus four-part 2: 5, 3: 7, 4: 11); entries carrying their statement into the next point {carried}.");
        // C109: the cadences, and how many voices each one's plan keeps.
        double music = pieces.Sum(p => (p.Request!.FixedVoices[0].Events[^1].StartChronons + p.Request!.FixedVoices[0].Events[^1].LengthChronons) / p.Semibreve);
        var cadences = pieces.SelectMany(p => p.Request!.CadencePlans
            ?? Array.Empty<Zylafaun.Services.Generators.Counterpoint.Cadences.CadencePlanEntry>()).ToList();
        int phrasesTotal = pieces.Sum(p => p.Request!.Phrases.Count);
        sb.AppendLine($"Pieces' length {music:0} semibreves, {music / Math.Max(1, pieces.Count):0.0} a piece; phrases (each closing in a cadence) {phrasesTotal}, "
            + $"one per {music / Math.Max(1, phrasesTotal):0.0} semibreves; cadence plans {cadences.Count}, voices in a plan "
            + string.Join(" ", cadences.GroupBy(c => c.Voices.Count).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))
            + "  (corpus four-part cadences: parts sounding at the arrival 4: 64%, 3: 34%, 2: 3%; inside a point 4: 39%, 3: 56%, 2: 5%).");
        sb.AppendLine($"Delayed entries {delayed.Count}: with a drawn rest {delayed.Count(d => d.RestMinims >= 0)}; "
            + $"rest shorter than the delay {delayed.Count(d => d.RestMinims >= 0 && d.RestMinims < 2 * d.Delay)}; "
            + $"delays (given notes) {string.Join(" ", delayed.GroupBy(d => d.Delay).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}; "
            + $"rests (minims) {string.Join(" ", delayed.Where(d => d.RestMinims >= 0).GroupBy(d => d.RestMinims).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}.");
        sb.AppendLine();
        sb.AppendLine("| cause | semibreves | share of one-voice time | per 100 sb of music |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var (cause, len) in time.OrderByDescending(kv => kv.Value))
            sb.AppendLine($"| {cause} | {len:0.0} | {len * 100 / Math.Max(1e-9, oneVoice):0.0}% | {len * 100 / Math.Max(1, total):0.00} |");
        foreach (var f in failures) sb.AppendLine($"  {f}");
        File.WriteAllText(outPath, sb.ToString());
    }
}
