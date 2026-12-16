using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Rulings C142 to C145 (2026-11-19): the Late Renaissance polyphony style tuned to Palestrina's
/// figures, mode by mode. These pin the rules of the piece's last sonority (C143), the
/// values the style carries, and that a style with no profile keeps none of them.
/// D Dorian throughout unless a test says otherwise (final D4 = 62, ficta allowed).
/// </summary>
public class PieceEndingRulesTests
{
    private static readonly ModeContext DDorian =
        new(Finalis: 62, PitchClasses: ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), AllowFicta: true);

    /// <summary>A voice above the bottom at its closing attack in the piece's last
    /// phrase, which closes on D4, after <paramref name="previous"/>.</summary>
    private static LineNoteFacts PieceClose(int? previous) => new(
        Mode: DDorian,
        Florid: true,
        PreviousPitch: previous,
        ContiguousWithPrevious: previous is not null,
        PreviousValueClass: MelodicValueClass.Minim,
        PreviousOnMinimGrid: true,
        AtPhraseLastOrPenultimate: true,
        IsClosingAttack: true,
        IsBottomVoice: false,
        InLastPhrase: true,
        PhraseFinalPitch: 62,
        PhraseHasActivePlan: true,
        ChromaticPairLows: LineRefusalRules.ChromaticPairLowsOf(DDorian, new int?[] { 62 }));

    [Fact]
    public void AVoiceClosesThePieceOnTheFinalItsFifthOrItsMajorThird_AndOnNoOtherTone()
    {
        Assert.False(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 62));   // the final
        Assert.False(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 74));   // the final, an octave above
        Assert.False(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 69));   // the fifth
        Assert.False(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 66));   // the major third
        Assert.True(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 65));    // the minor third, F4 over D
        Assert.True(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 77));    // the minor third, any octave
        Assert.True(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 71));    // the sixth
        Assert.True(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 67));    // the fourth
        Assert.True(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64), 64));    // the second
    }

    [Fact]
    public void OtherTonesAreRefused_OnlyAtTheClosingAttackOfTheLastPhrase()
    {
        Assert.False(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64) with { InLastPhrase = false }, 65));
        Assert.False(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64) with { IsClosingAttack = false }, 65));
        Assert.False(LineRefusalRules.RefusesPieceEndOtherTone(PieceClose(64) with { PhraseFinalPitch = null }, 65));
    }

    [Fact]
    public void TheMajorThirdOfThePiecesClose_IsToldInAVoiceAboveTheBottom()
    {
        // The tone the style admits outside the mode, so a voice refused the minor third has a close.
        Assert.True(LineRefusalRules.IsPieceEndMajorThird(PieceClose(64), 66));    // F sharp 4 over D
        Assert.True(LineRefusalRules.IsPieceEndMajorThird(PieceClose(64), 78));    // F sharp 5
        Assert.False(LineRefusalRules.IsPieceEndMajorThird(PieceClose(64), 65));   // the minor third
        Assert.False(LineRefusalRules.IsPieceEndMajorThird(PieceClose(64) with { IsBottomVoice = true }, 66));
        Assert.False(LineRefusalRules.IsPieceEndMajorThird(PieceClose(64) with { InLastPhrase = false }, 66));
        Assert.False(LineRefusalRules.IsPieceEndMajorThird(PieceClose(64) with { IsClosingAttack = false }, 66));
    }

    [Fact]
    public void TheMajorThirdOfTheLastSonority_IsReachedAsPalestrinaReachesIt()
    {
        // From the second, the fourth and the fifth above the closing tone, or held.
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(64), 66));  // E to F sharp
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(67), 66));  // G to F sharp
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(69), 66));  // A to F sharp
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(66), 66));  // F sharp held
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(null), 66)); // no earlier note
        // Never from the mode's own minor third (a chromatic step), the final, the sixth or the seventh.
        Assert.True(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(65), 66));   // F to F sharp
        Assert.True(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(62), 66));   // D to F sharp
        Assert.True(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(71), 66));   // B to F sharp
        Assert.True(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(70), 66));   // B flat to F sharp
        Assert.True(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(72), 66));   // C to F sharp
    }

    [Fact]
    public void TheApproachRule_ReadsOnlyTheMajorThird_AtThePiecesClose()
    {
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(65), 69));  // the fifth, from anywhere
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(65) with { InLastPhrase = false }, 66));
        Assert.False(LineRefusalRules.RefusesPieceEndMajorThirdApproach(PieceClose(65) with { IsClosingAttack = false }, 66));
    }

    [Fact]
    public void TheRulesOfTheLastSonority_AreTheStyles_NotAmongTheLineRefusalsOfEveryPiece()
    {
        // A caller holding a finished score in a style with no profile is not told of them.
        Assert.DoesNotContain(LineRefusalRules.PieceEndOtherTone, LineRefusalRules.Refusals(PieceClose(64), 65));
        Assert.DoesNotContain(LineRefusalRules.PieceEndMajorThirdApproach, LineRefusalRules.Refusals(PieceClose(65), 66));
    }

    // ── The values the style carries ─────────────────────────────────────────

    [Fact]
    public void LateRenaissancePolyphony_CarriesTheEndingsTheBassAndTheTwoForms()
    {
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!;
        Assert.Equal(1.0, preset.CadenceProfile!.LastPointOnFinalRate);
        Assert.Equal(0.74, preset.CadenceProfile.LastSonorityMajorThirdShare("Dorian"));
        Assert.Equal(1.00, preset.CadenceProfile.LastSonorityMajorThirdShare("Phrygian"));
        Assert.Equal(0.75, preset.CadenceProfile.LastSonorityMajorThirdShare("Lydian"));
        Assert.Equal(0.80, preset.CadenceProfile.LastSonorityMajorThirdShare("Mixolydian"));
        Assert.Equal(0.82, preset.CadenceProfile.LastSonorityMajorThirdShare("Aeolian"));
        Assert.Equal(0.85, preset.CadenceProfile.LastSonorityMajorThirdShare("Ionian"));
        Assert.Equal(0.80, preset.CadenceProfile.LastSonorityMajorThirdShare(null));
        Assert.True(preset.SonorityProfile!.LastSonorityOtherTonesRefused);
        Assert.Equal(300.0, preset.SonorityProfile.LastSonorityUnplannedMajorThirdPrice);
        Assert.Equal(100.0, preset.SonorityProfile.ThirdInLowestVoicePrice);
        Assert.Equal(25.0, preset.SonorityProfile.TwoFormDegreePricePerBit);
    }

    [Fact]
    public void TheFlatFormsShare_IsToldByWhereItStandsAboveTheFinal()
    {
        var sonority = PalestrinaCorpusProfiles.Sonority;
        Assert.Equal(0.25, sonority.TwoFormFlatShare(8));    // Dorian: B flat over D
        Assert.Equal(0.067, sonority.TwoFormFlatShare(3));   // Mixolydian: B flat over G
        Assert.Equal(0.885, sonority.TwoFormFlatShare(5));   // Lydian: B flat over F
        Assert.Equal(0.022, sonority.TwoFormFlatShare(6));   // Phrygian: B flat over E
        Assert.True(double.IsNaN(sonority.TwoFormFlatShare(1)));   // Aeolian: not measured, no price
    }

    [Fact]
    public void AStyleWithNoCorpusProfile_CarriesNoneOfThem()
    {
        var preset = StyleSettingsPresets.For(StyleSettingsPresets.Josquin)!;
        Assert.Null(preset.CadenceProfile);
        Assert.Null(preset.SonorityProfile);
    }

    // ── The planner: the major third of the last sonority ────────────────────

    private static readonly long W =
        checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static FreeVoiceSlotSpec Florid(string name, bool above, int stack, int low, int high) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    /// <summary>One phrase of four semibreves closing E to D, the chant silent (the
    /// free-fabric texture): a top voice, an inner voice and a bottom voice. The inner
    /// voice is the completing voice of the close.</summary>
    private static IReadOnlyList<CadencePlanEntry> PlanTheClose(long seed, double? majorThirdShare)
    {
        var cf = new List<VoiceEvent> { new(0L, W, 62), new(W, W, 62), new(2 * W, W, 64), new(3 * W, W, 62) };
        var phrases = new List<(ulong, ulong)> { (0UL, 4UL * (ulong)W) };
        var slots = new[]
        {
            Florid("Free voice 2 (above)", true, 2, 66, 80),
            Florid("Free voice 1 (above)", true, 1, 57, 72),
            Florid("Free voice 1 (below)", false, 1, 43, 60),
        };
        return CadencePlanner.Plan(cf, phrases, slots, DDorian, CadencePlannerOptions.PracticeDefault,
            seed, cantusSounds: false, lastSonorityMajorThirdShare: majorThirdShare);
    }

    private static int ClosingToneOfTheInnerVoice(IReadOnlyList<CadencePlanEntry> plans) =>
        plans.Single().Voices.Single(v => v.Slot == 1).Pins.Single(p => p.ClosingTone).Pitch;

    [Fact]
    public void WhereEveryLastSonorityHoldsAMajorThird_TheCompletingVoiceTakesItRaised()
    {
        for (long seed = 1; seed <= 20; seed++)
            Assert.Equal(66, ClosingToneOfTheInnerVoice(PlanTheClose(seed, 1.0)));   // F sharp 4
    }

    [Fact]
    public void WhereNoLastSonorityHoldsOne_TheCompletingVoiceTakesTheFinalOrTheFifth()
    {
        for (long seed = 1; seed <= 20; seed++)
            Assert.Contains(((ClosingToneOfTheInnerVoice(PlanTheClose(seed, 0.0)) % 12) + 12) % 12, new[] { 2, 9 });
    }

    [Fact]
    public void TheMajorThirdIsDrawn_AtTheShareHandedIn()
    {
        int withThird = 0;
        for (long seed = 1; seed <= 400; seed++)
            if (ClosingToneOfTheInnerVoice(PlanTheClose(seed, 0.74)) == 66) withThird++;
        Assert.InRange(withThird / 400.0, 0.66, 0.82);
    }

    [Fact]
    public void WithNoShareHandedIn_NoVoiceIsPlannedOnARaisedThird()
    {
        // A style that states no share: the completing voice draws the final, the fifth
        // or the mode's own third (F), as before the ruling.
        for (long seed = 1; seed <= 40; seed++)
            Assert.NotEqual(66, ClosingToneOfTheInnerVoice(PlanTheClose(seed, null)));
    }
}
