using System;

namespace Zylafaun.Services.ChantStudio;

/// <summary>
/// Single source of truth for the Diatonic Modal Monophony Studio seed tree (ISS-033).
///
/// <para>Regeneration is a storeable state transition: regenerating a node mints a
/// new seed and stores it on that node (<see cref="MintNewSeed"/>). Descendants that
/// carry no stored seed derive their generation seed deterministically from their
/// parent's effective seed and their own STRUCTURAL POSITION (their index within the
/// parent's child list, <see cref="DeriveChildSeed"/>). Keying on position rather than
/// the node's random <see cref="Guid"/> is what upholds the seed-reproducibility
/// invariant: two suites built independently from the same root seed + settings have
/// the same structure, hence the same indices, hence identical derived seeds. (This
/// previously keyed on <c>node.Id.GetHashCode()</c>, which made a fresh build with the
/// same visible seed diverge, because every build minted new Guids.) Regenerating one
/// node in place still cannot shift a sibling's seed: the re-roll stores a seed on the
/// node, and every sibling keeps its index, hence its derived seed.</para>
///
/// <para>The derivation idiom (<c>seed * 397 ^ key</c>) mirrors the existing
/// generation/emission split in <c>RunMelodyPipeline</c> so behaviour is consistent
/// across the pipeline.</para>
/// </summary>
public static class ChantSeedDerivation
{
    /// <summary>
    /// Derives a child node's generation seed from its parent's effective seed and the
    /// child's <paramref name="childIndex"/> (its position in the parent's child list).
    /// Deterministic; reproducible across independent builds of the same structure.
    /// </summary>
    /// <remarks>
    /// Small ordered indices (0, 1, 2, ...) would seed adjacent PRNG states whose early
    /// output can correlate, so the index is scrambled with a multiplicative hash
    /// (Knuth's golden-ratio constant) before it is mixed into the parent seed. This
    /// keeps sibling seeds well-separated so neighbouring words do not accidentally
    /// "rhyme". The result is keyed only on (parentSeed, index) — no Guid, no runtime
    /// hash-randomization dependency.
    /// </remarks>
    public static int DeriveChildSeed(int parentSeed, int childIndex)
        => unchecked(parentSeed * 397 ^ ScrambleIndex(childIndex));

    /// <summary>
    /// Scrambles a small structural index into a well-distributed 32-bit value via the
    /// golden-ratio multiplicative constant. The <c>+1</c> keeps index 0 from mapping to
    /// 0 (which would make the XOR in <see cref="DeriveChildSeed"/> a no-op).
    /// </summary>
    private static int ScrambleIndex(int childIndex)
        => unchecked((int)((uint)(childIndex + 1) * 2654435761u));

    /// <summary>
    /// Derives the emission-stage seed for a node from its generation seed, so the
    /// generation and emission stochastic passes do not share a stream (mirrors the
    /// <c>0x5A5A5A5A</c> split used in <c>RunMelodyPipeline</c>).
    /// </summary>
    public static int DeriveEmissionSeed(int nodeSeed)
        => unchecked(nodeSeed * 397 ^ 0x5A5A5A5A);

    /// <summary>
    /// Mints a fresh seed for a node being regenerated. Non-deterministic by design —
    /// regenerating must advance the stored state to a NEW deterministic point
    /// (reusing the old seed would reproduce the identical melody).
    /// </summary>
    public static int MintNewSeed() => Guid.NewGuid().GetHashCode();
}
