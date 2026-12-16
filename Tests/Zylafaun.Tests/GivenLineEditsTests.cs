using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C124 (2026-11-08): the user's own change to the cantus — a note of its
/// staff dragged in the Notation tab — is read back from the score as a change to
/// the given line, against the line the run used. Untouched notes read as no change.
/// </summary>
public class GivenLineEditsTests
{
    private static readonly long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static (AssembledMultiPiece Built, IReadOnlyList<VoiceEvent> CantusUsed) Piece()
    {
        var cantus = new List<RetainedVoiceEvent>
        {
            new(0, Whole, 62), new(Whole, Whole, 64), new(2 * Whole, Whole, 65), new(3 * Whole, Whole, 62),
        };
        var voice = new List<RetainedVoiceEvent> { new(0, Whole, 69), new(Whole, Whole, 71), new(2 * Whole, 2 * Whole, 69) };
        var snapshot = new LastCompositionSnapshot(ComposedAt: "test", AgentName: "test", Seed: 1,
            CantusFirmusName: null, CantusFirmusCommissioned: false,
            DissonanceMethodId: "test", IntervalTableId: "renaissance", TextureKeys: new List<string>(),
            DeployMessage: "test",
            Voices: new List<RetainedVoice> { new("Cantus", cantus), new("V", voice) });
        var built = PieceAssembler.AssembleSnapshot(snapshot, "test");
        Assert.NotNull(built);
        Assert.True(built!.CfChannelIndex >= 0);
        return (built, cantus.Select(e => new VoiceEvent(e.Start, e.Length, e.Pitch)).ToList());
    }

    private static ZyNote CantusNoteAt(AssembledMultiPiece built, long start)
        => built.Composition.Measures
            .Select(m => m.GetChannelBar(built.CfChannelIndex))
            .Where(b => b != null)
            .SelectMany(b => b!.Events.OfType<ZyNote>())
            .First(n => (long)n.AbsoluteStartTime == start);

    [Fact]
    public void AnUntouchedScore_ReadsAsNoChange()
    {
        var (built, used) = Piece();
        Assert.Empty(GivenLineEdits.Read(built, used, "V"));
    }

    [Fact]
    public void AMovedCantusNote_ReadsAsAChangeToThatNote()
    {
        var (built, used) = Piece();
        CantusNoteAt(built, Whole).MidiNoteNum = 65;   // the second note, E4 → F4

        var change = Assert.Single(GivenLineEdits.Read(built, used, "V"));
        Assert.Equal(2, change.NoteNumber);
        Assert.Equal(64, change.FromPitch);
        Assert.Equal(65, change.ToPitch);
        Assert.Equal(Whole, change.StartChronons);
        Assert.Equal("V", change.StuckVoiceName);
    }

    [Fact]
    public void SeveralMovedNotes_ReadInTheLinesOrder_AndAMovedFreeVoiceNoteIsNotRead()
    {
        var (built, used) = Piece();
        CantusNoteAt(built, 3 * Whole).MidiNoteNum = 60;
        CantusNoteAt(built, 0).MidiNoteNum = 64;
        // A note of the free voice moved by hand is not a change to the given line.
        var free = built.Composition.Measures
            .Select(m => m.GetChannelBar(built.VoiceChannelIndices[0]))
            .Where(b => b != null)
            .SelectMany(b => b!.Events.OfType<ZyNote>())
            .First();
        free.MidiNoteNum += 2;

        var changes = GivenLineEdits.Read(built, used, "V");
        Assert.Equal(2, changes.Count);
        Assert.Equal((1, 62, 64), (changes[0].NoteNumber, changes[0].FromPitch, changes[0].ToPitch));
        Assert.Equal((4, 62, 60), (changes[1].NoteNumber, changes[1].FromPitch, changes[1].ToPitch));
    }
}
