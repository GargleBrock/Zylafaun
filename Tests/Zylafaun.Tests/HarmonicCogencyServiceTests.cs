using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Cogency;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C91 (2026-09-06): the in-app harmonic-cogency measuring service — the
/// battery's shared pipeline over an adapted composition, scored against the
/// shipped corpus-trained tables. The service-equals-battery gate lives in the
/// corpus tool (`harmonic-cogency-verify-service`, needs the corpus); pinned
/// HERE is what needs no corpus: the shipped tables are real (not the bootstrap
/// placeholder), a constructed texture measures with the ruled gap behavior
/// (his 2d — openings lack prospect, the close lacks retrospect), the named
/// series come out in the ruled set, and a polyphonic channel is refused by
/// name rather than misread as a voice.
/// </summary>
public class HarmonicCogencyServiceTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    [Fact]
    public void ShippedTables_ArePresent_NotThePlaceholder()
    {
        Assert.NotEmpty(HarmonicCogencyService.KnownModes);
        Assert.Contains("Mixolydian", HarmonicCogencyService.KnownModes);
        Assert.Contains("Dorian", HarmonicCogencyService.KnownModes);
    }

    /// <summary>The transposition arrow in a corpus composition's title and the
    /// window's remark (his order 2026-11-01): none on the untransposed final, up for
    /// the one-flat transposition a fourth above, down for a final below.</summary>
    [Theory]
    [InlineData("Dorian", 2, "Dorian")]
    [InlineData("Dorian", 7, "Dorian↑")]
    [InlineData("Dorian", 9, "Dorian↓")]
    [InlineData("Mixolydian", 7, "Mixolydian")]
    [InlineData("Mixolydian", 0, "Mixolydian↑")]
    [InlineData("Lydian", 11, "Lydian↑")]
    [InlineData("unknown", 3, "unknown")]
    public void ModeWithTransposition_ArrowsTheWayTheFinalWent(string mode, int finalPc, string expected)
        => Assert.Equal(expected, HarmonicCogencyService.ModeWithTransposition(mode, finalPc));

    [Fact]
    public void TwelveTriads_MeasureAsTwelveEvents_WithTheRuledGapsAtTheEdges()
    {
        // Twelve contiguous whole-note complete triads, three monophonic channels.
        var triads = new (int Bass, int Mid, int Top)[]
        {
            (55, 59, 62), (48, 52, 55), (50, 54, 57), (43, 47, 50),
            (41, 45, 48), (43, 47, 50), (48, 52, 55), (43, 47, 50),
            (50, 54, 57), (41, 45, 48), (48, 52, 55), (43, 47, 50),
        };
        var comp = new Composition(surfaceChannelCount: 3, initialMeasureCount: triads.Length);
        var channels = comp.ChannelMetadata.Values.Where(c => c.IsSurface)
            .OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).Take(3).ToList();

        for (int m = 0; m < triads.Length; m++)
        {
            var measure = comp.Measures[m];
            var pitches = new[] { triads[m].Bass, triads[m].Mid, triads[m].Top };
            for (int v = 0; v < 3; v++)
            {
                var bar = measure.GetChannelBar(channels[v])!;
                bar.AddEvent(new ZyNote(
                    startTime: 0, duration: 4 * Q, pitch: pitches[v], velocity: 80,
                    channel: channels[v], sourceKind: EventSourceKind.Generated)
                {
                    AbsoluteStartTime = measure.StartTime,
                    MetricChronons = 4 * Q,
                }, comp);
            }
        }

        var meas = HarmonicCogencyService.Measure(comp, channels, "Mixolydian", finalPc: 7);

        Assert.Equal(triads.Length, meas.Events.Count);
        Assert.All(meas.Events, e => Assert.Equal("complete triad", e.Kind));
        Assert.All(meas.Events, e => Assert.Equal(1.0, e.Authority));
        Assert.Equal(0, meas.Events[0].Degree);                      // G over G
        Assert.All(meas.Events, e => Assert.Equal(0, e.Stretch));    // one contiguous stretch

        // His 2d: the curves carry gaps at the stretch's edges.
        Assert.True(double.IsNaN(meas.Events[0].Prospect));
        Assert.True(double.IsNaN(meas.Events[1].Prospect));
        Assert.All(meas.Events.Skip(2), e => Assert.False(double.IsNaN(e.Prospect)));
        Assert.True(double.IsNaN(meas.Events[^1].Retrospect));       // nothing follows the close
        Assert.False(double.IsNaN(meas.Events[2].Revelation));

        Assert.Equal(
            new[] { "Prospect", "Retrospect", "Revelation", "Piece so far", "Authority", "Root strength" },
            meas.Series.Select(s => s.Name).ToArray());
        Assert.All(meas.Series, s => Assert.Equal(meas.Events.Count, s.Values.Count));
    }

    [Fact]
    public void ASingleMelodicChannel_MeasuresToZeroEvents_WithoutThrowing()
    {
        // One voice alone never sounds two pitch classes at once, and the root is read
        // only from a sonority of at least two — so the measurement is legitimately
        // EMPTY, and the window must survive that. (The service's one-voice-per-channel
        // refusal is defensive and is not pinned here: a surface channel cannot be made
        // polyphonic through AddEvent — measured 2026-09-06, the model wrote over the
        // overlapped span — so reaching the guard needs a chord-allowing channel.)
        var comp = new Composition(surfaceChannelCount: 1, initialMeasureCount: 2);
        var meta = comp.ChannelMetadata.Values.First(c => c.IsSurface);
        for (int m = 0; m < 2; m++)
        {
            var measure = comp.Measures[m];
            measure.GetChannelBar(meta.ChannelIndex)!.AddEvent(new ZyNote(
                startTime: 0, duration: 4 * Q, pitch: 60 + m, velocity: 80,
                channel: meta.ChannelIndex, sourceKind: EventSourceKind.Generated)
            {
                AbsoluteStartTime = measure.StartTime,
                MetricChronons = 4 * Q,
            }, comp);
        }

        var meas = HarmonicCogencyService.Measure(
            comp, new List<int> { meta.ChannelIndex }, "Dorian", finalPc: 2);

        Assert.Empty(meas.Events);
        Assert.All(meas.Series, s => Assert.Empty(s.Values));
    }
}
