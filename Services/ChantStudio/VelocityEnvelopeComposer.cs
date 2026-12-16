using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// Composes the suite's dynamics (Min/Mid/Max velocity range + Arsis-Thesis
/// arch + pitch-contour blend + semiological offset + max-delta slew) onto a set
/// of generated notes, writing the per-onset velocity values ONTO THE NOTES
/// themselves (ruling D104: velocity is note data — ZyNote.Velocity /
/// ZyAMNote.Velocity carry the result).
///
/// <para><b>Why this is a shared service.</b> The composition math used to live
/// privately inside <c>PianoRollView</c> and only ran when the Dynamics dialog's
/// OK fired. That meant plain generation (Save Asset / Generate All) produced a
/// melody whose velocities never reflected the suite's dynamics — every note kept
/// the emitter's flat fallback. This service lets the save pipeline bake the
/// dynamics onto the asset's notes at generation time, while the dialog path
/// keeps calling the same logic for live re-shaping.</para>
///
/// <para><b>Determinism.</b> Composition is a pure function of (notes, dynamics
/// parameters) — no RNG. It therefore does not affect the studio's
/// seed-reproducibility contract: the same seed still produces the same notes,
/// and the same notes + same dynamics produce the same velocities.</para>
/// </summary>
public static class VelocityEnvelopeComposer
{
    /// <summary>
    /// Summarises how far the composed dynamics excursed beyond [Min, Max] before
    /// the per-side compression folded them back into range. Diagnostics only —
    /// the dynamics always end up fitting the range.
    /// </summary>
    public readonly struct CompressionReport
    {
        public int HighExcursions { get; init; }
        public int LowExcursions { get; init; }
        public int MaxOvershoot { get; init; }
        public int MaxUndershoot { get; init; }
        public double MinScale { get; init; }
    }

    /// <summary>
    /// Builds dynamics jobs for every chant unit under <paramref name="suite"/>,
    /// matching the supplied notes to units by <see cref="ProgenitorLink.SourceWordId"/>,
    /// composes the dynamics, and writes the result ONTO THE NOTES (ruling D104:
    /// velocity is note data) via <see cref="ApplyWrites"/>.
    /// </summary>
    /// <returns>
    /// The number of note onsets written, plus a compression report. Zero writes
    /// means none of the notes carried a source-word link matching the suite tree
    /// (e.g. notes generated from a different tree) — the caller may surface that.
    /// </returns>
    public static (int Written, CompressionReport Report) ComposeInto(
        ChantSuiteNode suite,
        IEnumerable<ChannelEvent> notes)
    {
        ArgumentNullException.ThrowIfNull(suite);

        var noteList = notes as IReadOnlyList<ChannelEvent> ?? notes.ToList();
        var jobs = BuildJobs(suite, noteList);
        if (jobs.Count == 0)
            return (0, default);

        var (writes, report) = ComputeVelocityWrites(jobs);
        bool applied = ApplyWrites(noteList, writes);

        return (applied ? writes.Count : 0, report);
    }

    /// <summary>
    /// Applies composed dynamics onto the notes themselves (D104). Each write is an
    /// EFFECTIVE (sounding) value at an onset. For a <see cref="ZyNote"/> the base
    /// <see cref="ZyNote.Velocity"/> is set such that Velocity + SemiologicalOffset
    /// lands on the written value (the interpreter's term stays its own field); a
    /// <see cref="ZyAMNote"/> has no offset field, so its Velocity takes the value
    /// directly.
    /// </summary>
    public static bool ApplyWrites(
        IEnumerable<ChannelEvent> notes,
        List<(ulong Start, double Velocity01)> writes)
    {
        var byStart = new Dictionary<ulong, double>(writes.Count);
        foreach (var (s, v01) in writes) byStart[s] = v01;

        // D141 notification guard, fifth amendment: check FIRST and confirm —
        // never after the fact. Dynamics would rewrite hand-set velocities on
        // every matched note, so when any matched note is the user's — created
        // or altered by hand — the guard asks before anything is written, and
        // a Cancel writes nothing (freshly emitted notes carry no user marks,
        // so the studio's own emission path never asks).
        var toWrite = notes
            .Where(e => (e is ZyNote zn && byStart.ContainsKey(zn.AbsoluteStartTime))
                     || (e is ZyAMNote za && byStart.ContainsKey(za.AbsoluteStartTime)))
            .ToList();
        if (!NotificationGuard.ConfirmSystemChange(
                "Dynamics apply", "rewrite note velocities from the suite dynamics", toWrite))
            return false;

        foreach (var e in toWrite)
        {
            switch (e)
            {
                case ZyNote zn when byStart.TryGetValue(zn.AbsoluteStartTime, out var v01):
                    zn.Velocity = (int)Math.Round(v01 * 127.0) - (zn.SemiologicalOffset ?? 0);
                    break;
                case ZyAMNote za when byStart.TryGetValue(za.AbsoluteStartTime, out var v01):
                    za.Velocity = (int)Math.Round(v01 * 127.0);
                    break;
            }
        }
        return true;
    }

