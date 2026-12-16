using System.Collections.Generic;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Cadence;

/// <summary>
/// Role correctness for the Preparatio (FUNC-PREP-02 / ISS-074; user obs
/// 2026-06-21). A Preparatio's job is to LEAD INTO a cadence — it never lands on a
/// closing degree itself (FUNC-PREP-01). So a Preparatio with no
/// <see cref="MelodicSegmentExtensions.IsCadentialClosure">closure word</see> after
/// it in its phrase has nothing to prepare: it is a stranded pre-cadential descent.
/// </summary>
/// <remarks>
/// <para>
/// This pass reclassifies each such stranded Preparatio to <see cref="MelodicSegmentKind.Mediatio"/>
/// — the medial cadence — so it provides genuine momentary closure (landing on the
/// tenor/confinalis) instead of dangling. It MUST run BEFORE
/// <see cref="MediatioPromotionService"/> so the flipped word competes for promotion
/// as the strong medial candidate a Mediatio is.
/// </para>
/// <para>
/// Pure and deterministic; consumes no RNG. Mutates <see cref="ChantWordProjector.SegmentKind"/>
/// in place and returns the number reclassified. Scoped to the projector pipeline
/// (where the orchestrator runs); corpus/legacy units that bypass the orchestrator
/// are covered post-hoc by the FUNC-PREP-02 detection in the conformance analyzer.
/// </para>
/// </remarks>
public static class PreparationRoleResolver
{
    /// <summary>
    /// Flip every stranded Preparatio in <paramref name="words"/> (phrase-ordered)
    /// to a Mediatio. Returns the count reclassified.
    /// </summary>
    public static int ResolveStrandedPreparations(IReadOnlyList<ChantWordProjector> words)
    {
        if (words is null || words.Count == 0)
            return 0;

        int flipped = 0;
        for (int i = 0; i < words.Count; i++)
        {
            if (words[i].SegmentKind != MelodicSegmentKind.Preparatio)
                continue;
            if (HasClosureAfter(words, i))
                continue; // genuinely preparing a cadence — leave it a Preparatio

            words[i].SegmentKind = MelodicSegmentKind.Mediatio;
            flipped++;
            TraceLogger.LogInspectorEvent(
                "FUNC-PREP-02",
                $"Stranded Preparatio at word {i} reclassified to Mediatio — no closure word " +
                "follows it in the phrase, so it has nothing to prepare; it now cadences medially.");
        }

        return flipped;
    }

    private static bool HasClosureAfter(IReadOnlyList<ChantWordProjector> words, int i)
    {
        for (int j = i + 1; j < words.Count; j++)
            if (words[j].SegmentKind.IsCadentialClosure())
                return true;
        return false;
    }
}
