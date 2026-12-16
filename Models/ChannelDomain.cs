namespace Zylafaun.Models
{
    /// <summary>
    /// Discriminator for channel key partitioning.
    /// Each domain occupies a non-overlapping range of integer keys
    /// managed by <see cref="ChannelKeyManager"/>.
    /// A channel key alone identifies its domain (via range), but callers
    /// must present the correct domain to retrieve a channel — this acts
    /// as a lightweight type-safety guard without changing the key type.
    /// </summary>
    public enum ChannelDomain
    {
        /// <summary>
        /// Channels owned by a specific composition (surface + deep structure).
        /// Base offset: 0. Range: [0, 999_999].
        /// </summary>
        Composition = 0,

        /// <summary>
        /// Channels holding generator output or user-created melodies
        /// placed as blackboard resources. Free-floating — not bound to
        /// a specific composition until explicitly integrated.
        /// Base offset: 1_000_000. Range: [1_000_000, 1_999_999].
        /// </summary>
        LocalResource = 1,

        /// <summary>
        /// System-reserved channels for global assets shared across
        /// all compositions (e.g., reference tuning, template channels).
        /// Base offset: 2_000_000. Range: [2_000_000, 2_999_999].
        /// </summary>
        System = 2
    }
}
