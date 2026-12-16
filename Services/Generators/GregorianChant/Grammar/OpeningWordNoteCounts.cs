using System;
using System.Collections.Generic;
using System.Linq;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D435 SECOND AMENDMENT (2026-11-21). THE ANTIPHON'S OPENING WORD (the Initium) TAKES ITS NOTE
/// COUNT FROM THE CORPUS'S OPENING WORDS OF ITS MODE, AND A TWO-NOTE OPENING TAKES ITS FIRST NOTE
/// FROM THE CORPUS'S TWO-NOTE OPENINGS OF THE MODE THAT END ON ITS DRAWN LAST NOTE.
/// <para>MEASURED (Cantus Database folder) on the antiphons of <see cref="OpeningWordLastNotes"/>
/// (full melodies with no gap, modes 1-8, not transposed, the Euouae cut off, ending on the
/// final, classed word by word by <c>CorpusMorphemeKindClassifier</c>): every antiphon whose
/// first word is an opening word; 12,916 words. 2,813 of them (22%) are longer than ten notes;
/// they are counted, and drawn, as ten (the walker holds a word to ten notes).
/// <c>OpeningWordNoteCountsTests</c> measures the counts again when the corpus folder is
/// present.</para>
/// <para>Before this amendment the opening word drew two to four notes, the larger of two even
/// draws, and a two-note opening was always the final, then the reciting tone (the coherent
/// intonation of 2026-06-10, kept by D435). Against the corpus (12 stored recipes x 240 seeds):
/// two notes 11.3% (corpus 5.1%), three 35.3% (9.1%), four or more 53.4% (84.1%); a two-note
/// opening ended on the reciting tone 100% (34.5%).</para>
/// <para>D435 EIGHTH AMENDMENT (2026-12-09): with <c>WalkerOpeningParameters.LengthByNextWord</c>
/// on, the count is drawn from <see cref="ByModeAndNextKind"/> instead - the same antiphons' opening
/// words by their whole note count, with no upper limit, by mode and the kind of word after them.
/// <see cref="ByMode"/> and <see cref="MaxNotes"/> serve the switch off.</para>
/// </summary>
public static class OpeningWordNoteCounts
{
    /// <summary>D435 eighth amendment: a mode's line holding fewer opening words than this gives way
    /// to the mode's three lines added together.</summary>
    public const int ThinLine = 20;

    /// <summary>D435 eighth amendment: the line of <see cref="ByModeAndNextKind"/> for an opening word
    /// before a word of kind <paramref name="nextWordKind"/>: 0 a closing word, 1 a medial cadence
    /// word, 2 any other word (null, not known, read as any other).</summary>
    public static int NextKindLine(MelodicSegmentKind? nextWordKind) => nextWordKind switch
    {
        MelodicSegmentKind.Termination => 0,
        MelodicSegmentKind.Mediatio => 1,
        _ => 2,
    };

