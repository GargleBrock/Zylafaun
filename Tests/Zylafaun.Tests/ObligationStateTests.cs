using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for ObligationState and related types.
/// Based on sanity tests from continuity_and_obligation_model.md.
/// </summary>
public class ObligationStateTests
{
    [Fact]
    public void Zero_HasNoObligation()
    {
        var state = ObligationState.Zero;
        Assert.Equal(0.0, state.Close);
        Assert.Equal(0.0, state.Link);
        Assert.False(state.HasClosurePressure);
        Assert.False(state.HasContinuityPressure);
    }

    [Fact]
    public void ApplyGeneration_IncreasesObligation()
    {
        var state = ObligationState.Zero
            .ApplyGeneration(0.5, 0.3);

        Assert.Equal(0.5, state.Close);
        Assert.Equal(0.3, state.Link);
    }

    [Fact]
    public void ApplyDischarge_DecreasesObligation()
    {
        var state = new ObligationState(1.0, 0.8)
            .ApplyDischarge(0.5, 0.3);

        Assert.Equal(0.5, state.Close);
        Assert.Equal(0.5, state.Link);
    }

    [Fact]
    public void ApplyDischarge_ClampsToZero()
    {
        var state = new ObligationState(0.3, 0.2)
            .ApplyDischarge(1.0, 1.0);

        Assert.Equal(0.0, state.Close);
        Assert.Equal(0.0, state.Link);
    }

    [Fact]
    public void ApplyStrongCadence_ClearsAllObligation()
    {
        var state = new ObligationState(2.5, 1.8)
            .ApplyStrongCadence();

        Assert.Equal(0.0, state.Close);
        Assert.Equal(0.0, state.Link);
    }

    [Fact]
    public void RisingCloseObligation_MakesCadencesMoreLikely()
    {
        // Sanity test: Rising O_close → cadences become increasingly likely
        var state = ObligationState.Zero;

        // Simulate adding phrase body multiple times
        state = state.ApplyGeneration(PhraseComponentDefinition.PhraseBody.Generation);
        Assert.True(state.Close > 0);

        state = state.ApplyGeneration(PhraseComponentDefinition.PhraseBody.Generation);
        Assert.True(state.HasClosurePressure);  // Close > 0.5
    }

    [Fact]
    public void WeakCadence_PartiallyDischargesObligation()
    {
        var state = new ObligationState(1.5, 1.0);
        state = PhraseComponentDefinition.WeakCadence.Apply(state);

        // Weak cadence: dis=(0.8, 0.3)
        Assert.Equal(0.7, state.Close, precision: 2);
        Assert.Equal(0.7, state.Link, precision: 2);
    }

    [Fact]
    public void StrongCadence_FullyDischargesObligation()
    {
        var state = new ObligationState(2.5, 1.8);
        state = PhraseComponentDefinition.StrongCadence.Apply(state);

        Assert.Equal(0.0, state.Close);
        Assert.Equal(0.0, state.Link);
    }

    [Fact]
    public void Cauda_DoesNotResolveClosureObligation()
    {
        // Sanity test: Cauda → does not resolve O_close
        var state = new ObligationState(1.0, 0.5);
        state = PhraseComponentDefinition.Cauda.Apply(state);

        // Cauda: dis=(0.0, 0.2)
        Assert.Equal(1.0, state.Close);  // Unchanged
        Assert.Equal(0.3, state.Link, precision: 2);  // Reduced by 0.2
    }

    [Fact]
    public void BoundaryInheritance_StrongClosure_SuppressesCarryover()
    {
        var state = new ObligationState(1.0, 1.0);

        // Strong closure: R = 1.0, so t_close = 0
        state = state.ApplyBoundaryInheritance(finality: 1.0, continuityStrength: 0.0);

        Assert.Equal(0.0, state.Close);
        Assert.Equal(0.0, state.Link);
    }

    [Fact]
    public void BoundaryInheritance_WeakClosure_AllowsCarryover()
    {
        var state = new ObligationState(1.0, 1.0);

        // Weak closure: R = 0.4, C = 0.7
        state = state.ApplyBoundaryInheritance(finality: 0.4, continuityStrength: 0.7);

        Assert.Equal(0.6, state.Close, precision: 2);  // 1.0 * 0.6
        Assert.Equal(0.7, state.Link, precision: 2);   // 1.0 * 0.7
    }

    [Fact]
    public void DifferentiaInjection_AddsLinkObligation()
    {
        var state = new ObligationState(0.0, 0.2);
        state = state.InjectDifferentiaObligation(continuityStrength: 0.9);

        // O_link += 0.8 * C = 0.8 * 0.9 = 0.72
        Assert.Equal(0.0, state.Close);
        Assert.Equal(0.92, state.Link, precision: 2);
    }
}