    /// <summary>
    /// Groups the supplied notes by chant unit (via the source-word link) and
    /// builds one <see cref="UnitDynamicsJob"/> per unit carrying the unit's
    /// effective dynamics parameters (unit override ?? suite value) and the
    /// per-note arch domain / depth scaling. Mirrors the logic that previously
    /// lived in <c>PianoRollView.OnSuiteIntensityApplyRequestedAsync</c>.
    ///
    /// <para>Accepts both metric (<see cref="ZyNote"/>) and a-metric
    /// (<see cref="ZyAMNote"/>) notes; non-note events are ignored. This lets
    /// Solesmes / Semiological chant be constrained to the suite's [Min,Max].</para>
    /// </summary>
    public static List<UnitDynamicsJob> BuildJobs(ChantSuiteNode suite, IEnumerable<ChannelEvent> notes)
    {
        var notesByWordId = new Dictionary<string, List<NoteView>>(StringComparer.Ordinal);
        foreach (var e in notes)
        {
            if (!TryGetNoteView(e, out var view)) continue;
            if (!notesByWordId.TryGetValue(view.WordId, out var list))
                notesByWordId[view.WordId] = list = new List<NoteView>();
            list.Add(view);
        }

        var jobs = new List<UnitDynamicsJob>();
        if (notesByWordId.Count == 0)
            return jobs;

        int unitIndex = -1;
        foreach (var unit in EnumerateChantUnits(suite))
        {
            unitIndex++;
            var wordIds = new HashSet<string>(StringComparer.Ordinal);
            CollectWordIds(unit, wordIds);
            if (wordIds.Count == 0) continue;

            var unitNotes = new List<NoteView>();
            foreach (var wid in wordIds)
                if (notesByWordId.TryGetValue(wid, out var list))
                    unitNotes.AddRange(list);
            if (unitNotes.Count == 0) continue;
            unitNotes.Sort((a, b) => a.Start.CompareTo(b.Start));

            ulong unitArchStart = unitNotes[0].Start;
            ulong unitArchEnd = unitNotes[^1].Start;

            int unitLow = int.MaxValue, unitHigh = int.MinValue;
            foreach (var n in unitNotes)
            {
                if (n.Midi < unitLow) unitLow = n.Midi;
                if (n.Midi > unitHigh) unitHigh = n.Midi;
            }

            // ArsisThesisStrengthVariabilityByPhrase: when on, each phrase's arch
            // DEPTH is scaled by how high its pitch apex climbs relative to the
            // unit's pitch range — soaring phrases breathe to full Max while
            // flatter phrases arch less. When off, every phrase arches full depth.
            bool varyDepth = unit.ArsisThesisStrengthVariabilityByPhraseOverride
                             ?? suite.ArsisThesisStrengthVariabilityByPhrase;

            double unitSpan = unitArchEnd > unitArchStart ? (double)(unitArchEnd - unitArchStart) : 0.0;

            Dictionary<string, (ulong ArchStart, ulong ArchEnd)>? archByWordId = null;
            Dictionary<string, double>? depthByWordId = null;
            // ISS-070 Stage 3a — the resolved gestalt breath, per phrase: the
            // Dynamic-dial Bias (endpoint debt) and the additive length pool
            // (Rhythmic-dial weight × normalised phrase length). Both inert at the
            // seeded Neutral default, so default output is byte-identical.
            Dictionary<string, double>? biasByWordId = null;
            Dictionary<string, double>? lengthPoolByWordId = null;
            {
                var phraseGroups = CollectPhraseGroups(unit);
                // ISS-070 Stage 3b — only the real phrases (orphan words fall back to the
                // unit-level arch) feed the structure-layer debt ledger, in document order.
                var realPhrases = phraseGroups.FindAll(g => g.Phrase != null);
                if (realPhrases.Count > 0)
                {
                    archByWordId = new Dictionary<string, (ulong, ulong)>(StringComparer.Ordinal);
                    if (varyDepth)
                        depthByWordId = new Dictionary<string, double>(StringComparer.Ordinal);
                    biasByWordId = new Dictionary<string, double>(StringComparer.Ordinal);
                    lengthPoolByWordId = new Dictionary<string, double>(StringComparer.Ordinal);

                    // ISS-070 Stage 3b — the debt ledger. Resolve each phrase's cascaded
                    // dials, then run the structure-layer pre-pass over the unit's phrases:
                    // statistical arsis incurrence repaid as thesis settling in the
                    // successor(s). Output = the effective per-phrase lean the Stage-3a
                    // renderer breathes. Inert (resolved == cascaded) at the Neutral
                    // factory profile (Rate 0), so default output is byte-identical.
                    var cascaded = new List<ArsisThesisControls>(realPhrases.Count);
                    foreach (var (phrase, _) in realPhrases)
                        cascaded.Add(ArsisThesisControls.Cascade(
                            suite.ArsisThesisDials,
                            unit.ArsisThesisDialOverrides,
                            phrase!.ArsisThesisDialOverrides));
                    var unitProfile = ThesisViolationProfile.Resolve(
                        suite.ThesisViolation, unit.ThesisViolationOverride);
                    var resolvedControls = ThesisDebtLedger.Resolve(cascaded, unitProfile, unitIndex);

                    int phraseIndex = -1;
                    foreach (var (phrase, ids) in realPhrases)
                    {
                        phraseIndex++;
                        ulong gStart = ulong.MaxValue, gEnd = ulong.MinValue;
                        int apex = int.MinValue;
                        bool any = false;
                        foreach (var wid in ids)
                            if (notesByWordId.TryGetValue(wid, out var list))
                                foreach (var n in list)
                                {
                                    if (n.Start < gStart) gStart = n.Start;
                                    if (n.Start > gEnd) gEnd = n.Start;
                                    if (n.Midi > apex) apex = n.Midi;
                                    any = true;
                                }
                        if (!any) continue;
                        foreach (var wid in ids)
                            archByWordId[wid] = (gStart, gEnd);
                        if (depthByWordId != null)
                        {
                            // Map the phrase apex into [0.25, 1.0] so even the
                            // lowest phrase keeps a gentle breath (floor 0.25) and
                            // the phrase reaching the unit's top pitch arches full.
                            double norm = unitHigh > unitLow
                                ? (double)(apex - unitLow) / (unitHigh - unitLow)
                                : 1.0;
                            double depth = 0.25 + 0.75 * Math.Clamp(norm, 0.0, 1.0);
                            foreach (var wid in ids)
                                depthByWordId[wid] = depth;
                        }

                        var ctl = resolvedControls[phraseIndex];
                        double bias = ctl.Dynamic.Bias;
                        double phraseSpan = gEnd > gStart ? (double)(gEnd - gStart) : 0.0;
                        // Provisional length normalisation (phrase span ÷ unit span)
                        // pending the durational-channel design; inert until the
                        // Rhythmic dial's weight is raised above its 0 default.
                        double lengthNorm = unitSpan > 0 ? Math.Clamp(phraseSpan / unitSpan, 0.0, 1.0) : 1.0;
                        double lengthPool = ctl.Rhythmic.Weight * lengthNorm;
                        foreach (var wid in ids)
                        {
                            biasByWordId[wid] = bias;
                            lengthPoolByWordId[wid] = lengthPool;
                        }
                    }
                }
            }

            var pairs = new List<(ulong Start, int Midi, ulong ArchStart, ulong ArchEnd, int SemOffset, double DepthScale, double DynamicBias, double LengthPool)>(unitNotes.Count);
            foreach (var n in unitNotes)
            {
                ulong aStart = unitArchStart, aEnd = unitArchEnd;
                double depthScale = 1.0;
                double bias = 0.0, lengthPool = 0.0;
                if (archByWordId != null && archByWordId.TryGetValue(n.WordId, out var arch))
                {
                    aStart = arch.ArchStart;
                    aEnd = arch.ArchEnd;
                }
                if (depthByWordId != null && depthByWordId.TryGetValue(n.WordId, out var d))
                    depthScale = d;
                if (biasByWordId != null && biasByWordId.TryGetValue(n.WordId, out var b))
                    bias = b;
                if (lengthPoolByWordId != null && lengthPoolByWordId.TryGetValue(n.WordId, out var lp))
                    lengthPool = lp;
                pairs.Add((n.Start, n.Midi, aStart, aEnd, n.SemOffset, depthScale, bias, lengthPool));
            }

            jobs.Add(new UnitDynamicsJob
            {
                Notes = pairs,
                BaseV = unit.IntensityBaseOverride ?? suite.IntensityBase,
                MinV = unit.IntensityMinOverride ?? suite.IntensityMin,
                MaxV = unit.IntensityMaxOverride ?? suite.IntensityMax,
                ArsisStrength = unit.ArsisThesisStrengthOverride ?? suite.ArsisThesisStrength,
                SemiologicalStrength = unit.SemiologicalStrengthOverride ?? suite.SemiologicalStrength,
                PitchPercent = unit.PitchContourPercentOverride ?? suite.PitchContourPercent,
                MaxDelta = unit.MaxDeltaBetweenNotesOverride ?? suite.MaxDeltaBetweenNotes,
            });
        }

        return jobs;
    }

