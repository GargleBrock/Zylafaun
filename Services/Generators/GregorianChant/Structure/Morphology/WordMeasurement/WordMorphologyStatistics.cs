using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Structure.Morphology.WordMeasurement;

/// <summary>A labeled count (histogram bucket, census row).</summary>
public readonly record struct CountBucket(string Label, long Count);

/// <summary>An integer-valued histogram entry.</summary>
public readonly record struct DegreeCount(int Value, int Count);

/// <summary>A unit degree-shape with its occurrence count.</summary>
public readonly record struct ShapeCount(string Shape, int Count);

/// <summary>
/// One measured kind × scope row: the ten D294 dimensions of one word kind in
/// one scope (global, one mode, or the mode-0 annex). UnitCount counts
/// classified word-evidence units (D296: one morpheme each, except Tenor
/// units, which merge morpheme runs, and the terminal-melisma units, which
/// are one syllable). Entry/exit are relative to the kind's functional
/// anchor; the anchor names say which.
/// </summary>
public sealed record MeasuredWordKindRow
{
    public required string Kind { get; init; }
    public required string Scope { get; init; }
    public required int UnitCount { get; init; }
    public required int MelodyCount { get; init; }
    public required bool Landable { get; init; }

    // d1 — note count
    public required int NotesLow { get; init; }
    public required int NotesMedian { get; init; }
    public required int NotesHigh { get; init; }
    public required ImmutableArray<DegreeCount> NoteCountHistogram { get; init; }

    // d2/d3 — entry and exit windows relative to the functional anchor
    public required string EntryAnchorName { get; init; }
    public required string ExitAnchorName { get; init; }
    public required double EntryMedian { get; init; }
    public required ImmutableArray<DegreeCount> EntryHistogram { get; init; }
    public required double ExitMedian { get; init; }
    public required ImmutableArray<DegreeCount> ExitHistogram { get; init; }

    // d4 — contour class, apex position
    public required ImmutableArray<CountBucket> ContourCounts { get; init; }
    public required ImmutableArray<CountBucket> ApexPositionCounts { get; init; }

    // d5 — ambitus and register band
    public required int AmbitusLow { get; init; }
    public required int AmbitusMedian { get; init; }
    public required int AmbitusHigh { get; init; }
    public required ImmutableArray<CountBucket> RegisterBandCounts { get; init; }

    // d6/d7 — interval classes (d7's repercussion share is the Unison class)
    public required ImmutableArray<CountBucket> IntervalClassCounts { get; init; }
    public required double AscendingShareOfDirectedMoves { get; init; }
    public required double RepercussionShare { get; init; }
    public required double InitiumLeapToAxisShare { get; init; }

    // d8 — formula concentration
    public required int DistinctShapes { get; init; }
    public required double TopShapeCoverage { get; init; }
    public required ImmutableArray<ShapeCount> TopShapes { get; init; }

    // d9 — seam to the next word
    public required ImmutableArray<CountBucket> SeamCounts { get; init; }

    // B♭ standing of the row's notes
    public required int FlatMarked { get; init; }
    public required int FlatInferred { get; init; }
    public required int FlatUndecided { get; init; }

    /// <summary>The PHASE 2 shape tables of the row (D294 seventy-second to seventy-ninth
    /// amendments), counted for the word-morphology library (eighty-eighth amendment).
    /// Null on rows built without them.</summary>
    public WordShapeTables? ShapeTables { get; init; }
}

/// <summary>An integer value with its weight: a count, or for a kind measured with the
/// ISS-247 balancing (the Amen, D294 sixty-ninth amendment) a weighted count. Written to
/// JSON as the pair <c>[value, weight]</c>, which keeps the shipped library small.</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(WeightedCountJsonConverter))]
public readonly record struct WeightedCount(int Value, double Weight);

/// <summary>Reads and writes a <see cref="WeightedCount"/> as the JSON pair <c>[value, weight]</c>.</summary>
public sealed class WeightedCountJsonConverter : System.Text.Json.Serialization.JsonConverter<WeightedCount>
{
    public override WeightedCount Read(ref System.Text.Json.Utf8JsonReader reader, System.Type typeToConvert, System.Text.Json.JsonSerializerOptions options)
    {
        if (reader.TokenType != System.Text.Json.JsonTokenType.StartArray) throw new System.Text.Json.JsonException("a weighted count is a [value, weight] pair");
        reader.Read();
        int value = reader.GetInt32();
        reader.Read();
        double weight = reader.GetDouble();
        reader.Read();
        if (reader.TokenType != System.Text.Json.JsonTokenType.EndArray) throw new System.Text.Json.JsonException("a weighted count is a [value, weight] pair");
        return new WeightedCount(value, weight);
    }

    public override void Write(System.Text.Json.Utf8JsonWriter writer, WeightedCount count, System.Text.Json.JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(count.Value);
        writer.WriteNumberValue(count.Weight);
        writer.WriteEndArray();
    }
}

/// <summary>
/// The tables Phase 2 of the word-morphology rebuild added to a measured row, each a
/// weighted histogram (D294 seventy-second to seventy-ninth amendments).
/// </summary>
public sealed record WordShapeTables
{
    /// <summary>The ambitus histogram of each LENGTH BAND, in the order 1–3, 4–8, 9 or more
    /// notes (seventy-second amendment).</summary>
    public required ImmutableArray<ImmutableArray<WeightedCount>> AmbitusByLengthBand { get; init; }

    /// <summary>The contour weights of each RANGE GROUP — a step or less, two or three steps,
    /// four or more — each in the measurement's contour-label order (seventy-fourth).</summary>
    public required ImmutableArray<ImmutableArray<double>> ContourByRangeGroup { get; init; }

