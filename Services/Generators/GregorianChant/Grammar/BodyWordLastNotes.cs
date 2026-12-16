using System;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D518 FIRST AMENDMENT (2026-11-16). THE WALKER AIMS AN ORDINARY (BODY) WORD AT A LAST NOTE DRAWN
/// FROM THE CORPUS'S ORDINARY WORDS OF ITS MODE, not at the reciting tone.
/// <para>MEASURED (Cantus Database folder): antiphons, full melodies with no gap, modes 1-8, not
/// transposed, the antiphon proper alone (the Euouae cut off, D517 first amendment), ending on
/// the final, classed word by word by the word library's classifier
/// (<c>CorpusMorphemeKindClassifier</c>); the last note of every Body word, in diatonic steps from
/// the final, by mode. Last notes outside <see cref="MinDegree"/> to <see cref="MaxDegree"/> are
/// left out. <c>BodyWordLastNotesTests</c> measures the counts again when the corpus folder is
/// present.</para>
/// <para>Before this amendment the walker's Body profile took the reciting tone as its target:
/// its Body words put 25.0% of their notes on the reciting tone and ended on it 28.7% of the
/// time; the corpus's put 15.3% and 10.6%.</para>
/// </summary>
public static class BodyWordLastNotes
{
    /// <summary>The lowest and highest last note kept, in diatonic steps from the final.</summary>
    public const int MinDegree = -5, MaxDegree = 10;

    /// <summary>Body words by their last note (columns, <see cref="MinDegree"/> to
    /// <see cref="MaxDegree"/>), by mode (lines, modes 1 to 8).</summary>
    internal static readonly long[][] CorpusCounts =
    [
        [0, 0, 27, 17, 3749, 5434, 5195, 8908, 8183, 3258, 391, 551, 198, 15, 1, 0], // mode 1
        [0, 8, 251, 40, 1618, 2973, 1432, 1279, 966, 641, 23, 11, 18, 0, 0, 0], // mode 2
        [0, 0, 0, 62, 548, 667, 1262, 3160, 1965, 1357, 1181, 273, 61, 1, 0, 0], // mode 3
        [2, 11, 3, 866, 1984, 2618, 2648, 3038, 1222, 322, 177, 28, 27, 0, 0, 0], // mode 4
        [0, 0, 9, 10, 28, 575, 831, 1469, 396, 984, 387, 147, 88, 27, 0, 0], // mode 5
        [0, 0, 551, 328, 324, 1745, 1109, 562, 224, 412, 43, 3, 6, 1, 0, 0], // mode 6
        [1, 10, 69, 51, 781, 2614, 4569, 2671, 5509, 2702, 1373, 460, 173, 10, 0, 0], // mode 7
        [0, 302, 1733, 723, 5357, 9689, 9590, 2905, 3577, 2020, 237, 28, 7, 0, 0, 0], // mode 8
    ];

