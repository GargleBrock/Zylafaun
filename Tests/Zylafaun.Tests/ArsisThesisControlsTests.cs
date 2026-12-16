using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Tests;

/// <summary>
/// Unit tests for the arsis/thesis dimensional-dial domain types
/// (ArsisThesis_DimensionalDials.md §4, §9, §11, §12): <see cref="Dial"/> (now
/// <c>{ Weight, Bias, Phase }</c>), <see cref="ArsisThesisControls"/> (with the
/// breath-layer <c>ApexPosition</c>), the sparse <see cref="ArsisThesisOverrides"/> bag,
/// and the root→phrase cascade. Pure value types.
/// </summary>
public class ArsisThesisControlsTests
{
    [Fact]
    public void Dial_Neutral_IsZeroOnAllControls()
    {
        var d = Dial.Neutral;
        Assert.Equal(0.0, d.Weight);
        Assert.Equal(0.0, d.Bias);
        Assert.Equal(0.0, d.Phase);
        Assert.False(d.IsArsisLeaning);
        Assert.False(d.IsThesisLeaning);
        Assert.False(d.IsPhaseOffset);
    }

    [Fact]
    public void Dial_Phase_DefaultsToZeroAndFlagsOffset()
    {
        // The two-arg form (no phase) is the aligned default — keeps every prior call site valid.
        Assert.Equal(0.0, new Dial(0.5, 0.3).Phase);
        Assert.False(new Dial(0.5, 0.3).IsPhaseOffset);
        Assert.True(new Dial(0.5, 0.3, Phase: -0.4).IsPhaseOffset);
        Assert.Equal(-0.4, new Dial(0.5, 0.3, -0.4).Phase);
    }

    [Fact]
    public void Dial_Clamped_ClampsEachControlToRange()
    {
        var high = new Dial(Weight: 2.0, Bias: 3.0, Phase: 5.0).Clamped();
        Assert.Equal(1.0, high.Weight);
        Assert.Equal(1.0, high.Bias);
        Assert.Equal(1.0, high.Phase);

        var low = new Dial(0.0, -4.0, -9.0).Clamped();
        Assert.Equal(-1.0, low.Bias);
        Assert.Equal(-1.0, low.Phase);
    }

    [Fact]
    public void Dial_BiasSign_DistinguishesArsisFromThesis()
    {
        Assert.True(new Dial(0.5, 0.4).IsArsisLeaning);
        Assert.True(new Dial(0.5, -0.4).IsThesisLeaning);
    }

    [Fact]
    public void Dial_ValueEquality_Holds()
    {
        Assert.Equal(new Dial(0.5, -0.1), new Dial(0.5, -0.1));
        Assert.NotEqual(new Dial(0.5, -0.1), new Dial(0.5, 0.1));
    }

    [Fact]
    public void Controls_Indexer_ReturnsPerDimensionDial()
    {
        var controls = ArsisThesisControls.Neutral
            .With(ObligationDimension.Dynamic, new Dial(0.5, 0.3));

        Assert.Equal(new Dial(0.5, 0.3), controls[ObligationDimension.Dynamic]);
        Assert.Equal(Dial.Neutral, controls[ObligationDimension.Rhythmic]);
    }

    [Fact]
    public void Controls_With_ReplacesOnlyTheNamedDimension()
    {
        var dial = new Dial(0.7, -0.5);
        var controls = ArsisThesisControls.Neutral.With(ObligationDimension.ModalCentric, dial);

        Assert.Equal(dial, controls.ModalCentric);
        Assert.Equal(Dial.Neutral, controls.Rhythmic);
        Assert.Equal(Dial.Neutral, controls.Syntactic);
        Assert.Equal(Dial.Neutral, controls.Dynamic);
    }

    [Fact]
    public void Overrides_Empty_IsEmptyAndResolvesToNoOp()
    {
        var overrides = new ArsisThesisOverrides();
        Assert.True(overrides.IsEmpty);

        var suite = ArsisThesisControls.Neutral
            .With(ObligationDimension.Dynamic, new Dial(0.5, 0.2));

        // Resolving an empty (or null) bag returns the SAME values (inherit-everything).
        Assert.Equal(suite, suite.Resolve(overrides));
        Assert.Equal(suite, suite.Resolve(null));
    }