    /// <summary>A unit's notes plus the effective dynamics parameters to apply.</summary>
    public sealed class UnitDynamicsJob
    {
        public required List<(ulong Start, int Midi, ulong ArchStart, ulong ArchEnd, int SemOffset, double DepthScale, double DynamicBias, double LengthPool)> Notes;
        public double BaseV;
        public double MinV;
        public double MaxV;
        public double ArsisStrength;
        public double SemiologicalStrength;
        public double PitchPercent;
        public int MaxDelta;
    }

    // Pure compute, safe to run on a worker thread. Returns (onsetChronon,
    // velocity01) pairs plus a CompressionReport summarising how far the composed
    // dynamics excursed beyond [Min, Max] before being compressed back into range.
    //   PitchPercent  — blend weight between arch (0%) and pitch contour (100%).
    //   ArsisStrength — scales each note's deviation from Base toward Min/Max
    //                   (0 = flat at Base; 100 = full Min..Max swing).
    //   MaxDelta      — max absolute MIDI delta between consecutive notes, applied
    //                   to the SEMIOLOGICAL OFFSET only (never the arch). 0 disables.
    //   ArchStart/End — per-note arch domain (start-time bounds). The arch is
    //                   always per phrase; orphan words / phrase-less units fall
    //                   back to the unit's full span.
    //   DepthScale    — per-phrase arch-depth multiplier (1.0 unless
    //                   ArsisThesisStrengthVariabilityByPhrase is on).
    //   SemOffset     — signed MIDI delta from the semiological post-pass, scaled
    //                   by SemiologicalStrength, slew-limited by MaxDelta, added to
    //                   the arch. The unit's range is then compressed per side
    //                   (around Mid) to fit [Min, Max].
    public static (List<(ulong Start, double Velocity01)> Writes, CompressionReport Report)
        ComputeVelocityWrites(List<UnitDynamicsJob> jobs)
    {
        var result = new List<(ulong, double)>();
        int highExcursions = 0, lowExcursions = 0, maxOver = 0, maxUnder = 0;
        double minScale = 1.0;

        foreach (var job in jobs)
        {
            if (job.Notes.Count == 0) continue;

            int pLow = int.MaxValue, pHigh = int.MinValue;
            foreach (var (_, m, _, _, _, _, _, _) in job.Notes)
            {
                if (m < pLow) pLow = m;
                if (m > pHigh) pHigh = m;
            }

            double pitchWeight = Math.Clamp(job.PitchPercent / 100.0, 0.0, 1.0);
            double phraseWeight = 1.0 - pitchWeight;
            double strengthFactor = Math.Clamp(job.ArsisStrength / 100.0, 0.0, 1.0);
            double semioFactor = Math.Clamp(job.SemiologicalStrength / 100.0, 0.0, 1.0);
            double baseV = job.BaseV;
            double minV = job.MinV;
            double maxV = job.MaxV;

            // ── Pass 1 — compose arch + slew-limited offset, recording the unit's
            // velocity range so we can COMPRESS (not clamp) any excursion beyond
            // [Min, Max] back into range. Compression preserves the relative shape
            // of the offending notes; clamping flattened them onto the rail.
            var composed = new List<(ulong Start, double V)>(job.Notes.Count);
            double vMin = double.MaxValue, vMax = double.MinValue;
            double? prevOffset = null;
            foreach (var (s, m, aStart, aEnd, semOffset, depthScale, dynamicBias, lengthPool) in job.Notes)
            {
                double t = aEnd > aStart
                    ? (double)(s - aStart) / (aEnd - aStart)
                    : 0.5;

                // Apex position of the arch within the phrase. The peak-timing
                // control was retired (ISS-070 _2); it survives only as this
                // pinned constant + identity remap so it can be re-exposed later
                // at no cost. At 0.5 the remap is exactly the identity, so posArch
                // is byte-identical to the legacy symmetric 4t(1-t).
                const double apex = 0.5;
                double f = t <= apex
                    ? (apex <= 0.0 ? 1.0 : t / (2.0 * apex))
                    : (apex >= 1.0 ? 0.0 : 0.5 + (t - apex) / (2.0 * (1.0 - apex)));
                double posArch = 4 * f * (1 - f);

                // Dynamic-dial Bias = the unrepaid arsis/thesis debt left at the
                // phrase boundary (ISS-070 _2): a see-saw about the midpoint that
                // raises one end and lowers the other — arsis-lean (+) lifts the
                // ending above the start (tension carried forward), thesis-lean (−)
                // raises the start above the ending (over-resolution, "debt to one
                // or the other"). Centred at t=0.5 so it leaves the apex untouched
                // and is a no-op at Bias 0 — full repayment, today's behaviour.
                posArch += dynamicBias * (t - 0.5);

                double pitchPos = pHigh > pLow
                    ? (double)(m - pLow) / (pHigh - pLow)
                    : 0.5;
                double combined = phraseWeight * posArch + pitchWeight * pitchPos;
                // Bias can push the breath out of [0,1]; fold it back. A no-op at
                // the default (Bias 0 ⇒ combined already in range).
                combined = Math.Clamp(combined, 0.0, 1.0);

                double midi = combined < 0.5
                    ? minV + (baseV - minV) * (combined * 2)
                    : baseV + (maxV - baseV) * ((combined - 0.5) * 2);

                // Arsis magnitude additively pools the intensity channel
                // (strengthFactor, today's ArsisThesisStrength) with the
                // durational channel (lengthPool = Rhythmic weight × phrase
                // length); the clamp is the 3a stand-in for the thesis-repayment
                // ceiling the Stage-3b debt ledger will enforce. depthScale
                // (per-phrase apex) still lets each phrase breathe its own depth.
                // At the seeded default lengthPool is 0, so this is byte-identical.
                double arsisMagnitude = Math.Clamp(strengthFactor + lengthPool, 0.0, 1.0);
                midi = baseV + (midi - baseV) * arsisMagnitude * depthScale;

                // Semiological Strength scales the neume offset. At 0 the offset
                // contributes nothing, so with Arsis Thesis also at 0 every note
                // lands on baseV (the Mid value) — flat dynamics.
                double scaledOffset = semOffset * semioFactor;

                // Max Δ smooths the OFFSET's note-to-note jumps (strophae,
                // mora-vocis pulldowns) so a single note can't lurch loud→whisper.
                // Applied to the offset ONLY — never the arch (already smooth).
                if (job.MaxDelta > 0 && prevOffset.HasValue)
                {
                    double delta = scaledOffset - prevOffset.Value;
                    if (delta > job.MaxDelta) scaledOffset = prevOffset.Value + job.MaxDelta;
                    else if (delta < -job.MaxDelta) scaledOffset = prevOffset.Value - job.MaxDelta;
                }
                prevOffset = scaledOffset;

                double v = midi + scaledOffset;
                composed.Add((s, v));
                if (v < vMin) vMin = v;
                if (v > vMax) vMax = v;

                // Record the raw excursion (pre-compression) for diagnostics.
                if (v > maxV)
                {
                    highExcursions++;
                    int o = (int)Math.Ceiling(v - maxV);
                    if (o > maxOver) maxOver = o;
                }
                else if (v < minV)
                {
                    lowExcursions++;
                    int u = (int)Math.Ceiling(minV - v);
                    if (u > maxUnder) maxUnder = u;
                }
            }

            // ── Pass 2 — per-side compression around the Mid so the loudest note
            // lands exactly on Max and the quietest exactly on Min, scaling each
            // side independently (the side that already fits is left untouched).
            double headUp = Math.Max(1e-9, maxV - baseV);
            double headDown = Math.Max(1e-9, baseV - minV);
            double posExcess = vMax - baseV;   // >0 only if a note rose above Mid
            double negExcess = baseV - vMin;   // >0 only if a note fell below Mid
            double posScale = posExcess > headUp ? headUp / posExcess : 1.0;
            double negScale = negExcess > headDown ? headDown / negExcess : 1.0;
            if (posScale < minScale) minScale = posScale;
            if (negScale < minScale) minScale = negScale;

            foreach (var (s, v) in composed)
            {
                double d = v - baseV;
                double vFit = baseV + (d >= 0 ? d * posScale : d * negScale);
                vFit = Math.Clamp(vFit, 0.0, 127.0); // safety only
                result.Add((s, vFit / 127.0));
            }
        }

        return (result, new CompressionReport
        {
            HighExcursions = highExcursions,
            LowExcursions = lowExcursions,
            MaxOvershoot = maxOver,
            MaxUndershoot = maxUnder,
            MinScale = minScale,
        });
    }

