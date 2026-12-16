using System;
using System.Collections.Generic;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public static class CantusGeneratedDataAccess
    {
        public static bool HasGeneratedFunctionalIndex
        {
            get
            {
                var t = Type.GetType("Zylafaun.Generated.Cantus.GeneratedCantusFunctionalIndex, Zylafaun");
                return t != null;
            }
        }

        public static bool HasGeneratedModeDefaults
        {
            get
            {
                var t = Type.GetType("Zylafaun.Generated.Cantus.GeneratedCantusModeDefaults, Zylafaun");
                return t != null;
            }
        }

        public static bool HasGeneratedMelodyCorpus
        {
            get
            {
                var t = Type.GetType("Zylafaun.Generated.Cantus.GeneratedCantusMelodyCorpus, Zylafaun");
                return t != null;
            }
        }

        public static CantusFunctionalIndex? TryGetGeneratedFunctionalIndex()
        {
            var t = Type.GetType("Zylafaun.Generated.Cantus.GeneratedCantusFunctionalIndex, Zylafaun");
            if (t == null) return null;

            var m = t.GetMethod("Get", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return m?.Invoke(null, null) as CantusFunctionalIndex;
        }

        public static IReadOnlyDictionary<int, ModeProfileDefaults>? TryGetGeneratedModeDefaults()
        {
            var t = Type.GetType("Zylafaun.Generated.Cantus.GeneratedCantusModeDefaults, Zylafaun");
            if (t == null) return null;

            var m = t.GetMethod("GetAll", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            return m?.Invoke(null, null) as IReadOnlyDictionary<int, ModeProfileDefaults>;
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
