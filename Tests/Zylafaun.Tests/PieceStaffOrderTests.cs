using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;

namespace Zylafaun.Tests;

/// <summary>
/// A generated piece's parts take the staves by their place, highest on Soprano down to
/// lowest on Bass (his order 2026-11-07, on an audit whose Soprano staff carried the
/// chant sung as the tenor, in the bass clef: "That's just crazy"). Until then the
/// cantus always took the first staff and the composed voices followed in the order
/// the engine wrote them.
/// </summary>
public class PieceStaffOrderTests
{
    private static readonly long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static RetainedVoice Part(string name, int pitch) =>
        new(name, new List<RetainedVoiceEvent>
        {
            new(0, Whole, pitch),
            new(Whole, Whole, pitch + 2),
        });

    private static AssembledMultiPiece Assembled(params RetainedVoice[] voices)
    {
        var snapshot = new LastCompositionSnapshot(ComposedAt: "test", AgentName: "test", Seed: 1,
            CantusFirmusName: null, CantusFirmusCommissioned: false,
            DissonanceMethodId: "test", IntervalTableId: "renaissance", TextureKeys: new List<string>(),
            DeployMessage: "test", Voices: voices.ToList());
        var built = PieceAssembler.AssembleSnapshot(snapshot, "test");
        Assert.NotNull(built);
        return built!;
    }

    private static string StaffOf(AssembledMultiPiece piece, int channel) =>
        piece.Composition.GetChannelMetadata(channel)!.Name;

    [Fact]
    public void AChantSungAsTheTenor_StandsOnTheTenorStaff_AndEachVoiceOnItsOwnPlace()
    {
        // The snapshot's first voice is the cantus (D3); the composed voices come in
        // the engine's order, not their register's.
        var piece = Assembled(
            Part("Cantus", 50),
            Part("Free voice 1 (above)", 62),
            Part("Free voice 2 (above)", 72),
            Part("Free voice 1 (below)", 43));

        Assert.Equal("Tenor", StaffOf(piece, piece.CfChannelIndex));
        Assert.Equal("Alto", StaffOf(piece, piece.VoiceChannelIndices[0]));
        Assert.Equal("Soprano", StaffOf(piece, piece.VoiceChannelIndices[1]));
        Assert.Equal("Bass", StaffOf(piece, piece.VoiceChannelIndices[2]));
    }

    [Fact]
    public void EachStaffCarriesThePartPlacedOnIt()
    {
        var piece = Assembled(Part("Cantus", 50), Part("High", 72));

        var top = piece.Composition.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;
        Assert.Equal(top, piece.VoiceChannelIndices[0]);
        Assert.All(piece.PlaybackNotes.Where(n => n.Channel == piece.CfChannelIndex),
            n => Assert.InRange(n.MidiNoteNum, 50, 52));
        Assert.All(piece.PlaybackNotes.Where(n => n.Channel == top),
            n => Assert.InRange(n.MidiNoteNum, 72, 74));
    }
}