    // ──────────── note adaptation ────────────

    /// <summary>
    /// Uniform view over a generated surface note for dynamics composition,
    /// abstracting over metric (<see cref="ZyNote"/>) and a-metric
    /// (<see cref="ZyAMNote"/>) events.
    /// </summary>
    private readonly record struct NoteView(string WordId, ulong Start, int Midi, int SemOffset);

    private static bool TryGetNoteView(ChannelEvent e, out NoteView view)
    {
        switch (e)
        {
            case ZyNote zn when zn.ProgenitorLink is { SourceWordId: string w1 }:
                view = new NoteView(w1, zn.AbsoluteStartTime, zn.MidiNoteNum, zn.SemiologicalOffset ?? 0);
                return true;

            case ZyAMNote za when za.ProgenitorLink is { SourceWordId: string w2 }:
                // A-metric chant (Solesmes / Semiological) has no SemiologicalOffset
                // field: DynamicInterpreterPostPass baked the offset straight into
                // Velocity (= DefaultEmittedVelocity + offset, clamped to [0,127]).
                // Recover it so the same Min/Mid/Max + arch + offset composition runs,
                // constraining a-metric notes to [Min,Max] like metric chant — instead
                // of leaking the raw baked velocity (the prior over-range symptom).
                view = new NoteView(
                    w2,
                    za.AbsoluteStartTime,
                    za.MidiNoteNum,
                    za.Velocity - Zylafaun.Services.Generators.GregorianChant.SchematicSurfaceEmitter.DefaultEmittedVelocity);
                return true;

            default:
                view = default;
                return false;
        }
    }

