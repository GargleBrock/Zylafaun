using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class HypophrygianCadenceResolutionTests
    {
        [Fact]
        public void Hypophrygian_MediationCadencePatterns_ContainsRecitationHold()
        {
            var mode = ModePresets.Hypophrygian;
            Assert.Contains(mode.MediationCadencePatterns, c => c.Id == "recitation-hold");
        }
    }
}
