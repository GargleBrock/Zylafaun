namespace Zylafaun.Services.Generators.GregorianChant.Cadence;

/// <summary>
/// Structural role of a cadential event within a phrase-like span.
/// </summary>
/// <remarks>
/// <para>
/// The chant generator may produce multiple cadence-like gestures inside a
/// single phrase. Only ONE of them per phrase may be promoted to the
/// principal medial articulation (<see cref="Mediatio"/>). The rest must be
/// demoted to <see cref="InternalCadentialEvent"/>. A phrase that is
/// complete also carries at most one <see cref="Terminatio"/>.
/// </para>
/// <para>
/// Mediatio is a strict superset relationship over InternalCadentialEvent:
/// every Mediatio is an InternalCadentialEvent that has been hierarchically
/// promoted because it divides the phrase into a meaningful "before" and
/// "after" while remaining continuation-directed (it implies a later
/// Terminatio / FinalResolution).
/// </para>
/// <para>
/// Diagnostic rule:
/// <list type="bullet">
///   <item>Articulates / breathes / stabilizes / redirects locally
///         ⇒ <see cref="InternalCadentialEvent"/>.</item>
///   <item>Divides the phrase into principal first/second parts and
///         continuation confirms the division ⇒ <see cref="Mediatio"/>.</item>
///   <item>Closes the entire phrase or formal unit ⇒ <see cref="Terminatio"/>.</item>
/// </list>
/// </para>
/// </remarks>
public enum CadentialEventRole
{
    /// <summary>
    /// A local musical punctuation: melodic relaxation, breath-like
    /// division, small contour closure, return toward the tenor, etc.
    /// Articulates without dividing the whole phrase. The default for
    /// any cadence-like gesture that has not been promoted.
    /// </summary>
    InternalCadentialEvent = 0,

    /// <summary>
    /// The principal medial articulation of a phrase or phrase-like span.
    /// Closes the first part enough to create repose, but remains
    /// continuation-directed. At most one per phrase.
    /// </summary>
    Mediatio = 1,

    /// <summary>
    /// The final resolution of the phrase or formal unit. Not medial:
    /// closes rather than divides. At most one per phrase.
    /// </summary>
    Terminatio = 2,
}
