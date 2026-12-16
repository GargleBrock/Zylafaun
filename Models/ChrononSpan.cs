namespace Zylafaun.Models;

/// <summary>
/// A half-open span of chronons <c>[Start, Start+Duration)</c>.
///
/// <para>Used to carry HOLE regions (user-emptied phrase/word slots — a deleted slot that
/// holds its duration) from surface emission, through the merge pipeline, onto the saved
/// <see cref="Zylafaun.Models.Resources.Melodies.MelodyAsset"/>, and into the load-time
/// gap-fill — so the pseudo-metric (metric) channel materializes a hole as a
/// <see cref="ZyArtifact"/> (an undefined region) rather than a <see cref="ZyRest"/>.</para>
///
/// <para>The frame of reference depends on the carrier: emission-local on a
/// <c>SurfaceEmission</c>, absolute merged-timeline chronons on a <c>MelodyAsset</c>.</para>
/// </summary>
public readonly record struct ChrononSpan(ulong Start, ulong Duration)
{
    /// <summary>Exclusive end of the span (<see cref="Start"/> + <see cref="Duration"/>).</summary>
    public ulong End => Start + Duration;
}
