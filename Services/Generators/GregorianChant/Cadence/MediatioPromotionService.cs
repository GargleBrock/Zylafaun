using System;
using System.Collections.Generic;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Cadence;

/// <summary>
/// Gives the cadence-shaped words of a phrase their cadential roles. Since D532 (2026-11-19)
/// every closing-kind word is a Terminatio and every Mediatio-kind word a Mediatio, wherever
/// it stands; only a phrase with no Mediatio-kind word still scores its other medial shapes
/// (Flexa, Preparatio) and promotes at most one of them.
/// </summary>
/// <remarks>
/// <para>
/// Before D532 the spec held at most ONE Mediatio and ONE Terminatio (the phrase's last) per
/// phrase, demoting the rest to InternalCadentialEvent with no cell. The corpus's cadence
/// words sit mostly inside phrases (D532), so that invariant is retired.
/// </para>
/// <para>
/// This service is pure and deterministic. It runs BEFORE per-word
/// realization so demoted words can be routed through a softer behavior by
/// the segment behavior registry. Scoring uses planning-time signals only
/// (segment kind, end anchor, position in phrase) — no realized pitches.
/// </para>
/// <para>
/// All weights and thresholds are tunable. The defaults follow the agreed
/// priority order: ductus strength &gt; arrival-pitch function &gt;
/// continuation evidence &gt; placement bias &gt; repose proxy. None are
/// hardcoded "musical laws" — they are the playground's starting bias.
/// </para>
/// </remarks>
public sealed class MediatioPromotionService
{
    /// <summary>Default minimum score required to promote any candidate to Mediatio.</summary>
    public const double DefaultPromotionThreshold = 0.30;

    /// <summary>
    /// Default maximum gap between winner and runner-up below which a
    /// re-segmentation diagnostic is logged. The winner still wins, but the
    /// near-tie suggests the enclosing span is too large.
    /// </summary>
    public const double DefaultRunnerUpDelta = 0.10;

    public double WeightDuctusStrength { get; init; } = 0.35;
    public double WeightArrivalPitch { get; init; } = 0.25;
    public double WeightContinuation { get; init; } = 0.20;
    public double WeightPlacement { get; init; } = 0.10;
    public double WeightRepose { get; init; } = 0.10;

    public double PromotionThreshold { get; init; } = DefaultPromotionThreshold;
    public double RunnerUpDelta { get; init; } = DefaultRunnerUpDelta;

    /// <summary>
    /// Score &amp; demote in place. After this call:
    /// <list type="bullet">
    ///   <item>At most ONE word in <paramref name="words"/> has
    ///         <see cref="ChantWordProjector.CadentialRole"/> ==
    ///         <see cref="CadentialEventRole.Mediatio"/>.</item>
    ///   <item>Other cadence-shaped words are tagged
    ///         <see cref="CadentialEventRole.InternalCadentialEvent"/> with
    ///         <see cref="InternalCadentialKind.LocalCadence"/>.</item>
    ///   <item>Terminal-closure words (e.g. <c>Termination</c>,
    ///         <c>FinalisLandingClosure</c>) are tagged
    ///         <see cref="CadentialEventRole.Terminatio"/> and excluded from
    ///         Mediatio competition.</item>
    /// </list>
    /// </summary>
    /// <param name="words">Phrase-ordered word projectors.</param>
    /// <param name="phraseLabel">Optional label used only for diagnostics.</param>
    /// <returns>The index of the promoted Mediatio, or -1 if none was promoted.</returns>
    public int PromoteMediatio(IReadOnlyList<ChantWordProjector> words, string? phraseLabel = null)
    {
        if (words is null || words.Count == 0)
            return -1;

        // D532 (2026-11-19): EVERY cadence word keeps its role, wherever it stands in the
        // phrase — the corpus's closing and medial cadence words sit mostly INSIDE phrases, and
        // the antiphon plan now places them so. Pass 1: every terminal-shaped word is a
        // Terminatio (before, only the phrase's last one; the others were demoted and got no
        // cell, so 13% of planned closing words missed the final). Pass 1b: every Mediatio-kind
        // word is a Mediatio (before, at most one per phrase won a scored contest). Only when a
        // phrase holds no Mediatio-kind word do the other medial shapes (Flexa, Preparatio)
        // still compete for the role as before.
        for (int i = 0; i < words.Count; i++)
            if (IsTerminalShape(words[i].SegmentKind))
                words[i].CadentialRole = CadentialEventRole.Terminatio;

        int lastMediatio = -1;
        for (int i = 0; i < words.Count; i++)
        {
            if (words[i].SegmentKind != MelodicSegmentKind.Mediatio || IsTerminalShape(words[i].SegmentKind)) continue;
            words[i].CadentialRole = CadentialEventRole.Mediatio;
            lastMediatio = i;
        }
        if (lastMediatio >= 0)
        {
            for (int i = 0; i < words.Count; i++)
            {
                if (words[i].SegmentKind == MelodicSegmentKind.Mediatio || IsTerminalShape(words[i].SegmentKind)) continue;
                if (!IsMediatioCandidate(words[i].SegmentKind)) continue;
                words[i].CadentialRole = CadentialEventRole.InternalCadentialEvent;
                if (words[i].InternalCadentialKind == InternalCadentialKind.Unspecified)
                    words[i].InternalCadentialKind = InternalCadentialKind.LocalCadence;
            }
            return lastMediatio;
        }

        // Pass 2 (a phrase with no Mediatio-kind word): score each other medial candidate.
        double bestScore = double.NegativeInfinity;
        double secondScore = double.NegativeInfinity;
        int bestIndex = -1;

        var scores = new List<(int Index, double Score)>();
        for (int i = 0; i < words.Count; i++)
        {
            if (IsTerminalShape(words[i].SegmentKind)) continue;
            if (!IsMediatioCandidate(words[i].SegmentKind)) continue;

            double s = Score(words, i);
            scores.Add((i, s));
            if (s > bestScore)
            {
                secondScore = bestScore;
                bestScore = s;
                bestIndex = i;
            }
            else if (s > secondScore)
            {
                secondScore = s;
            }
        }

        // Pass 3: promote the winner if above threshold; demote everyone else.
        bool promoted = bestIndex >= 0 && bestScore >= PromotionThreshold;
        if (promoted)
        {
            words[bestIndex].CadentialRole = CadentialEventRole.Mediatio;
        }

        foreach (var (index, _) in scores)
        {
            if (promoted && index == bestIndex) continue;
            // Demote: keep as InternalCadentialEvent, mark as LocalCadence so
            // the behavior registry can route it through a softer variant.
            var w = words[index];
            w.CadentialRole = CadentialEventRole.InternalCadentialEvent;
            if (w.InternalCadentialKind == InternalCadentialKind.Unspecified)
                w.InternalCadentialKind = InternalCadentialKind.LocalCadence;
        }

        // Diagnostic: near-tie at the top suggests the phrase is really a
        // PhraseGroup / Period / VerseUnit and the user (or a higher pass)
        // should consider re-segmentation. We do NOT auto-split.
        if (promoted && secondScore > double.NegativeInfinity &&
            (bestScore - secondScore) <= RunnerUpDelta)
        {
            TraceLogger.LogInspectorEvent(
                "MediatioPromotion",
                $"Near-tie medial candidates in phrase {phraseLabel ?? "(unlabeled)"}: " +
                $"winner@{bestIndex} score={bestScore:F3}, runner-up score={secondScore:F3}. " +
                "Consider re-segmenting as PhraseGroup / Period / VerseUnit.");
        }

        return promoted ? bestIndex : -1;
    }

