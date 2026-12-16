using System;
using System.Collections.Generic;

namespace Zylafaun.Views.Dialogs;

/// <summary>
/// One note the color window draws in its palette under Note Lanes: its place in the order
/// (0 = the first; the window gives the notes the channels' colors in turn by it), its left
/// edge and width in pixels, and its row counted up from the bottom row (0 = the bottom row).
/// </summary>
public readonly record struct PaletteNote(int Index, double Left, double Width, int RowFromBottom);

/// <summary>
/// The places of the notes the color window draws in its palette when the background button
/// reads Note Lanes: scattered at random (ruling D522 second amendment, his words 2026-11-22:
/// "The notes should really just be randomly distributed"; the first amendment's staircase
/// is withdrawn). No window is needed: the window draws what this returns.
/// <list type="bullet">
/// <item>Each note is a twelfth of the palette's width and one row high (kept from the first
/// amendment).</item>
/// <item>Each note takes a row and a left edge at random, the whole note inside the palette;
/// two notes in one row never overlap, as two notes of one key in the piano roll do not;
/// notes in different rows may sound together.</item>
/// <item>The same seed gives the same places, so the notes stay put while a color is picked.</item>
/// </list>
/// </summary>
public static class PaletteNoteScatter
{
    /// <summary>A note's length is this fraction of the palette's width (his "1/12").</summary>
    public const int NotesPerWidth = 12;

    /// <summary>How many notes are scattered: one for each of the 24 rows of today's palette
    /// on the average (session's choice).</summary>
    public const int NoteCount = 24;

    /// <summary>How many places are tried for one note before it is left out (a full row
    /// leaves no room).</summary>
    private const int TriesPerNote = 64;

    /// <summary>The whole rows that fit in a height; a part row at the edge is not counted.</summary>
    public static int RowsIn(double height, double rowHeight) =>
        height <= 0 || rowHeight <= 0 ? 0 : (int)Math.Floor(height / rowHeight + 1e-9);

    /// <summary>The notes for a palette of the given width and height and a lane row of the
    /// given height, scattered by <paramref name="seed"/>, in the order they are drawn.</summary>
    public static IReadOnlyList<PaletteNote> Layout(double width, double height, double rowHeight, int seed)
    {
        var notes = new List<PaletteNote>();
        int rows = RowsIn(height, rowHeight);
        if (width <= 0 || rows == 0) return notes;

        double noteWidth = width / NotesPerWidth;
        double room = Math.Max(0, width - noteWidth);
        var random = new Random(seed);
        var taken = new List<(double Left, double Right)>[rows];
        for (int r = 0; r < rows; r++) taken[r] = new();

        for (int n = 0; n < NoteCount; n++)
        {
            for (int attempt = 0; attempt < TriesPerNote; attempt++)
            {
                int row = random.Next(rows);
                double left = random.NextDouble() * room;
                double right = left + noteWidth;
                bool clash = false;
                foreach (var (l, r) in taken[row])
                    if (left < r && l < right) { clash = true; break; }
                if (clash) continue;

                taken[row].Add((left, right));
                notes.Add(new PaletteNote(notes.Count, left, noteWidth, row));
                break;
            }
        }
        return notes;
    }
}
