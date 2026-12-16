using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;
using Zylafaun.Services.Generators.Counterpoint.Texture;

namespace Zylafaun.Tests;

/// <summary>
/// The staves of an UNFINISHED piece (the working piece amanuensis mode shows at a dead end).
/// His report 2026-12-05, from amanuensis mode over a span: "the lane that's missing is the
/// Soprano channel, and that's the channel that should be done first". The search had
/// generated the soprano first, as it is built to (the highest voice, then the lowest, then
/// the inner voices); but the inner voice above the melody, not yet begun, was placed by its
/// name an octave over the melody, higher than the soprano's own notes lay, so the empty
/// staff stood on top, named Soprano, and the soprano's music stood on the staff named Alto.
/// </summary>
public class UnfinishedPieceStaffOrderTests
{
    private static readonly long W = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static IReadOnlyList<VoiceEvent> Line(params int[] pitches)
        => pitches.Select((p, i) => new VoiceEvent(i * W, W, p)).ToList();

    private static List<int> Staves(AssembledMultiPiece piece)
        => piece.Composition.GetSurfaceChannelsByScoreOrder().Select(c => c.ChannelIndex).ToList();

    [Fact]
    public void TheSopranosMusicStaysOnTheTopStaff_WhileTheInnerVoiceUnderItIsNotBegun()
    {
        var melody = Line(62, 62, 64, 62);
        var assembled = PieceAssembler.AssembleVoices(melody, new[]
        {
            ("Free voice 1 (above)", Line()),                 // the inner voice: not begun
            ("Free voice 2 (above)", Line(71, 72, 69, 71)),   // the soprano: complete, and under an octave over the melody
            ("Free voice 1 (below)", Line(50, 48, 52)),       // the bass: where the search stuck
        }, "unfinished");

        var staves = Staves(assembled);
        Assert.Equal(staves[0], assembled.VoiceChannelIndices[1]);   // Free voice 2 (above) on the top staff
        Assert.Equal(staves[1], assembled.VoiceChannelIndices[0]);   // Free voice 1 (above), empty, under it
        Assert.Equal(staves[2], assembled.CfChannelIndex);           // the melody
        Assert.Equal(staves[3], assembled.VoiceChannelIndices[2]);   // Free voice 1 (below)
    }

    [Fact]
    public void AnEmptyVoiceBelow_StandsBetweenTheMelodyAndTheLowestVoice()
    {
        var melody = Line(62, 62, 64, 62);
        var assembled = PieceAssembler.AssembleVoices(melody, new[]
        {
            ("Free voice 1 (above)", Line(69, 71, 69, 67)),
            ("Free voice 1 (below)", Line()),                 // not begun
            ("Free voice 2 (below)", Line(53, 55, 52, 53)),   // the bass: higher than an octave under the melody
        }, "unfinished");

        var staves = Staves(assembled);
        Assert.Equal(staves[0], assembled.VoiceChannelIndices[0]);
        Assert.Equal(staves[1], assembled.CfChannelIndex);
        Assert.Equal(staves[2], assembled.VoiceChannelIndices[1]);   // the empty voice next under the melody
        Assert.Equal(staves[3], assembled.VoiceChannelIndices[2]);
    }

    /// <summary>As before (2026-11-13): with no voice begun, each takes its place from its
    /// name, an octave a stack over or under the melody, so the melody is not on the top staff.</summary>
    [Fact]
    public void WithNoVoiceBegun_TheVoicesStandByTheirNamesAroundTheMelody()
    {
        var melody = Line(62, 62, 64, 62);
        var assembled = PieceAssembler.AssembleVoices(melody, new[]
        {
            ("Free voice 1 (above)", Line()),
            ("Free voice 2 (above)", Line()),
            ("Free voice 1 (below)", Line()),
        }, "unfinished");

        var staves = Staves(assembled);
        Assert.Equal(staves[0], assembled.VoiceChannelIndices[1]);
        Assert.Equal(staves[1], assembled.VoiceChannelIndices[0]);
        Assert.Equal(staves[2], assembled.CfChannelIndex);
        Assert.Equal(staves[3], assembled.VoiceChannelIndices[2]);
    }
}
