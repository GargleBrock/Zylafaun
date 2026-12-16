using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using B = Zylafaun.Services.Composing.FreeVoicePhrasePlanner.PhraseBoundary;

namespace Zylafaun.Tests;

/// <summary>
/// The free voice's own phrase partition (ISS-087). These are pure, synthetic tests —
/// no melody store needed — proving that the phrase boundaries are OWNED by the composed
/// side (a forward decision that assigns notes by onset), not welded to the cantus
/// firmus's commissioning grid.
/// </summary>
public class FreeVoicePhrasePlannerTests
{
    private static VoiceEvent Ev(long start, long len = 10, int pitch = 60)
        => new(start, len, pitch);

    [Fact]
    public void Plan_AssignsNotesToTheBoundaryContainingTheirOnset()
    {
        var voice = new[] { Ev(0), Ev(10), Ev(20), Ev(30), Ev(40) };
        var boundaries = new[] { new B(0, 20), new B(20, 50) };

        var phrases = FreeVoicePhrasePlanner.Plan(voice, boundaries);

        Assert.Equal(2, phrases.Count);
        Assert.Equal(new long[] { 0, 10 }, phrases[0].Select(e => e.StartChronons));
        Assert.Equal(new long[] { 20, 30, 40 }, phrases[1].Select(e => e.StartChronons));
    }

    [Fact]
    public void Plan_CanDivergeFromTheCommissioningGrid()
    {
        // The notes were generated over a two-leaf CF grid split at 30, but the free
        // voice's OWN partition here splits at 25 — a boundary that falls in the MIDDLE of
        // a CF phrase. This is the whole point: the composed side's phrase division is not
        // the CF's. The note at onset 20 lands in the first phrase, 30 in the second.
        var voice = new[] { Ev(0), Ev(10), Ev(20), Ev(30), Ev(40), Ev(50) };
        var divergent = new[] { new B(0, 25), new B(25, 60) };

        var phrases = FreeVoicePhrasePlanner.Plan(voice, divergent);

        Assert.Equal(2, phrases.Count);
        Assert.Equal(new long[] { 0, 10, 20 }, phrases[0].Select(e => e.StartChronons));
        Assert.Equal(new long[] { 30, 40, 50 }, phrases[1].Select(e => e.StartChronons));
    }

    [Fact]
    public void MirrorBoundaries_ReproducesTheGivenSideSpans()
    {
        var voice = new[] { Ev(0), Ev(10), Ev(20), Ev(30) };
        var cfPhraseSpans = new List<B> { new(0, 15), new(15, 40) };

        var mirrored = FreeVoicePhrasePlanner.MirrorBoundaries(cfPhraseSpans);
        var phrases = FreeVoicePhrasePlanner.Plan(voice, mirrored);

        Assert.Equal(cfPhraseSpans, mirrored);
        Assert.Equal(2, phrases.Count);
        Assert.Equal(new long[] { 0, 10 }, phrases[0].Select(e => e.StartChronons));
        Assert.Equal(new long[] { 20, 30 }, phrases[1].Select(e => e.StartChronons));
    }

    [Fact]
    public void Plan_DropsEmptyBoundaries()
    {
        // A boundary that catches no onset is not a phrase of the realized voice.
        var voice = new[] { Ev(0), Ev(50) };
        var boundaries = new[] { new B(0, 10), new B(10, 40), new B(40, 60) };

        var phrases = FreeVoicePhrasePlanner.Plan(voice, boundaries);

        Assert.Equal(2, phrases.Count); // the middle boundary is dropped
        Assert.Equal(new long[] { 0 }, phrases[0].Select(e => e.StartChronons));
        Assert.Equal(new long[] { 50 }, phrases[1].Select(e => e.StartChronons));
    }
}
