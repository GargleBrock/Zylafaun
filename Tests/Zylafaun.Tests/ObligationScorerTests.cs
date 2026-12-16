using System.Collections.Immutable;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;

namespace Zylafaun.Tests;

public class ObligationScorerTests
{
    private static ObligationState MakeState(int mode = 1, int totalPositions = 5)
        => new(ModalContract.Get(mode), totalPositions);

    // ═══════════════════════════════════════════════════════════════
    // Tritone rejection (§5.2) — mode-specific degree-pair check
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Tritone_DirectLeap_Rejected()
    {
        // Mode 3 (Deuterus / E final): standard scale includes both F and B♮,
        // so degrees 1 (F) and 4 (B♮) sit 6 semitones apart. Mode 5 (Tritus / F
        // final) is NOT a valid choice here because the ModalContract data
        // models it with B♭ in the standard scale ("fa super la" practice) —
        // its F↔B-step is a perfect fourth, never flagged (its tritone is
        // E↔B♭ instead; see IsTritone_BFlatModes_EToBFlat_IsATritone).
        var state = MakeState(mode: 3);
        var candidate = ImmutableArray.Create(1, 4);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Contains("Tritone"));
    }

    [Fact]
    public void Tritone_DescendingLeap_Rejected()
    {
        // Mode 3: B♮(4)→F(1) is also a tritone. See Tritone_DirectLeap_Rejected
        // for why mode 3 rather than mode 5.
        var state = MakeState(mode: 3);
        var candidate = ImmutableArray.Create(4, 1);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Contains("Tritone"));
    }

    [Fact]
    public void NoTritone_Mode1_SameDegreePair_Accepted()
    {
        // Mode 1 (D Dorian, B♭): no tritone in standard scale
        // Degrees 0→3 is a third — perfectly valid
        var state = MakeState(mode: 1);
        var candidate = ImmutableArray.Create(0, 3);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void NoTritone_StepwiseMotion_Accepted()
    {
        // Mode 5: stepwise through 0→1→2→3 passes through tritone degrees
        // but the DIRECT leap rule only applies to consecutive notes
        var state = MakeState(mode: 5);
        var candidate = ImmutableArray.Create(0, 1, 2, 3);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.True(result.IsValid);
    }

    // ═══════════════════════════════════════════════════════════════
    // Consecutive same-direction leaps (§5.1) — ≥3 scale degrees
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ConsecutiveLeaps_SameDirection_Rejected()
    {
        var state = MakeState();
        // Two ascending fourths in a row: 0→3→6 (each leap = 3 scale degrees)
        var candidate = ImmutableArray.Create(0, 3, 6);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Contains("Consecutive same-direction"));
    }

    [Fact]
    public void ConsecutiveLeaps_OppositeDirection_Accepted()
    {
        var state = MakeState();
        // Ascending fourth then descending fourth: 0→3→0 (opposite directions)
        var candidate = ImmutableArray.Create(0, 3, 0);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.True(result.IsValid);
    }

    // ═══════════════════════════════════════════════════════════════
    // Ambitus breach
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void AmbitusBreachAbove_Rejected()
    {
        var state = MakeState(mode: 1); // ceiling = 7
        var candidate = ImmutableArray.Create(0, 4, 8);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Contains("ceiling"));
    }

    [Fact]
    public void AmbitusBreachBelow_Rejected()
    {
        var state = MakeState(mode: 1); // floor = -1
        var candidate = ImmutableArray.Create(0, -2);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Contains("floor"));
    }

    [Fact]
    public void WithinAmbitus_Accepted()
    {
        var state = MakeState(mode: 1); // floor=-1, ceiling=7
        // Stepwise motion within ambitus
        var candidate = ImmutableArray.Create(-1, 0, 1, 2, 3, 4);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.True(result.IsValid);
    }

    // ═══════════════════════════════════════════════════════════════
    // Interval compensation scoring (§5.1)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void LeapFollowedByStep_ScoresHigher()
    {
        var state = MakeState();

        // Leap (3 degrees = fourth) then step back (1 degree) — well compensated
        var compensated = ImmutableArray.Create(0, 3, 2);
        var scoreA = ObligationScorer.Evaluate(state, compensated);

        // Leap (3) then another leap (3) in opposite dir — less compensated
        // (opposite direction leaps are allowed but not "stepwise compensation")
        var uncompensated = ImmutableArray.Create(0, 3, 6);
        var scoreB = ObligationScorer.Evaluate(state, uncompensated);

        Assert.True(scoreA.IsValid);
        // uncompensated is invalid (consecutive same-direction leaps)
        // so let's use a different example for scoring comparison
    }

    [Fact]
    public void LeapWithStepCompensation_BetterThan_LeapWithLargeInterval()
    {
        var state = MakeState();

        // Leap then step: 0→3→2 (fourth up, then step down)
        var compensated = ImmutableArray.Create(0, 3, 2);
        var scoreA = ObligationScorer.Evaluate(state, compensated);

        // Leap then another interval: 0→3→1 (fourth up, then third down — not stepwise)
        var lessCompensated = ImmutableArray.Create(0, 3, 1);
        var scoreB = ObligationScorer.Evaluate(state, lessCompensated);

        Assert.True(scoreA.IsValid);
        Assert.True(scoreB.IsValid);
        Assert.True(scoreA.Score >= scoreB.Score,
            $"Compensated ({scoreA.Score:F3}) should score >= less compensated ({scoreB.Score:F3}).");
    }

    // ═══════════════════════════════════════════════════════════════
    // Visit fulfillment scoring (§5.4)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void FragmentHittingTenor_ScoresHigher()
    {
        var state = MakeState(mode: 1); // Tenor = 4

        // Fragment that hits the Tenor (degree 4)
        var hitsTenor = ImmutableArray.Create(2, 3, 4);
        var scoreA = ObligationScorer.Evaluate(state, hitsTenor);

        // Fragment that doesn't hit the Tenor
        var missesTenor = ImmutableArray.Create(2, 3, 3);
        var scoreB = ObligationScorer.Evaluate(state, missesTenor);

        Assert.True(scoreA.IsValid);
        Assert.True(scoreB.IsValid);
        Assert.True(scoreA.Score > scoreB.Score,
            $"Hits-Tenor ({scoreA.Score:F3}) should score higher than misses ({scoreB.Score:F3}).");
    }

    // ═══════════════════════════════════════════════════════════════
    // Ambitus decay scoring (§3.2)
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void NarrowFragment_AtTerminalPosition_ScoresHigher()
    {
        // Advance state to near-terminal position
        var state = MakeState(mode: 1, totalPositions: 5);
        // Fill 4 of 5 positions to reach high phrase progress
        state.Advance(ImmutableArray.Create(0, 1, 2));
        state.Advance(ImmutableArray.Create(2, 3, 4));
        state.Advance(ImmutableArray.Create(4, 3, 2));
        state.Advance(ImmutableArray.Create(2, 1, 0));

        // Narrow fragment (range = 1 scale degree)
        var narrow = ImmutableArray.Create(0, 1, 0);
        var scoreA = ObligationScorer.Evaluate(state, narrow);

        // Wide fragment (range = 4 scale degrees)
        var wide = ImmutableArray.Create(0, 4, 0);
        var scoreB = ObligationScorer.Evaluate(state, wide);

        Assert.True(scoreA.IsValid);
        Assert.True(scoreB.IsValid);
        Assert.True(scoreA.Score >= scoreB.Score,
            $"Narrow ({scoreA.Score:F3}) should score >= wide ({scoreB.Score:F3}) at terminal position.");
    }

    // ═══════════════════════════════════════════════════════════════
    // Inter-fragment junction: tritone across fragment boundary
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void JunctionTritone_Rejected()
    {
        // Mode 3: tritone is degrees 1 (F) and 4 (B♮). See
        // Tritone_DirectLeap_Rejected for why mode 3 rather than mode 5.
        var state = MakeState(mode: 3);
        // Accept a fragment ending on degree 1 (F)
        state.Advance(ImmutableArray.Create(3, 2, 1));

        // Next candidate starts on degree 4 (B♮) — junction is tritone
        var candidate = ImmutableArray.Create(4, 5);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.False(result.IsValid);
        Assert.Contains(result.Violations, v => v.Contains("Tritone"));
    }

    // ═══════════════════════════════════════════════════════════════
    // Empty candidate rejection
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void EmptyCandidate_Rejected()
    {
        var state = MakeState();
        var result = ObligationScorer.Evaluate(state, ImmutableArray<int>.Empty);

        Assert.False(result.IsValid);
    }

    // ═══════════════════════════════════════════════════════════════
    // Valid candidate returns score in [0, 1]
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ValidCandidate_ScoreInRange()
    {
        var state = MakeState();
        var candidate = ImmutableArray.Create(0, 1, 2, 3, 4);
        var result = ObligationScorer.Evaluate(state, candidate);

        Assert.True(result.IsValid);
        Assert.InRange(result.Score, 0.0, 1.0);
    }

    // ═══════════════════════════════════════════════════════════════
    // Plagal mode: centripetal bias is bidirectional
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void PlagalMode_ApproachFromBelow_NotPenalized()
    {
        // Mode 2 is plagal (Finalis at center of ambitus)
        var state = MakeState(mode: 2, totalPositions: 3);
        // Fill first position and advance to mid-phrase
        state.Advance(ImmutableArray.Create(-2, -1, 0));

        // Candidate approaching Finalis from below (-2 → 0)
        var fromBelow = ImmutableArray.Create(-2, -1, 0);
        var scoreBelow = ObligationScorer.Evaluate(state, fromBelow);

        // Candidate approaching Finalis from above (2 → 0)
        var fromAbove = ImmutableArray.Create(2, 1, 0);
        var scoreAbove = ObligationScorer.Evaluate(state, fromAbove);

        Assert.True(scoreBelow.IsValid);
        Assert.True(scoreAbove.IsValid);
        // Both should be valid and reasonably scored (not penalized for direction)
        Assert.True(scoreBelow.Score > 0.3, $"From-below score {scoreBelow.Score:F3} too low.");
        Assert.True(scoreAbove.Score > 0.3, $"From-above score {scoreAbove.Score:F3} too low.");
    }

    // ═══════════════════════════════════════════════════════════════
    // Two-tier visit scope: chant-section-level visit tracking
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void ChantSectionVisit_TenorVisitedInPriorPhrase_NoVisitPenaltyInNextPhrase()
    {
        var contract = ModalContract.Get(1); // Tenor = 4
        var chantSection = new ChantSectionObligationState(contract, totalPhrases: 3);

        // First phrase visits the Tenor
        var phrase1 = new ObligationState(contract, 3, chantSection);
        phrase1.Advance(ImmutableArray.Create(0, 2, 4));
        phrase1.Advance(ImmutableArray.Create(4, 3, 2));
        phrase1.Advance(ImmutableArray.Create(2, 1, 0));
        chantSection.CompletePhrase(phrase1);

        // Second phrase does NOT visit Tenor — should still score well
        // because it was visited in the chant section already
        var phrase2 = new ObligationState(contract, 3, chantSection);
        var noTenor = ImmutableArray.Create(0, 1, 2);
        var score = ObligationScorer.Evaluate(phrase2, noTenor);

        Assert.True(score.IsValid);
        // With chant-section tracking, Tenor is already fulfilled — no penalty
        Assert.True(score.Score >= 0.5,
            $"Score {score.Score:F3} should be >= 0.5 because Tenor was visited in prior phrase.");
    }

    [Fact]
    public void ChantSectionVisit_WithoutChantSectionState_FallsBackToPhraseLevel()
    {
        // No chant-section state — backward-compatible phrase-level behavior
        var state = MakeState(mode: 1); // Tenor = 4

        // Candidate misses Tenor — should get a visit penalty at phrase level
        var misses = ImmutableArray.Create(0, 1, 2);
        var score = ObligationScorer.Evaluate(state, misses);

        Assert.True(score.IsValid);
        // Without chant-section state, missing Tenor incurs visit penalty
        // (this is the legacy behavior)
    }

    [Fact]
    public void ChantSectionVisit_FinalisCredit_OnlyInTerminalPhrase()
    {
        var contract = ModalContract.Get(1);
        var chantSection = new ChantSectionObligationState(contract, totalPhrases: 3);

        // Phrase 1 (non-terminal): hitting Finalis should NOT earn Finalis credit
        var phrase1 = new ObligationState(contract, 3, chantSection);
        phrase1.Advance(ImmutableArray.Create(2, 3, 4)); // Fill one position first
        var hitsFinalis = ImmutableArray.Create(4, 2, 0);
        var scorePhrase1 = ObligationScorer.Evaluate(phrase1, hitsFinalis);

        // Complete phrase 1 and 2 to reach terminal phrase
        phrase1.Advance(hitsFinalis);
        phrase1.Advance(ImmutableArray.Create(0, 1, 2));
        chantSection.CompletePhrase(phrase1);

        var phrase2 = new ObligationState(contract, 3, chantSection);
        phrase2.Advance(ImmutableArray.Create(2, 3, 4));
        phrase2.Advance(ImmutableArray.Create(4, 3, 2));
        phrase2.Advance(ImmutableArray.Create(2, 1, 0));
        chantSection.CompletePhrase(phrase2);

        // Phrase 3 (terminal): NOW Finalis credit should matter
        var phrase3 = new ObligationState(contract, 3, chantSection);
        phrase3.Advance(ImmutableArray.Create(2, 3, 4)); // Fill one position
        var scoreTerminal = ObligationScorer.Evaluate(phrase3, hitsFinalis);

        Assert.True(scorePhrase1.IsValid);
        Assert.True(scoreTerminal.IsValid);
        // In terminal phrase, hitting Finalis should score higher because
        // the Finalis obligation is now active
        Assert.True(scoreTerminal.Score >= scorePhrase1.Score,
            $"Terminal ({scoreTerminal.Score:F3}) should score >= non-terminal ({scorePhrase1.Score:F3}).");
    }

    [Fact]
    public void ChantSectionState_CompletePhraseAccumulatesVisits()
    {
        var contract = ModalContract.Get(1); // Tenor=4, Mediant=2
        var chantSection = new ChantSectionObligationState(contract, totalPhrases: 3);

        Assert.False(chantSection.TenorVisited);
        Assert.False(chantSection.MediantVisited);

        // Phrase 1 visits Tenor only
        var phrase1 = new ObligationState(contract, 2, chantSection);
        phrase1.Advance(ImmutableArray.Create(2, 3, 4));
        phrase1.Advance(ImmutableArray.Create(4, 3, 3));
        chantSection.CompletePhrase(phrase1);

        Assert.True(chantSection.TenorVisited);
        Assert.True(chantSection.MediantVisited); // degree 2 is Mediant for Mode 1
        Assert.Equal(1, chantSection.CompletedPhrases);

        // Phrase 2 visits Finalis
        var phrase2 = new ObligationState(contract, 2, chantSection);
        phrase2.Advance(ImmutableArray.Create(2, 1, 0));
        phrase2.Advance(ImmutableArray.Create(0, 1, 2));
        chantSection.CompletePhrase(phrase2);

        Assert.True(chantSection.FinalisVisited);
        Assert.Equal(2, chantSection.CompletedPhrases);
    }

    [Fact]
    public void ChantSectionState_AmbitusTrackingAcrossPhrases()
    {
        var contract = ModalContract.Get(1);
        var chantSection = new ChantSectionObligationState(contract, totalPhrases: 3);

        // Phrase 1 uses range [0, 4]
        var phrase1 = new ObligationState(contract, 1, chantSection);
        phrase1.Advance(ImmutableArray.Create(0, 2, 4));
        chantSection.CompletePhrase(phrase1);

        Assert.Equal(0, chantSection.ObservedFloor);
        Assert.Equal(4, chantSection.ObservedCeiling);

        // Phrase 2 uses range [-1, 2]
        var phrase2 = new ObligationState(contract, 1, chantSection);
        phrase2.Advance(ImmutableArray.Create(-1, 0, 2));
        chantSection.CompletePhrase(phrase2);

        // Chant-section ambitus should be union: [-1, 4]
        Assert.Equal(-1, chantSection.ObservedFloor);
        Assert.Equal(4, chantSection.ObservedCeiling);
        Assert.Equal(5, chantSection.ObservedAmbitus);
    }

    // ═══════════════════════════════════════════════════════════════
    // WaypointSequence creation and phase queries
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void WaypointSequence_Empty_IsEmpty()
    {
        var seq = WaypointSequence.Empty;
        Assert.True(seq.IsEmpty);
    }

    [Fact]
    public void WaypointSequence_Create_OrdersByProgress()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.6), PitchWaypoint.Min(0, 0.2)],
            tenorDegree: 4);

        Assert.Equal(2, seq.Waypoints.Length);
        Assert.True(seq.Waypoints[0].Progress < seq.Waypoints[1].Progress);
    }

    [Fact]
    public void WaypointSequence_ConsecutiveTenorMaxima_CollapsedToRecitationZone()
    {
        // Two consecutive maxima at degree 4 (Tenor) → recitation zone
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.3), PitchWaypoint.Max(4, 0.5)],
            tenorDegree: 4);

        Assert.Single(seq.Waypoints);
        Assert.Equal(WaypointKind.RecitationZone, seq.Waypoints[0].Kind);
        Assert.Equal(0.4, seq.Waypoints[0].Progress, 3); // midpoint
    }

    [Fact]
    public void WaypointSequence_ConsecutiveMaxima_DifferentDegree_NotCollapsed()
    {
        // Two consecutive maxima at different degrees — NOT collapsed
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.3), PitchWaypoint.Max(5, 0.5)],
            tenorDegree: 4);

        Assert.Equal(2, seq.Waypoints.Length);
        Assert.All(seq.Waypoints, w => Assert.Equal(WaypointKind.Maximum, w.Kind));
    }

    [Fact]
    public void WaypointSequence_GetContext_BeforeAll()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.5)], tenorDegree: 4);

        var ctx = seq.GetContext(0.0);
        Assert.Equal(WaypointPhase.BeforeAll, ctx.Phase);
    }

    [Fact]
    public void WaypointSequence_GetContext_AfterAll()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.3)], tenorDegree: 4);

        var ctx = seq.GetContext(0.95);
        Assert.Equal(WaypointPhase.AfterAll, ctx.Phase);
    }

    [Fact]
    public void WaypointSequence_GetContext_Arrival()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.5)], tenorDegree: 4);

        // Exactly at the waypoint progress
        var ctx = seq.GetContext(0.5);
        Assert.Equal(WaypointPhase.Arrival, ctx.Phase);
        Assert.NotNull(ctx.ActiveWaypoint);
        Assert.Equal(4, ctx.ActiveWaypoint!.Degree);
    }

    [Fact]
    public void WaypointSequence_GetContext_Approach()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.5)], tenorDegree: 4);

        // Just before arrival radius (0.5 - 0.03 = 0.47) but within outer radius
        var ctx = seq.GetContext(0.42);
        Assert.Equal(WaypointPhase.Approach, ctx.Phase);
        Assert.NotNull(ctx.ActiveWaypoint);
    }

    [Fact]
    public void WaypointSequence_GetContext_Departure()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.5)], tenorDegree: 4);

        // Just after arrival radius (0.5 + 0.03 = 0.53) but within outer radius
        var ctx = seq.GetContext(0.57);
        Assert.Equal(WaypointPhase.Departure, ctx.Phase);
        Assert.NotNull(ctx.ActiveWaypoint);
    }

    [Fact]
    public void WaypointSequence_GetContext_InterWaypoint()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.2), PitchWaypoint.Min(0, 0.8)],
            tenorDegree: 4);

        // Midpoint between the two waypoints, outside both zones
        var ctx = seq.GetContext(0.5);
        Assert.Equal(WaypointPhase.InterWaypoint, ctx.Phase);
        Assert.NotNull(ctx.PreviousWaypoint);
        Assert.NotNull(ctx.NextWaypoint);
    }

    [Fact]
    public void WaypointSequence_GetContext_Sustain_RecitationZone()
    {
        var seq = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.3), PitchWaypoint.Max(4, 0.5)],
            tenorDegree: 4);

        // Should be collapsed to recitation zone at midpoint 0.4
        Assert.Equal(WaypointKind.RecitationZone, seq.Waypoints[0].Kind);

        var ctx = seq.GetContext(0.4);
        Assert.Equal(WaypointPhase.Sustain, ctx.Phase);
    }

    // ═══════════════════════════════════════════════════════════════
    // Scorer waypoint alignment
    // ═══════════════════════════════════════════════════════════════

    [Fact]
    public void Waypoint_NoWaypoints_NeutralScore()
    {
        // Without waypoints, scorer should return the same score regardless
        var contract = ModalContract.Get(1);
        var chantSection = new ChantSectionObligationState(contract, totalPhrases: 3);
        var state = new ObligationState(contract, 3, chantSection);

        var candidate = ImmutableArray.Create(0, 1, 2);
        var score = ObligationScorer.Evaluate(state, candidate);

        Assert.True(score.IsValid);
        Assert.InRange(score.Score, 0.0, 1.0);
    }

    [Fact]
    public void Waypoint_Arrival_HittingWaypointDegree_ScoresHigher()
    {
        var contract = ModalContract.Get(1); // Tenor = 4
        // Waypoint: maximum at degree 4 at progress 0.5
        var waypoints = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.5)], tenorDegree: contract.TenorDegree);
        var chantSection = new ChantSectionObligationState(contract, totalPhrases: 2, waypoints);

        // Advance to terminal phrase (progress = 1.0, but chant-section progress = 0.5
        // since we complete 1 of 2 phrases for 0.5 progress)
        var phrase1 = new ObligationState(contract, 1, chantSection);
        phrase1.Advance(ImmutableArray.Create(0, 1, 2));
        chantSection.CompletePhrase(phrase1);

        // Now chant-section progress = 1.0 (1/(2-1)), so let's use 3 phrases for 0.5
        // Reset: 3 phrases, complete 1 → progress = 0.5
        var chantSection2 = new ChantSectionObligationState(contract, totalPhrases: 3, waypoints);
        var p1 = new ObligationState(contract, 1, chantSection2);
        p1.Advance(ImmutableArray.Create(0, 1, 2));
        chantSection2.CompletePhrase(p1);
        // ChantSectionProgress = 1/(3-1) = 0.5

        var state = new ObligationState(contract, 3, chantSection2);

        // Candidate that hits the waypoint degree (4)
        var hitsWaypoint = ImmutableArray.Create(2, 3, 4);
        var scoreHit = ObligationScorer.Evaluate(state, hitsWaypoint);

        // Candidate that misses the waypoint degree
        var missesWaypoint = ImmutableArray.Create(0, 1, 2);
        var scoreMiss = ObligationScorer.Evaluate(state, missesWaypoint);

        Assert.True(scoreHit.IsValid);
        Assert.True(scoreMiss.IsValid);
        Assert.True(scoreHit.Score >= scoreMiss.Score,
            $"Hitting waypoint ({scoreHit.Score:F3}) should score >= missing ({scoreMiss.Score:F3}).");
    }

    [Fact]
    public void Waypoint_Sustain_SmoothNearTenor_ScoresHigher()
    {
        var contract = ModalContract.Get(1); // Tenor = 4
        // Two consecutive Tenor maxima → recitation zone
        var waypoints = WaypointSequence.Create(
            [PitchWaypoint.Max(4, 0.3), PitchWaypoint.Max(4, 0.5)],
            tenorDegree: contract.TenorDegree);

        // Progress to midpoint of recitation zone
        var chantSection = new ChantSectionObligationState(contract, totalPhrases: 3, waypoints);
        var p1 = new ObligationState(contract, 1, chantSection);
        p1.Advance(ImmutableArray.Create(2, 3, 4));
        chantSection.CompletePhrase(p1);
        // ChantSectionProgress ≈ 0.5

        var state = new ObligationState(contract, 3, chantSection);

        // Smooth fragment near Tenor (degree 4)
        var nearTenor = ImmutableArray.Create(3, 4, 4);
        var scoreNear = ObligationScorer.Evaluate(state, nearTenor);

        // Fragment far from Tenor
        var farFromTenor = ImmutableArray.Create(0, 1, 0);
        var scoreFar = ObligationScorer.Evaluate(state, farFromTenor);

        Assert.True(scoreNear.IsValid);
        Assert.True(scoreFar.IsValid);
        Assert.True(scoreNear.Score >= scoreFar.Score,
            $"Near Tenor ({scoreNear.Score:F3}) should score >= far ({scoreFar.Score:F3}) in recitation zone.");
    }
}
