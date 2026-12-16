using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C146 (2026-11-19): the lowest voice comes to the piece's last sonority in
/// Palestrina's three ways — from the fifth, from the fourth (the plagal close), or by
/// step from above — at his rates for the piece's mode. These pin the values the style
/// carries, the planner's three ways and their leaps, the voice that keeps the final in
/// the plagal close, the Phrygian semitone, and that nothing changes inside the piece or
/// in a style that states no ways. D Dorian unless a test says otherwise.
/// </summary>
public class LastBassWaysTests
{
    private static readonly ImmutableArray<int> WhiteKeys = ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11);
    private static readonly ModeContext DDorian = new(Finalis: 62, PitchClasses: WhiteKeys, AllowFicta: true);
    private static readonly ModeContext EPhrygian = new(Finalis: 64, PitchClasses: WhiteKeys, AllowFicta: true);

    private static readonly long W =
        checked((long)Zylafaun.Models.ChrononTime.CHRONONS_PER_WHOLE_NOTE);

    private static FreeVoiceSlotSpec Florid(string name, bool above, int stack, int low, int high) =>
        new(name, Above: above, StackIndex: stack, new Ambitus(low, high),
            SpeciesLevel.Florid, new StyleFloridShapeChooser((string?)null));

    private static readonly FreeVoiceSlotSpec[] Slots =
    {
        Florid("Free voice 2 (above)", true, 2, 66, 80),
        Florid("Free voice 1 (above)", true, 1, 57, 72),
        Florid("Free voice 1 (below)", false, 1, 43, 60),
    };

    /// <summary>A chant of semibreves closing <paramref name="penult"/> to
    /// <paramref name="final"/>, in one phrase, or two where <paramref name="twoPhrases"/>
    /// (each closing the same way).</summary>
    private static IReadOnlyList<CadencePlanEntry> Plan(
        LastBassWays? ways, long seed = 1, ModeContext? mode = null, int final = 62, int penult = 64,
        bool cantusSounds = false, bool twoPhrases = false, double? thirdShare = null,
        FreeVoiceSlotSpec[]? slots = null)
    {
        var notes = new[] { final, final, penult, final };
        var cf = new List<VoiceEvent>();
        var phrases = new List<(ulong, ulong)>();
        int phraseCount = twoPhrases ? 2 : 1;
        for (int p = 0; p < phraseCount; p++)
        {
            long start = p * 4 * W;
            for (int i = 0; i < 4; i++) cf.Add(new VoiceEvent(start + i * W, W, notes[i]));
            phrases.Add(((ulong)start, (ulong)(start + 4 * W)));
        }
        return CadencePlanner.Plan(cf, phrases, slots ?? Slots, mode ?? DDorian, CadencePlannerOptions.PracticeDefault,
            seed, cantusSounds: cantusSounds, lastSonorityMajorThirdShare: thirdShare, lastBassWays: ways);
    }

    private static CadenceVoicePlan Voice(CadencePlanEntry entry, int slot) => entry.Voices.Single(v => v.Slot == slot);

    /// <summary>The lowest voice's planned approach tone (its pin before the closing tone).</summary>
    private static int BassApproach(CadencePlanEntry entry) => Voice(entry, 2).Pins.Single(p => !p.ClosingTone).Pitch;

    private static LastBassWays FromTheFifth(bool falls) => new(1, 0, 0, falls ? 1 : 0, 0.5, 1, 1, 1);
    private static LastBassWays FromTheFourth(bool risesAFifth) => new(0, 1, 0, 0.5, risesAFifth ? 1 : 0, 1, 1, 1);
    private static readonly LastBassWays ByStep = new(0, 0, 1, 0.5, 0.5, 1, 1, 1);

    // ── The values the style carries ─────────────────────────────────────────

    [Fact]
    public void LateRenaissancePolyphony_CarriesHisWaysByMode()
    {
        var cadence = StyleSettingsPresets.For(StyleSettingsPresets.LateRenaissancePolyphony)!.CadenceProfile!;
        var dorian = cadence.LastBassWaysFor("Dorian");
        Assert.Equal(54 / 136.0, dorian.FromTheFifth);
        Assert.Equal(35 / 136.0, dorian.FromTheFourth);
        Assert.Equal(39 / 136.0, dorian.ByStepFromAbove);
        Assert.Equal(41 / 54.0, dorian.FifthFalls);
        Assert.Equal(27 / 35.0, dorian.FourthRisesAFifth);
        Assert.Equal(0.0, cadence.LastBassWaysFor("Phrygian").FromTheFifth);   // he never closes a Phrygian movement from the fifth
        Assert.Equal(24 / 35.0, cadence.LastBassWaysFor("Phrygian").FromTheFourth);
        Assert.Same(PalestrinaLastBassWays.Mixolydian, cadence.LastBassWaysFor("Mixolydian"));
        Assert.Same(PalestrinaLastBassWays.Lydian, cadence.LastBassWaysFor("Lydian"));
        Assert.Same(PalestrinaLastBassWays.AllModes, cadence.LastBassWaysFor(null));
    }

    [Fact]
    public void AStyleMaySetAModesWays()
    {
        var own = new LastBassWays(0, 0, 1, 0, 0, 1, 1, 1);
        var cadence = PalestrinaCorpusProfiles.Cadence with { LastBassWaysDorian = own };
        Assert.Same(own, cadence.LastBassWaysFor("Dorian"));
    }

    // ── The planner's three ways ─────────────────────────────────────────────

    [Fact]
    public void WithNoWaysHandedIn_TheLowestVoiceComesFromTheFifth_AsBefore()
    {
        var entry = Plan(null).Single();
        Assert.Equal(57, BassApproach(entry));   // A3 falling a fifth to D3
        Assert.Equal(CadenceRole.Basizans, Voice(entry, 2).Role);
        Assert.Equal(CadenceRole.Cantizans, Voice(entry, 0).Role);
    }

    [Fact]
    public void FromTheFifth_FallingAFifthOrRisingAFourth()
    {
        Assert.Equal(57, BassApproach(Plan(FromTheFifth(falls: true)).Single()));    // A3
        Assert.Equal(45, BassApproach(Plan(FromTheFifth(falls: false)).Single()));   // A2
    }

    [Fact]
    public void FromTheFourth_RisingAFifthOrFallingAFourth()
    {
        var rises = Plan(FromTheFourth(risesAFifth: true)).Single();
        Assert.Equal(43, BassApproach(rises));                                           // G2 up to D3
        Assert.Equal(CadenceRole.Basizans, Voice(rises, 2).Role);
        Assert.Equal(55, BassApproach(Plan(FromTheFourth(risesAFifth: false)).Single())); // G3 down to D3
    }

    [Fact]
    public void InThePlagalClose_NoVoiceRisesOntoTheFinal_TheTopVoiceKeepsIt()
    {
        var entry = Plan(FromTheFourth(risesAFifth: true)).Single();
        Assert.DoesNotContain(entry.Voices, v => v.Role == CadenceRole.Cantizans);
        var top = Voice(entry, 0);
        Assert.Equal(CadenceDevice.None, top.Device);
        Assert.Equal(74, top.Pins.Single().Pitch);                                        // closes on D5; how it comes there is the search's
        Assert.True(top.Pins.Single().ClosingTone);
    }

    [Fact]
    public void ByStepFromAbove_TheTopVoiceRisesOntoTheFinalWithItsSuspension()
    {
        var entry = Plan(ByStep).Single();
        Assert.Equal(52, BassApproach(entry));                                            // E3 down to D3
        Assert.Equal(CadenceRole.StepClose, Voice(entry, 2).Role);
        var top = Voice(entry, 0);
        Assert.Equal(CadenceRole.Cantizans, top.Role);
        Assert.Equal(CadenceDevice.Suspension, top.Device);                               // D5 held over E: the seventh
        Assert.Contains(top.Pins, p => p.Pitch == 73 && !p.ClosingTone);                  // resolving to C sharp 5
    }

    [Fact]
    public void InPhrygian_TheStepFromAboveIsTheSemitone_AndTheTopVoiceRisesByTheWholeTone()
    {
        // The chant closes D to E (not the Phrygian semitone), so before C146 the top voice
        // would have taken the raised D sharp; over the lowest voice's F it takes D.
        var entry = Plan(ByStep, mode: EPhrygian, final: 64, penult: 62).Single();
        Assert.Equal(53, BassApproach(entry));                                            // F3 down to E3
        var top = Voice(entry, 0);
        Assert.Equal(CadenceRole.Cantizans, top.Role);
        Assert.DoesNotContain(top.Pins, p => p.Pitch == 75);                              // no D sharp 5
        Assert.Contains(top.Pins, p => p.Pitch == 74 && !p.ClosingTone);                  // D5 to E5
    }

    [Fact]
    public void TheWaysAreDrawn_AtTheRatesHandedIn()
    {
        int fifth = 0, fourth = 0, step = 0, n = 600;
        for (long seed = 1; seed <= n; seed++)
        {
            int from = BassApproach(Plan(PalestrinaLastBassWays.Dorian, seed).Single()) % 12;
            if (from == 9) fifth++; else if (from == 7) fourth++; else if (from == 4) step++;
        }
        Assert.Equal(n, fifth + fourth + step);
        Assert.InRange(fifth / (double)n, 54 / 128.0 - 0.06, 54 / 128.0 + 0.06);
        Assert.InRange(fourth / (double)n, 35 / 128.0 - 0.06, 35 / 128.0 + 0.06);
        Assert.InRange(step / (double)n, 39 / 128.0 - 0.06, 39 / 128.0 + 0.06);
    }

    [Fact]
    public void InsideThePiece_TheLowestVoiceStillComesFromTheFifth()
    {
        var plans = Plan(FromTheFourth(risesAFifth: true), twoPhrases: true);
        Assert.Equal(57, BassApproach(plans.Single(e => e.Phrase == 0)));
        Assert.Equal(43, BassApproach(plans.Single(e => e.Phrase == 1)));
    }

    // ── The major third, read by the way the lowest voice came ───────────────

    private static int InnerClose(CadencePlanEntry entry) => Voice(entry, 1).Pins.Single(p => p.ClosingTone).Pitch;

    [Fact]
    public void EveryPlagalClose_HoldsTheMajorThird_ReachedDownTheSemitoneFromTheFourth()
    {
        // The mode's share says never; his share for the closes from the fourth says always.
        for (long seed = 1; seed <= 20; seed++)
        {
            var entry = Plan(FromTheFourth(risesAFifth: true) with { ThirdFromTheFourth = 1 }, seed, thirdShare: 0.0).Single();
            var inner = Voice(entry, 1);
            Assert.Equal(66, InnerClose(entry));                                          // F sharp 4
            Assert.Contains(inner.Pins, p => p.Pitch == 67 && !p.ClosingTone);           // from G4, the bass's own tone
        }
    }

    [Fact]
    public void AStepClose_TakesTheThirdAtItsOwnShare()
    {
        for (long seed = 1; seed <= 20; seed++)
        {
            var entry = Plan(ByStep with { ThirdByStep = 0 }, seed, thirdShare: 1.0).Single();
            Assert.NotEqual(66, InnerClose(entry));
            Assert.DoesNotContain(Voice(entry, 1).Pins, p => !p.ClosingTone);           // no approach planned
        }
    }

    [Fact]
    public void TheMajorThirdOfAStepClose_IsDrawnAtHisShare()
    {
        int withThird = 0, n = 400;
        for (long seed = 1; seed <= n; seed++)
            if (InnerClose(Plan(ByStep with { ThirdByStep = 12 / 39.0 }, seed, thirdShare: 0.74).Single()) == 66) withThird++;
        Assert.InRange(withThird / (double)n, 12 / 39.0 - 0.07, 12 / 39.0 + 0.07);
    }

    [Fact]
    public void AnApproachFromBelow_LiesInsideTheLowestVoicesRange()
    {
        // The lowest voice sings from E3 to B flat 3 and closes on D3 under its range: no room
        // under the close, so the plagal close falls a fourth from G3 instead of rising
        // a fifth from G2, and the close from the fifth falls from A3.
        var slots = new[] { Slots[0], Slots[1], Florid("Free voice 1 (below)", false, 1, 52, 58) };
        Assert.Equal(55, BassApproach(Plan(FromTheFourth(risesAFifth: true), slots: slots).Single()));
        Assert.Equal(57, BassApproach(Plan(FromTheFifth(falls: false), slots: slots).Single()));
        // From B flat 2 up, the close D3 lies inside the range: G2 is reached, as he reaches it.
        var lower = new[] { Slots[0], Slots[1], Florid("Free voice 1 (below)", false, 1, 46, 60) };
        Assert.Equal(43, BassApproach(Plan(FromTheFourth(risesAFifth: true), slots: lower).Single()));
    }

    [Fact]
    public void WithTheChantSounding_ThePlagalCloseIsTaken_OnlyWhereTheFinalAgreesWithTheChant()
    {
        // The chant comes E to D: D above the lowest voice's G would sound a seventh
        // against the chant's E, so the close comes from the fifth, as before.
        var underStep = Plan(FromTheFourth(risesAFifth: true), cantusSounds: true).Single();
        Assert.Equal(57, BassApproach(underStep));
        Assert.Equal(CadenceRole.Cantizans, Voice(underStep, 0).Role);
        // The chant holds D: the plagal close stands, the top voice closing on D5.
        var underFinal = Plan(FromTheFourth(risesAFifth: true), penult: 62, cantusSounds: true).Single();
        Assert.Equal(43, BassApproach(underFinal));
        Assert.Equal(74, Voice(underFinal, 0).Pins.Single().Pitch);
    }

    [Fact]
    public void WithTheChantSounding_AWayOnTheChantsOwnTone_IsNotTaken()
    {
        // The chant comes E to D; the lowest voice from E would sound octaves with it into
        // the close, so the way gives place and the fifth stands, as before.
        Assert.Equal(57, BassApproach(Plan(ByStep, cantusSounds: true).Single()));
    }

    // ── C146 first amendment: the fallbacks of the last close ────────────────

    private static PlannedPitch InnerApproach(CadencePlanEntry entry) => Voice(entry, 1).Pins.Single(p => !p.ClosingTone);

    [Fact]
    public void TheStyleCarriesHowHisVoicesReachTheLastThird_ByWay()
    {
        var phrygian = PalestrinaLastBassWays.Phrygian;
        Assert.Null(phrygian.ThirdAfterTheFifth);                                         // he never comes from the fifth there
        Assert.Equal(23 / 24.0, phrygian.ThirdAfterTheFourth!.FromTheFourth, 9);         // A to G sharp
        Assert.Equal(1 / 24.0, phrygian.ThirdAfterTheFourth.Itself, 9);
        var dorian = PalestrinaLastBassWays.Dorian;
        Assert.Equal(35 / 46.0, dorian.ThirdAfterTheFifth!.FromTheSecond, 9);            // E to F sharp over A to D
        Assert.Equal(9 / 12.0, dorian.ThirdAfterAStep!.FromTheFifth, 9);                 // A to F sharp over E to D
        Assert.Same(dorian.ThirdAfterTheFourth, dorian.ThirdApproachFor(5));
    }

    [Fact]
    public void AfterTheWayDrawn_TheThirdsApproachIsHis_AndTheOthersFollowAsFallbacks()
    {
        // From the fifth with the third always, his voices only from the second: E4 to F sharp 4.
        var only = FromTheFifth(falls: true) with { ThirdAfterTheFifth = new(1, 0, 0, 0) };
        var approach = InnerApproach(Plan(only, thirdShare: 0.74).Single());
        Assert.Equal(64, approach.Pitch);
        Assert.NotNull(approach.Fallbacks);
        Assert.Empty(approach.Fallbacks!);                                                // spent at once: the place is then left free
        // Three of his approaches: the first drawn, the other two after it, the commoner first.
        var three = FromTheFifth(falls: true) with { ThirdAfterTheFifth = new(0.6, 0, 0.3, 0.1) };
        int fromTheSecond = 0, n = 600;
        for (long seed = 1; seed <= n; seed++)
        {
            var entry = Plan(three, seed, thirdShare: 0.74).Single();
            var a = InnerApproach(entry);
            Assert.Equal(66, InnerClose(entry));
            var expected = a.Pitch switch
            {
                64 => new[] { 69, 66 },
                69 => new[] { 64, 66 },
                66 => new[] { 64, 69 },
                _ => throw new Xunit.Sdk.XunitException($"approach {a.Pitch}"),
            };
            Assert.Equal(expected, a.Fallbacks);
            if (a.Pitch == 64) fromTheSecond++;
        }
        Assert.InRange(fromTheSecond / (double)n, 0.6 - 0.07, 0.6 + 0.07);
    }

    [Fact]
    public void AnApproachHeDoesNotUseAfterTheWay_IsNeverPlannedNorTried()
    {
        // After a step his Dorian voices come from the fourth or the fifth, never the second.
        var step = ByStep with { ThirdByStep = 1, ThirdAfterAStep = PalestrinaLastBassWays.Dorian.ThirdAfterAStep };
        for (long seed = 1; seed <= 40; seed++)
        {
            var a = InnerApproach(Plan(step, seed, thirdShare: 0.74).Single());
            Assert.Contains(a.Pitch, new[] { 67, 69 });
            Assert.DoesNotContain(64, a.Fallbacks!);
            Assert.DoesNotContain(66, a.Fallbacks!);
        }
    }

    [Fact]
    public void TheComposersSecondWriting_NamesTheWay_AndKeepsTheThird()
    {
        // His Dorian rates, the third never in a step close; written again by step, third kept.
        var again = PalestrinaLastBassWays.Dorian with { ThirdByStep = 0, WayOrder = new[] { 2 }, ThirdKept = true };
        for (long seed = 1; seed <= 20; seed++)
        {
            var entry = Plan(again, seed, thirdShare: 0.74).Single();
            Assert.Equal(52, BassApproach(entry));                                        // E3 down to D3
            Assert.Equal(66, InnerClose(entry));                                          // F sharp 4 kept
            Assert.Equal((2, true), CadencePlanner.LastCloseAsked(new[] { entry }, 0));
        }
    }

    [Fact]
    public void WhatTheLastClosesPlanAsks_IsReadBack()
    {
        Assert.Equal((1, true), CadencePlanner.LastCloseAsked(Plan(FromTheFourth(risesAFifth: true), thirdShare: 0.74), 0));
        Assert.Equal((0, false), CadencePlanner.LastCloseAsked(Plan(FromTheFifth(falls: true) with { ThirdFromTheFifth = 0 }, thirdShare: 0.5), 0));
        Assert.Null(CadencePlanner.LastCloseAsked(Plan(ByStep), 3));
    }

    [Fact]
    public void TheWaysLeftToTry_HisCommonestFirst_NeverAWayHeDoesNotTake()
    {
        Assert.Equal(new[] { 2, 1 }, Zylafaun.Services.Composing.MultiVoiceComposer.NextLastBassWays(PalestrinaLastBassWays.Dorian, new[] { 0 }));
        Assert.Equal(new[] { 2 }, Zylafaun.Services.Composing.MultiVoiceComposer.NextLastBassWays(PalestrinaLastBassWays.Phrygian, new[] { 1 }));
        Assert.Empty(Zylafaun.Services.Composing.MultiVoiceComposer.NextLastBassWays(PalestrinaLastBassWays.Phrygian, new[] { 1, 2 }));
    }
}