    // ──────────── tree-walk helpers ────────────

    private static IEnumerable<ChantUnitNode> EnumerateChantUnits(ChantTimelineNode root)
    {
        if (root is ChantUnitNode u)
            yield return u;
        foreach (var child in root.Children)
            foreach (var nested in EnumerateChantUnits(child))
                yield return nested;
    }

    private static void CollectWordIds(ChantTimelineNode node, HashSet<string> into)
    {
        if (node is WordNode word)
            into.Add(word.Id.ToString("N"));
        foreach (var child in node.Children)
            CollectWordIds(child, into);
    }

    // Groups a unit's words by their containing PhraseNode. Each PhraseNode
    // descendant produces one group of every WordNode in its subtree. Words
    // without a PhraseNode ancestor land in a trailing fallback group
    // (Phrase == null), treated by the caller as the unit-level arch domain.
    private static List<(PhraseNode? Phrase, HashSet<string> WordIds)> CollectPhraseGroups(ChantUnitNode unit)
    {
        var groups = new List<(PhraseNode?, HashSet<string>)>();
        var orphan = new HashSet<string>(StringComparer.Ordinal);
        foreach (var child in unit.Children)
            WalkForPhraseGrouping(child, groups, orphan);
        if (orphan.Count > 0) groups.Add((null, orphan));
        return groups;
    }

    private static void WalkForPhraseGrouping(
        ChantTimelineNode node,
        List<(PhraseNode?, HashSet<string>)> groups,
        HashSet<string> orphanBucket)
    {
        if (node is PhraseNode phrase)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            CollectWordIds(phrase, ids);
            if (ids.Count > 0) groups.Add((phrase, ids));
            return;
        }
        if (node is WordNode w)
            orphanBucket.Add(w.Id.ToString("N"));
        foreach (var c in node.Children)
            WalkForPhraseGrouping(c, groups, orphanBucket);
    }
}