    /// <summary>D532 (2026-11-19): Body words before a CLOSING word (Termination), by their last
    /// note (columns as <see cref="CorpusCounts"/>), by mode — measured as it was, over the
    /// antiphons holding a division mark (as <c>Navigation.AntiphonPlan</c>'s tables), the next
    /// word being the next of the classifier's words. 5.7% end on the reciting tone.
    /// <c>BodyWordLastNotesByNextTests</c> measures all three tables again.</summary>
    internal static readonly long[][] BeforeClosingWord =
    [
        [0, 0, 9, 1, 902, 499, 1565, 805, 622, 130, 5, 4, 2, 0, 0, 0], // mode 1
        [0, 2, 79, 10, 326, 375, 368, 232, 91, 36, 0, 0, 0, 0, 0, 0], // mode 2
        [0, 0, 0, 8, 91, 55, 464, 245, 120, 14, 12, 0, 0, 0, 0, 0], // mode 3
        [0, 1, 2, 124, 269, 301, 566, 451, 78, 17, 10, 1, 0, 0, 0, 0], // mode 4
        [0, 0, 2, 6, 3, 55, 281, 266, 53, 34, 3, 0, 0, 0, 0, 0], // mode 5
        [0, 0, 54, 66, 57, 180, 191, 119, 20, 38, 1, 0, 0, 0, 0, 0], // mode 6
        [0, 1, 16, 5, 180, 177, 1046, 353, 555, 69, 17, 1, 0, 0, 0, 0], // mode 7
        [0, 40, 501, 118, 1032, 1003, 2175, 421, 511, 79, 11, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>D532: Body words before a MEDIAL CADENCE word (Mediatio), by last note, by mode.
    /// 17.3% end on the reciting tone.</summary>
    internal static readonly long[][] BeforeMedialCadenceWord =
    [
        [0, 0, 2, 1, 83, 170, 69, 367, 340, 231, 64, 77, 34, 2, 1, 0], // mode 1
        [0, 0, 0, 0, 43, 108, 40, 50, 114, 44, 1, 0, 0, 0, 0, 0], // mode 2
        [0, 0, 0, 2, 3, 4, 1, 35, 32, 77, 87, 13, 8, 0, 0, 0], // mode 3
        [0, 0, 0, 25, 36, 103, 39, 112, 65, 26, 11, 0, 0, 0, 0, 0], // mode 4
        [0, 0, 0, 0, 0, 37, 34, 89, 39, 81, 102, 41, 32, 9, 0, 0], // mode 5
        [0, 0, 10, 6, 76, 101, 76, 37, 31, 41, 3, 0, 0, 0, 0, 0], // mode 6
        [0, 0, 0, 0, 11, 81, 57, 133, 258, 271, 168, 76, 26, 3, 0, 0], // mode 7
        [0, 0, 2, 0, 110, 258, 213, 193, 269, 273, 28, 1, 1, 0, 0, 0], // mode 8
    ];

    /// <summary>D532: Body words before any OTHER kind of word, by last note, by mode. 11.1% end
    /// on the reciting tone.</summary>
    internal static readonly long[][] BeforeOtherWord =
    [
        [0, 0, 16, 15, 2631, 4555, 3122, 7135, 6661, 2754, 315, 442, 158, 13, 0, 0], // mode 1
        [0, 6, 157, 28, 1097, 2214, 866, 852, 704, 538, 22, 9, 18, 0, 0, 0], // mode 2
        [0, 0, 0, 51, 435, 595, 704, 2669, 1710, 1196, 1029, 248, 52, 1, 0, 0], // mode 3
        [2, 10, 1, 683, 1526, 2083, 1828, 2282, 967, 265, 153, 27, 27, 0, 0, 0], // mode 4
        [0, 0, 7, 4, 23, 470, 403, 1003, 277, 794, 259, 99, 50, 15, 0, 0], // mode 5
        [0, 0, 387, 211, 142, 1333, 730, 359, 167, 332, 38, 3, 6, 1, 0, 0], // mode 6
        [1, 9, 43, 40, 521, 2126, 2972, 1955, 4155, 2166, 1083, 371, 142, 7, 0, 0], // mode 7
        [0, 258, 1090, 549, 3775, 7726, 6238, 2026, 2491, 1561, 186, 27, 6, 0, 0, 0], // mode 8
    ];

    /// <summary>D532: a last note for a Body word of <paramref name="mode"/> followed by a word of
    /// <paramref name="nextWordKind"/>, drawn by the corpus's Body words before that kind of
    /// word; with no next word known, by every Body word (<see cref="Draw"/>).</summary>
    public static int? DrawBefore(int mode, MelodicSegmentKind? nextWordKind, Random rng)
        => nextWordKind is not { } next
            ? Draw(mode, rng)
            : DrawFrom(next switch
            {
                MelodicSegmentKind.Termination => BeforeClosingWord,
                MelodicSegmentKind.Mediatio => BeforeMedialCadenceWord,
                _ => BeforeOtherWord,
            }, mode, rng);

    /// <summary>A last note for a Body word of <paramref name="mode"/>, drawn by the corpus's
    /// counts, in diatonic steps from the final; null for a mode the table does not hold.</summary>
    public static int? Draw(int mode, Random rng) => DrawFrom(CorpusCounts, mode, rng);

    private static int? DrawFrom(long[][] table, int mode, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (mode < 1 || mode > table.Length) return null;
        var line = table[mode - 1];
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
