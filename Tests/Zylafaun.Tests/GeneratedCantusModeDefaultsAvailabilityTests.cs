using System.Linq;
using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class GeneratedCantusModeDefaultsAvailabilityTests
    {
        [Fact]
        public void ModePresets_CoversModes1To8()
        {
            var modes = ModePresets.GetAllModes();
            for (int mode = 1; mode <= 8; mode++)
                Assert.NotNull(modes.SingleOrDefault(m => m.ModeNumber == mode));
        }
    }
}
