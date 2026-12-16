using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Obligation;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Tests;

/// <summary>
/// D443 ninth amendment: a new or reset chant suite starts with the ritardando and the arsis on
/// at half (Rhythmic Weight 1, Thesis Ritardando 0.5 at depth ×2, Arsis Urgency 0.5 at Top Speed
/// ×2), not with every effect at 0. Twentieth amendment (2026-12-12): the Registral Weight
/// starts at 1 too, the Registral Bias at 0. The inert <see cref="ArsisThesisControls.Neutral"/>
/// stays what a missing value reads as.
/// </summary>
public class ArsisStartingBreathTests
{
    [Fact]
    public void Factory_IsTheStartingBreath()
        => Assert.Equal(ArsisThesisControls.Starting, ChantArsisThesisDefaults.Factory);

    [Fact]
    public void StartingBreath_HasTheRitardandoAndTheArsisAtHalf()
    {
        var b = ArsisThesisControls.Starting;
        Assert.Equal(new Dial(1.0, 0.0), b.Rhythmic);
        Assert.Equal(0.5, b.ThesisRitardandoLean);
        Assert.Equal(0.5, b.ArsisUrgencyLean);
        Assert.Equal(2.0, b.RitardandoDepthValue);
        Assert.Equal(0.5, b.MelodicOpeningStrength);
        Assert.Equal(0.5, b.MelismaStrength);
        Assert.Equal(ArsisShapeSettings.Default, b.Shape);
        // The amounts the generator reads: each one's value times the weight.
        Assert.Equal(0.5, CadenceApproachSlowing.ThesisFromBreath(b));
        Assert.Equal(0.5, CadenceApproachSlowing.ArsisFromBreath(b));
    }

    [Fact]
    public void StartingBreath_HasTheRegistralWeightAtOne_AndChangesNoPitch()
    {
        // D443 twentieth amendment (2026-12-12): the Registral Weight starts at 1, the Bias at 0.
        var b = ArsisThesisControls.Starting;
        Assert.Equal(new Dial(1.0, 0.0), b.Registral);
        Assert.Equal(1.0, ArsisThesisControls.StartingRegistralWeight);
        // The lean is Bias × Weight: at the start it is nothing, so no note is reshaped ...
        Assert.True(Zylafaun.Services.Generators.GregorianChant.Modal.RegistralBreathDrive.FromDial(b.Registral).IsNeutral);
        // ... and the Bias, once moved, acts at the value it shows.
        var moved = b.With(ObligationDimension.Registral, b.Registral with { Bias = 0.4 });
        Assert.Equal(0.4, Zylafaun.Services.Generators.GregorianChant.Modal.RegistralBreathDrive.FromDial(moved.Registral).AscentBiasDelta, 12);
    }

    [Fact]
    public void StartingBreath_LeavesTheOtherDimensionsNeutral()
    {
        var b = ArsisThesisControls.Starting;
        Assert.Equal(Dial.Neutral, b.ModalCentric);
        Assert.Equal(Dial.Neutral, b.Prosodic);
        Assert.Equal(Dial.Neutral, b.Syntactic);
        Assert.Equal(Dial.Neutral, b.Textural);
        Assert.Equal(Dial.Neutral, b.Dynamic);
        Assert.Null(b.ApexPosition);
    }

    [Fact]
    public void Neutral_StaysInert()
    {
        var n = ArsisThesisControls.Neutral;
        Assert.Equal(0.0, CadenceApproachSlowing.ThesisFromBreath(n));
        Assert.Equal(0.0, CadenceApproachSlowing.ArsisFromBreath(n));
    }
}