/// <summary>
/// Unit tests for BoundaryConstraint and PitchConstraint.
/// </summary>
public class BoundaryConstraintTests
{
    [Fact]
    public void StrongClosure_HasZeroContinuityStrength()
    {
        var bc = BoundaryConstraint.StrongClosure;
        Assert.Equal(0.0, bc.ContinuityStrength);
        Assert.Equal(1.0, bc.Finality);
    }

    [Fact]
    public void WeakClosure_HasModerateContinuityStrength()
    {
        var bc = BoundaryConstraint.WeakClosure;
        Assert.Equal(0.7, bc.ContinuityStrength);
        Assert.Equal(0.0, bc.Finality);  // C > 0.5 → R = 0
    }

    [Fact]
    public void Differentia_HasStrongPitchConstraint()
    {
        var bc = BoundaryConstraint.Differentia(entryPitch: 5, name: "1D");

        Assert.Equal(0.9, bc.ContinuityStrength);
        Assert.True(bc.HasPitchConstraint);
        Assert.True(bc.IsDifferentia);
        Assert.Equal("1D", bc.NamedDifferentia);
    }

    [Fact]
    public void PitchConstraint_SinglePitch_MatchesExactly()
    {
        var pc = new PitchConstraint(5);

        Assert.True(pc.IsSinglePitch);
        Assert.True(pc.IsSatisfiedBy(5));
        Assert.False(pc.IsSatisfiedBy(4));
        Assert.False(pc.IsSatisfiedBy(6));
    }

    [Fact]
    public void PitchConstraint_Range_MatchesWithinRange()
    {
        var pc = new PitchConstraint(3, 7);

        Assert.False(pc.IsSinglePitch);
        Assert.False(pc.IsSatisfiedBy(2));
        Assert.True(pc.IsSatisfiedBy(3));
        Assert.True(pc.IsSatisfiedBy(5));
        Assert.True(pc.IsSatisfiedBy(7));
        Assert.False(pc.IsSatisfiedBy(8));
    }

    [Fact]
    public void PitchConstraint_Match_DecaysWithDistance()
    {
        var pc = new PitchConstraint(5);

        Assert.Equal(1.0, pc.Match(5));
        Assert.True(pc.Match(6) < 1.0);
        Assert.True(pc.Match(7) < pc.Match(6));
        Assert.True(pc.Match(4) < 1.0);
    }
}

/// <summary>
/// Unit tests for PhraseComponentDefinition.
/// </summary>
public class PhraseComponentDefinitionTests
{
    [Fact]
    public void Intonation_GeneratesSmallObligation()
    {
        var def = PhraseComponentDefinition.Intonation;

        Assert.Equal(0.2, def.Generation.Close);
        Assert.Equal(0.4, def.Generation.Link);
        Assert.Equal(0.0, def.Discharge.Close);
        Assert.Equal(0.0, def.Discharge.Link);
        Assert.False(def.IsCadence);
    }

    [Fact]
    public void PhraseBody_IsPrimaryGenerator()
    {
        var def = PhraseComponentDefinition.PhraseBody;

        Assert.Equal(1.0, def.Generation.Close);
        Assert.Equal(0.7, def.Generation.Link);
        Assert.False(def.IsCadence);
    }

    [Fact]
    public void WeakCadence_DischargesPartially()
    {
        var def = PhraseComponentDefinition.WeakCadence;

        Assert.True(def.IsCadence);
        Assert.False(def.IsStrongCadence);
        Assert.Equal(0.8, def.Discharge.Close);
        Assert.Equal(0.3, def.Discharge.Link);
    }

    [Fact]
    public void StrongCadence_DischargesCompletely()
    {
        var def = PhraseComponentDefinition.StrongCadence;

        Assert.True(def.IsCadence);
        Assert.True(def.IsStrongCadence);
        Assert.Equal(double.PositiveInfinity, def.Discharge.Close);
        Assert.Equal(double.PositiveInfinity, def.Discharge.Link);
    }

    [Fact]
    public void ForKind_ReturnsCorrectDefinitions()
    {
        Assert.Equal(PhraseComponentKind.Intonation, PhraseComponentDefinition.ForKind(PhraseComponentKind.Intonation).Kind);
        Assert.Equal(PhraseComponentKind.Cauda, PhraseComponentDefinition.ForKind(PhraseComponentKind.Cauda).Kind);
        Assert.Equal(PhraseComponentKind.Cadential, PhraseComponentDefinition.ForKind(PhraseComponentKind.Cadential).Kind);
    }

    [Fact]
    public void Apply_GenerationThenDischarge()
    {
        var state = ObligationState.Zero;

        // Apply phrase body (generates)
        state = PhraseComponentDefinition.PhraseBody.Apply(state);
        Assert.Equal(1.0, state.Close);
        Assert.Equal(0.7, state.Link);

        // Apply weak cadence (discharges partially)
        state = PhraseComponentDefinition.WeakCadence.Apply(state);
        Assert.Equal(0.2, state.Close, precision: 2);
        Assert.Equal(0.4, state.Link, precision: 2);
    }
}
