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
    /// runs divide among scales, turns, leaps and repeated notes nearly as his do.</summary>
    public static IReadOnlyDictionary<string, double> Gesualdos { get; } = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["3 quavers: down, down"] = 6.8,   // 76
        ["3 quavers: down a third, up"] = 20.7,   // 45
        ["3 quavers: up, up"] = 5.3,   // 44
        ["3 quavers: same, same"] = 3.8,   // 43
        ["3 quavers: down, up"] = 1.8,   // 27
        ["3 quavers: up a third, same"] = 6.8,   // 23
        ["1 quaver and 2 semiquavers: up, up"] = 2.6,   // 21
        ["3 quavers: up a third, down a third"] = 9.1,   // 20
        ["3 quavers: down a third, up a third"] = 8.3,   // 18
        ["3 quavers: up, same"] = 2.8,   // 17
        ["1 quaver and 2 semiquavers: down, down"] = 1.3,   // 15
        ["3 quavers: down, down a third"] = 6.9,   // 15
        ["3 quavers: same, up"] = 2.3,   // 14
        ["3 quavers: down a third, down"] = 5.9,   // 13
        ["3 quavers: down, same"] = 1.9,   // 12
        ["3 quavers: up, down a third"] = 5.4,   // 12
        ["3 quavers: down a third, same"] = 3.0,   // 10
        ["3 quavers: up, up a third"] = 3.7,   // 8
        ["3 quavers: down, up a third"] = 3.2,   // 7
        ["3 quavers: up a third, up"] = 3.2,   // 7
        ["3 quavers: up, down"] = 0.3,   // 7
        ["3 quavers: up a third, down a fifth"] = 2.8,   // 6
        ["3 quavers: up a fourth, down"] = 2.3,   // 5
        ["3 quavers: up a fourth, same"] = 1.2,   // 4
        ["3 quavers: up a third, down"] = 1.8,   // 4
        ["3 quavers: up, down a fourth"] = 1.8,   // 4
        ["3 quavers: same, down a third"] = 0.9,   // 3
        ["4 quavers: down, down, down"] = 20.1,   // 111
        ["4 quavers: up, up, up"] = 16.3,   // 67
        ["4 semiquavers: down, down, down"] = 10.8,   // 60
        ["4 quavers: down, up, up"] = 5.9,   // 43
        ["4 quavers: down, down, up"] = 5.6,   // 41
        ["4 semiquavers: up, down, down"] = 3.6,   // 40
        ["4 quavers: down, up, down a third"] = 36.0,   // 39
        ["4 quavers: down, down, down a third"] = 29.5,   // 32
        ["4 quavers: down, down, up a third"] = 25.8,   // 28
        ["4 quavers: down a third, up, up"] = 23.0,   // 25
        ["4 quavers: same, same, same"] = 4.1,   // 23
        ["4 semiquavers: up, up, up"] = 5.1,   // 21
        ["4 quavers: up, down, down"] = 1.5,   // 17
        ["4 quavers: up, down, down a third"] = 14.7,   // 16
        ["4 semiquavers: down, up, up"] = 2.2,   // 16
        ["4 quavers: down a third, up, down a third"] = 13.9,   // 15
        ["4 quavers: same, down, down"] = 5.0,   // 15
        ["4 quavers: same, up, up"] = 4.6,   // 14
        ["4 quavers: up, down, up"] = 31.6,   // 13, back and forth
        ["4 quavers: up, up, down a third"] = 12.0,   // 13
        ["4 quavers: up, up, same"] = 4.3,   // 13
        ["4 quavers: down a third, up a third, up"] = 11.1,   // 12
        ["4 quavers: up a third, down, down"] = 11.1,   // 12
        ["4 quavers: same, up, down a third"] = 6.6,   // 11
        ["4 quavers: same, up, down"] = 1.3,   // 4
        ["4 quavers: down a fifth, up a third, up"] = 8.3,   // 9
        ["4 quavers: down, down, same"] = 3.0,   // 9
        ["4 quavers: up a third, down a third, up"] = 8.3,   // 9
        ["4 quavers: down a third, down, up"] = 7.4,   // 8
        ["4 quavers: down a third, up a fourth, up"] = 7.4,   // 8
        ["4 quavers: down a third, up a third, down"] = 7.4,   // 8
        ["4 quavers: same, same, up"] = 2.7,   // 8
        ["4 quavers: same, up a fourth, same"] = 4.1,   // 7
        ["4 quavers: up, up, down a fifth"] = 7.4,   // 8
        ["4 quavers: same, up a third, down a third"] = 4.1,   // 7
        ["2 quavers and 2 semiquavers: down, up, up"] = 0.8,   // 6
        ["2 semiquavers and 2 quavers: down, down, up"] = 0.8,   // 6
        ["4 quavers: down, down a third, up"] = 5.5,   // 6
        ["4 quavers: up a third, down a fifth, up"] = 5.5,   // 6
        ["4 quavers: same, up a third, up"] = 3.0,   // 5
        ["4 quavers: up, down a fourth, up"] = 4.5,   // 5
        ["4 quavers: up, up, down"] = 0.4,   // 5
        ["2 quavers and 2 semiquavers: down a third, up, up"] = 3.7,   // 4
        ["4 quavers: down a third, up a third, same"] = 2.4,   // 4
        ["4 quavers: same, down, down a third"] = 2.4,   // 4
        ["4 quavers: same, down, same"] = 1.4,   // 4
        ["4 quavers: same, up, down a fourth"] = 2.4,   // 4
        ["4 quavers: same, up, same"] = 1.4,   // 4
        ["4 quavers: up, down a third, up"] = 3.7,   // 4
        ["4 semiquavers: down, up, down a third"] = 2.8,   // 3
        ["3 quavers and 2 semiquavers: down, down, up, up"] = 17.2,   // 11
        ["3 quavers and 2 semiquavers: same, down a third, up, up"] = 26.7,   // 8
        ["5 quavers: down a third, down, down, up a third"] = 19.7,   // 3
        ["5 quavers: down, up, up, down a third"] = 19.7,   // 3
        ["5 quavers: up, down, down, down"] = 4.0,   // 3
        ["4 semiquavers and 2 quavers: up, up, down, up, same"] = 9.8,   // 15, back and forth
        ["6 quavers: down, down, up, up, up"] = 36.5,   // 14
        ["2 quavers and 4 semiquavers: up, up, up, down, up"] = 36.5,   // 10, back and forth
        ["6 quavers: down, down, down, down, down"] = 34.4,   // 10
        ["6 quavers: up, up, up, up, up"] = 41.6,   // 9
        ["6 quavers: up, up, down, down, down"] = 12.0,   // 7
        ["2 quavers and 4 semiquavers: same, up a fourth, down, up, up"] = 68.3,   // 6
        ["2 quavers and 4 semiquavers: same, up a fifth, down a third, up, up"] = 56.8,   // 5
        ["6 quavers: down, down, down, down, up"] = 13.1,   // 5
        ["6 quavers: up, up, up, up, down a third"] = 87.6,   // 5
        ["5 quavers and 2 semiquavers: down, down, down, down, up, up"] = 13.8,   // 3
        ["8 quavers: up, up, down, down, down, down, down"] = 36.8,   // 8
        ["8 quavers: up, up, down, down, down, down, up"] = 13.8,   // 3
    };

    /// <summary>The same shapes at weight 0: a style for which none was counted.</summary>
    public static IReadOnlyDictionary<string, double> NoneCounted { get; } = Gesualdos.Keys.ToDictionary(s => s, _ => 0.0, StringComparer.Ordinal);
}