    /// <summary>D435 eighth amendment: opening words by their number of notes (entry i = i + 1
    /// notes, up to the longest of the line), by mode (outer, modes 1 to 8) and the kind of word
    /// after them (inner: before a closing word, a medial cadence word, any other word). Counted
    /// as <see cref="ByMode"/> is, with no upper limit.</summary>
    internal static readonly long[][][] ByModeAndNextKind =
    [
        [ // mode 1
            [11, 18, 36, 59, 40, 38, 32, 45, 19, 25, 8, 10, 12, 12, 7, 4, 9, 6, 5, 1, 4, 1, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2], // before a closing word
            [16, 51, 67, 80, 41, 43, 30, 41, 48, 40, 44, 42, 31, 13, 25, 15, 6, 4, 7, 6, 10, 5, 0, 2, 1, 1, 1, 1, 0, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 2, 1, 0, 1], // before a medial cadence word
            [27, 138, 207, 208, 125, 225, 110, 131, 270, 221, 120, 113, 88, 62, 55, 44, 85, 47, 47, 27, 25, 18, 16, 24, 4, 6, 7, 6, 5, 8, 3, 5, 3, 1, 0, 0, 0, 2, 0, 1, 1, 3, 2, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before any other word
        ],
        [ // mode 2
            [3, 10, 63, 53, 26, 21, 6, 16, 3, 4, 4, 2, 1, 5, 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before a closing word
            [2, 10, 13, 12, 9, 3, 0, 3, 4, 0, 1, 1, 1], // before a medial cadence word
            [32, 59, 103, 167, 121, 72, 46, 55, 43, 26, 20, 17, 5, 10, 7, 2, 1, 1, 1, 0, 1, 1, 0, 1, 1, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1], // before any other word
        ],
        [ // mode 3
            [0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before a closing word
            [1, 3, 2, 12, 8, 14, 9, 4, 8, 9, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before a medial cadence word
            [19, 64, 133, 141, 159, 129, 57, 52, 59, 27, 13, 15, 8, 3, 2, 3, 1, 2, 2, 0, 1, 0, 0, 2, 2, 1, 0, 0, 0, 0, 0, 0, 0, 1], // before any other word
        ],
        [ // mode 4
            [6, 9, 26, 23, 54, 18, 15, 10, 16, 10, 7, 12, 5, 8, 8, 4, 6, 4, 5, 3, 4, 3, 2, 2, 1, 1, 0, 2, 0, 1, 0, 0, 1], // before a closing word
            [0, 2, 32, 37, 41, 44, 7, 3, 5, 10, 8, 6, 9, 10, 3, 1, 1, 6, 2, 2, 3, 1, 3, 0, 1, 3, 4, 4, 1, 0, 0, 0, 0, 2, 1, 0, 2, 0, 0, 0, 0, 1], // before a medial cadence word
            [20, 51, 63, 46, 106, 68, 33, 26, 42, 53, 47, 41, 31, 21, 26, 25, 39, 21, 25, 24, 21, 23, 7, 18, 7, 14, 11, 14, 9, 1, 0, 2, 1, 4, 1, 4, 2, 1, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before any other word
        ],
        [ // mode 5
            [5, 2, 4, 1, 1, 2, 0, 0, 2, 0, 0, 0, 1], // before a closing word
            [4, 11, 19, 27, 19, 20, 17, 6, 7, 1, 1, 1], // before a medial cadence word
            [23, 47, 63, 55, 65, 29, 50, 28, 17, 9, 7, 9, 1, 0, 0, 2, 2, 4, 0, 0, 0, 0, 0, 0, 0, 1], // before any other word
        ],
        [ // mode 6
            [2, 1, 4, 14, 12, 7, 7, 12, 13, 14, 3, 15, 6, 1, 4, 2, 0, 2, 0, 0, 0, 1], // before a closing word
            [0, 0, 4, 85, 34, 40, 16, 9, 2, 4, 1, 2, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1], // before a medial cadence word
            [7, 6, 31, 36, 71, 56, 31, 11, 23, 11, 10, 27, 26, 12, 3, 10, 5, 0, 0, 3, 0, 2, 0, 3, 0, 1, 0, 1, 1, 1], // before any other word
        ],
        [ // mode 7
            [2, 1, 5, 1, 1, 1, 7, 2, 8, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before a closing word
            [16, 45, 104, 93, 97, 47, 36, 12, 4, 3, 1, 3, 2, 1, 0, 0, 0, 1], // before a medial cadence word
            [76, 276, 204, 223, 330, 250, 168, 138, 64, 15, 9, 8, 4, 9, 3, 1, 3, 3, 2, 3, 2, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before any other word
        ],
        [ // mode 8
            [45, 41, 125, 271, 231, 196, 76, 62, 30, 53, 60, 52, 22, 19, 23, 19, 16, 7, 1, 7, 15, 5, 5, 4, 4, 2, 6, 4, 1, 1, 8, 7, 2, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1], // before a closing word
            [12, 22, 12, 31, 22, 25, 27, 15, 9, 11, 6, 4, 9, 6, 1, 12, 3, 2, 3, 4, 3, 0, 0, 1, 0, 3, 3, 1, 0, 1, 0, 0, 1, 0, 0, 0, 0, 1], // before a medial cadence word
            [111, 193, 410, 472, 236, 304, 168, 91, 67, 73, 81, 81, 78, 73, 43, 31, 22, 21, 15, 20, 13, 26, 14, 20, 5, 6, 9, 8, 15, 6, 8, 8, 2, 1, 5, 3, 0, 1], // before any other word
        ],
    ];

    /// <summary>The most notes drawn with <c>LengthByNextWord</c> off; longer corpus words are
    /// counted here.</summary>
    public const int MaxNotes = 10;

    /// <summary>Opening words by their number of notes, one to <see cref="MaxNotes"/> (the last
    /// column ten notes or more), by mode (lines, modes 1 to 8).</summary>
    internal static readonly long[][] ByMode =
    [
        [54, 207, 310, 347, 206, 306, 172, 217, 337, 1426], // mode 1
        [37, 79, 179, 232, 156, 96, 52, 74, 50, 120], // mode 2
        [20, 67, 135, 154, 167, 143, 66, 56, 67, 97], // mode 3
        [26, 62, 121, 106, 201, 130, 55, 39, 63, 673], // mode 4
        [32, 60, 86, 83, 85, 51, 67, 34, 26, 39], // mode 5
        [9, 7, 39, 135, 117, 103, 54, 32, 38, 175], // mode 6
        [94, 322, 313, 317, 428, 298, 211, 152, 76, 78], // mode 7
        [168, 256, 547, 774, 489, 525, 271, 168, 106, 1109], // mode 8
    ];

    /// <summary>The corpus's two-note opening words: mode, first note, last note (diatonic steps
    /// from the final), and how many.</summary>
    internal static readonly (int Mode, int First, int Last, long Count)[] TwoNoteOpenings =
    [
        (1, -1, -2, 1),
        (1, -1, 0, 60),
        (1, 0, -1, 4),
        (1, 0, 0, 7),
        (1, 0, 2, 6),
        (1, 0, 4, 45),
        (1, 2, -1, 5),
        (1, 2, 3, 1),
        (1, 2, 4, 4),
        (1, 3, -1, 1),
        (1, 4, 0, 1),
        (1, 4, 3, 55),
        (1, 4, 4, 16),
        (1, 6, 6, 1),
        (2, -1, 0, 3),
        (2, -1, 2, 1),
        (2, 0, -3, 2),
        (2, 0, -1, 5),
        (2, 0, 0, 7),
        (2, 0, 2, 19),
        (2, 2, -1, 2),
        (2, 2, 0, 1),
        (2, 2, 1, 12),
        (2, 2, 2, 26),
        (2, 2, 3, 1),
        (3, -1, -2, 1),
        (3, 0, -1, 6),
        (3, 1, 5, 1),
        (3, 2, 2, 20),
        (3, 2, 3, 14),
        (3, 2, 5, 13),
        (3, 3, 5, 1),
        (3, 5, 3, 1),
        (3, 5, 5, 10),
        (4, -2, -1, 3),
        (4, -1, 0, 6),
        (4, -1, 1, 1),
        (4, -1, 2, 1),
        (4, -1, 3, 2),
        (4, 0, -1, 7),
        (4, 0, 0, 2),
        (4, 0, 2, 4),
        (4, 1, -1, 11),
        (4, 1, 0, 2),
        (4, 1, 1, 5),
        (4, 1, 3, 2),
        (4, 2, 1, 4),
        (4, 2, 3, 4),
        (4, 3, 0, 1),
        (4, 3, 1, 1),
        (4, 3, 2, 3),
        (4, 3, 3, 2),
        (4, 5, 5, 1),
        (5, 0, 2, 7),
        (5, 1, 1, 1),
        (5, 1, 2, 1),
        (5, 2, 0, 7),
        (5, 2, 1, 2),
        (5, 2, 2, 2),
        (5, 2, 4, 2),
        (5, 4, 2, 12),
        (5, 4, 3, 9),
        (5, 4, 4, 17),
        (6, 0, 1, 3),
        (6, 0, 2, 2),
        (6, 2, 0, 1),
        (6, 2, 2, 1),
        (7, -2, -1, 1),
        (7, -1, -4, 1),
        (7, -1, -2, 1),
        (7, 0, 0, 14),
        (7, 0, 1, 13),
        (7, 0, 2, 30),
        (7, 0, 3, 1),
        (7, 0, 4, 21),
        (7, 1, 2, 4),
        (7, 2, 0, 2),
        (7, 2, 2, 1),
        (7, 2, 3, 10),
        (7, 2, 4, 1),
        (7, 3, 4, 4),
        (7, 4, 2, 117),
        (7, 4, 3, 12),
        (7, 4, 4, 88),
        (7, 4, 5, 1),
        (8, -4, -3, 1),
        (8, -3, -1, 2),
        (8, -1, -3, 1),
        (8, 0, -3, 12),
        (8, 0, -2, 5),
        (8, 0, -1, 16),
        (8, 0, 0, 14),
        (8, 0, 1, 2),
        (8, 0, 3, 13),
        (8, 1, 0, 1),
        (8, 1, 1, 1),
        (8, 1, 3, 2),
        (8, 3, 0, 1),
        (8, 3, 1, 13),
        (8, 3, 2, 36),
        (8, 3, 3, 135),
        (8, 4, 2, 1),
    ];

    private static readonly Dictionary<(int Mode, int Last), (int First, long Count)[]> FirstNotesByLast =
        TwoNoteOpenings.GroupBy(e => (e.Mode, e.Last))
            .ToDictionary(g => g.Key, g => g.Select(e => (e.First, e.Count)).ToArray());

    /// <summary>A note count for the opening word of <paramref name="mode"/>, one to
    /// <see cref="MaxNotes"/>, drawn by the corpus's opening words of that mode; null for a mode
    /// the table does not hold.</summary>
    public static int? Draw(int mode, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (mode < 1 || mode > ByMode.Length) return null;
        return Pick(ByMode[mode - 1].Select((n, i) => (i + 1, n)), rng);
    }

    /// <summary>D435 eighth amendment: a note count for the opening word of <paramref name="mode"/>
    /// before a word of kind <paramref name="nextWordKind"/>, one note or more with no upper limit,
    /// drawn by the corpus's opening words of that mode before that kind of word
    /// (<see cref="ByModeAndNextKind"/>; a line under <see cref="ThinLine"/> words takes the mode's
    /// three lines together); null for a mode the table does not hold. One draw from
    /// <paramref name="rng"/>.</summary>
    public static int? Draw(int mode, MelodicSegmentKind? nextWordKind, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (mode < 1 || mode > ByModeAndNextKind.Length) return null;
        var lines = ByModeAndNextKind[mode - 1];
        var line = lines[NextKindLine(nextWordKind)];
        if (line.Sum() < ThinLine)
        {
            var pooled = new long[lines.Max(l => l.Length)];
            foreach (var l in lines)
                for (int i = 0; i < l.Length; i++) pooled[i] += l[i];
            line = pooled;
        }
        return Pick(line.Select((n, i) => (i + 1, n)), rng);
    }

    /// <summary>A first note for a two-note opening word of <paramref name="mode"/> ending on
    /// <paramref name="last"/>, drawn by the corpus's two-note openings of that mode ending there;
    /// null when the corpus has none.</summary>
    public static int? DrawFirstOfTwo(int mode, int last, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        return FirstNotesByLast.TryGetValue((mode, last), out var firsts) ? Pick(firsts, rng) : null;
    }

    private static int? Pick(IEnumerable<(int Value, long Count)> entries, Random rng)
    {
        var list = entries.ToList();
        long total = 0;
        foreach (var (_, n) in list) total += n;
        if (total <= 0) return null;
        double u = rng.NextDouble() * total, run = 0;
        foreach (var (v, n) in list)
        {
            run += n;
            if (u < run) return v;
        }
        return list[^1].Value;
    }
}
