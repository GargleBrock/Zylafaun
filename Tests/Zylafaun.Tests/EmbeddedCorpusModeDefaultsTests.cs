using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests
{
    public class EmbeddedCorpusModeDefaultsTests
    {
        [Fact]
        public void EmbeddedCorpusDefaults_ProvidesAllEightModes()
        {
            var defaults = ModePresets.GetEmbeddedCorpusDerivedDefaults();
            Assert.NotNull(defaults);

            for (int mode = 1; mode <= 8; mode++)
            {
                Assert.True(defaults.ContainsKey(mode), $"Missing embedded corpus defaults for mode {mode}");
                var d = defaults[mode];
                Assert.Equal(mode, d.ModeNumber);
                Assert.Equal(mode % 2 == 1, d.IsAuthentic);
                Assert.True(d.AmbitusLow < d.AmbitusHigh);
            }
        }
    }
}
