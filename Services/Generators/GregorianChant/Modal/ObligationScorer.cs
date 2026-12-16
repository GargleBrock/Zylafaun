using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Result of evaluating a candidate fragment against the current obligation state.
/// </summary>
/// <param name="IsValid">
/// False if the candidate violates a hard rule (tritone, consecutive same-direction
/// leaps ≥ P4, ambitus breach). Invalid candidates should be rejected outright.
/// </param>
/// <param name="Score">
/// Composite quality score in [0, 1] where higher is better. Meaningless when
/// <see cref="IsValid"/> is false.
/// </param>
/// <param name="Violations">
/// Human-readable descriptions of all rule violations detected. Empty when the
/// candidate is fully conformant.
/// </param>
public sealed record ObligationScore(
    bool IsValid,
    double Score,
    ImmutableArray<string> Violations);

/// <summary>
/// Pathway-agnostic scoring engine that evaluates candidate degree sequences
/// (in scale degrees relative to the modal finalis) against the current
/// <see cref="ObligationState"/> and <see cref="ModalContract"/>.
///
/// <para><b>Two-tier obligation model:</b> The scorer uses phrase-local state for
/// leap compensation, centripetal bias, and ambitus decay. Visit fulfillment
/// (Tenor/Mediant/Finalis) is evaluated against chant-section-scoped state when
/// available via <see cref="ObligationState.ChantSectionState"/>, since the literature
/// and corpus show these obligations span the whole chant section, not
/// individual phrases. The Finalis is gated as a terminal obligation — credit
/// is only given in the terminal phrase of the chant section.</para>
///
/// <para>The scorer enforces hard rules (reject) and computes soft scores (rank):</para>
/// <list type="bullet">
///   <item><b>Hard: Tritone prohibition</b> — Mode-specific degree-pair check via
///     <see cref="ModalContract.IsTritone"/> (§5.2)</item>
///   <item><b>Hard: Consecutive same-direction leaps</b> — Two consecutive leaps ≥ 3
///     scale degrees (a fourth) in the same direction are forbidden (§5.1)</item>
///   <item><b>Hard: Ambitus breach</b> — Degrees outside the modal contract's ceiling/floor</item>
///   <item><b>Soft: Interval compensation</b> — Leaps ≥ 3 scale degrees followed by stepwise
///     motion (|I| ≤ 1) scores higher (§5.1)</item>
///   <item><b>Soft: Visit fulfillment</b> — Fragments that visit required pitches
///     (Tenor, Mediant, Finalis) earn credit (§5.4). Chant-section-scoped when
///     <see cref="ObligationState.ChantSectionState"/> is present.</item>
///   <item><b>Soft: Centripetal bias</b> — Fragments that move toward the Finalis
///     score higher as phrase progress increases (§3.3)</item>
///   <item><b>Soft: Ambitus decay</b> — Narrower-range fragments score higher at
///     terminal positions (§3.2)</item>
/// </list>
///
/// <para>The scorer evaluates <c>ImmutableArray&lt;int&gt;</c> degree candidates regardless
/// of whether they came from the cento picker, corpus query, or stochastic walker.</para>
/// </summary>
public static class ObligationScorer
{
    // ════════════════════════════════════════════════════════════════
    // Leap threshold — a fourth (3 scale degrees) per §5.1
    // In scale degree space: stepwise = ±1, third = ±2, fourth = ±3.
    // ════════════════════════════════════════════════════════════════
    private const int LeapThreshold = 3;

    // ════════════════════════════════════════════════════════════════
    // Stepwise threshold — maximum interval considered "stepwise"
    // (±1 scale degree)
    // ════════════════════════════════════════════════════════════════
    private const int StepwiseMax = 1;

    // ════════════════════════════════════════════════════════════════
    // Soft-score component weights (sum to 1.0)
    // When no waypoints are present, ScoreWaypointAlignment returns 1.0
    // (neutral), so the effective balance among the other four is preserved.
    // ════════════════════════════════════════════════════════════════
    private const double WeightVisit = 0.25;
    private const double WeightCompensation = 0.17;
    private const double WeightCentripetal = 0.21;
    private const double WeightAmbitusDecay = 0.22;
    private const double WeightWaypoint = 0.15;

