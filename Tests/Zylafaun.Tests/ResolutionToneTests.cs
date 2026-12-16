using System.Collections.Generic;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Other = Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch.JointVoiceSearchEngine.Other;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C128 (2026-11-12): the note a suspension resolves to may not sound in another voice
/// while the suspension is held, except in the lowest voice an octave or more below (the 9-8).
/// </summary>
public class ResolutionToneTests
{
    private static Other Held(int pitch, int? next = null) => new(pitch, pitch, next, 0, true, 0, true, false);
    private static Other Struck(int pitch) => new(pitch, null, null, 0, true, 0, true, true);

    // His case, the Span Test run, bar 8 beat 1: C3 and E3 below, D4 held over from bar 7,
    // the melody's E4 above, and a voice striking C4 beside the held D4.
    private const int C3 = 48, E3 = 52, C4 = 60, D4 = 62, E4 = 64, C5 = 72, B3 = 59;

    [Fact]
    public void StrikingTheResolutionNoteBesideTheHeldToneIsRefused()
    {
        var others = new List<Other> { Struck(C3), Struck(E3), Held(D4), Struck(E4) };
        Assert.True(JointVoiceSearchEngine.ResolutionToneSounds(C4, others));
    }

    [Fact]
    public void TheNinthOverTheLowestVoiceIsAllowed()
    {
        var others = new List<Other> { Struck(E3), Held(D4), Struck(E4) };
        Assert.False(JointVoiceSearchEngine.ResolutionToneSounds(C3, others));
    }

    [Fact]
    public void TheResolutionNoteAnOctaveBelowInAVoiceNotTheLowestIsRefused()
    {
        var others = new List<Other> { Struck(36), Held(D4 + 12), Struck(E4) };
        Assert.True(JointVoiceSearchEngine.ResolutionToneSounds(C4, others));
    }

    [Fact]
    public void TheResolutionNoteAboveTheHeldToneIsRefused()
    {
        var others = new List<Other> { Struck(C3), Held(D4) };
        Assert.True(JointVoiceSearchEngine.ResolutionToneSounds(C5, others));
    }

    [Fact]
    public void AStruckToneIsNoSuspension()
    {
        var others = new List<Other> { Struck(C3), Struck(D4) };
        Assert.False(JointVoiceSearchEngine.ResolutionToneSounds(C4, others));
    }

    [Fact]
    public void AHeldToneWrittenToGoElsewhereIsNoSuspension()
    {
        var others = new List<Other> { Struck(C3), Held(D4, next: E4) };
        Assert.False(JointVoiceSearchEngine.ResolutionToneSounds(C4, others));
    }

    [Fact]
    public void AnotherNoteAgainstTheHeldToneIsNotRefused()
    {
        var others = new List<Other> { Struck(C3), Held(D4) };
        Assert.False(JointVoiceSearchEngine.ResolutionToneSounds(B3, others));
        Assert.False(JointVoiceSearchEngine.ResolutionToneSounds(E4, others));
    }
}
