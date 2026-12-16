using System.Collections.Immutable;

namespace Zylafaun.Services.Generators.GregorianChant.Stochastic.CorpusDefaults;

// ─────────────────────────────────────────────────────────────────────────────
// Ruling D248 (2026-08-26): the walker's initial and default parameters are
// corpus-shaped — all of them — and the openings are corpus-shaped. His four
// design answers (ISS-200, same day): (1) openings = a per-mode initium figure
// (his term at the time was "incipit"; renamed under D287, 2026-09-06)
// table sampled by seed, present mechanism as the thin-data fallback; (2) a
// per-mode figure distribution is aggregate statistics under D220; (3) measure
// per mode, land per-mode values only where modes genuinely differ; (4) the
// [HAND] engine constants keep their hand values — no calibration loop.
//
// This pipeline MEASURES and REPORTS (Design, etc/WALKER_CORPUS_DEFAULTS.md).
// No default changes until he has reviewed the report — the D232 gate pattern.
//
// EVERY number in this file is a [DESIGNER] value (his 2026-08-13 order:
// hard-coded weights are knob candidates, name them). Each is surfaced in the
// rendered report for his review.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// The knobs of the walker-defaults corpus measurement (D248/ISS-200). One
/// record, so a report can print exactly the values that produced it.
/// </summary>
public sealed record WalkerCorpusMeasurementOptions
{
    public static WalkerCorpusMeasurementOptions Default { get; } = new();

    /// <summary>
    /// [DESIGNER] Whether mode-0 full melodies join the GLOBAL scope under the
    /// D232 assumptions (final = last note; empirical recitation axis). They can
    /// never join a per-mode scope — they carry no mode. Default false: the
    /// per-mode landing rule (his 3b) makes the global scope a fallback, and a
    /// fallback built only from mode-labeled evidence is the cleaner baseline.
    /// </summary>
    public bool IncludeModeZeroInGlobal { get; init; } = false;

    /// <summary>
    /// [DESIGNER] Fewest melodies a mode needs for its own scope to be landable;
    /// a thinner mode is still reported but marked FALLBACK-TO-GLOBAL (his 3b).
    /// Default 30 (admits modes 5 at 36 and up; mode 6 at 15 falls back).
    /// </summary>
    public int MinMelodiesPerMode { get; init; } = 30;

    // ── Openings (his 1b(i): the initium figure table) ──────────────────────

    /// <summary>[DESIGNER] Figure lengths measured for the initium table. Default 3 and 4.</summary>
    public ImmutableArray<int> FigureLengths { get; init; } = [3, 4];

    /// <summary>[DESIGNER] How many top figures each scope reports per length. Default 12.</summary>
    public int TopFiguresReported { get; init; } = 12;

    /// <summary>
    /// [DESIGNER] A figure must occur at least this many times in a scope to
    /// enter the sampled table (rarer figures fall into the walker-fallback
    /// mass). Default 3.
    /// </summary>
    public int MinFigureCount { get; init; } = 3;

    /// <summary>
    /// [DESIGNER] Opening start-weight proposal scaling: shares are scaled so
    /// the largest weight equals this integer (the hand FinalisStartWeight is
    /// 8). Default 8.
    /// </summary>
    public int StartWeightScaleMax { get; init; } = 8;

    // ── Motion (interval weights, leaps, recovery) ──────────────────────────

    /// <summary>
    /// [DESIGNER] Interval-weight proposal scaling: measured non-repeat move
    /// shares are scaled so the STEP weight keeps the hand value 3.0 (the
    /// walker's weights are relative; anchoring Step preserves the engine's
    /// overall weight temperature). Default 3.0.
    /// </summary>
    public double StepWeightAnchor { get; init; } = 3.0;

    /// <summary>
    /// [DESIGNER] How many intervals after a leap are inspected for contrary
    /// stepwise recovery (the leap-debt estimator window). Default 3.
    /// </summary>
    public int RecoveryWindowIntervals { get; init; } = 3;

    /// <summary>
    /// [DESIGNER] Sliding-window length (in moves) for the conjunct-regime
    /// evidence: the distribution of non-step moves per window. Default 8,
    /// matching the magnitude of the walker's ConjunctRegime windows.
    /// </summary>
    public int ConjunctWindowMoves { get; init; } = 8;

    // ── Recitation ──────────────────────────────────────────────────────────

    /// <summary>
    /// [DESIGNER] A phrase span whose share of notes on the recitation axis
    /// reaches this value is treated as a recitation span. Default 0.5 — the
    /// same bound the D232 classifier uses (RecitationalTenorShare).
    /// </summary>
    public double RecitationSpanTenorShare { get; init; } = 0.5;

    /// <summary>
    /// [DESIGNER] Percentile of at-axis repeated-sounding run lengths proposed
    /// as the repercussion RunMax. Default 95.
    /// </summary>
    public int RunMaxPercentile { get; init; } = 95;

    // ── Spans → profile-row categories ──────────────────────────────────────
    //
    // [DESIGNER] mapping, stated plainly: the melody's FIRST phrase span is the
    // Opening category and its LAST is Terminal (position wins over content);
    // an INTERIOR span is Sustained when its axis share reaches
    // RecitationSpanTenorShare, else Body. Inflection and Appendage have no
    // corpus observable under this segmentation and STAY HAND VALUES.
    // Single-span melodies contribute to motion statistics but to no category.

    /// <summary>[DESIGNER] Lower percentile for reported bands. Default 10.</summary>
    public int BandLowPercentile { get; init; } = 10;

    /// <summary>[DESIGNER] Upper percentile for reported bands. Default 90.</summary>
    public int BandHighPercentile { get; init; } = 90;
}
