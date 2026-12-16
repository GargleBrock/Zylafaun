namespace Zylafaun.Services.Generators.GregorianChant.Dynamics;

/// <summary>
/// Per-note overlay produced by <see cref="SemiologicalSynthesisService"/> and
/// consumed by <see cref="SemiologicalDynamicInterpreter"/>. Encodes the three
/// confidence tiers documented in the semiological-design memory:
///
/// <list type="number">
///   <item><b>Tier 1 (direct)</b>: signals that are explicitly present in the
///         source representation — strophicus, liquescent. Always on at full strength.</item>
///   <item><b>Tier 2 (inferred)</b>: defensible musicological inferences from contour
///         + structure. Aggregated into <see cref="SyntheticEpisemaStrength"/> with
///         one master slider.</item>
///   <item><b>Tier 3 (synthesized)</b>: characteristic ornament idioms recreated from
///         contour wherever they fit (quilisma, oriscus, salicus). Each rule gets
///         its own slider.</item>
/// </list>
/// </summary>
public sealed record SemiologicalAccentOverlay
{
    // ── Tier 1 ─────────────────────────────────────────────────────────
    public bool IsStropha { get; init; }

    // ── Tier 2 ─────────────────────────────────────────────────────────
    /// <summary>Aggregated Tier-2 episema-strength in [0.0, 1.0].</summary>
    public double SyntheticEpisemaStrength { get; init; }
    public bool IsPhraseApex { get; init; }
    public bool IsMelismaApex { get; init; }
    public bool IsPreCadentialDrive { get; init; }
    public bool IsPodatusFirstNote { get; init; }
    public bool IsTonicNeumeInitial { get; init; }

    // ── Tier 3 ─────────────────────────────────────────────────────────
    public bool IsSyntheticQuilismaApproach { get; init; }
    public bool IsSyntheticOriscusPosition { get; init; }
    public bool IsSyntheticSalicusMiddle { get; init; }
}
