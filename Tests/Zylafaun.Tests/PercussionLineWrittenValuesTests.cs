using System;
using System.Collections;
using System.Reflection;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Rhythms;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// The Indefinite Percussion Line must be able to WRITE every value the Rhythm
/// Studio's keypad can enter (D270, 2026-08-30). Its table of written values stopped
/// at the thirty-second until then, and its decomposition silently swallows an event
/// no entry fits — so a sixty-fourth written on the keypad stood in the rhythm map and
/// was drawn nowhere on the line, which is what he reported.
/// </summary>
public class PercussionLineWrittenValuesTests
{
    /// <summary>
    /// One measure of 4/4 as the Rhythm Studio grids it: the stored meters carry their
    /// accent map at 64 counts per beat, so a measure is 256 grid positions and one
    /// position is a 256th note.
    /// </summary>
    private static readonly TimeSignature FourFour = new(4, 4);
    private const int StudioGridResolution = 256;

    private static readonly MethodInfo Decompose =
        typeof(PercussionChannelLane).GetMethod(
            "DecomposeLineEvent", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("DecomposeLineEvent is gone or was renamed.");

    /// <summary>How many written pieces the line makes of one sounding event.</summary>
    private static int PieceCount(ulong start, ulong duration, ulong measureChronons) =>
        ((ICollection)Decompose.Invoke(null, new object[] { start, duration, measureChronons })!).Count;

    [Theory]
    [InlineData(1)]    // whole
    [InlineData(2)]    // half
    [InlineData(4)]    // quarter
    [InlineData(8)]    // eighth
    [InlineData(16)]   // sixteenth
    [InlineData(32)]   // thirty-second
    [InlineData(64)]   // sixty-fourth
    public void EveryValueTheKeypadWritesGetsAtLeastOneWrittenPieceOnTheLine(int denominator)
    {
        ulong measureChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE; // one 4/4 measure
        ulong positionChronons = measureChronons / StudioGridResolution;

        for (int dots = 0; dots <= RhythmNotationMath.MaxDots; dots++)
        {
            if (RhythmNotationMath.DurationPositions(
                    FourFour, StudioGridResolution, denominator, dots) is not int positions)
                continue; // the grid cannot express it, so the keypad refuses it too

            int pieces = PieceCount(0, (ulong)positions * positionChronons, measureChronons);
            Assert.True(pieces >= 1,
                $"A {(dots == 0 ? "" : dots == 1 ? "dotted " : "double-dotted ")}1/{denominator} " +
                $"({positions} grid positions) is written nowhere on the Indefinite Percussion Line.");
        }
    }

    [Fact]
    public void TheShortestValueTheKeypadWritesIsTheShortestValueTheLineWrites()
    {
        // The bound the Rhythm Studio puts on a drag is read off this constant, so the
        // two must name the same value: the keypad's shortest key is a sixty-fourth.
        Assert.Equal(64, PercussionChannelLane.ShortestWrittenDenominator);

        int shortestOnTheKeypad = 0;
        foreach (var key in KeypadDurationLayout.Notes)
            shortestOnTheKeypad = Math.Max(shortestOnTheKeypad, key.BaseNote);

        Assert.Equal(PercussionChannelLane.ShortestWrittenDenominator, shortestOnTheKeypad);
    }

    [Fact]
    public void AnEventShorterThanEveryWrittenValueIsStillTheOneCaseTheLineDrawsNothingFor()
    {
        // Stated so the limitation cannot go unnoticed if it ever matters again: below
        // the shortest written value the line draws nothing at all. His ruling (D270)
        // was to stop such an event being MADE — the Rhythm Studio bounds its drag —
        // rather than to write it as something it is not.
        ulong measureChronons = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

        Assert.Equal(0, PieceCount(0, measureChronons / 256, measureChronons));
        Assert.True(PieceCount(0, measureChronons / 64, measureChronons) >= 1);
    }
}
