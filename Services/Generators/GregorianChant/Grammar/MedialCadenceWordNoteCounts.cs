using System;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D530 (2026-11-19). A MEDIAL CADENCE WORD (MEDIATIO) TAKES ITS WHOLE NOTE COUNT FROM THE
/// CORPUS'S MEDIAL CADENCE WORDS OF ITS MODE, not a walked approach of three notes in front of a
/// cadence cell of two or three.
/// <para>MEASURED (Cantus Database folder) as <see cref="ClosingWordNoteCounts"/> was: antiphons,
/// full melodies with no gap, modes 1-8, not transposed, the antiphon proper alone (the Euouae cut
/// off), ending on the final, classed word by word by the word library's classifier
/// (<c>CorpusMorphemeKindClassifier</c>); the note count of every Mediatio word, by mode. Every
/// such word stands inside the melody, so there is one table, not two. Words of more than
/// <see cref="MaxNotes"/> notes (1.2% of them) are left out: the generator holds every word to ten
/// notes at most. <c>MedialCadenceWordNoteCountsTests</c> measures the counts again when the
/// corpus folder is present.</para>
/// <para>Before this ruling the Walker's medial cadence words had 5.57 notes on average and none
/// of one or two notes; the corpus's have 3.97, and 29.8% are one or two notes.</para>
/// </summary>
public static class MedialCadenceWordNoteCounts
{
    /// <summary>The longest word the table holds, in notes.</summary>
    public const int MaxNotes = 10;

    /// <summary>Mediatio words by their note count (columns, 1 to <see cref="MaxNotes"/>), by mode
    /// (lines, modes 1 to 8).</summary>
    internal static readonly long[][] CorpusCounts =
    [
        [199, 316, 519, 345, 330, 254, 185, 114, 64, 31], // mode 1
        [54, 72, 124, 105, 73, 63, 21, 8, 4, 4], // mode 2
        [53, 166, 62, 37, 27, 12, 1, 1, 1, 4], // mode 3
        [63, 129, 135, 174, 98, 52, 35, 18, 9, 8], // mode 4
        [59, 50, 164, 107, 91, 90, 69, 34, 19, 11], // mode 5
        [90, 225, 146, 74, 46, 31, 14, 14, 1, 1], // mode 6
        [155, 251, 506, 394, 226, 122, 76, 50, 15, 10], // mode 7
        [178, 370, 303, 228, 182, 142, 159, 206, 83, 31], // mode 8
    ];

    /// <summary>A note count for a medial cadence word of <paramref name="mode"/>, drawn by the
    /// corpus's counts; null for a mode the table does not hold.</summary>
    public static int? Draw(int mode, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (mode < 1 || mode > CorpusCounts.Length) return null;
        var line = CorpusCounts[mode - 1];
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
