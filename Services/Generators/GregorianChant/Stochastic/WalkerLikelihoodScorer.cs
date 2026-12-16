using System;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic;

/// <summary>Per-note result of scoring a melody against the walker's machinery.</summary>
internal sealed record NoteLikelihood(
    int Index,
    int Degree,
    bool Legal,
    StochasticWordGenerator.HardRuleFailure? FailedRule,
    double Probability,
    double Surprisal,
    bool ForcedContext);

/// <summary>Aggregate result of <see cref="StochasticWordGenerator.ScoreLikelihood"/>.</summary>
internal sealed record SequenceLikelihood(
    ImmutableArray<NoteLikelihood> Notes,
    double TotalLogLikelihood,
    double MeanSurprisal,
    ImmutableArray<int> WorstNoteIndices,
    int IllegalNoteCount);

/// <summary>One word's likelihood within a scored asset.</summary>
internal sealed record WordLikelihood(string WordId, int Mode, SequenceLikelihood Likelihood);

/// <summary>Result of <see cref="StochasticWordGenerator.ScoreAsset"/>. <see cref="HadRecipe"/>
/// is false when the asset carries no recipe (a hand-authored/imported melody), in which case
/// degrees can't be recovered without inverting MIDI — which we deliberately don't do.</summary>
internal sealed record AssetLikelihood(
    bool HadRecipe,
    ImmutableArray<WordLikelihood> Words,
    int TotalIllegalNotes);

public static partial class StochasticWordGenerator
{
    // The walker's strictest conjunct-dominance regime (ConjunctRegimes[^1] = (4,1)).
    // The scorer can't reproduce the per-word stochastic regime draw, so it judges
    // legality at the most conservative (most stepwise) setting — the one that catches
    // angular shapes like F-A-E-G. Overridable via ScoreLikelihood parameters.
    private const int ScorerConjunctWindow = 4;
    private const int ScorerConjunctBudget = 1;

    /// <summary>
    /// Whether a hard-filter failure is a GRAMMAR TRUTH that AUTHORED material (cento/corpus)
    /// must respect — versus a walker-GENERATION heuristic that authentic chant routinely and
    /// legitimately violates. The walker applies every filter because it builds from scratch
    /// and wants non-mechanical output; but an authored word with a repeated note (Unison), a
    /// repeated motif (CellRepeat), a neighbour/turn figure (Circling / Mirror), or a note a
    /// step outside the ambitus is FINE and must not be re-walked. A corpus sweep confirms it:
    /// those heuristics account for the bulk of corpus "failures" (Ambitus 182, Unison 94,
    /// CellRepeat 61, Circling/Mirror ~45 of 480 words), while the genuine never-acceptable
    /// shapes the user flagged are rare there (Tritone 0, &gt;fifth 0, D-G-C consecutive leaps
    /// 5, F-A-E-G leap-heal 16). The authored gate enforces ONLY this set. This is the single,
    /// explicit policy layer over the shared evaluator: the rule LOGIC lives in exactly one
    /// place (the evaluator); only the which-to-enforce-on-authored-material policy lives here.
    /// </summary>
    internal static bool IsNeverAcceptable(HardRuleFailure rule) => rule switch
    {
        HardRuleFailure.Tritone
        or HardRuleFailure.LeapTooWide
        or HardRuleFailure.FifthNonStructural
        or HardRuleFailure.ConsecutiveLeap
        or HardRuleFailure.LeapDebt
        or HardRuleFailure.LeapHeal
        or HardRuleFailure.TrailingLeap
        or HardRuleFailure.StackedThirds
        or HardRuleFailure.FramedTritone
        or HardRuleFailure.SubfinalOvershoot
        or HardRuleFailure.SeamTritone
        or HardRuleFailure.SeamTooWide
        or HardRuleFailure.SeamLeapWithDebt
        or HardRuleFailure.SeamDebtUnrepayable => true,
        // Walker-generation heuristics authentic chant uses legitimately — NOT enforced on
        // authored material: Ambitus, Unison, CellRepeat, DeadEnd, Circling, Mirror,
        // MirrorGesture, ConjunctDominance.
        _ => false,
    };

