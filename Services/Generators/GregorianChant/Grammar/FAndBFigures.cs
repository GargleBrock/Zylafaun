using System;
using System.Collections.Generic;

namespace Zylafaun.Services.Generators.GregorianChant.Grammar;

/// <summary>
/// D574 (2026-12-11, his "1." to "shall I build these weights for modes 3, 4, 7 and 8?"). IN MODES
/// 3, 4, 7 AND 8 THE WORD MAKERS SING AN F AND A B A TRITONE APART, WITH ONE NOTE BETWEEN THEM, AS
/// SELDOM AS THE ANTIPHONS DO, AS NEAR AS THE FIT CAN BRING IT. An F-and-B figure here is three
/// notes in a row whose outer notes are an F and a B a tritone apart, whatever the note between: the
/// F a fourth below the B (F A B, F G B, B A F, B G F) or a fifth above it.
/// <para>MEASURED (the Cantus Database folder's antiphons, 2026-12-11): in these modes the antiphons
/// avoid the four figures F A B, F G B, B A F and B G F, singing them 0.1 to 0.8 times as often
/// (mostly 0.1 to 0.4) as their two moves would give if the third note depended only on the second.
/// The Walker sang them at about that chance rate (0.9 to 1.4), because it weighs each note by the
/// one before it and no rule looked two notes back; the Profile 0.6 to 1.2 times, half to three
/// quarters of them across the join between two words. Every B so placed is then sung flat (D236).
/// In modes 1, 2, 5 and 6, whose B is flat, the antiphons do not avoid them the same way, and no
/// weight acts there.</para>
/// <para>FITTED: the four figures' weights in two rounds on the Walker, 720 antiphons a mode, so that
/// the third note follows the first two as often as in the antiphons, kept between 0.005 and 5; the
/// rarer figures keep the antiphons' own ratio to chance. They are therefore not shares. Both word
/// makers read this one table.</para>
/// <para>WHERE IT ACTS: in the Walker, the weight of each note walked (the last note of the word
/// before in view) and of the join move into a walked word; in the Profile, the weight of the join
/// move into a word that follows an ordinary join, and <see cref="Keeps"/>, by which a word is made
/// again. Three notes a cadence cell or a stored word gives whole are not touched.</para>
/// </summary>
public static class FAndBFigures
{
    /// <summary>How many times at most the Profile makes one word before the last making is kept.
    /// Twelve, as trialled; [DESIGNER].</summary>
    public const int Makings = 12;

    /// <summary>The weights: the mode, whether the F stands below the B (a fourth) or above it (a
    /// fifth), the three letters in the order sung, the weight. A figure not named here, and every
    /// figure of any other mode, weighs 1.</summary>
    internal static readonly (int Mode, bool FBelow, string Figure, double Weight)[] Weights =
    [
        (3, true, "BAF", 0.0139), (3, true, "FGB", 0.0653), (3, true, "BGF", 0.0064), (3, true, "FAB", 0.0295),
        (3, true, "BEF", 0.685), (3, true, "FEB", 0.156), (3, true, "FCB", 0.336),
        (3, false, "FCB", 1.794),

        (4, true, "BGF", 0.0410), (4, true, "BAF", 0.0050), (4, true, "FGB", 0.0050), (4, true, "FAB", 0.0585),
        (4, true, "BEF", 1.446), (4, true, "FEB", 0.369), (4, true, "FCB", 1.676),
        (4, false, "BDF", 0.623), (4, false, "FCB", 1.338), (4, false, "FDB", 0.597), (4, false, "FEB", 0.194),

        (7, true, "BGF", 0.3133), (7, true, "BAF", 0.2815), (7, true, "FAB", 0.0187), (7, true, "FGB", 0.0171),
        (7, true, "FCB", 0.826),
        (7, false, "FEB", 0.742), (7, false, "BDF", 0.187), (7, false, "FDB", 0.365), (7, false, "FCB", 0.201),
        (7, false, "BEF", 0.580), (7, false, "BCF", 0.105),

        (8, true, "BAF", 0.3501), (8, true, "FAB", 0.1227), (8, true, "BGF", 0.1664), (8, true, "FGB", 0.0050),
        (8, true, "FCB", 0.405), (8, true, "FFB", 1.715),
        (8, false, "BDF", 0.166),
    ];

    private const string Letters = "ABCDEFG";
    private const int B = 1, F = 5;

    // by mode, the F below (0) or above (1), the F first (0) or the B first (1), the letter between
    private static readonly double[,,,] Table = Build();

    private static double[,,,] Build()
    {
        var t = new double[9, 2, 2, 7];
        for (int m = 0; m < 9; m++)
            for (int side = 0; side < 2; side++)
                for (int first = 0; first < 2; first++)
                    for (int between = 0; between < 7; between++)
                        t[m, side, first, between] = 1;
        foreach (var (mode, below, figure, weight) in Weights)
            t[mode, below ? 0 : 1, figure[0] == 'F' ? 0 : 1, Letters.IndexOf(figure[1])] = weight;
        return t;
    }

    /// <summary>The letter (A = 0) of each mode's final: D, E, F, G.</summary>
    private static int FinalLetter(int mode) => 3 + (mode - 1) / 2;

    private static int Mod7(int v) => ((v % 7) + 7) % 7;

    /// <summary>The weight of singing <paramref name="last"/> after <paramref name="before"/> and
    /// <paramref name="middle"/> (steps from the final of <paramref name="mode"/>); 1 when the three
    /// are no F-and-B figure, when no note before is known, and in modes 1, 2, 5, 6 and 9.</summary>
    public static double Weight(int mode, int? before, int middle, int last)
    {
        if (before is not int first || mode is not (3 or 4 or 7 or 8)) return 1;
        int final = FinalLetter(mode), a = Mod7(first + final), c = Mod7(last + final);
        int fToB; // the steps from the F up to the B: 3 = the F a fourth below, -4 = a fifth above
        if (a == F && c == B) fToB = last - first;
        else if (a == B && c == F) fToB = first - last;
        else return 1;
        if (fToB is not (3 or -4)) return 1;
        return Table[mode, fToB == 3 ? 0 : 1, a == F ? 0 : 1, Mod7(middle + final)];
    }

    /// <summary>Whether the Profile keeps a word it has made: by a chance equal to the product of the
    /// weights of the word's F-and-B figures (each taken as 1 at most), the note before the word
    /// counted with its first two. A word with none is kept, and then nothing is drawn from
    /// <paramref name="rng"/>.</summary>
    public static bool Keeps(int mode, int? previousNote, IReadOnlyList<int> degrees, Random rng)
    {
        ArgumentNullException.ThrowIfNull(degrees);
        ArgumentNullException.ThrowIfNull(rng);
        double w = 1;
        for (int i = 0; i + 1 < degrees.Count; i++)
            w *= Math.Min(1, Weight(mode, i == 0 ? previousNote : degrees[i - 1], degrees[i], degrees[i + 1]));
        return w >= 1 || rng.NextDouble() < w;
    }
}
