using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic.CorpusDefaults;

/// <summary>
/// One measured initium figure: the opening degree pattern (relative to the
/// final), how many melodies in the scope open with it, and its share.
/// </summary>
public sealed record MeasuredInitiumFigure(
    ImmutableArray<int> Degrees, int Count, double Share);

/// <summary>Per-category phrase-span statistics feeding a profile-table row.</summary>
public sealed record MeasuredSpanCategory
{
    /// <summary>Opening / Sustained / Body / Terminal (the measurable four).</summary>
    public required string Category { get; init; }
    public required int SpanCount { get; init; }
    public required int NotesLow { get; init; }
    public required int NotesMedian { get; init; }
    public required int NotesHigh { get; init; }
    /// <summary>Median first degree of spans in this category (relative to the final).</summary>
    public required double MedianStartDegree { get; init; }
    /// <summary>Median last degree of spans in this category.</summary>
    public required double MedianEndDegree { get; init; }
    /// <summary>Mean of (last − first) degree over the category's spans.</summary>
    public required double MeanNetChange { get; init; }
    /// <summary>Share of the category's up-moves minus its down-moves, in [−1, 1] —
    /// the direct evidence for the row's ascent bias.</summary>
    public required double UpMinusDownShare { get; init; }
}

/// <summary>
/// Everything measured for one scope — the global aggregate or a single mode.
/// </summary>
public sealed record WalkerScopeStatistics
{
    /// <summary>"global", or "mode N".</summary>
    public required string Scope { get; init; }
    public required int MelodyCount { get; init; }
    /// <summary>False when the scope is thinner than MinMelodiesPerMode — its
    /// values are reported but the landing falls back to global (his 3b).</summary>
    public required bool Landable { get; init; }

    // ── Openings ────────────────────────────────────────────────────────────
    /// <summary>Start-degree distribution (degree → count), descending by count.</summary>
    public required ImmutableArray<(int Degree, int Count)> StartDegrees { get; init; }
    /// <summary>Proposed per-scope start weights, largest scaled to
    /// StartWeightScaleMax: (finalis, mediant, subfinal) in the hand knobs'
    /// terms — finalis = degree 0, subfinal = below 0, mediant = above 0.</summary>
    public required (int Finalis, int Mediant, int Subfinal) ProposedStartWeights { get; init; }
    /// <summary>Figure length → the measured table (count ≥ MinFigureCount),
    /// descending by count. The sampled-table mass is the covered share.</summary>
    public required ImmutableDictionary<int, ImmutableArray<MeasuredInitiumFigure>> Figures { get; init; }
    /// <summary>Figure length → share of the scope's melodies whose opening is
    /// in the table (the rest would take the walker fallback).</summary>
    public required ImmutableDictionary<int, double> FigureTableCoverage { get; init; }

    // ── Motion ──────────────────────────────────────────────────────────────
    /// <summary>Successive-move magnitude distribution (0 = repeat, 1 = step, …).</summary>
    public required ImmutableArray<(int Magnitude, int Count)> MoveMagnitudes { get; init; }
    public required double RepeatShare { get; init; }
    /// <summary>Proposed Step/Third/Fourth/Fifth weights, Step anchored at
    /// StepWeightAnchor, from non-repeat move shares.</summary>
    public required (double Step, double Third, double Fourth, double Fifth) ProposedIntervalWeights { get; init; }
    /// <summary>Largest move magnitude observed (the MaxLeap evidence).</summary>
    public required int MaxLeapObserved { get; init; }
    /// <summary>Moves larger than a fifth (magnitude ≥ 5): count and share —
    /// the report's caveat column for MaxLeap.</summary>
    public required (int Count, double Share) BeyondFifthMoves { get; init; }

    // ── Post-leap recovery (fourths = magnitude 3, fifths = magnitude 4) ────
    public required MeasuredLeapRecovery FourthRecovery { get; init; }
    public required MeasuredLeapRecovery FifthRecovery { get; init; }

    // ── Conjunct evidence ───────────────────────────────────────────────────
    /// <summary>Step share among non-repeat moves (the conjunct-dial evidence).</summary>
    public required double StepShareOfMoves { get; init; }
    /// <summary>Non-step moves per ConjunctWindowMoves-move window: low/median/high
    /// band percentiles (the ConjunctRegime budget evidence).</summary>
    public required (int Low, int Median, int High) NonStepPerWindow { get; init; }

    // ── Recitation ──────────────────────────────────────────────────────────
    /// <summary>Median share of a melody's notes on its recitation axis.</summary>
    public required double MedianAxisShare { get; init; }
    /// <summary>Median axis share WITHIN recitation spans (the repercussion-dial proposal).</summary>
    public required double RecitationSpanAxisShare { get; init; }
    /// <summary>Repeated-sounding run lengths at the axis: median, and the
    /// RunMaxPercentile value (the RunMax proposal).</summary>
    public required (int Median, int AtPercentile) AxisRunLengths { get; init; }

    // ── Register ────────────────────────────────────────────────────────────
    /// <summary>Ambitus band: (low percentile of lowest degrees, high percentile
    /// of highest degrees) and the absolute extremes.</summary>
    public required (int LowBand, int HighBand, int Min, int Max) Ambitus { get; init; }

    // ── Spans → profile rows ────────────────────────────────────────────────
    public required ImmutableArray<MeasuredSpanCategory> SpanCategories { get; init; }
}

/// <summary>What the corpus does after a leap of one magnitude.</summary>
public sealed record MeasuredLeapRecovery
{
    public required int LeapCount { get; init; }
    /// <summary>Share whose NEXT move is contrary to the leap.</summary>
    public required double ContraryShare { get; init; }
    /// <summary>Share whose next move is a contrary STEP (the classic recovery).</summary>
    public required double ContraryStepShare { get; init; }
    /// <summary>Share whose next move continues in the leap's direction.</summary>
    public required double SameDirectionShare { get; init; }
    /// <summary>Median contrary stepwise degrees accumulated within
    /// RecoveryWindowIntervals after the leap (the leap-debt evidence).</summary>
    public required double MedianRecoveryExtent { get; init; }
}

/// <summary>The whole measurement: scopes plus the options that produced them.</summary>
public sealed record WalkerCorpusReport
{
    public required WalkerCorpusMeasurementOptions Options { get; init; }
    public required int TotalMelodies { get; init; }
    public required int MeasuredMelodies { get; init; }
    /// <summary>Global first, then modes 1–8 ascending.</summary>
    public required ImmutableArray<WalkerScopeStatistics> Scopes { get; init; }
}
