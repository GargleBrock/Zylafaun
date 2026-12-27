using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Xunit;
using Zylafaun.Models;
using Zylafaun.Models.Curves;
using Zylafaun.Services.Midi;
using Zylafaun.Services.Playback;

namespace Zylafaun.Tests;

/// <summary>
/// D508 twelfth amendment (2026-12-25, his "when I click on the representation of the score, have
/// it play"): the phrase of the Cantus sounds in its own note values, at the tempo in force where
/// its section begins, with the voice of the piece that lies nearest to it.
/// </summary>
public class SoggettoPhrasePlayerTests
{
    private const ulong Q = ChrononTime.CHRONONS_PER_QUARTER_NOTE;

    [Fact]
    public void The_notes_keep_their_lengths_and_rests_and_begin_at_once()
    {
        var phrase = Phrase((8 * Q, 2 * Q, 57), (10 * Q, Q, 59), (12 * Q, 4 * Q, 60));
        var notes = SoggettoPhrasePlayer.NotesOf(phrase, piece: null);
        Assert.Equal(new[] { (0L, (long)(2 * Q), 57), ((long)(2 * Q), (long)(3 * Q), 59), ((long)(4 * Q), (long)(8 * Q), 60) },
            notes.Select(n => (n.Start, n.End, n.Pitch)));
        Assert.All(notes, n => Assert.Equal((0, 80), (n.Channel, n.Velocity)));
        Assert.Empty(SoggettoPhrasePlayer.NotesOf(Phrase(), piece: null));
    }

    [Fact]
    public void It_sounds_with_the_voice_that_lies_nearest_and_at_its_loudness()
    {
        var (piece, voices) = Piece((76, 100), (64, 90), (48, 70));
        foreach (var (pitch, voice, loudness) in new[] { (74, 0, 100), (62, 1, 90), (45, 2, 70) })
        {
            var note = Assert.Single(SoggettoPhrasePlayer.NotesOf(Phrase((0, Q, pitch)), piece));
            Assert.Equal((StaffMidiNumbers.SoundingChannelOf(piece, voices[voice]), loudness), (note.Channel, note.Velocity));
        }
    }

    /// <summary>D508 fifteenth amendment: a voice's own phrase sounds with that voice, wherever it lies.</summary>
    [Fact]
    public void A_voices_own_phrase_sounds_with_that_voice()
    {
        var (piece, voices) = Piece((76, 100), (64, 90), (48, 70));
        for (int v = 0; v < voices.Count; v++)
        {
            var phrase = new VoicePhraseNotation("Alto 1", voices[v], new[] { new NotatedNote(0, Q, 62) }, new HashSet<int>(), new[] { (0UL, 4 * Q, new TimeSignature(4, 4)) });
            var note = Assert.Single(SoggettoPhrasePlayer.NotesOf(phrase, piece));
            Assert.Equal((StaffMidiNumbers.SoundingChannelOf(piece, voices[v]), new[] { 100, 90, 70 }[v]), (note.Channel, note.Velocity));
        }
    }

    [Fact]
    public void A_note_its_instrument_does_not_have_goes_to_one_that_does_with_that_ones_settings()
    {
        var (piece, voices) = Piece((76, 80), (64, 80));
        piece.SetChannelExpression(voices[0], 70);
        piece.SetChannelExpression(voices[1], 100);
        var ranges = new MidiNoteRanges();
        ranges.Set(1, new MidiNoteRange(68, 90));
        ranges.Set(2, new MidiNoteRange(50, 67));
        var notes = SoggettoPhrasePlayer.NotesOf(Phrase((0, Q, 64), (Q, Q, 69), (2 * Q, Q, 60)), piece, new OutOfRangeNotePassing(ranges));
        Assert.All(notes, n => Assert.Equal(1, n.Channel));
        Assert.Equal(new[] { (1, 100), (0, 70), (1, 100) }, notes.Select(n => (n.MidiOutChannel, n.Expression)));
    }

    [Fact]
    public void The_tempo_is_the_one_in_force_where_the_section_begins()
    {
        Assert.Equal(120, SoggettoPhrasePlayer.TempoAt(null, 0));
        var piece = new Composition(surfaceChannelCount: 1, initialMeasureCount: 4) { Tempo = 72 };
        Assert.Equal(72, SoggettoPhrasePlayer.TempoAt(piece, 4 * Q), 0);

        Zylafaun.Views.PianoRollView.LayDefaultTempoCurve(piece);
        Assert.True(piece.TryGetFunctionCurve(piece.GetFoundationChannel()!.ChannelIndex, Composition.TempoCurveName, out var line));
        var curve = Assert.IsType<PiecewiseCurve>(line);
        curve.SetAnchor(0, new MeteredAnchor(curve.Anchors[0].Position, Composition.CurveYFromTempoBpm(60)));
        curve.SetAnchor(1, new MeteredAnchor(curve.Anchors[^1].Position, Composition.CurveYFromTempoBpm(120)));
        double atTheStart = SoggettoPhrasePlayer.TempoAt(piece, 0), later = SoggettoPhrasePlayer.TempoAt(piece, 8 * Q);
        Assert.Equal(60, atTheStart, 3);
        Assert.InRange(later, 61, 119);
    }

    [Fact]
    public void It_plays_to_its_end_and_no_more()
    {
        var sink = new Sink();
        var player = new SoggettoPhrasePlayer();
        // A note of a 32nd of a crotchet lasts under 16 thousandths of a second at 120.
        var phrase = Phrase((0, Q / 32, 57), (Q / 32, Q / 32, 59), (Q / 8, Q / 32, 60));
        player.Play(phrase, 0, piece: null, new[] { sink });
        Assert.True(player.IsPlaying(phrase));
        Assert.False(player.IsPlaying(Phrase((0, Q, 57))));
        Assert.Equal((phrase, 0), player.Sounding);
        Until(() => !player.IsPlaying(phrase));
        Assert.Equal(new[] { "on 57", "off 57", "on 59", "off 59", "on 60", "off 60" }, sink.Sent);
        Assert.Null(player.Sounding);
    }

