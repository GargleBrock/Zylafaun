using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// The Indefinite Percussion Line widens a measure until its own notes are legible
/// (D271, 2026-08-30). His report: "when short note lengths are placed close to each
/// other, they become unreadable on the indefinite percussion staff, so it will need
/// to be expanded so that notes and dots don't overlap and become illegible." Before
/// today a measure took a fixed width — one quarter of a system, or a half of one when
/// it held more than eight onsets — so consecutive sixty-fourths were drawn 6.08px
/// apart with a notehead 6.09px wide, one on top of another.
/// <para>These run the lane's own layout methods with no lane on screen (D78): the
/// pieces, the widths and the bounds are all arguments.</para>
/// </summary>
public class PercussionLineSpacingTests
{
    private const int Slot = 38;                 // the resultant row
    private const int GridPositionsPerMeasure = 256;   // the Rhythm Studio's 4/4 grid

    /// <summary>A system's usable width in the studio, measured offscreen at 900px window.</summary>
    private const double TimeUsable = 778.0;
    private const double SlotPx = TimeUsable / 4;

    private static readonly Type Lane = typeof(PercussionChannelLane);

    private static readonly MethodInfo WrittenPieces = Method("WrittenPieces");
    private static readonly MethodInfo MeasureWidths = Method("MeasureWidths");
    private static readonly MethodInfo InkRightOfAttack = Method("InkRightOfAttack");
    private static readonly MethodInfo HeadWidthOf = Method("HeadWidthOf");

    private static MethodInfo Method(string name) =>
        Lane.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException($"{name} is gone or was renamed.");

    private static ulong Measure => ChrononTime.CHRONONS_PER_WHOLE_NOTE;          // one 4/4 bar
    private static ulong Position => Measure / GridPositionsPerMeasure;           // a 256th

    /// <summary>A run of equal values starting at a grid position, each lasting to the next.</summary>
    private static void Run(List<PercussionLaneNote> notes, ref int at, int count, int positions)
    {
        for (int i = 0; i < count; i++)
        {
            notes.Add(new PercussionLaneNote(
                Slot, (ulong)at * Position, (ulong)positions * Position, 96));
            at += positions;
        }
    }

    /// <summary>
    /// Runs the real layout and asserts that between every adjacent pair of written
    /// notes in a measure there is room for the earlier one's ink and the later one's
    /// head. Returns the widths so a test can also say something about them.
    /// </summary>
    private static double[] AssertNothingOverlaps(List<PercussionLaneNote> notes, int barCount)
    {
        var written = WrittenPieces.Invoke(null, new object[] { notes, Slot, Measure })!;
        var widths = (double[])MeasureWidths.Invoke(
            null, new object[] { written, barCount, Measure, SlotPx, TimeUsable })!;

        var pieces = new List<object>();
        foreach (object piece in (IEnumerable)written) pieces.Add(piece);

        var startField = pieces.Count > 0 ? pieces[0].GetType().GetProperty("Start")! : null;
        var writtenField = pieces.Count > 0 ? pieces[0].GetType().GetProperty("Written")! : null;

        for (int i = 0; i + 1 < pieces.Count; i++)
        {
            ulong a = (ulong)startField!.GetValue(pieces[i])!;
            ulong b = (ulong)startField.GetValue(pieces[i + 1])!;

            int measure = (int)(a / Measure);
            if (measure != (int)(b / Measure)) continue;   // a barline stands between them
            if (measure < 0 || measure >= barCount) continue;

            object writtenA = writtenField!.GetValue(pieces[i])!;
            object writtenB = writtenField.GetValue(pieces[i + 1])!;

            double drawn = (b - a) * widths[measure] / Measure;
            double needed = (double)InkRightOfAttack.Invoke(null, new[] { writtenA })!
                            + (double)HeadWidthOf.Invoke(null, new[] { writtenB })! / 2;

            Assert.True(drawn >= needed,
                $"Measure {measure + 1}: two notes are drawn {drawn:0.##}px apart, "
                + $"but the earlier one's ink and the later one's head need {needed:0.##}px.");
        }

        return widths;
    }

    [Fact]
    public void ARunOfSixtyFourthsIsSpacedSoTheNoteheadsDoNotTouch()
    {
        var notes = new List<PercussionLaneNote>();
        int at = 0;
        Run(notes, ref at, 16, 4);        // one beat of sixty-fourths
        Run(notes, ref at, 3, 64);        // three quarters to fill the bar

        double[] widths = AssertNothingOverlaps(notes, barCount: 1);

        // The bar had to grow past the quarter-system an ordinary bar takes.
        Assert.True(widths[0] > SlotPx,
            $"The measure was left at {widths[0]:0.#}px, no wider than an ordinary bar.");
    }

    [Fact]
    public void DottedThirtySecondsAreSpacedSoTheDotsAreNotCovered()
    {
        var notes = new List<PercussionLaneNote>();
        int at = 0;
        Run(notes, ref at, 20, 6);        // dotted thirty-seconds, back to back
        Run(notes, ref at, 2, 64);        // and two quarters

        AssertNothingOverlaps(notes, barCount: 1);
    }

    [Fact]
    public void AnOrdinaryBarIsLeftAtTheWidthItAlwaysHad()
    {
        var notes = new List<PercussionLaneNote>();
        int at = 0;
        Run(notes, ref at, 4, 64);        // four quarters

        double[] widths = AssertNothingOverlaps(notes, barCount: 1);
        Assert.Equal(SlotPx, widths[0], 3);
    }

    [Fact]
    public void ASilentMeasureKeepsItsQuarterOfASystem()
    {
        var notes = new List<PercussionLaneNote>();
        int at = 0;
        Run(notes, ref at, 4, 64);        // bar 1 only
        at = 2 * GridPositionsPerMeasure;
        Run(notes, ref at, 4, 64);        // bar 3 only

        double[] widths = AssertNothingOverlaps(notes, barCount: 3);
        Assert.Equal(SlotPx, widths[1], 3);
    }

    [Fact]
    public void NoMeasureIsEverDrawnWiderThanOneSystem()
    {
        // A whole measure of sixty-fourths wants more room than a system has. It is
        // capped there — the lane cannot scroll sideways — which is the one case where
        // the notes stay tighter than the rule asks. Stated so it cannot go unnoticed.
        var notes = new List<PercussionLaneNote>();
        int at = 0;
        Run(notes, ref at, 64, 4);

        var written = WrittenPieces.Invoke(null, new object[] { notes, Slot, Measure })!;
        var widths = (double[])MeasureWidths.Invoke(
            null, new object[] { written, 1, Measure, SlotPx, TimeUsable })!;

        Assert.Equal(TimeUsable, widths[0], 3);

        // Even capped, the heads still clear each other — it is the flags' room that is
        // short, and a run like this is beamed, so no flag is drawn.
        double spacing = 4 * TimeUsable / GridPositionsPerMeasure;
        double head = (double)HeadWidthOf.Invoke(
            null, new[] { ((IList)written)[0]!.GetType().GetProperty("Written")!
                          .GetValue(((IList)written)[0])! })!;
        Assert.True(spacing > head,
            $"Even capped at one system the heads overlap: {spacing:0.##}px apart, {head:0.##}px wide.");
    }
}
