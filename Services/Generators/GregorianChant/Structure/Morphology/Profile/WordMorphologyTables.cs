using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;
using W = Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile.WordMorphologyReweighting;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.Profile;

/// <summary>
/// The tables of one word kind in one mode as the generator is to read them: every table
/// shares summing to one, already blended by the ruled chain and re-weighted by the
/// resolved knobs and sliders. Entry and exit are counted from the anchors the row names.
/// </summary>
public sealed record WordMorphologyRowTables
{
    public required string Kind { get; init; }
    public required int Mode { get; init; }
    public required string EntryAnchor { get; init; }
    public required string ExitAnchor { get; init; }
    public required ImmutableDictionary<int, double> NoteCount { get; init; }
    public required ImmutableDictionary<int, double> Entry { get; init; }
    public required ImmutableDictionary<int, double> Exit { get; init; }
    public required ImmutableArray<ImmutableDictionary<int, double>> AmbitusByLengthBand { get; init; }
    public required ImmutableArray<ImmutableArray<double>> ContourByRangeGroup { get; init; }
    public required ImmutableArray<ImmutableArray<double>> ApexByContour { get; init; }
    public required ImmutableArray<ImmutableDictionary<int, double>> MoveAfterMove { get; init; }
    public required ImmutableDictionary<int, double> InnerNotes { get; init; }
    public required ImmutableDictionary<int, double> Join { get; init; }

    /// <summary>The suite's hand value for the inner-notes table's weight in the fill.</summary>
    public required double InnerNotesStrength { get; init; }

    /// <summary>A cadence row's Gregorian closing figures in this mode (ninety-third
    /// amendment), degrees from the final, weighted by corpus count; empty for every other
    /// row. Always the mode's own row's.</summary>
    public ImmutableArray<WordMorphologyFigure> ClosingFigures { get; init; } = [];

    /// <summary>The resolved slider: the chance that a cadence word's figure is drawn from the
    /// user's cells (0 = the Gregorian figures always).</summary>
    public double UserCellProbability { get; init; }
}

/// <summary>
/// Reads one kind's tables in one mode from a library version (D294 seventy-first to
/// eighty-seventh amendments):
/// <list type="bullet">
/// <item>NOTE COUNT — the mode's row where it has 30 words or more, else the all-modes row
/// (the standing fallback, seventy-first amendment (1)); ENTRY and EXIT — the mode's row
/// however few its words, the all-modes row only where the mode has none (ninety-second);
/// then the low / typical / high knobs (seventy-third).</item>
/// <item>AMBITUS per length band, CONTOUR per range group, APEX per contour class — the
/// mode's row BLENDED with the all-modes row's same band, group or class at 30
/// (seventy-second, seventy-fourth); the ambitus knobs move every band together; the
/// shape sliders, then the named knobs (eighty-second).</item>
/// <item>MOVE-AFTER-MOVE and INNER NOTES — the mode's row blended with the all-modes row
/// at 30 (seventy-seventh, seventy-ninth); for the closing kinds, the all-modes row itself
/// blended first with the NEAREST CATALOGUE KIND's same-mode table (eighty-sixth); then
/// the per-cell or per-degree sliders and the named knobs (eighty-fourth, eighty-fifth).</item>
/// <item>JOIN — the kind's all-modes row (seventy-fifth); a kind that has none (the Amen,
/// whose units do not carry the note before them) takes its nearest kind's.</item>
/// </list>
/// A tract asked in a mode with no row reads the pooled all-modes row (sixty-sixth), and
/// beneath it Termination in the asked mode.
/// </summary>
public static class WordMorphologyTables
{
    /// <summary>The nearest catalogue kind of each kind counted from the Cantus Database
    /// folder (eighty-sixth amendment (3)); [DESIGNER].</summary>
    public static readonly ImmutableDictionary<string, string> NearestCatalogueKind = new Dictionary<string, string>
    {
        ["HighOpening"] = "Initium",
        ["ConjunctiveClosure"] = "Termination",
        ["SoftDescentClosure"] = "Termination",
        ["FinalisLandingClosure"] = "Termination",
        ["EmphaticFinalisLandingClosure"] = "Termination",
    }.ToImmutableDictionary();

