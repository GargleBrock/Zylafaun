using Zylafaun.Models;
using Zylafaun.Services.Generators.GregorianChant.Ductus;
using Zylafaun.Services.Generators.GregorianChant.Dynamics;
using Zylafaun.Services.Generators.GregorianChant.Structure;
using Zylafaun.Services.Generators.GregorianChant.Centonization;
using Zylafaun.ViewModels.ChantStudio;

namespace Zylafaun.Services.Generators.GregorianChant;

/// <summary>
/// Single entry point for the full chant generation pipeline.
/// Supersedes the two-static-method pattern (<see cref="ChantMelodyGenerator.GenerateMelodies"/>
/// + <see cref="ChantMelodyGenerator.ProcessAndEmitAll"/>) by providing a structured,
/// 7-phase coordinator that can be configured, injected, and tested as a unit.
///
/// <para><b>Phase map</b></para>
/// <list type="number">
///   <item>Tree preparation — reprise detection, differentia clearing (inside GenerateMelodies).</item>
///   <item>Budget allocation — per-unit chronon budgets from user proportions (inside GenerateMelodies).</item>
///   <item>Unit realization — <see cref="IUnitStrategy"/> dispatch (ProjectorPipeline; corpus fitting removed by D375).</item>
///   <item>Phrase realization — <see cref="ChantPhraseOrchestrator"/> inside ProjectorPipelineUnitStrategy.</item>
///   <item>Reprise fill — copy from source unit result (inside GenerateMelodies).</item>
///   <item>Surface emission — <see cref="ISurfaceEmissionStrategy"/> dispatch (Metric / Ametric).</item>
///   <item>Write-back — <see cref="WriteBackPhase.Apply"/> stamps structural mutations onto the tree.</item>
/// </list>
///
/// <para><b>Architectural boundary — read before editing.</b></para>
/// <para>This coordinator is the ONLY public entry point for chant generation, and
/// the ONLY place that consults <see cref="DuctusPipelineSwitch.Active"/>. Both
/// <see cref="ChantMelodyGenerator"/> and
/// <see cref="Ductus.DuctusMelodyGenerator"/> are implementation paths beneath this
/// coordinator — they are sibling realizations the user keeps as alternative
/// strategies, NOT a legacy-vs-modern pair, and NEITHER is being retired.</para>
/// <para>Rules for safe changes:</para>
/// <list type="bullet">
///   <item>Cross-cutting bug fixes and behaviour changes that should apply to both
///         pipelines belong in shared helpers, primarily
///         <see cref="ChantWordProjectionEngine"/>. Both paths route through it.</item>
///   <item>Dispatch / routing / switch-consulting logic belongs HERE, in this
///         coordinator. Do not push dispatch decisions down into either pipeline.</item>
///   <item>Per-pipeline tweaks are fine inside the pipeline that owns them, but
///         resist the temptation to "unify" by deleting one of them.</item>
/// </list>
/// </summary>
public sealed class ChantGenerationCoordinator
{
    private readonly ChantGenerationOptions? _options;

    public ChantGenerationCoordinator(ChantGenerationOptions? options = null)
    {
        _options = options;
    }

    /// <summary>
    /// Phases 1–5 + 7: generates melodies for all chant units under
    /// <paramref name="root"/> and writes structural results back to the tree.
    /// Routes to <see cref="DuctusMelodyGenerator"/> when
    /// <see cref="DuctusPipelineSwitch.Active"/> is set.
    /// </summary>
    public List<ChantMelodyGenerator.ChantUnitResult> GenerateMelodies(
        ChantSuiteNode root,
        CentoFragmentPicker? fragmentPicker = null,
        Random? rng = null,
        CancellationToken cancellationToken = default)
    {
        rng ??= new Random(0);

        // This is THE dispatch site. Do not duplicate this branching anywhere
        // else — neither pipeline's GenerateMelodies should consult the switch.
        // Both branches must remain present; neither pipeline is being retired.
        if (DuctusPipelineSwitch.Active)
            return DuctusMelodyGenerator.GenerateMelodies(root, rng, cancellationToken);

        return ChantMelodyGenerator.GenerateMelodies(root, fragmentPicker, rng, cancellationToken);
    }

    /// <summary>
    /// Phase 6: renders unit results to surface emissions using the appropriate
    /// <see cref="ISurfaceEmissionStrategy"/> for the given <paramref name="approach"/>.
    /// </summary>
    /// <param name="root">
    /// Optional root. When non-null, word durations are realigned after emission
    /// so the Navigator timeline matches the actual emitted chronon footprint.
    /// See <see cref="ChantMelodyGenerator.ProcessAndEmitAll"/> for details.
    /// </param>
    public List<SurfaceEmission> ProcessAndEmitAll(
        IReadOnlyList<ChantMelodyGenerator.ChantUnitResult> unitResults,
        RhythmApproach approach,
        string resourceNameId,
        Random? rng = null,
        ChantSuiteNode? root = null)
    {
        var emissions = ChantMelodyGenerator.ProcessAndEmitAll(unitResults, approach, resourceNameId, rng, root);

        // Phase 6.5 — dynamics interpretation. Defaults (Semiological) apply
        // when neither the coordinator nor the thread-local Current has been
        // explicitly configured — otherwise the user-set ChantGenerationOptions
        // defaults are bypassed entirely (the null fallthrough used to mean
        // "skip the pass", silently disabling it).
        var opts = _options ?? ChantGenerationOptions.Current ?? new ChantGenerationOptions();
        if (opts.DynamicInterpretation != DynamicInterpretationMethod.None)
        {
            DynamicInterpreterPostPass.Apply(
                unitResults,
                emissions,
                opts.DynamicInterpretation,
                opts.SemiologicalDynamics);
        }

        return emissions;
    }

    /// <summary>
    /// Runs all 7 phases in sequence: melody generation followed by surface emission.
    /// When <see cref="ChantGenerationOptions.DynamicInterpretation"/> is not
    /// <see cref="DynamicInterpretationMethod.None"/>, a post-pass overwrites
    /// the emitter-stamped fallback velocity on every sounding event.
    /// </summary>
    public (List<ChantMelodyGenerator.ChantUnitResult> Units, List<SurfaceEmission> Emissions)
        Generate(
            ChantSuiteNode root,
            RhythmApproach approach,
            string resourceNameId,
            CentoFragmentPicker? fragmentPicker = null,
            Random? rng = null,
            CancellationToken cancellationToken = default)
    {
        rng ??= new Random(0);
        var units = GenerateMelodies(root, fragmentPicker, rng, cancellationToken);
        // ProcessAndEmitAll applies the dynamics post-pass internally when an
        // interpreter is selected; no need to invoke it again here.
        var emissions = ProcessAndEmitAll(units, approach, resourceNameId, rng, root);
        return (units, emissions);
    }
}
