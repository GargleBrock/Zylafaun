namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Tunables for <see cref="SemiologicalDynamicInterpreter"/>. Defaults match the
/// values worked out in <c>project_semiological_design</c>. User-facing sliders:
/// <see cref="Tier2SynthesisStrength"/> plus the three Tier-3 strengths.
/// </summary>
public sealed record SemiologicalDynamicsConfig
{
    // ── Base velocity by neume position ──────────────────────────────
    public int SingleNoteBase { get; init; } = 80;
    public int NeumeInitialBase { get; init; } = 75;
    public int InteriorTaper { get; init; } = 5;
    public int InteriorFloor { get; init; } = 55;

    // ── Tier 1 — direct reductions ───────────────────────────────────
    public int LiquescentReduction { get; init; } = 15;
    public int StrophaReduction { get; init; } = 20;

    // ── Tier 2 — inferred episema (master slider) ────────────────────
    public int EpisemaMaxBoost { get; init; } = 20;
    public double Tier2SynthesisStrength { get; init; } = 1.0;

    // ── Tier 2 — per-rule contribution weights (advanced) ────────────
    public double WeightPhraseApex { get; init; } = 0.4;
    public double WeightMelismaApex { get; init; } = 0.3;
    public double WeightPreCadentialDrive { get; init; } = 0.4;
    public double WeightPodatus { get; init; } = 0.2;
    public double WeightTonicInitial { get; init; } = 0.3;

    // ── Tier 3 — frank synthesis (per-rule sliders) ──────────────────
    public int QuilismaLightening { get; init; } = 15;
    public double Tier3QuilismaStrength { get; init; } = 1.0;
    public int OriscusLightening { get; init; } = 18;
    public double Tier3OriscusStrength { get; init; } = 1.0;
    public int SalicusLift { get; init; } = 8;
    public double Tier3SalicusStrength { get; init; } = 1.0;

    // ── Mora vocis ───────────────────────────────────────────────────
    public int PhraseBoundaryReduction { get; init; } = 10;
    public int MajorDivisioReduction { get; init; } = 14;

    // ── Clamping ─────────────────────────────────────────────────────
    public int VelocityFloor { get; init; } = 30;
    public int VelocityCeiling { get; init; } = 115;

    /// <summary>Default config — all defaults exactly as documented in the design.</summary>
    public static SemiologicalDynamicsConfig Default { get; } = new();
}