    /// <summary>
    /// Evaluates a candidate degree sequence against the current obligation state.
    /// Visit fulfillment uses the chant-section-scoped state from
    /// <see cref="ObligationState.ChantSectionState"/> when available, falling back to
    /// phrase-local visit flags for backward compatibility.
    /// </summary>
    /// <param name="state">Current phrase-level obligation tracking state (not mutated).</param>
    /// <param name="candidate">Candidate degree sequence (scale degrees relative to finalis).</param>
    /// <returns>
    /// An <see cref="ObligationScore"/> with validity, composite score, and violation list.
    /// </returns>
    public static ObligationScore Evaluate(ObligationState state, ImmutableArray<int> candidate)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (candidate.IsDefaultOrEmpty)
            return new ObligationScore(false, 0.0, ["Candidate is empty."]);

        var contract = state.Contract;
        var violations = ImmutableArray.CreateBuilder<string>();

        // ── Build the full interval sequence including the junction ──
        // The "junction interval" is from the last emitted degree of the
        // previous fragment to the first degree of this candidate.
        var intervals = BuildIntervalSequence(state, candidate);

        // ════════════════════════════════════════════════════════════
        // HARD RULES
        // ════════════════════════════════════════════════════════════

        bool valid = true;

        // 1. Tritone prohibition (mode-specific degree-pair check)
        for (int i = 1; i < candidate.Length; i++)
        {
            if (contract.IsTritone(candidate[i - 1], candidate[i]))
            {
                violations.Add($"Tritone: direct leap between degrees {candidate[i - 1]} and {candidate[i]}.");
                valid = false;
            }
        }
        // Also check junction tritone if there's a previous fragment
        if (state.LastEmittedDegree is { } prevDeg && contract.IsTritone(prevDeg, candidate[0]))
        {
            violations.Add($"Tritone: junction leap between degrees {prevDeg} and {candidate[0]}.");
            valid = false;
        }

        // 2. Consecutive same-direction leaps ≥ P4
        for (int i = 1; i < intervals.Length; i++)
        {
            if (Math.Abs(intervals[i]) >= LeapThreshold
                && Math.Abs(intervals[i - 1]) >= LeapThreshold
                && Math.Sign(intervals[i]) == Math.Sign(intervals[i - 1]))
            {
                violations.Add(
                    $"Consecutive same-direction leaps: {intervals[i - 1]} then {intervals[i]}.");
                valid = false;
            }
        }

        // 3. Ambitus breach
        foreach (int degree in candidate)
        {
            if (degree > contract.Ambitusceiling)
            {
                violations.Add($"Ambitus breach: degree {degree} exceeds ceiling {contract.Ambitusceiling}.");
                valid = false;
            }
            if (degree < contract.AmbitusFloor)
            {
                violations.Add($"Ambitus breach: degree {degree} below floor {contract.AmbitusFloor}.");
                valid = false;
            }
        }

        if (!valid)
            return new ObligationScore(false, 0.0, violations.ToImmutable());

        // ════════════════════════════════════════════════════════════
        // SOFT SCORING
        // ════════════════════════════════════════════════════════════

        double visitScore = ScoreVisitFulfillment(state, contract, candidate);
        double compensationScore = ScoreIntervalCompensation(intervals);
        double centripetalScore = ScoreCentripetalBias(state, contract, candidate);
        double ambitusScore = ScoreAmbitusDecay(state, contract, candidate);
        double waypointScore = ScoreWaypointAlignment(state, contract, candidate);

        double composite =
            WeightVisit * visitScore
            + WeightCompensation * compensationScore
            + WeightCentripetal * centripetalScore
            + WeightAmbitusDecay * ambitusScore
            + WeightWaypoint * waypointScore;