    /// <summary>
    /// Scores an existing degree sequence against the SAME per-step machinery the walker
    /// uses to generate (the shared <see cref="WalkStepEvaluator"/>), in
    /// <see cref="WalkStepEvaluator.EvaluateMode.ScorerNeutralized"/> mode. Returns, per
    /// note: whether it is hard-legal (and which rule it broke if not), and — for legal
    /// notes — the walker's normalized sampling probability of that note in its context and
    /// the corresponding surprisal (−log2 p). The aggregate surprises flag the least
    /// walker-like (most anomalous) notes; illegal notes are the hard grammar leaks
    /// (e.g. D-G-C, F-A-E-G) the stateless analyzer misses.
    ///
    /// <para>Target-conditioned terms are neutralized (the generator's target is unknown for
    /// an arbitrary melody). The first note is the deterministic start (probability 1).
    /// Replay continues across illegal notes so later notes are judged in the real context.</para>
    /// </summary>
    internal static SequenceLikelihood ScoreLikelihood(
        int mode,
        MelodicSegmentKind segmentKind,
        TextureState texture,
        ImmutableArray<int> degrees,
        int? previousTailDegree = null,
        int previousTailLeapDebt = 0,
        int? previousContourLowDegree = null,
        int? conjunctWindow = null,
        int? conjunctBudget = null)
    {
        if (degrees.IsDefaultOrEmpty)
            return new SequenceLikelihood(
                ImmutableArray<NoteLikelihood>.Empty, 0.0, 0.0, ImmutableArray<int>.Empty, 0);

        var contract = ModalContract.Get(mode);
        var pool = DiatonicPitchPool.Build(mode);
        var profile = StochasticProfile.ForSegment(segmentKind, texture, contract);
        int noteCount = degrees.Length;
        int[] seq = degrees.ToArray();

        bool recitationWord = segmentKind.GetCategory() == MelodicSegmentCategory.Sustained;
        double repercussionDial = RepercussionParameters.Dial;
        int? repercussionDegree = repercussionDial > 0 && recitationWord
            ? NearestInPool(pool, contract.TenorDegree)
            : null;

        var eval = new WalkStepEvaluator(
            contract, pool, profile, noteCount,
            conjunctWindow ?? ScorerConjunctWindow,
            conjunctBudget ?? ScorerConjunctBudget,
            midWaypoint: null,
            initialLeapDebt: previousTailLeapDebt,
            seamAnchor: null,
            repercussionDegree, repercussionDial,
            registerCeiling: null,
            recitationWord,
            startDegree: seq[0],
            previousContourLow: previousContourLowDegree,
            WalkStepEvaluator.EvaluateMode.ScorerNeutralized,
            ordinaryWord: segmentKind == MelodicSegmentKind.Body,
            openingWord: segmentKind == MelodicSegmentKind.Initium,
            previousNote: previousTailDegree);

        var notes = ImmutableArray.CreateBuilder<NoteLikelihood>(noteCount);

        // First note: the walker sets it deterministically from the profile start.
        notes.Add(new NoteLikelihood(0, seq[0], Legal: true, FailedRule: null,
            Probability: 1.0, Surprisal: 0.0, ForcedContext: false));

        double totalLog = 0.0;
        int scored = 0;
        int illegal = 0;

        for (int i = 1; i < noteCount; i++)
        {
            int actual = seq[i];

            // Forcing context: in a recitation word at dial > 0, a tenor-on-tenor note is
            // (deterministically at dial 1, probably below) a forced repercussion that
            // bypasses the soft weights. Flag and exclude it from the likelihood; the state
            // advance is equivalent whether forced or a normally-sampled tenor repeat.
            if (eval.ForcingArmed(seq, i) && repercussionDegree is int rt && actual == rt)
            {
                notes.Add(new NoteLikelihood(i, actual, Legal: true, FailedRule: null,
                    Probability: double.NaN, Surprisal: 0.0, ForcedContext: true));
                eval.Commit(seq, i, actual, wasForcedOrFallback: true);
                continue;
            }

            var step = eval.EvaluateStep(seq, i);

            if (step.TotalWeight <= 0.0)
            {
                // The walker dead-ends to a repeat of the prior note. If the actual note IS
                // that repeat, it is the certain fallback (p = 1); otherwise the walker could
                // never have produced it from here.
                if (actual == seq[i - 1])
                {
                    notes.Add(new NoteLikelihood(i, actual, Legal: true, FailedRule: null,
                        Probability: 1.0, Surprisal: 0.0, ForcedContext: false));
                    scored++; // log2(1) = 0
                    eval.Commit(seq, i, actual, wasForcedOrFallback: true);
                }
                else
                {
                    notes.Add(new NoteLikelihood(i, actual, Legal: false,
                        FailedRule: HardRuleFailure.DeadEnd,
                        Probability: 0.0, Surprisal: double.PositiveInfinity, ForcedContext: false));
                    illegal++;
                    eval.Commit(seq, i, actual, wasForcedOrFallback: false);
                }
                continue;
            }

            int pActual = actual - pool[0];
            bool inPool = pActual >= 0 && pActual < pool.Length;

            if (!inPool)
            {
                notes.Add(new NoteLikelihood(i, actual, Legal: false,
                    FailedRule: HardRuleFailure.Ambitus,
                    Probability: 0.0, Surprisal: double.PositiveInfinity, ForcedContext: false));
                illegal++;
                eval.Commit(seq, i, actual, wasForcedOrFallback: false);
                continue;
            }

            if (step.Failures[pActual] is HardRuleFailure failed)
            {
                notes.Add(new NoteLikelihood(i, actual, Legal: false, FailedRule: failed,
                    Probability: 0.0, Surprisal: double.PositiveInfinity, ForcedContext: false));
                illegal++;
                eval.Commit(seq, i, actual, wasForcedOrFallback: false);
                continue;
            }

            double p = step.Weights[pActual] / step.TotalWeight;
            double surprisal = -Math.Log2(p);
            notes.Add(new NoteLikelihood(i, actual, Legal: true, FailedRule: null,
                Probability: p, Surprisal: surprisal, ForcedContext: false));
            totalLog += Math.Log2(p);
            scored++;
            eval.Commit(seq, i, actual, wasForcedOrFallback: false);
        }

        double meanSurprisal = scored > 0 ? -totalLog / scored : 0.0;

        var worst = notes
            .Where(n => n.Index > 0 && !n.ForcedContext)
            .OrderByDescending(n => n.Surprisal)
            .ThenBy(n => n.Index)
            .Take(3)
            .Select(n => n.Index)
            .ToImmutableArray();

        return new SequenceLikelihood(
            notes.ToImmutable(), totalLog, meanSurprisal, worst, illegal);
    }