    /// <summary>D508 thirteenth amendment: the note that sounds is told, each in its turn, and none
    /// in a rest. The notes and the rest last an eighth of a second each.</summary>
    [Fact]
    public void The_note_that_sounds_is_told_and_none_in_a_rest()
    {
        var player = new SoggettoPhrasePlayer();
        Assert.Null(player.Sounding);
        // It begins at bar 3 of the Cantus; the same pitch twice is two notes.
        ulong at = 8 * Q, e = Q / 4;
        var phrase = Phrase((at, e, 57), (at + e, e, 57), (at + 3 * e, e, 60));
        var told = new List<int?>();
        player.Play(phrase, 0, piece: null, Array.Empty<IPlaybackNoteSink>());
        Until(() =>
        {
            bool playing = player.IsPlaying(phrase);
            int? now = player.Sounding?.Note;
            if (playing && (told.Count == 0 || told[^1] != now)) told.Add(now);
            return !playing;
        });
        // The phrase may be seen a moment past its last note.
        Assert.Equal(new int?[] { 0, 1, null, 2 }, told.Take(4));
        Assert.Null(player.Sounding);
    }

    [Fact]
    public void Stopping_ends_the_note_that_sounds_and_another_phrase_takes_its_place()
    {
        var sink = new Sink();
        var player = new SoggettoPhrasePlayer();
        var (first, second) = (Phrase((0, 64 * Q, 57), (64 * Q, Q, 59)), Phrase((0, 64 * Q, 72)));
        player.Stop();
        player.Play(first, 0, piece: null, new[] { sink });
        Until(() => sink.Sent.Count == 1);
        player.Play(second, 0, piece: null, new[] { sink });
        Assert.False(player.IsPlaying(first));
        Assert.True(player.IsPlaying(second));
        Until(() => sink.Sent.Count == 3);
        player.Stop();
        Assert.False(player.IsPlaying(second));
        Assert.Equal(new[] { "on 57", "off 57", "on 72", "off 72" }, sink.Sent);
    }

    [Fact]
    public void A_voice_with_a_wheel_lane_has_its_wheel_as_the_section_begins()
    {
        var (piece, voices) = Piece((60, 80));
        piece.SetChannelAftertouch(voices[0], new ChannelAftertouch(AftertouchMessage.ModWheel));
        var curve = piece.NewModWheelCurve();
        curve.SetAnchor(0, new MeteredAnchor(curve.Anchors[0].Position, 0.0));
        curve.SetAnchor(1, new MeteredAnchor(curve.Anchors[1].Position, 1.0));
        piece.SetChannelModWheelCurve(voices[0], curve);
        var outside = new OutsideSink();
        var player = new SoggettoPhrasePlayer();
        var phrase = Phrase((0, Q / 32, 60));
        player.Play(phrase, 4 * Q, piece, new[] { outside });
        Until(() => !player.IsPlaying(phrase));
        // The middle of a rise from 0 to 127 over the piece's two bars.
        Assert.Equal(new[] { "expression 127", "wheel 64", "on 60", "off 60" }, outside.Sent);
    }

    private static SoggettoPhraseRecord Phrase(params (ulong Start, ulong Length, int Pitch)[] notes) => new()
    {
        Phrase = 1, LastPhrase = 1, SoggettoFirstNote = 1, SoggettoNoteCount = Math.Min(4, notes.Length),
        Notes = notes.Select(n => new CantusNoteRecord { Start = n.Start, Length = n.Length, Pitch = n.Pitch }).ToList(),
    };

    // Two bars of 4/4, each voice a semibreve in each, at one pitch and one loudness.
    private static (Composition Piece, List<int> Voices) Piece(params (int Pitch, int Velocity)[] voices)
    {
        var piece = new Composition(surfaceChannelCount: voices.Length, initialMeasureCount: 2);
        var channels = piece.GetSurfaceChannelsByScoreOrder().Where(StaffMidiNumbers.IsVoice).Select(md => md.ChannelIndex).ToList();
        for (int v = 0; v < voices.Length; v++)
            foreach (var measure in piece.Measures)
                measure.GetChannelBar(channels[v])!.AddEvent(
                    new ZyNote(0, 4 * Q, voices[v].Pitch, voices[v].Velocity, channels[v], EventSourceKind.Generated), piece);
        return (piece, channels);
    }

    private static void Until(Func<bool> done)
    {
        var watch = Stopwatch.StartNew();
        while (!done())
        {
            Assert.True(watch.ElapsedMilliseconds < 10_000, "waited ten seconds");
            Thread.Sleep(2);
        }
    }

    private class Sink : IPlaybackNoteSink
    {
        private readonly List<string> _sent = new();
        public List<string> Sent { get { lock (_sent) return _sent.ToList(); } }
        protected void Add(string what) { lock (_sent) _sent.Add(what); }
        public void NoteOn(int channel, int pitch, int velocity) => Add($"on {pitch}");
        public void NoteOff(int channel, int pitch) => Add($"off {pitch}");
        public void KeyPressure(int channel, int pitch, int pressure) { }
    }

    private sealed class OutsideSink : Sink, IExternalNoteSink
    {
        public void ModWheel(int channel, int value) => Add($"wheel {value}");
        public void Expression(int channel, int value) => Add($"expression {value}");
    }
}
