namespace Zylafaun.Models
{
    /// <summary>
    /// Manages allocation and validation of channel keys across partitioned domains.
    /// Each <see cref="ChannelDomain"/> occupies a non-overlapping range of 100,000 integers.
    /// 
    /// Usage:
    /// - Call <see cref="Allocate"/> with the desired domain to get a unique key.
    /// - Call <see cref="Validate"/> to confirm a key belongs to an expected domain before lookup.
    /// - Call <see cref="GetDomain"/> to determine which domain a key belongs to from the key alone.
    /// 
    /// Thread safety: not thread-safe. Callers must synchronize externally if shared.
    /// </summary>
    public sealed class ChannelKeyManager
    {
        /// <summary>
        /// Number of keys available per domain.
        /// </summary>
        public const int DomainCapacity = 1_000_000;

        // Per-domain counters (offset from 0 within each domain's range).
        private readonly int[] _counters;

        public ChannelKeyManager()
        {
            int domainCount = Enum.GetValues<ChannelDomain>().Length;
            _counters = new int[domainCount];
        }

        /// <summary>
        /// Restores the manager with previously persisted per-domain counters.
        /// Used during deserialization to resume allocation without collisions.
        /// </summary>
        public ChannelKeyManager(IReadOnlyList<int> persistedCounters)
        {
            int domainCount = Enum.GetValues<ChannelDomain>().Length;
            _counters = new int[domainCount];
            for (int i = 0; i < Math.Min(persistedCounters.Count, domainCount); i++)
                _counters[i] = persistedCounters[i];
        }

        /// <summary>
        /// Returns the base offset for the given domain.
        /// </summary>
        public static int BaseOffset(ChannelDomain domain) => (int)domain * DomainCapacity;

        /// <summary>
        /// Allocates and returns the next available key in the specified domain.
        /// </summary>
        /// <exception cref="InvalidOperationException">Domain capacity exhausted.</exception>
        public int Allocate(ChannelDomain domain)
        {
            int idx = (int)domain;
            int localOffset = _counters[idx];

            if (localOffset >= DomainCapacity)
                throw new InvalidOperationException(
                    $"Channel domain '{domain}' exhausted (capacity {DomainCapacity}).");

            _counters[idx] = localOffset + 1;
            return BaseOffset(domain) + localOffset;
        }

        /// <summary>
        /// Returns true if <paramref name="key"/> falls within the range of
        /// <paramref name="expectedDomain"/>.
        /// </summary>
        public static bool Validate(int key, ChannelDomain expectedDomain)
        {
            int baseOff = BaseOffset(expectedDomain);
            return key >= baseOff && key < baseOff + DomainCapacity;
        }

        /// <summary>
        /// Determines which <see cref="ChannelDomain"/> a key belongs to.
        /// Returns null if the key is outside all known domain ranges.
        /// </summary>
        public static ChannelDomain? GetDomain(int key)
        {
            foreach (var domain in Enum.GetValues<ChannelDomain>())
            {
                if (Validate(key, domain))
                    return domain;
            }

            return null;
        }

        /// <summary>
        /// Returns the number of keys allocated so far in the given domain.
        /// </summary>
        public int GetAllocatedCount(ChannelDomain domain) => _counters[(int)domain];

        /// <summary>
        /// Returns a snapshot of per-domain counters for serialization.
        /// Index corresponds to <see cref="ChannelDomain"/> ordinal.
        /// </summary>
        public IReadOnlyList<int> GetCounterSnapshot()
        {
            return (int[])_counters.Clone();
        }

        /// <summary>
        /// Total number of keys allocated across all domains.
        /// </summary>
        public int TotalAllocated
        {
            get
            {
                int total = 0;
                foreach (int c in _counters) total += c;
                return total;
            }
        }
    }
}