    /// <summary>
    /// Scores every word of a SAVED melody asset on demand, reading each word's scale
    /// degrees + mode + kind/texture directly from the recipe's cached schematics —
    /// NEVER from the rendered MIDI (degree is canonical; MIDI is a downstream boundary).
    /// Uses the strict conjunct regime (the on-demand audit standard), so it surfaces the
    /// full picture including angular density, unlike the conservative generation-time pass.
    /// When the asset carries no recipe (hand-authored/imported), returns
    /// <see cref="AssetLikelihood.HadRecipe"/> = false rather than guessing degrees from MIDI.
    /// </summary>
    internal static AssetLikelihood ScoreAsset(MelodyAsset asset)
    {
        if (asset?.Recipe?.Suite is not { } suite)
            return new AssetLikelihood(false, ImmutableArray<WordLikelihood>.Empty, 0);

        var words = ImmutableArray.CreateBuilder<WordLikelihood>();
        int totalIllegal = 0;

        void Visit(ChantTimelineNodeSnapshot node)
        {
            if (node.LastSchematic is { } s && s.Degrees is { Count: > 0 }
                && s.Mode is >= 1 and <= 8)
            {
                var degrees = s.Degrees.ToImmutableArray();
                var texture = Enum.TryParse<TextureState>(s.Texture, out var t)
                    ? t : TextureState.SemiOrnate;
                var kind = MelodicSegmentKindNames.TryParse(s.SegmentKind, out var k)
                    ? k : MelodicSegmentKind.Body;

                var lk = ScoreLikelihood(s.Mode, kind, texture, degrees);
                totalIllegal += lk.IllegalNoteCount;
                words.Add(new WordLikelihood(s.SourceWordId ?? node.Kind, s.Mode, lk));
            }

            foreach (var child in node.Children)
                Visit(child);
        }

        Visit(suite);
        return new AssetLikelihood(true, words.ToImmutable(), totalIllegal);
    }
}
