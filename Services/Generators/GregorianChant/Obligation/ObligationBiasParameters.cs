namespace Zylafaun.Services.Generators.GregorianChant.Obligation;

/// <summary>
/// Tuning parameters for the Tier-2 obligation bias applied in
/// <c>ChantWordProjectionEngine.BuildAccentWeights</c>.
///
/// <para>
/// Tier-2 nudges the cadential / opening accent weights based on accumulated
/// scalar obligation pressure (<see cref="ObligationState"/>) — see
/// continuity_and_obligation_model.md §5 for the conceptual model. The bias
/// is intentionally subtle (additive nudges, hard-capped to never exceed the
/// caps configured here, final weights always clamped to <c>[0, 1]</c>) and
/// guarded so isolated projections (no obligation state threaded in) see no
/// behavioral change.
/// </para>
///
/// <para>
/// Mirrors the static-Parameters pattern used by
/// <c>PseudoMetricRhythmAllocator.Parameters</c> /
/// <c>RhythmRealizationParameters</c> so the same tuning UX can later
/// accommodate this record without architectural friction. Tests that depend
/// on a specific bias setting must save and restore
/// <c>ObligationBiasParameters.Current</c> via try/finally — see the existing
/// pattern in <c>ChantCorpusBoundaryParsingTests.CadenceInternal_GetsNewMultiplier</c>.
/// </para>
/// </summary>
public sealed record ObligationBiasParameters
{
    /// <summary>
    /// Master switch. When <c>false</c>, the engine skips the Tier-2 bias
    /// entirely and accent weights stay at their behavior-defined defaults.
    /// Useful for A/B comparison without code edits.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// Maximum additive nudge added to the final accent weight of a cadential
    /// word when <see cref="ObligationState.Close"/> is high. Hard cap; the
    /// runtime value is <c>min(FinalAccentNudgeCap, Close × FinalAccentNudgeScale)</c>.
    /// Default: 0.1 — the cadential accent (typically 0.9 from the Terminal
    /// behavior default) can reach at most 1.0 under saturating pressure.
    /// </summary>
    public double FinalAccentNudgeCap { get; init; } = 0.1;

    /// <summary>
    /// Linear scale factor applied to <see cref="ObligationState.Close"/>
    /// when computing the cadential final-accent nudge. Default: 0.05 — so
    /// O_close = 1.0 yields a nudge of 0.05 (well under the cap); O_close ≥ 2.0
    /// saturates the cap at 0.1.
    /// </summary>
    public double FinalAccentNudgeScale { get; init; } = 0.05;

    /// <summary>
    /// Maximum additive nudge added to the opening accent weight of an
    /// Opening-category word when <see cref="ObligationState.Link"/> is high.
    /// Smaller than the closure cap because the picker's anchor pathway
    /// already shoulders most of the continuity work.
    /// Default: 0.05.
    /// </summary>
    public double OpeningAccentNudgeCap { get; init; } = 0.05;

    /// <summary>
    /// Linear scale factor applied to <see cref="ObligationState.Link"/>
    /// when computing the opening accent nudge. Default: 0.04.
    /// </summary>
    public double OpeningAccentNudgeScale { get; init; } = 0.04;

    /// <summary>
    /// Neutral preset — bias is disabled. Equivalent to no Tier-2 behavior.
    /// Useful for tests that want to assert behavior-defined accent weights
    /// even when an <see cref="ObligationState"/> is threaded through.
    /// </summary>
    public static ObligationBiasParameters Neutral { get; } = new() { Enabled = false };

    /// <summary>
    /// Default preset — bias is enabled at the documented cap/scale values.
    /// This is the static <see cref="Current"/> baseline.
    /// </summary>
    public static ObligationBiasParameters Default { get; } = new();

    private static ObligationBiasParameters _current = Default;

    /// <summary>
    /// Active parameters consulted by the engine. Setting to <c>null</c>
    /// reverts to <see cref="Default"/>. Tests that mutate this must
    /// save/restore via try/finally to avoid leaking state to concurrent
    /// test classes.
    /// </summary>
    public static ObligationBiasParameters Current
    {
        get => _current;
        set => _current = value ?? Default;
    }
}
