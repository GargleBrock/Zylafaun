using System.Collections.Generic;
using System.Linq;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests;

/// <summary>
/// D585 first amendment (his report 2026-12-23: "When Contact is running and I scrub the piano
/// roll, Zylaphon's internal voices play, not Konfakt's"): the cursor's drag sounds on the
/// destinations playback uses, and a destination outside the program is sent what playback
/// sends it.
/// </summary>
public class CursorDragSoundTests
{
    private static readonly ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    [Fact]
    public void WithOnlyMidiOut_TheNoteGoesThere_AndNotToTheEngine()
    {
        var (comp, voices) = Piece(1);
        var engine = new EngineSink();
        var outside = new OutsideSink();
        var notes = new[] { Note(voices[0], 60, 0, Q) };

        Drag(new CursorDragSound(new IPlaybackNoteSink[] { outside }, notes, comp), notes, 2 * Q);

        Assert.Equal(new[] { "expression 0 127", "on 0 60 80", "off 0 60" }, outside.Sent);
        Assert.Empty(engine.Sent);
    }

    [Fact]
    public void WithOnlyTheEngine_ItIsSentTheNotesAlone()
    {
        var (comp, voices) = Piece(2);
        var engine = new EngineSink();
        var notes = new[] { Note(voices[1], 64, 0, Q) };

        Drag(new CursorDragSound(new IPlaybackNoteSink[] { engine }, notes, comp), notes, 2 * Q);

        Assert.Equal(new[] { "on 1 64 80", "off 1 64" }, engine.Sent);
    }

    [Fact]
    public void WithNoDestination_NothingFails()
    {
        var (comp, voices) = Piece(1);
        var notes = new[] { Note(voices[0], 60, 0, Q) };
        Drag(new CursorDragSound(System.Array.Empty<IPlaybackNoteSink>(), notes, comp), notes, 2 * Q);
    }

    [Fact]
    public void AVoicesWheelAndExpression_AreSetBeforeItsNote()
    {
        var (comp, voices) = Piece(2);
        comp.SetChannelAftertouch(voices[0], new ChannelAftertouch(AftertouchMessage.ModWheel, 100));
        comp.SetChannelExpression(voices[0], 90);
        comp.SetChannelAftertouch(voices[1], new ChannelAftertouch(AftertouchMessage.Expression));
        comp.SetChannelExpression(voices[1], 100);
        var outside = new OutsideSink();
        var notes = new[] { Note(voices[0], 60, 0, Q), Note(voices[1], 55, 2 * Q, Q) };

        Drag(new CursorDragSound(new IPlaybackNoteSink[] { outside }, notes, comp), notes, 4 * Q);

        Assert.Equal(new[]
        {
            "expression 0 90", $"wheel 0 {ChannelAftertouch.InProportion(80, 100)}", "on 0 60 80", "off 0 60",
            $"expression 1 {ChannelAftertouch.InProportion(80, 100)}", "on 1 55 80", "off 1 55"
        }, outside.Sent);
    }

    [Fact]
    public void AWheelLane_MovesTheWheelWithTheCursor_AndTheNotesDoNot()
    {
        var (comp, voices) = Piece(1);
        comp.SetChannelAftertouch(voices[0], new ChannelAftertouch(AftertouchMessage.ModWheel));
        var lane = new PlaybackNoteScheduler.ModWheelLane(0, (long)Q, new[] { 20, 50, 50, 70 });
        var outside = new OutsideSink();
        var notes = new[] { Note(voices[0], 60, 0, 8 * Q) };

        var sound = new CursorDragSound(new IPlaybackNoteSink[] { outside }, notes, comp, modWheelLanes: new[] { lane });
        foreach (ulong at in new ulong[] { 0, 1, 2, 3, 9 }) sound.MoveWheelsTo((long)(at * Q));
        sound.Strike(new CursorDragAudition.Step(true, voices[0], 60, 80, 0));

        Assert.Equal(new[] { "wheel 0 20", "wheel 0 50", "wheel 0 70", "expression 0 127", "on 0 60 80" }, outside.Sent);
    }