    /// <summary>
    /// Cadence-shaped segment kinds that may compete for Mediatio promotion.
    /// Body / Tenor / Opening etc. are not eligible — they are not cadential
    /// in shape and the spec promotion logic does not apply to them.
    /// </summary>
    private static bool IsMediatioCandidate(MelodicSegmentKind kind) => kind switch
    {
        MelodicSegmentKind.Mediatio => true,
        MelodicSegmentKind.Flexa => true,
        MelodicSegmentKind.Preparatio => true,
        _ => false,
    };

    /// <summary>
    /// Segment kinds that constitute a final-resolution gesture. The last such
    /// word in a phrase becomes the Terminatio. Shares the single definition with
    /// <see cref="MelodicSegmentExtensions.IsCadentialClosure"/> so this pass and
    /// the preparation-role pass agree on what a Preparatio prepares.
    /// </summary>
    private static bool IsTerminalShape(MelodicSegmentKind kind) => kind.IsCadentialClosure();

    private double Score(IReadOnlyList<ChantWordProjector> words, int i)
    {
        var w = words[i];

        // 1. Ductus strength: Mediatio kind > Flexa > Preparatio. Mediatio is
        // a full mid-cadence formula; Flexa is a minor inflection; Preparatio
        // is pre-cadential approach (its true target is the next Termination).
        double ductus = w.SegmentKind switch
        {
            MelodicSegmentKind.Mediatio => 1.0,
            MelodicSegmentKind.Flexa => 0.5,
            MelodicSegmentKind.Preparatio => 0.2,
            _ => 0.0,
        };

        // 2. Arrival pitch function: tenor / confinalis arrival is preferred
        // for medial (continuation-directed). An EndAnchorDegree of 0
        // (finalis) is negative — that's Terminatio shape, not medial.
        double arrival;
        if (w.EndAnchorDegree is int deg)
        {
            if (deg == 0) arrival = 0.1;             // finalis: closing, not medial
            else if (deg == 4) arrival = 1.0;        // tenor (authentic modes commonly): strong medial
            else if (deg == 2 || deg == 3) arrival = 0.7; // confinalis-ish: viable medial
            else arrival = 0.4;
        }
        else
        {
            // No anchor known: neutral.
            arrival = 0.5;
        }

        // 3. Continuation evidence: there must be musical material AFTER the
        // candidate for it to divide the phrase into "before" and "after".
        // A candidate at the very end has zero continuation.
        int after = words.Count - 1 - i;
        double continuation = words.Count <= 1
            ? 0.0
            : Math.Min(1.0, after / Math.Max(1.0, words.Count * 0.5));

        // 4. Placement bias: closeness to phrase midpoint. Soft, not dominant.
        double mid = (words.Count - 1) / 2.0;
        double dist = Math.Abs(i - mid);
        double maxDist = Math.Max(1.0, mid);
        double placement = 1.0 - Math.Min(1.0, dist / maxDist);

        // 5. Repose proxy: at planning time we approximate repose by texture —
        // less ornate words rest more. Recitative=1.0, SemiOrnate=0.6, Ornate=0.3.
        double repose = w.Texture switch
        {
            Zylafaun.Views.Controls.StructuralTimeline.TextureState.Recitative => 1.0,
            Zylafaun.Views.Controls.StructuralTimeline.TextureState.SemiOrnate => 0.6,
            Zylafaun.Views.Controls.StructuralTimeline.TextureState.Ornate => 0.3,
            _ => 0.5,
        };

        return ductus * WeightDuctusStrength
             + arrival * WeightArrivalPitch
             + continuation * WeightContinuation
             + placement * WeightPlacement
             + repose * WeightRepose;
    }
}
