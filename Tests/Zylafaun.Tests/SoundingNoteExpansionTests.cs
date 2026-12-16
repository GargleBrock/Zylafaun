using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests;

/// <summary>
/// ISS-159: the gather every playing, counting and exporting path runs on. A committed
/// chord is a sibling of <see cref="ZyNote"/>, not a kind of one, so an
/// <c>OfType&lt;ZyNote&gt;()</c> gather counted it as nothing — it did not sound, it did
/// not export, and a channel carrying only chords read as empty. These tests hold the
/// expansion to the three things the fix depends on: the tones come out, they come out
/// carrying the CHORD's timing, and nothing the chord owns is written to on the way.
/// </summary>
public class SoundingNoteExpansionTests
{
    private const ulong Quarter = 480UL * 4;

    private static ZyChord ChordAt(ulong start, ulong duration, int channel, params int[] pitches)
    {
        var chord = new ZyChord { StartTime = start, MetricChronons = duration, Channel = channel };
        foreach (int p in pitches) chord.AddNote(new ZyNote { MidiNoteNum = p, Velocity = 80 });
        return chord;
    }

    private static ChannelBar_Voice NewBar() => new(channelIndex: 0, measureNumber: 0);

    [Fact]
    public void APlainNoteComesThroughAsItself()
    {
        var note = new ZyNote(0UL, Quarter, 60, 80, 0);
        var bar = NewBar();
        bar.AddEvent(note);

        var sounding = bar.Events.SoundingNotes().ToList();

        Assert.Same(note, Assert.Single(sounding));
    }

    [Fact]
    public void AChordYieldsEveryToneItHolds()
    {
        var bar = NewBar();
        bar.AddEvent(ChordAt(0, Quarter, 0, 60, 64, 67));

        var pitches = bar.Events.SoundingNotes().Select(n => n.MidiNoteNum).OrderBy(p => p).ToArray();

        Assert.Equal(new[] { 60, 64, 67 }, pitches);
    }

    /// <summary>
    /// The whole point of the expansion: a consumer reads a note's start and length to know
    /// when it sounds, and for a chord tone both live on the chord. The contained notes were
    /// built with no timing of their own, so without the stamp every tone would arrive at
    /// chronon 0 with no duration and playback would skip it as it did before the fix.
    /// </summary>
    [Fact]
    public void AChordsTonesCarryTheChordsOwnTimingAndChannel()
    {
        var bar = NewBar();
        var chord = ChordAt(Quarter, Quarter * 2, 0, 60, 64, 67);
        bar.AddEvent(chord);

        foreach (var tone in bar.Events.SoundingNotes())
        {
            Assert.Equal(chord.StartTime, tone.StartTime);
            Assert.Equal(chord.AbsoluteStartTime, tone.AbsoluteStartTime);
            Assert.Equal(chord.MetricChronons, tone.MetricChronons);
            Assert.Equal(chord.Channel, tone.Channel);
        }
    }

    /// <summary>
    /// The tones handed back are CLONES. Stamping the chord's own notes in place would write
    /// the chord's timing into its stored data during what is only a read, and a caller that
    /// then edited one would be editing the composition.
    /// </summary>
    [Fact]
    public void TheChordsOwnNotesAreNotTouchedByTheGather()
    {
        var bar = NewBar();
        var chord = ChordAt(Quarter, Quarter * 2, 0, 60, 64, 67);
        bar.AddEvent(chord);

        var before = chord.Notes
            .Select(n => (n.StartTime, n.AbsoluteStartTime, n.MetricChronons, n.Channel))
            .ToList();

        var sounding = bar.Events.SoundingNotes().ToList();

        for (int i = 0; i < chord.Notes.Count; i++)
        {
            var held = chord.Notes[i];
            Assert.DoesNotContain(sounding, s => ReferenceEquals(s, held));
            Assert.Equal(before[i], (held.StartTime, held.AbsoluteStartTime, held.MetricChronons, held.Channel));
        }
    }

    [Fact]
    public void VelocityAndSpellingTravelWithTheTone()
    {
        var chord = new ZyChord { StartTime = 0, MetricChronons = Quarter, Channel = 3 };
        chord.AddNote(new ZyNote { MidiNoteNum = 61, Velocity = 42, Accidental = Accidental.Flat });
        var bar = NewBar();
        bar.AddEvent(chord);

        var tone = Assert.Single(bar.Events.SoundingNotes());

        Assert.Equal(42, tone.Velocity);
        Assert.Equal(Accidental.Flat, tone.Accidental);
    }

    [Fact]
    public void RestsAndArtifactsAreNotSoundingNotes()
    {
        var bar = NewBar();
        bar.AddEvent(new ZyRest { StartTime = 0, MetricChronons = Quarter });

        Assert.Empty(bar.Events.SoundingNotes());
    }

    /// <summary>
    /// The second face of ISS-159, his report 2026-08-15: a chord committed in the
    /// WORKSPACE timeline rendered, selected and moved, but played silence. Every
    /// playback path branches on workspace mode FIRST and gathered through
    /// GetAllNotes(), which is events-in-the-bar only — so the composition-side
    /// expansion never ran. GetSoundingNotes() is the workspace's sounding gather;
    /// this pins that a chord in a workspace bar comes through it, tones at the
    /// chord's own time, and that GetAllNotes() stays events-only for the callers
    /// that select and edit.
    /// </summary>
    [Fact]
    public void AChordInAWorkspaceBarSoundsThroughGetSoundingNotes()
    {
        var workspace = new InputWorkspace(measureCount: 2, ticksPerQuarterNote: 480);
        var measure = workspace.Measures[0];
        var chord = ChordAt(0, Quarter, 0, 60, 64, 67);
        measure.GetChannelBar(0).AddEvent(chord);

        var sounding = workspace.GetSoundingNotes().ToList();

        Assert.Equal(new[] { 60, 64, 67 },
            sounding.Select(n => n.MidiNoteNum).OrderBy(p => p).ToArray());
        Assert.All(sounding, n => Assert.Equal(chord.AbsoluteStartTime, n.AbsoluteStartTime));
        Assert.All(sounding, n => Assert.Equal(chord.MetricChronons, n.MetricChronons));

        // The events-only gather keeps its meaning: the chord is not a note in a bar.
        Assert.Empty(workspace.GetAllNotes());
    }
}
