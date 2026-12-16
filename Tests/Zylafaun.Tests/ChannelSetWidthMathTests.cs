using System;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Views.Controls;

namespace Zylafaun.Tests;

/// <summary>
/// Regression guard for the chronon-vs-PPQ width family (the 2026-07-03 play/stop
/// hang): ChannelSetHost's composition width once divided a chronon end time by the
/// MIDI ticks-per-quarter (480) instead of CHRONONS_PER_QUARTER_NOTE, producing a
/// ~24-trillion-pixel MinWidth whose focus-rectangle bounds computation wedged the
/// WPF renderer. PianoRollView's ConvertPositionToPixels had the same defect earlier
/// ("11.7-trillion-pixel host"). These tests pin the correct scaling.
/// </summary>
public class ChannelSetWidthMathTests
{
    [Fact]
    public void CompositionWidth_ScalesByChrononsPerQuarter_NotMidiPpq()
    {
        // The hang dump's real numbers: a 73-measure 4/4 piece ends at
        // 292 quarter notes = 143,225,310,412,800 chronons at the whole note of the
        // time (1,961,990,553,600), 9,005,384,637,849,600 at the whole note of
        // 2026-11-06 (D458 third amendment). At 80 px per quarter the content is
        // 292 * 80 + 1 = 23,361 px — not 23,870,885,068,801.
        ulong endChronons = 292UL * ChrononTime.CHRONONS_PER_QUARTER_NOTE;
        Assert.Equal(9_005_384_637_849_600UL, endChronons);

        double width = ChannelSetWidthMath.CompositionMinWidth(endChronons, 80.0);

        Assert.Equal(292.0 * 80.0 + 1.0, width, precision: 6);
    }

    [Fact]
    public void CompositionWidth_StaysRenderable_ForVeryLongPieces()
    {
        // Even a 10,000-measure 4/4 piece must stay far below any width that
        // could wedge the renderer; the historical defect overshot by ~1e9x.
        ulong endChronons = 40_000UL * ChrononTime.CHRONONS_PER_QUARTER_NOTE;

        double width = ChannelSetWidthMath.CompositionMinWidth(endChronons, 80.0);

        Assert.True(width < 10_000_000.0,
            $"A 10,000-measure piece computed a renderer-hostile width of {width} px.");
        Assert.Equal(40_000.0 * 80.0 + 1.0, width, precision: 6);
    }

    [Fact]
    public void CompositionWidth_EmptyComposition_IsHairlineOnly()
    {
        Assert.Equal(1.0, ChannelSetWidthMath.CompositionMinWidth(0UL, 80.0), precision: 6);
    }
}
