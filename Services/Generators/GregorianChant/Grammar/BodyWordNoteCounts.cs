using System;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D524 (2026-11-18). THE WALKER DRAWS AN ORDINARY (BODY) WORD'S NOTE COUNT FROM THE CORPUS'S
/// ORDINARY WORDS OF ITS MODE, not evenly from three to six notes.
/// <para>MEASURED (Cantus Database folder) as <see cref="BodyWordLastNotes"/> was: antiphons, full
/// melodies with no gap, modes 1-8, not transposed, the antiphon proper alone (the Euouae cut off),
/// ending on the final, classed word by word by the word library's classifier
/// (<c>CorpusMorphemeKindClassifier</c>); the note count of every Body word, by mode. Words of more
/// than <see cref="MaxNotes"/> notes (0.7% of them) are left out: the generator holds every word to
/// ten notes at most. <c>BodyWordNoteCountsTests</c> measures the counts again when the corpus
/// folder is present.</para>
/// <para>Before this ruling the Walker's Body words had 4.48 notes on average (an even draw from 3
/// to 6); the corpus's have 3.31, and one in five of them is a single note.</para>
/// </summary>
public static class BodyWordNoteCounts
{
    /// <summary>The longest word the table holds, in notes.</summary>
    public const int MaxNotes = 10;

    /// <summary>Body words by their note count (columns, 1 to <see cref="MaxNotes"/>), by mode
    /// (lines, modes 1 to 8).</summary>
    internal static readonly long[][] CorpusCounts =
    [
        [6139, 7292, 6549, 6282, 3816, 2408, 1485, 892, 492, 271], // mode 1
        [1582, 1798, 1797, 1582, 1002, 620, 364, 273, 127, 42], // mode 2
        [1789, 2152, 2108, 1639, 1100, 793, 511, 217, 103, 51], // mode 3
        [2106, 2482, 2215, 2204, 1427, 984, 613, 371, 199, 113], // mode 4
        [848, 1067, 959, 722, 486, 347, 225, 156, 65, 37], // mode 5
        [885, 1095, 842, 854, 611, 397, 289, 143, 74, 44], // mode 6
        [4391, 4906, 4085, 3334, 1805, 1147, 670, 335, 159, 85], // mode 7
        [7450, 8034, 7015, 5360, 3716, 2089, 1123, 629, 392, 158], // mode 8
    ];

    /// <summary>A note count for a Body word of <paramref name="mode"/>, drawn by the corpus's
    /// counts; null for a mode the table does not hold.</summary>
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
