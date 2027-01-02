using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Models;
using Zylafaun.Models.Theory;
using Zylafaun.Services.Editing;
using Zylafaun.Services.Notation;

namespace Zylafaun.Services.Generators.Counterpoint.Figures;

/// <summary>
/// A figure as notes on a treble staff (ruling C204, twenty-second and thirty-fourth amendments): its notes for a picture of it; the
/// small piece of one staff the Figure window shows in the Notation, where the figure is written as a score is; and the figure such a
/// piece holds. Nothing here needs a window.
/// </summary>
public static class FigureOnStaff
{
    /// <summary>A note as it is written: its place in half spaces above the staff's bottom line (0: E4), its length in semiquavers, and
    /// whether it is tied to the next one.</summary>
    public sealed record Note(int Place, int Semiquavers, bool TiedOn = false);

    /// <summary>The middle line of the staff.</summary>
    public const int MiddlePlace = 4;

    /// <summary>The tempo a figure is played at, in crotchets a minute.</summary>
    public const int Tempo = 72;

    private const int Bar = 16, Crotchet = 4, FewestBars = 4, Velocity = 90;

    // The lengths one written note has, the longest first.
    private static readonly int[] WrittenLengths = { 16, 12, 8, 6, 4, 3, 2, 1 };

    private static readonly ulong Semiquaver = ChrononTime.CHRONONS_PER_SIXTEENTH_NOTE;

    /// <summary>A figure's notes about the middle of the staff. A length no single note has is written as tied notes.</summary>
    public static IReadOnlyList<Note> NotesOf(EnteredFigure figure)
    {
        var places = new List<int> { 0 };
        foreach (int move in figure.Moves) places.Add(places[^1] + move);
        int shift = MiddlePlace - (int)Math.Floor((places.Min() + places.Max()) / 2.0);
        var notes = new List<Note>();
        int at = figure.Offset;
        for (int i = 0; i < places.Count; i++)
        {
            int left = i < figure.Lengths.Length ? figure.Lengths[i] : figure.LastLength;
            while (left > 0)
            {
                int part = Part(at, left);
                left -= part;
                at += part;
                notes.Add(new Note(places[i] + shift, part, TiedOn: left > 0));
            }
        }
        return notes;
    }

    // The first written note of a length that begins there: all of it where one note has that length within the bar; otherwise up to
    // the next crotchet, and then the longest that fits.
    private static int Part(int at, int length)
    {
        int room = Math.Min(length, Bar - at % Bar);
        if (WrittenLengths.Contains(room)) return room;
        if (at % Crotchet != 0) return Crotchet - at % Crotchet;
        return WrittenLengths.First(l => l <= room);
    }

    /// <summary>A piece of one treble staff in four crotchets a bar, holding the figure, or no notes where there is none.</summary>
    public static Composition PieceOf(EnteredFigure? figure)
    {
        int length = figure is null ? 0 : figure.Offset + figure.Semiquavers + figure.LastLength;
        var piece = new Composition(surfaceChannelCount: 1, initialMeasureCount: Math.Max(FewestBars, (length + Bar - 1) / Bar)) { Tempo = Tempo };
        int channel = StaffOf(piece);
        var staff = piece.GetChannelMetadata(channel)!;
        staff.Name = "";
        staff.Parameters["ClefType"] = ClefType.TrebleG;
        if (figure is null) return piece;

        int at = figure.Offset;
        bool tiedFromBefore = false;
        foreach (var note in NotesOf(figure))
        {
            var written = NotePlacement.PlaceNote(piece.Measures, piece.ChannelCount, (ulong)at * Semiquaver,
                StaffPitchGeometry.DiatonicToMidi(StaffPitchGeometry.Diatonic(4, 2) + note.Place), (ulong)note.Semiquavers * Semiquaver, Velocity, channel);
            if (written is not null) written.Tie = (tiedFromBefore ? TieFlags.Left : TieFlags.None) | (note.TiedOn ? TieFlags.Right : TieFlags.None);
            tiedFromBefore = note.TiedOn;
            at += note.Semiquavers;
        }
        return piece;
    }

    /// <summary>The channel of the piece's one staff.</summary>
    public static int StaffOf(Composition piece) => piece.GetSurfaceChannelsByScoreOrder().First().ChannelIndex;

    /// <summary>
    /// The figure the piece's staff holds, under that name and at that place against the beat: the lengths of its notes, tied notes as one, and the steps from
    /// note to note as the staff shows them, a sharp or a flat counting as the step it stands on. In place of a figure, why the notes are
    /// none, in plain words. The rests before the first note and after the last say nothing, nor does where the figure begins in the bar.
    /// </summary>
    public static (EnteredFigure? Figure, string? WhatIsWrong) Read(Composition piece, string name,
        FigurePlacement placement = FigurePlacement.LastNoteFallsOnABeat)
    {
        int channel = StaffOf(piece);
        if (piece.Measures.Any(m => m.GetChannelBar(channel)?.Events.OfType<ZyChord>().Any() == true))
            return (null, "A figure is sung by one voice. This one holds a chord.");
        var written = NoteTies.OrderedNotesOnChannel(piece.Measures, channel);
        var lengths = new List<int>();
        var steps = new List<int>();
        ulong end = 0;
        for (int i = 0; i < written.Count;)
        {
            var tied = NoteTies.Chain(written[i], written);
            var (letter, octave, _) = StaffLetterMap.Resolve(piece, channel, written[i].AbsoluteStartTime).Place(written[i].MidiNoteNum, written[i].Accidental);
            steps.Add(StaffPitchGeometry.Diatonic(octave, letter));
            if (i > 0 && written[i].AbsoluteStartTime > end) return (null, "A figure has no rests between its notes. This one has.");
            if (i > 0 && written[i].AbsoluteStartTime < end) return (null, "A figure is sung by one voice. Two of these notes sound together.");
            ulong length = 0;
            foreach (var note in tied) length += note.MetricChronons ?? 0;
            end = written[i].AbsoluteStartTime + length;
            i += Math.Max(1, tied.Count);
            if (length % Semiquaver != 0) return (null, "A figure holds no triplets and no note shorter than a semiquaver. This one does.");
            lengths.Add((int)(length / Semiquaver));
        }
        return (new EnteredFigure(name.Trim(), lengths.SkipLast(1).ToArray(), steps.Zip(steps.Skip(1), (one, next) => next - one).ToArray(),
            lengths.Count > 0 ? lengths[^1] : Crotchet, placement), null);
    }

    /// <summary>Everything the staff holds that can be heard or seen, to tell whether anything was changed.</summary>
    public static string WrittenOn(Composition piece)
    {
        int channel = StaffOf(piece);
        var notes = piece.Measures.SelectMany(m => m.GetChannelBar(channel)?.Events ?? Enumerable.Empty<ChannelEvent>())
            .OrderBy(e => e.AbsoluteStartTime).Select(e => e switch
            {
                ZyNote n => $"{n.AbsoluteStartTime}+{n.MetricChronons}:{n.MidiNoteNum}{n.Accidental}{n.Tie}",
                ZyChord c => $"{c.AbsoluteStartTime}+{c.MetricChronons}:{string.Join('/', c.Notes.Select(n => n.MidiNoteNum))}",
                _ => "",
            });
        return string.Join(' ', notes.Where(n => n.Length > 0));
    }
}
