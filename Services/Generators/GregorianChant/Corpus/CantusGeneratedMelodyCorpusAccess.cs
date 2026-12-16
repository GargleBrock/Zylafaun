using System;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public static class CantusGeneratedMelodyCorpusAccess
    {
        public static bool HasGeneratedMelodyCorpus
        {
            get
            {
                var t = Type.GetType("Zylafaun.Generated.Cantus.GeneratedCantusMelodyCorpus, Zylafaun");
                return t != null;
            }
        }

        public static CantusMelodyCorpus? TryGetGeneratedMelodyCorpus()
        {
            var t = Type.GetType("Zylafaun.Generated.Cantus.GeneratedCantusMelodyCorpus, Zylafaun");
            if (t == null) return null;

            var m = t.GetMethod("Get", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return m?.Invoke(null, null) as CantusMelodyCorpus;
        }
    }
}