    [Fact]
    public void Overrides_NonEmpty_ReplacesNamedDimensionOnly()
    {
        var suite = ArsisThesisControls.Neutral
            .With(ObligationDimension.Dynamic, new Dial(0.5, 0.0))
            .With(ObligationDimension.Syntactic, new Dial(0.4, 0.0));

        var overrides = new ArsisThesisOverrides { Dynamic = new Dial(0.9, 0.6) };
        Assert.False(overrides.IsEmpty);

        var resolved = suite.Resolve(overrides);
        Assert.Equal(new Dial(0.9, 0.6), resolved.Dynamic);   // replaced
        Assert.Equal(new Dial(0.4, 0.0), resolved.Syntactic); // untouched
    }

    [Fact]
    public void Cascade_NearestAncestorWins()
    {
        // Suite sets Dynamic bias +0.2; unit overrides it to +0.5; phrase leaves it null.
        var suite = ArsisThesisControls.Neutral
            .With(ObligationDimension.Dynamic, new Dial(0.5, 0.2));
        var unit = new ArsisThesisOverrides { Dynamic = new Dial(0.5, 0.5) };

        var resolved = ArsisThesisControls.Cascade(suite, unit, phrase: null);
        Assert.Equal(0.5, resolved.Dynamic.Bias); // unit wins over suite; phrase inherits unit

        // Now the phrase overrides too — the phrase (nearest) wins.
        var phrase = new ArsisThesisOverrides { Dynamic = new Dial(0.5, -0.3) };
        var resolved2 = ArsisThesisControls.Cascade(suite, unit, phrase);
        Assert.Equal(-0.3, resolved2.Dynamic.Bias);
    }

    [Fact]
    public void Cascade_UnsetDimension_FallsThroughToSuite()
    {
        var suite = ArsisThesisControls.Neutral
            .With(ObligationDimension.Syntactic, new Dial(0.6, 0.1));
        var unit = new ArsisThesisOverrides { Dynamic = new Dial(0.5, 0.5) }; // doesn't touch Syntactic

        var resolved = ArsisThesisControls.Cascade(suite, unit, phrase: null);
        Assert.Equal(new Dial(0.6, 0.1), resolved.Syntactic); // inherited from suite
        Assert.Equal(new Dial(0.5, 0.5), resolved.Dynamic);   // from unit
    }

    [Fact]
    public void Apex_DefaultsToNull_MeaningAuto()
    {
        Assert.Null(ArsisThesisControls.Neutral.ApexPosition);
    }

    [Fact]
    public void Apex_OverrideBag_IsNotEmpty_AndReplaces()
    {
        // A bag that sets ONLY the apex is a real override (must not be short-circuited).
        var overrides = new ArsisThesisOverrides { ApexPosition = 0.7 };
        Assert.False(overrides.IsEmpty);

        var resolved = ArsisThesisControls.Neutral.Resolve(overrides);
        Assert.Equal(0.7, resolved.ApexPosition);
    }

    [Fact]
    public void Apex_Cascade_NearestAncestorWins_NullInherits()
    {
        var suite = ArsisThesisControls.Neutral with { ApexPosition = 0.4 };

        // Unit leaves apex null → inherits the suite's 0.4.
        var unitNoApex = new ArsisThesisOverrides { Dynamic = new Dial(0.5, 0.0) };
        Assert.Equal(0.4, ArsisThesisControls.Cascade(suite, unitNoApex, phrase: null).ApexPosition);

        // Phrase sets apex → wins over suite/unit.
        var phraseApex = new ArsisThesisOverrides { ApexPosition = 0.9 };
        Assert.Equal(0.9, ArsisThesisControls.Cascade(suite, unitNoApex, phraseApex).ApexPosition);
    }

    [Fact]
    public void Apex_Clamped_ConstrainsToUnitInterval_KeepsNull()
    {
        Assert.Equal(1.0, (ArsisThesisControls.Neutral with { ApexPosition = 2.5 }).Clamped().ApexPosition);
        Assert.Equal(0.0, (ArsisThesisControls.Neutral with { ApexPosition = -1.0 }).Clamped().ApexPosition);
        Assert.Null(ArsisThesisControls.Neutral.Clamped().ApexPosition);
    }

    [Fact]
    public void With_PreservesApexPosition()
    {
        // The per-dimension With() must not drop the breath-layer apex.
        var controls = (ArsisThesisControls.Neutral with { ApexPosition = 0.6 })
            .With(ObligationDimension.Registral, new Dial(0.5, 0.2, 0.3));
        Assert.Equal(0.6, controls.ApexPosition);
        Assert.Equal(new Dial(0.5, 0.2, 0.3), controls.Registral);
    }
}
