using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Other = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.JointVoiceSearchEngine.Other;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C127 (2026-11-11): the resolution as heard — a dissonant tone may not leave by step
/// while another voice arrives, from afar, on the note a step the other way.
/// </summary>
public class HeardResolutionTests
{
    private static Other Voice(int pitch, int? prev, bool attacks) =>
        new(pitch, prev, null, 0, true, 0, true, attacks);

    // His case, seed 123456 bar 14 beat 3: Bass C3 held; Soprano G4 to A4; Tenor B3 down to A3;
    // Alto C5 leaping an octave down to C4.
    private const int C3 = 48, A3 = 57, B3 = 59, C4 = 60, D4 = 62, G4 = 67, A4 = 69, C5 = 72;

    [Fact]
    public void TheTenorsStepDownIsRefused_WhenTheAltoHasLeaptOntoTheNoteAbove()
    {
        var others = new List<Other> { Voice(C3, C3, false), Voice(A4, G4, true), Voice(C4, C5, true) };
        Assert.True(JointVoiceSearchEngine.HeardResolutionCovered(A3, B3, others));
    }

    [Fact]
    public void TheAltosLeapIsRefused_WhenTheTenorHasSteppedDownFromTheDissonance()
    {
        var others = new List<Other> { Voice(C3, C3, false), Voice(A4, G4, true), Voice(A3, B3, true) };
        Assert.True(JointVoiceSearchEngine.HeardResolutionCovered(C4, C5, others));
    }

    [Fact]
    public void ParallelStepsAreNotRefused()
    {
        // Alto D4 to C4 above the tenor's B3 to A3: parallel thirds over the held bass.
        var others = new List<Other> { Voice(C3, C3, false), Voice(C4, D4, true) };
        Assert.False(JointVoiceSearchEngine.HeardResolutionCovered(A3, B3, others));
        var fromAlto = new List<Other> { Voice(C3, C3, false), Voice(A3, B3, true) };
        Assert.False(JointVoiceSearchEngine.HeardResolutionCovered(C4, D4, fromAlto));
    }

    [Fact]
    public void AConsonantToneLeavingIsNotRefused()
    {
        // The tenor's A3 (a sixth over C3, an octave under A4) steps to G3 while the alto leaps onto B3.
        var others = new List<Other> { Voice(C3, C3, false), Voice(A4, A4, false), Voice(59, 64, true) };
        Assert.False(JointVoiceSearchEngine.HeardResolutionCovered(55, A3, others));
    }

    [Fact]
    public void AnArrivalOnTheSameSideIsNotRefused()
    {
        // The tenor's B3 steps down to A3; the alto leaps onto G3, below it: nothing to mishear.
        var others = new List<Other> { Voice(C3, C3, false), Voice(55, 64, true) };
        Assert.False(JointVoiceSearchEngine.HeardResolutionCovered(A3, B3, others));
    }
}
