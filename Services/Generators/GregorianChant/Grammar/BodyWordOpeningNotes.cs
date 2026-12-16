using System;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D525 (2026-11-18). AN ORDINARY (BODY) WORD THAT OPENS A PHRASE STARTS ON A NOTE DRAWN FROM THE
/// CORPUS'S PHRASE-OPENING BODY WORDS OF ITS MODE; THE PHRASE TYPE'S OPENING WINDOW DOES NOT MOVE IT.
/// <para>MEASURED (Cantus Database folder) as <see cref="BodyWordLastNotes"/> was — antiphons, full
/// melodies with no gap, modes 1-8, not transposed, the antiphon proper alone (the Euouae cut off),
/// ending on the final, classed word by word by <c>CorpusMorphemeKindClassifier</c> — with the
/// phrases inferred by <c>MorphologyCorpusPhraseSegmenter</c> (D232: cut after a syllable whose
/// ending matches a cadence pattern, a note-count ceiling where none does): the first note of every
/// Body word that opens a phrase other than the melody's first, in diatonic steps from the final,
/// by mode. None falls outside <see cref="MinDegree"/> to <see cref="MaxDegree"/>.
/// <c>BodyWordOpeningNotesTests</c> measures the counts again when the corpus folder is present.</para>
/// <para>Before this ruling the walker started such a word on the contract's mediant, and the phrase
/// type's entry window then moved it — the antiphon plan makes every inner phrase Progressive,
/// whose window is the reciting tone and the step above — so 61.4% of these words opened on the
/// reciting tone, on three notes only; the corpus's open on it 17.2%, on eleven.</para>
/// </summary>
public static class BodyWordOpeningNotes
{
    /// <summary>The lowest and highest first note counted, in diatonic steps from the final.</summary>
    public const int MinDegree = -5, MaxDegree = 10;

    /// <summary>Phrase-opening Body words by their first note (columns, <see cref="MinDegree"/> to
    /// <see cref="MaxDegree"/>), by mode (lines, modes 1 to 8).</summary>
    internal static readonly long[][] CorpusCounts =
    [
        [0, 0, 4, 2, 290, 712, 288, 1486, 630, 970, 29, 112, 6, 0, 0, 0], // mode 1
        [0, 0, 20, 2, 164, 435, 206, 465, 192, 22, 1, 1, 2, 0, 0, 0], // mode 2
        [0, 0, 0, 2, 67, 59, 66, 140, 126, 63, 85, 180, 2, 0, 0, 0], // mode 3
        [0, 2, 1, 47, 434, 237, 305, 353, 232, 72, 28, 3, 2, 0, 0, 0], // mode 4
        [0, 0, 0, 3, 4, 117, 154, 101, 57, 338, 168, 8, 14, 1, 0, 0], // mode 5
        [0, 0, 12, 28, 80, 381, 350, 75, 79, 31, 6, 0, 0, 0, 0, 0], // mode 6
        [0, 0, 1, 2, 86, 159, 384, 160, 668, 598, 335, 71, 3, 0, 0, 0], // mode 7
        [0, 17, 26, 101, 816, 1679, 2173, 210, 614, 341, 15, 3, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>A first note for a phrase-opening Body word of <paramref name="mode"/>, drawn by the
    /// corpus's counts, in diatonic steps from the final; null for a mode the table does not hold.</summary>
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
            if (u < sum) return MinDegree + i;
        }
        return MinDegree + line.Length - 1;
    }
}