    /// <summary>The apex-third weights (early, middle, late) of each contour class, in the
    /// contour-label order (seventy-fourth amendment (5)).</summary>
    public required ImmutableArray<ImmutableArray<double>> ApexByContour { get; init; }

    /// <summary>The MOVE-AFTER-MOVE table (seventy-seventh amendment): for each previous move
    /// — none, repeat, step up, step down, a third or more up, a third or more down — the
    /// histogram of the next move in degrees, clamped to an octave either way.</summary>
    public required ImmutableArray<ImmutableArray<WeightedCount>> MoveAfterMove { get; init; }

    /// <summary>The INNER NOTES' degrees from the final — every note of a word but its first
    /// and last (seventy-ninth amendment); words whose final is unknown are left out.</summary>
    public required ImmutableArray<WeightedCount> InnerNotes { get; init; }

    /// <summary>The JOIN: a word's first note minus the note just before it in its melody
    /// (seventy-fifth amendment); a word that opens its melody, or whose note before is
    /// not known, is left out.</summary>
    public required ImmutableArray<WeightedCount> Join { get; init; }
}

/// <summary>One dimension-10 test row (one mode or maneria group, one kind, one dimension).</summary>
public sealed record ModeDependenceRow(
    string Kind,
    string Dimension,
    string Group,
    int GroupN,
    int RestN,
    double G,
    int Dof,
    double PValue,
    double HolmAdjustedP,
    bool Significant,
    double CramersV,
    double JsdBits,
    int MergedBins);

/// <summary>The dimension-10 verdict for one kind × dimension.</summary>
public sealed record DimensionVerdict(
    string Kind,
    string Dimension,
    string Verdict,
    string Basis);

/// <summary>The C5 flexa observable, aggregated per scope.</summary>
public sealed record FlexaModeRow(
    string Scope,
    int FigureCount,
    int EligibleCount,
    int ReturnCount,
    int DropCount,
    ImmutableArray<DegreeCount> DepthDegreeCounts,
    ImmutableArray<DegreeCount> DepthSemitoneCounts,
    ImmutableArray<DegreeCount> LengthNoteCounts);

/// <summary>One documented initium candidate's standing against the corpus (C2/C3).</summary>
public sealed record InitiumCandidateMatch(
    int Mode,
    string Label,
    string Source,
    double? DocumentedWeight,
    string DegreeSequence,
    int PrefixMatchCount,
    int ExactMatchCount,
    int ModeInitiumCount);

/// <summary>The C4 evidence for one mode: which above-final degree dominates.</summary>
public sealed record DominantDegreeRow(
    int Mode,
    int MelodyCount,
    ImmutableArray<DegreeCount> PerMelodyDominantCounts,
    ImmutableArray<DegreeCount> AboveFinalNoteCounts);

/// <summary>The whole Phase-1 report.</summary>
public sealed record WordMorphologyReport
{
    public required WordMorphologyMeasurementOptions Options { get; init; }

    // Census
    public required int TotalEntries { get; init; }
    public required int FullMelodies { get; init; }
    public required int TruncatedExcluded { get; init; }
    public required int OffFinalExcluded { get; init; }
    public required int CutIncipitsExcluded { get; init; }
    public required int KnownModeMeasured { get; init; }
    public required int ModeZeroMeasured { get; init; }
    public required int PositionallyClassifiedKnownMode { get; init; }
    public required int PositionallyClassifiedModeZero { get; init; }
    public required ImmutableArray<CountBucket> GenreCensus { get; init; }
    public required ImmutableArray<CountBucket> ModeCensus { get; init; }

    public required ImmutableArray<MeasuredWordKindRow> Rows { get; init; }
    public required ImmutableArray<ModeDependenceRow> ModeTests { get; init; }
    public required ImmutableArray<ModeDependenceRow> ManeriaTests { get; init; }
    public required ImmutableArray<DimensionVerdict> Verdicts { get; init; }
    public required ImmutableArray<FlexaModeRow> FlexaRows { get; init; }
    public required ImmutableArray<InitiumCandidateMatch> InitiumCandidates { get; init; }
    public required ImmutableArray<DominantDegreeRow> DominantDegreeRows { get; init; }

    // C6 — the unbiased interior-mark landings (known-mode truncated melodies)
    public required int InteriorMarkMelodyCount { get; init; }
    public required int InteriorMarkLandingCount { get; init; }
    public required ImmutableArray<DegreeCount> InteriorMarkLandings { get; init; }
    public required int InteriorMarkTerminalOnFinal { get; init; }
    public required int InteriorMarkTerminalCount { get; init; }

    // C6 — where the interior cadence-matched morphemes land (the cadence
    // table's own targets, by construction). Under the D294 eleventh
    // amendment the final-landing ones are the InternalTermination row and
    // the rest are the Mediatio rows.
    public required int InteriorCadenceLandingsOnFinal { get; init; }
    public required int InteriorCadenceLandingsOnTenor { get; init; }
    public required int InteriorCadenceLandingsElsewhere { get; init; }

    // ChainedMelisma positions (D294 sixteenth amendment): Interior,
    // InLastWord, EndsMelody, for modes 1–8 and the mode-0 annex.
    public required ImmutableArray<CountBucket> ChainPositionsKnownMode { get; init; }
    public required ImmutableArray<CountBucket> ChainPositionsModeZero { get; init; }

    // C1/C8 — initium length evidence
    public required int TwoNoteInitiumCount { get; init; }
    public required int TwoNoteInitiumRisingFourthOrFifth { get; init; }
    public required int InitiumCount { get; init; }
    public required int InitiumsBeyondFive { get; init; }
    public required int InitiumsBeyondTwelve { get; init; }
}
