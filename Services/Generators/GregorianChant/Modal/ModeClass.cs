namespace Zylafaun.Services.Generators.GregorianChant.Modal;

/// <summary>
/// Classifies a Modal mode by its relationship between the Finalis and the ambitus.
/// This distinction drives the directional weighting of centripetal bias:
/// authentic modes converge downward; plagal modes converge bidirectionally.
/// </summary>
public enum ModeClass
{
    /// <summary>
    /// Authentic modes (1, 3, 5, 7). The Finalis sits at or near the bottom of the
    /// ambitus. Melodic expansion is predominantly upward; convergence is downward.
    /// </summary>
    Authentic,

    /// <summary>
    /// Plagal modes (2, 4, 6, 8). The Finalis sits near the center of the ambitus.
    /// Melodic expansion extends both above and below; convergence is bidirectional.
    /// </summary>
    Plagal
}