        return new ObligationScore(true, composite, violations.ToImmutable());
    }

    // ════════════════════════════════════════════════════════════════
    // Interval sequence construction
    // ════════════════════════════════════════════════════════════════

    private static int[] BuildIntervalSequence(ObligationState state, ImmutableArray<int> candidate)
    {
        // If there's a previous fragment, the junction interval comes first
        int extraCount = state.LastEmittedDegree.HasValue ? 1 : 0;
        int internalCount = candidate.Length - 1;
        var intervals = new int[extraCount + Math.Max(0, internalCount)];

        int idx = 0;

        if (state.LastEmittedDegree is { } prev)
        {
            intervals[idx++] = candidate[0] - prev;
        }

        for (int i = 1; i < candidate.Length; i++)
        {
            intervals[idx++] = candidate[i] - candidate[i - 1];
        }

        // Also consider the state's LastInterval for consecutive-leap checking
        // at the junction. If the previous fragment ended with a leap and the
        // junction is also a leap in the same direction, that's a violation.
        // We handle this by prepending the LastInterval to the check window.
        if (state.LastInterval is { } lastInt && extraCount > 0)
        {
            // Create extended array with the previous fragment's last interval
            var extended = new int[intervals.Length + 1];
            extended[0] = lastInt;
            Array.Copy(intervals, 0, extended, 1, intervals.Length);
            return extended;
        }

        return intervals;
    }

    // ════════════════════════════════════════════════════════════════
    // Visit fulfillment scoring
    // ════════════════════════════════════════════════════════════════

    private static double ScoreVisitFulfillment(
        ObligationState state, ModalContract contract, ImmutableArray<int> candidate)
    {
        // Count how many required visits this candidate would newly fulfill.
        // Visit obligations are chant-section-scoped when a ChantSectionState is
        // available: a pitch already visited in a prior phrase counts as fulfilled.
        // Finalis is a terminal obligation — credit only when the chant section is
        // in its terminal phrase.
        int credit = 0;
        int maxCredit = 0;

        bool hitsTenor = false, hitsMediant = false, hitsFinalis = false;

        foreach (int degree in candidate)
        {
            if (degree == contract.TenorDegree) hitsTenor = true;
            if (degree == contract.MediantDegree) hitsMediant = true;
            if (degree == 0) hitsFinalis = true;
        }

        // Chant-section-scoped: already-visited flags come from the union of
        // chant-section history and current phrase.
        var chantSection = state.ChantSectionState;
        bool tenorAlreadyVisited = state.TenorVisited || (chantSection?.TenorVisited ?? false);
        bool mediantAlreadyVisited = state.MediantVisited || (chantSection?.MediantVisited ?? false);
        bool finalisAlreadyVisited = state.FinalisVisited || (chantSection?.FinalisVisited ?? false);

        // Tenor visit
        if (!tenorAlreadyVisited && hitsTenor)
        {
            credit++;
            maxCredit++;
        }
        else if (!tenorAlreadyVisited)
        {
            maxCredit++;
        }

        // Mediant visit
        if (!mediantAlreadyVisited && hitsMediant)
        {
            credit++;
            maxCredit++;
        }
        else if (!mediantAlreadyVisited)
        {
            maxCredit++;
        }

        // Finalis visit — terminal obligation: only counts when the chant section
        // is in its terminal phrase (or when there is no chant-section state and
        // we fall back to phrase-level behavior for backward compatibility).
        bool isTerminal = chantSection?.IsTerminalPhrase ?? true;
        if (isTerminal && !finalisAlreadyVisited && hitsFinalis && state.FilledPositions > 0)
        {
            credit++;
            maxCredit++;
        }
        else if (isTerminal && !finalisAlreadyVisited && state.FilledPositions > 0)
        {
            maxCredit++;
        }

        // If all visits are already fulfilled, return 1.0 (no penalty)
        if (maxCredit == 0)
            return 1.0;

        // Scale: partial credit for each visit fulfilled
        return (double)credit / maxCredit;
    }

    // ════════════════════════════════════════════════════════════════
    // Interval compensation scoring
    // ════════════════════════════════════════════════════════════════

    private static double ScoreIntervalCompensation(int[] intervals)
    {
        if (intervals.Length < 2)
            return 1.0;

        int opportunities = 0;
        int compensated = 0;

        for (int i = 0; i < intervals.Length - 1; i++)
        {
            if (Math.Abs(intervals[i]) >= LeapThreshold)
            {
                opportunities++;
                if (Math.Abs(intervals[i + 1]) <= StepwiseMax)
                    compensated++;
            }
        }

        if (opportunities == 0)
            return 1.0;

        return (double)compensated / opportunities;
    }

    // ════════════════════════════════════════════════════════════════
    // Centripetal bias scoring
    // ════════════════════════════════════════════════════════════════

    private static double ScoreCentripetalBias(
        ObligationState state, ModalContract contract, ImmutableArray<int> candidate)
    {
        // As phrase progress increases, fragments whose net motion trends toward
        // the Finalis (degree 0) should score higher.
        // For authentic modes: downward motion is favorable.
        // For plagal modes: motion reducing absolute distance from 0 is favorable.

        double progress = state.PhraseProgress;

        // Early in the phrase, centripetal bias is irrelevant
        if (progress < 0.2)
            return 1.0;

        // Compute the candidate's centripetal tendency
        int startDegree = state.LastEmittedDegree ?? candidate[0];
        int endDegree = candidate[^1];

        double startDistance = GetFinalisDistance(startDegree, contract.ModeClass);
        double endDistance = GetFinalisDistance(endDegree, contract.ModeClass);

        // Positive means moving away from Finalis; negative means approaching
        double distanceChange = endDistance - startDistance;

        // At full progress, we strongly prefer approaching (negative change)
        // Scale: -maxRange → 1.0, 0 → 0.5, +maxRange → 0.0
        double range = contract.Ambitusceiling - contract.AmbitusFloor;
        if (range <= 0) range = 12;

        double normalized = 0.5 - (distanceChange / range) * 0.5;
        double clamped = Math.Clamp(normalized, 0.0, 1.0);

        // Weight by phrase progress: early = neutral (1.0), late = fully scored
        return 1.0 - progress * (1.0 - clamped);
    }

    private static double GetFinalisDistance(int degree, ModeClass modeClass)
    {
        return modeClass switch
        {
            // Authentic: distance is simply the degree (higher = farther)
            ModeClass.Authentic => degree,

            // Plagal: distance is absolute distance from 0 (bidirectional)
            ModeClass.Plagal => Math.Abs(degree),

            _ => Math.Abs(degree)
        };
    }

    // ════════════════════════════════════════════════════════════════
    // Ambitus decay scoring
    // ════════════════════════════════════════════════════════════════

    private static double ScoreAmbitusDecay(
        ObligationState state, ModalContract contract, ImmutableArray<int> candidate)
    {
        // As the phrase approaches terminal position, candidates with narrower
        // local range should score higher (§3.2: tessitura compression).

        double progress = state.PhraseProgress;

        // Early in the phrase, range is unrestricted
        if (progress < 0.3)
            return 1.0;

        // Compute the candidate's local range
        int min = int.MaxValue, max = int.MinValue;
        foreach (int degree in candidate)
        {
            if (degree < min) min = degree;
            if (degree > max) max = degree;
        }
        int candidateRange = max - min;

        // The allowed range decays as progress increases
        // Full ambitus at progress=0.3, shrinks to ~1/3 ambitus at progress=1.0
        double fullRange = contract.Ambitusceiling - contract.AmbitusFloor;
        if (fullRange <= 0) fullRange = 12;

        double decayFactor = 1.0 - 0.67 * ((progress - 0.3) / 0.7);
        double targetRange = fullRange * Math.Max(decayFactor, 0.2);

        if (candidateRange <= targetRange)
            return 1.0;

        // Penalty proportional to how much the candidate exceeds the target
        double excess = candidateRange - targetRange;
        return Math.Max(0.0, 1.0 - excess / fullRange);
    }

    // ════════════════════════════════════════════════════════════════
    // Waypoint alignment scoring
    // ════════════════════════════════════════════════════════════════

    /// <summary>
    /// Scores how well a candidate aligns with the melodic trajectory defined by
    /// pitch waypoints on the chant-section state. Returns 1.0 (neutral) when no
    /// waypoints are present.
    ///
    /// <para>Phase-dependent behavior:</para>
    /// <list type="bullet">
    ///   <item><b>Approach</b>: Boost candidates whose endpoint moves toward the
    ///     waypoint degree (ascending for maxima, descending for minima).</item>
    ///   <item><b>Arrival</b>: Boost candidates containing the waypoint degree.</item>
    ///   <item><b>Departure</b>: Boost candidates whose endpoint moves away from the
    ///     waypoint degree (descending for maxima, ascending for minima).</item>
    ///   <item><b>Sustain</b> (recitation zone): Boost candidates near the waypoint
    ///     degree; suppress large intervals.</item>
    ///   <item><b>InterWaypoint</b>: Penalize candidates near surrounding peak/valley
    ///     degrees (melody should be in the inter-waypoint valley/ridge).</item>
    /// </list>
    /// </summary>
    private static double ScoreWaypointAlignment(
        ObligationState state, ModalContract contract, ImmutableArray<int> candidate)
    {
        var chantSection = state.ChantSectionState;
        if (chantSection?.Waypoints is null || chantSection.Waypoints.IsEmpty)
            return 1.0;

        var ctx = chantSection.Waypoints.GetContext(chantSection.ChantSectionProgress);

        return ctx.Phase switch
        {
            WaypointPhase.Approach => ScoreApproach(state, candidate, ctx),
            WaypointPhase.Arrival => ScoreArrival(candidate, ctx),
            WaypointPhase.Departure => ScoreDeparture(state, candidate, ctx),
            WaypointPhase.Sustain => ScoreSustain(candidate, ctx),
            WaypointPhase.InterWaypoint => ScoreInterWaypoint(candidate, ctx),
            _ => 1.0 // BeforeAll, AfterAll — no constraint
        };
    }

    private static double ScoreApproach(
        ObligationState state, ImmutableArray<int> candidate, WaypointContext ctx)
    {
        if (ctx.ActiveWaypoint is null) return 1.0;

        int waypointDeg = ctx.ActiveWaypoint.Degree;
        int endDegree = candidate[^1];
        int startDegree = state.LastEmittedDegree ?? candidate[0];

        // How much closer did we get to the waypoint degree?
        double startDist = Math.Abs(startDegree - waypointDeg);
        double endDist = Math.Abs(endDegree - waypointDeg);

        // Also check directionality: for maxima we should approach from below,
        // for minima from above
        bool correctDirection = ctx.ActiveWaypoint.Kind == WaypointKind.Maximum
            ? endDegree > startDegree || endDegree >= waypointDeg
            : endDegree < startDegree || endDegree <= waypointDeg;

        double closerScore = startDist > 0
            ? Math.Clamp((startDist - endDist) / startDist, -1.0, 1.0)
            : (endDist == 0 ? 1.0 : 0.0);

        // Blend: approaching + correct direction
        double dirBonus = correctDirection ? 0.2 : 0.0;
        double raw = 0.5 + closerScore * 0.5 + dirBonus;

        // Scale by phase intensity (weak far from waypoint, strong near it)
        return 1.0 - ctx.PhaseIntensity * (1.0 - Math.Clamp(raw, 0.0, 1.0));
    }

    private static double ScoreArrival(
        ImmutableArray<int> candidate, WaypointContext ctx)
    {
        if (ctx.ActiveWaypoint is null) return 1.0;

        int waypointDeg = ctx.ActiveWaypoint.Degree;

        // Full credit if the candidate contains the waypoint degree
        foreach (int degree in candidate)
        {
            if (degree == waypointDeg)
                return 1.0;
        }

        // Partial credit based on proximity
        int closest = int.MaxValue;
        foreach (int degree in candidate)
        {
            int dist = Math.Abs(degree - waypointDeg);
            if (dist < closest) closest = dist;
        }

        // 1 step away = 0.7, 2 = 0.5, 3+ decays further
        return Math.Max(0.2, 1.0 - closest * 0.15);
    }

    private static double ScoreDeparture(
        ObligationState state, ImmutableArray<int> candidate, WaypointContext ctx)
    {
        if (ctx.ActiveWaypoint is null) return 1.0;

        int waypointDeg = ctx.ActiveWaypoint.Degree;
        int endDegree = candidate[^1];
        int startDegree = state.LastEmittedDegree ?? candidate[0];

        // For maxima: departing downward; for minima: departing upward
        bool correctDirection = ctx.ActiveWaypoint.Kind == WaypointKind.Maximum
            ? endDegree < startDegree
            : endDegree > startDegree;

        // Distance from waypoint degree — farther = better (departing)
        double endDist = Math.Abs(endDegree - waypointDeg);
        double startDist = Math.Abs(startDegree - waypointDeg);
        double departScore = endDist >= startDist ? 1.0 : 0.5;

        double dirBonus = correctDirection ? 0.2 : 0.0;
        double raw = departScore * 0.8 + dirBonus;

        return 1.0 - ctx.PhaseIntensity * (1.0 - Math.Clamp(raw, 0.0, 1.0));
    }

    private static double ScoreSustain(
        ImmutableArray<int> candidate, WaypointContext ctx)
    {
        if (ctx.ActiveWaypoint is null) return 1.0;

        int waypointDeg = ctx.ActiveWaypoint.Degree;

        // Boost candidates close to the recitation degree, penalize distance
        double totalDist = 0;
        foreach (int degree in candidate)
            totalDist += Math.Abs(degree - waypointDeg);

        double avgDist = totalDist / candidate.Length;

        // Also check for large intervals (recitation should be smooth)
        int maxInterval = 0;
        for (int i = 1; i < candidate.Length; i++)
        {
            int interval = Math.Abs(candidate[i] - candidate[i - 1]);
            if (interval > maxInterval) maxInterval = interval;
        }

        double proximityScore = Math.Max(0.1, 1.0 - avgDist * 0.2);
        double smoothnessScore = maxInterval <= 1 ? 1.0 : Math.Max(0.3, 1.0 - maxInterval * 0.15);

        return proximityScore * 0.7 + smoothnessScore * 0.3;
    }

    private static double ScoreInterWaypoint(
        ImmutableArray<int> candidate, WaypointContext ctx)
    {
        // Between two waypoints, the melody should be in a valley (between maxima)
        // or ridge (between minima). Penalize candidates near either surrounding
        // waypoint's degree.

        double score = 1.0;

        if (ctx.PreviousWaypoint is { Kind: WaypointKind.Maximum } prevMax)
        {
            foreach (int degree in candidate)
            {
                if (degree >= prevMax.Degree)
                    score *= 0.5; // Near or above the previous peak
            }
        }

        if (ctx.NextWaypoint is { Kind: WaypointKind.Maximum } nextMax)
        {
            foreach (int degree in candidate)
            {
                if (degree >= nextMax.Degree)
                    score *= 0.5; // Near or above the next peak
            }
        }

        // Symmetrically for minima: penalize being at or below surrounding valleys
        if (ctx.PreviousWaypoint is { Kind: WaypointKind.Minimum } prevMin)
        {
            foreach (int degree in candidate)
            {
                if (degree <= prevMin.Degree)
                    score *= 0.5;
            }
        }

        if (ctx.NextWaypoint is { Kind: WaypointKind.Minimum } nextMin)
        {
            foreach (int degree in candidate)
            {
                if (degree <= nextMin.Degree)
                    score *= 0.5;
            }
        }

        // Scale by inter-waypoint intensity (strongest at midpoint between waypoints)
        return 1.0 - ctx.PhaseIntensity * (1.0 - Math.Clamp(score, 0.0, 1.0));
    }
}
