using System;
using Zylafaun.Views.Controls.StructuralTimeline;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D435 FIRST AMENDMENT (2026-11-20). THE ANTIPHON'S OPENING WORD (the Initium) MUST REACH THE
/// RECITING TONE, NOT END ON IT: it sounds the reciting tone at least once, and its last note is
/// drawn from the corpus's opening words of its mode, by the kind of word that follows it.
/// <para>MEASURED (Cantus Database folder): antiphons, full melodies with no gap, modes 1-8, not
/// transposed, the antiphon proper alone (the Euouae cut off, D517 first amendment), ending on
/// the final, classed word by word by the word library's classifier
/// (<c>CorpusMorphemeKindClassifier</c>); the last note of every opening word, in diatonic steps
/// from the final, by mode, split by the next word's kind. Every antiphon counts, divided or not
/// (as the trial that was measured). Last notes outside <see cref="MinDegree"/> to
/// <see cref="MaxDegree"/> are left out. <c>OpeningWordLastNotesTests</c> measures the counts
/// again when the corpus folder is present.</para>
/// <para>Under D435 as first built the opening word of a rising phrase ended on the reciting
/// tone every time; the corpus's opening words end there 34.2% of the time.</para>
/// </summary>
public static class OpeningWordLastNotes
{
    /// <summary>The lowest and highest last note kept, in diatonic steps from the final.</summary>
    public const int MinDegree = -5, MaxDegree = 10;

    /// <summary>A line holding fewer opening words than this is too thin to draw from; the draw
    /// takes every opening word of the mode instead.</summary>
    public const int ThinLine = 20;

    /// <summary>Opening words before a CLOSING word (Termination), by their last note (columns,
    /// <see cref="MinDegree"/> to <see cref="MaxDegree"/>), by mode (lines, modes 1 to 8). 7.6% end
    /// on the reciting tone. Modes 3 and 5 hold too few to draw from (<see cref="ThinLine"/>).</summary>
    internal static readonly long[][] BeforeClosingWord =
    [
        [0, 0, 2, 1, 51, 164, 79, 54, 44, 13, 0, 0, 0, 0, 0, 0], // mode 1
        [0, 0, 7, 0, 18, 96, 49, 46, 4, 1, 0, 0, 0, 0, 0, 0], // mode 2
        [0, 0, 1, 0, 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0], // mode 3
        [0, 0, 0, 23, 51, 45, 92, 38, 16, 0, 1, 0, 0, 0, 0, 0], // mode 4
        [0, 0, 0, 0, 0, 1, 7, 8, 2, 0, 0, 0, 0, 0, 0, 0], // mode 5
        [0, 0, 6, 10, 3, 42, 39, 18, 2, 0, 0, 0, 0, 0, 0, 0], // mode 6
        [0, 1, 0, 0, 2, 4, 11, 1, 1, 11, 0, 0, 0, 0, 0, 0], // mode 7
        [0, 14, 83, 38, 302, 459, 373, 62, 87, 5, 0, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>Opening words before a MEDIAL CADENCE word (Mediatio), by last note, by mode.
    /// 19.4% end on the reciting tone.</summary>
    internal static readonly long[][] BeforeMedialCadenceWord =
    [
        [0, 0, 0, 2, 154, 153, 17, 77, 96, 146, 24, 11, 0, 0, 0, 0], // mode 1
        [0, 0, 0, 0, 11, 26, 12, 5, 5, 0, 0, 0, 0, 0, 0, 0], // mode 2
        [0, 0, 0, 0, 0, 0, 0, 5, 4, 14, 49, 0, 0, 0, 0, 0], // mode 3
        [0, 0, 0, 0, 18, 52, 18, 106, 51, 7, 2, 1, 0, 0, 0, 0], // mode 4
        [0, 0, 0, 0, 0, 23, 30, 40, 5, 26, 9, 0, 0, 0, 0, 0], // mode 5
        [0, 0, 1, 3, 97, 33, 54, 11, 2, 0, 0, 0, 0, 0, 0, 0], // mode 6
        [0, 0, 0, 0, 0, 29, 9, 76, 210, 99, 42, 0, 0, 0, 0, 0], // mode 7
        [0, 0, 0, 0, 19, 76, 48, 26, 73, 8, 0, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>Opening words before any OTHER kind of word, by last note, by mode.</summary>
    internal static readonly long[][] BeforeOtherWord =
    [
        [0, 0, 0, 0, 34, 91, 78, 190, 565, 1442, 44, 50, 0, 0, 0, 0], // mode 1
        [0, 0, 7, 0, 53, 238, 204, 249, 42, 2, 0, 0, 0, 0, 0, 0], // mode 2
        [0, 0, 0, 1, 8, 3, 4, 92, 129, 53, 606, 0, 0, 0, 0, 0], // mode 3
        [0, 0, 0, 11, 61, 142, 96, 305, 318, 13, 9, 0, 0, 0, 0, 0], // mode 4
        [0, 0, 0, 0, 0, 13, 30, 95, 58, 173, 36, 5, 2, 0, 0, 0], // mode 5
        [0, 0, 9, 9, 7, 210, 44, 90, 16, 3, 0, 0, 0, 0, 0, 0], // mode 6
        [0, 1, 1, 1, 2, 32, 32, 265, 218, 1119, 121, 0, 0, 0, 0, 0], // mode 7
        [0, 4, 45, 6, 107, 449, 808, 410, 842, 67, 2, 0, 0, 0, 0, 0], // mode 8
    ];

    /// <summary>A last note for the opening word of <paramref name="mode"/> followed by a word of
    /// <paramref name="nextWordKind"/>, drawn by the corpus's opening words before that kind of
    /// word. With no next word known (null), or a line thinner than <see cref="ThinLine"/>, the
    /// draw takes every opening word of the mode (the corpus has no antiphon whose opening word
    /// stands alone). Null for a mode the tables do not hold.</summary>
    public static int? DrawBefore(int mode, MelodicSegmentKind? nextWordKind, Random rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (mode < 1 || mode > 8) return null;
        long[]? line = nextWordKind switch
        {
            null => null,
            MelodicSegmentKind.Termination => BeforeClosingWord[mode - 1],
            MelodicSegmentKind.Mediatio => BeforeMedialCadenceWord[mode - 1],
            _ => BeforeOtherWord[mode - 1],
        };
        if (line is null || Sum(line) < ThinLine)
        {
            line = new long[MaxDegree - MinDegree + 1];
            foreach (var t in new[] { BeforeClosingWord, BeforeMedialCadenceWord, BeforeOtherWord })
                for (int i = 0; i < line.Length; i++) line[i] += t[mode - 1][i];
        }
        long total = Sum(line);
        if (total <= 0) return null;
        double u = rng.NextDouble() * total, sum = 0;
        for (int i = 0; i < line.Length; i++)
        {
            sum += line[i];
            if (u < sum) return MinDegree + i;
        }
        return MinDegree + line.Length - 1;
    }

    private static long Sum(long[] line)
    {
        long s = 0;
        foreach (long c in line) s += c;
        return s;
    }
}
