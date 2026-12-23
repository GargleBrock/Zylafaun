using System.Collections.Generic;
using System.Linq;
using SonoritySequence;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Services.Analysis.Cogency;
using Zylafaun.Services.Analysis.Context;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D598 (2026-12-22), step 2 of Design, etc\ROOT_IN_CONTEXT_PLAN.md: the reader that
/// gives, for a piece and a moment, the sounding notes, each marked chord tone or set aside.
/// The first two measures are the case that raised the plan (check 263, measure 14 beat 4):
/// E4 on two staves, the melody's C5 held, and a D5 that passes from E5 to C5.
/// </summary>
public class SonorityInContextTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    private static (Composition Piece, List<int> Channels) FourVoices()
    {
        var comp = new Composition(surfaceChannelCount: 4, initialMeasureCount: 4);
        var ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).Take(4).ToList();
        // Measure 1: the top staff's D5 passes on beat 4; measure 2: A minor.
        Add(comp, ch[0], 0, 0, 3, 76); Add(comp, ch[0], 0, 3, 1, 74); Add(comp, ch[0], 1, 0, 4, 72);
        Add(comp, ch[1], 0, 0, 4, 72); Add(comp, ch[1], 1, 0, 4, 69);
        Add(comp, ch[2], 0, 0, 4, 64); Add(comp, ch[2], 1, 0, 4, 64);
        Add(comp, ch[3], 0, 0, 4, 64); Add(comp, ch[3], 1, 0, 4, 57);
        // Measures 3 and 4: the top staff's C5 is tied over the bar line and is a fourth
        // over the lowest note on beat 1 of measure 4, then steps down to B4: a suspension.
        Add(comp, ch[0], 2, 0, 2, 67); Add(comp, ch[0], 2, 2, 2, 72, TieFlags.Right);
        Add(comp, ch[0], 3, 0, 2, 72, TieFlags.Left); Add(comp, ch[0], 3, 2, 2, 71);
        Add(comp, ch[1], 2, 0, 4, 64); Add(comp, ch[1], 3, 0, 4, 62);
        Add(comp, ch[2], 2, 0, 4, 60); Add(comp, ch[2], 3, 0, 4, 55);
        Add(comp, ch[3], 2, 0, 4, 48); Add(comp, ch[3], 3, 0, 4, 43);
        return (comp, ch);
    }

    private static void Add(Composition comp, int channel, int measure, int beat, int quarters, int pitch, TieFlags tie = TieFlags.None)
    {
        var m = comp.Measures[measure];
        m.GetChannelBar(channel)!.AddEvent(new ZyNote(
            startTime: (ulong)beat * Q, duration: (ulong)quarters * Q, pitch: pitch, velocity: 80,
            channel: channel, sourceKind: EventSourceKind.Generated)
        {
            AbsoluteStartTime = m.StartTime + (ulong)beat * Q,
            MetricChronons = (ulong)quarters * Q,
            Tie = tie,
        }, comp);
    }

    [Fact]
    public void APassingToneIsSetAside_AndTheHeldNoteItClashesWithStaysAChordTone()
    {
        var (comp, ch) = FourVoices();
        var piece = PieceInContext.Read(comp, ch);
        Assert.True(piece.ReadInContext);

        var beat4 = piece.At(3 * Q);
        Assert.Equal(new[] { 64, 64, 72, 74 }, beat4.AllPitches);
        Assert.Equal(new[] { 64, 64, 72 }, beat4.ChordTonePitches);
        var passing = Assert.Single(beat4.Notes, n => n.SetAside);
        Assert.Equal((ch[0], 74, NoteInContextKind.PassingTone), (passing.ChannelIndex, passing.MidiNoteNum, passing.Kind));
        Assert.All(beat4.Notes.Where(n => !n.SetAside), n => Assert.Equal(NoteInContextKind.ChordTone, n.Kind));

        var beat3 = piece.At(2 * Q);
        Assert.All(beat3.Notes, n => Assert.Equal(NoteInContextKind.ChordTone, n.Kind));

        var only = Assert.Single(piece.SetAsideNotes);
        Assert.Equal((74, 3 * Q, 4 * Q), (only.MidiNoteNum, only.StartChronon, only.EndChronon));
    }

    [Fact]
    public void ASuspensionIsNamedWhileItsDissonanceLasts_AndIsKept()
    {
        var (comp, ch) = FourVoices();
        var piece = PieceInContext.Read(comp, ch);

        var held = piece.At(12 * Q).Notes.Single(n => n.ChannelIndex == ch[0]);
        Assert.Equal(NoteInContextKind.Suspension, held.Kind);
        Assert.False(held.SetAside);
        Assert.Equal((10 * Q, 14 * Q), (held.StartChronon, held.EndChronon));   // the tied notes are one note
        Assert.Contains(72, piece.At(12 * Q).ChordTonePitches);

        Assert.Equal(NoteInContextKind.ChordTone, piece.At(10 * Q).Notes.Single(n => n.ChannelIndex == ch[0]).Kind);
        Assert.Equal(NoteInContextKind.ChordTone, piece.At(14 * Q).Notes.Single(n => n.ChannelIndex == ch[0]).Kind);
    }

    /// <summary>The reader and the Harmonic Flow Analysis window run one grammar: at the start of
    /// every event the window traces, the Hindemith root of the reader's chord tones is the
    /// Hindemith root the window reports for that event.</summary>
    [Fact]
    public void TheChordTonesAreTheNotesTheHarmonicFlowWindowReadsItsRootsFrom()
    {
        var (comp, ch) = FourVoices();
        var flow = HarmonicCogencyService.Measure(comp, ch, "Aeolian", finalPc: 9);
        var piece = PieceInContext.Read(comp, ch);

        Assert.NotEmpty(flow.Events);
        foreach (var e in flow.Events)
            Assert.Equal(e.HindemithRootPc, Classing.HindemithSounding(piece.At(e.StartChronon).ChordTonePitches.ToArray()).RootPc);
        // The measure with the passing tone is one event on C throughout: the D5 starts no new event.
        Assert.DoesNotContain(flow.Events, e => e.StartChronon == 3 * Q);
    }

    [Fact]
    public void AChannelThatSoundsTwoNotesAtOnce_IsReadFromTheNotesAlone()
    {
        var comp = new Composition(surfaceChannelCount: 2, initialMeasureCount: 1);
        var ch = comp.ChannelMetadata.Values.Where(c => c.IsSurface).OrderBy(c => c.ChannelIndex).Select(c => c.ChannelIndex).Take(2).ToList();
        Add(comp, ch[0], 0, 0, 4, 60);
        Add(comp, ch[1], 0, 0, 4, 67);
        // A second note over the first, put into the bar directly (the bar's own AddEvent keeps one line).
        comp.Measures[0].GetChannelBar(ch[0])!.AddEventDirect(new ZyNote(
            startTime: 2 * Q, duration: 2 * Q, pitch: 64, velocity: 80, channel: ch[0], sourceKind: EventSourceKind.Generated)
        {
            AbsoluteStartTime = comp.Measures[0].StartTime + 2 * Q,
            MetricChronons = 2 * Q,
        });

        var piece = PieceInContext.Read(comp, ch);
        Assert.False(piece.ReadInContext);
        Assert.Contains("two notes at once", piece.NotInContextReason);
        Assert.Empty(piece.SetAsideNotes);
        var moment = piece.At(2 * Q);
        Assert.False(moment.ReadInContext);
        Assert.Equal(new[] { 60, 64, 67 }, moment.AllPitches);
        Assert.Equal(moment.AllPitches, moment.ChordTonePitches);
    }
}
