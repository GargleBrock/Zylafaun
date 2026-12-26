using System;
using System.Collections.Generic;
using System.Linq;

namespace Zylafaun.Services.Generators.Counterpoint;

/// <summary>
/// The shapes of Gesualdo's runs of quick notes, each with its weight (ruling C204 fourth
/// amendment, 2026-12-25). Counted in Gesualdo's 107 five-voice madrigals (2,398 runs of three or more
/// notes shorter than a crotchet, 654 shapes): the shapes that stand in three madrigals or more, and
/// those that stand in two and are sung four times or more (three times, from five notes on). A
/// shape of one madrigal only is that madrigal's own motif and is left out. Three of the shapes go back
/// and forth between two pitches (G, A, G, A). That figure stands inside 137 of Gesualdo's 2,398 runs, 6 in
/// 100, mostly in shapes of one madrigal; the user had it "allowed about as often as Gesualdo uses it"
/// (fifth amendment), so these three (38 runs) are weighted to be sung as often as all of the 137.
/// How a name is read: <see cref="Figures.RunShape"/>. The measurement: "Gesualdo's runs of quick notes, and
/// their shapes.md", in the research folder.
/// </summary>
public static class QuaverRunShapes
{
    /// <summary>Gesualdo's shapes, each with its weight and, beside it, the number of runs counted. The
    /// weights were fitted: drawn by the counts alone the program sang far fewer leaps than he does, since
    /// a leap finds fewer places than a step and many steps are composed already. With these the
    /// runs divide among scales, turns, leaps and repeated notes nearly as his do. Fitted again on 2026-12-25 (eleventh
    /// amendment): the three shapes that begin with a note, its neighbour, the note again and a leap (A, B, A, F) each
    /// by a count of its own, so that together they are sung a little less often than he has the figure (3.4 in 100 runs).
    /// These three were lowered on 2026-12-26 (twelfth amendment): no run stands over an altered note any more, and
    /// where the runs stand now the figure finds more places.</summary>
    public static IReadOnlyDictionary<string, double> Gesualdos { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["3 quavers: down, down"] = 5.1,   // 76
        ["3 quavers: down a third, up"] = 20.9,   // 45
        ["3 quavers: up, up"] = 3.9,   // 44
        ["3 quavers: same, same"] = 2.0,   // 43
        ["3 quavers: down, up"] = 1.3,   // 27
        ["3 quavers: up a third, same"] = 5.2,   // 23
        ["1 quaver and 2 semiquavers: up, up"] = 1.9,   // 21
        ["3 quavers: up a third, down a third"] = 9.2,   // 20
        ["3 quavers: down a third, up a third"] = 8.4,   // 18
        ["3 quavers: up, same"] = 1.6,   // 17
        ["1 quaver and 2 semiquavers: down, down"] = 0.97,   // 15
        ["3 quavers: down, down a third"] = 7.0,   // 15
        ["3 quavers: same, up"] = 1.3,   // 14
        ["3 quavers: down a third, down"] = 6.0,   // 13
        ["3 quavers: down, same"] = 1.1,   // 12
        ["3 quavers: up, down a third"] = 5.5,   // 12
        ["3 quavers: down a third, same"] = 2.3,   // 10
        ["3 quavers: up, up a third"] = 3.7,   // 8
        ["3 quavers: down, up a third"] = 3.2,   // 7
        ["3 quavers: up a third, up"] = 3.2,   // 7
        ["3 quavers: up, down"] = 0.22,   // 7
        ["3 quavers: up a third, down a fifth"] = 2.8,   // 6
        ["3 quavers: up a fourth, down"] = 2.3,   // 5
        ["3 quavers: up a fourth, same"] = 0.91,   // 4
        ["3 quavers: up a third, down"] = 1.8,   // 4
        ["3 quavers: up, down a fourth"] = 1.8,   // 4
        ["3 quavers: same, down a third"] = 0.68,   // 3
        ["4 quavers: down, down, down"] = 16.4,   // 111
        ["4 quavers: up, up, up"] = 13.0,   // 67
        ["4 semiquavers: down, down, down"] = 8.8,   // 60
        ["4 quavers: down, up, up"] = 4.6,   // 43
        ["4 quavers: down, down, up"] = 4.4,   // 41
        ["4 semiquavers: up, down, down"] = 2.9,   // 40
        ["4 quavers: down, up, down a third"] = 9.8,   // 39
        ["4 quavers: down, down, down a third"] = 32.6,   // 32
        ["4 quavers: down, down, up a third"] = 28.6,   // 28
        ["4 quavers: down a third, up, up"] = 25.5,   // 25
        ["4 quavers: same, same, same"] = 2.3,   // 23
        ["4 semiquavers: up, up, up"] = 4.1,   // 21
        ["4 quavers: up, down, down"] = 1.2,   // 17
        ["4 quavers: up, down, down a third"] = 3.2,   // 16
        ["4 semiquavers: down, up, up"] = 1.7,   // 16
        ["4 quavers: down a third, up, down a third"] = 15.4,   // 15
        ["4 quavers: same, down, down"] = 3.2,   // 15
        ["4 quavers: same, up, up"] = 2.9,   // 14
        ["4 quavers: up, down, up"] = 34.4,   // 13, back and forth
        ["4 quavers: up, up, down a third"] = 13.3,   // 13
        ["4 quavers: up, up, same"] = 2.7,   // 13
        ["4 quavers: down a third, up a third, up"] = 12.3,   // 12
        ["4 quavers: up a third, down, down"] = 12.3,   // 12
        ["4 quavers: same, up, down a third"] = 5.5,   // 11
        ["4 quavers: same, up, down"] = 0.83,   // 4
        ["4 quavers: down a fifth, up a third, up"] = 9.2,   // 9
        ["4 quavers: down, down, same"] = 1.9,   // 9
        ["4 quavers: up a third, down a third, up"] = 9.2,   // 9
        ["4 quavers: down a third, down, up"] = 8.2,   // 8
        ["4 quavers: down a third, up a fourth, up"] = 8.2,   // 8
        ["4 quavers: down a third, up a third, down"] = 8.2,   // 8
        ["4 quavers: same, same, up"] = 1.7,   // 8
        ["4 quavers: same, up a fourth, same"] = 3.4,   // 7
        ["4 quavers: up, up, down a fifth"] = 8.2,   // 8
        ["4 quavers: same, up a third, down a third"] = 3.4,   // 7
        ["2 quavers and 2 semiquavers: down, up, up"] = 0.62,   // 6
        ["2 semiquavers and 2 quavers: down, down, up"] = 0.62,   // 6
        ["4 quavers: down, down a third, up"] = 6.1,   // 6
        ["4 quavers: up a third, down a fifth, up"] = 6.1,   // 6
        ["4 quavers: same, up a third, up"] = 2.5,   // 5
        ["4 quavers: up, down a fourth, up"] = 5.0,   // 5
        ["4 quavers: up, up, down"] = 0.32,   // 5
        ["2 quavers and 2 semiquavers: down a third, up, up"] = 4.1,   // 4
        ["4 quavers: down a third, up a third, same"] = 2.0,   // 4
        ["4 quavers: same, down, down a third"] = 2.0,   // 4
        ["4 quavers: same, down, same"] = 0.89,   // 4
        ["4 quavers: same, up, down a fourth"] = 2.0,   // 4
        ["4 quavers: same, up, same"] = 0.89,   // 4
        ["4 quavers: up, down a third, up"] = 4.1,   // 4
        ["4 semiquavers: down, up, down a third"] = 0.12,   // 3
        ["3 quavers and 2 semiquavers: down, down, up, up"] = 14.9,   // 11
        ["3 quavers and 2 semiquavers: same, down a third, up, up"] = 24.7,   // 8
        ["5 quavers: down a third, down, down, up a third"] = 24.2,   // 3
        ["5 quavers: down, up, up, down a third"] = 24.2,   // 3
        ["5 quavers: up, down, down, down"] = 3.5,   // 3
        ["4 semiquavers and 2 quavers: up, up, down, up, same"] = 5.3,   // 15, back and forth
        ["6 quavers: down, down, up, up, up"] = 32.8,   // 14
        ["2 quavers and 4 semiquavers: up, up, up, down, up"] = 61.4,   // 10, back and forth
        ["6 quavers: down, down, down, down, down"] = 32.3,   // 10
        ["6 quavers: up, up, up, up, up"] = 38.2,   // 9
        ["6 quavers: up, up, down, down, down"] = 11.0,   // 7
        ["2 quavers and 4 semiquavers: same, up a fourth, down, up, up"] = 65.4,   // 6
        ["2 quavers and 4 semiquavers: same, up a fifth, down a third, up, up"] = 54.4,   // 5
        ["6 quavers: down, down, down, down, up"] = 11.8,   // 5
        ["6 quavers: up, up, up, up, down a third"] = 111.6,   // 5
        ["5 quavers and 2 semiquavers: down, down, down, down, up, up"] = 15.6,   // 3
        ["8 quavers: up, up, down, down, down, down, down"] = 41.5,   // 8
        ["8 quavers: up, up, down, down, down, down, up"] = 15.6,   // 3
    };

    /// <summary>The same shapes at weight 0: a style for which none was counted.</summary>
    public static IReadOnlyDictionary<string, double> NoneCounted { get; } = Gesualdos.Keys.ToDictionary(s => s, _ => 0.0, StringComparer.Ordinal);
}
