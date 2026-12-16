using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests;

/// <summary>
/// A chord in a voice bar: that the bar takes one at all, and that it holds its channel
/// exclusively — his ruling of 2026-08-15, that a committed chord "must be exclusively on
/// the channel where the selected root resides."
/// </summary>
public class ChordInBarTests
{
    private const ulong Quarter = 480UL * 4;  // whatever the unit, all four tests use the same one

    private static ZyChord ChordAt(ulong start, ulong duration, params int[] pitches)
    {
        var chord = new ZyChord { StartTime = start, MetricChronons = duration };
        foreach (int p in pitches) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
        return chord;
    }

    private static ChannelBar_Voice NewBar() => new(channelIndex: 0, measureNumber: 0);

    [Fact]
    public void AVoiceBarTakesAChord()
    {
        var bar = NewBar();
        bar.AddEvent(ChordAt(0, Quarter, 60, 64, 67));

        var chord = Assert.Single(bar.Events.OfType<ZyChord>());
        Assert.Equal(3, chord.Notes.Count);
        Assert.Equal(ChannelEventMidi.Chord, chord.EventType);
    }

    /// <summary>
    /// The chord clears its own span on its channel, exactly as a note does — including the
    /// note that was selected as its root, which the chord now contains itself.
    /// </summary>
    [Fact]
    public void AChordClearsTheSpanItLandsOn()
    {
        var bar = NewBar();
        bar.AddEvent(new ZyNote(0UL, Quarter, 60, 80, 0));
        Assert.Single(bar.Events.OfType<ZyNote>());

        bar.AddEvent(ChordAt(0, Quarter, 60, 64, 67));

        Assert.Empty(bar.Events.OfType<ZyNote>());
        Assert.Single(bar.Events.OfType<ZyChord>());
    }

    /// <summary>
    /// A note dropped on the tail of a chord SHORTENS it. Before ZyChord was added to
    /// CloneEventWithRange this deleted the chord whole, the trim having no way to rebuild
    /// it — the kind of loss that shows up long after the click that caused it.
    /// </summary>
    [Fact]
    public void AChordWrittenOverIsShortenedNotDeleted()
    {
        var bar = NewBar();
        bar.AddEvent(ChordAt(0, Quarter * 2, 60, 64, 67));

        bar.AddEvent(new ZyNote(Quarter, Quarter, 72, 80, 0));

        var chord = Assert.Single(bar.Events.OfType<ZyChord>());
        Assert.Equal(Quarter, chord.MetricChronons);
        Assert.Equal(3, chord.Notes.Count);
        Assert.Equal(new[] { 60, 64, 67 }, chord.Notes.Select(n => n.MidiNoteNum).OrderBy(p => p).ToArray());
    }

    /// <summary>
    /// The guard names chords now, but it is still a guard: an event kind a voice bar does
    /// not read is refused loudly rather than stored to be misread later. (Context/meta
    /// markers are not in scope here — they route to base storage before the guard runs,
    /// deliberately, so that they can coexist with the notes they annotate.)
    /// </summary>
    [Fact]
    public void AnEventKindTheBarDoesNotReadIsStillRefused()
    {
        var bar = NewBar();
        Assert.Throws<System.ArgumentException>(
            () => bar.AddEvent(new ZyAMNote { StartTime = 0, MetricChronons = Quarter, MidiNoteNum = 60 }));
    }
}
