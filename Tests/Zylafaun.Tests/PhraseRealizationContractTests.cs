using Xunit;
using Zylafaun.Services.Generators.GregorianChant.Modal;
using Zylafaun.Services.Generators.GregorianChant.Navigation;
using Zylafaun.Services.Generators.GregorianChant.Obligation;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-071 Stage 1 — the resolved phrase contour contract
/// (<see cref="PhraseRealizationContract"/>). Verifies the fine phrase type's
/// (entry, behavior, target) is resolved generation-side through the SAME
/// <see cref="PhrasePitchWindowResolver"/> the conformance analyzer uses (analyzer
/// parity), and that word position tags the entry/target binding. Stage 1 only
/// threads this value; nothing consumes it yet.
/// </summary>
public class PhraseRealizationContractTests
{
    [Fact]
    public void Null_phrase_type_yields_no_contract()
    {
        // No type ⇒ no constraint ⇒ the byte-identical default.
        Assert.Null(PhraseRealizationContract.For(
            null, ModalContract.Get(1), PhraseWordPosition.First));
    }

    [Fact]
    public void Deep_intonation_resolves_to_its_registry_contract_in_mode1()
    {
        var c = PhraseRealizationContract.For(
            PhraseTypeKind.DeepIntonation, ModalContract.Get(1), PhraseWordPosition.First);

        Assert.NotNull(c);
        // Behavior carried straight from the registry.
        Assert.Equal(PhraseBehavior.Ascent, c!.Behavior);
        // Custom entry window (−1..1) passes through the resolver unchanged.
        Assert.Equal(new PitchConstraint(-1, 1), c.Entry);
        // Tenor target resolves to the mode-1 reciting tone + its upper neighbour (4..5).
        Assert.Equal(new PitchConstraint(4, 5), c.Target);
    }

    [Fact]
    public void Target_window_is_mode_resolved_not_literal()
    {
        // The Tenor band is resolved per mode (analyzer parity): in plagal mode 2 the
        // reciting tone sits lower than in authentic mode 1, so the resolved target
        // window must differ — proving the resolver actually ran.
        var m1 = PhraseRealizationContract.For(
            PhraseTypeKind.DeepIntonation, ModalContract.Get(1), PhraseWordPosition.Last);
        var m2 = PhraseRealizationContract.For(
            PhraseTypeKind.DeepIntonation, ModalContract.Get(2), PhraseWordPosition.Last);

        Assert.NotEqual(m1!.Target, m2!.Target);
    }

    [Theory]
    [InlineData(PhraseWordPosition.First, true, false)]
    [InlineData(PhraseWordPosition.Last, false, true)]
    [InlineData(PhraseWordPosition.Sole, true, true)]
    [InlineData(PhraseWordPosition.Interior, false, false)]
    public void Word_position_decides_which_boundary_binds(
        PhraseWordPosition pos, bool bindsEntry, bool bindsTarget)
    {
        var c = PhraseRealizationContract.For(
            PhraseTypeKind.Intonation, ModalContract.Get(1), pos);

        Assert.Equal(bindsEntry, c!.BindsEntry);
        Assert.Equal(bindsTarget, c.BindsTarget);
    }

    [Fact]
    public void A_cadential_type_resolves_target_to_the_finalis()
    {
        var c = PhraseRealizationContract.For(
            PhraseTypeKind.DirectCadence, ModalContract.Get(1), PhraseWordPosition.Last);

        Assert.Equal(PhraseBehavior.Cadential, c!.Behavior);
        Assert.Equal(PitchConstraint.Finalis, c.Target); // 0..0, mode-independent
    }
}
