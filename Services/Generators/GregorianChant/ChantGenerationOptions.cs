using Zylafaun.Services.Generators.GregorianChant.Dynamics;
using Zylafaun.Services.Generators.GregorianChant.Structure;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Frozen bundle of every tunable that governs a single chant generation run.
/// Set <see cref="Current"/> on the calling thread before invoking the pipeline;
/// all pipeline internals read from <see cref="Current"/> in preference to their
/// legacy static fields, so no behavior changes until <see cref="Current"/> is
/// explicitly assigned.
///
/// <para>This is Step 1 of the pipeline refactor.  In future steps the pipeline
/// will accept a <see cref="ChantGenerationOptions"/> instance directly and the
/// legacy static fields will be retired.</para>
/// </summary>
public sealed record ChantGenerationOptions
{
    // ═══════════════════════════════════════════════════════════════
    // Rhythm
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Parameters for the pseudo-metric rhythm allocator.
    /// Defaults to <see cref="RhythmRealizationParameters.PlaygroundDefault"/>.
    /// </summary>
    public RhythmRealizationParameters PseudoMetricRhythm { get; init; } =
        RhythmRealizationParameters.PlaygroundDefault;

    /// <summary>
    /// Parameters for the Solesmes rhythm allocator.
    /// Defaults to <see cref="SolesmesParameters.Default"/>.
    /// </summary>
    public SolesmesParameters SolesmesRhythm { get; init; } =
        SolesmesParameters.Default;

    /// <summary>
    /// Parameters for the Semiological (Cardine) rhythm allocator.
    /// Defaults to <see cref="SemiologicalParameters.Default"/>.
    /// </summary>
    public SemiologicalParameters SemiologicalRhythm { get; init; } =
        SemiologicalParameters.Default;

    /// <summary>
    /// Parameters for the repercussion (strophic) articulation layer.
    /// Defaults to <see cref="RepercussionArticulationParameters.Default"/>.
    /// </summary>
    public RepercussionArticulationParameters RepercussionArticulation { get; init; } =
        RepercussionArticulationParameters.Default;

    // ═══════════════════════════════════════════════════════════════
    // Pipeline routing
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// When <c>true</c>, the chant generator routes through the Ductus pipeline.
    /// Replaces <c>DuctusPipelineSwitch.Active</c>.
    /// </summary>
    public bool UseDuctusPipeline { get; init; } = false;

    // ═══════════════════════════════════════════════════════════════
    // Budget / phrase-split parameters
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Minimum note count before a phrase is eligible for automatic sub-phrase
    /// splitting at a medial cadence.
    /// Default: 8.
    /// </summary>
    public int LongPhraseThreshold { get; init; } = 8;

    /// <summary>
    /// Minimum number of notes that each sub-phrase must contain after a split.
    /// Splits that would produce a sub-phrase shorter than this are rejected.
    /// Default: 4.
    /// </summary>
    public int MinSubPhraseNotes { get; init; } = 4;

    // ═══════════════════════════════════════════════════════════════
    // Dynamics interpretation
    // ═══════════════════════════════════════════════════════════════

    /// <summary>
    /// Which post-emission dynamic interpreter to run, if any. Defaults to
    /// <see cref="DynamicInterpretationMethod.Semiological"/> so generation
    /// always produces per-note offsets that the Dynamics dialog's composer
    /// adds to its envelope arch. Set to <see cref="DynamicInterpretationMethod.None"/>
    /// to suppress the offset stamp entirely (notes carry null offsets, treated
    /// as zero by the composer). See <c>project_dynamics_interpretation_plan</c>
    /// memory.
    /// </summary>
    public DynamicInterpretationMethod DynamicInterpretation { get; init; } =
        DynamicInterpretationMethod.Semiological;

    /// <summary>
    /// Configuration for the Semiological interpreter; ignored when
    /// <see cref="DynamicInterpretation"/> is not Semiological. Defaults to
    /// <see cref="SemiologicalDynamicsConfig.Default"/>.
    /// </summary>
    public SemiologicalDynamicsConfig SemiologicalDynamics { get; init; } =
        SemiologicalDynamicsConfig.Default;

    // ═══════════════════════════════════════════════════════════════
    // Thread-local current options
    // ═══════════════════════════════════════════════════════════════

    [ThreadStatic]
    private static ChantGenerationOptions? _current;

    /// <summary>
    /// The options active on the current thread, or <c>null</c> if none have
    /// been set (in which case pipeline internals fall back to their legacy
    /// static fields, preserving existing behavior).
    /// </summary>
    public static ChantGenerationOptions? Current
    {
        get => _current;
        set => _current = value;
    }
}
