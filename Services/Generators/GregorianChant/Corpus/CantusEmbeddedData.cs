using System;
using System.Collections.Generic;
using Zylafaun.Generated.Cantus;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Services.Generators.GregorianChant.Corpus
{
    public static class CantusEmbeddedData
    {
        public static CantusMelodyCorpus GetMelodyCorpus()
            => GeneratedCantusMelodyCorpus.Get();

        public static CantusFunctionalIndex GetFunctionalIndex()
            => GeneratedCantusFunctionalIndex.Get();

        public static IReadOnlyDictionary<int, ModeProfileDefaults> GetModeProfileDefaults()
            => CorpusDerivedEmbeddedModeDefaults.GetAll();
    }
}
