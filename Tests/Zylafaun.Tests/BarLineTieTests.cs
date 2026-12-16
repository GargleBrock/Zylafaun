using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// A note that crosses a bar line is stored as per-bar segments carrying tie flags,
/// and everything downstream depends on those flags: playback merges the chain into
/// one sounding note, the piano roll draws it as one rectangle, the notation export
/// draws the tie, and the cantus-firmus normalizer reads chains as single semibreves.
///
/// This has failed silently before — an earlier null-guard in <see cref="PieceAssembler"/>
/// dropped the tie because the parameterized ZyNote constructor left its duration record null,
/// and the symptom was a drone re-struck once per measure (his report 2026-07-08). It was
/// re-examined on 2026-08-06 when no tied notes could be found in a composition; the
/// machinery was correct that time (the piece simply had few bar-line crossings), but
/// nothing guarded it. This is that guard.
/// </summary>
public class BarLineTieTests
{
    private static readonly ulong Whole = ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static LastCompositionSnapshot SnapshotOf(params RetainedVoiceEvent[] events) =>
        new(ComposedAt: "test", AgentName: "test", Seed: 1,
            CantusFirmusName: null, CantusFirmusCommissioned: false,
            DissonanceMethodId: "test", IntervalTableId: "renaissance", TextureKeys: new List<string>(),
            DeployMessage: "test",
            Voices: new List<RetainedVoice> { new("V", events.ToList()) });

    private static List<ZyNote> NotesOf(LastCompositionSnapshot snapshot)
    {
        var built = PieceAssembler.AssembleSnapshot(snapshot, "test");
        Assert.NotNull(built);
        return built!.Composition.Measures
            .SelectMany(m => m.GetAllEvents())
            .OfType<ZyNote>()
            .OrderBy(n => n.AbsoluteStartTime)
            .ToList();
    }

    private static TieFlags TieOf(ZyNote n) => n.Tie;

    [Fact]
    public void ANoteCrossingOneBarLine_BecomesTwoSegmentsTiedRightThenLeft()
    {
        // A whole note starting half a bar in must span the bar line.
        var notes = NotesOf(SnapshotOf(
            new RetainedVoiceEvent(0, (long)(Whole / 2), 60),
            new RetainedVoiceEvent((long)(Whole / 2), (long)Whole, 62)));

        var crossing = notes.Where(n => n.MidiNoteNum == 62).ToList();
        Assert.Equal(2, crossing.Count);
        Assert.Equal(TieFlags.Right, TieOf(crossing[0]));
        Assert.Equal(TieFlags.Left, TieOf(crossing[1]));

        // The two segments together still last exactly one whole note.
        Assert.Equal(Whole, (crossing[0].MetricChronons ?? 0) + (crossing[1].MetricChronons ?? 0));
    }

    [Fact]
    public void ANoteInsideOneBar_CarriesNoTie()
    {
        var notes = NotesOf(SnapshotOf(new RetainedVoiceEvent(0, (long)(Whole / 2), 60)));

        Assert.Equal(TieFlags.None, TieOf(Assert.Single(notes)));
    }

    [Fact]
    public void EveryTiedSegmentCarriesItsTie()
    {
        // Until 2026-11-05 the tie lived in a separate duration record that the ZyNote
        // constructor left null, and a segment without one read as untied everywhere
        // downstream — the exact shape of the 2026-07-08 defect. The tie is now two
        // marks on the note itself; every segment of a crossing note must carry one.
        var notes = NotesOf(SnapshotOf(
            new RetainedVoiceEvent((long)(Whole / 2), (long)Whole, 62)));

        Assert.All(notes, n => Assert.NotEqual(TieFlags.None, n.Tie));
    }
}
