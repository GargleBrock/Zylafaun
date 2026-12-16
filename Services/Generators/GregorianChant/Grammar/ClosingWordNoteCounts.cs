using System;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D529 (2026-11-19). A CLOSING WORD (TERMINATION) TAKES ITS WHOLE NOTE COUNT FROM THE CORPUS'S
/// CLOSING WORDS OF ITS MODE AND OF ITS PLACE, not a walked approach of three notes in front of a
/// cadence cell of two or three.
/// <para>MEASURED (Cantus Database folder) as <see cref="BodyWordNoteCounts"/> was: antiphons, full
/// melodies with no gap, modes 1-8, not transposed, the antiphon proper alone (the Euouae cut off),
/// ending on the final, classed word by word by the word library's classifier
/// (<c>CorpusMorphemeKindClassifier</c>); the note count of every Termination word, by mode, in
/// two tables: the words inside the melody and the melody's last word. The two differ: inside the
/// melody 13.6% are a single note and 19.3% two notes; of the last words 5.3% and 26.8%. Words of
/// more than <see cref="MaxNotes"/> notes (2.0% of them) are left out: the generator holds every
/// word to ten notes at most. <c>ClosingWordNoteCountsTests</c> measures the counts again when the
/// corpus folder is present.</para>
/// <para>Before this ruling the Walker's closing words had 5.69 notes on average and 82.5% of them
/// five or six; the corpus's have 4.09, and a third of them are one or two notes.</para>
/// </summary>
public static class ClosingWordNoteCounts
{
    /// <summary>The longest word the tables hold, in notes.</summary>
    public const int MaxNotes = 10;

    /// <summary>Termination words INSIDE the melody by their note count (columns, 1 to
    /// <see cref="MaxNotes"/>), by mode (lines, modes 1 to 8).</summary>
    internal static readonly long[][] InsideTheMelody =
    [
        [338, 399, 344, 302, 260, 187, 131, 73, 69, 45], // mode 1
        [163, 185, 316, 120, 128, 77, 43, 14, 20, 13], // mode 2
        [28, 23, 14, 25, 27, 11, 14, 4, 5, 3], // mode 3
        [94, 125, 207, 150, 153, 88, 71, 54, 36, 31], // mode 4
        [34, 38, 135, 39, 42, 45, 21, 9, 6, 9], // mode 5
        [47, 101, 114, 75, 46, 54, 31, 23, 15, 11], // mode 6
        [79, 134, 100, 73, 96, 71, 43, 20, 16, 13], // mode 7
        [485, 892, 788, 778, 550, 394, 166, 92, 57, 19], // mode 8
    ];

    /// <summary>The melody's LAST word (a Termination) by its note count (columns, 1 to
    /// <see cref="MaxNotes"/>), by mode (lines, modes 1 to 8).</summary>
    internal static readonly long[][] TheMelodysLastWord =
    [
        [159, 1042, 280, 615, 806, 390, 150, 40, 23, 8], // mode 1
        [68, 274, 107, 198, 239, 92, 42, 14, 13, 5], // mode 2
        [38, 239, 88, 132, 211, 115, 56, 48, 17, 2], // mode 3
        [63, 430, 195, 211, 189, 140, 89, 66, 21, 7], // mode 4
        [15, 154, 75, 80, 77, 53, 42, 24, 8, 5], // mode 5
        [6, 153, 75, 85, 112, 188, 28, 15, 7, 0], // mode 6
        [132, 723, 396, 381, 426, 119, 44, 21, 10, 5], // mode 7
        [219, 1440, 515, 629, 1005, 423, 73, 34, 25, 17], // mode 8
    ];

    /// <summary>A note count for a closing word of <paramref name="mode"/>, drawn by the corpus's
    /// counts for its place (<paramref name="lastWordOfTheMelody"/>: the melody's last word, else
    /// a closing word inside the melody); null for a mode the tables do not hold.</summary>
    public static int? Draw(int mode, bool lastWordOfTheMelody, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var table = lastWordOfTheMelody ? TheMelodysLastWord : InsideTheMelody;
        if (mode < 1 || mode > table.Length) return null;
        var line = table[mode - 1];
        long total = 0;
        foreach (long c in line) total += c;
        if (total <= 0) return null;
        double u = rng.NextDouble() * total, sum = 0;
        for (int i = 0; i < line.Length; i++)
        {
            sum += line[i];
            if (u < sum) return i + 1;
        }
        return line.Length;
    }
}
