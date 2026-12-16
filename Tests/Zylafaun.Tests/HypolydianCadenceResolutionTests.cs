using System.Linq;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class HypolydianCadenceResolutionTests
    {
        [Fact]
        public void Hypolydian_MediationCadenceSet_ContainsUpperMediation()
        {
            var mode = ModePresets.Hypolydian;
            Assert.Contains(mode.MediationCadencePatterns, c => c.Id == "upper-mediation");
        }

        [Fact]
        public void PsalmTonePhrasePlan_RequiresUpperMediation()
        {
            var plan = PhrasePlanPresets.PsalmTone;
            Assert.Contains(plan.Phrases, p => p.EndingCadenceId == "upper-mediation");
        }
    }
}
