using System.Collections.Generic;
using System.Reflection;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D110, as he narrowed it: the black cap marks ONLY the case that is
/// genuinely ambiguous to look at — two notes of the same pitch, in the same voice,
/// meeting at a bar line WITHOUT being tied over it. Each takes a 1px cap, so one
/// stands on each side of the line. A tied pair takes none, being drawn as one
/// continuous rectangle over the line. The absence of the caps is the tie.
///
/// No tie flag is read, and that is sound: a tied chain is DRAWN as one rectangle and
/// a note clipped by its neighbour ends short of the line, so two drawn rectangles of
/// one pitch meeting at a line are untied by construction.
/// </summary>
public class UntiedBarLineEndCapTests
{
    private const ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;
    private const ulong Half = Whole / 2;

    /// <summary>Bar lines of a four-bar piece of whole-note measures.</summary>
    private static HashSet<ulong> Bars() => new() { 0, Whole, Whole * 2, Whole * 3, Whole * 4 };

    /// <summary>One drawn note, as the render pass records it: voice, pitch, span.</summary>
    private readonly record struct Drawn(int Channel, int Midi, ulong Start, ulong Duration);

    private static (bool Left, bool Right) EdgesOf(Drawn subject, params Drawn[] alsoDrawn)
    {
        var starts = new HashSet<(int, int, ulong)>();
        var ends = new HashSet<(int, int, ulong)>();
        foreach (var d in new List<Drawn>(alsoDrawn) { subject })
        {
            if (d.Duration == 0) continue;
            starts.Add((d.Channel, d.Midi, d.Start));
            ends.Add((d.Channel, d.Midi, d.Start + d.Duration));
        }

        return ((bool, bool))typeof(NoteChannelLane)
            .GetMethod("UntiedBarLineEdges", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, new object?[]
            {
                subject.Channel, subject.Midi, subject.Start, subject.Duration,
                Bars(), starts, ends
            })!;
    }

    [Fact]
    public void TwoNotesOfOnePitchMeetingUntiedAtALine_AreBothCapped()
    {
        var before = new Drawn(0, 60, Half, Half);      // ends on bar line 2
        var after = new Drawn(0, 60, Whole, Half);      // starts on bar line 2

        var (leftOfBefore, rightOfBefore) = EdgesOf(before, after);
        Assert.False(leftOfBefore);
        Assert.True(rightOfBefore);

        var (leftOfAfter, rightOfAfter) = EdgesOf(after, before);
        Assert.True(leftOfAfter);
        Assert.False(rightOfAfter);
    }

    [Fact]
    public void ANoteMerelyStoppingAtALine_TakesNoCap()
    {
        // His narrowing: nothing on the other side means nothing to tell apart.
        var (left, right) = EdgesOf(new Drawn(0, 60, Half, Half));
        Assert.False(left);
        Assert.False(right);
    }

    [Fact]
    public void ADifferentPitchAcrossTheLine_TakesNoCap()
    {
        // Different rows: they could not have been tied, so nothing is ambiguous.
        var before = new Drawn(0, 60, Half, Half);
        var after = new Drawn(0, 64, Whole, Half);

        var (_, right) = EdgesOf(before, after);
        Assert.False(right);
    }

    [Fact]
    public void TheSamePitchInAnotherVoice_TakesNoCap()
    {
        // A tie lives inside one voice; two voices crossing at a line are not a pair.
        var before = new Drawn(0, 60, Half, Half);
        var after = new Drawn(1, 60, Whole, Half);

        var (_, right) = EdgesOf(before, after);
        Assert.False(right);
    }

    [Fact]
    public void ATiedPair_TakesNoCap_BecauseItIsDrawnAsOneRectangleOverTheLine()
    {
        // The chain is drawn as ONE rectangle from half a bar in, lasting a whole note:
        // it runs over bar line 2 and stops mid-bar. Neither edge is on a line at all.
        var (left, right) = EdgesOf(new Drawn(0, 62, Half, Whole));
        Assert.False(left);
        Assert.False(right);
    }

    [Fact]
    public void TwoNotesOfOnePitchMeetingMidBar_TakeNoCaps()
    {
        // The mark is about bar lines; a re-struck pair inside a bar is not marked.
        var before = new Drawn(0, 60, Whole, Half / 2);
        var after = new Drawn(0, 60, Whole + Half / 2, Half / 2);

        var (_, right) = EdgesOf(before, after);
        Assert.False(right);
    }

    [Fact]
    public void TheStartOfThePieceTakesNoCap()
    {
        var (left, _) = EdgesOf(new Drawn(0, 60, 0, Half));
        Assert.False(left);
    }

    [Fact]
    public void AZeroWidthContinuationSegment_TakesNoCaps()
    {
        // Continuation segments of a tied chain are drawn at width 0.
        var (left, right) = EdgesOf(new Drawn(0, 60, Whole, 0));
        Assert.False(left);
        Assert.False(right);
    }
}
