namespace Zylafaun.Views.Controls.StructuralTimeline;

/// <summary>
/// Indicates which realization pathway should be preferred when generating
/// the actual melodic content for a phrase component.
/// </summary>
public enum RealizationHint
{
    /// <summary>
    /// Any realization method is acceptable. The generator will choose
    /// the most appropriate method based on context and availability.
    /// </summary>
    Any,

    /// <summary>
    /// Prefer corpus word query: match this component to existing chants
    /// from the ~2400 chant library based on mode, texture, and structure.
    /// </summary>
    CorpusWordQuery,

    /// <summary>
    /// Prefer centonization: assemble from mode-specific stock patterns (centos)
    /// such as I.1, T.3, M.2 formulas from the cento catalog.
    /// </summary>
    Centonize,

    /// <summary>
    /// Prefer constrained stochastic generation: use the probabilistic generator
    /// with mode profile, constraint filter, and scoring model.
    /// </summary>
    Stochastic

    // CorpusFitting (the γ pathway, whole corpus melodies) was removed with the
    // three-point mixer (D375, D288). No node ever stored it, so no saved file holds it.
}
