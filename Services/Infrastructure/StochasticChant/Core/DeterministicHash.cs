using System;

namespace Zylafaun.Services.Infrastructure.StochasticChant.Core
{
    internal static class DeterministicHash
    {
        // Stable across processes/platforms. Suitable for deterministic sub-seeding.
        public static int Fnv1a32(string value)
        {
            if (value == null)
                return 0;

            unchecked
            {
                const uint offsetBasis = 2166136261;
                const uint prime = 16777619;

                uint hash = offsetBasis;
                for (int i = 0; i < value.Length; i++)
                {
                    hash ^= value[i];
                    hash *= prime;
                }

                return (int)hash;
            }
        }

        public static int Combine(int a, int b, int c)
        {
            unchecked
            {
                uint h = 2166136261;
                h = (h ^ (uint)a) * 16777619;
                h = (h ^ (uint)b) * 16777619;
                h = (h ^ (uint)c) * 16777619;
                return (int)h;
            }
        }
    }
}
