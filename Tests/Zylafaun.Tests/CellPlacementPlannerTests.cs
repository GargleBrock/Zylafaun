using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Centonization.Syllabic;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for <see cref="CellPlacementPlanner"/>. The planner is the seam
/// where the chant pipeline asks "what cell ends this cadence?" before any
/// upstream phrase is generated. These tests pin Convention A (abutting
/// handoff: <c>JoinFinalRelative == FinalRelativePitches[0]</c>), determinism
/// under a seeded <see cref="Random"/>, structured Missing results with stable
/// reason text, and order-preserving <c>PlanAll</c>.
/// </summary>
public class CellPlacementPlannerTests
{
    // ──────────────────────────────────────────────────────────
    // Resolved path — built-in catalog
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Plan_BuiltIn_Mediatio_Tenor_Resolves_With_NonEmpty_Pitches()
    {
        var planner = new CellPlacementPlanner(new CellResolver(BuiltInFunctionalCellSets.All));
        var request = new CellSlotRequest(Mode: 1, CellFunction.Mediatio, CellTargetRole.Tenor);

        var placement = planner.Plan(request, new Random(Seed: 1));

        Assert.Equal(CellPlacementOutcome.Resolved, placement.Outcome);
        Assert.NotNull(placement.Cell);
        Assert.False(placement.FinalRelativePitches.IsDefaultOrEmpty);
        Assert.NotNull(placement.JoinFinalRelative);
        Assert.Null(placement.MissingReason);
    }

    [Fact]
    public void Plan_Resolved_JoinPitch_Equals_First_Authored_Pitch_ConventionA()
    {
        var planner = new CellPlacementPlanner(new CellResolver(BuiltInFunctionalCellSets.All));
        var request = new CellSlotRequest(Mode: 3, CellFunction.PhraseFinal, CellTargetRole.ModeFinal);

        var placement = planner.Plan(request, new Random(Seed: 7));

        // Convention A: every authored pitch is sounded; the first authored pitch is
        // the soft adjacency target for the upstream phrase.
        Assert.Equal(CellPlacementOutcome.Resolved, placement.Outcome);
        Assert.Equal(placement.FinalRelativePitches[0], placement.JoinFinalRelative);
    }

    [Fact]
    public void Plan_Is_Deterministic_For_Same_Seed()
    {
        var planner = new CellPlacementPlanner(new CellResolver(BuiltInFunctionalCellSets.All));
        var request = new CellSlotRequest(Mode: 5, CellFunction.Mediatio, CellTargetRole.Tenor);

        var a = planner.Plan(request, new Random(Seed: 42));
        var b = planner.Plan(request, new Random(Seed: 42));

        Assert.Equal(a.Outcome, b.Outcome);
        Assert.Equal(a.FinalRelativePitches, b.FinalRelativePitches);
        Assert.Equal(a.JoinFinalRelative, b.JoinFinalRelative);
    }

    // ──────────────────────────────────────────────────────────
    // Missing path
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Plan_Returns_Missing_For_Uncovered_FunctionTargetRole_Combo()
    {
        // The seed library covers exactly two slot families per mode:
        //   Mediatio   → Tenor
        //   PhraseFinal → ModeFinal
        // PhraseFinal → Tenor is a legitimate-looking but uncovered combination,
        // so the planner must surface it as Missing rather than throwing.
        // (Note: invalid modes like 99 are a hard programming error in the
        //  resolver contract — not a "miss" — so we don't use them here.)
        var planner = new CellPlacementPlanner(new CellResolver(BuiltInFunctionalCellSets.All));
        var request = new CellSlotRequest(Mode: 1, CellFunction.PhraseFinal, CellTargetRole.Tenor);

        var placement = planner.Plan(request, new Random(Seed: 1));

        Assert.Equal(CellPlacementOutcome.Missing, placement.Outcome);
        Assert.Null(placement.Cell);
        Assert.True(placement.FinalRelativePitches.IsDefaultOrEmpty);
        Assert.Null(placement.JoinFinalRelative);
        Assert.NotNull(placement.MissingReason);
        Assert.Contains("No cell coverage", placement.MissingReason);
        Assert.Contains("Mode 1", placement.MissingReason);
        Assert.Contains("PhraseFinal", placement.MissingReason);
        Assert.Contains("Tenor", placement.MissingReason);
    }

    [Fact]
    public void Plan_Missing_Reason_Mentions_Function_And_TargetRole()
    {
        var planner = new CellPlacementPlanner(new CellResolver(BuiltInFunctionalCellSets.All));
        // Construct a slot the seed library doesn't cover (Mediatio→ModeFinal).
        var request = new CellSlotRequest(Mode: 1, CellFunction.Mediatio, CellTargetRole.ModeFinal);

        var placement = planner.Plan(request, new Random(Seed: 1));

        Assert.Equal(CellPlacementOutcome.Missing, placement.Outcome);
        Assert.Contains("Mediatio", placement.MissingReason);
        Assert.Contains("ModeFinal", placement.MissingReason);
    }

    // ──────────────────────────────────────────────────────────
    // PlanAll — order preservation
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void PlanAll_Preserves_Request_Order_And_Length()
    {
        var planner = new CellPlacementPlanner(new CellResolver(BuiltInFunctionalCellSets.All));
        var requests = new[]
        {
            new CellSlotRequest(Mode: 1, CellFunction.Mediatio,    CellTargetRole.Tenor),
            new CellSlotRequest(Mode: 1, CellFunction.PhraseFinal, CellTargetRole.ModeFinal),
            // Valid mode, but PhraseFinal→Tenor is an uncovered slot in the seed
            // library — exercises the Missing path through PlanAll.
            new CellSlotRequest(Mode: 2, CellFunction.PhraseFinal, CellTargetRole.Tenor),
            new CellSlotRequest(Mode: 3, CellFunction.PhraseFinal, CellTargetRole.ModeFinal),
        };

        var placements = planner.PlanAll(requests, new Random(Seed: 11));

        Assert.Equal(requests.Length, placements.Length);
        for (int i = 0; i < requests.Length; i++)
            Assert.Same(requests[i], placements[i].Request);

        Assert.Equal(CellPlacementOutcome.Resolved, placements[0].Outcome);
        Assert.Equal(CellPlacementOutcome.Resolved, placements[1].Outcome);
        Assert.Equal(CellPlacementOutcome.Missing,  placements[2].Outcome);
        Assert.Equal(CellPlacementOutcome.Resolved, placements[3].Outcome);
    }

    // ──────────────────────────────────────────────────────────
    // Defensive validation
    // ──────────────────────────────────────────────────────────

    [Fact]
    public void Ctor_Throws_On_Null_Resolver()
    {
        Assert.Throws<ArgumentNullException>(() => new CellPlacementPlanner(resolver: null!));
    }

    [Fact]
    public void Plan_Throws_On_Null_Request_Or_Rng()
    {
        var planner = new CellPlacementPlanner(new CellResolver(BuiltInFunctionalCellSets.All));
        Assert.Throws<ArgumentNullException>(() => planner.Plan(null!, new Random(Seed: 1)));
        Assert.Throws<ArgumentNullException>(() =>
            planner.Plan(new CellSlotRequest(1, CellFunction.Mediatio, CellTargetRole.Tenor), null!));
    }
}
