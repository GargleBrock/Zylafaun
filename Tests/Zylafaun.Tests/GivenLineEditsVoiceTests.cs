using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Composing;
using Zylafaun.Services.Generators.Counterpoint;
using Zylafaun.Services.Generators.Counterpoint.JointVoiceSearch;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling C124 first and second amendments (2026-11-08): a composed voice changed by
/// the user in the score — a note moved, a rest turned into a note, a note removed —
/// is read back with the spans changed; an untouched voice, a note tied across a bar
/// line included, reads as unchanged. The composer then makes the given notes those
/// spans touch the user's.
/// </summary>
public class GivenLineEditsVoiceTests
{
    private static readonly long Whole = (long)ChrononTime.CHRONONS_PER_WHOLE_NOTE;

    private static (AssembledMultiPiece Built, MultiVoicePiece Piece) Piece()
    {
        var cantus = new List<RetainedVoiceEvent> { new(0, Whole, 62), new(Whole, Whole, 64), new(2 * Whole, Whole, 65), new(3 * Whole, Whole, 62) };
        // The upper voice holds a note across the bar line from bar 2 into bar 3.
        var upper = new List<RetainedVoiceEvent> { new(0, Whole, 69), new(Whole, Whole / 2, 71), new(Whole + Whole / 2, Whole, 72), new(3 * Whole, Whole, 69) };
        // The lower voice rests in bar 3.
        var lower = new List<RetainedVoiceEvent> { new(0, Whole, 50), new(Whole, Whole, 52), new(3 * Whole, Whole, 50) };
        var snapshot = new LastCompositionSnapshot(ComposedAt: "test", AgentName: "test", Seed: 1,
            CantusFirmusName: null, CantusFirmusCommissioned: false,
            DissonanceMethodId: "test", IntervalTableId: "renaissance", TextureKeys: new List<string>(),
            DeployMessage: "test",
            Voices: new List<RetainedVoice> { new("Cantus", cantus), new("Upper", upper), new("Lower", lower) });
        var built = PieceAssembler.AssembleSnapshot(snapshot, "test");
        Assert.NotNull(built);
        static List<VoiceEvent> Events(List<RetainedVoiceEvent> v)
            => v.Select(e => new VoiceEvent(e.Start, e.Length, e.Pitch)).ToList();
        var piece = new MultiVoicePiece(
            Events(cantus),
            new List<ComposedVoice>
            {
                new("Upper", true, 1, Events(upper), new List<IReadOnlyList<VoiceEvent>>(), new List<RuleViolation>()),
                new("Lower", false, 1, Events(lower), new List<IReadOnlyList<VoiceEvent>>(), new List<RuleViolation>()),
            },
            new ModeContext(62, System.Collections.Immutable.ImmutableArray.Create(0, 2, 4, 5, 7, 9, 11), true),
            new DeepStructureNode(),
            new List<InterVoiceStrain>());
        return (built!, piece);
    }

    private static List<ZyNote> Notes(AssembledMultiPiece built, int channel)
        => built.Composition.Measures
            .Select(m => m.GetChannelBar(channel))
            .Where(b => b != null)
            .SelectMany(b => b!.Events.OfType<ZyNote>())
            .OrderBy(n => n.AbsoluteStartTime)
            .ToList();

    [Fact]
    public void AnUntouchedScore_ReadsUnchanged_ATiedNoteAsOne()
    {
        var (built, piece) = Piece();
        var voices = GivenLineEdits.ReadVoices(built, piece);
        Assert.Equal(2, voices.Count);
        Assert.All(voices, v => Assert.Empty(v.ChangedSpans));
        Assert.Contains(voices[0].ScoreEvents, e => e.StartChronons == Whole + Whole / 2 && e.LengthChronons == Whole && e.Pitch == 72);
    }

    [Fact]
    public void AMovedNote_ReadsAsAChangedSpan_OnlyInItsVoice()
    {
        var (built, piece) = Piece();
        Notes(built, built.VoiceChannelIndices[1]).First(n => (long)n.AbsoluteStartTime == Whole).MidiNoteNum = 53;
        var voices = GivenLineEdits.ReadVoices(built, piece);
        Assert.Empty(voices[0].ChangedSpans);
        Assert.Contains(voices[1].ChangedSpans, s => s.Start == Whole && s.End == 2 * Whole);
    }

    [Fact]
    public void TheComposerOwnsEveryGivenNoteAChangeOrAUserNoteReaches()
    {
        // A change in bar 2 of the upper voice: its note tied into bar 3 makes bar 3 the
        // user's too, and the notes there are taken as the user left them.
        var cantus = new List<VoiceEvent> { new(0, Whole, 62), new(Whole, Whole, 64), new(2 * Whole, Whole, 65), new(3 * Whole, Whole, 62) };
        var score = new List<VoiceEvent> { new(0, Whole, 69), new(Whole, Whole / 2, 71), new(Whole + Whole / 2, Whole, 74), new(3 * Whole, Whole, 69) };
        var notes = new UserVoiceNotes(0, score, new List<(long, long)> { (Whole + Whole / 2, 2 * Whole + Whole / 2) });
        var (owned, events) = Zylafaun.Services.Composing.MultiVoiceComposer.UserOwnedGivens(notes, cantus);
        Assert.Equal(new[] { 1, 2 }, owned.OrderBy(g => g).ToArray());
        Assert.Equal(new long[] { Whole, Whole + Whole / 2 }, events.Select(e => e.StartChronons).ToArray());
    }
}
