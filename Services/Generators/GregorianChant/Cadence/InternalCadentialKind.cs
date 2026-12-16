namespace Zylafaun.Services.Generators.GregorianChant.Cadence;

/// <summary>
/// Finer-grained flavor of an <see cref="CadentialEventRole.InternalCadentialEvent"/>.
/// </summary>
/// <remarks>
/// Only meaningful when the carrying event has
/// <see cref="CadentialEventRole.InternalCadentialEvent"/>. A promoted
/// <see cref="CadentialEventRole.Mediatio"/> or
/// <see cref="CadentialEventRole.Terminatio"/> ignores this value because
/// its structural role overrides the local flavor.
/// </remarks>
public enum InternalCadentialKind
{
    /// <summary>No specific local flavor recorded.</summary>
    Unspecified = 0,

    /// <summary>A breath-like pause that articulates without closing.</summary>
    Caesura = 1,

    /// <summary>A small inflection one step from the reciting tone.</summary>
    Inflexion = 2,

    /// <summary>
    /// A local cadential gesture that resembles a Mediatio in shape but
    /// has been demoted because a stronger medial event already won.
    /// </summary>
    LocalCadence = 3,

    /// <summary>A return-to-tenor gesture that stabilizes recitation.</summary>
    TenorReturn = 4,
}
