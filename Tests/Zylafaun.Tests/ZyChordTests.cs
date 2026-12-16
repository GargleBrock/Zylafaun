using System.Linq;
using Xunit;
using Zylafaun.Models;

namespace Zylafaun.Tests;

/// <summary>
/// ZyChord: the twelve-note cap, the deep copy, and the root-position reading — the
/// three things that would fail silently rather than loudly if they were wrong.
/// </summary>
public class ZyChordTests
{
    private static ZyNote Note(int midi, int velocity = 80) =>
        new() { MidiNoteNum = midi, Velocity = velocity };

    [Fact]
    public void IsAChannelEventAndSaysSo()
    {
        var chord = new ZyChord();
        Assert.IsAssignableFrom<ChannelEvent>(chord);
        Assert.Equal(ChannelEventMidi.Chord, chord.EventType);
    }

    [Fact]
    public void TakesTwelveNotesAndRefusesTheThirteenth()
    {
        var chord = new ZyChord();
        for (int i = 0; i < ZyChord.MaxNotes; i++)
            Assert.True(chord.AddNote(Note(60 + i)));

        Assert.Equal(12, chord.Notes.Count);
        Assert.False(chord.AddNote(Note(90)));
        Assert.Equal(12, chord.Notes.Count);
    }

    [Fact]
    public void RefusesNullAndTheSameNoteObjectTwice()
    {
        var chord = new ZyChord();
        var note = Note(60);

        Assert.False(chord.AddNote(null!));
        Assert.True(chord.AddNote(note));
        Assert.False(chord.AddNote(note));
        Assert.Single(chord.Notes);
    }

    /// <summary>
    /// The notes are the chord's own data, not references to events living in a bar, so a
    /// copy must not share them — an edit to one copy's velocity reaching the other is
    /// exactly the kind of fault that shows up far from its cause.
    /// </summary>
    [Fact]
    public void CloneCopiesTheNotesRatherThanSharingThem()
    {
        var chord = new ZyChord { RootMidiNoteNum = 60, Inversion = 1, RootStrength = 0.75, HarmonicTension = 2.5 };
        chord.AddNote(Note(64, velocity: 90));

        var copy = (ZyChord)chord.Clone();

        Assert.Equal(60, copy.RootMidiNoteNum);
        Assert.Equal(1, copy.Inversion);
        Assert.Equal(0.75, copy.RootStrength);
        Assert.Equal(2.5, copy.HarmonicTension);
        Assert.Single(copy.Notes);

        Assert.NotSame(chord.Notes[0], copy.Notes[0]);
        copy.Notes[0].Velocity = 20;
        Assert.Equal(90, chord.Notes[0].Velocity);
    }

    [Fact]
    public void BassNoteIsTheLowestSoundingNoteWhateverTheOrderAdded()
    {
        var chord = new ZyChord();
        chord.AddNote(Note(67));
        chord.AddNote(Note(60));
        chord.AddNote(Note(64));

        Assert.Equal(60, chord.BassNote!.MidiNoteNum);
    }

    /// <summary>
    /// Root position is read from the BASS against the root's pitch class, so a root an
    /// octave away from the sounding bass still counts, and a chord whose root does not
    /// sound in the bass does not.
    /// </summary>
    [Fact]
    public void RootPositionFollowsTheBassPitchClass()
    {
        var rootPosition = new ZyChord { RootMidiNoteNum = 48 };
        rootPosition.AddNote(Note(60));
        rootPosition.AddNote(Note(64));
        rootPosition.AddNote(Note(67));
        Assert.True(rootPosition.IsInRootPosition);

        var firstInversion = new ZyChord { RootMidiNoteNum = 60 };
        firstInversion.AddNote(Note(64));
        firstInversion.AddNote(Note(67));
        firstInversion.AddNote(Note(72));
        Assert.False(firstInversion.IsInRootPosition);

        var noRoot = new ZyChord();
        noRoot.AddNote(Note(60));
        Assert.False(noRoot.IsInRootPosition);
        Assert.Null(new ZyChord().BassNote);
    }

    [Fact]
    public void RemoveAndClearKeepTheReadingsAlone()
    {
        var chord = new ZyChord { RootMidiNoteNum = 60, Inversion = 0 };
        var note = Note(60);
        chord.AddNote(note);
        chord.AddNote(Note(64));

        Assert.True(chord.RemoveNote(note));
        Assert.False(chord.RemoveNote(note));
        Assert.Single(chord.Notes);

        chord.ClearNotes();
        Assert.Empty(chord.Notes);
        Assert.Equal(60, chord.RootMidiNoteNum);
        Assert.Equal(0, chord.Inversion);
    }
}
