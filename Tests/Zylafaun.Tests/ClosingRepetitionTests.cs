using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.Counterpoint.Form;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C200 (2026-12-23): the closing passage sung again, and the two quavers at the
/// resolution of a cadence's suspension. Small lines written out by hand, in D Dorian; a
/// crotchet is 4 units and a semibreve 16.
/// </summary>
public class ClosingRepetitionTests
{
    private const long Semibreve = 16;
    private static readonly int[] Dorian = { 0, 2, 4, 5, 7, 9, 11 };

    /// <summary>A line of notes, pitch and length in crotchets; pitch -1 is a rest.</summary>
    private static IReadOnlyList<VoiceEvent> Line(params (int Pitch, int Crotchets)[] notes)
    {
        var line = new List<VoiceEvent>();
        long at = 0;
        foreach (var (pitch, crotchets) in notes)
        {
            if (pitch >= 0) line.Add(new VoiceEvent(at, crotchets * 4, pitch));
            at += crotchets * 4;
        }
        return line;
    }

    private static string Told(IEnumerable<VoiceEvent> line) =>
        string.Join(" ", line.Select(e => $"{e.Pitch}@{e.StartChronons / 4.0}+{e.LengthChronons / 4.0}"));

    /// <summary>Six semibreves in three voices; all three strike together at the third semibreve,
    /// where the plan's second phrase begins. The last sonority is D, A, D.</summary>
    private static IReadOnlyList<VoiceEvent>[] Piece(int lowestAtThePassage = 53) => new[]
    {
        Line((69, 4), (69, 4), (69, 4), (72, 4), (71, 4), (73, 4), (74, 8)),
        Line((65, 4), (64, 4), (65, 4), (67, 4), (67, 4), (69, 4), (69, 8)),
        Line((50, 4), (57, 4), (lowestAtThePassage, 4), (48, 4), (55, 4), (57, 4), (50, 8)),
    };

    [Fact]
    public void ThePassageBeginsWhereNoVoiceHoldsOver_AndStandsAgainAtTheSamePlaceInTheBar()
    {
        var voices = Piece();
        var found = ClosingRepetition.Find(voices, new long[] { 0, 2 * Semibreve }, Dorian, Semibreve);
        Assert.NotNull(found);
        var passage = found!.Value;
        Assert.Equal(2 * Semibreve, passage.From);          // the phrase's beginning
        Assert.Equal(7 * Semibreve, passage.Again);         // a semibreve after the last sonority is struck
        var upper = ClosingRepetition.Repeat(voices[0], passage, 3);
        Assert.Equal("69@0+4 69@4+4 69@8+4 72@12+4 71@16+4 73@20+4 74@24+4 "
                     + "69@28+4 72@32+4 71@36+4 73@40+4 74@44+8", Told(upper));
        // The second statement is the first, later; and the piece grows by the passage.
        foreach (var voice in voices)
        {
            var twice = ClosingRepetition.Repeat(voice, passage);
            Assert.Equal(voice.Where(e => e.StartChronons >= passage.From).Select(e => (e.StartChronons + passage.Later, e.LengthChronons, e.Pitch)),
                twice.Where(e => e.StartChronons >= passage.Again).Select(e => (e.StartChronons, e.LengthChronons, e.Pitch)));
        }
    }

    [Fact]
    public void AJoinInParallelOctavesOrFifths_IsNotTaken()
    {
        // The last sonority is D, A, D. The passage beginning C, G, C would follow it in parallel
        // octaves and fifths.
        var voices = new[]
        {
            Line((69, 4), (69, 4), (72, 4), (72, 4), (71, 4), (73, 4), (74, 8)),
            Line((65, 4), (64, 4), (67, 4), (67, 4), (67, 4), (69, 4), (69, 8)),
            Line((50, 4), (57, 4), (48, 4), (52, 4), (55, 4), (57, 4), (50, 8)),
        };
        var found = ClosingRepetition.Find(voices, new long[] { 0, 2 * Semibreve }, Dorian, Semibreve);
        Assert.NotEqual(2 * Semibreve, found?.From ?? -1);
    }

