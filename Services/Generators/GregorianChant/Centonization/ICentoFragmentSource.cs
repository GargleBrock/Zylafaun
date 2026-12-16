using System.Collections.Generic;
using Zylafaun.Services.Generators.GregorianChant.Corpus;

namespace Zylafaun.Services.Generators.GregorianChant.Centonization
{
    public interface ICentoFragmentSource
    {
        IEnumerable<CentoFragment> GetFragments(int mode, CantusFunctionalKind kind);
    }
}
