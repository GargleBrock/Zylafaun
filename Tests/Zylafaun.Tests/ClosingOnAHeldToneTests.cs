using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Other = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.JointVoiceSearchEngine.Other;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C174 (2026-12-06): two voices do not step at one moment, one up and one down, onto
/// the pitch name a third voice is holding.
/// </summary>
public class ClosingOnAHeldToneTests
{
    private static Other Voice(int pitch, int? prev, bool attacks) =>
        new(pitch, prev, null, 0, true, 0, true, attacks);

    // His case, "Aeolian seed 1", bar 21 beat 4 into bar 22: Bass D3 and Tenor D4 held; Alto
    // B3, C4 stepping up to D4; Soprano F4, E4 stepping down to D4.
    private const int G2 = 43, D3 = 50, A3 = 57, B3 = 59, C4 = 60, D4 = 62, E4 = 64, F4 = 65, D5 = 74;

    [Fact]
    public void TheAltosStepUpIsRefused_WhereTheSopranoStepsDownOntoTheTenorsHeldNote()
    {
        var others = new List<Other> { Voice(D3, D3, false), Voice(D4, C4, false), Voice(D4, E4, true) };
        Assert.True(JointVoiceSearchEngine.ClosesOnAHeldTone(D4, C4, others));
    }

    [Fact]
    public void TheSopranosStepDownIsRefused_WhereTheAltoHasSteppedUp()
    {
        var others = new List<Other> { Voice(D3, D3, false), Voice(D4, C4, false), Voice(D4, C4, true) };
        Assert.True(JointVoiceSearchEngine.ClosesOnAHeldTone(D4, E4, others));
    }

    [Fact]
    public void AnOctaveBetweenThemIsRefusedToo()
    {
        // The held tone is the bass's D3 alone; the soprano arrives on D5, the alto on D4.
        var others = new List<Other> { Voice(D3, D3, false), Voice(D5, D5 + 2, true) };
        Assert.True(JointVoiceSearchEngine.ClosesOnAHeldTone(D4, C4, others));
    }

    [Fact]
    public void BothSteppingTheSameWayIsNotRefused()
    {
        // The case he passed, "Hypoaeolian seed 1", bar 65 beat 4: Alto B3 held over the bass's
        // G2; Tenor A3 up to B3 while the Soprano goes C4 up to D4.
        var others = new List<Other> { Voice(G2, G2, false), Voice(B3, B3, false), Voice(D4, C4, true) };
        Assert.False(JointVoiceSearchEngine.ClosesOnAHeldTone(B3, A3, others));
    }

    [Fact]
    public void WithNoVoiceHoldingTheToneItIsNotRefused()
    {
        // A close of two voices onto a unison with nothing held there.
        var others = new List<Other> { Voice(G2, G2, false), Voice(D4, E4, true) };
        Assert.False(JointVoiceSearchEngine.ClosesOnAHeldTone(D4, C4, others));
    }

    [Fact]
    public void ALeapOntoTheHeldToneIsNotRefused()
    {
        var others = new List<Other> { Voice(D3, D3, false), Voice(D4, C4, false), Voice(D4, E4, true) };
        Assert.False(JointVoiceSearchEngine.ClosesOnAHeldTone(D4, A3, others));
        Assert.False(JointVoiceSearchEngine.ClosesOnAHeldTone(D4, null, others));
        Assert.False(JointVoiceSearchEngine.ClosesOnAHeldTone(F4, E4, others));
    }

    // First amendment: the third voice strikes its note again instead of holding it.

    [Fact]
    public void AVoiceStrikingItsNoteAgainCountsAsHoldingIt()
    {
        // The tenor strikes D4 again at the moment the alto and the soprano close on it.
        var others = new List<Other> { Voice(G2, G2, false), Voice(D4, D4, true), Voice(D4, E4, true) };
        Assert.True(JointVoiceSearchEngine.ClosesOnAHeldTone(D4, C4, others));
    }

    [Fact]
    public void StrikingTheNoteAgainIsRefused_WhereTwoVoicesCloseOnItFromBothSides()
    {
        var others = new List<Other> { Voice(G2, G2, false), Voice(D4, C4, true), Voice(D5, D5 + 2, true) };
        Assert.True(JointVoiceSearchEngine.StrikesAgainWhereTwoClose(D4, D4, others));
    }

    [Fact]
    public void StrikingTheNoteAgainIsNotRefused_WhereBothArriveFromBelow_OrTheNoteIsNotARepeat()
    {
        var fromBelow = new List<Other> { Voice(G2, G2, false), Voice(D4, C4, true), Voice(D5, C4 + 12, true) };
        Assert.False(JointVoiceSearchEngine.StrikesAgainWhereTwoClose(D4, D4, fromBelow));
        var bothSides = new List<Other> { Voice(G2, G2, false), Voice(D4, C4, true), Voice(D5, D5 + 2, true) };
        Assert.False(JointVoiceSearchEngine.StrikesAgainWhereTwoClose(D4, C4, bothSides));
        Assert.False(JointVoiceSearchEngine.StrikesAgainWhereTwoClose(D4, null, bothSides));
    }
}