    [Fact]
    public void WhereAVoiceHoldsOverEverywhere_NothingIsRepeated()
    {
        var voices = new[]
        {
            Line((69, 2), (69, 4), (72, 4), (71, 4), (72, 4), (71, 4), (73, 2), (74, 8)),
            Line((65, 4), (64, 4), (65, 4), (67, 4), (67, 4), (69, 4), (69, 8)),
        };
        Assert.Null(ClosingRepetition.Find(voices, new long[] { 0, 2 * Semibreve }, Dorian, Semibreve));
    }

    [Fact]
    public void TheShareIsDrawnBySeed_NeverAtNought_AlwaysAtOne()
    {
        var seeds = Enumerable.Range(1, 400).Select(s => (long)s).ToList();
        Assert.DoesNotContain(seeds, s => ClosingRepetition.DrawnFor(s, 0));
        Assert.All(seeds, s => Assert.True(ClosingRepetition.DrawnFor(s, 1)));
        Assert.InRange(seeds.Count(s => ClosingRepetition.DrawnFor(s, 0.4)), 120, 200);
        Assert.Equal(seeds.Select(s => ClosingRepetition.DrawnFor(s, 0.4)), seeds.Select(s => ClosingRepetition.DrawnFor(s, 0.4)));
    }


    [Fact]
    public void TheQuaversStandBeforeTheResolution_WhichKeepsItsPlace()
    {
        var voices = new[]
        {
            Line((72, 2), (74, 4), (73, 2), (74, 4)),
            Line((65, 4), (64, 4), (62, 4)),
        };
        var (made, written) = ResolutionQuavers.Write(voices, new List<IReadOnlyList<VoiceEvent>>(), Dorian, 1, 7, Semibreve);
        Assert.Equal(1, written);
        // The dissonance lasts a crotchet; C sharp and the B below it, then C sharp in its place.
        Assert.Equal("72@0+2 74@2+3 73@5+0.5 71@5.5+0.5 73@6+2 74@8+4", Told(made[0]));
        Assert.Same(voices[1], made[1]);
        Assert.Equal(0, ResolutionQuavers.Write(voices, new List<IReadOnlyList<VoiceEvent>>(), Dorian, 0, 7, Semibreve).Written);
    }

    [Fact]
    public void UnderBTheQuaverIsA_AlsoWhereTheScaleHoldsBFlatToo()
    {
        // A cadence on C in a mode that holds B flat beside B; then one on D, whose resolution is C.
        int[] bothForms = { 0, 2, 4, 5, 7, 9, 10, 11 };
        var onC = new[] { Line((69, 2), (72, 4), (71, 2), (72, 4)), Line((65, 4), (62, 4), (60, 4)) };
        var (made, written) = ResolutionQuavers.Write(onC, new List<IReadOnlyList<VoiceEvent>>(), bothForms, 1, 7, Semibreve);
        Assert.Equal(1, written);
        Assert.Equal("69@0+2 72@2+3 71@5+0.5 69@5.5+0.5 71@6+2 72@8+4", Told(made[0]));
        var onD = new[] { Line((72, 2), (74, 4), (72, 2), (74, 4)), Line((65, 4), (64, 4), (62, 4)) };
        Assert.Equal("72@0+2 74@2+3 72@5+0.5 71@5.5+0.5 72@6+2 74@8+4",
            Told(ResolutionQuavers.Write(onD, new List<IReadOnlyList<VoiceEvent>>(), bothForms, 1, 7, Semibreve).Voices[0]));
    }

    [Fact]
    public void WhereTheOtherVoiceMovesUnderTheDissonance_OrAgreesWithIt_NothingIsWritten()
    {
        // The lower voice moves on the crotchet between the dissonance and the resolution.
        var moving = new[] { Line((72, 2), (74, 4), (73, 2), (74, 4)), Line((65, 4), (64, 1), (62, 1), (64, 2), (62, 4)) };
        Assert.Equal(0, ResolutionQuavers.Write(moving, new List<IReadOnlyList<VoiceEvent>>(), Dorian, 1, 7, Semibreve).Written);
        // Over F the held D is a sixth, no dissonance.
        var agreeing = new[] { Line((72, 2), (74, 4), (72, 2), (74, 4)), Line((65, 8), (62, 4)) };
        Assert.Equal(0, ResolutionQuavers.Write(agreeing, new List<IReadOnlyList<VoiceEvent>>(), Dorian, 1, 7, Semibreve).Written);
    }
}
