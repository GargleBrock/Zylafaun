using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.NoteRoles;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C156 eighth amendment (2026-11-26, his "our defaults must bring us to Palestrina's
/// cadential use of the tritone. And make sure it's in the annotation data on the notes of the
/// tritone in the cadence"): the cadence plan's leading-note tritone at a close inside the
/// piece, the silence it plans for the free voice below the chant, and the annotation on the
/// two notes of the tritone.
/// </summary>
public class LeadingNoteTritoneCadenceTests
{
    private static readonly ImmutableArray<int> WhiteKeys = ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);

    private static ModeContext DDorian() => new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);

    private static SonorityPolicy CalmPolicy() =>
        new(Tension: _ => 0.0, TensionWithout: (_, _) => 0.0, Limit: 8.2);

    private const long U = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    /// <summary>Two phrases of eight semibreves, each ending F E D on the mode's final: the
    /// first close is a full close inside the piece, the second the piece's last.</summary>
    private static List<VoiceEvent> Cantus() =>
        new[] { 62, 64, 65, 67, 65, 65, 64, 62, 62, 64, 65, 67, 65, 65, 64, 62 }
            .Select((p, i) => new VoiceEvent(i * U, U, p)).ToList();

    private static List<(ulong, ulong)> TwoPhrases() =>
        new() { (0UL, 8UL * (ulong)U), (8UL * (ulong)U, 16UL * (ulong)U) };

    private static FreeVoiceSlotSpec[] Slots() => new[]
    {
        new FreeVoiceSlotSpec("Free voice 1 (above)", Above: true, StackIndex: 2, new Ambitus(66, 80),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        new FreeVoiceSlotSpec("Free voice 2 (above)", Above: true, StackIndex: 1, new Ambitus(60, 76),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
        new FreeVoiceSlotSpec("Free voice 1 (below)", Above: false, StackIndex: 1, new Ambitus(43, 60),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null)),
    };

    private static IReadOnlyList<CadencePlanEntry> Plans(double share, long seed = 12345, CadenceProfile? style = null)
    {
        var cf = Cantus();
        var slots = Slots();
        var plans = CadencePlanner.Plan(cf, TwoPhrases(), slots, DDorian(), CadencePlannerOptions.PracticeDefault, seed);
        return CadencePlanner.PlanLeadingNoteTritones(plans, cf, slots, DDorian(), share, seed,
            cantusSounds: true, phraseCount: 2, style: style);
    }

    /// <summary>Ruling C202: the partner goes to the third of the close at the style's share, else to
    /// its fifth.</summary>
    [Theory]
    [InlineData(1.0, 65)]
    [InlineData(0.0, 69)]
    public void ThePartnerClosesOnTheThirdAtTheStylesShare(double share, int closing)
    {
        for (long seed = 1; seed <= 20; seed++)
            Assert.Equal(closing, Plans(1.0, seed, new CadenceProfile(TritonePartnerClosesOnTheThirdShare: share))
                .Single(p => p.Phrase == 0).Voices.Single(v => v.LeadingNoteTritonePartner).Pins[1].Pitch);
    }

    [Fact]
    public void AtShareZero_ThePlansAreTheSameObject()
    {
        var cf = Cantus();
        var slots = Slots();
        var plans = CadencePlanner.Plan(cf, TwoPhrases(), slots, DDorian(), CadencePlannerOptions.PracticeDefault, seed: 12345);
        Assert.Same(plans, CadencePlanner.PlanLeadingNoteTritones(plans, cf, slots, DDorian(), 0.0, 12345,
            cantusSounds: true, phraseCount: 2));
    }

    [Fact]
    public void TheCloseInsideThePiece_SilencesTheVoiceBelowAndPlansThePartner()
    {
        var plans = Plans(share: 1.0);
        var inside = plans.Single(p => p.Phrase == 0);

        // The cantizans is untouched: the suspension onto the leading note C sharp, then D.
        var cantizans = inside.Voices.Single(v => v.Role == CadenceRole.Cantizans);
        Assert.Equal(CadenceDevice.Suspension, cantizans.Device);
        Assert.Contains(new PlannedPitch(6, 0, 73), cantizans.Pins);

        // The voice below the chant is silent through the chant's last two notes of the
        // phrase and keeps no planned tone there.
        var below = inside.Voices.Single(v => v.Slot == 2);
        Assert.Equal(new[] { 6, 7 }, below.RestGiven);
        Assert.Empty(below.Pins);
        Assert.Empty(below.Shapes);

        // The partner: G (the fourth degree above the closing D) through the penultimate
        // given note, a tritone from the leading note C sharp over the chant's E, then the
        // third (F) or the fifth (A) of the close.
        var partner = inside.Voices.Single(v => v.LeadingNoteTritonePartner);
        Assert.Equal(1, partner.Slot);
        Assert.Equal(new PlannedPitch(6, 0, 67), partner.Pins[0]);
        Assert.True(partner.Pins[1].ClosingTone);
        Assert.Contains(partner.Pins[1].Pitch, new[] { 65, 69 });
        Assert.Contains(new PlannedShape(6, GivenNoteRhythm.SingleNote), partner.Shapes);
    }

    [Fact]
    public void ThePiecesLastClose_AndAnEvadedClose_AreLeftAsPlanned()
    {
        var cf = Cantus();
        var slots = Slots();
        var plain = CadencePlanner.Plan(cf, TwoPhrases(), slots, DDorian(), CadencePlannerOptions.PracticeDefault, seed: 12345);
        var plans = CadencePlanner.PlanLeadingNoteTritones(plain, cf, slots, DDorian(), 1.0, 12345,
            cantusSounds: true, phraseCount: 2);
        Assert.NotSame(plain, plans);
        Assert.Same(plain.Single(p => p.Phrase == 1), plans.Single(p => p.Phrase == 1));

        var evaded = CadencePlanner.PlanLeadingNoteTritones(plain, cf, slots, DDorian(), 1.0, 12345,
            cantusSounds: true, phraseCount: 2, evadedPhrases: new[] { 0 });
        Assert.Same(plain, evaded);
    }

    [Fact]
    public void WrittenOut_TheTwoNotesOfTheTritoneCarryTheAnnotation_AndTheVoiceBelowRests()
    {
        var cf = Cantus();
        var slots = Slots();
        var plans = Plans(share: 1.0);
        var request = new JointVoiceSearchRequest(
            new List<FixedVoiceSpec> { new("Cantus", cf, JudgePairwise: true) },
            slots.ToList(), TwoPhrases(), DDorian(), RuleWeights.None, Seed: 12345,
            CadencePlans: plans, SonorityProfile: new SonorityProfile());
        var success = Assert.IsType<JointVoiceSearchSuccess>(new JointVoiceSearchEngine(CalmPolicy()).Solve(request));

        var top = success.Voices.Single(v => v.Slot.Name == "Free voice 1 (above)").Events;
        var middle = success.Voices.Single(v => v.Slot.Name == "Free voice 2 (above)").Events;
        var below = success.Voices.Single(v => !v.Slot.Above).Events;

        // The leading note C sharp on the weak minim of the penultimate given note, and the
        // partner G sounding through that given note.
        var leading = top.Single(e => e.StartChronons == 6 * U + U / 2);
        Assert.Equal(73, leading.Pitch);
        var partner = middle.Single(e => e.StartChronons == 6 * U);
        Assert.Equal(67, partner.Pitch);
        Assert.Equal(U, partner.LengthChronons);
        Assert.Equal(DissonanceRole.CadentialTritone, CounterpointNoteRole.Read(leading.Role)!.Value.Dissonance);
        Assert.Equal(DissonanceRole.CadentialTritone, CounterpointNoteRole.Read(partner.Role)!.Value.Dissonance);

        // The voice below the chant sounds nothing during the chant's last two notes of the
        // phrase, so the chant's E is the lowest note under G and C sharp, and its step down
        // to D is the lowest voice's.
        Assert.DoesNotContain(below, e => e.StartChronons < 8 * U && e.StartChronons + e.LengthChronons > 6 * U);
    }

    [Fact]
    public void TheAnnotationHasItsOwnDisplayName()
        => Assert.Equal("tritone of the cadence", DissonanceRoleMap.DisplayName(DissonanceRole.CadentialTritone));

    [Fact]
    public void TheShareAsShipped()
        => Assert.Equal(ShippedShare, new CadenceProfile().LeadingNoteTritoneShare);

    /// <summary>The style's shipped share (CadenceProfile.LeadingNoteTritoneShare).</summary>
    private const double ShippedShare = 1.0;
}
