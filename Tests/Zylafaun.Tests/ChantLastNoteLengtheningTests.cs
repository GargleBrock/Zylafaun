using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint.Cadences;
using Zylafaun.Services.Generators.GregorianChant;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C212 (2026-12-28; of piece 296: "the A having a rest after it ... makes that pause feel
/// abrupt, cut off"): in Early organum and Drone the chant's last note before a breath is long
/// enough to stand out from the notes before it.
/// </summary>
public class ChantLastNoteLengtheningTests
{
    // Half a crotchet, so that a dotted crotchet is a whole number: a crotchet is 2, a bar 8.
    private const long Q = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 8);

    // His formula's own numbers, whatever the app has loaded: half again the notes before it.
    private static readonly RhythmRealizationParameters Rule = new()
    {
        CadenceFinalMedialRatio = 1.5, CadenceFinalSpreadWeight = 1, CadenceFinalNearSlope = 0.5, CadenceFinalLookBackBars = 2,
    };

    private static MelodyAsset Chant(params (long Start, long Length)[] notes)
    {
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        foreach (var (start, length) in notes)
            bar.AddEventDirect(new ZyNote((ulong)(start * Q), (ulong)(length * Q), 62, velocity: 90, channel: 0, sourceKind: EventSourceKind.Generated)
            {
                AbsoluteStartTime = (ulong)(start * Q), MetricChronons = (ulong)(length * Q),
            });
        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar), BarKind = SurfaceBarKind.Metric, ChannelKey = 0, ResourceNameId = "test chant",
            TotalChronons = (ulong)((notes[^1].Start + notes[^1].Length) * Q),
        };
    }

    private static ChrononSpan Span(long start, long end) => new((ulong)(start * Q), (ulong)((end - start) * Q));

    private static (long Start, long Length)[] NotesOf(MelodyAsset chant) =>
        MultiVoiceComposer.ReadCfEvents(chant).Select(e => (e.StartChronons / Q, e.LengthChronons / Q)).ToArray();

    [Fact]
    public void AShortLastNoteBeforeABreath_IsHeldLonger_AndTheRestStaysACrotchet()
    {
        // Four crotchets, a crotchet's rest, three crotchets to the end of the second bar.
        var chant = Chant((0, 2), (2, 2), (4, 2), (6, 2), (10, 2), (12, 2), (14, 2));
        var result = ChantLastNoteLengthening.Apply(chant, new[] { Span(0, 16) }, Rule);

        // A dotted crotchet; the later notes stand a crotchet later, and the chant still ends with a bar.
        Assert.Equal(new[] { (0L, 2L), (2L, 2L), (4L, 2L), (6L, 3L), (12L, 2L), (14L, 2L), (16L, 8L) }, NotesOf(result.Melody));
        Assert.Equal(new[] { 6 * Q, 16 * Q }, result.LengthenedAt);
        Assert.Equal((ulong)(24 * Q), result.Melody.TotalChronons);
        Assert.Equal(new[] { Span(0, 24) }, result.Phrases);
        var events = MultiVoiceComposer.ReadCfEvents(result.Melody);
        Assert.Equal(new[] { 3, 6 }, Enumerable.Range(0, events.Count).Where(i => events[i].Provenance.Relation == SourceRelationKind.LengthenedAtABreath));
    }

    [Theory]
    [InlineData(4)]  // a minim's rest
    [InlineData(8)]  // a semibreve's
    [InlineData(16)] // two semibreves'
    public void ALongRest_GivesUpTheTime_AndNoLaterNoteMoves(long rest)
    {
        var chant = Chant((0, 2), (2, 2), (4, 2), (6, 2), (8 + rest, 2), (10 + rest, 2), (12 + rest, 4));
        var phrases = new[] { Span(0, 8), Span(8 + rest, 16 + rest) };
        var result = ChantLastNoteLengthening.Apply(chant, phrases, Rule);

        Assert.Equal(new[] { (0L, 2L), (2L, 2L), (4L, 2L), (6L, 3L), (8 + rest, 2L), (10 + rest, 2L), (12 + rest, 4L) }, NotesOf(result.Melody));
        Assert.Equal(new[] { Span(0, 9), Span(8 + rest, 16 + rest) }, result.Phrases);
        Assert.Equal(chant.TotalChronons, result.Melody.TotalChronons);
    }

    [Fact]
    public void ALongEnoughLastNote_AndALoneNote_AndARestShorterThanABreath_ChangeNothing()
    {
        var longEnough = Chant((0, 2), (2, 2), (4, 4), (10, 2), (12, 4));
        var lone = Chant((0, 2), (4, 2), (6, 2));
        var noBreath = Chant((0, 2), (2, 2), (4, 2), (7, 2), (9, 2));
        foreach (var chant in new[] { longEnough, lone, noBreath })
        {
            var result = ChantLastNoteLengthening.Apply(chant, new[] { Span(0, 16) }, Rule);
            Assert.Same(chant, result.Melody);
            Assert.Empty(result.LengthenedAt);
        }
    }

    [Fact]
    public void TheRuleOff_LengthensNothing_AndASecondTimeNothingMore()
    {
        var chant = Chant((0, 2), (2, 2), (4, 2), (6, 2), (10, 2), (12, 2), (14, 2));
        var phrases = new[] { Span(0, 16) };
        Assert.Empty(ChantLastNoteLengthening.Apply(chant, phrases, Rule with { CadenceFinalMedialRatio = 0 }).LengthenedAt);
        var once = ChantLastNoteLengthening.Apply(chant, phrases, Rule);
        Assert.Empty(ChantLastNoteLengthening.Apply(once.Melody, once.Phrases, Rule).LengthenedAt);
    }
}
