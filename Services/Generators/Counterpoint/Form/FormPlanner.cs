using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint.Figures;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.Counterpoint.Form
{
    // ─────────────────────────────────────────────────────────────────────────
    // Free-fabric Phase 2 (plan §6; rulings C34/C37/C39): the multi-point
    // FormPlanner. Given a POINT COUNT (C37.2: the length authority of a pure
    // generator run; a commissioned span will FIT a count instead when that
    // deployment arrives), it draws the whole form from the measured corpus
    // tables — point lengths from the inter-cadence distribution, cadence
    // degrees from the §2.8 mix, the piece ending from the 28/37 rate
    // (C37.1), and the soggetto sequence from the §9.1 subject census (a
    // fresh soggetto by default; repeats at the census's tercile rates,
    // echoing RECENT soggetti, never forcing the opening back).
    //
    // Every draw is a marginal-distribution draw — his standing C37.1 caveat
    // is recorded over all of them: this is the ACCEPTED INTERIM for
    // context-conditioned choice.
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// The form draw's options. Ruling C202 (2026-12-24): the figures — the points' lengths,
    /// the elisions, the soggetti that come back, the runs handed from voice to voice — are the
    /// STYLE's (<see cref="FormProfile"/>, where each stands with its source); what remains
    /// here are the design switches.
    /// </summary>
    /// <param name="Form">The style's figures; null = Palestrina's.</param>
    /// <param name="Cadence">Ruling C156 (2026-11-25): the style's cadence
    /// profile, whose seven cadence-degree shares (<see
    /// cref="CadenceProfile.DegreeShares"/>) each point's close is drawn among.
    /// Null = the shipped figures, the profile's own defaults (Palestrina's,
    /// 9,806 cadences). Until C156 the planner held its own copy of them as
    /// seven whole-number weights, 42/23/16/5/6/4/4.</param>
    /// <remarks>His ruling 2026-08-21: the four remainder degrees carry their
    /// OWN measured shares. They were one shared value of 5 apiece under a
    /// comment saying the per-degree remainder was not measured — the corpus
    /// HAD been measured per degree all along ("Movement finals and cadence
    /// degrees" in Tools/PalestrinaCorpus/Results/PALESTRINA_ANALYSIS.md,
    /// 9,806 cadences over 102 mass lines): final 42.4%, fifth 23.2%, fourth
    /// 15.8%, second 4.8%, third 6.0%, sixth 4.0%, seventh 3.9%. The even
    /// spread made the sixth a quarter likelier than measured and the third a
    /// sixth less likely.</remarks>
    /// <param name="LastPointOnFinalRate">C37.1 / §2.8: the last suspension
    /// cadence is on the final in 28 of 37 movements.</param>
    /// <param name="ElisionCloseClearanceSemitones">Ruling C87 (2026-09-04, his
    /// choice among the ISS-220 C-B corridor responses): a drawn elision is
    /// REVOKED — the boundary keeps the C46 breath — when the two closes it
    /// joins lie a step or less apart (pitch-class distance 1 to this many
    /// semitones; identical closes are exempt, they pose no re-approach
    /// scarcity). Two elided closes that near each other leave the texture no
    /// room to re-approach: at an extra-modal-fifth close every voice holds
    /// exactly one admissible pitch class, and the seed-2002 probe showed the
    /// elided C-B pair exhausting the whole search. [DESIGNER] default 2 (a
    /// whole tone); 0 turns the revocation off.</param>
    public sealed record FormPlannerOptions(
        FormProfile? Form = null,
        int ElisionCloseClearanceSemitones = 2,
        CadenceProfile? Cadence = null,
        double LastPointOnFinalRate = 28.0 / 37.0,
        // Ruling C202: the style's imitation figures, read here only with CorpusPointSpans;
        // null = Palestrina's.
        ImitationProfile? Imitation = null,
        // Ruling C109 (2026-11-03): a point of imitation draws how many voices
        // state its soggetto (Imitation.EntryCounts), takes the length its
        // entries need (C110: their corpus gaps, then the last one's
        // statement and close, or only its beginning where the point elides),
        // and is cut into stretches each ending in a cadence, drawn from
        // PointLengthWeights — the point's later entries come after the
        // cadences inside it. False = one cadence per point, its length
        // drawn from PointLengthWeights (the state before C109). Not stored
        // in agent files. C109 first amendment (2026-11-03, his "yes."):
        // OFF by default until the search solves these points about as fast
        // as the one-cadence points — 63 of 96 four-voice pieces of the old
        // length solved within a minute against 81; the probe measures with
        // it on (SOLO_PROBE_SPANS=on).
        bool CorpusPointSpans = false,
        // Ruling C110 (2026-11-03): with CorpusPointSpans, each follower's gap
        // is drawn from the corpus by voices stating and the entry's place
        // (Imitation.EntryGaps) — a short first gap, wider ones after — among
        // the gaps where the soggetto sounds well against itself. False = every
        // follower at the soggetto's one lag (C71/C72). Not stored in agent
        // files.
        bool CorpusEntryGaps = true,
        // Ruling C111 (2026-11-04): with CorpusPointSpans, a cadence inside a
        // point whose closing tones would clash with a soggetto tone stated at
        // its arrival is moved — the boundary between its stretch and the
        // next shifts a semibreve at a time, as far as the stretches allow —
        // to the nearest place where the soggetto sounds well with it; where
        // none exists, the clashing voice ends its statement just before the
        // arrival (InnerCadenceFitting). Its degree and the entries stay as
        // drawn. False = cadences and statements as drawn, clash or not. Not
        // stored in agent files; nothing without CorpusPointSpans.
        bool ClearInnerCadencesOfSoggetto = true)
    {
        public static FormPlannerOptions PracticeDefault { get; } = new();
    }

    /// <summary>
    /// Draws the multi-point FormPlan. The chant stays the SOURCE of soggetti
    /// (C23): soggetti come from the C32 vocabulary in chant order, each at
    /// its own chant pitch.
    /// </summary>
    public static class FormPlanner
    {
        /// <summary>MEASUREMENT HOOK, normally null (his order 2026-09-03, the seed-2002
        /// dead-end probe: "do the measurement first"): a probe or test may set this to
        /// rewrite the drawn plan — e.g. overriding cadence tones — before the composer
        /// consumes it, so a hypothesis about the draw can be tested without changing any
        /// production behavior. Every production caller leaves it null; it is applied
        /// after the draw and BEFORE the C87 de-elision pass, which is a function of the
        /// plan's closes — a rewritten plan gets the same de-elision the same closes
        /// would get in production. InternalsVisibleTo gives Zylafaun.Tests
        /// access.</summary>
        internal static Func<FormPlan, FormPlan>? ProbePlanFilter;

        /// <summary>
        /// Null when the vocabulary holds no soggetto (nothing to build points
        /// from). Fresh soggetti are taken in chant order; a drawn repeat
        /// echoes one of the recent-window soggetti; when the vocabulary is
        /// exhausted every further point is a (forced) repeat. A drawn length
        /// under the point's own floor — its soggetto plus one closing
        /// semibreve — is raised to the floor, so the realized distribution is
        /// truncated from below relative to the corpus table.
        /// </summary>
        public static FormPlan? Plan(
            int pointCount,
            IReadOnlyList<VoiceEvent> cfEvents,
            FigureVocabulary vocabulary,
            ModeContext mode,
            FormPlannerOptions options,
            long seed,
            int voiceCount = 0,
            int soggettoToneCount = 4)
        {
            if (pointCount <= 0)
                throw new ArgumentException("A form needs at least one point.", nameof(pointCount));
            var form = options.Form ?? PalestrinaCorpusProfiles.Form;

            long w = checked((long)ChrononTime.CHRONONS_PER_WHOLE_NOTE);
            var soggetti = vocabulary.Figures
                .Where(f => f.Kind == FigureKind.Soggetto
                         && f.FirstGivenIndex >= 0 && f.FirstGivenIndex < cfEvents.Count)
                .OrderBy(f => f.Phrase)
                .ToList();
            if (soggetti.Count == 0) return null;

            var unused = new Queue<MelodicFigure>(soggetti);
            var recent = new List<MelodicFigure>();
            var points = new List<FormPointPlan>(pointCount);

            for (int i = 0; i < pointCount; i++)
            {
                // 1. The soggetto: fresh by default; a repeat at the census
                //    tercile rate, echoing recent material.
                int tercile = Math.Min(2, 3 * i / pointCount);
                bool repeat = recent.Count > 0
                    && (unused.Count == 0
                        || Draw(seed, i, 1) < form.RepeatRateByTercile[tercile]);
                MelodicFigure soggetto;
                if (repeat)
                {
                    int reach = Math.Clamp(form.RepeatRecentWindow, 1, recent.Count);
                    soggetto = recent[recent.Count - 1 - (int)(Draw(seed, i, 2) * reach)];
                }
                else
                {
                    soggetto = unused.Dequeue();
                }
                if (!repeat) recent.Add(soggetto);

                // 2. The length: the corpus table, floored at soggetto + close.
                int semibreves = WeightedLength(form.PointLengthWeights, Draw(seed, i, 3));
                long soggettoDur = soggetto.CanonicalDurations.Sum();
                int floor = (int)((soggettoDur + w - 1) / w) + 1;
                if (semibreves < floor) semibreves = floor;

                // 2a. Ruling C109: the voices stating the soggetto and a length
                //     to hold their entries, from the corpus; the point is cut
                //     into stretches each ending in a cadence, the first of
                //     them the length drawn in step 2. Under three voices, or
                //     with the switch off, the point stays one stretch.
                int voicesStating = 0;
                List<int>? spanLengths = null;
                Imitation.SoggettoImitationDesign? design = null;
                List<int>? entryGaps = null;
                if (options.CorpusPointSpans && voiceCount >= 3)
                {
                    voicesStating = Imitation.EntryCounts.Draw(seed, i, voiceCount, voiceCount, options.Imitation);
                    int firstSpan = semibreves;
                    // C110: the point's length follows from its entries — the
                    // corpus's gaps before them, then the last one's
                    // statement and close (or, where the point elides, only
                    // its beginning) — never below the first stretch.
                    int total = firstSpan;
                    int[] scale = mode.PitchClasses.IsDefaultOrEmpty ? Array.Empty<int>()
                        : mode.PitchClasses.Select(pc => ((pc % 12) + 12) % 12).Distinct().OrderBy(x => x).ToArray();
                    var soggettoTones = SoggettoTones(soggetto, cfEvents[soggetto.FirstGivenIndex].Pitch,
                        mode, scale, soggettoToneCount);
                    if (soggettoTones.Count >= 2 && scale.Length >= 5)
                    {
                        design = Imitation.SoggettoImitationDesign.Draw(seed, soggettoTones, scale, style: options.Imitation, opensThePiece: i == 0);
                        // The given notes the entries need: the last follower
                        // at (voices − 1) lags, its statement, and the
                        // three-note cadence zone it may not reach into. The
                        // point's given notes are its soggetto's tones and one
                        // per semibreve after them. Where the point elides
                        // into the next, its last entries may carry their
                        // statements past its close into the next point, as
                        // the corpus's points overlap: the last follower need
                        // only BEGIN by the point's last note. (The elision is
                        // the step 4 draw, read here; a C87 revocation later
                        // leaves a late statement to the planner's own
                        // fitting.)
                        bool elidesAfter = i < pointCount - 1 && Draw(seed, i, 6) < form.ElisionRate;
                        // C110: each follower's own gap from the corpus,
                        // among the gaps where the soggetto sounds well
                        // against itself under its drawn rhythm and interval.
                        int toLastEntry = (voicesStating - 1) * Math.Max(1, design.LagGivenNotes);
                        if (options.CorpusEntryGaps && voicesStating >= 2)
                        {
                            var d = design;
                            entryGaps = Enumerable.Range(1, voicesStating - 1)
                                .Select(k => Imitation.EntryGaps.Draw(seed, i, voiceCount, voicesStating, k,
                                    gap => Imitation.SoggettoImitationDesign.SoundsWellAgainstItself(
                                        soggettoTones, scale, d.HeadRhythm, gap, d.EntryIntervalSemitones, elidedParity: false)))
                                .ToList();
                            toLastEntry = entryGaps.Sum();
                        }
                        int need = toLastEntry
                            + (elidesAfter
                                ? 1
                                : (design.AtBarMiddle is bool middle ? Imitation.SoggettoImitationDesign.BarsNeeded(design.HeadRhythm, soggettoTones.Count, middle)
                                    : Imitation.SoggettoImitationDesign.NotesNeeded(design.HeadRhythm, soggettoTones.Count)) + 3);
                        int soggettoSemibreves = (int)((soggettoDur + w - 1) / w);
                        total = Math.Max(total, need - soggetto.ToneCount + soggettoSemibreves);
                    }
                    total = Math.Max(total, firstSpan);
                    spanLengths = ProbeOneStretchPerPoint
                        ? new List<int> { total }
                        : DrawSpanLengths(total, firstSpan, form, seed, i);
                    semibreves = total;
                }

                // 3. The cadence degree: the last point per C37.1, the rest
                //    per the §2.8 mix; realized as the pitch of that degree's
                //    class nearest the mode's final.
                bool lastPoint = i == pointCount - 1;
                int degreeSteps = lastPoint && Draw(seed, i, 4) < options.LastPointOnFinalRate
                    ? 0
                    : DrawDegreeSteps(options, Draw(seed, i, 5), excludeFinal: lastPoint);
                int cadenceTone = NearestOfDegree(degreeSteps, mode);

                // 3a. Ruling C109: each inner stretch closes on a degree drawn
                //     from the same §2.8 mix; the last closes on the point's.
                IReadOnlyList<FormCadenceSpan>? spans = null;
                if (spanLengths is { Count: > 1 })
                    spans = spanLengths.Select((len, k) => new FormCadenceSpan(len,
                            k == spanLengths.Count - 1 ? cadenceTone
                            : NearestOfDegree(DrawDegreeSteps(options, SpanDraw(seed, i, 32 + k)), mode)))
                        .ToList();

                // 4. The boundary after this point (ruling C72): elide at the
                //    corpus rate; the rest keep the C46 breath. The last
                //    point has no boundary after it.
                bool elides = !lastPoint && Draw(seed, i, 6) < form.ElisionRate;

                // 5. The planned run chains (ruling C89): drawn onto the
                //    point beside its close. The point's interior filler
                //    count mirrors the emitter's arithmetic exactly (soggetto,
                //    then whole-semibreve fillers, then the close carrying
                //    the lattice fraction — C45); a chain needs two fillers
                //    (it is a cross-voice technique). At most one chain per
                //    point is drawn — a stated simplification (the corpus
                //    rate makes two in one point rare). The start position is
                //    a FREE seeded draw over the interior: the C88 run-context
                //    battery found no mesoscale placement law, and the
                //    freedom of occasion is kept deliberately.
                long pointLen = semibreves * w;
                long remaining = pointLen - soggettoDur;
                long closeLength = w + remaining % w;
                int fillers = (int)((remaining - closeLength) / w);
                IReadOnlyList<PlannedRunChain>? chains = null;
                if (form.HandedChainsPer100Semibreves > 0 && fillers >= 2)
                {
                    double rateScale = i == 0 ? form.FirstPointRunRateScale
                        : lastPoint ? form.LastPointRunRateScale : 1.0;
                    double p = Math.Min(1.0,
                        form.HandedChainsPer100Semibreves / 100.0 * semibreves * rateScale);
                    if (ChainDraw(seed, i, 0) < p)
                    {
                        int segs = WeightedSegments(
                            form.ChainSegmentWeights, ChainDraw(seed, i, 1));
                        if (segs > fillers) segs = fillers;
                        int start = (int)(ChainDraw(seed, i, 2) * (fillers - segs + 1));
                        chains = new[] { new PlannedRunChain(start, segs) };
                    }
                }

                points.Add(new FormPointPlan(
                    LengthChronons: pointLen,
                    Soggetto: soggetto,
                    SoggettoStartTone: cfEvents[soggetto.FirstGivenIndex].Pitch,
                    CadenceTone: cadenceTone,
                    ElidesIntoNext: elides,
                    PlannedRunChains: chains,
                    VoicesStating: voicesStating,
                    Spans: spans,
                    Design: design,
                    EntryGaps: entryGaps));
            }

            var plan = new FormPlan(points);
            if (ProbePlanFilter is not null) plan = ProbePlanFilter(plan);
            return DeElideCrowdedBoundaries(plan, options.ElisionCloseClearanceSemitones);
        }

        /// <summary>Ruling C87 (2026-09-04): revoke a drawn elision whose two
        /// closes lie a step or less apart — pitch-class distance 1 to
        /// <see cref="FormPlannerOptions.ElisionCloseClearanceSemitones"/>
        /// semitones; identical closes keep their elision. The boundary falls
        /// back to the C46 breath, giving the texture room to re-approach —
        /// without it the seed-2002 elided C-B close pair (B's fifth is
        /// extra-modal, so every voice held exactly one admissible pitch
        /// class) exhausted the whole search. Runs after ProbePlanFilter: the
        /// pass is a function of the plan's closes, however they were set.</summary>
        private static FormPlan DeElideCrowdedBoundaries(FormPlan plan, int clearance)
        {
            List<FormPointPlan>? edited = null;
            List<string>? revoked = null;
            for (int i = 0; i < plan.Points.Count - 1; i++)
            {
                if (!plan.Points[i].ElidesIntoNext) continue;
                var pts = edited ?? (IReadOnlyList<FormPointPlan>)plan.Points;
                int d = Math.Abs(pts[i + 1].CadenceTone - pts[i].CadenceTone) % 12;
                int classDistance = Math.Min(d, 12 - d);
                if (classDistance == 0 || classDistance > clearance) continue;
                edited ??= plan.Points.ToList();
                edited[i] = edited[i] with { ElidesIntoNext = false };
                (revoked ??= new()).Add(
                    $"points {i + 1}-{i + 2} (closes {pts[i].CadenceTone} and {pts[i + 1].CadenceTone}, {classDistance} semitone(s) apart)");
            }
            if (revoked is not null)
                TraceLogger.LogInspectorEvent("FreeFabric",
                    $"C87 de-elision: {string.Join("; ", revoked)} — the boundary keeps the C46 breath instead.");
            return edited is null ? plan : new FormPlan(edited);
        }

        /// <summary>
        /// The vocabulary the solved piece rides (C32 Phase B): each point's
        /// source-phrase figures re-labeled with the POINT index, so the
        /// engine's per-phrase lookup finds the figures the point actually
        /// states. Source given-note indices are kept (provenance).
        /// </summary>
        public static FigureVocabulary BuildPointVocabulary(
            FormPlan plan, FigureVocabulary source)
        {
            var figures = new List<MelodicFigure>();
            int headIndex = -1;
            // Ruling C109: a point of several stretches is several phrases;
            // each of them carries the point's figures, since its entries
            // state the soggetto in any of them. A one-stretch point keeps the
            // phrase index equal to the point index, as before.
            var pointOfPhrase = FormPlanScaffoldEmitter.PointOfPhrase(plan);
            for (int phrase = 0; phrase < pointOfPhrase.Length; phrase++)
            {
                int i = pointOfPhrase[phrase];
                // The source phrase's OWN figures only — FiguresForPhrase
                // would add the source vocabulary's head figure to every
                // group, duplicating it across the points. The point
                // vocabulary's own HeadFigureIndex restores the everywhere-
                // statable head at engine time.
                int sourcePhrase = plan.Points[i].Soggetto.Phrase;
                foreach (var figure in source.Figures.Where(f => f.Phrase == sourcePhrase))
                {
                    if (i == 0 && headIndex < 0 && figure.Kind == FigureKind.Soggetto)
                        headIndex = figures.Count;
                    figures.Add(figure with { Phrase = phrase });
                }
            }
            return new FigureVocabulary(figures, headIndex);
        }

        private static int WeightedLength(
            IReadOnlyList<(int Semibreves, int Weight)> table, double draw)
        {
            int total = table.Sum(e => e.Weight);
            double mark = draw * total;
            foreach (var (semibreves, weight) in table)
            {
                mark -= weight;
                if (mark < 0) return semibreves;
            }
            return table[^1].Semibreves;
        }

        /// <summary>§2.8 as scale steps above the final: the final itself,
        /// the 5th (+4 steps), the 4th (+3), the 2nd (+1), 3rd (+2), 6th (+5)
        /// and 7th (+6), each at its own measured weight.
        /// <para><paramref name="excludeFinal"/> drops the final from the
        /// table (his ruling 2026-08-21: a realized rate must equal its
        /// measured value). The LAST point takes the final outright at the
        /// measured 28/37; when that draw fails it must land on some OTHER
        /// degree, because a fall-through that could re-draw the final counted
        /// it twice and put the realized last-cadence-on-final rate at 86.4%
        /// against the corpus's 75.7%.</para></summary>
        private static int DrawDegreeSteps(
            FormPlannerOptions options, double draw, bool excludeFinal = false)
        {
            // C156: the shares are the style's (the profile's defaults when the
            // style states none); a share below 0 counts as 0.
            var table = (options.Cadence ?? PalestrinaCorpusProfiles.Cadence).DegreeShares()
                .Select(e => (e.Steps, Weight: excludeFinal && e.Steps == 0 ? 0.0 : Math.Max(0.0, e.Share)))
                .ToArray();
            double total = table.Sum(e => e.Weight);
            double mark = draw * total;
            foreach (var (steps, weight) in table)
            {
                mark -= weight;
                if (mark < 0) return steps;
            }
            // The rounding tail: the final normally, but never where the final
            // is the one degree this draw may not return.
            return excludeFinal ? 4 : 0;
        }

        /// <summary>The pitch of the degree's class nearest the final, so the
        /// scaffold's closes stay in the chant's register.</summary>
        private static int NearestOfDegree(int degreeSteps, ModeContext mode)
        {
            if (degreeSteps == 0) return mode.Finalis;
            int walked = FormPlanScaffoldEmitter.StepDegrees(mode.Finalis, degreeSteps, mode);
            int offset = ((walked - mode.Finalis) % 12 + 12) % 12;
            return offset <= 6 ? mode.Finalis + offset : mode.Finalis + offset - 12;
        }

        /// <summary>A deterministic draw in [0, 1) from (seed, point, salt) —
        /// SplitMix64 finalization, the SeamPlanner's pattern; no framework
        /// RNG, so the value can never drift between runtimes.</summary>
        private static double Draw(long seed, int point, int salt)
        {
            ulong z = (ulong)seed + 0x9E3779B97F4A7C15UL * (ulong)(point * 8 + salt + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>C89: the chain draws' own stream. Draw's salt space is
        /// 8 per point and salts 1-6 stand occupied; a SEPARATE offset
        /// constant gives the chain draws an independent stream without
        /// touching any existing draw — every pre-C89 field of every seeded
        /// plan is unchanged.</summary>
        private static double ChainDraw(long seed, int point, int salt)
        {
            ulong z = (ulong)seed + 0xD1B54A32D192ED03UL * (ulong)(point * 8 + salt + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>C109: the point-span draws' own stream, a third offset
        /// constant, so no earlier draw of any seeded plan changes. Salts 1-31
        /// are the stretch lengths; 32 and up the inner close degrees.</summary>
        private static double SpanDraw(long seed, int point, int salt)
        {
            ulong z = (ulong)seed + 0xC109C109A5A5A5A5UL * (ulong)(point * 64 + salt + 1);
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / (1UL << 53));
        }

        /// <summary>Probe (2026-11-03, the C109 slowdown): every point stays one
        /// stretch — its voices stating, entry gaps and length as drawn, but no
        /// cadence inside it. False in production.</summary>
        internal static bool ProbeOneStretchPerPoint;

        /// <summary>C109: a stretch is at least two semibreves — its cadence
        /// needs its penultimate and closing notes in its own phrase
        /// ([DESIGNER]).</summary>
        private const int MinSpanSemibreves = 2;

        /// <summary>C109: cuts a point of <paramref name="total"/> semibreves
        /// into stretches: the first is <paramref name="first"/> (the step 2
        /// draw, already floored to hold the soggetto and a close), the rest
        /// drawn from the inter-cadence table in turn, each at least two
        /// semibreves; the last takes what remains, and a remainder under two
        /// joins the stretch before it.</summary>
        private static List<int> DrawSpanLengths(
            int total, int first, FormProfile form, long seed, int point)
        {
            var lengths = new List<int> { Math.Min(first, total) };
            int used = lengths[0], salt = 1;
            while (total - used > 0)
            {
                int left = total - used;
                int next = Math.Max(MinSpanSemibreves,
                    WeightedLength(form.PointLengthWeights, SpanDraw(seed, point, Math.Min(31, salt++))));
                if (left - next < MinSpanSemibreves)
                {
                    if (left >= MinSpanSemibreves) lengths.Add(left);
                    else lengths[^1] += left;
                    break;
                }
                lengths.Add(next);
                used += next;
            }
            return lengths;
        }

        /// <summary>C109: the soggetto the imitation planner will read from the
        /// scaffold — the soggetto's tones realized from its start tone over
        /// the mode's degrees, as the emitter writes them, the first
        /// max(2, <paramref name="soggettoToneCount"/>) of them, cut at the
        /// first tone outside the mode's scale.</summary>
        private static List<int> SoggettoTones(
            MelodicFigure soggetto, int startTone, ModeContext mode, int[] scale, int soggettoToneCount)
        {
            var tones = new List<int> { startTone };
            int pitch = startTone;
            foreach (int step in soggetto.DegreeContour)
                tones.Add(pitch = FormPlanScaffoldEmitter.StepDegrees(pitch, step, mode));
            int k = Math.Min(Math.Max(2, soggettoToneCount), tones.Count);
            var soggettoTones = new List<int>(k);
            for (int j = 0; j < k; j++)
            {
                if (Array.IndexOf(scale, ((tones[j] % 12) + 12) % 12) < 0) break;
                soggettoTones.Add(tones[j]);
            }
            return soggettoTones;
        }

        /// <summary>C89: the segment-count draw over the measured decay
        /// table; never under two segments (a handed chain by definition).</summary>
        private static int WeightedSegments(
            IReadOnlyList<(int Segments, int Weight)> table, double draw)
        {
            int total = table.Sum(e => e.Weight);
            double mark = draw * total;
            foreach (var (segments, weight) in table)
            {
                mark -= weight;
                if (mark < 0) return Math.Max(2, segments);
            }
            return Math.Max(2, table[^1].Segments);
        }
    }
}
