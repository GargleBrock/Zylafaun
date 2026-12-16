using System.Collections.Immutable;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Resources.Melodies;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.GregorianChant;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C12 fourth amendment (2026-11-13): a chosen cantus firmus keeps its rhythm as
/// written; notes shorter than a quaver are treated by one of his four choices.
/// </summary>
public class CantusFirmusAsWrittenTests
{
    // One sixteenth note; a quaver is 2, a crotchet 4.
    private const long S = (long)(ChrononTime.CHRONONS_PER_WHOLE_NOTE / 16);

    private static MelodyAsset Melody(long total, params (long Start, long Length, int Pitch)[] notes)
    {
        var bar = new ChannelBar_Voice(channelIndex: 0, measureNumber: 1);
        foreach (var (start, length, pitch) in notes)
            bar.AddEventDirect(new ZyNote((ulong)(start * S), (ulong)(length * S), pitch,
                velocity: 90, channel: 0, sourceKind: EventSourceKind.User)
            {
                AbsoluteStartTime = (ulong)(start * S),
                MetricChronons = (ulong)(length * S),
            });
        return new MelodyAsset
        {
            Bars = ImmutableArray.Create<ChannelBar>(bar),
            BarKind = SurfaceBarKind.Metric,
            ChannelKey = 0,
            ResourceNameId = "test melody",
            TotalChronons = (ulong)(total * S),
        };
    }

    // C crotchet, D and E sixteenths, F crotchet, a crotchet rest, G sixteenth, A crotchet.
    private static MelodyAsset WithShortNotes() => Melody(20,
        (0, 4, 60), (4, 1, 62), (5, 1, 64), (6, 4, 65), (14, 1, 67), (15, 4, 69));

    private static (long Start, long Length, int Pitch)[] NotesOf(MelodyAsset melody) =>
        MultiVoiceComposer.ReadCfEvents(melody)
            .Select(e => (e.StartChronons / S, e.LengthChronons / S, e.Pitch)).ToArray();

    [Fact]
    public void AMelodyWithNoShortNote_KeepsEveryNoteWhereItStands()
    {
        var melody = Melody(16, (0, 2, 62), (2, 2, 64), (4, 4, 65), (12, 4, 62));
        Assert.Equal(0, CantusFirmusAsWritten.ShortNoteCount(melody));
        var kept = CantusFirmusAsWritten.Keep(melody);
        Assert.Equal(new[] { (0L, 2L, 62), (2L, 2L, 64), (4L, 4L, 65), (12L, 4L, 62) }, NotesOf(kept.Melody));
        Assert.Equal((ulong)(16 * S), kept.Melody.TotalChronons);
        Assert.Empty(kept.EmptyStretches);
        Assert.Null(kept.Melody.Recipe);
    }

    [Fact]
    public void ShortNotesAreCounted_AndATreatmentMustBeNamed()
    {
        Assert.Equal(3, CantusFirmusAsWritten.ShortNoteCount(WithShortNotes()));
        Assert.Throws<System.ArgumentException>(() => CantusFirmusAsWritten.Keep(WithShortNotes()));
    }

    [Fact]
    public void RemoveAndCloseUp_MovesTheLaterNotesBack_AndShortensTheMelody()
    {
        var kept = CantusFirmusAsWritten.Keep(WithShortNotes(), ShortCantusNoteTreatment.RemoveAndCloseUp);
        Assert.Equal(new[] { (0L, 4L, 60), (4L, 4L, 65), (12L, 4L, 69) }, NotesOf(kept.Melody));
        Assert.Equal((ulong)(17 * S), kept.Melody.TotalChronons);
    }

    [Fact]
    public void LengthenWholeMelody_KeepsEveryNote_TheShortestBecomingAQuaver()
    {
        var kept = CantusFirmusAsWritten.Keep(WithShortNotes(), ShortCantusNoteTreatment.LengthenWholeMelody);
        Assert.Equal(
            new[] { (0L, 8L, 60), (8L, 2L, 62), (10L, 2L, 64), (12L, 8L, 65), (28L, 2L, 67), (30L, 8L, 69) },
            NotesOf(kept.Melody));
        Assert.Equal((ulong)(40 * S), kept.Melody.TotalChronons);
    }

    [Fact]
    public void AbsorbIntoNeighbours_SplitsARunInHalf_AndGivesAllToTheOneNeighbourBesideARest()
    {
        var kept = CantusFirmusAsWritten.Keep(WithShortNotes(), ShortCantusNoteTreatment.AbsorbIntoNeighbours);
        // D and E: half to the C before, half to the F after. G follows a rest: all to the A after.
        Assert.Equal(new[] { (0L, 5L, 60), (5L, 5L, 65), (14L, 5L, 69) }, NotesOf(kept.Melody));
        Assert.Equal((ulong)(20 * S), kept.Melody.TotalChronons);
    }

    [Fact]
    public void AbsorbIntoNeighbours_BeforeARest_AllGoesToTheNoteBefore()
    {
        var melody = Melody(12, (0, 4, 60), (4, 1, 62), (8, 4, 64));
        var kept = CantusFirmusAsWritten.Keep(melody, ShortCantusNoteTreatment.AbsorbIntoNeighbours);
        Assert.Equal(new[] { (0L, 5L, 60), (8L, 4L, 64) }, NotesOf(kept.Melody));
    }

    [Fact]
    public void LeaveEmptyForTheUser_RemovesTheShortNotes_AndNamesTheEmptyStretches()
    {
        var kept = CantusFirmusAsWritten.Keep(WithShortNotes(), ShortCantusNoteTreatment.LeaveEmptyForTheUser);
        Assert.Equal(new[] { (0L, 4L, 60), (6L, 4L, 65), (15L, 4L, 69) }, NotesOf(kept.Melody));
        Assert.Equal(new[] { (4 * S, 6 * S), (14 * S, 15 * S) }, kept.EmptyStretches);
    }
}