    [Fact]
    public void ANoteItsOwnInstrumentDoesNotHave_GoesToOneThatDoes_AndTheEngineKeepsTheVoicesChannel()
    {
        var (comp, voices) = Piece(2);
        var ranges = new MidiNoteRanges();
        ranges.Set(1, new MidiNoteRange(60, 82));
        ranges.Set(2, new MidiNoteRange(40, 64));
        var engine = new EngineSink();
        var outside = new OutsideSink();
        // The lower voice stands above its instrument, in unison with a longer note of the upper.
        var notes = new[] { Note(voices[0], 70, 0, 4 * Q), Note(voices[1], 70, Q, Q) };

        Drag(new CursorDragSound(new IPlaybackNoteSink[] { engine, outside }, notes, comp, new OutOfRangeNotePassing(ranges)),
            notes, 5 * Q);

        Assert.Equal(new[] { "on 0 70 80", "on 1 70 80", "off 1 70", "off 0 70" }, engine.Sent);
        // The passed note's end does not end the upper voice's own.
        Assert.Equal(new[] { "expression 0 127", "on 0 70 80", "on 0 70 80", "off 0 70" }, outside.Sent);
    }

    [Fact]
    public void LettingGoInTheMiddleOfANote_EndsItWhereItSounds()
    {
        var (comp, voices) = Piece(1);
        var outside = new OutsideSink();
        var notes = new[] { Note(voices[0], 60, 0, 4 * Q), Note(voices[0], 64, 0, 4 * Q) };
        var sound = new CursorDragSound(new IPlaybackNoteSink[] { outside }, notes, comp);

        Drag(sound, notes, Q);
        Assert.DoesNotContain(outside.Sent, s => s.StartsWith("off"));
        sound.Silence();
        Assert.Equal(new[] { "off 0 60", "off 0 64" }, outside.Sent.Where(s => s.StartsWith("off")).OrderBy(s => s));

        int sent = outside.Sent.Count;
        sound.Silence();
        Assert.Equal(sent, outside.Sent.Count);
    }

    [Fact]
    public void AnAssetsNotes_SoundOnTheirOwnChannels()
    {
        var engine = new EngineSink();
        var notes = new[] { Note(3, 60, 0, Q) };
        Drag(new CursorDragSound(new IPlaybackNoteSink[] { engine }, notes, composition: null), notes, 2 * Q);
        Assert.Equal(new[] { "on 3 60 80", "off 3 60" }, engine.Sent);
    }

    // The cursor moved from the start to `to`, a seventh of a quarter note at a time, as the
    // roll moves it.
    private static void Drag(CursorDragSound sound, IReadOnlyList<ZyNote> notes, ulong to)
    {
        var held = new HashSet<(int Channel, int Pitch, long Start)>();
        double move = Q / 7.0;
        for (double at = 0; at < to; at += move)
        {
            double next = System.Math.Min(to, at + move);
            var steps = CursorDragAudition.StepsCrossed(notes, at, next, held);
            sound.MoveWheelsTo((long)next);
            foreach (var step in steps)
                if (step.IsAttack) sound.Strike(step);
                else sound.Release(step);
        }
    }

    private static (Composition Piece, List<int> Voices) Piece(int voices)
    {
        var comp = new Composition(surfaceChannelCount: voices, initialMeasureCount: 2);
        return (comp, comp.GetSurfaceChannelsByScoreOrder().Where(StaffMidiNumbers.IsVoice)
            .Select(md => md.ChannelIndex).ToList());
    }

    private static ZyNote Note(int channel, int pitch, ulong start, ulong length)
        => new(start, length, pitch, velocity: 80, channel: channel, EventSourceKind.Generated) { AbsoluteStartTime = start };

    private class EngineSink : IPlaybackNoteSink
    {
        public List<string> Sent { get; } = new();
        public void NoteOn(int channel, int pitch, int velocity) => Sent.Add($"on {channel} {pitch} {velocity}");
        public void NoteOff(int channel, int pitch) => Sent.Add($"off {channel} {pitch}");
        public void KeyPressure(int channel, int pitch, int pressure) => Sent.Add($"pressure {channel} {pitch} {pressure}");
    }

    private sealed class OutsideSink : EngineSink, IExternalNoteSink
    {
        public void ModWheel(int channel, int value) => Sent.Add($"wheel {channel} {value}");
        public void Expression(int channel, int value) => Sent.Add($"expression {channel} {value}");
    }
}
