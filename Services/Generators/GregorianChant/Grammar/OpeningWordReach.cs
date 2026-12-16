using System;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D435 THIRD AMENDMENT (2026-11-22). THE ANTIPHON'S OPENING WORD MUST SOUND THE RECITING TONE
/// ONLY AS OFTEN AS THE CORPUS'S OPENING WORDS DO, BY ITS MODE, ITS LENGTH (THREE NOTES, OR FOUR
/// OR MORE) AND THE KIND OF WORD AFTER IT.
/// <para>MEASURED (Cantus Database folder) on the antiphons of <see cref="OpeningWordLastNotes"/>
/// (full melodies with no gap, modes 1-8, not transposed, the Euouae cut off, ending on the final,
/// classed word by word by <c>CorpusMorphemeKindClassifier</c>; every opening word stands first in
/// its antiphon): each opening word of three notes or more, whether it sounds the reciting tone at
/// least once (a word longer than ten notes is read whole). Pooled over the eight modes, opening
/// words of four notes or more sound it before an ordinary or other word 94.2% of the time, before
/// a medial cadence word 43.9%, before a closing word 30.3% (mode 1: 95.1%, 37.9%, 11.4%); three-note
/// ones 88.1%, 21.6%, 37.4%. <c>OpeningWordReachTests</c> measures the counts again when the corpus
/// folder is present.</para>
/// <para>Before this amendment every opening word of three notes or more had to sound it (D435
/// first amendment), so those before a cadence word sounded it about 90% of the time; the four-note
/// ones before a closing word ended on it 13.1% (corpus 7.0%).</para>
/// </summary>
public static partial class OpeningWordReach
{
    /// <summary>A mode's line holding fewer words than this gives way to the line of every mode.</summary>
    public const int ThinLine = 20;

    /// <summary>Opening words of three notes or more that sound the reciting tone, and all of them,
    /// by mode (lines, modes 1 to 8). Columns: before a closing word (three notes; four or more),
    /// before a medial cadence word (three; four or more), before any other word (three; four or
    /// more).</summary>
    internal static readonly (long Reach, long All)[][] ByMode =
    [
        [(0, 36), (44, 343), (11, 67), (219, 546), (193, 207), (2023, 2122)], // mode 1
        [(48, 63), (90, 145), (9, 13), (21, 34), (102, 103), (599, 601)], // mode 2
        [(0, 0), (0, 4), (1, 2), (60, 66), (106, 133), (668, 680)], // mode 3
        [(0, 26), (43, 225), (7, 32), (70, 221), (18, 63), (742, 821)], // mode 4
        [(0, 4), (4, 7), (4, 19), (65, 99), (58, 63), (255, 279)], // mode 5
        [(2, 4), (38, 113), (2, 4), (18, 197), (30, 31), (332, 344)], // mode 6
        [(1, 5), (19, 23), (14, 104), (189, 300), (185, 204), (1178, 1237)], // mode 7
        [(44, 125), (438, 1212), (9, 12), (123, 204), (375, 410), (1842, 2026)], // mode 8
    ];

    /// <summary>D435 EIGHTH AMENDMENT (2026-12-09): the opening words of ELEVEN NOTES OR MORE among
    /// those <see cref="ByMode"/>'s four-or-more columns count - that sound the reciting tone, and
    /// all of them - by mode (lines, modes 1 to 8). Columns: before a closing word, before a medial
    /// cadence word, before any other word. Four to ten notes = <see cref="ByMode"/>'s column less
    /// this one. The corpus's long openings before a closing word sound it far more often than the
    /// shorter ones (pooled 30% of those of four or more; mode 1 38% of eleven or more, 5% of four
    /// to ten).</summary>
    internal static readonly (long Reach, long All)[][] LongByMode =
    [
        [(32, 85), (91, 223), (794, 832)], // mode 1
        [(11, 16), (3, 3), (71, 71)], // mode 2
        [(0, 3), (2, 2), (55, 56)], // mode 3
        [(29, 79), (21, 74), (439, 447)], // mode 4
        [(1, 1), (2, 2), (26, 26)], // mode 5
        [(14, 34), (6, 7), (101, 105)], // mode 6
        [(0, 1), (0, 8), (48, 49)], // mode 7
        [(82, 293), (19, 64), (559, 615)], // mode 8
    ];

    /// <summary>The shortest opening word <see cref="LongByMode"/> counts, in notes.</summary>
    public const int LongFrom = 11;

    /// <summary>The column of <see cref="ByMode"/> for an opening word of
    /// <paramref name="noteCount"/> notes (three or more) before a word of kind
    /// <paramref name="nextWordKind"/> (null: not known, read as any other word).</summary>
    public static int Column(int noteCount, MelodicSegmentKind? nextWordKind) =>
        (nextWordKind switch
        {
            MelodicSegmentKind.Termination => 0,
            MelodicSegmentKind.Mediatio => 2,
            _ => 4,
        }) + (noteCount >= 4 ? 1 : 0);

    /// <summary>The corpus's share of opening words that sound the reciting tone, for the mode,
    /// length and next kind; a line of the mode under <see cref="ThinLine"/> words, or a mode the
    /// table does not hold, takes the line of every mode.</summary>
    public static double Share(int mode, int noteCount, MelodicSegmentKind? nextWordKind, bool splitAtTen = false)
    {
        int col = Column(noteCount, nextWordKind);
        // D435 eighth amendment: four to ten notes and eleven or more apart (a thin line of the mode,
        // under ThinLine words, takes the same band of every mode).
        if (splitAtTen && noteCount >= 4)
        {
            int k = col / 2;
            bool longWord = noteCount >= LongFrom;
            (long Reach, long All) Band(int m) => longWord
                ? LongByMode[m][k]
                : (ByMode[m][col].Reach - LongByMode[m][k].Reach, ByMode[m][col].All - LongByMode[m][k].All);
            if (mode >= 1 && mode <= ByMode.Length && Band(mode - 1) is { All: >= ThinLine } own)
                return (double)own.Reach / own.All;
            long r = 0, a = 0;
            for (int m = 0; m < ByMode.Length; m++) { var b = Band(m); r += b.Reach; a += b.All; }
            return a > 0 ? (double)r / a : 1;
        }
        if (mode >= 1 && mode <= ByMode.Length && ByMode[mode - 1][col] is { All: >= ThinLine } line)
            return (double)line.Reach / line.All;
        long reach = 0, all = 0;
        foreach (var m in ByMode) { reach += m[col].Reach; all += m[col].All; }
        return all > 0 ? (double)reach / all : 1;
    }

    /// <summary>True: this opening word must sound the reciting tone; drawn with the corpus's
    /// <see cref="Share"/>. One draw from <paramref name="rng"/>.</summary>
    public static bool DrawMustReach(int mode, int noteCount, MelodicSegmentKind? nextWordKind, Random rng, bool splitAtTen = false)
    {
        ArgumentNullException.ThrowIfNull(rng);
        return rng.NextDouble() < Share(mode, noteCount, nextWordKind, splitAtTen);
    }
}