    /// <summary>The kind's tables in <paramref name="mode"/>; null when the library holds no
    /// row of the kind.</summary>
    /// <param name="recitingTone">The mode's reciting tone, in degrees from the final (the
    /// inner-notes knob "toward the reciting tone").</param>
    public static WordMorphologyRowTables? Resolve(
        WordMorphologyLibrary library, string kind, int mode, int recitingTone,
        WordKindKnobs? knobs = null, double innerNotesStrength = WordMorphologySettings.DefaultInnerNotesStrength,
        int minUnitsPerRow = 30, int levelAmbitusMax = 1)
    {
        var all = library.Rows.FirstOrDefault(r => r.Kind == kind && r.Mode == 0);
        var own = library.Rows.FirstOrDefault(r => r.Kind == kind && r.Mode == mode && mode != 0);
        if (all is null && own is null) return null;
        var outline = own is not null && (own.Units >= minUnitsPerRow || all is null) ? own : all!;
        // the first and last notes from the mode's own words however few (ninety-second amendment):
        // a table counted from the final, pooled over modes whose reciting tones differ, lands
        // where the large modes land
        var ends = own is not null && !own.Entry.IsDefaultOrEmpty && !own.Exit.IsDefaultOrEmpty ? own : outline;
        var shapeOwn = own ?? all!;
        var shapePrior = own is null ? null : all;
        knobs ??= new WordKindKnobs();

        // the nearest kind's same-mode tables, the closing kinds' prior beneath their all-modes row
        WordMorphologyRowTables? nearest = NearestCatalogueKind.TryGetValue(kind, out var nk)
            ? Resolve(library, nk, mode, recitingTone, null, innerNotesStrength, minUnitsPerRow, levelAmbitusMax)
            : null;

        // counted fields
        var noteCount = W.ReweightCounted(W.SharesOf(outline.NoteCount), knobs.NoteCount);
        var entry = W.ReweightCounted(W.SharesOf(ends.Entry), knobs.Entry);
        var exit = W.ReweightCounted(W.SharesOf(ends.Exit), knobs.Exit);

        // ambitus per length band, the knobs moving every band together
        var ambitus = Enumerable.Range(0, 3).Select(b =>
        {
            var blended = W.Blend(BandOf(shapeOwn.Shapes.AmbitusByLengthBand, b),
                shapePrior is null ? null : W.SharesOf(BandOf(shapePrior.Shapes.AmbitusByLengthBand, b)));
            return W.ReweightCounted(blended, knobs.Ambitus);
        }).ToImmutableArray();

        // contour per range group, then its sliders and the two named knobs
        var contourMultipliers = knobs.ContourShares ?? [];
        var contour = Enumerable.Range(0, 3).Select(g =>
        {
            var blended = W.Blend(RowOf(shapeOwn.Shapes.ContourByRangeGroup, g, 6),
                shapePrior is null ? null : RowOf(shapePrior.Shapes.ContourByRangeGroup, g, 6));
            var m = Enumerable.Range(0, 6).Select(c => contourMultipliers
                .LastOrDefault(s => s.RangeGroup == g && s.Contour == c)?.Multiplier ?? 1.0).ToList();
            return W.Reweight(blended, m,
            [
                (knobs.ContourRisingFalling ?? 0, W.RisingFalling),
                (knobs.ContourArchedStraight ?? 0, W.ArchedStraight),
            ]);
        }).ToImmutableArray();

        // apex third per contour class
        var apexMultipliers = knobs.ApexShares ?? [];
        var apex = Enumerable.Range(0, 6).Select(c =>
        {
            var blended = W.Blend(RowOf(shapeOwn.Shapes.ApexByContour, c, 3),
                shapePrior is null ? null : RowOf(shapePrior.Shapes.ApexByContour, c, 3));
            var m = Enumerable.Range(0, 3).Select(a => apexMultipliers
                .LastOrDefault(s => s.Contour == c && s.ApexThird == a)?.Multiplier ?? 1.0).ToList();
            return W.Reweight(blended, m, [(knobs.ApexEarlyLate ?? 0, W.EarlyLate)]);
        }).ToImmutableArray();

        // move-after-move, line by line
        var moveCells = knobs.MoveCells ?? [];
        var moves = Enumerable.Range(0, 6).Select(line =>
        {
            IReadOnlyDictionary<int, double>? allLine = null;
            if (shapePrior is not null || nearest is not null)
            {
                var allRow = shapePrior ?? shapeOwn;
                var nearestLine = nearest?.MoveAfterMove[line];
                allLine = W.Blend(BandOf(allRow.Shapes.MoveAfterMove, line), nearestLine);
            }
            var blended = shapePrior is null && nearest is not null
                ? allLine!
                : W.Blend(BandOf(shapeOwn.Shapes.MoveAfterMove, line), shapePrior is null ? null : allLine);
            var m = moveCells.Where(s => s.Line == line).ToDictionary(s => s.Move, s => s.Multiplier);
            return W.Reweight(blended, m,
            [
                (knobs.MoveRepeat ?? 0, W.Repeat),
                (knobs.MoveLeapWidth ?? 0, W.LeapWidth),
                (knobs.MoveUpDown ?? 0, W.UpDown),
                (knobs.MoveTurnBackCarryOn ?? 0, mv => W.TurnBackCarryOn(line, mv)),
                (knobs.MoveTurnBackAfterLeap ?? 0, mv => W.TurnBackAfterLeap(line, mv)),
            ]);
        }).ToImmutableArray();

        // inner notes
        IReadOnlyDictionary<int, double>? innerAll = null;
        if (shapePrior is not null || nearest is not null)
            innerAll = W.Blend((shapePrior ?? shapeOwn).Shapes.InnerNotes, nearest?.InnerNotes);
        var innerBlended = shapePrior is null && nearest is not null
            ? innerAll!
            : W.Blend(shapeOwn.Shapes.InnerNotes, shapePrior is null ? null : innerAll);
        int typical = W.Percentile(innerBlended, 50);
        var inner = W.Reweight(innerBlended,
            (knobs.InnerDegrees ?? []).ToDictionary(s => s.Degree, s => s.Multiplier),
            [
                (knobs.InnerTowardFinal ?? 0, W.TowardFinal),
                (knobs.InnerTowardRecitingTone ?? 0, d => d == recitingTone ? 1 : 0),
                (knobs.InnerHighLow ?? 0, W.HighLow),
                (knobs.InnerNarrowWide ?? 0, d => W.NarrowWide(d, typical)),
            ]);

        // the join: the kind's all-modes row, else its nearest kind's
        var joinRow = all ?? shapeOwn;
        var join = joinRow.Shapes.Join.IsDefaultOrEmpty && nearest is not null
            ? nearest.Join
            : W.SharesOf(joinRow.Shapes.Join);

        return new WordMorphologyRowTables
        {
            Kind = kind,
            Mode = mode,
            EntryAnchor = ends.EntryAnchor,
            ExitAnchor = ends.ExitAnchor,
            NoteCount = noteCount,
            Entry = entry,
            Exit = exit,
            AmbitusByLengthBand = ambitus,
            ContourByRangeGroup = contour,
            ApexByContour = apex,
            MoveAfterMove = moves,
            InnerNotes = inner,
            Join = join,
            InnerNotesStrength = Math.Clamp(innerNotesStrength, 0.0, 1.0),
            ClosingFigures = ClosingFigures.IsCadenceRow(kind) && own is not null && own.FiguresCountedFrom == "final"
                ? own.Figures
                : [],
            UserCellProbability = Math.Clamp(knobs.UserCellProbability ?? 0.0, 0.0, 1.0),
        };
    }

    private static ImmutableArray<WeightedCount> BandOf(ImmutableArray<ImmutableArray<WeightedCount>> table, int index)
        => table.IsDefaultOrEmpty || index >= table.Length ? [] : table[index];

    private static IReadOnlyList<double> RowOf(ImmutableArray<ImmutableArray<double>> table, int index, int width)
        => table.IsDefaultOrEmpty || index >= table.Length ? new double[width] : table[index];
}
